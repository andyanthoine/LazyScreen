using System.Runtime.InteropServices;

namespace LazyScreen;

/// <summary>Reglages d'energie memorises dans un profil.</summary>
public class PowerSettings
{
    public string PlanId { get; set; }
    public string PlanName { get; set; }
    /// <summary>Mode d'alimentation de Windows 11 (seulement avec le mode "Utilisation normale"), null = inchange.</summary>
    public string Mode { get; set; }
    public int? ScreenOffSec { get; set; }
    public int? SleepSec { get; set; }
}

public record PowerPlan(Guid Id, string Name);

/// <summary>Modes de gestion de l'alimentation, mode d'alimentation (Windows 11), extinction de l'ecran et mise en veille.</summary>
public static class PowerManager
{
    public static readonly Guid Balanced = new("381b4222-f694-41f0-9685-ff5bb260df2e");
    public static readonly Guid PowerSaver = new("a1841308-3541-4fab-bc81-f71556f20b4a");
    public static readonly Guid HighPerformance = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    public static readonly Guid Ultimate = new("e9a42b02-d5df-448d-aa00-03f14749eb61");

    // Modes d'alimentation (curseur de Windows 10 / 11), seulement avec le mode "Utilisation normale"
    public static readonly Guid ModeEfficiency = new("961cc777-2547-4f9d-8174-7d86181b8a7a");
    public static readonly Guid ModeBalanced = Guid.Empty;
    public static readonly Guid ModePerformance = new("ded574b5-45a0-4f42-8737-46345c09c238");

    static readonly Guid SubVideo = new("7516b95f-f776-4464-8c53-06167f40cc99");
    static readonly Guid VideoIdle = new("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e");
    static readonly Guid SubSleep = new("238c9fa8-0aad-41ed-83f4-97be242c8f20");
    static readonly Guid StandbyIdle = new("29f6c1db-86da-48c5-9fdb-f2b67b1f44da");

    /// <summary>Delais proposes, en secondes (0 = jamais), comme dans les parametres de Windows.</summary>
    public static readonly int[] Timeouts = { 60, 120, 180, 300, 600, 900, 1200, 1800, 2700, 3600, 7200, 10800, 18000, 0 };

    // ------------------------------------------------------------------ P/Invoke

    const uint ACCESS_SCHEME = 16;
    const uint ERROR_NO_MORE_ITEMS = 259;

    [DllImport("powrprof.dll")]
    static extern uint PowerEnumerate(IntPtr root, IntPtr scheme, IntPtr sub, uint access, uint index, byte[] buffer, ref uint size);
    [DllImport("powrprof.dll")]
    static extern uint PowerReadFriendlyName(IntPtr root, ref Guid scheme, IntPtr sub, IntPtr setting, byte[] buffer, ref uint size);
    [DllImport("powrprof.dll")]
    static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
    [DllImport("powrprof.dll")]
    static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
    [DllImport("powrprof.dll")]
    static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
    [DllImport("powrprof.dll")]
    static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
    [DllImport("powrprof.dll")]
    static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);
    [DllImport("powrprof.dll")]
    static extern uint PowerWriteDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);
    [DllImport("powrprof.dll")]
    static extern uint PowerGetEffectiveOverlayScheme(out Guid overlay);
    [DllImport("powrprof.dll")]
    static extern uint PowerSetActiveOverlayScheme(Guid overlay);
    [DllImport("kernel32.dll")]
    static extern IntPtr LocalFree(IntPtr p);

    [StructLayout(LayoutKind.Sequential)]
    struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public uint BatteryLifeTime, BatteryFullLifeTime;
    }
    [DllImport("kernel32.dll")]
    static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

    /// <summary>Vrai si le PC fonctionne sur batterie : on lit / ecrit alors les reglages "sur batterie".</summary>
    public static bool OnBattery => GetSystemPowerStatus(out var s) && s.ACLineStatus == 0;

    // ------------------------------------------------------------------ modes de gestion

    public static List<PowerPlan> GetPlans()
    {
        var list = new List<PowerPlan>();
        var buf = new byte[16];
        for (uint i = 0; ; i++)
        {
            uint size = 16;
            uint r = PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ACCESS_SCHEME, i, buf, ref size);
            if (r == ERROR_NO_MORE_ITEMS || r != 0) break;
            var id = new Guid(buf);
            if (list.Any(p => p.Id == id)) continue; // Windows liste parfois un mode deux fois
            list.Add(new PowerPlan(id, StandardName(id) ?? FriendlyName(id)));
        }
        // ordre habituel : economie, normal, performances, puis les autres
        int Rank(Guid g) => g == PowerSaver ? 0 : g == Balanced ? 1 : g == HighPerformance ? 2 : g == Ultimate ? 3 : 4;
        return list.OrderBy(p => Rank(p.Id)).ThenBy(p => p.Name).ToList();
    }

    /// <summary>Les modes standard de Windows, dans la langue de l'appli (Windows les donne dans la sienne).</summary>
    static string StandardName(Guid id) =>
        id == PowerSaver ? L.T("Power saver", "Économie d'énergie")
        : id == Balanced ? L.T("Balanced", "Utilisation normale")
        : id == HighPerformance ? L.T("High performance", "Hautes performances")
        : id == Ultimate ? L.T("Ultimate performance", "Performances optimales")
        : null;

    static string FriendlyName(Guid id)
    {
        uint size = 0;
        PowerReadFriendlyName(IntPtr.Zero, ref id, IntPtr.Zero, IntPtr.Zero, null, ref size);
        if (size == 0) return id.ToString();
        var buf = new byte[size];
        if (PowerReadFriendlyName(IntPtr.Zero, ref id, IntPtr.Zero, IntPtr.Zero, buf, ref size) != 0) return id.ToString();
        return System.Text.Encoding.Unicode.GetString(buf, 0, (int)size).TrimEnd('\0');
    }

    public static Guid GetActivePlan()
    {
        if (PowerGetActiveScheme(IntPtr.Zero, out var p) != 0) return Guid.Empty;
        try { return Marshal.PtrToStructure<Guid>(p); }
        finally { LocalFree(p); }
    }

    public static void SetActivePlan(Guid id)
    {
        uint r = PowerSetActiveScheme(IntPtr.Zero, ref id);
        if (r != 0) throw new InvalidOperationException(L.F("Windows refused to change the power plan (error {0}).", "Windows a refusé de changer le mode de gestion de l'alimentation (erreur {0}).", r));
    }

    // ------------------------------------------------------------------ mode d'alimentation (Windows 10 / 11)

    /// <summary>Mode d'alimentation actuel, ou null si Windows ne le gere pas.</summary>
    public static Guid? GetMode()
    {
        try { return PowerGetEffectiveOverlayScheme(out var g) == 0 ? g : null; }
        catch (EntryPointNotFoundException) { return null; }
    }

    public static bool ModeSupported => GetMode() != null;

    public static void SetMode(Guid mode)
    {
        uint r;
        try { r = PowerSetActiveOverlayScheme(mode); }
        catch (EntryPointNotFoundException) { return; }
        if (r != 0) throw new InvalidOperationException(L.F("Windows refused to change the power mode (error {0}).", "Windows a refusé de changer le mode d'alimentation (erreur {0}).", r));
    }

    // ------------------------------------------------------------------ delais (ecran, veille)

    public static int GetScreenOff() => ReadValue(SubVideo, VideoIdle);
    public static int GetSleep() => ReadValue(SubSleep, StandbyIdle);
    public static void SetScreenOff(int seconds) => WriteValue(SubVideo, VideoIdle, seconds);
    public static void SetSleep(int seconds) => WriteValue(SubSleep, StandbyIdle, seconds);

    static int ReadValue(Guid sub, Guid setting)
    {
        var scheme = GetActivePlan();
        uint v;
        uint r = OnBattery ? PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out v)
                           : PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out v);
        return r == 0 ? (int)v : -1;
    }

    static void WriteValue(Guid sub, Guid setting, int seconds)
    {
        var scheme = GetActivePlan();
        uint r = OnBattery ? PowerWriteDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, (uint)seconds)
                           : PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, (uint)seconds);
        if (r != 0) throw new InvalidOperationException(L.F("Windows refused to change this setting (error {0}).", "Windows a refusé de changer ce réglage (erreur {0}).", r));
        PowerSetActiveScheme(IntPtr.Zero, ref scheme); // applique tout de suite
    }

    // ------------------------------------------------------------------ profils

    public static PowerSettings Capture()
    {
        var plan = GetActivePlan();
        var mode = plan == Balanced ? GetMode() : null;
        int screen = GetScreenOff(), sleep = GetSleep();
        return new PowerSettings
        {
            PlanId = plan.ToString(),
            PlanName = GetPlans().FirstOrDefault(p => p.Id == plan)?.Name,
            Mode = mode?.ToString(),
            ScreenOffSec = screen >= 0 ? screen : null,
            SleepSec = sleep >= 0 ? sleep : null,
        };
    }

    public static void Apply(PowerSettings ps)
    {
        if (ps == null) return;
        if (Guid.TryParse(ps.PlanId, out var plan) && plan != GetActivePlan() && GetPlans().Any(p => p.Id == plan))
            SetActivePlan(plan);
        if (Guid.TryParse(ps.Mode, out var mode) && GetActivePlan() == Balanced && ModeSupported && GetMode() != mode)
            SetMode(mode);
        if (ps.ScreenOffSec is int s && s != GetScreenOff()) SetScreenOff(s);
        if (ps.SleepSec is int z && z != GetSleep()) SetSleep(z);
    }

    // ------------------------------------------------------------------ textes

    public static string ModeName(Guid mode) =>
        mode == ModeEfficiency ? L.T("Best power efficiency", "Économie maximale")
        : mode == ModePerformance ? L.T("Best performance", "Performances maximales")
        : L.T("Balanced", "Équilibré");

    public static string TimeoutText(int seconds)
    {
        if (seconds < 0) return "?";
        if (seconds == 0) return L.T("Never", "Jamais");
        if (seconds % 3600 == 0) return $"{seconds / 3600} h";
        if (seconds % 60 == 0) return $"{seconds / 60} min";
        return $"{seconds} s";
    }

    public static string Describe(PowerSettings ps)
    {
        if (ps == null) return null;
        var parts = new List<string>();
        if (ps.PlanName != null) parts.Add(ps.PlanName);
        if (Guid.TryParse(ps.Mode, out var m)) parts.Add(ModeName(m));
        if (ps.ScreenOffSec is int s) parts.Add(L.T("screen off ", "écran éteint ") + TimeoutText(s));
        if (ps.SleepSec is int z) parts.Add(L.T("sleep ", "veille ") + TimeoutText(z));
        return string.Join(" · ", parts);
    }
}
