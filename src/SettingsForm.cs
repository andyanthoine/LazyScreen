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

    /// <summary>
    /// Reconstruit la fenetre a la taille normale de l'ecran, puis la reduit seulement si elle ne tient pas en hauteur :
    /// replier des rubriques la fait donc retrouver une taille plus grande, comme la fenetre principale.
    /// </summary>
    public void Rebuild()
    {
        scaleOverride = null;
        BuildContent();
    }

    void BuildContent()
    {
        var at = placed ? new Point(Left + Width / 2, Top + Height / 2) : near;
        S = scaleOverride ?? Theme.ScaleAt(at);
        if (S <= 0.1f) S = 1f;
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

        // ---- rubriques, dans l'ordre choisi ; clic sur un titre = replier, clic droit = deplacer
        foreach (var part in st.OrderedSettingsSections())
        {
            switch (part)
            {
                case "general":
                {
                    if (Header("general", L.T("GENERAL", "GÉNÉRAL"), L.LangName, ref y, pad, inner)) break;
            AddLabel(L.T("Language", "Langue"), Theme.UiFont(14 * S), Theme.Text, pad + P(4), y);
            y += P(26);
            int perRow = 4, lw = (inner - gap * (perRow - 1)) / perRow;
            for (int li = 0; li < L.Languages.Length; li++)
            {
                var (code, label) = L.Languages[li];
                bool on = code == L.Lang;
                var b = new DarkButton
                {
                    S = S, Text = label, Selected = on, Centered = true, TextSize = 12.5f,
                    Location = new Point(pad + li % perRow * (lw + gap), y + li / perRow * (P(38) + P(6))), Size = new Size(lw, P(38)),
                };
                if (!on) b.Click += (_, _) => { app.SetLanguage(code); Rebuild(); };
                Controls.Add(b);
            }
            y += (L.Languages.Length + perRow - 1) / perRow * (P(38) + P(6)) + P(8);

            y = Check(L.T("Start with Windows", "Lancer avec Windows"),
                      L.T("The tray icon, hot corner and rescue gesture are always ready.", "L'icône près de l'horloge, le coin actif et le geste de secours sont toujours prêts."),
                      Settings.StartWithWindows, v => { try { Settings.StartWithWindows = v; } catch { } }, pad, y, inner);
            string hc = Secs(st.HotCornerDelayMs);
            y = Check(L.T("Hot corner", "Coin actif"),
                      L.F("Keep the mouse in the top-left corner of a screen for {0} s to open LazyScreen.", "Gardez la souris {0} s dans le coin haut-gauche d'un écran pour ouvrir LazyScreen.", hc),
                      st.HotCorner, v => { st.HotCorner = v; st.Save(); Rebuild(); }, pad, y, inner);
            y = DelayRow(L.T("Open after", "Ouvrir après"), new[] { 300, 500, 1000, 2000, 3000, 5000, 10000 },
                         st.HotCornerDelayMs, v => { st.HotCornerDelayMs = v; st.Save(); Rebuild(); }, pad, y, inner, st.HotCorner);

            string rg = Secs(st.RescueDelayMs);
            y = Check(L.T("Rescue gesture", "Geste de secours"),
                      L.F("Keep the mouse in that corner for {0} s to turn every screen back on.", "Gardez la souris {0} s dans ce coin pour rallumer tous les écrans.", rg) +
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

                    break;
                }
                case "sections":
                {
                    int shownCount = Settings.AllSections.Count(k => !st.HiddenSections.Contains(k));
                    if (Header("sections", L.T("SECTIONS (SHOWN AND ORDER)", "SECTIONS (AFFICHAGE ET ORDRE)"),
                               L.F("{0} of {1} shown", "{0} affichée(s) sur {1}", shownCount, Settings.AllSections.Length), ref y, pad, inner)) break;
            var names = new Dictionary<string, string>
            {
                ["profiles"] = L.T("Profiles", "Profils"), ["screens"] = L.T("Screens", "Écrans"), ["sound"] = L.T("Sound", "Son"),
                ["power"] = L.T("Power", "Énergie"), ["windows"] = L.T("Windows", "Fenêtres"),
            };
            var order = st.OrderedSections();
            int arrowW = P(40), rowH = P(36), labelW = inner - 2 * (arrowW + gap);
            for (int i = 0; i < order.Count; i++)
            {
                var key = order[i];
                bool shown = !st.HiddenSections.Contains(key);
                var b = new DarkButton
                {
                    S = S, Text = names[key], Selected = shown, TextSize = 12.5f,
                    Glyph = shown ? Theme.GCheck : "", GlyphSize = 12,
                    Location = new Point(pad, y), Size = new Size(labelW, rowH),
                };
                b.Click += (_, _) =>
                {
                    if (shown) st.HiddenSections.Add(key); else st.HiddenSections.Remove(key);
                    st.Save();
                    app.RefreshPopup();
                    Rebuild();
                };
                Controls.Add(b);

                void Arrow(string glyph, string how, bool enabled, int x, string tip)
                {
                    var a = new DarkButton
                    {
                        S = S, Glyph = glyph, GlyphSize = 12, Kind = ButtonKind.Ghost, Enabled = enabled,
                        Location = new Point(x, y), Size = new Size(arrowW, rowH),
                    };
                    a.Click += (_, _) =>
                    {
                        if (!st.MoveSection(key, how)) return;
                        st.Save();
                        app.RefreshPopup();
                        Rebuild();
                    };
                    Controls.Add(a);
                }
                Arrow("", "up", i > 0, pad + labelW + gap, L.T("Move up", "Monter"));
                Arrow("", "down", i < order.Count - 1, pad + labelW + gap + arrowW + gap, L.T("Move down", "Descendre"));
                y += rowH + P(4);
            }
            y += P(4);
            string tip = L.T("Click a section to show or hide it, the arrows to move it (window and phone). Tip: click any section title to collapse it, right-click it to move it, here too.",
                         "Cliquez sur une section pour l'afficher ou la masquer, sur les flèches pour la déplacer (fenêtre et téléphone). Astuce : clic sur un titre pour le replier, clic droit pour le déplacer, ici aussi.");
            using (var tf = Theme.UiFont(12 * S))
            {
                int tipH = TextRenderer.MeasureText(tip, tf, new Size(inner - P(8), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height + P(4);
                AddLabel(tip, Theme.UiFont(12 * S), Theme.TextDim, pad + P(4), y, inner, tipH);
                y += tipH + P(18);
            }

                    break;
                }
                case "safety":
                {
                    if (Header("safety", L.T("SAFETY", "SÉCURITÉ"),
                               st.ConfirmSeconds > 0 ? L.F("on · {0} s", "activée · {0} s", st.ConfirmDelay) : L.T("off", "désactivée"), ref y, pad, inner)) break;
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

                    break;
                }
                case "remote":
                {
                    if (Header("remote", L.T("PHONE REMOTE", "TÉLÉCOMMANDE TÉLÉPHONE"),
                               st.RemoteEnabled ? L.T("on", "activée") : L.T("off", "désactivée"), ref y, pad, inner)) break;
            int phones = st.RemoteDevices.Count;
            var remote = new DarkButton
            {
                S = S, Text = L.T("Phone remote…", "Télécommande téléphone…"), Glyph = "",
                SubText = st.RemoteEnabled
                    ? L.F("On · {0} phone(s) allowed", "Activée · {0} téléphone(s) autorisé(s)", phones)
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
            y = Check(L.T("Lock, sleep, restart or shut down the PC from the phone", "Verrouiller, mettre en veille ou éteindre le PC à distance"),
                      L.F("Adds a \"PC\" section on the phone. Each action needs a second tap, then waits {0} s with a Cancel button on the PC and on the phone.", "Ajoute une section « PC » sur le téléphone. Chaque action demande un second appui, puis attend {0} s avec un bouton Annuler sur le PC et sur le téléphone.", PcPower.Delay),
                      st.RemotePcPower, v => { st.RemotePcPower = v; st.Save(); }, pad, y, inner);
            y += P(10);

                    break;
                }
                case "support":
                {
                    if (Header("support", L.T("SUPPORT AND INFO", "SOUTIEN ET INFOS"),
                               "v" + (typeof(App).Assembly.GetName().Version?.ToString(3) ?? ""), ref y, pad, inner)) break;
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
            // mises a jour
            var upd = app.AvailableUpdate;
            var updBtn = new DarkButton
            {
                S = S, Glyph = "", Location = new Point(pad, y), Size = new Size(inner, P(52)),
                Kind = upd != null ? ButtonKind.Accent : ButtonKind.Ghost,
                Text = upd != null ? L.F("Update to version {0}", "Mettre à jour en version {0}", upd.Version.ToString(3)) : L.T("Check for updates", "Rechercher une mise à jour"),
                SubText = app.Updating ? L.T("Downloading…", "Téléchargement…")
                        : app.UpdateStatus ?? L.F("Version {0}", "Version {0}", Updater.Current.ToString(3)),
                Enabled = !app.Updating,
            };
            updBtn.Click += async (_, _) =>
            {
                if (app.AvailableUpdate != null) { app.StartUpdate(new Point(Left + Width / 2, Top + Height / 3)); return; }
                updBtn.SubText = L.T("Checking…", "Vérification…"); updBtn.Enabled = false; updBtn.Invalidate();
                try { await app.CheckForUpdatesAsync(manual: true); }
                catch (Exception ex) { if (!IsDisposed) DarkDialog.Error(Native.CursorPos(), ex, L.T("Could not reach GitHub. ", "GitHub est injoignable. ")); }
                if (!IsDisposed) Rebuild();
            };
            Controls.Add(updBtn);
            y += P(52) + gap;
            y = Check(L.T("Check for updates automatically", "Rechercher les mises à jour automatiquement"),
                      L.T("Once a day, LazyScreen asks GitHub for the latest version and tells you when there is a new one. Nothing personal is sent.",
                          "Une fois par jour, LazyScreen demande à GitHub la dernière version et vous prévient s'il y en a une nouvelle. Rien de personnel n'est envoyé."),
                      st.CheckUpdates, v => { st.CheckUpdates = v; st.Save(); }, pad, y, inner);
            y += P(4);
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
                SubText = L.T("for a bug report", "pour un rapport de bug"), Glyph = "\uE8C8",
                Kind = ButtonKind.Ghost, Location = new Point(pad, y), Size = new Size(half, P(52)),
            };
            diag.Click += (_, _) => DarkDialog.CopyDiagnostic(Native.CursorPos());
            Controls.Add(diag);
            var log = new DarkButton
            {
                S = S, Text = L.T("Show log", "Voir le journal"), SubText = "log.txt", Glyph = "",
                Kind = ButtonKind.Ghost, Location = new Point(pad + half + gap, y), Size = new Size(half, P(52)),
            };
            log.Click += (_, _) =>
            {
                try
                {
                    string f = Path.Combine(Settings.DataFolder, "log.txt");
                    if (!File.Exists(f)) Settings.LogLine("Journal ouvert depuis les reglages.");
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(f) { UseShellExecute = true });
                }
                catch (Exception ex) { DarkDialog.Error(Native.CursorPos(), ex); }
            };
            Controls.Add(log);
            y += P(52) + P(18);

                    break;
                }
            }
        }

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
        int maxH = (int)(Native.MonitorInfoAt(at).rcWork.Height * 0.94);
        ResumeLayout();
        if (maxH >= 300 && ClientSize.Height > maxH && S > 0.7f)
        {
            float target = Math.Max(0.6f, S * maxH / ClientSize.Height);
            if (target < S - 0.01f) { scaleOverride = target; BuildContent(); return; }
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

    static string Secs(int ms) => (ms / 1000.0).ToString("0.#", L.Culture);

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

    /// <summary>Titre de rubrique : clic = replier / deplier, clic droit = deplacer. Renvoie true si la rubrique est repliee.</summary>
    bool Header(string key, string title, string summary, ref int y, int pad, int width)
    {
        bool collapsed = app.Settings.SettingsCollapsed.Contains(key);
        var h = new SectionHeader(title, summary, collapsed, S)
        {
            Location = new Point(pad - P(2), y - P(2)), Size = new Size(width, P(24)),
        };
        h.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && h.ClientRectangle.Contains(e.Location)) BeginInvoke(() => ToggleCollapsed(key));
            else if (e.Button == MouseButtons.Right) ShowMoveMenu(key, h, e.Location);
        };
        Controls.Add(h);
        y += collapsed ? P(32) : P(28);
        return collapsed;
    }

    void ToggleCollapsed(string key)
    {
        var list = app.Settings.SettingsCollapsed;
        if (!list.Remove(key)) list.Add(key);
        app.Settings.Save();
        Rebuild();
        KeepOnScreen();
    }

    void ShowMoveMenu(string key, Control owner, Point at)
    {
        var st = app.Settings;
        var order = st.OrderedSettingsSections();
        int i = order.IndexOf(key), last = order.Count - 1;
        bool collapsed = st.SettingsCollapsed.Contains(key);
        var menu = DarkMenuRenderer.CreateMenu(S);
        void Move(string how) { if (st.MoveSettingsSection(key, how)) { st.Save(); Rebuild(); KeepOnScreen(); } }
        menu.Items.Add(new ToolStripMenuItem(L.T("Move up", "Monter"), null, (_, _) => Move("up")) { Enabled = i > 0 });
        menu.Items.Add(new ToolStripMenuItem(L.T("Move down", "Descendre"), null, (_, _) => Move("down")) { Enabled = i < last });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem(L.T("Move to the top", "Tout en haut"), null, (_, _) => Move("top")) { Enabled = i > 0 });
        menu.Items.Add(new ToolStripMenuItem(L.T("Move to the bottom", "Tout en bas"), null, (_, _) => Move("bottom")) { Enabled = i < last });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(collapsed ? L.T("Expand", "Déplier") : L.T("Collapse", "Replier"), null, (_, _) => ToggleCollapsed(key));
        menu.Items.Add(L.T("Collapse all the others", "Replier toutes les autres"), null, (_, _) =>
        {
            st.SettingsCollapsed = Settings.AllSettingsSections.Where(k => k != key).ToList();
            st.Save();
            Rebuild();
            KeepOnScreen();
        });
        menu.Items.Add(L.T("Expand all", "Tout déplier"), null, (_, _) =>
        {
            st.SettingsCollapsed = new();
            st.Save();
            Rebuild();
            KeepOnScreen();
        });
        menu.Closed += (_, _) => BeginInvoke(() => menu.Dispose());
        menu.Show(owner, at);
    }

    /// <summary>Apres avoir replie / deplie : le haut de la fenetre ne bouge pas, mais elle reste dans l'ecran.</summary>
    void KeepOnScreen()
    {
        var wa = Native.MonitorInfoAt(new Point(Left + Width / 2, Top + Height / 2)).rcWork.ToRectangle();
        Location = new Point(Math.Max(wa.Left, Math.Min(Left, wa.Right - Width)), Math.Max(wa.Top, Math.Min(Top, wa.Bottom - Height)));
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
