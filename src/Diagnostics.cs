using System.Text;

namespace LazyScreen;

/// <summary>
/// Rapport de diagnostic a coller dans un rapport de bug : version, Windows, ecrans, son, energie,
/// reglages utiles et fin du journal. Ne contient ni cle de telephone, ni e-mail, ni code donateur.
/// </summary>
public static class Diagnostics
{
    public static string Build(Settings st)
    {
        var sb = new StringBuilder();
        void Try(string what, Action a)
        {
            try { a(); } catch (Exception ex) { sb.AppendLine($"({what} : {ex.GetType().Name} {ex.Message})"); }
        }

        var v = typeof(Diagnostics).Assembly.GetName().Version;
        sb.AppendLine($"LazyScreen {v?.ToString(3)} | {Environment.OSVersion.VersionString} | .NET {Environment.Version} | {(Environment.Is64BitProcess ? "x64" : "x86")} | {System.Globalization.CultureInfo.CurrentUICulture.Name} | {DateTime.Now:yyyy-MM-dd HH:mm}");

        sb.AppendLine().AppendLine("[Screens]");
        Try("screens", () =>
        {
            foreach (var m in DisplayManager.GetMonitors())
                sb.AppendLine($"{m.Number}. {m.Name} | {(m.Active ? "on" : "off")}{(m.Primary ? ", main" : "")}{(m.IsTvLike ? ", TV" : "")}" +
                              (m.Active ? $" | {m.Bounds.Width}x{m.Bounds.Height} at {m.Bounds.X},{m.Bounds.Y} | {m.RefreshText} | zoom {Theme.ScaleAt(m.Bounds.Location) * 100:0}%" : ""));
        });

        sb.AppendLine().AppendLine("[Sound]");
        Try("sound", () => { foreach (var a in AudioManager.GetOutputs()) sb.AppendLine($"{a.Name}{(a.IsDefault ? " (default)" : "")}"); });

        sb.AppendLine().AppendLine("[Power]");
        Try("power", () =>
        {
            var active = PowerManager.GetActivePlan();
            sb.AppendLine("Plans: " + string.Join(", ", PowerManager.GetPlans().Select(p => p.Id == active ? p.Name + " (active)" : p.Name)));
            string mode = PowerManager.GetMode().ToString();
            if (mode.Trim('0', '-').Length == 0) mode = "n/a";
            sb.AppendLine($"Mode: {mode} | screen off: {PowerManager.GetScreenOff()} s | sleep: {PowerManager.GetSleep()} s | battery: {PowerManager.OnBattery}");
        });

        sb.AppendLine().AppendLine("[Settings]");
        Try("settings", () =>
        {
            sb.AppendLine($"Language: {st.Language ?? "en"} | start with Windows: {Settings.StartWithWindows} | hot corner: {st.HotCorner} ({st.HotCornerDelayMs} ms) | rescue: {st.EmergencyGesture} ({st.RescueDelayMs} ms)");
            sb.AppendLine($"Keep settings question: {(st.ConfirmSeconds > 0 ? st.ConfirmSeconds + " s" : "off")} | on phone: {st.RemoteConfirm} | PC power from phone: {st.RemotePcPower} | phone remote: {(st.RemoteEnabled ? "on" : "off")}, {st.RemoteDevices?.Count ?? 0} phone(s) | supporter: {st.IsSupporter}");
            foreach (var p in st.Profiles)
                sb.AppendLine($"Profile \"{p.Name}\": {p.Monitors?.Count ?? 0} screen(s), layout {(p.Layout != null ? "saved" : "none")}, sound {(p.AudioId != null ? "yes" : "no")}, power {(p.Power != null ? "yes" : "no")}");
        });

        sb.AppendLine().AppendLine("[Log, last lines]");
        Try("log", () =>
        {
            string path = Path.Combine(Settings.DataFolder, "log.txt");
            if (!File.Exists(path)) { sb.AppendLine("(empty)"); return; }
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var sr = new StreamReader(fs);
            var lines = sr.ReadToEnd().Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToList();
            foreach (var l in lines.Skip(Math.Max(0, lines.Count - 60))) sb.AppendLine(l);
        });

        return sb.ToString();
    }
}
