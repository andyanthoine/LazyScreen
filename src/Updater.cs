using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace LazyScreen;

/// <summary>Une version plus recente publiee sur GitHub.</summary>
public record UpdateInfo(Version Version, string Tag, string PageUrl, string AssetName, string DownloadUrl, long Size, string Sha256);

/// <summary>
/// Mises a jour : demande a GitHub la derniere version publiee, telecharge le bon fichier (LazyScreen.exe autonome
/// ou LazyScreen-small.exe), verifie son empreinte SHA-256, puis remplace l'exe en cours.
/// Windows interdit d'ecraser un exe qui tourne mais permet de le renommer : l'ancien devient "xxx.old" et
/// il est supprime au demarrage suivant. Aucune donnee personnelle n'est envoyee (seule l'adresse IP est vue par GitHub).
/// </summary>
public static class Updater
{
    public const string Repo = "andyanthoine/LazyScreen";
    const string LatestApi = "https://api.github.com/repos/" + Repo + "/releases/latest";
    public const string ReleasesPage = "https://github.com/" + Repo + "/releases/latest";

    static readonly HttpClient http = CreateClient();

    static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("LazyScreen-update-check"); // GitHub exige un User-Agent ; rien de personnel
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    public static Version Current => typeof(Updater).Assembly.GetName().Version is Version v ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : new Version(0, 0, 0);

    /// <summary>Version autonome (gros exe, .NET inclus) ou petite version (.NET installe a part).</summary>
#pragma warning disable IL3000 // voulu : en version autonome, .NET est dans l'exe et Location est vide
    public static bool IsSelfContained => string.IsNullOrEmpty(typeof(object).Assembly.Location);
#pragma warning restore IL3000

    public static string ExePath => Environment.ProcessPath;
    static string NewPath => ExePath + ".new";
    static string OldPath => ExePath + ".old";

    /// <summary>Renvoie la version plus recente, ou null si LazyScreen est a jour. Leve une exception si GitHub ne repond pas.</summary>
    public static async Task<UpdateInfo> CheckAsync(CancellationToken ct = default)
    {
        using var resp = await http.GetAsync(LatestApi, ct);
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;
        string tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest)) return null;
        latest = new Version(latest.Major, latest.Minor, Math.Max(0, latest.Build));
        if (latest <= Current) return null;

        string want = IsSelfContained ? "LazyScreen.exe" : "LazyScreen-small.exe";
        string page = root.TryGetProperty("html_url", out var hu) ? hu.GetString() : ReleasesPage;
        foreach (var a in root.GetProperty("assets").EnumerateArray())
        {
            if (!string.Equals(a.GetProperty("name").GetString(), want, StringComparison.OrdinalIgnoreCase)) continue;
            string url = a.GetProperty("browser_download_url").GetString();
            long size = a.GetProperty("size").GetInt64();
            string digest = a.TryGetProperty("digest", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
            string sha = digest != null && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? digest[7..] : null;
            return new UpdateInfo(latest, tag, page, want, url, size, sha);
        }
        return new UpdateInfo(latest, tag, page, null, null, 0, null); // nouvelle version mais fichier introuvable : on ouvrira la page
    }

    /// <summary>Peut-on remplacer l'exe ? (non dans un dossier protege comme Program Files sans droits administrateur)</summary>
    public static bool CanSelfUpdate(UpdateInfo u)
    {
        if (u?.DownloadUrl == null || u.Sha256 == null || string.IsNullOrEmpty(ExePath)) return false;
        if (!u.DownloadUrl.StartsWith("https://github.com/" + Repo + "/releases/download/", StringComparison.OrdinalIgnoreCase)) return false;
        try
        {
            string probe = Path.Combine(Path.GetDirectoryName(ExePath)!, ".lazyscreen-write-test");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch { return false; }
    }

    /// <summary>
    /// Telecharge et installe la mise a jour (sans redemarrer). progress : 0 a 100.
    /// En cas d'empreinte differente ou d'erreur, rien n'est remplace.
    /// </summary>
    public static async Task InstallAsync(UpdateInfo u, IProgress<int> progress = null, CancellationToken ct = default)
    {
        if (!CanSelfUpdate(u)) throw new InvalidOperationException("Self-update not possible here.");
        TryDelete(NewPath);

        // 1. telechargement a cote de l'exe (meme disque : le remplacement est un simple renommage)
        using (var resp = await http.GetAsync(u.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? u.Size;
            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using var dst = new FileStream(NewPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920);
            var buf = new byte[81920];
            long done = 0; int read, last = -1;
            while ((read = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, read), ct);
                done += read;
                int pct = total > 0 ? (int)(done * 100 / total) : 0;
                if (pct != last) { last = pct; progress?.Report(pct); }
            }
        }

        // 2. verification : taille et empreinte SHA-256 annoncees par GitHub
        var info = new FileInfo(NewPath);
        if (u.Size > 0 && info.Length != u.Size) { TryDelete(NewPath); throw new InvalidDataException($"Downloaded size {info.Length} instead of {u.Size}."); }
        string sha;
        await using (var fs = File.OpenRead(NewPath)) sha = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct));
        if (!string.Equals(sha, u.Sha256, StringComparison.OrdinalIgnoreCase)) { TryDelete(NewPath); throw new InvalidDataException("SHA-256 mismatch: the download is not the published file."); }

        // 3. remplacement : l'exe en cours est renomme (autorise par Windows), le nouveau prend sa place
        TryDelete(OldPath);
        File.Move(ExePath, OldPath);
        try { File.Move(NewPath, ExePath); }
        catch { File.Move(OldPath, ExePath); throw; } // on remet l'ancien si quelque chose bloque
        Settings.LogLine($"Mise a jour installee : {Current} -> {u.Version} ({u.AssetName}).");
    }

    /// <summary>Au demarrage : supprime l'ancien exe laisse par une mise a jour.</summary>
    public static void CleanupOld()
    {
        if (string.IsNullOrEmpty(ExePath)) return;
        TryDelete(OldPath);
        TryDelete(NewPath);
    }

    static void TryDelete(string p)
    {
        try { if (File.Exists(p)) File.Delete(p); } catch { }
    }
}
