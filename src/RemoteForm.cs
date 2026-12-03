namespace LazyScreen;

/// <summary>Fenetre "Telecommande telephone" : activation, QR code d'appairage, telephones autorises.</summary>
public class RemoteForm : DarkForm
{
    readonly App app;
    readonly Point near;
    string pairingUrl;
    DateTime pairingExpires;
    readonly System.Windows.Forms.Timer timer = new() { Interval = 1000 };
    TextLabel countdown;
    bool placed;

    public RemoteForm(App app, Point near)
    {
        this.app = app;
        this.near = near;
        S = Theme.ScaleAt(near);
        Text = L.T("LazyScreen – Phone remote", "LazyScreen – Télécommande téléphone");
        AppWindow = true;
        timer.Tick += (_, _) => Tick();
        if (app.Remote != null) app.Remote.DevicesChanged += OnDevicesChanged;
        // premier telephone : on affiche directement le QR code
        if (app.Settings.RemoteEnabled && app.Remote?.Running == true && app.Settings.RemoteDevices.Count == 0) StartPairing();
        Rebuild();
    }

    void OnDevicesChanged()
    {
        if (IsDisposed) return;
        BeginInvoke(() => { pairingUrl = null; Rebuild(); });
    }

    void StartPairing()
    {
        if (app.Remote == null || !app.Remote.Running) return;
        pairingUrl = app.Remote.CreatePairing();
        pairingExpires = DateTime.Now.AddMinutes(5);
        timer.Start();
    }

    void Tick()
    {
        if (pairingUrl == null) { timer.Stop(); return; }
        var left = pairingExpires - DateTime.Now;
        if (left <= TimeSpan.Zero) { pairingUrl = null; app.Remote?.CancelPairing(); timer.Stop(); Rebuild(); return; }
        if (countdown != null) countdown.Text = L.T($"Valid for {left:m\\:ss}", $"Valable encore {left:m\\:ss}");
    }

    void Rebuild()
    {
        SuspendLayout();
        foreach (Control c in Controls.Cast<Control>().ToList()) c.Dispose();
        Controls.Clear();
        countdown = null;

        int W = P(520), pad = P(24), inner = W - 2 * pad;
        int y = pad;

        AddLabel("", Theme.IconFont(24 * S), Theme.Accent, pad, y + P(3)); // telephone
        AddLabel(L.T("Phone remote", "Télécommande téléphone"), Theme.SemiBold(20 * S), Theme.Text, pad + P(40), y);
        var close = new DarkButton
        {
            S = S, Glyph = Theme.GClose, Kind = ButtonKind.Ghost, Flat = true, GlyphSize = 14,
            Location = new Point(W - pad - P(30), y - P(4)), Size = new Size(P(34), P(34)),
        };
        close.Click += (_, _) => Close();
        Controls.Add(close);
        y += P(44);

        y = AddText(L.T("Control your screens, profiles, sound and power from your phone's browser, on the same Wi-Fi. No app to install.",
                     "Pilotez écrans, profils, son et énergie depuis le navigateur de votre téléphone, sur le même Wi-Fi. Aucune appli à installer."),
                 pad, y, inner, Theme.TextDim, 14);
        y += P(12);

        bool on = app.Settings.RemoteEnabled;
        bool running = app.Remote?.Running == true;
        var toggle = new DarkButton
        {
            S = S, Kind = on ? ButtonKind.Normal : ButtonKind.Accent, Glyph = Theme.GPower, TextSize = 15,
            Text = on ? L.T("Phone remote is on", "La télécommande est activée") : L.T("Turn on the phone remote", "Activer la télécommande"),
            SubText = on ? L.T("Click to turn it off", "Cliquez pour la désactiver") : L.T("Windows may ask you to allow LazyScreen on private networks: say yes", "Windows peut demander d'autoriser LazyScreen sur les réseaux privés : acceptez"),
            Selected = on,
            Location = new Point(pad, y), Size = new Size(inner, P(60)),
        };
        toggle.Click += (_, _) =>
        {
            bool ok = app.SetRemoteEnabled(!app.Settings.RemoteEnabled);
            pairingUrl = null;
            if (app.Settings.RemoteEnabled)
            {
                app.Remote.DevicesChanged -= OnDevicesChanged;
                app.Remote.DevicesChanged += OnDevicesChanged;
                if (ok && app.Settings.RemoteDevices.Count == 0) StartPairing();
            }
            Rebuild();
        };
        Controls.Add(toggle);
        y += P(60) + P(14);

        if (on && !running)
        {
            y = AddText(L.T("Could not start the remote: ", "Impossible de démarrer la télécommande : ") + app.Remote?.LastError, pad, y, inner, Theme.Danger, 13);
            y += P(10);
        }

        if (on && running)
        {
            if (pairingUrl != null)
            {
                // ---- QR code
                int qrSize = P(220);
                var pic = new PictureBox
                {
                    Image = Scale(QrCode.FromText(pairingUrl), qrSize), SizeMode = PictureBoxSizeMode.Normal,
                    Location = new Point(pad, y), Size = new Size(qrSize, qrSize), BackColor = Color.White,
                };
                Controls.Add(pic);
                int tx = pad + qrSize + P(18), tw = inner - qrSize - P(18);
                int ty = y + P(4);
                AddLabel(L.T("Add a phone", "Ajouter un téléphone"), Theme.SemiBold(16 * S), Theme.Text, tx, ty);
                ty += P(30);
                ty = AddText(L.T("1. Open your phone's camera and scan this code.\n2. Open the link.\n3. Click \"Allow\" here on the PC.",
                              "1. Ouvrez l'appareil photo du téléphone et scannez ce code.\n2. Ouvrez le lien.\n3. Cliquez sur « Autoriser » ici, sur le PC."),
                          tx, ty, tw, Theme.TextDim, 13);
                ty += P(8);
                countdown = AddLabel("", Theme.UiFont(12.5f * S), Theme.TextDisabled, tx, ty, tw, P(20));
                Tick();
                ty += P(26);
                var cancel = new DarkButton
                {
                    S = S, Text = L.T("Cancel", "Annuler"), Kind = ButtonKind.Ghost, Centered = true, TextSize = 13,
                    Location = new Point(tx, ty), Size = new Size(P(120), P(38)),
                };
                cancel.Click += (_, _) => { pairingUrl = null; app.Remote?.CancelPairing(); Rebuild(); };
                Controls.Add(cancel);
                y += qrSize + P(10);
                y = AddText(L.T("Tip: once open on the phone, use \"Add to Home screen\" in the browser menu.",
                             "Astuce : une fois la page ouverte, utilisez « Ajouter à l'écran d'accueil » dans le menu du navigateur."),
                         pad, y, inner, Theme.TextDisabled, 12.5f);
                y += P(14);
            }
            else
            {
                var add = new DarkButton
                {
                    S = S, Text = L.T("Add a phone", "Ajouter un téléphone"), SubText = L.T("shows a QR code to scan", "affiche un QR code à scanner"),
                    Glyph = Theme.GAdd, Location = new Point(pad, y), Size = new Size(inner, P(54)),
                };
                add.Click += (_, _) => { StartPairing(); Rebuild(); };
                Controls.Add(add);
                y += P(54) + P(14);
            }

            // ---- telephones autorises
            AddLabel(L.T("ALLOWED PHONES", "TÉLÉPHONES AUTORISÉS"), Theme.SemiBold(11.5f * S), Theme.TextDim, pad + P(2), y);
            y += P(24);
            if (app.Settings.RemoteDevices.Count == 0)
            {
                y = AddText(L.T("None yet.", "Aucun pour l'instant."), pad + P(2), y, inner, Theme.TextDisabled, 13);
                y += P(8);
            }
            foreach (var d in app.Settings.RemoteDevices.ToList())
            {
                var card = new CardPanel { S = S, Location = new Point(pad, y), Size = new Size(inner, P(56)), Fill = Theme.Surface };
                string seen = d.LastSeen is DateTime ls ? L.T($"last used {ls:g}", $"utilisé le {ls:g}") : "";
                var dev = d;
                card.PaintContent = g =>
                {
                    using var gf = Theme.IconFont(18 * S);
                    TextRenderer.DrawText(g, "", gf, new Point(P(14), P(18)), Theme.Text, TextFormatFlags.NoPadding);
                    using var nf = Theme.UiFont(14 * S, FontStyle.Bold);
                    using var sf = Theme.UiFont(12 * S);
                    TextRenderer.DrawText(g, dev.Name, nf, new Rectangle(P(46), P(9), inner - P(170), P(20)), Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                    TextRenderer.DrawText(g, L.T($"added {dev.Added:d}", $"ajouté le {dev.Added:d}") + (seen != "" ? " · " + seen : ""), sf,
                        new Rectangle(P(46), P(31), inner - P(170), P(18)), Theme.TextDim, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                };
                var remove = new DarkButton
                {
                    S = S, Text = L.T("Remove", "Retirer"), Kind = ButtonKind.Danger, TextSize = 12, Centered = true,
                    Location = new Point(inner - P(112), P(9)), Size = new Size(P(100), P(38)),
                };
                remove.Click += (_, _) =>
                {
                    app.Settings.RemoteDevices.Remove(dev);
                    app.Settings.Save();
                    Rebuild();
                };
                card.Controls.Add(remove);
                Controls.Add(card);
                y += P(56) + P(8);
            }
            y += P(6);
            y = AddText(L.T($"Phone and PC must be on the same Wi-Fi. Address: {app.Remote.BaseUrl()}",
                         $"Le téléphone et le PC doivent être sur le même Wi-Fi. Adresse : {app.Remote.BaseUrl()}"),
                     pad, y, inner, Theme.TextDisabled, 12.5f);
        }

        ClientSize = new Size(W, y + pad);
        ResumeLayout();
        if (!placed) { PlaceNear(near, center: true); placed = true; }
        Invalidate(true);
    }

    int AddText(string text, int x, int y, int w, Color color, float size)
    {
        var f = Theme.UiFont(size * S);
        var sz = TextRenderer.MeasureText(text, f, new Size(w, 0), TextFormatFlags.WordBreak);
        AddLabel(text, f, color, x, y, w, sz.Height + P(4));
        return y + sz.Height + P(4);
    }

    static Bitmap Scale(QrCode qr, int size)
    {
        int modules = qr.Size + 8;
        int ppm = Math.Max(1, size / modules);
        using var small = qr.ToBitmap(ppm);
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
        int off = (size - small.Width) / 2;
        g.DrawImage(small, off, off, small.Width, small.Height);
        return bmp;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Native.ForceForeground(Handle);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        timer.Stop();
        timer.Dispose();
        if (app.Remote != null) app.Remote.DevicesChanged -= OnDevicesChanged;
        base.OnFormClosed(e);
    }
}
