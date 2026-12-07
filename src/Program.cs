namespace LazyScreen;

internal static class Program
{
    const string MutexName = @"Local\LazyScreen_SingleInstance";
    const string ShowEventName = @"Local\LazyScreen_Show";

    static bool crashShowing;
    static DateTime lastCrashDialog;

    /// <summary>Filet de securite : toute erreur non prevue est ecrite dans log.txt (rien n'est envoye).</summary>
    static void InstallCrashLog()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        // erreur dans l'interface : on la note, on previent, et l'appli continue
        Application.ThreadException += (_, e) =>
        {
            Settings.LogError("interface", e.Exception);
            // pas de rafale de fenetres si l'erreur se repete (ex. pendant un dessin)
            if (crashShowing || (DateTime.Now - lastCrashDialog).TotalSeconds < 30) return;
            crashShowing = true;
            try
            {
                string r = DarkDialog.Crash(Native.CursorPos(), e.Exception.Message);
                if (r == "report") App.OpenUrl(App.FeedbackUrl);
                else if (r == "diag") DarkDialog.CopyDiagnostic(Native.CursorPos());
            }
            catch { }
            finally { crashShowing = false; lastCrashDialog = DateTime.Now; }
        };
        // erreur dans un fil d'arriere-plan : Windows ferme l'appli, on garde au moins la trace
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Settings.LogError(e.IsTerminating ? "fatale (l'appli s'est fermee)" : "arriere-plan", e.ExceptionObject as Exception ?? new Exception(e.ExceptionObject?.ToString()));
        TaskScheduler.UnobservedTaskException += (_, e) => { Settings.LogError("tache", e.Exception); e.SetObserved(); };
    }

    [STAThread]
    static void Main(string[] args)
    {
        InstallCrashLog();
        ApplicationConfiguration.Initialize();
#if DEBUG
        // test du filet de securite (versions de developpement seulement)
        if (args.Contains("--test-crash"))
        {
            var f = new Form { Text = "test", ShowInTaskbar = false, Opacity = 0 };
            f.Shown += (_, _) => { var t = new System.Windows.Forms.Timer { Interval = 200 }; t.Tick += (_, _) => { t.Stop(); throw new InvalidOperationException("Test crash (UI)"); }; t.Start(); };
            Application.Run(f);
            return;
        }
        if (args.Contains("--test-crash-bg")) { new Thread(() => throw new InvalidOperationException("Test crash (background)")).Start(); Thread.Sleep(3000); return; }
#endif
        Settings.MigrateFromOldName(); // ancien nom : ChangeScreen
        L.Init(Settings.Load().Language); // anglais si rien n'est choisi

        // LazyScreen.exe --profile "Mode Film" : applique le profil et quitte (raccourcis bureau)
        int pi = Array.FindIndex(args, a => a.Equals("--profile", StringComparison.OrdinalIgnoreCase));
        if (pi >= 0 && pi + 1 < args.Length)
        {
            var settings = Settings.Load();
            var prof = settings.Profiles.FirstOrDefault(p => p.Name.Equals(args[pi + 1], StringComparison.OrdinalIgnoreCase));
            if (prof == null) { DarkDialog.Error(Native.CursorPos(), L.F("Profile \"{0}\" not found.", "Profil « {0} » introuvable.", args[pi + 1])); return; }
            try
            {
                DisplayManager.ApplyLayout(prof.Monitors, prof.Primary, prof.Layout);
                { var a0 = AudioManager.Resolve(prof.AudioId, prof.AudioName); if (a0 != null) AudioManager.SetDefault(a0); }
                if (prof.Power != null) PowerManager.Apply(prof.Power);
                // un ecran qui sort de veille peut faire remettre a Windows son ancienne disposition : on verifie ~12 s
                for (int s = 0, fixes = 0, audioFixes = 0; s < 12; s++)
                {
                    Thread.Sleep(1000);
                    // la sortie son HDMI de la TV peut n'apparaitre qu'apres le rallumage de l'ecran
                    if ((prof.AudioId != null || prof.AudioName != null) && audioFixes < 3)
                    {
                        try
                        {
                            var want = AudioManager.Resolve(prof.AudioId, prof.AudioName); // retrouvee par son nom si son identifiant a change
                            if (want != null && AudioManager.GetDefaultId() != want)
                            { audioFixes++; Settings.LogLine($"Raccourci {prof.Name} : sortie son remise ({audioFixes})."); AudioManager.SetDefault(want); }
                        }
                        catch { }
                    }
                    if (fixes >= 3 || DisplayManager.Matches(prof.Monitors, prof.Primary, prof.Layout)) continue;
                    fixes++;
                    Settings.LogLine($"Raccourci {prof.Name} : disposition changee par Windows, reapplication ({fixes}).");
                    DisplayManager.ApplyLayout(prof.Monitors, prof.Primary, prof.Layout);
                }
            }
            catch (Exception ex) { DarkDialog.Error(Native.CursorPos(), ex); }
            return;
        }

        // LazyScreen.exe --diag fichier.txt : lecture seule, pour verifier la detection
        int di = Array.FindIndex(args, a => a.Equals("--diag", StringComparison.OrdinalIgnoreCase));
        if (di >= 0 && di + 1 < args.Length)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(Diagnostics.Build(Settings.Load())).AppendLine("[Details]");
            try
            {
                foreach (var m in DisplayManager.GetMonitors())
                    sb.AppendLine($"ECRAN {m.Number} | {m.Name} | actif={m.Active} principal={m.Primary} | {m.GdiName} | {m.Bounds} | dpi={Theme.ScaleAt(m.Bounds.Location):0.00} | gdi2={Native.GdiNameForMonitorPath(m.Key)} | {m.RefreshText} | dispo: {string.Join(",", DisplayManager.GetRefreshRates(m.GdiName, m.Bounds.Width, m.Bounds.Height))} | {m.Key}");
            }
            catch (Exception ex) { sb.AppendLine("ERREUR ecrans: " + ex); }
            try
            {
                var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LazyScreen", "settings.json");
                var st = System.Text.Json.JsonSerializer.Deserialize<Settings>(File.ReadAllText(path));
                sb.AppendLine($"REGLAGES | profils={st?.Profiles?.Count} | langue={st?.Language}");
            }
            catch (Exception ex) { sb.AppendLine("ERREUR reglages: " + ex.GetType().Name + " " + ex.Message); }
            try { foreach (var a in AudioManager.GetOutputs()) sb.AppendLine($"SON | {a.Name} | defaut={a.IsDefault}"); }
            catch (Exception ex) { sb.AppendLine("ERREUR son: " + ex); }
            try { foreach (var pl in PowerManager.GetPlans()) sb.AppendLine($"ENERGIE | {pl.Name} | {pl.Id} | actif={pl.Id == PowerManager.GetActivePlan()}"); sb.AppendLine($"ENERGIE | mode={PowerManager.GetMode()} | ecran={PowerManager.GetScreenOff()} | veille={PowerManager.GetSleep()} | batterie={PowerManager.OnBattery}"); }
            catch (Exception ex) { sb.AppendLine("ERREUR energie: " + ex); }
            try { foreach (var w in WindowMover.GetWindows()) sb.AppendLine($"FENETRE | {w.ProcessName} | {w.Title} | {w.MonitorGdi}"); }
            catch (Exception ex) { sb.AppendLine("ERREUR fenetres: " + ex); }
            File.WriteAllText(args[di + 1], sb.ToString());
            return;
        }

        // LazyScreen.exe --render dossier : dessine les fenetres dans des images (verification visuelle)
        int ri = Array.FindIndex(args, a => a.Equals("--render", StringComparison.OrdinalIgnoreCase));
        if (ri >= 0 && ri + 1 < args.Length)
        {
            var app0 = new App(false);
            int li = Array.FindIndex(args, x => x.Equals("--lang", StringComparison.OrdinalIgnoreCase));
            if (li >= 0 && li + 1 < args.Length) L.Init(args[li + 1]); // captures dans une langue donnee (en memoire seulement)
            if (args.Any(a => a.Equals("--demo", StringComparison.OrdinalIgnoreCase)))
            {
                // capture d'ecran pour la page GitHub : en memoire seulement, rien n'est enregistre
                app0.Settings.SupporterCode = null;
                app0.Settings.HiddenSections = new(); // toutes les sections visibles sur les captures
                app0.Settings.SectionOrder = new(); // ordre par defaut sur les captures
                app0.Settings.SettingsOrder = new(); app0.Settings.SettingsCollapsed = new();
                string[] demo = { "All screens", "Desk", "Movie night" };
                for (int i = 0; i < Math.Min(demo.Length, app0.Settings.Profiles.Count); i++) app0.Settings.Profiles[i].Name = demo[i];
            }
            var at = new Point(200, 200);
            void Snap(Form f, string name)
            {
                f.Show(); Application.DoEvents(); Thread.Sleep(300); Application.DoEvents();
                using var bmp = new Bitmap(f.Width, f.Height);
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                bmp.Save(Path.Combine(args[ri + 1], name + ".png"));
                app0.KeepPopupOpen = true; f.Close(); app0.KeepPopupOpen = false;
            }
            Snap(new PopupForm(app0, at), "popup");
            var savedCollapsed = app0.Settings.CollapsedSections;
            app0.Settings.CollapsedSections = new() { "profiles", "screens", "sound" };
            Snap(new PopupForm(app0, at), "popup-collapsed");
            app0.Settings.CollapsedSections = savedCollapsed;
            var savedHidden = app0.Settings.HiddenSections; // en memoire seulement
            app0.Settings.HiddenSections = new() { "sound", "windows" };
            Snap(new PopupForm(app0, at), "popup-hidden");
            app0.Settings.HiddenSections = savedHidden;
            var savedOrder = app0.Settings.SectionOrder; // en memoire seulement
            app0.Settings.SectionOrder = new() { "sound", "windows", "profiles" };
            Snap(new PopupForm(app0, at), "popup-order");
            app0.Settings.SectionOrder = savedOrder;
            Snap(new WindowPickerForm(app0, at), "picker");
            Snap(new SupporterForm(app0.Settings, at), "supporter");
            Snap(DarkDialog.CreateDonateInfo(at), "donate");
            if (app0.Settings.RemoteEnabled) { app0.Remote?.Start(); Snap(new RemoteForm(app0, at), "remote"); }
            Snap(new SettingsForm(app0, at), "settings");
            app0.DemoUpdate(new UpdateInfo(new Version(1, 5, 0), "v1.5.0", Updater.ReleasesPage, "LazyScreen.exe",
                "https://github.com/" + Updater.Repo + "/releases/download/v1.5.0/LazyScreen.exe", 1, "00"));
            Snap(new PopupForm(app0, at), "popup-update");
            Snap(new SettingsForm(app0, at), "settings-update");
            app0.DemoUpdate(null);
            var savedSO = app0.Settings.SettingsOrder; var savedSC = app0.Settings.SettingsCollapsed; // en memoire seulement
            app0.Settings.SettingsOrder = new() { "remote", "sections" };
            app0.Settings.SettingsCollapsed = new() { "general", "safety", "support" };
            Snap(new SettingsForm(app0, at), "settings-order");
            app0.Settings.SettingsOrder = savedSO; app0.Settings.SettingsCollapsed = savedSC;
            Snap(DarkDialog.PcCountdown(at, PcPower.Title("restart"), L.T("Requested from the phone.", "Demandé depuis le téléphone.") + " " + PcPower.Countdown("restart") + ".", PcPower.Delay, _ => { }), "pc-countdown"); // le rendu ne lance rien
            var tv = DisplayManager.GetMonitors().FirstOrDefault(m => m.Active && m.IsTvLike);
            if (tv != null) Snap(new PopupForm(app0, new Point(tv.Bounds.X + 100, tv.Bounds.Y + 100)), "popup-tv");
            app0.ExitThread();
            return;
        }

        // LazyScreen.exe --enable-all : rallume tous les ecrans branches (depannage)
        if (args.Any(a => a.Equals("--enable-all", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                var mons = DisplayManager.GetMonitors();
                DisplayManager.ApplyLayout(mons.Select(m => m.Key).ToList(), mons.FirstOrDefault(m => m.Primary)?.Key);
            }
            catch (Exception ex) { DarkDialog.Error(Native.CursorPos(), ex); }
            return;
        }

        // LazyScreen.exe --set-mode "LG TV" 2560 1440 60 : change la definition d'un ecran (depannage)
        int si = Array.FindIndex(args, a => a.Equals("--set-mode", StringComparison.OrdinalIgnoreCase));
        if (si >= 0 && si + 4 < args.Length)
        {
            try
            {
                var m = DisplayManager.GetMonitors().First(x => x.Active && x.Name.Contains(args[si + 1], StringComparison.OrdinalIgnoreCase));
                DisplayManager.ApplyRememberedModes(new Dictionary<string, int[]>
                {
                    [m.Key] = new[] { m.Bounds.X, m.Bounds.Y, int.Parse(args[si + 2]), int.Parse(args[si + 3]), int.Parse(args[si + 4]) }
                });
                DisplayManager.GetMonitors(); // memorise le nouveau mode
            }
            catch (Exception ex) { DarkDialog.Error(Native.CursorPos(), ex); }
            return;
        }

        // LazyScreen.exe --check-code "email" "CODE" : verifie un code donateur (code retour 0 = valide)
        int ci = Array.FindIndex(args, a => a.Equals("--check-code", StringComparison.OrdinalIgnoreCase));
        if (ci >= 0 && ci + 2 < args.Length)
        {
            Environment.ExitCode = Supporter.IsValid(args[ci + 1], args[ci + 2]) ? 0 : 1;
            return;
        }

        bool trayOnly = args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));

        // L'appli s'appelait "ScreenPilot" : si l'ancienne version tourne encore, on la ferme
        // (sinon deux coins actifs, et la telecommande du telephone resterait sur l'ancienne).
        foreach (var old in System.Diagnostics.Process.GetProcessesByName("Screen" + "Pilot"))
        {
            try { old.Kill(); old.WaitForExit(3000); Settings.LogLine("Ancienne version (ScreenPilot) fermee."); }
            catch { }
            finally { old.Dispose(); }
        }

        using var mutex = new Mutex(true, MutexName, out bool first);
        if (!first)
        {
            // Deja lance : on demande a l'instance existante d'ouvrir sa fenetre a l'endroit de la souris
            Native.AllowSetForegroundWindow(Native.ASFW_ANY);
            try { using var ev = EventWaitHandle.OpenExisting(ShowEventName); ev.Set(); } catch { }
            return;
        }

        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        var app = new App(showPopup: !trayOnly);

        var listener = new Thread(() =>
        {
            while (true)
            {
                showEvent.WaitOne();
                app.ShowPopupFromOtherInstance();
            }
        }) { IsBackground = true };
        listener.Start();

        Application.Run(app);

        if (app.RestartRequested)
        {
            // on libere l'instance unique avant de relancer, sinon la nouvelle se fermerait aussitot
            try { mutex.ReleaseMutex(); } catch { }
            mutex.Dispose();
            // apres une mise a jour : le nouvel exe est au meme endroit que l'ancien
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(app.RestartPath ?? Environment.ProcessPath, app.UpdatedRestart ? "--tray --updated" : "--tray") { UseShellExecute = false }); }
            catch (Exception ex) { Settings.LogError("relance", ex); }
        }
    }
}
