using System.Text.Json;
using Microsoft.Win32;

namespace LazyScreen;

public class Profile
{
    public string Name { get; set; }
    public List<string> Monitors { get; set; } = new();   // cles des ecrans allumes
    public string Primary { get; set; }
    public string AudioId { get; set; }
    public string AudioName { get; set; }
    /// <summary>Disposition complete : cle de l'ecran -> [x, y, largeur, hauteur, Hz] (principal en 0,0).</summary>
    public Dictionary<string, int[]> Layout { get; set; }
    /// <summary>Reglages d'energie du profil (null = le profil ne touche pas a l'energie).</summary>
    public PowerSettings Power { get; set; }
}

/// <summary>Telephone autorise a piloter LazyScreen.</summary>
public class RemoteDevice
{
    public string Id { get; set; }
    public string Name { get; set; }
    /// <summary>Cle secrete partagee (base64), transmise une seule fois par le QR code.</summary>
    public string Key { get; set; }
    public DateTime Added { get; set; }
    public DateTime? LastSeen { get; set; }
}

public class Settings
{
    /// <summary>"en" (defaut) ou "fr".</summary>
    public string Language { get; set; }
    public bool HotCorner { get; set; } = true;
    public bool EmergencyGesture { get; set; } = true;
    /// <summary>Temps dans le coin avant d'ouvrir la fenetre, en millisecondes.</summary>
    public int HotCornerDelayMs { get; set; } = 450;
    /// <summary>Temps dans le coin avant le geste de secours (tout rallumer), en millisecondes.</summary>
    public int RescueGestureMs { get; set; } = 3000;
    /// <summary>Delai reel du geste de secours : toujours au moins 1 s apres l'ouverture par le coin actif.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int RescueDelayMs => HotCorner ? Math.Max(RescueGestureMs, HotCornerDelayMs + 1000) : RescueGestureMs;
    /// <summary>Delai de la question "Garder cette configuration ?" en secondes ; 0 = ne pas demander.</summary>
    public int ConfirmSeconds { get; set; } = 15;
    /// <summary>Dernier delai choisi, pour le retrouver quand on reactive la question.</summary>
    public int LastConfirmSeconds { get; set; } = 15;
    /// <summary>Delai a utiliser (meme si la question est desactivee sur le PC).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int ConfirmDelay => ConfirmSeconds > 0 ? ConfirmSeconds : (LastConfirmSeconds > 0 ? LastConfirmSeconds : 15);
    /// <summary>Demander aussi "Garder cette configuration ?" sur le telephone apres une action risquee.</summary>
    public bool RemoteConfirm { get; set; }

    /// <summary>Telecommande depuis un telephone (desactivee par defaut).</summary>
    public bool RemoteEnabled { get; set; }
    public int RemotePort { get; set; } = 47823;
    public List<RemoteDevice> RemoteDevices { get; set; } = new();

    /// <summary>Donateur : nom/e-mail et code recu. Si valides, le bouton de don est masque.</summary>
    public string SupporterName { get; set; }
    public string SupporterCode { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsSupporter => Supporter.IsValid(SupporterName, SupporterCode);
    public List<Profile> Profiles { get; set; } = new();
    /// <summary>Position de la fenetre par ecran : cle de l'ecran -> [x, y] relatifs a sa zone de travail.</summary>
    public Dictionary<string, int[]> PopupPositions { get; set; } = new();
    /// <summary>Sections repliees dans la fenetre principale ("profiles", "screens", "sound", "power", "windows").</summary>
    public List<string> CollapsedSections { get; set; } = new();

    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LazyScreen");
    static readonly string FilePath = Path.Combine(Dir, "settings.json");
    static readonly JsonSerializerOptions Opts = new() { WriteIndented = true };

    static readonly string BackupPath = Path.Combine(Dir, "settings.bak");
    static readonly string LogPath = Path.Combine(Dir, "log.txt");

    /// <summary>
    /// Vrai si le fichier existant n'a pas pu etre lu : on travaille alors en memoire
    /// SANS jamais ecraser le fichier (sinon on effacerait les profils).
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool ReadOnlyBecauseLoadFailed { get; private set; }

    /// <summary>
    /// L'appli s'appelait "ChangeScreen" : on recupere ses reglages (profils, positions, don...)
    /// et son lancement avec Windows. A appeler au tout debut du programme.
    /// </summary>
    public static void MigrateFromOldName()
    {
        // anciens noms, du plus recent au plus ancien (ecrits en deux morceaux pour survivre aux renommages)
        string[] oldNames = { "Screen" + "Pilot", "Change" + "Screen" };
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        bool migrated = false;

        foreach (var old in oldNames)
        {
            try
            {
                string oldDir = Path.Combine(appData, old);
                if (Directory.Exists(oldDir) && !File.Exists(FilePath))
                {
                    Directory.CreateDirectory(Dir);
                    foreach (var f in Directory.GetFiles(oldDir))
                    {
                        string dest = Path.Combine(Dir, Path.GetFileName(f));
                        if (!File.Exists(dest)) File.Copy(f, dest);
                    }
                    Log($"Reglages recuperes depuis l'ancien dossier {old}.");
                    migrated = true;
                }
            }
            catch (Exception ex) { Log("Migration des reglages : " + ex.Message); }

            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(RunKey, true);
                if (k?.GetValue(old) != null)
                {
                    k.DeleteValue(old, false);
                    k.SetValue(RunName, $"\"{Environment.ProcessPath}\" --tray");
                    Log($"Lancement avec Windows : {old} remplace par {RunName}.");
                    migrated = true;
                }
            }
            catch { }
        }

        if (migrated) FixOldDesktopShortcuts(oldNames);
    }

    /// <summary>
    /// Les icones du bureau creees par l'ancien nom pointent vers un exe qui n'existe plus :
    /// on les fait pointer vers le nouvel exe et on les renomme ("Film (ScreenPilot)" -> "Film (LazyScreen)").
    /// </summary>
    static void FixOldDesktopShortcuts(string[] oldNames)
    {
        try
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic sh = shell;
            foreach (var path in Directory.GetFiles(desktop, "*.lnk"))
            {
                try
                {
                    dynamic lnk = sh.CreateShortcut(path);
                    string target = (string)lnk.TargetPath ?? "";
                    string exe = Path.GetFileNameWithoutExtension(target);
                    if (!oldNames.Any(o => exe.Equals(o, StringComparison.OrdinalIgnoreCase))) { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(lnk); continue; }
                    lnk.TargetPath = Environment.ProcessPath;
                    lnk.WorkingDirectory = Path.GetDirectoryName(Environment.ProcessPath);
                    lnk.IconLocation = Environment.ProcessPath + ",0";
                    lnk.Save();
                    System.Runtime.InteropServices.Marshal.FinalReleaseComObject(lnk);

                    string name = Path.GetFileNameWithoutExtension(path);
                    foreach (var o in oldNames) name = name.Replace(o, RunName);
                    string newPath = Path.Combine(desktop, name + ".lnk");
                    if (!newPath.Equals(path, StringComparison.OrdinalIgnoreCase) && !File.Exists(newPath)) File.Move(path, newPath);
                    Log($"Icone du bureau mise a jour : {Path.GetFileName(newPath)}");
                }
                catch (Exception ex) { Log($"Icone du bureau {Path.GetFileName(path)} : {ex.Message}"); }
            }
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
        }
        catch (Exception ex) { Log("Mise a jour des icones du bureau : " + ex.Message); }
    }

    public static Settings Load()
    {
        if (!File.Exists(FilePath))
        {
            // pas de fichier : peut-etre une ecriture interrompue, on tente la sauvegarde
            var fromBak = TryRead(BackupPath, out _);
            return fromBak ?? new Settings();
        }

        // Le fichier peut etre bloque un instant (antivirus, autre programme) : on reessaie
        string lastError = null;
        for (int attempt = 0; attempt < 10; attempt++)
        {
            var s = TryRead(FilePath, out lastError);
            if (s != null) return s;
            Thread.Sleep(150);
        }

        // Illisible : on essaie la sauvegarde automatique
        var bak = TryRead(BackupPath, out _);
        Log($"Lecture impossible de settings.json ({lastError}). " + (bak != null ? "Sauvegarde settings.bak utilisee." : "Aucune sauvegarde lisible."));
        if (bak != null) return bak;

        // Rien de lisible : on garde une copie du fichier abime et on ne l'ecrase pas
        try { File.Copy(FilePath, Path.Combine(Dir, $"settings.unreadable-{DateTime.Now:yyyyMMdd-HHmmss}.json"), true); } catch { }
        return new Settings { ReadOnlyBecauseLoadFailed = true };
    }

    static Settings TryRead(string path, out string error)
    {
        error = null;
        try
        {
            if (!File.Exists(path)) { error = "absent"; return null; }
            string json;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var sr = new StreamReader(fs)) json = sr.ReadToEnd();
            if (string.IsNullOrWhiteSpace(json)) { error = "vide"; return null; }
            return JsonSerializer.Deserialize<Settings>(json, Opts);
        }
        catch (Exception ex) { error = ex.GetType().Name + ": " + ex.Message; return null; }
    }

    /// <summary>Ecriture sure : fichier temporaire puis remplacement, avec sauvegarde de l'ancienne version.</summary>
    public void Save()
    {
        if (ReadOnlyBecauseLoadFailed)
        {
            Log("Enregistrement ignore : le fichier de reglages existant n'a pas pu etre lu, il n'est pas ecrase.");
            return;
        }
        try
        {
            Directory.CreateDirectory(Dir);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Opts));
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, BackupPath, true);
            else File.Move(tmp, FilePath);
        }
        catch (Exception ex) { Log("Erreur d'enregistrement : " + ex.Message); }
    }

    public static void LogLine(string msg) => Log(msg);

    /// <summary>Dossier des reglages et du journal (%APPDATA%\LazyScreen).</summary>
    public static string DataFolder => Dir;

    /// <summary>Erreur detaillee (plantage, message d'erreur) : version, Windows et pile d'appels.</summary>
    public static void LogError(string what, Exception ex)
    {
        var v = typeof(Settings).Assembly.GetName().Version;
        Log($"ERREUR {what} | LazyScreen {v?.ToString(3)} | {Environment.OSVersion.VersionString} | {(Environment.Is64BitProcess ? "x64" : "x86")}{Environment.NewLine}{ex}");
    }

    static readonly object logLock = new();

    static void Log(string msg)
    {
        try
        {
            lock (logLock)
            {
                Directory.CreateDirectory(Dir);
                // journal limite : au-dela de 256 Ko, l'ancien devient log.old.txt (jamais plus de ~512 Ko au total)
                var fi = new FileInfo(LogPath);
                if (fi.Exists && fi.Length > 256 * 1024) File.Move(LogPath, Path.Combine(Dir, "log.old.txt"), true);
                File.AppendAllText(LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {msg}{Environment.NewLine}");
            }
        }
        catch { }
    }

    // ------------------------------------------------------------------ demarrage avec Windows

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "LazyScreen";

    public static bool StartWithWindows
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(RunName) != null;
        }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue(RunName, $"\"{Environment.ProcessPath}\" --tray");
            else k.DeleteValue(RunName, false);
        }
    }

    // ------------------------------------------------------------------ raccourcis bureau

    public static string CreateDesktopShortcut(string name, string args, string description)
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string safe = string.Concat(name.Split(Path.GetInvalidFileNameChars()));
        string path = Path.Combine(desktop, safe + ".lnk");
        var t = Type.GetTypeFromProgID("WScript.Shell");
        dynamic shell = Activator.CreateInstance(t);
        dynamic lnk = shell.CreateShortcut(path);
        lnk.TargetPath = Environment.ProcessPath;
        lnk.Arguments = args ?? "";
        lnk.WorkingDirectory = Path.GetDirectoryName(Environment.ProcessPath);
        lnk.IconLocation = Environment.ProcessPath + ",0";
        lnk.Description = description ?? "";
        lnk.Save();
        System.Runtime.InteropServices.Marshal.FinalReleaseComObject(lnk);
        System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
        return path;
    }
}
