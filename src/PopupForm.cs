namespace LazyScreen;

/// <summary>La petite fenetre principale, ouverte a l'endroit du clic.</summary>
public class PopupForm : DarkForm
{
    readonly App app;
    readonly Point anchor;
    readonly List<MonitorInfo> monitors;
    readonly MonitorInfo here;
    readonly List<AudioDevice> audio;

    public PopupForm(App app, Point anchor)
    {
        this.app = app;
        this.anchor = anchor;
        S = Theme.ScaleAt(anchor);
        Text = "LazyScreen";
        AppWindow = true;

        monitors = DisplayManager.GetMonitors();
        here = DisplayManager.MonitorAt(monitors, anchor);
        try { audio = AudioManager.GetOutputs(); } catch { audio = new(); }
        try
        {
            plans = PowerManager.GetPlans();
            activePlan = PowerManager.GetActivePlan();
            powerMode = activePlan == PowerManager.Balanced ? PowerManager.GetMode() : null;
            screenOff = PowerManager.GetScreenOff();
            sleep = PowerManager.GetSleep();
        }
        catch { plans = new(); }

        Relayout(anchor);
        if (!PlaceAtSavedPosition()) PlaceNear(anchor);
    }

    readonly List<PowerPlan> plans;
    readonly Guid activePlan;
    readonly Guid? powerMode;
    readonly int screenOff = -1, sleep = -1;

    void ClearControls()
    {
        foreach (Control c in Controls.Cast<Control>().ToList()) c.Dispose();
        Controls.Clear();
    }

    /// <summary>Construit le contenu a l'echelle de l'ecran ; reduit si la fenetre est trop haute (TV a 225 %).</summary>
    void Relayout(Point at)
    {
        S = Theme.ScaleAt(at);
        if (S <= 0.1f) S = 1f;
        ClearControls();
        Build();
        int maxH = (int)(Native.MonitorInfoAt(at).rcWork.Height * 0.94);
        // juste apres un changement d'ecrans, Windows peut donner une zone vide : on ne reduit pas dans ce cas
        if (maxH >= 300 && ClientSize.Height > maxH)
        {
            S = Math.Max(0.6f, S * maxH / ClientSize.Height);
            ClearControls();
            Build();
        }
    }

    DarkButton updateBanner;

    /// <summary>Progression du telechargement de la mise a jour, dans le bandeau.</summary>
    public void ShowUpdateProgress(int pct)
    {
        if (updateBanner == null || updateBanner.IsDisposed) return;
        updateBanner.SubText = L.F("Downloading… {0} %", "Téléchargement… {0} %", pct);
        updateBanner.Invalidate();
    }

    /// <summary>Replie / deplie une section et redessine la fenetre sur place.</summary>
    void ToggleSection(string key)
    {
        var list = app.Settings.CollapsedSections;
        if (!list.Remove(key)) list.Add(key);
        app.Settings.Save();

        var center = new Point(Left + Width / 2, Top + Height / 2);
        SuspendLayout();
        Relayout(center);
        // le haut de la fenetre ne bouge pas ; on reste dans l'ecran
        var wa = Native.MonitorInfoAt(center).rcWork.ToRectangle();
        Location = new Point(Left, Math.Max(wa.Top, Math.Min(Top, wa.Bottom - Height)));
        ResumeLayout();
        Invalidate(true);
    }

    void Build()
    {
        int W = P(600), pad = P(18), inner = W - 2 * pad, gap = P(8);
        int y = P(14);

        // ---------- En-tete
        Controls.Add(Theme.AppLogoBox(P(26), pad - P(2), y + P(2)));
        AddLabel("LazyScreen", Theme.SemiBold(17 * S), Theme.Text, pad + P(30), y + P(2));
        var close = IconButton(Theme.GClose, W - pad - P(34), y, L.T("Close", "Fermer"));
        close.Click += (_, _) => Close();
        var minimize = IconButton("", W - pad - P(72), y, L.T("Minimize", "Réduire"));
        minimize.Click += (_, _) => WindowState = FormWindowState.Minimized;
        var gear = IconButton(Theme.GSettings, W - pad - P(110), y, L.T("Settings", "Réglages"));
        gear.Click += (_, _) => app.ShowSettingsMenu(gear, new Point(0, gear.Height));
        y += P(46);

        // ---------- Mise a jour disponible : bandeau avec bouton
        updateBanner = null;
        if (app.AvailableUpdate is UpdateInfo upd)
        {
            updateBanner = new DarkButton
            {
                S = S, Kind = ButtonKind.Accent, Glyph = "", GlyphSize = 16, TextSize = 13.5f,
                Text = app.Updating ? L.F("Updating to version {0}…", "Mise à jour en version {0}…", upd.Version.ToString(3))
                                    : L.F("Version {0} is available", "La version {0} est disponible", upd.Version.ToString(3)),
                SubText = app.Updating ? L.T("Downloading…", "Téléchargement…")
                        : Updater.CanSelfUpdate(upd) ? L.T("Click to update, LazyScreen restarts by itself", "Cliquez pour mettre à jour, LazyScreen redémarre tout seul")
                                                    : L.T("Click to open the download page", "Cliquez pour ouvrir la page de téléchargement"),
                Location = new Point(pad, y), Size = new Size(inner, P(54)),
                Enabled = !app.Updating,
            };
            updateBanner.Click += (_, _) => app.StartUpdate(new Point(Left + Width / 2, Top + P(80)));
            Controls.Add(updateBanner);
            y += P(54) + P(12);
        }

        // ---------- Gros bouton : cet ecran en principal
        var big = new DarkButton
        {
            S = S, Kind = ButtonKind.Accent, Glyph = Theme.GStarFill, GlyphSize = 20, TextSize = 16,
            Location = new Point(pad, y), Size = new Size(inner, P(62)),
        };
        if (here == null)
        {
            big.Text = L.T("Screen not found", "Écran introuvable"); big.Enabled = false;
        }
        else if (here.Primary)
        {
            big.Text = L.T("This is the main display", "Cet écran est l'écran principal");
            big.SubText = $"{here.Number} · {here.Name}";
            big.Glyph = Theme.GCheck;
            big.Enabled = false;
        }
        else
        {
            big.Text = L.T("Make this the main display", "Mettre cet écran en principal");
            big.SubText = $"{here.Number} · {here.Name}";
            big.Click += (_, _) => app.SetPrimary(here.Key);
        }
        Controls.Add(big);
        y += big.Height + P(18);

        var off = app.Settings.HiddenSections; // sections masquees dans les reglages
        bool hidden;
        int activeCount = monitors.Count(m => m.Active);
        foreach (var sectionKey in app.Settings.OrderedSections())
        {
        if (off.Contains(sectionKey)) continue;

        // ---------- Profils
        if (sectionKey == "profiles")
        {
            y = Section("profiles", L.T("PROFILES", "PROFILS"), app.Settings.Profiles.Count.ToString(), y, pad, inner, out hidden);
            if (!hidden) y = ProfilesSection(y, pad, inner, gap);
        }

        // ---------- Ecrans
        if (sectionKey == "screens")
        {
        int screensHeaderY = y;
        string identifyText = L.T("Identify", "Identifier");
        int identifyW = Math.Max(P(104), DarkButton.NeededWidth(identifyText, Theme.GIdentify, 12, 13, S));
        y = Section("screens", L.T("SCREENS", "ÉCRANS"), L.F("{0} on of {1}", "{0} allumé(s) sur {1}", activeCount, monitors.Count),
            y, pad, inner - identifyW - P(6), out hidden);
        var identify = new DarkButton
        {
            S = S, Text = identifyText, Glyph = Theme.GIdentify, Kind = ButtonKind.Ghost, Flat = true, TextSize = 12, GlyphSize = 13,
            Size = new Size(identifyW, P(26)),
        };
        identify.Location = new Point(W - pad - identify.Width + P(8), screensHeaderY - P(5));
        identify.Click += (_, _) => app.Identify();
        Controls.Add(identify);
        if (!hidden)
        {
            foreach (var m in monitors) y += MonitorCard(m, pad, y, inner, activeCount) + gap;
            y += P(10);
        }
        }

        // ---------- Son
        if (sectionKey == "sound" && audio.Count > 0)
        {
            var cur = audio.FirstOrDefault(a => a.IsDefault);
            y = Section("sound", L.T("SOUND OUTPUT", "SORTIE SON"), cur != null ? Shorten(cur.Name) : null, y, pad, inner, out hidden);
            if (!hidden)
            {
                foreach (var a in audio)
                {
                    var b = new DarkButton
                    {
                        S = S, Text = a.Name, Glyph = a.IsDefault ? Theme.GVolume : "", Selected = a.IsDefault, TextSize = 13,
                        Location = new Point(pad, y), Size = new Size(inner, P(42)),
                    };
                    var id = a.Id;
                    if (!a.IsDefault) b.Click += (_, _) => app.SetAudio(id);
                    Controls.Add(b);
                    y += b.Height + P(6);
                }
                y += P(12);
            }
        }

        // ---------- Energie
        if (sectionKey == "power" && plans.Count > 0)
        {
            y = Section("power", L.T("POWER", "ÉNERGIE"), plans.FirstOrDefault(p => p.Id == activePlan)?.Name, y, pad, inner, out hidden);
            if (!hidden) y = PowerSection(y, pad, inner, gap);
        }

        // ---------- Fenetres
        if (sectionKey == "windows")
        {
        y = Section("windows", L.T("WINDOWS", "FENÊTRES"), null, y, pad, inner, out hidden);
        if (!hidden)
        {
            int half = (inner - gap) / 2;
            var move = new DarkButton
            {
                S = S, Text = L.T("Move a window", "Déplacer une fenêtre"), SubText = L.T("with live previews", "avec aperçus"), Glyph = Theme.GWindows,
                Location = new Point(pad, y), Size = new Size(half, P(54)),
            };
            move.Click += (_, _) => app.OpenWindowPicker(anchor);
            Controls.Add(move);
            var bring = new DarkButton
            {
                S = S, Text = L.T("Bring all here", "Tout ramener ici"), SubText = L.T("every window", "toutes les fenêtres"), Glyph = Theme.GDownload,
                Location = new Point(pad + half + gap, y), Size = new Size(half, P(54)),
            };
            bring.Click += (_, _) => app.BringAllHere(anchor);
            Controls.Add(bring);
            y += P(54) + P(10);
        }
        }
        }
        y += P(4);

        // ---------- Don (masque pour les donateurs qui ont saisi leur code)
        if (!app.Settings.IsSupporter) AddDonateButton(pad, ref y, inner);

        ClientSize = new Size(W, y);
    }

    int ProfilesSection(int y, int pad, int inner, int gap)
    {
        var activeKeys = monitors.Where(m => m.Active).Select(m => m.Key).ToHashSet();
        var currentPrimary = monitors.FirstOrDefault(m => m.Primary)?.Key;
        int half = (inner - gap) / 2;
        int col = 0;
        foreach (var prof in app.Settings.Profiles)
        {
            bool current = prof.Monitors.ToHashSet().SetEquals(activeKeys) && (prof.Primary == null || prof.Primary == currentPrimary);
            var b = new DarkButton
            {
                S = S, Text = prof.Name, SubText = Describe(prof), Glyph = Theme.GPlay, Selected = current,
                Location = new Point(pad + col * (half + gap), y), Size = new Size(half, P(54)),
            };
            var p = prof;
            b.MouseUp += (_, e) =>
            {
                if (e.Button == MouseButtons.Left && b.ClientRectangle.Contains(e.Location)) app.ApplyProfile(p, confirm: true);
                else if (e.Button == MouseButtons.Right) app.ShowProfileMenu(p, b, e.Location);
            };
            Controls.Add(b);
            if (++col == 2) { col = 0; y += P(54) + gap; }
        }
        var add = new DarkButton
        {
            S = S, Text = L.T("Save current setup", "Enregistrer la config actuelle"), Glyph = Theme.GAdd, Kind = ButtonKind.Ghost, TextSize = 13,
            Location = new Point(pad + col * (half + gap), y), Size = new Size(col == 0 ? inner : half, P(54)),
            Centered = col == 0,
        };
        add.Click += (_, _) => app.SaveCurrentAsProfile();
        Controls.Add(add);
        return y + P(54) + P(18);
    }

    int PowerSection(int y, int pad, int inner, int gap)
    {
        // Modes de gestion de l'alimentation (3 par ligne)
        int cols = Math.Min(3, plans.Count);
        int bw = (inner - gap * (cols - 1)) / cols;
        for (int i = 0; i < plans.Count; i++)
        {
            var plan = plans[i];
            bool on = plan.Id == activePlan;
            var b = new DarkButton
            {
                S = S, Text = plan.Name, Glyph = on ? Theme.GCheck : PlanGlyph(plan.Id), Selected = on, TextSize = 12, GlyphSize = 14,
                Location = new Point(pad + (i % cols) * (bw + gap), y), Size = new Size(bw, P(44)),
            };
            if (!on) b.Click += (_, _) => app.SetPowerPlan(plan.Id);
            Controls.Add(b);
            if (i % cols == cols - 1 || i == plans.Count - 1) y += P(44) + gap;
        }

        // Mode d'alimentation de Windows 10 / 11 (seulement avec "Utilisation normale")
        if (powerMode is Guid mode)
        {
            AddLabel(L.T("Power mode", "Mode d'alimentation"), Theme.UiFont(11.5f * S), Theme.TextDim, pad + P(2), y + P(2));
            y += P(22);
            var modes = new[] { PowerManager.ModeEfficiency, PowerManager.ModeBalanced, PowerManager.ModePerformance };
            int mw = (inner - gap * 2) / 3;
            for (int i = 0; i < modes.Length; i++)
            {
                var md = modes[i];
                bool on = md == mode;
                var b = new DarkButton
                {
                    S = S, Text = PowerManager.ModeName(md), Glyph = on ? Theme.GCheck : "", Selected = on, TextSize = 12, GlyphSize = 14,
                    Location = new Point(pad + i * (mw + gap), y), Size = new Size(mw, P(40)),
                };
                if (!on) b.Click += (_, _) => app.SetPowerMode(md);
                Controls.Add(b);
            }
            y += P(40) + gap;
        }

        // Delais : extinction des ecrans, mise en veille
        int half = (inner - gap) / 2;
        var screenBtn = new DarkButton
        {
            S = S, Text = L.T("Turn off screens after", "Éteindre les écrans après"), SubText = PowerManager.TimeoutText(screenOff),
            Glyph = Theme.GMonitor, TextSize = 12, GlyphSize = 15, Kind = ButtonKind.Ghost,
            Location = new Point(pad, y), Size = new Size(half, P(50)),
        };
        screenBtn.Click += (_, _) => app.ShowTimeoutMenu(false, screenOff, screenBtn, new Point(0, screenBtn.Height));
        Controls.Add(screenBtn);
        var sleepBtn = new DarkButton
        {
            S = S, Text = L.T("Put the PC to sleep after", "Mettre en veille après"), SubText = PowerManager.TimeoutText(sleep),
            Glyph = "", TextSize = 12, GlyphSize = 15, Kind = ButtonKind.Ghost,
            Location = new Point(pad + half + gap, y), Size = new Size(half, P(50)),
        };
        sleepBtn.Click += (_, _) => app.ShowTimeoutMenu(true, sleep, sleepBtn, new Point(0, sleepBtn.Height));
        Controls.Add(sleepBtn);
        return y + P(50) + P(18);
    }

    static string PlanGlyph(Guid id) =>
        id == PowerManager.PowerSaver ? ""                                        // feuille
        : id == PowerManager.HighPerformance || id == PowerManager.Ultimate ? "" // eclair
        : "";                                                                     // equilibre

    void AddDonateButton(int pad, ref int y, int inner)
    {
        var donate = new DarkButton
        {
            S = S, Text = L.T("Support LazyScreen", "Soutenir LazyScreen"),
            Glyph = "", GlyphColor = Color.FromArgb(255, 110, 140), Kind = ButtonKind.Ghost, Centered = true, TextSize = 13,
            Location = new Point(pad, y), Size = new Size(inner, P(44)),
        };
        donate.Centered = false;
        donate.GlyphSize = 18;
        donate.Click += (_, _) => app.ShowDonateInfo();
        Controls.Add(donate);
        y += donate.Height + P(16);
    }

    int MonitorCard(MonitorInfo m, int x, int y, int w, int activeCount)
    {
        int h = P(64);
        bool isHere = here != null && m.Key == here.Key;
        var card = new CardPanel
        {
            S = S, Location = new Point(x, y), Size = new Size(w, h),
            Fill = m.Active ? Theme.Surface : Color.FromArgb(33, 34, 40),
            BorderColor = isHere ? Color.FromArgb(70, 110, 190) : null,
        };

        // boutons de droite : largeur selon le texte (allemand, russe... ont des mots plus longs)
        string starText = L.T("Main", "Principal"), powerText = m.Active ? L.T("Turn off", "Couper") : L.T("Turn on", "Allumer");
        int powerW = Math.Max(P(92), Math.Max(DarkButton.NeededWidth(L.T("Turn off", "Couper"), Theme.GPower, 12, 14, S),
                                              DarkButton.NeededWidth(L.T("Turn on", "Allumer"), Theme.GPower, 12, 14, S))); // meme largeur sur toutes les cartes
        int starW = Math.Max(P(104), DarkButton.NeededWidth(starText, Theme.GStarFill, 12, 14, S));
        int powerX = w - P(10) - powerW, starX = powerX - P(6) - starW, hzX = starX - P(6) - P(152);

        string sub = !m.Active ? L.T("Off", "Éteint") : m.Primary ? L.T("Main display", "Écran principal") : L.T("On", "Allumé");
        if (isHere) sub += L.T(" · here", " · ici");

        card.PaintContent = g =>
        {
            using var gf = Theme.IconFont(22 * S);
            TextRenderer.DrawText(g, m.Number.ToString(), Theme.SemiBold(11 * S), new Point(P(30), P(10)), m.Active ? Theme.Accent : Theme.TextDisabled);
            TextRenderer.DrawText(g, Theme.GMonitor, gf, new Point(P(12), (h - P(24)) / 2), m.Active ? Theme.Text : Theme.TextDisabled, TextFormatFlags.NoPadding);
            using var nf = Theme.UiFont(14 * S, FontStyle.Bold);
            using var sf = Theme.UiFont(12 * S);
            int tx = P(50), tw = hzX - tx - P(4);
            TextRenderer.DrawText(g, m.Name, nf, new Rectangle(tx, P(13), tw, P(20)), m.Active ? Theme.Text : Theme.TextDim,
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            TextRenderer.DrawText(g, sub, sf, new Rectangle(tx, P(35), tw, P(18)), isHere ? Color.FromArgb(140, 175, 240) : Theme.TextDim,
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        };

        int bh = P(40), by = (h - bh) / 2;
        if (m.Active && m.RefreshHz > 0)
        {
            var hz = new DarkButton
            {
                S = S, Text = $"{m.Bounds.Width}×{m.Bounds.Height}", SubText = m.RefreshText, Glyph = "",
                TextSize = 12, GlyphSize = 10, Kind = ButtonKind.Ghost,
                Location = new Point(hzX, by), Size = new Size(P(152), bh),
            };
            hz.Click += (_, _) => app.ShowModeMenu(m, hz, new Point(0, hz.Height));
            card.Controls.Add(hz);
        }
        var star = new DarkButton
        {
            S = S, Text = starText, Glyph = m.Primary ? Theme.GStarFill : Theme.GStar, Selected = m.Primary, TextSize = 12, GlyphSize = 14,
            Kind = ButtonKind.Ghost, Location = new Point(starX, by), Size = new Size(starW, bh),
            Enabled = m.Active && !m.Primary,
        };
        if (m.Primary) star.Enabled = true; // affichage "selectionne" sans action
        star.Click += (_, _) => { if (m.Active && !m.Primary) app.SetPrimary(m.Key); };
        card.Controls.Add(star);

        var power = new DarkButton
        {
            S = S, Text = powerText, Glyph = Theme.GPower, TextSize = 12, GlyphSize = 14,
            Kind = m.Active ? ButtonKind.Danger : ButtonKind.Accent,
            Location = new Point(powerX, by), Size = new Size(powerW, bh),
            Enabled = !m.Active || activeCount > 1,
        };
        power.Click += (_, _) => app.ToggleMonitor(m, anchor);
        card.Controls.Add(power);

        Controls.Add(card);
        return h;
    }

    string Describe(Profile p)
    {
        var names = p.Monitors.Select(k => monitors.FirstOrDefault(m => m.Key == k)?.Name ?? "?").ToList();
        string s = names.Count == 1 ? names[0] + L.T(" only", " seule") : string.Join(" + ", names);
        if (p.AudioName != null) s += L.T(" · sound ", " · son ") + Shorten(p.AudioName);
        if (p.Power?.PlanName != null) s += " · " + p.Power.PlanName;
        return s;
    }

    static string Shorten(string s)
    {
        int i = s.IndexOf('(');
        return (i > 2 ? s[..i] : s).Trim();
    }

    /// <summary>Titre de section cliquable (fleche) ; "summary" s'affiche quand la section est repliee.</summary>
    int Section(string key, string title, string summary, int y, int pad, int width, out bool collapsed)
    {
        collapsed = app.Settings.CollapsedSections.Contains(key);
        var h = new SectionHeader(title, summary, collapsed, S)
        {
            Location = new Point(pad - P(2), y - P(4)), Size = new Size(width, P(24)),
        };
        // clic gauche : replier / deplier ; clic droit : deplacer ou masquer la section
        h.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && h.ClientRectangle.Contains(e.Location)) BeginInvoke(() => ToggleSection(key));
            else if (e.Button == MouseButtons.Right) app.ShowSectionMenu(key, h, e.Location);
        };
        Controls.Add(h);
        return y + (collapsed ? P(30) : P(24));
    }

    DarkButton IconButton(string glyph, int x, int y, string tip)
    {
        var b = new DarkButton
        {
            S = S, Glyph = glyph, Kind = ButtonKind.Ghost, Flat = true, GlyphSize = 14,
            Location = new Point(x, y), Size = new Size(P(34), P(34)),
        };
        Controls.Add(b);
        return b;
    }

    // ------------------------------------------------------------------ position memorisee (par ecran)

    bool PlaceAtSavedPosition()
    {
        if (here == null || !app.Settings.PopupPositions.TryGetValue(here.Key, out var rel) || rel == null || rel.Length != 2) return false;
        var wa = Native.MonitorInfoAt(anchor).rcWork.ToRectangle();
        int x = Math.Max(wa.Left, Math.Min(wa.Left + rel[0], wa.Right - Width));
        int y = Math.Max(wa.Top, Math.Min(wa.Top + rel[1], wa.Bottom - Height));
        Location = new Point(x, y);
        return true;
    }

    void SavePosition()
    {
        try
        {
            var center = new Point(Left + Width / 2, Top + Height / 2);
            var mon = DisplayManager.MonitorAt(DisplayManager.GetMonitors(), center);
            if (mon == null) return;
            var wa = Native.MonitorInfoAt(center).rcWork;
            app.Settings.PopupPositions[mon.Key] = new[] { Left - wa.Left, Top - wa.Top };
            app.Settings.Save();
        }
        catch { }
    }

    const int WM_DPICHANGED = 0x02E0, WM_EXITSIZEMOVE = 0x0232;
    bool dpiChanged;

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_DPICHANGED)
        {
            // On ignore le redimensionnement automatique de Windows : on redessinera a la bonne echelle au lacher
            dpiChanged = true;
            m.Result = IntPtr.Zero;
            return;
        }
        if (m.Msg == WM_EXITSIZEMOVE)
        {
            base.WndProc(ref m);
            SavePosition();
            var center = new Point(Left + Width / 2, Top + Height / 2);
            var mon = DisplayManager.MonitorAt(DisplayManager.GetMonitors(), center);
            // Change d'ecran (zoom different ou "cet ecran" different) : on reconstruit la fenetre sur place
            if (dpiChanged || (mon != null && here != null && mon.Key != here.Key))
                BeginInvoke(() => app.ShowPopup(center));
            dpiChanged = false;
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Native.ForceForeground(Handle);
        Activate();
    }

}
