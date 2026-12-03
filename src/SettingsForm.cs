namespace LazyScreen;

/// <summary>Fenetre des reglages (roue dentee) : cases a cocher et choix, au lieu d'un menu deroulant.</summary>
public class SettingsForm : DarkForm
{
    readonly App app;
    readonly Point near;
    bool placed;

    const string GBoxOn = "";  // case cochee
    const string GBoxOff = ""; // case vide

    public SettingsForm(App app, Point near)
    {
        this.app = app;
        this.near = near;
        AppWindow = true;
        Rebuild();
    }

    public void Rebuild()
    {
        S = scaleOverride ?? Theme.ScaleAt(near);
        Text = L.T("LazyScreen – Settings", "LazyScreen – Réglages");
        SuspendLayout();
        foreach (Control c in Controls.Cast<Control>().ToList()) c.Dispose();
        Controls.Clear();

        var st = app.Settings;
        int W = P(540), pad = P(24), inner = W - 2 * pad, gap = P(8);
        int y = pad;

        // ---- en-tete
        AddLabel(Theme.GSettings, Theme.IconFont(22 * S), Theme.Accent, pad, y + P(4));
        AddLabel(L.T("Settings", "Réglages"), Theme.SemiBold(20 * S), Theme.Text, pad + P(38), y);
        var close = new DarkButton
        {
            S = S, Glyph = Theme.GClose, Kind = ButtonKind.Ghost, Flat = true, GlyphSize = 14,
            Location = new Point(W - pad - P(30), y - P(4)), Size = new Size(P(34), P(34)),
        };
        close.Click += (_, _) => Close();
        Controls.Add(close);
        y += P(48);

        // ---- general
        y = Section(L.T("GENERAL", "GÉNÉRAL"), y, pad);
        AddLabel(L.T("Language", "Langue"), Theme.UiFont(14 * S), Theme.Text, pad + P(4), y + P(11));
        int lw = P(130), lx = pad + inner - 2 * lw - gap;
        foreach (var (code, label, i) in new[] { ("en", "English", 0), ("fr", "Français", 1) })
        {
            bool on = (code == "fr") == L.Fr;
            var b = new DarkButton
            {
                S = S, Text = label, Selected = on, Centered = true, TextSize = 13,
                Location = new Point(lx + i * (lw + gap), y), Size = new Size(lw, P(40)),
            };
            if (!on) b.Click += (_, _) => { app.SetLanguage(code); Rebuild(); };
            Controls.Add(b);
        }
        y += P(40) + gap + P(4);

        y = Check(L.T("Start with Windows", "Lancer avec Windows"),
                  L.T("The tray icon, hot corner and rescue gesture are always ready.", "L'icône près de l'horloge, le coin actif et le geste de secours sont toujours prêts."),
                  Settings.StartWithWindows, v => { try { Settings.StartWithWindows = v; } catch { } }, pad, y, inner);
        string hc = Secs(st.HotCornerDelayMs);
        y = Check(L.T("Hot corner", "Coin actif"),
                  L.T($"Keep the mouse in the top-left corner of a screen for {hc} s to open LazyScreen.",
                      $"Gardez la souris {hc} s dans le coin haut-gauche d'un écran pour ouvrir LazyScreen."),
                  st.HotCorner, v => { st.HotCorner = v; st.Save(); Rebuild(); }, pad, y, inner);
        y = DelayRow(L.T("Open after", "Ouvrir après"), new[] { 300, 500, 1000, 2000, 3000, 5000, 10000 },
                     st.HotCornerDelayMs, v => { st.HotCornerDelayMs = v; st.Save(); Rebuild(); }, pad, y, inner, st.HotCorner);

        string rg = Secs(st.RescueDelayMs);
        y = Check(L.T("Rescue gesture", "Geste de secours"),
                  L.T($"Keep the mouse in that corner for {rg} s to turn every screen back on.",
                      $"Gardez la souris {rg} s dans ce coin pour rallumer tous les écrans.") +
                  (st.RescueDelayMs != st.RescueGestureMs ? L.T(" (always at least 1 s after the hot corner)", " (toujours au moins 1 s après le coin actif)") : ""),
                  st.EmergencyGesture, v => { st.EmergencyGesture = v; st.Save(); Rebuild(); }, pad, y, inner);
        y = DelayRow(L.T("Rescue after", "Secours après"), new[] { 2000, 3000, 5000, 10000, 15000, 20000, 30000 },
                     st.RescueGestureMs, v => { st.RescueGestureMs = v; st.Save(); Rebuild(); }, pad, y, inner, st.EmergencyGesture);
        var desk = new DarkButton
        {
            S = S, Text = L.T("Create the desktop icon", "Créer l'icône sur le bureau"), Glyph = Theme.GPin, Kind = ButtonKind.Ghost, TextSize = 13,
            Location = new Point(pad, y), Size = new Size(inner, P(42)),
        };
        desk.Click += (_, _) =>
        {
            try
            {
                Settings.CreateDesktopShortcut("LazyScreen", "", L.T("Switch screens easily", "Changer d'écran facilement"));
                desk.Text = L.T("Desktop icon created ✓", "Icône créée sur le bureau ✓");
                desk.Invalidate();
            }
            catch { }
        };
        Controls.Add(desk);
        y += P(42) + P(18);

        // ---- securite
        y = Section(L.T("SAFETY", "SÉCURITÉ"), y, pad);
        y = Check(L.T("Ask \"Keep these settings?\" after risky changes", "Demander « Garder cette configuration ? » après un changement risqué"),
                  L.T("Turning a screen off, applying a profile or changing the resolution. Without an answer, the previous setup comes back.",
                      "Couper un écran, appliquer un profil, changer la définition. Sans réponse, l'ancienne configuration revient."),
                  st.ConfirmSeconds > 0, v =>
                  {
                      if (v) st.ConfirmSeconds = st.LastConfirmSeconds > 0 ? st.LastConfirmSeconds : 15;
                      else { if (st.ConfirmSeconds > 0) st.LastConfirmSeconds = st.ConfirmSeconds; st.ConfirmSeconds = 0; }
                      st.Save();
                      Rebuild();
                  }, pad, y, inner);

        AddLabel(L.T("Go back after", "Retour après"), Theme.UiFont(13.5f * S), Theme.TextDim, pad + P(4), y + P(10));
        var delays = new[] { 5, 10, 15, 20, 30, 60 };
        int dx = pad + P(130), dw = (inner - P(130) - gap * (delays.Length - 1)) / delays.Length;
        for (int i = 0; i < delays.Length; i++)
        {
            int sec = delays[i];
            bool on = st.ConfirmDelay == sec;
            var b = new DarkButton
            {
                S = S, Text = $"{sec} s", Selected = on, Centered = true, TextSize = 12.5f,
                Location = new Point(dx + i * (dw + gap), y), Size = new Size(dw, P(38)),
            };
            b.Click += (_, _) =>
            {
                st.LastConfirmSeconds = sec;
                if (st.ConfirmSeconds > 0) st.ConfirmSeconds = sec;
                st.Save();
                Rebuild();
            };
            Controls.Add(b);
        }
        y += P(38) + P(20);

        // ---- telecommande
        y = Section(L.T("PHONE REMOTE", "TÉLÉCOMMANDE TÉLÉPHONE"), y, pad);
        int phones = st.RemoteDevices.Count;
        var remote = new DarkButton
        {
            S = S, Text = L.T("Phone remote…", "Télécommande téléphone…"), Glyph = "",
            SubText = st.RemoteEnabled
                ? L.T($"On · {phones} phone(s) allowed", $"Activée · {phones} téléphone(s) autorisé(s)")
                : L.T("Off · control LazyScreen from your phone", "Désactivée · pilotez LazyScreen depuis votre téléphone"),
            Location = new Point(pad, y), Size = new Size(inner, P(54)),
        };
        remote.Click += (_, _) => app.ShowRemoteForm();
        Controls.Add(remote);
        y += P(54) + gap;
        y = Check(L.T("Ask \"Keep these settings?\" on the phone too", "Demander aussi « Garder cette configuration ? » sur le téléphone"),
                  L.T("After turning a screen off or applying a profile from the phone, it shows Keep / Go back with the same countdown.",
                      "Après avoir coupé un écran ou appliqué un profil depuis le téléphone, il affiche Garder / Annuler avec le même délai."),
                  st.RemoteConfirm, v => { st.RemoteConfirm = v; st.Save(); }, pad, y, inner);
        y += P(10);

        // ---- soutien et infos
        y = Section(L.T("SUPPORT AND INFO", "SOUTIEN ET INFOS"), y, pad);
        if (!st.IsSupporter) // appli debloquee : plus rien sur le don
        {
            var sup = new DarkButton
            {
                S = S, Text = L.T("Remove the donation banner…", "Retirer le bandeau de don…"), Glyph = "", GlyphColor = Color.FromArgb(255, 110, 140),
                SubText = L.T("I donated and received a code", "J'ai fait un don et reçu un code"),
                Kind = ButtonKind.Ghost, Location = new Point(pad, y), Size = new Size(inner, P(52)),
            };
            sup.Click += (_, _) => { Close(); app.ShowSupporterDialogPublic(); };
            Controls.Add(sup);
            y += P(52) + gap;
        }
        int half = (inner - gap) / 2;
        var fb = new DarkButton
        {
            S = S, Text = L.T("Send feedback", "Donner mon avis"), SubText = L.T("report a bug, suggest an idea", "bug, idée"), Glyph = "",
            Kind = ButtonKind.Ghost, Location = new Point(pad, y), Size = new Size(half, P(52)),
        };
        fb.Click += (_, _) => App.OpenUrl(App.FeedbackUrl);
        Controls.Add(fb);
        var about = new DarkButton
        {
            S = S, Text = L.T("About LazyScreen", "À propos"), SubText = "v" + (typeof(App).Assembly.GetName().Version?.ToString(3) ?? ""), Glyph = "",
            Kind = ButtonKind.Ghost, Location = new Point(pad + half + gap, y), Size = new Size(half, P(52)),
        };
        about.Click += (_, _) => app.ShowAboutPublic();
        Controls.Add(about);
        y += P(52) + gap;
        var diag = new DarkButton
        {
            S = S, Text = L.T("Copy diagnostic info", "Copier les infos de diagnostic"),
            SubText = L.T("to paste in a bug report: screens, settings, end of the log", "à coller dans un rapport de bug : écrans, réglages, fin du journal"), Glyph = "\uE8C8",
            Kind = ButtonKind.Ghost, Location = new Point(pad, y), Size = new Size(inner, P(52)),
        };
        diag.Click += (_, _) => DarkDialog.CopyDiagnostic(Native.CursorPos());
        Controls.Add(diag);
        y += P(52) + P(18);

        var quit = new DarkButton
        {
            S = S, Text = L.T("Quit LazyScreen", "Quitter LazyScreen"), Glyph = Theme.GPower, Kind = ButtonKind.Danger, Centered = true, TextSize = 13,
            Location = new Point(pad, y), Size = new Size(inner, P(44)),
        };
        quit.Click += (_, _) => { Close(); app.ExitThread(); };
        Controls.Add(quit);
        y += P(44) + pad;

        ClientSize = new Size(W, y);
        // ecran tres zoome : on reduit si la fenetre ne tient pas en hauteur
        int maxH = (int)(Native.MonitorInfoAt(near).rcWork.Height * 0.94);
        ResumeLayout();
        if (maxH >= 300 && ClientSize.Height > maxH && S > 0.7f)
        {
            float target = Math.Max(0.6f, S * maxH / ClientSize.Height);
            if (target < S - 0.01f) { scaleOverride = target; Rebuild(); return; }
        }
        if (!placed) { PlaceNear(near, center: true); placed = true; }
        Invalidate(true);
    }

    float? scaleOverride;

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Native.ForceForeground(Handle);
    }

    static string Secs(int ms) => (ms / 1000.0).ToString("0.#", L.Fr ? new System.Globalization.CultureInfo("fr-FR") : System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Rangee de choix de delai (boutons), sous une case a cocher.</summary>
    int DelayRow(string label, int[] values, int current, Action<int> pick, int x, int y, int w, bool enabled)
    {
        int gap = P(6), lw = P(120);
        AddLabel(label, Theme.UiFont(13 * S), enabled ? Theme.TextDim : Theme.TextDisabled, x + P(44), y + P(9));
        int closest = values.OrderBy(v => Math.Abs(v - current)).First(); // ex. ancien defaut 0,45 s -> 0,5 s
        int bx = x + P(44) + lw, bw = (w - P(44) - lw - gap * (values.Length - 1)) / values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            int v = values[i];
            var b = new DarkButton
            {
                S = S, Text = Secs(v) + " s", Selected = v == closest, Centered = true, TextSize = 12f, Enabled = enabled,
                Location = new Point(bx + i * (bw + gap), y), Size = new Size(bw, P(34)),
            };
            if (v != closest) b.Click += (_, _) => pick(v);
            Controls.Add(b);
        }
        return y + P(34) + P(10);
    }

    int Section(string title, int y, int pad)
    {
        AddLabel(title, Theme.SemiBold(11.5f * S), Theme.TextDim, pad + P(2), y);
        return y + P(26);
    }

    /// <summary>Case a cocher : titre, explication, case a gauche.</summary>
    int Check(string text, string sub, bool on, Action<bool> changed, int x, int y, int w)
    {
        // hauteur selon la longueur de l'explication (1 ou 2 lignes)
        using var sf = Theme.UiFont(12 * S);
        int textW = w - P(14) - P(17) - P(8) - P(14);
        int subH = TextRenderer.MeasureText(sub, sf, new Size(textW, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;
        int h = Math.Max(P(56), P(36) + subH);
        var b = new DarkButton
        {
            S = S, Text = text, SubText = sub, WrapSub = true, Glyph = on ? GBoxOn : GBoxOff, GlyphSize = 17, TextSize = 14,
            GlyphColor = on ? Theme.Accent : Theme.TextDim, Kind = ButtonKind.Ghost, Flat = true,
            Location = new Point(x, y), Size = new Size(w, h),
        };
        b.Click += (_, _) =>
        {
            on = !on;
            b.Glyph = on ? GBoxOn : GBoxOff;
            b.GlyphColor = on ? Theme.Accent : Theme.TextDim;
            b.Invalidate();
            changed(on);
        };
        Controls.Add(b);
        return y + h + P(4);
    }
}
