namespace LazyScreen;

/// <summary>
/// Le "cerveau" de l'appli : reste en arriere-plan (icone pres de l'horloge),
/// surveille le coin actif, ouvre la fenetre et execute les actions.
/// </summary>
public class App : ApplicationContext
{
    public Settings Settings { get; } = Settings.Load();
    public bool KeepPopupOpen { get; set; }

    readonly NotifyIcon tray;
    readonly Control invoker;
    readonly System.Windows.Forms.Timer cornerTimer;
    PopupForm popup;
    DateTime cornerSince = DateTime.MaxValue;
    bool cornerArmed = true;
    Point lastCursor = new(int.MinValue, int.MinValue);
    bool lastInCorner;
    readonly System.Windows.Forms.Timer trimTimer;

    public App(bool showPopup)
    {
        invoker = new Control();
        invoker.CreateControl();
        _ = invoker.Handle;

        tray = new NotifyIcon
        {
            Icon = LoadAppIcon(),
            Text = L.T("LazyScreen – click to open", "LazyScreen – clic pour ouvrir"),
            Visible = true,
        };
        tray.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) ShowPopup(Native.CursorPos());
            else if (e.Button == MouseButtons.Right) ShowTrayMenu();
        };

        cornerTimer = new System.Windows.Forms.Timer { Interval = 80 };
        cornerTimer.Tick += (_, _) => CheckHotCorner();
        cornerTimer.Start();

        // mises a jour : premiere verification 30 s apres le demarrage, puis une fois par jour
        updateTimer = new System.Windows.Forms.Timer { Interval = 30000 };
        updateTimer.Tick += (_, _) => { updateTimer.Interval = 3600000; Updater.CleanupOld(); _ = AutoCheckUpdates(); };
        updateTimer.Start();
        Updater.CleanupOld();
        if (Environment.GetCommandLineArgs().Any(a => a.Equals("--updated", StringComparison.OrdinalIgnoreCase)))
            invoker.BeginInvoke(() => tray.ShowBalloonTip(5000, "LazyScreen",
                L.F("LazyScreen was updated to version {0}.", "LazyScreen a été mise à jour en version {0}.", Updater.Current.ToString(3)), ToolTipIcon.Info));

        // une fois toutes les fenetres fermees, on rend a Windows la memoire qu'elles utilisaient
        trimTimer = new System.Windows.Forms.Timer { Interval = 5000 };
        trimTimer.Tick += (_, _) => TrimMemory();
        trimTimer.Start();

        if (showPopup) invoker.BeginInvoke(() => ShowPopup(Native.CursorPos()));

        Settings.LogLine($"Demarrage LazyScreen {typeof(App).Assembly.GetName().Version?.ToString(3)} : reglages = {Settings.LoadNote}, "
            + $"{Settings.Profiles.Count} profil(s), telecommande {(Settings.RemoteEnabled ? "activee" : "desactivee")}"
            + (Settings.IsFallback ? " [REGLAGES PAR DEFAUT]" : "") + ".");

        if (Settings.RemoteEnabled)
        {
            Remote = new RemoteServer(this);
            if (!Remote.Start()) Settings.LogLine("Telecommande : port impossible a ouvrir au demarrage (" + Remote.LastError + ").");
        }

        // gardien : si la telecommande devait etre active mais ne l'est plus (reseau pas pret au demarrage,
        // sortie de veille...), on la relance toutes les 15 s
        remoteGuard = new System.Windows.Forms.Timer { Interval = 15000 };
        remoteGuard.Tick += (_, _) =>
        {
            // demarre sans ses reglages (fichier inaccessible au lancement) : des qu'ils sont lisibles, on redemarre l'appli
            if (Settings.IsFallback)
            {
                var real = Settings.LoadOnce(quiet: true);
                if (!real.IsFallback)
                {
                    Settings.LogLine("Reglages de nouveau lisibles : redemarrage de LazyScreen pour les charger.");
                    RestartRequested = true;
                    remoteGuard.Stop();
                    ExitThread();
                }
                return;
            }
            if (!Settings.RemoteEnabled) return;
            Remote ??= new RemoteServer(this);
            if (Remote.Running) return;
            Settings.LogLine("Telecommande inactive alors qu'elle est activee : relance.");
            if (!Remote.Start()) Settings.LogLine("Telecommande : relance impossible (" + Remote.LastError + ").");
        };
        remoteGuard.Start();
    }

    readonly System.Windows.Forms.Timer remoteGuard;

    /// <summary>Vrai si l'appli doit se relancer en quittant (reglages enfin lisibles).</summary>
    public bool RestartRequested { get; private set; }

    static Icon LoadAppIcon()
    {
        try { return Icon.ExtractAssociatedIcon(Environment.ProcessPath) ?? SystemIcons.Application; }
        catch { return SystemIcons.Application; }
    }

    /// <summary>Appele depuis un autre thread quand on relance l'appli (icone du bureau).</summary>
    public void ShowPopupFromOtherInstance() => invoker.BeginInvoke(() => ShowPopup(Native.CursorPos()));

    // ------------------------------------------------------------------ fenetre principale

    bool openingPopup;

    /// <summary>
    /// (Re)ouvre la fenetre principale. quiet : pas de boite d'erreur (reouverture automatique).
    /// Si une ouverture est deja en cours (appel reentrant pendant la creation de la fenetre),
    /// on la refait juste apres au lieu de fermer une fenetre a moitie creee.
    /// </summary>
    public void ShowPopup(Point at) => ShowPopup(at, false, false);

    void ShowPopup(Point at, bool quiet, bool retry)
    {
        if (openingPopup) { invoker.BeginInvoke(() => ShowPopup(at, quiet, retry)); return; }
        openingPopup = true;
        try
        {
            ClosePopup();
            popup = new PopupForm(this, at);
            popup.FormClosed += (s, _) => { if (popup == s) popup = null; TrimSoon(); };
            popup.Show();
        }
        catch (Exception ex)
        {
            Settings.LogError("ouverture de la fenetre" + (retry ? " (2e essai)" : ""), ex);
            // souvent passager (ecrans en train de se reconfigurer) : un second essai un peu plus tard
            if (!retry)
            {
                var t = new System.Windows.Forms.Timer { Interval = 500 };
                t.Tick += (_, _) => { t.Stop(); t.Dispose(); ShowPopup(at, quiet, true); };
                t.Start();
            }
            else if (!quiet) DarkDialog.Error(at, ex);
        }
        finally { openingPopup = false; }
    }

    void ClosePopup()
    {
        if (popup != null && !popup.IsDisposed)
        {
            var p = popup;
            popup = null;
            KeepPopupOpen = true;
            try { p.Close(); }
            catch (InvalidOperationException)
            {
                // fenetre encore en cours de creation : on la fermera des que possible
                invoker.BeginInvoke(() => { if (!p.IsDisposed) { KeepPopupOpen = true; try { p.Close(); } catch { } KeepPopupOpen = false; } });
            }
            finally { KeepPopupOpen = false; }
        }
    }

    // ------------------------------------------------------------------ memoire

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);

    /// <summary>Demande un nettoyage memoire dans 5 s (fait seulement quand aucune fenetre n'est ouverte).</summary>
    void TrimSoon() { trimTimer.Stop(); trimTimer.Start(); }

    void TrimMemory()
    {
        if (Application.OpenForms.Count > 0 || KeepPopupOpen) return; // on reessaiera au prochain tic
        trimTimer.Stop();
        try
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            SetProcessWorkingSetSize(System.Diagnostics.Process.GetCurrentProcess().Handle, -1, -1);
        }
        catch { }
    }

    // ------------------------------------------------------------------ coin actif (haut-gauche de chaque ecran)

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int vKey);

    bool emergencyDone;
    DateTime lastCornerTick = DateTime.MinValue;

    /// <summary>
    /// Coin haut-gauche : 0,45 s = ouvre la fenetre ; 3 s = geste de secours (rallume tous les ecrans).
    /// </summary>
    void CheckHotCorner()
    {
        // coin actif et geste de secours desactives : on verifie juste une fois par seconde s'ils sont reactives
        bool off = !Settings.HotCorner && !Settings.EmergencyGesture;
        int wanted = off ? 1000 : 80;
        if (cornerTimer.Interval != wanted) cornerTimer.Interval = wanted;
        if (off) return;
        if (KeepPopupOpen) return; // une action est en cours
        var p = Native.CursorPos();
        // souris immobile hors du coin : rien a recalculer
        if (p == lastCursor && !lastInCorner) return;
        lastCursor = p;
        var mi = Native.MonitorInfoAt(p);
        var r = mi.rcMonitor;
        int zone = (int)(10 * Theme.ScaleAt(p));
        bool inCorner = p.X <= r.Left + zone && p.Y <= r.Top + 1;
        lastInCorner = inCorner;
        bool buttonDown = (GetAsyncKeyState(0x01) & 0x8000) != 0;

        if (!inCorner) { cornerArmed = true; emergencyDone = false; cornerSince = DateTime.MaxValue; return; }
        if (buttonDown) return;
        // session verrouillee ou ecran protege : la souris semble etre en 0,0 alors que personne n'a fait le geste
        if (!Native.DesktopAvailable()) { cornerSince = DateTime.MaxValue; return; }
        // trou dans le temps (PC en veille, appli bloquee) : ce temps ne compte pas comme du temps passe dans le coin
        var now = DateTime.Now;
        if (cornerSince == DateTime.MaxValue || now < lastCornerTick || (now - lastCornerTick).TotalSeconds > 2) cornerSince = now;
        lastCornerTick = now;
        double ms = (now - cornerSince).TotalMilliseconds;

        if (Settings.HotCorner && cornerArmed && ms >= Settings.HotCornerDelayMs && (popup == null || !popup.Visible || popup.WindowState == FormWindowState.Minimized))
        {
            cornerArmed = false;
            ShowPopup(new Point(r.Left + 4, r.Top + 4));
        }
        if (Settings.EmergencyGesture && !emergencyDone && ms >= Settings.RescueDelayMs)
        {
            emergencyDone = true;
            EmergencyAllScreens();
        }
    }

    /// <summary>Geste de secours : rallume tous les ecrans branches (avec le profil qui les contient tous, s'il existe).</summary>
    void EmergencyAllScreens()
    {
        try
        {
            var mons = DisplayManager.GetMonitors();
            if (mons.All(m => m.Active)) return; // deja tout allume : rien a faire
            var all = mons.Select(m => m.Key).ToList();
            var prof = Settings.Profiles.FirstOrDefault(pr => pr.Monitors.Count == all.Count && all.All(pr.Monitors.Contains));

            ClosePopup();
            KeepPopupOpen = true;
            System.Media.SystemSounds.Asterisk.Play();
            displayGen++;
            var prim = prof?.Primary ?? mons.FirstOrDefault(m => m.Primary)?.Key;
            DisplayManager.ApplyLayout(all, prim, prof?.Layout);
            SetProfileAudio(prof);
            WatchLayout(new LayoutTarget(all, prim, prof?.Layout, prof?.AudioId, prof?.AudioName));
            System.Media.SystemSounds.Exclamation.Play();
        }
        catch (Exception ex) { DarkDialog.Error(Native.CursorPos(), ex, L.T("Rescue gesture: ", "Geste de secours : ")); }
        finally { KeepPopupOpen = false; }
        ShowPopup(Native.CursorPos());
    }

    // ------------------------------------------------------------------ actions ecrans

    /// <summary>Execute un changement d'ecrans, demande confirmation si besoin, puis rouvre la fenetre.</summary>
    void DisplayChange(Action change, bool needsConfirm, Point anchor, LayoutTarget watch = null)
    {
        ClosePopup();
        KeepPopupOpen = true;
        displayGen++;
        DisplaySnapshot snap = null;
        try
        {
            snap = DisplayManager.TakeSnapshot();
            change();
            Thread.Sleep(300);
            if (watch != null) WatchLayout(watch);
            if (needsConfirm && Settings.ConfirmSeconds > 0)
            {
                var at = Native.CursorPos();
                if (!DarkDialog.ConfirmKeep(at, Settings.ConfirmSeconds))
                {
                    displayGen++; // annule la surveillance
                    DisplayManager.Restore(snap);
                    Thread.Sleep(300);
                }
            }
        }
        catch (Exception ex)
        {
            displayGen++;
            try { if (snap != null) DisplayManager.Restore(snap); } catch { }
            DarkDialog.Error(Native.CursorPos(), ex);
        }
        finally { KeepPopupOpen = false; }
        ShowPopup(Native.CursorPos());
    }

    // ------------------------------------------------------------------ surveillance apres changement

    /// <summary>Disposition voulue : ecrans allumes, ecran principal, et (optionnel) disposition exacte d'un profil.</summary>
    public record LayoutTarget(List<string> Active, string Primary, Dictionary<string, int[]> Layout, string AudioId = null, string AudioName = null);

    /// <summary>Met la sortie son du profil (retrouvee par son nom si Windows lui a donne un nouvel identifiant).</summary>
    void SetProfileAudio(Profile p)
    {
        if (p == null || (p.AudioId == null && p.AudioName == null)) return;
        try
        {
            var id = AudioManager.Resolve(p.AudioId, p.AudioName);
            if (id == null) return; // la sortie HDMI n'est pas encore la : la surveillance la mettra des qu'elle apparait
            if (id != p.AudioId)
            {
                Settings.LogLine($"Profil {p.Name} : sortie son retrouvee par son nom ({p.AudioName}), identifiant mis a jour.");
                p.AudioId = id;
                Settings.Save();
            }
            AudioManager.SetDefault(id);
        }
        catch { }
    }

    int displayGen;

    /// <summary>
    /// Un ecran qui sort de veille met quelques secondes a se reveiller : quand il se reconnecte vraiment,
    /// Windows remet parfois son ancienne disposition (mauvais ecran principal...). Pendant ~12 s on verifie
    /// le resultat chaque seconde et on reapplique la disposition voulue si Windows l'a changee (3 fois au plus).
    /// Toute nouvelle action sur les ecrans arrete la surveillance.
    /// </summary>
    void WatchLayout(LayoutTarget target)
    {
        int gen = displayGen, ticks = 0, fixes = 0, audioFixes = 0;
        var timer = new System.Windows.Forms.Timer { Interval = 1000 };
        timer.Tick += (_, _) =>
        {
            if (gen != displayGen || ++ticks > 12) { timer.Stop(); timer.Dispose(); return; }
            // Son du profil : une sortie HDMI (TV) n'apparait ou ne se reinitialise qu'une fois l'ecran rallume,
            // et Windows retombe alors sur une autre sortie. On remet celle du profil des qu'elle est disponible.
            if ((target.AudioId != null || target.AudioName != null) && audioFixes < 3)
            {
                try
                {
                    var want = AudioManager.Resolve(target.AudioId, target.AudioName);
                    if (want != null && AudioManager.GetDefaultId() != want)
                    {
                        audioFixes++;
                        Settings.LogLine($"Sortie son changee par Windows apres {ticks} s, remise de celle du profil ({audioFixes}).");
                        AudioManager.SetDefault(want);
                    }
                }
                catch { }
            }
            try
            {
                bool basicOk = DisplayManager.Matches(target.Active, target.Primary);
                // definition differente seulement : une seule correction (l'ecran ne la gere peut-etre plus)
                if (basicOk && (fixes >= 1 || DisplayManager.Matches(target.Active, target.Primary, target.Layout))) return;
                if (fixes >= 3) return;
                fixes++;
                Settings.LogLine($"Disposition changee par Windows apres {ticks} s, reapplication ({fixes}).");
                bool wasOpen = popup != null && !popup.IsDisposed && popup.Visible && popup.WindowState != FormWindowState.Minimized;
                DisplayManager.ApplyLayout(target.Active, target.Primary, target.Layout);
                if (wasOpen && !KeepPopupOpen) ReopenPopupSoon(new Point(popup.Left + popup.Width / 2, popup.Top + popup.Height / 2));
            }
            catch { }
        };
        timer.Start();
    }

    /// <summary>Rouvre la fenetre principale un peu plus tard, quand Windows a fini de reconfigurer les ecrans.</summary>
    void ReopenPopupSoon(Point oldCenter)
    {
        var t = new System.Windows.Forms.Timer { Interval = 700 };
        t.Tick += (_, _) =>
        {
            t.Stop(); t.Dispose();
            try
            {
                var mons = DisplayManager.GetMonitors();
                var at = mons.Any(m => m.Active && m.Bounds.Contains(oldCenter)) ? oldCenter : Native.CursorPos();
                ShowPopup(at, true, false);
            }
            catch (Exception ex) { Settings.LogError("reouverture de la fenetre", ex); }
        };
        t.Start();
    }

    public void SetPrimary(string key) =>
        DisplayChange(() => DisplayManager.SetPrimary(key), false, Native.CursorPos());

    public void ToggleMonitor(MonitorInfo m, Point anchor)
    {
        var monitors = DisplayManager.GetMonitors();
        var active = monitors.Where(x => x.Active).Select(x => x.Key).ToList();
        string primary = monitors.FirstOrDefault(x => x.Primary)?.Key;

        if (m.Active)
        {
            active.Remove(m.Key);
            if (primary == m.Key)
            {
                // on coupe l'ecran principal : le nouvel ecran principal est celui ou l'on se trouve (sinon le premier restant)
                var here = DisplayManager.MonitorAt(monitors, anchor);
                primary = here != null && here.Key != m.Key ? here.Key : active.FirstOrDefault();
            }
            DisplayChange(() => DisplayManager.ApplyLayout(active, primary), true, anchor);
        }
        else
        {
            active.Add(m.Key);
            DisplayChange(() => DisplayManager.ApplyLayout(active, primary), false, anchor, new LayoutTarget(active, primary, null));
        }
    }

    public void ApplyProfile(Profile p, bool confirm)
    {
        bool disables = false;
        try
        {
            disables = DisplayManager.GetMonitors().Any(m => m.Active && !p.Monitors.Contains(m.Key));
        }
        catch { }

        Action change = () =>
        {
            DisplayManager.ApplyLayout(p.Monitors, p.Primary, p.Layout);
            SetProfileAudio(p);
            if (p.Power != null) { try { PowerManager.Apply(p.Power); } catch { } }
        };

        if (!confirm)
        {
            // lance depuis un raccourci : pas de fenetre
            try { change(); displayGen++; WatchLayout(new LayoutTarget(p.Monitors, p.Primary, p.Layout, p.AudioId, p.AudioName)); }
            catch (Exception ex) { DarkDialog.Error(Native.CursorPos(), ex); }
            return;
        }
        DisplayChange(change, disables, Native.CursorPos(), new LayoutTarget(p.Monitors, p.Primary, p.Layout, p.AudioId, p.AudioName));
    }

    /// <summary>Nom courant d'une definition connue (720p, 1080p, 2K, 4K...), sinon null.</summary>
    static string KnownResolutionName(int w, int h) => (w, h) switch
    {
        (7680, 4320) => "8K UHD",
        (5120, 2880) => "5K",
        (5120, 1440) => "Super Ultrawide",
        (4096, 2160) => "4K DCI",
        (3840, 2160) => "4K UHD",
        (3840, 1600) => "Ultrawide",
        (3440, 1440) => "Ultrawide QHD",
        (2560, 1600) => "WQXGA",
        (2560, 1440) => "1440p · 2K QHD",
        (2560, 1080) => "Ultrawide 1080p",
        (2048, 1536) => "QXGA",
        (2048, 1080) => "2K DCI",
        (1920, 1200) => "WUXGA",
        (1920, 1080) => "1080p · Full HD",
        (1680, 1050) => "WSXGA+",
        (1600, 1200) => "UXGA",
        (1600, 900) => "900p · HD+",
        (1440, 900) => "WXGA+",
        (1366, 768) => "WXGA",
        (1360, 768) => "WXGA",
        (1280, 1024) => "SXGA",
        (1280, 800) => "WXGA",
        (1280, 720) => "720p · HD",
        (1024, 768) => "XGA",
        _ => null,
    };

    /// <summary>Menu "Definition / Frequence" d'un ecran.</summary>
    public void ShowModeMenu(MonitorInfo m, Control owner, Point at)
    {
        var menu = DarkMenuRenderer.CreateMenu(Theme.ScaleAt(Native.CursorPos()));
        int curW = m.Bounds.Width, curH = m.Bounds.Height, curHz = (int)Math.Round(m.RefreshHz);

        void Change(int w, int h, int hz)
        {
            if (w == curW && h == curH && hz == curHz) return;
            var anchor = Native.CursorPos();
            invoker.BeginInvoke(() => DisplayChange(() => DisplayManager.ChangeMode(m.Key, w, h, hz), true, anchor));
        }

        ToolStripMenuItem Header(string t) => new(t) { Enabled = false, Font = Theme.SemiBold(menu.Font.Size * 0.85f) };

        menu.Items.Add(Header(L.T("RESOLUTION", "DÉFINITION")));
        var resolutions = DisplayManager.GetResolutions(m.GdiName);
        for (int i = 0; i < resolutions.Count; i++)
        {
            var (w, h) = resolutions[i];
            var tags = new List<string>();
            var known = KnownResolutionName(w, h);
            if (known != null) tags.Add(known);
            if (i == 0) tags.Add("max");
            var item = new ToolStripMenuItem($"{w} × {h}" + (tags.Count > 0 ? $"   ({string.Join(" · ", tags)})" : "")) { Checked = w == curW && h == curH };
            item.Click += (_, _) => Change(w, h, curHz);
            menu.Items.Add(item);
        }

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Header(L.T("REFRESH RATE", "FRÉQUENCE")));
        var rates = DisplayManager.GetRefreshRates(m.GdiName, curW, curH);
        foreach (var hz in rates)
        {
            var item = new ToolStripMenuItem($"{hz} Hz") { Checked = hz == curHz };
            int target = hz;
            item.Click += (_, _) => Change(curW, curH, target);
            menu.Items.Add(item);
        }
        ShowMenu(menu, owner, at);
    }

    public void Identify()
    {
        foreach (var m in DisplayManager.GetMonitors().Where(m => m.Active))
            new IdentifyForm(m).Show();
    }

    // ------------------------------------------------------------------ son

    public void SetAudio(string id)
    {
        try { AudioManager.SetDefault(id); }
        catch (Exception ex) { DarkDialog.Error(Native.CursorPos(), ex, L.T("Could not change the sound output: ", "Impossible de changer la sortie son : ")); }
        ShowPopup(popup != null ? popup.Location : Native.CursorPos());
    }

    // ------------------------------------------------------------------ energie

    void PowerChange(Action change)
    {
        try { change(); }
        catch (Exception ex) { DarkDialog.Error(Native.CursorPos(), ex); }
        ShowPopup(popup != null ? new Point(popup.Left + popup.Width / 2, popup.Top + popup.Height / 2) : Native.CursorPos());
    }

    public void SetPowerPlan(Guid id) => PowerChange(() => PowerManager.SetActivePlan(id));
    public void SetPowerMode(Guid mode) => PowerChange(() => PowerManager.SetMode(mode));

    /// <summary>Menu des delais : extinction des ecrans (sleep = false) ou mise en veille (sleep = true).</summary>
    public void ShowTimeoutMenu(bool sleep, int current, Control owner, Point at)
    {
        var menu = DarkMenuRenderer.CreateMenu(Theme.ScaleAt(Native.CursorPos()));
        menu.Items.Add(new ToolStripMenuItem(sleep ? L.T("PUT THE PC TO SLEEP AFTER", "METTRE EN VEILLE APRÈS") : L.T("TURN OFF SCREENS AFTER", "ÉTEINDRE LES ÉCRANS APRÈS"))
            { Enabled = false, Font = Theme.SemiBold(menu.Font.Size * 0.85f) });
        foreach (int sec in PowerManager.Timeouts)
        {
            if (sec == 0) menu.Items.Add(new ToolStripSeparator());
            var item = new ToolStripMenuItem(PowerManager.TimeoutText(sec)) { Checked = sec == current };
            int v = sec;
            item.Click += (_, _) =>
            {
                if (v == current) return;
                invoker.BeginInvoke(() => PowerChange(() => { if (sleep) PowerManager.SetSleep(v); else PowerManager.SetScreenOff(v); }));
            };
            menu.Items.Add(item);
        }
        if (PowerManager.OnBattery)
        {
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem(L.T("(on battery)", "(sur batterie)")) { Enabled = false });
        }
        ShowMenu(menu, owner, at);
    }

    // ------------------------------------------------------------------ fenetres

    WindowPickerForm picker;

    public void OpenWindowPicker(Point anchor)
    {
        // la fenetre principale reste ouverte ; une seule fenetre d'apercus a la fois
        if (picker != null && !picker.IsDisposed) picker.Close();
        picker = new WindowPickerForm(this, Native.CursorPos());
        picker.FormClosed += (s, _) => { if (picker == s) picker = null; };
        picker.Show();
    }

    public void BringAllHere(Point anchor)
    {
        // "ici" = l'ecran ou se trouve la fenetre principale (sinon la souris)
        var at = popup != null && !popup.IsDisposed && popup.WindowState != FormWindowState.Minimized
            ? new Point(popup.Left + popup.Width / 2, popup.Top + popup.Height / 2)
            : Native.CursorPos();
        try { BringAllTo(at); }
        finally
        {
            // les fenetres deplacees sont passees devant : on remet LazyScreen au premier plan
            if (popup != null && !popup.IsDisposed)
            {
                if (popup.WindowState == FormWindowState.Minimized) popup.WindowState = FormWindowState.Normal;
                Native.ForceForeground(popup.Handle);
                popup.Activate();
            }
            else ShowPopup(at);
        }
    }

    void BringAllTo(Point at)
    {
        var monitors = DisplayManager.GetMonitors();
        var here = DisplayManager.MonitorAt(monitors, at);
        if (here == null) return;
        foreach (var w in WindowMover.GetWindows().AsEnumerable().Reverse())
        {
            // (une fenetre reduite n'a pas de vrai ecran : on regarde sa position "normale" dans MoveMinimizedToMonitor)
            if (!Native.IsIconic(w.Handle) && string.Equals(w.MonitorGdi, here.GdiName, StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                if (Native.IsIconic(w.Handle)) WindowMover.MoveMinimizedToMonitor(w.Handle, here.GdiName); // reste reduite
                else WindowMover.MoveToMonitor(w.Handle, here.GdiName);
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------ profils

    public void SaveCurrentAsProfile()
    {
        var at = Native.CursorPos();
        ClosePopup();
        KeepPopupOpen = true;
        try
        {
            var monitors = DisplayManager.GetMonitors();
            var active = monitors.Where(m => m.Active).ToList();
            AudioDevice audio = null;
            try { audio = AudioManager.GetOutputs().FirstOrDefault(a => a.IsDefault); } catch { }
            PowerSettings power = null;
            try { power = PowerManager.Capture(); } catch { }

            string def = active.Count == 1 ? L.F("Only {0}", "Seulement {0}", active[0].Name)
                : active.Count == monitors.Count ? L.T("All screens", "Tous les écrans")
                : L.F("Profile {0}", "Profil {0}", Settings.Profiles.Count + 1);
            var r = DarkDialog.AskText(at, L.T("New profile", "Nouveau profil"),
                L.T("Screens on: ", "Écrans allumés : ") + string.Join(", ", active.Select(m => m.Name)) +
                "\n" + L.T("Main display: ", "Écran principal : ") + monitors.FirstOrDefault(m => m.Primary)?.Name,
                def, audio != null ? L.F("Include the sound output ({0})", "Inclure la sortie son ({0})", audio.Name) : null, true,
                power != null ? L.F("Include power settings ({0})", "Inclure l'énergie ({0})", PowerManager.Describe(power)) : null, false);
            if (r.Result != "ok" || string.IsNullOrWhiteSpace(r.Input)) return;

            string name = r.Input.Trim();
            var existing = Settings.Profiles.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (existing != null && !DarkDialog.Ask(at, L.T("Replace this profile?", "Remplacer ce profil ?"),
                    L.F("A profile named \"{0}\" already exists. It will be replaced by the current setup.", "Le profil « {0} » existe déjà. Il sera remplacé par la configuration actuelle.", existing.Name), L.T("Replace", "Remplacer")))
                return;

            var prof = new Profile { Name = name };
            CaptureInto(prof, r.Checked ? audio : null);
            prof.Power = r.Checked2 ? power : null;
            int idx = existing != null ? Settings.Profiles.IndexOf(existing) : -1;
            if (idx >= 0) Settings.Profiles[idx] = prof; else Settings.Profiles.Add(prof);
            Settings.Save();
        }
        catch (Exception ex) { DarkDialog.Error(at, ex); }
        finally
        {
            KeepPopupOpen = false;
            ShowPopup(at); // toujours rouvrir, meme apres "Annuler"
        }
    }

    /// <summary>Remplit un profil avec la configuration actuelle (ecrans, principal, disposition, son).</summary>
    static void CaptureInto(Profile prof, AudioDevice audio)
    {
        var monitors = DisplayManager.GetMonitors();
        prof.Monitors = monitors.Where(m => m.Active).Select(m => m.Key).ToList();
        prof.Primary = monitors.FirstOrDefault(m => m.Primary)?.Key;
        prof.Layout = DisplayManager.CurrentLayout();
        prof.AudioId = audio?.Id;
        prof.AudioName = audio?.Name;
    }

    /// <summary>Execute une action avec boite de dialogue, puis rouvre la fenetre principale.</summary>
    void WithDialog(Action<Point> action)
    {
        var pos = Native.CursorPos();
        ClosePopup();
        KeepPopupOpen = true;
        try { action(pos); }
        catch (Exception ex) { DarkDialog.Error(pos, ex); }
        finally { KeepPopupOpen = false; ShowPopup(pos); }
    }

    static string ShortcutPath(string profileName)
    {
        string safe = string.Concat($"{profileName} (LazyScreen)".Split(Path.GetInvalidFileNameChars()));
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), safe + ".lnk");
    }

    public void ShowProfileMenu(Profile p, Control owner, Point at)
    {
        var menu = DarkMenuRenderer.CreateMenu(Theme.ScaleAt(Native.CursorPos()));
        menu.Items.Add(L.T("Apply", "Appliquer"), null, (_, _) => ApplyProfile(p, true));
        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(L.T("Replace with current setup", "Remplacer par la configuration actuelle"), null, (_, _) => invoker.BeginInvoke(() => WithDialog(pos =>
        {
            if (!DarkDialog.Ask(pos, L.T("Replace this profile?", "Remplacer ce profil ?"),
                    L.F("\"{0}\" will take the current screens, layout, resolutions and main display. Its sound and power settings do not change.", "« {0} » prendra les écrans, la disposition, les définitions et l'écran principal actuels. Le son et l'énergie du profil ne changent pas.", p.Name),
                    L.T("Replace", "Remplacer"))) return;
            var audioId = p.AudioId; var audioName = p.AudioName;
            CaptureInto(p, null);
            p.AudioId = audioId; p.AudioName = audioName; // le son et l'energie du profil ne changent pas
            Settings.Save();
        })));

        menu.Items.Add(L.T("Rename…", "Renommer…"), null, (_, _) => invoker.BeginInvoke(() => WithDialog(pos =>
        {
            var r = DarkDialog.AskText(pos, L.T("Rename profile", "Renommer le profil"), null, p.Name, null, false);
            if (r.Result != "ok" || string.IsNullOrWhiteSpace(r.Input)) return;
            string newName = r.Input.Trim();
            if (newName == p.Name) return;
            if (Settings.Profiles.Any(x => x != p && x.Name.Equals(newName, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException(L.F("A profile named \"{0}\" already exists.", "Un profil « {0} » existe déjà.", newName));
            // le raccourci bureau eventuel suit le nouveau nom
            string oldLnk = ShortcutPath(p.Name);
            bool hadShortcut = File.Exists(oldLnk);
            p.Name = newName;
            Settings.Save();
            if (hadShortcut)
            {
                try
                {
                    File.Delete(oldLnk);
                    Settings.CreateDesktopShortcut($"{p.Name} (LazyScreen)", $"--profile \"{p.Name}\"", L.F("Applies the {0} profile", "Applique le profil {0}", p.Name));
                }
                catch { }
            }
        })));

        // Son du profil
        var sound = new ToolStripMenuItem(L.T("Profile sound", "Son du profil"));
        sound.DropDown.BackColor = Theme.Surface;
        if (sound.DropDown is ToolStripDropDownMenu dd) { dd.Renderer = new DarkMenuRenderer(); dd.ShowImageMargin = true; }
        var none = new ToolStripMenuItem(L.T("Don't change the sound", "Ne pas changer le son")) { Checked = p.AudioId == null, ForeColor = Theme.Text };
        none.Click += (_, _) => { p.AudioId = null; p.AudioName = null; Settings.Save(); ShowPopup(Native.CursorPos()); };
        sound.DropDownItems.Add(none);
        try
        {
            foreach (var a in AudioManager.GetOutputs())
            {
                var item = new ToolStripMenuItem(a.Name) { Checked = a.Id == p.AudioId, ForeColor = Theme.Text };
                var dev = a;
                item.Click += (_, _) => { p.AudioId = dev.Id; p.AudioName = dev.Name; Settings.Save(); ShowPopup(Native.CursorPos()); };
                sound.DropDownItems.Add(item);
            }
        }
        catch { }
        menu.Items.Add(sound);

        // Energie du profil
        var pw = new ToolStripMenuItem(L.T("Profile power settings", "Énergie du profil"));
        pw.DropDown.BackColor = Theme.Surface;
        if (pw.DropDown is ToolStripDropDownMenu pdd) { pdd.Renderer = new DarkMenuRenderer(); pdd.ShowImageMargin = true; }
        var pwNone = new ToolStripMenuItem(L.T("Don't change power settings", "Ne pas changer l'énergie")) { Checked = p.Power == null, ForeColor = Theme.Text };
        pwNone.Click += (_, _) => { p.Power = null; Settings.Save(); ShowPopup(Native.CursorPos()); };
        pw.DropDownItems.Add(pwNone);
        try
        {
            var now = PowerManager.Capture();
            var pwNow = new ToolStripMenuItem(L.T("Use current: ", "Utiliser l'actuelle : ") + PowerManager.Describe(now)) { ForeColor = Theme.Text };
            pwNow.Click += (_, _) => { p.Power = now; Settings.Save(); ShowPopup(Native.CursorPos()); };
            pw.DropDownItems.Add(pwNow);
            if (p.Power != null)
            {
                pw.DropDownItems.Add(new ToolStripSeparator());
                pw.DropDownItems.Add(new ToolStripMenuItem(L.T("Saved: ", "Enregistrée : ") + PowerManager.Describe(p.Power)) { Checked = true, Enabled = false });
            }
        }
        catch { }
        menu.Items.Add(pw);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(L.T("Create a desktop shortcut", "Créer un raccourci sur le bureau"), null, (_, _) =>
        {
            try
            {
                Settings.CreateDesktopShortcut($"{p.Name} (LazyScreen)", $"--profile \"{p.Name}\"", L.F("Applies the {0} profile", "Applique le profil {0}", p.Name));
            }
            catch (Exception ex) { KeepPopupOpen = true; DarkDialog.Error(Native.CursorPos(), ex); KeepPopupOpen = false; }
        });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(L.T("Delete this profile", "Supprimer ce profil"), null, (_, _) =>
        {
            var pos = Native.CursorPos();
            KeepPopupOpen = true;
            bool ok = DarkDialog.Ask(pos, L.T("Delete?", "Supprimer ?"), L.F("The \"{0}\" profile will be deleted.", "Le profil « {0} » sera supprimé.", p.Name), L.T("Delete", "Supprimer"));
            KeepPopupOpen = false;
            if (!ok) { ShowPopup(pos); return; }
            Settings.Profiles.Remove(p);
            Settings.Save();
            ShowPopup(pos);
        });
        ShowMenu(menu, owner, at);
    }

    // ------------------------------------------------------------------ a propos

    public const string GitHubUrl = "https://github.com/andyanthoine/LazyScreen";
    public const string DonateUrl = "https://paypal.me/ANTHOINEAndy";
    public const string FeedbackUrl = "https://github.com/andyanthoine/LazyScreen/issues/new/choose";

    public static void OpenUrl(string url)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    void ShowAbout()
    {
        var pos = popup != null && !popup.IsDisposed
            ? new Point(popup.Left + popup.Width / 2, popup.Top + popup.Height / 2)
            : Native.CursorPos();
        string version = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
        KeepPopupOpen = true;
        string r = DarkDialog.About(pos, version);
        KeepPopupOpen = false;
        if (r == "github") OpenUrl(GitHubUrl);
        else if (r == "donate") ShowDonateInfo();
    }

    /// <summary>Clic sur le bandeau de don : explique comment le don retire le bandeau.</summary>
    public void ShowDonateInfo()
    {
        var pos = popup != null && !popup.IsDisposed
            ? new Point(popup.Left + popup.Width / 2, popup.Top + popup.Height / 2)
            : Native.CursorPos();
        KeepPopupOpen = true;
        string r = DarkDialog.DonateInfo(pos);
        KeepPopupOpen = false;
        if (r == "paypal") OpenUrl(DonateUrl);
        else if (r == "code") invoker.BeginInvoke(() => ShowSupporterDialog());
    }

    // ------------------------------------------------------------------ donateur

    void ShowSupporterDialog()
    {
        var pos = popup != null && !popup.IsDisposed
            ? new Point(popup.Left + popup.Width / 2, popup.Top + popup.Height / 2)
            : Native.CursorPos();
        KeepPopupOpen = true;
        bool unlocked;
        using (var f = new SupporterForm(Settings, pos))
        {
            f.ShowDialog();
            unlocked = f.Unlocked;
        }
        KeepPopupOpen = false;
        if (unlocked)
        {
            ShowPopup(pos);
            KeepPopupOpen = true;
            DarkDialog.Info(pos, "", Color.FromArgb(255, 110, 140), L.T("Thank you!", "Merci !"),
                L.T("The donation button has been removed. Thanks a lot for supporting LazyScreen.",
                    "Le bouton de don a été retiré. Merci beaucoup pour votre soutien à LazyScreen."));
            KeepPopupOpen = false;
        }
    }

    // ------------------------------------------------------------------ menus

    SettingsForm settingsForm;

    /// <summary>Roue dentee : ouvre la fenetre des reglages (une seule a la fois).</summary>
    public void ShowSettingsMenu(Control owner, Point at) => ShowSettingsForm();

    public void ShowSettingsForm()
    {
        if (settingsForm != null && !settingsForm.IsDisposed) { settingsForm.Activate(); return; }
        settingsForm = new SettingsForm(this, PopupCenterOrCursor());
        settingsForm.FormClosed += (_, _) => settingsForm = null;
        settingsForm.Show();
    }

    public void SetLanguage(string code)
    {
        Settings.Language = code;
        Settings.Save();
        L.Init(code);
        tray.Text = L.T("LazyScreen – click to open", "LazyScreen – clic pour ouvrir");
        if (popup != null && !popup.IsDisposed && popup.Visible)
            ShowPopup(new Point(popup.Left + popup.Width / 2, popup.Top + popup.Height / 2));
    }

    /// <summary>Redessine la fenetre principale si elle est ouverte (apres un changement de reglage).</summary>
    public void RefreshPopup()
    {
        if (popup != null && !popup.IsDisposed && popup.Visible)
            ShowPopup(new Point(popup.Left + popup.Width / 2, popup.Top + popup.Height / 2));
    }

    public void ShowAboutPublic() => invoker.BeginInvoke(() => ShowAbout());
    public void ShowSupporterDialogPublic() => invoker.BeginInvoke(() => ShowSupporterDialog());

    void ShowTrayMenu()
    {
        var menu = DarkMenuRenderer.CreateMenu(Theme.ScaleAt(Native.CursorPos()));
        menu.Items.Add(new ToolStripMenuItem(L.T("Open", "Ouvrir"), null, (_, _) => ShowPopup(Native.CursorPos())) { Font = Theme.SemiBold(menu.Font.Size) });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(L.T("Settings…", "Réglages…"), null, (_, _) => invoker.BeginInvoke(() => ShowSettingsForm()));
        menu.Items.Add(new ToolStripMenuItem(L.T("Phone remote…", "Télécommande téléphone…"), null, (_, _) => invoker.BeginInvoke(() => ShowRemoteForm())) { Checked = Settings.RemoteEnabled });
        menu.Items.Add(L.T("About LazyScreen…", "À propos de LazyScreen…"), null, (_, _) => invoker.BeginInvoke(() => ShowAbout()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(L.T("Quit LazyScreen", "Quitter LazyScreen"), null, (_, _) => ExitThread());
        // ancrer le menu sur une fenetre invisible pour qu'il se ferme correctement
        Native.ForceForeground(invoker.Handle);
        menu.Show(Native.CursorPos());
    }

    /// <summary>Clic droit sur le titre d'une section : la deplacer ou la masquer.</summary>
    public void ShowSectionMenu(string key, Control owner, Point at)
    {
        var order = Settings.OrderedSections();
        int i = order.IndexOf(key), last = order.Count - 1;
        var menu = DarkMenuRenderer.CreateMenu(Theme.ScaleAt(Native.CursorPos()));
        void Move(string how) { if (Settings.MoveSection(key, how)) { Settings.Save(); RefreshPopup(); } }
        menu.Items.Add(new ToolStripMenuItem(L.T("Move up", "Monter"), null, (_, _) => Move("up")) { Enabled = i > 0 });
        menu.Items.Add(new ToolStripMenuItem(L.T("Move down", "Descendre"), null, (_, _) => Move("down")) { Enabled = i < last });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem(L.T("Move to the top", "Tout en haut"), null, (_, _) => Move("top")) { Enabled = i > 0 });
        menu.Items.Add(new ToolStripMenuItem(L.T("Move to the bottom", "Tout en bas"), null, (_, _) => Move("bottom")) { Enabled = i < last });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(L.T("Hide this section", "Masquer cette section"), null, (_, _) =>
        {
            if (!Settings.HiddenSections.Contains(key)) Settings.HiddenSections.Add(key);
            Settings.Save();
            RefreshPopup();
        });
        ShowMenu(menu, owner, at);
    }

    // ------------------------------------------------------------------ mises a jour

    readonly System.Windows.Forms.Timer updateTimer;
    /// <summary>Version plus recente trouvee sur GitHub (null si a jour ou pas encore verifie).</summary>
    public UpdateInfo AvailableUpdate { get; private set; }
    public bool Updating { get; private set; }
    /// <summary>Pour les captures d'ecran (--render) : simule une mise a jour disponible, en memoire seulement.</summary>
    public void DemoUpdate(UpdateInfo u) => AvailableUpdate = u;
    public string RestartPath { get; private set; }
    public bool UpdatedRestart { get; private set; }
    /// <summary>Resultat de la derniere verification, pour les reglages.</summary>
    public string UpdateStatus { get; private set; }

    async Task AutoCheckUpdates()
    {
        if (!Settings.CheckUpdates || Updating) return;
        if (Settings.LastUpdateCheck is DateTime last && DateTime.Now - last < TimeSpan.FromHours(23)) return;
        await CheckForUpdatesAsync(manual: false);
    }

    /// <summary>Demande a GitHub la derniere version. manual = clic sur "Verifier maintenant" (pas de notification).</summary>
    public async Task<UpdateInfo> CheckForUpdatesAsync(bool manual)
    {
        try
        {
            var u = await Updater.CheckAsync();
            Settings.LastUpdateCheck = DateTime.Now;
            AvailableUpdate = u;
            UpdateStatus = u == null
                ? L.F("Version {0} · up to date", "Version {0} · à jour", Updater.Current.ToString(3))
                : L.F("Version {0} available", "Version {0} disponible", u.Version.ToString(3));
            if (u != null && !manual && Settings.NotifiedVersion != u.Tag)
            {
                Settings.NotifiedVersion = u.Tag;
                tray.ShowBalloonTip(8000, L.T("Update available", "Mise à jour disponible"),
                    L.F("LazyScreen {0} is available. Open LazyScreen to update it in one click.",
                        "LazyScreen {0} est disponible. Ouvrez LazyScreen pour la mettre à jour en un clic.", u.Version.ToString(3)), ToolTipIcon.Info);
            }
            Settings.Save();
            if (u != null) RefreshPopup();
            return u;
        }
        catch (Exception ex)
        {
            Settings.LogLine("Verification des mises a jour impossible : " + ex.Message);
            UpdateStatus = L.T("Could not reach GitHub", "GitHub injoignable");
            if (manual) throw;
            return null;
        }
    }

    /// <summary>Bouton "Mettre a jour" : telecharge, verifie, remplace l'exe et redemarre LazyScreen.</summary>
    public async void StartUpdate(Point near)
    {
        var u = AvailableUpdate;
        if (u == null || Updating) return;
        if (!Updater.CanSelfUpdate(u)) { OpenUrl(u.PageUrl ?? Updater.ReleasesPage); return; }

        bool go;
        KeepPopupOpen = true;
        try
        {
            go = DarkDialog.Ask(near, L.F("Update to version {0}?", "Mettre à jour en version {0} ?", u.Version.ToString(3)),
                L.T("LazyScreen downloads the new version from GitHub, checks it, then restarts. Your settings and profiles are kept.",
                    "LazyScreen télécharge la nouvelle version sur GitHub, la vérifie, puis redémarre. Vos réglages et profils sont conservés."),
                L.T("Update", "Mettre à jour"));
        }
        finally { KeepPopupOpen = false; }
        if (!go) return;

        Updating = true;
        string exe = Updater.ExePath;
        var progress = new Progress<int>(p =>
        {
            tray.Text = L.F("LazyScreen – downloading the update… {0} %", "LazyScreen – téléchargement de la mise à jour… {0} %", p);
            if (popup != null && !popup.IsDisposed) popup.ShowUpdateProgress(p);
        });
        RefreshPopup();
        try
        {
            await Updater.InstallAsync(u, progress);
            RestartPath = exe;
            UpdatedRestart = true;
            RestartRequested = true;
            ExitThread();
        }
        catch (Exception ex)
        {
            Updating = false;
            tray.Text = L.T("LazyScreen – click to open", "LazyScreen – clic pour ouvrir");
            Settings.LogError("mise a jour", ex);
            RefreshPopup();
            DarkDialog.Error(near, ex, L.T("The update failed, nothing was changed. ", "La mise à jour a échoué, rien n'a été modifié. "));
        }
    }

    void ShowMenu(ContextMenuStrip menu, Control owner, Point at)
    {
        KeepPopupOpen = true;
        menu.Closed += (_, _) => { KeepPopupOpen = false; invoker.BeginInvoke(() => menu.Dispose()); };
        menu.Show(owner, at);
    }

    // ------------------------------------------------------------------ telecommande (telephone)

    public RemoteServer Remote { get; private set; }

    public T Invoke<T>(Func<T> f) => invoker.InvokeRequired ? (T)invoker.Invoke(f) : f();

    /// <summary>Allume / eteint la telecommande. Renvoie false si le port n'a pas pu etre ouvert.</summary>
    public bool SetRemoteEnabled(bool on)
    {
        Settings.RemoteEnabled = on;
        Settings.Save();
        Settings.LogLine(on ? "Telecommande activee." : "Telecommande desactivee.");
        if (!on) { Remote?.Stop(); return true; }
        Remote ??= new RemoteServer(this);
        bool ok = Remote.Running || Remote.Start();
        if (!ok) Settings.LogLine("Telecommande : port impossible a ouvrir (" + Remote.LastError + ").");
        return ok;
    }

    Point PopupCenterOrCursor() => popup != null && !popup.IsDisposed && popup.Visible
        ? new Point(popup.Left + popup.Width / 2, popup.Top + popup.Height / 2)
        : Native.CursorPos();

    public bool ConfirmRemotePairing(string name, string ip)
    {
        var pos = remoteForm != null && !remoteForm.IsDisposed
            ? new Point(remoteForm.Left + remoteForm.Width / 2, remoteForm.Top + remoteForm.Height / 2)
            : PopupCenterOrCursor();
        KeepPopupOpen = true;
        try
        {
            return DarkDialog.Ask(pos, L.T("Connect this phone?", "Connecter ce téléphone ?"),
                L.F("\"{0}\" ({1}) wants to control LazyScreen.\nOnly allow it if this is your phone and you just scanned the QR code.", "« {0} » ({1}) veut piloter LazyScreen.\nN'acceptez que si c'est votre téléphone et que vous venez de scanner le QR code.", name, ip),
                L.T("Allow", "Autoriser"), L.T("Refuse", "Refuser"));
        }
        finally { KeepPopupOpen = false; }
    }

    RemoteForm remoteForm;

    public void ShowRemoteForm()
    {
        if (remoteForm != null && !remoteForm.IsDisposed) { remoteForm.Activate(); return; }
        remoteForm = new RemoteForm(this, PopupCenterOrCursor());
        remoteForm.FormClosed += (_, _) => { Remote?.CancelPairing(); remoteForm = null; };
        remoteForm.Show();
    }

    /// <summary>Etat envoye au telephone.</summary>
    public object RemoteState(string error = null)
    {
        if (error == null) { error = pcError; pcError = null; } // echec d'un arret demande plus tot : dit une seule fois
        var mons = DisplayManager.GetMonitors();
        var activeKeys = mons.Where(m => m.Active).Select(m => m.Key).ToHashSet();
        var primary = mons.FirstOrDefault(m => m.Primary)?.Key;
        List<AudioDevice> audio;
        try { audio = AudioManager.GetOutputs(); } catch { audio = new(); }

        object power = null;
        try
        {
            var plan = PowerManager.GetActivePlan();
            var mode = plan == PowerManager.Balanced ? PowerManager.GetMode() : null;
            power = new
            {
                plans = PowerManager.GetPlans().Select(p => new { id = p.Id.ToString(), name = p.Name, on = p.Id == plan }),
                modes = mode == null ? null : new[] { PowerManager.ModeEfficiency, PowerManager.ModeBalanced, PowerManager.ModePerformance }
                    .Select(m => new { id = m.ToString(), name = PowerManager.ModeName(m), on = m == mode }),
                screenOff = PowerManager.GetScreenOff(),
                sleep = PowerManager.GetSleep(),
                timeouts = PowerManager.Timeouts.Select(s => new { s, name = PowerManager.TimeoutText(s) }),
            };
        }
        catch { }

        return new
        {
            error,
            lang = L.Lang,
            pc = Environment.MachineName,
            monitors = mons.Select(m => new
            {
                key = m.Key, number = m.Number, name = m.Name, active = m.Active, primary = m.Primary,
                mode = m.Active ? $"{m.Bounds.Width}×{m.Bounds.Height} · {m.RefreshText}" : null,
            }),
            profiles = Settings.Profiles.Select((p, i) => new
            {
                i, name = p.Name,
                current = p.Monitors.ToHashSet().SetEquals(activeKeys) && (p.Primary == null || p.Primary == primary),
            }),
            audio = audio.Select(a => new { id = a.Id, name = a.Name, on = a.IsDefault }),
            power,
            hidden = Settings.HiddenSections,
            order = Settings.OrderedSections(),
            pending = remoteSnap == null ? null : new { seconds = Math.Max(0, (int)Math.Ceiling((remoteDeadline - DateTime.Now).TotalSeconds)) },
            pcPower = !Settings.RemotePcPower ? null : new
            {
                actions = PcPower.Available().Select(k => new { id = k, name = PcPower.Name(k), warn = PcPower.NeedsForce(k) ? PcPower.LockedWarning : null }),
                pending = pcKind == null ? null : new
                {
                    id = pcKind, text = PcPower.Countdown(pcKind),
                    seconds = Math.Max(0, (int)Math.Ceiling((pcDeadline - DateTime.Now).TotalSeconds)),
                },
            },
        };
    }

    /// <summary>Action demandee par le telephone. Renvoie un message d'erreur, ou null.</summary>
    public string RemoteAction(System.Text.Json.JsonElement a)
    {
        string type = a.TryGetProperty("a", out var t) ? t.GetString() : null;
        string S(string name) => a.TryGetProperty(name, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() : null;
        int I(string name) => a.TryGetProperty(name, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.Number ? v.GetInt32() : -1;

        try
        {
            var mons = DisplayManager.GetMonitors();
            var active = mons.Where(m => m.Active).Select(m => m.Key).ToList();
            string primary = mons.FirstOrDefault(m => m.Primary)?.Key;
            switch (type)
            {
                case "toggle":
                {
                    var m = mons.FirstOrDefault(x => x.Key == S("key")) ?? throw new InvalidOperationException(L.T("Screen not found.", "Écran introuvable."));
                    if (m.Active)
                    {
                        if (active.Count <= 1) return L.T("This is the only screen on.", "C'est le seul écran allumé.");
                        active.Remove(m.Key);
                        if (primary == m.Key) primary = active.FirstOrDefault();
                    }
                    else active.Add(m.Key);
                    var snapT = m.Active && Settings.RemoteConfirm ? DisplayManager.TakeSnapshot() : null; // couper = risque
                    RunRemote(() => DisplayManager.ApplyLayout(active, primary), new LayoutTarget(active, primary, null));
                    if (snapT != null) StartRemotePending(snapT);
                    break;
                }
                case "primary":
                {
                    var key = S("key");
                    if (!active.Contains(key)) return L.T("Turn this screen on first.", "Allumez d'abord cet écran.");
                    RunRemote(() => DisplayManager.SetPrimary(key));
                    break;
                }
                case "allOn":
                {
                    var all = mons.Select(m => m.Key).ToList();
                    var prof = Settings.Profiles.FirstOrDefault(pr => pr.Monitors.Count == all.Count && all.All(pr.Monitors.Contains));
                    var prim = prof?.Primary ?? primary;
                    RunRemote(() => DisplayManager.ApplyLayout(all, prim, prof?.Layout), new LayoutTarget(all, prim, prof?.Layout, prof?.AudioId, prof?.AudioName));
                    break;
                }
                case "profile":
                {
                    int i = I("i");
                    if (i < 0 || i >= Settings.Profiles.Count) return L.T("Profile not found.", "Profil introuvable.");
                    var p = Settings.Profiles[i];
                    bool disables = mons.Any(x => x.Active && !p.Monitors.Contains(x.Key));
                    var snapP = disables && Settings.RemoteConfirm ? DisplayManager.TakeSnapshot() : null;
                    RunRemote(() =>
                    {
                        DisplayManager.ApplyLayout(p.Monitors, p.Primary, p.Layout);
                        SetProfileAudio(p);
                        if (p.Power != null) { try { PowerManager.Apply(p.Power); } catch { } }
                    }, new LayoutTarget(p.Monitors, p.Primary, p.Layout, p.AudioId, p.AudioName));
                    if (snapP != null) StartRemotePending(snapP);
                    break;
                }
                case "keep": ClearRemotePending(); break;
                case "revert": RevertRemotePending(); break;
                case "audio": RunRemote(() => AudioManager.SetDefault(S("id"))); break;
                case "plan": RunRemote(() => PowerManager.SetActivePlan(Guid.Parse(S("id")))); break;
                case "mode": RunRemote(() => PowerManager.SetMode(Guid.Parse(S("id")))); break;
                case "screenOff":
                case "sleep":
                {
                    int sec = I("s");
                    if (!PowerManager.Timeouts.Contains(sec)) return "?";
                    RunRemote(() => { if (type == "sleep") PowerManager.SetSleep(sec); else PowerManager.SetScreenOff(sec); });
                    break;
                }
                case "pc":
                {
                    if (!Settings.RemotePcPower)
                        return L.T("Turn this on first in LazyScreen ⚙ Settings on the PC.", "Activez d'abord cette option dans LazyScreen ⚙ Réglages sur le PC.");
                    var k = S("id");
                    if (!PcPower.Available().Contains(k)) return "?";
                    if (k == "lock") PcPower.Run(k); // sans risque : rien n'est perdu
                    else
                    {
                        // PC verrouille : Windows n'accepte qu'un arret force. On ne le fait que si le telephone a affiche l'avertissement.
                        bool accepted = a.TryGetProperty("force", out var f) && f.ValueKind == System.Text.Json.JsonValueKind.True;
                        if (!accepted && PcPower.NeedsForce(k)) return PcPower.LockedWarning;
                        StartPcPower(k, accepted);
                    }
                    break;
                }
                case "pcCancel": CancelPcPower(); break;
                default: return "?";
            }
            return null;
        }
        catch (Exception ex) { return ex.Message; }
    }

    // ---- veille / redemarrage / arret demandes par le telephone : compte a rebours annulable

    DarkDialog pcDialog;
    string pcKind;
    string pcError;
    DateTime pcDeadline;

    void StartPcPower(string kind, bool force)
    {
        CancelPcPower();
        pcError = null;
        pcKind = kind;
        pcDeadline = DateTime.Now.AddSeconds(PcPower.Delay);
        var d = DarkDialog.PcCountdown(PopupCenterOrCursor(), PcPower.Title(kind),
            L.T("Requested from the phone.", "Demandé depuis le téléphone.") + " " + PcPower.Countdown(kind) + ".",
            PcPower.Delay, result =>
            {
                var k = pcKind;
                pcKind = null;
                pcDialog = null;
                if (result == "cancel" || k == null) return;
                try { PcPower.Run(k, force, msg => invoker.BeginInvoke(() => pcError = msg)); }
                catch (Exception ex) { DarkDialog.Error(PopupCenterOrCursor(), ex, PcPower.Name(k)); }
            });
        pcDialog = d;
    }

    void CancelPcPower()
    {
        var d = pcDialog;
        pcKind = null; // la fermeture ne lance plus rien
        pcDialog = null;
        if (d != null && !d.IsDisposed) d.CloseWith("cancel");
    }

    // ---- "Garder cette configuration ?" sur le telephone (option)

    DisplaySnapshot remoteSnap;
    DateTime remoteDeadline;
    int remotePendingGen;
    System.Windows.Forms.Timer remotePendingTimer;

    /// <summary>Apres une action risquee depuis le telephone : sans "Garder" sur le telephone, l'ancienne configuration revient.</summary>
    void StartRemotePending(DisplaySnapshot snap)
    {
        ClearRemotePending();
        remoteSnap = snap;
        remoteDeadline = DateTime.Now.AddSeconds(Settings.ConfirmDelay);
        remotePendingGen = displayGen;
        remotePendingTimer = new System.Windows.Forms.Timer { Interval = 500 };
        remotePendingTimer.Tick += (_, _) =>
        {
            if (displayGen != remotePendingGen) { ClearRemotePending(); return; } // autre action entre-temps : on garde
            if (DateTime.Now >= remoteDeadline) RevertRemotePending();
        };
        remotePendingTimer.Start();
    }

    void ClearRemotePending()
    {
        remotePendingTimer?.Stop();
        remotePendingTimer?.Dispose();
        remotePendingTimer = null;
        remoteSnap = null;
    }

    void RevertRemotePending()
    {
        var snap = remoteSnap;
        ClearRemotePending();
        if (snap == null) return;
        RunRemote(() => DisplayManager.Restore(snap));
    }

    /// <summary>Execute une action du telephone sans boite de dialogue ; la fenetre du PC se met a jour si elle est ouverte.</summary>
    void RunRemote(Action change, LayoutTarget watch = null)
    {
        bool wasOpen = popup != null && !popup.IsDisposed && popup.Visible && popup.WindowState != FormWindowState.Minimized;
        Point oldCenter = wasOpen ? new Point(popup.Left + popup.Width / 2, popup.Top + popup.Height / 2) : default;
        if (wasOpen) ClosePopup();
        KeepPopupOpen = true;
        displayGen++;
        try { change(); Thread.Sleep(200); }
        finally { KeepPopupOpen = false; }
        if (watch != null) WatchLayout(watch);
        if (!wasOpen) return;

        // on rouvre la fenetre un peu plus tard, quand Windows a fini de reconfigurer les ecrans,
        // a son ancienne place si cet ecran est toujours allume (sinon la ou est la souris), et sans boite d'erreur
        var t = new System.Windows.Forms.Timer { Interval = 700 };
        t.Tick += (_, _) =>
        {
            t.Stop(); t.Dispose();
            try
            {
                var mons = DisplayManager.GetMonitors();
                var at = mons.Any(m => m.Active && m.Bounds.Contains(oldCenter)) ? oldCenter : Native.CursorPos();
                ShowPopup(at, true, false);
            }
            catch (Exception ex) { Settings.LogError("reouverture de la fenetre", ex); }
        };
        t.Start();
    }

    protected override void ExitThreadCore()
    {
        Remote?.Stop();
        tray.Visible = false;
        tray.Dispose();
        cornerTimer.Stop();
        trimTimer.Stop();
        updateTimer.Stop();
        base.ExitThreadCore();
    }
}
