using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LazyScreen;

/// <summary>
/// Telecommande depuis un telephone : tout petit serveur HTTP sur le reseau local.
/// Securite :
///  - n'accepte que les adresses du reseau local ;
///  - appairage = QR code (cle secrete jamais envoyee sur le reseau) + accord sur le PC ;
///  - chaque requete est signee (HMAC-SHA256), horodatee et a usage unique (pas de rejeu) ;
///  - trop d'erreurs depuis une adresse = blocage temporaire.
/// En attente, il ne consomme rien : il dort jusqu'a la prochaine connexion.
/// </summary>
public sealed class RemoteServer
{
    readonly App app;
    TcpListener listener;
    CancellationTokenSource cts;
    public int Port { get; private set; }
    public bool Running => listener != null;
    public string LastError { get; private set; }

    // appairage en cours (QR code affiche)
    record Pending(string Id, byte[] Key, DateTime Expires);
    Pending pending;
    public event Action DevicesChanged;

    readonly Dictionary<string, DateTime> seenNonces = new();
    readonly Dictionary<IPAddress, (int count, DateTime since)> failures = new();
    readonly object gate = new();

    const int MaxBody = 8192;
    static readonly TimeSpan Skew = TimeSpan.FromSeconds(90);

    public RemoteServer(App app) { this.app = app; }

    // ------------------------------------------------------------------ demarrage / arret

    public bool Start()
    {
        Stop();
        int wanted = app.Settings.RemotePort > 0 ? app.Settings.RemotePort : 47823;
        for (int port = wanted; port < wanted + 10; port++)
        {
            try
            {
                var l = new TcpListener(IPAddress.Any, port);
                l.Start();
                listener = l;
                Port = port;
                cts = new CancellationTokenSource();
                _ = AcceptLoop(l, cts.Token);
                LastError = null;
                Settings.LogLine($"Telecommande en ecoute sur le port {port}.");
                return true;
            }
            catch (SocketException ex) { LastError = ex.Message; }
        }
        return false;
    }

    public void Stop()
    {
        if (listener != null) Settings.LogLine("Telecommande arretee.");
        try { cts?.Cancel(); } catch { }
        try { listener?.Stop(); } catch { }
        listener = null;
        pending = null;
    }

    async Task AcceptLoop(TcpListener l, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await l.AcceptTcpClientAsync(ct); }
            catch (Exception ex)
            {
                if (ct.IsCancellationRequested) return; // arret normal
                // le reseau a change (veille, redemarrage, carte reseau...) : on le note, le gardien relance le serveur
                Settings.LogLine("Telecommande : ecoute interrompue (" + ex.GetType().Name + ": " + ex.Message + ").");
                if (ReferenceEquals(listener, l)) { try { l.Stop(); } catch { } listener = null; }
                return;
            }
            _ = Task.Run(() => Handle(client));
        }
    }

    // ------------------------------------------------------------------ appairage

    /// <summary>Prepare un appairage (valable 5 min) et renvoie l'adresse a mettre dans le QR code.</summary>
    public string CreatePairing()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
        pending = new Pending(id, key, DateTime.UtcNow.AddMinutes(5));
        // la cle est dans le "#" : le navigateur ne l'envoie jamais au serveur
        return $"{BaseUrl()}/#i={id}&k={B64Url(key)}";
    }

    public void CancelPairing() => pending = null;

    public string BaseUrl() => $"http://{LocalAddress()}:{Port}";

    /// <summary>Adresse IPv4 du PC sur le reseau local (carte avec passerelle de preference).</summary>
    public static string LocalAddress()
    {
        try
        {
            var candidates = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                            && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .Select(n => (n, p: n.GetIPProperties()))
                .Select(x => (x.n, addr: x.p.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork && IsLocal(a.Address))?.Address,
                              gw: x.p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any))))
                .Where(x => x.addr != null)
                .OrderByDescending(x => x.gw)
                .ThenBy(x => x.n.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase) || x.n.Description.Contains("Hyper-V") ? 1 : 0)
                .ToList();
            if (candidates.Count > 0) return candidates[0].addr.ToString();
        }
        catch { }
        return "127.0.0.1";
    }

    static bool IsLocal(IPAddress a)
    {
        if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4();
        if (IPAddress.IsLoopback(a)) return true;
        if (a.AddressFamily == AddressFamily.InterNetworkV6) return a.IsIPv6LinkLocal || a.IsIPv6UniqueLocal;
        var b = a.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254);
    }

    // ------------------------------------------------------------------ HTTP minimal

    record Request(string Method, string Path, Dictionary<string, string> Headers, string Body, IPAddress Remote);

    async Task Handle(TcpClient client)
    {
        using (client)
        {
            try
            {
                client.ReceiveTimeout = client.SendTimeout = 5000;
                var remote = ((IPEndPoint)client.Client.RemoteEndPoint).Address;
                if (remote.IsIPv4MappedToIPv6) remote = remote.MapToIPv4();
                var stream = client.GetStream();
                if (!IsLocal(remote)) return; // hors du reseau local : on ferme sans repondre

                using var readCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                var req = await ReadRequest(stream, remote, readCts.Token);
                if (req == null) { await Send(stream, 400, "text/plain", "Bad request"); return; }

                var (status, type, body) = Route(req);
                await Send(stream, status, type, body);
            }
            catch { }
        }
    }

    static async Task<Request> ReadRequest(NetworkStream stream, IPAddress remote, CancellationToken ct)
    {
        var buf = new byte[MaxBody + 4096];
        int len = 0, headerEnd = -1;
        while (headerEnd < 0)
        {
            if (len == buf.Length) return null;
            int n = await stream.ReadAsync(buf.AsMemory(len), ct);
            if (n == 0) return null;
            len += n;
            for (int i = Math.Max(0, len - n - 3); i + 3 < len; i++)
                if (buf[i] == '\r' && buf[i + 1] == '\n' && buf[i + 2] == '\r' && buf[i + 3] == '\n') { headerEnd = i; break; }
        }
        var lines = Encoding.ASCII.GetString(buf, 0, headerEnd).Split("\r\n");
        var first = lines[0].Split(' ');
        if (first.Length < 3) return null;
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines.Skip(1))
        {
            int c = line.IndexOf(':');
            if (c > 0) headers[line[..c].Trim()] = line[(c + 1)..].Trim();
        }
        int contentLength = headers.TryGetValue("Content-Length", out var cl) && int.TryParse(cl, out var v) ? v : 0;
        if (contentLength < 0 || contentLength > MaxBody) return null;
        int bodyStart = headerEnd + 4;
        while (len - bodyStart < contentLength)
        {
            int n = await stream.ReadAsync(buf.AsMemory(len), ct);
            if (n == 0) return null;
            len += n;
        }
        string path = first[1];
        int q = path.IndexOf('?');
        if (q >= 0) path = path[..q];
        return new Request(first[0].ToUpperInvariant(), path, headers, Encoding.UTF8.GetString(buf, bodyStart, contentLength), remote);
    }

    static async Task Send(NetworkStream stream, int status, string type, object body)
    {
        byte[] data = body is byte[] b ? b : Encoding.UTF8.GetBytes(body?.ToString() ?? "");
        string reason = status switch { 200 => "OK", 400 => "Bad Request", 401 => "Unauthorized", 403 => "Forbidden", 404 => "Not Found", 429 => "Too Many Requests", _ => "Error" };
        var head = $"HTTP/1.1 {status} {reason}\r\nContent-Type: {type}\r\nContent-Length: {data.Length}\r\n" +
                   "Cache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nX-Frame-Options: DENY\r\n" +
                   "Content-Security-Policy: default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'unsafe-inline'; img-src 'self' data:; connect-src 'self'\r\n" +
                   $"X-Now: {DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}\r\n" + // le telephone corrige son horloge si elle derive
                   "Connection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(head));
        await stream.WriteAsync(data);
    }

    // ------------------------------------------------------------------ routes

    (int, string, object) Route(Request r)
    {
        if (r.Method == "GET")
        {
            return r.Path switch
            {
                "/" or "/index.html" => (200, "text/html; charset=utf-8", RemotePage.Html),
                "/manifest.webmanifest" => (200, "application/manifest+json", RemotePage.Manifest),
                "/icon.png" => (200, "image/png", RemotePage.IconPng()),
                _ => (404, "text/plain", "Not found"),
            };
        }
        if (r.Method != "POST") return (404, "text/plain", "Not found");
        if (IsBlocked(r.Remote)) return Json(429, new { error = "blocked" });

        try
        {
            switch (r.Path)
            {
                case "/api/pair": return Pair(r);
                case "/api/state":
                case "/api/action":
                    var dev = Authenticate(r);
                    if (dev == null) { Fail(r.Remote); return Json(401, new { error = "unauthorized" }); }
                    dev.LastSeen = DateTime.Now;
                    if (r.Path == "/api/state") return Json(200, OnUi(() => app.RemoteState()));
                    using (var doc = JsonDocument.Parse(r.Body))
                    {
                        var root = doc.RootElement.Clone();
                        string err = OnUi(() => app.RemoteAction(root));
                        return Json(200, OnUi(() => app.RemoteState(err)));
                    }
                default: return (404, "text/plain", "Not found");
            }
        }
        catch (Exception ex) { return Json(400, new { error = ex.Message }); }
    }

    T OnUi<T>(Func<T> f) => app.Invoke(f);

    (int, string, object) Pair(Request r)
    {
        var p = pending;
        if (p == null || DateTime.UtcNow > p.Expires || !r.Headers.TryGetValue("X-Dev", out var id) || id != p.Id
            || !VerifySignature(r, p.Key))
        {
            Fail(r.Remote);
            return Json(403, new { error = "pairing" });
        }
        pending = null; // a usage unique
        string name = "Phone";
        try
        {
            using var doc = JsonDocument.Parse(r.Body);
            if (doc.RootElement.TryGetProperty("name", out var n)) name = n.GetString() ?? name;
        }
        catch { }
        name = new string(name.Where(c => !char.IsControl(c)).Take(40).ToArray()).Trim();
        if (name.Length == 0) name = "Phone";

        bool ok = OnUi(() => app.ConfirmRemotePairing(name, r.Remote.ToString()));
        if (!ok) return Json(403, new { error = "refused" });

        OnUi(() =>
        {
            app.Settings.RemoteDevices.Add(new RemoteDevice { Id = p.Id, Name = name, Key = Convert.ToBase64String(p.Key), Added = DateTime.Now, LastSeen = DateTime.Now });
            app.Settings.Save();
            return true;
        });
        DevicesChanged?.Invoke();
        return Json(200, new { ok = true });
    }

    RemoteDevice Authenticate(Request r)
    {
        if (!r.Headers.TryGetValue("X-Dev", out var id)) return null;
        var dev = OnUi(() => app.Settings.RemoteDevices.FirstOrDefault(d => d.Id == id));
        if (dev == null) return null;
        byte[] key;
        try { key = Convert.FromBase64String(dev.Key); } catch { return null; }
        return VerifySignature(r, key) ? dev : null;
    }

    /// <summary>Signature = HMAC-SHA256(cle, methode \n chemin \n horodatage \n nonce \n corps), horodatage a +-90 s, nonce a usage unique.</summary>
    bool VerifySignature(Request r, byte[] key)
    {
        if (!r.Headers.TryGetValue("X-Ts", out var tsText) || !long.TryParse(tsText, out var ts)) return false;
        if (!r.Headers.TryGetValue("X-Nonce", out var nonce) || nonce.Length < 16 || nonce.Length > 64) return false;
        if (!r.Headers.TryGetValue("X-Sig", out var sigHex)) return false;
        var when = DateTimeOffset.FromUnixTimeMilliseconds(ts).UtcDateTime;
        if ((DateTime.UtcNow - when).Duration() > Skew) return false;

        byte[] sig;
        try { sig = Convert.FromHexString(sigHex); } catch { return false; }
        var msg = Encoding.UTF8.GetBytes($"{r.Method}\n{r.Path}\n{tsText}\n{nonce}\n{r.Body}");
        var expected = HMACSHA256.HashData(key, msg);
        if (!CryptographicOperations.FixedTimeEquals(sig, expected)) return false;

        lock (gate)
        {
            var now = DateTime.UtcNow;
            foreach (var k in seenNonces.Where(kv => kv.Value < now).Select(kv => kv.Key).ToList()) seenNonces.Remove(k);
            if (seenNonces.ContainsKey(nonce)) return false; // rejeu
            seenNonces[nonce] = now + Skew + Skew;
        }
        return true;
    }

    // ------------------------------------------------------------------ anti force brute

    bool IsBlocked(IPAddress ip)
    {
        lock (gate)
            return failures.TryGetValue(ip, out var f) && f.count >= 10 && DateTime.UtcNow - f.since < TimeSpan.FromMinutes(2);
    }

    void Fail(IPAddress ip)
    {
        lock (gate)
        {
            var now = DateTime.UtcNow;
            if (!failures.TryGetValue(ip, out var f) || now - f.since > TimeSpan.FromMinutes(2)) f = (0, now);
            failures[ip] = (f.count + 1, f.since);
        }
    }

    // ------------------------------------------------------------------ outils

    static (int, string, object) Json(int status, object o) => (status, "application/json; charset=utf-8", JsonSerializer.Serialize(o));

    static string B64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
