using System.Diagnostics;
using System.Text;
using static LazyScreen.Native;

namespace LazyScreen;

public class WindowItem
{
    public IntPtr Handle;
    public string Title;
    public string ProcessName;
    public Icon Icon;
    public string MonitorGdi;   // ecran actuel (\\.\DISPLAYn)
}

public static class WindowMover
{
    static readonly HashSet<string> IgnoredClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow",
        "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland", "XamlExplorerHostIslandWindow",
    };

    /// <summary>Fenetres "normales" ouvertes (celles qu'on voit dans Alt+Tab), dans l'ordre Z.</summary>
    public static List<WindowItem> GetWindows()
    {
        var list = new List<WindowItem>();
        int myPid = Environment.ProcessId;
        EnumWindows((h, _) =>
        {
            try
            {
                if (!IsWindowVisible(h)) return true;
                if (GetWindowTextLength(h) == 0) return true;
                if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, 4) == 0 && cloaked != 0) return true;
                long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
                bool appWindow = (ex & WS_EX_APPWINDOW) != 0;
                if ((ex & WS_EX_TOOLWINDOW) != 0 && !appWindow) return true;
                if ((ex & WS_EX_NOACTIVATE) != 0 && !appWindow) return true;
                if (GetWindow(h, GW_OWNER) != IntPtr.Zero && !appWindow) return true;
                var cls = new StringBuilder(256);
                GetClassName(h, cls, cls.Capacity);
                if (IgnoredClasses.Contains(cls.ToString())) return true;
                GetWindowThreadProcessId(h, out uint pid);
                if (pid == myPid) return true;

                var sb = new StringBuilder(512);
                GetWindowText(h, sb, sb.Capacity);
                string pname = "";
                try { pname = Process.GetProcessById((int)pid).ProcessName; } catch { }

                list.Add(new WindowItem
                {
                    Handle = h,
                    Title = sb.ToString(),
                    ProcessName = pname,
                    Icon = GetIcon(h, pid),
                    MonitorGdi = IsIconic(h) ? NormalMonitorGdi(h) : MonitorInfoOfWindow(h).szDevice,
                });
            }
            catch { }
            return true;
        }, IntPtr.Zero);
        return list;
    }

    static Icon GetIcon(IntPtr h, uint pid)
    {
        IntPtr hi = IntPtr.Zero;
        foreach (var type in new[] { 1, 2, 0 }) // ICON_BIG, ICON_SMALL2, ICON_SMALL
        {
            SendMessageTimeout(h, WM_GETICON, (IntPtr)type, IntPtr.Zero, SMTO_ABORTIFHUNG, 100, out hi);
            if (hi != IntPtr.Zero) break;
        }
        if (hi == IntPtr.Zero) hi = GetClassLongPtr(h, GCLP_HICON);
        if (hi == IntPtr.Zero) hi = GetClassLongPtr(h, GCLP_HICONSM);
        if (hi != IntPtr.Zero)
        {
            try { return (Icon)Icon.FromHandle(hi).Clone(); } catch { }
        }
        try
        {
            var path = Process.GetProcessById((int)pid).MainModule?.FileName;
            if (path != null) return Icon.ExtractAssociatedIcon(path);
        }
        catch { }
        return null;
    }

    static MONITORINFOEX? FindMonitor(string gdi)
    {
        foreach (var mi in AllMonitorInfos())
            if (string.Equals(mi.szDevice, gdi, StringComparison.OrdinalIgnoreCase)) return mi;
        return null;
    }

    /// <summary>
    /// Deplace une fenetre sur un autre ecran, en gardant son etat :
    /// plein ecran reste plein ecran, maximisee reste maximisee, sinon position relative conservee.
    /// </summary>
    public static bool MoveToMonitor(IntPtr hwnd, string targetGdi)
    {
        var tgtN = FindMonitor(targetGdi);
        if (tgtN == null) return false;
        var tgt = tgtN.Value;
        var src = MonitorInfoOfWindow(hwnd);
        if (string.Equals(src.szDevice, tgt.szDevice, StringComparison.OrdinalIgnoreCase)) { Activate(hwnd); return true; }

        if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);

        GetWindowRect(hwnd, out var r);
        var sm = src.rcMonitor;
        bool zoomed = IsZoomed(hwnd);
        bool fullscreen = !zoomed && r.Left <= sm.Left && r.Top <= sm.Top && r.Right >= sm.Right && r.Bottom >= sm.Bottom;

        bool ok;
        if (fullscreen)
        {
            // Fenetre plein ecran sans bordure (VLC, navigateur F11, lecteurs...) : on la pose sur tout l'autre ecran
            var t = tgt.rcMonitor;
            ok = SetWindowPos(hwnd, IntPtr.Zero, t.Left, t.Top, t.Width, t.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
            // Certaines applis se redimensionnent en changeant de DPI : on reverifie et on corrige
            for (int i = 0; i < 3; i++)
            {
                Thread.Sleep(150);
                GetWindowRect(hwnd, out var now);
                if (now.Left == t.Left && now.Top == t.Top && now.Width == t.Width && now.Height == t.Height) break;
                SetWindowPos(hwnd, IntPtr.Zero, t.Left, t.Top, t.Width, t.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
            }
        }
        else if (zoomed)
        {
            ShowWindow(hwnd, SW_RESTORE);
            GetWindowRect(hwnd, out var nr);
            ok = MoveRelative(hwnd, nr, src.rcWork, tgt.rcWork);
            ShowWindow(hwnd, SW_MAXIMIZE);
        }
        else
        {
            ok = MoveRelative(hwnd, r, src.rcWork, tgt.rcWork);
        }
        Activate(hwnd);
        return ok;
    }

    /// <summary>Ecran ou une fenetre reduite reapparaitra (d'apres sa position "normale").</summary>
    static string NormalMonitorGdi(IntPtr hwnd)
    {
        var wp = new WINDOWPLACEMENT { length = System.Runtime.InteropServices.Marshal.SizeOf<WINDOWPLACEMENT>() };
        if (!GetWindowPlacement(hwnd, ref wp)) return MonitorInfoOfWindow(hwnd).szDevice;
        var prim = MonitorInfoAt(new Point(0, 0));
        int ox = prim.rcWork.Left - prim.rcMonitor.Left, oy = prim.rcWork.Top - prim.rcMonitor.Top;
        var r = wp.rcNormalPosition;
        return MonitorInfoAt(new Point((r.Left + r.Right) / 2 + ox, (r.Top + r.Bottom) / 2 + oy)).szDevice;
    }

    /// <summary>
    /// Deplace une fenetre reduite sans la rouvrir : elle reste dans la barre des taches
    /// et s'ouvrira sur l'ecran cible (maximisee si elle l'etait).
    /// </summary>
    public static bool MoveMinimizedToMonitor(IntPtr hwnd, string targetGdi)
    {
        var tgtN = FindMonitor(targetGdi);
        if (tgtN == null) return false;
        var to = tgtN.Value.rcWork;

        var wp = new WINDOWPLACEMENT { length = System.Runtime.InteropServices.Marshal.SizeOf<WINDOWPLACEMENT>() };
        if (!GetWindowPlacement(hwnd, ref wp)) return false;

        // rcNormalPosition est en "coordonnees de travail" : decalees de la barre des taches de l'ecran principal
        var prim = MonitorInfoAt(new Point(0, 0));
        int ox = prim.rcWork.Left - prim.rcMonitor.Left, oy = prim.rcWork.Top - prim.rcMonitor.Top;
        var r = wp.rcNormalPosition;
        var screenRect = new RECT { Left = r.Left + ox, Top = r.Top + oy, Right = r.Right + ox, Bottom = r.Bottom + oy };

        // ecran d'origine = celui qui contient le centre de la position normale
        var from = MonitorInfoAt(new Point((screenRect.Left + screenRect.Right) / 2, (screenRect.Top + screenRect.Bottom) / 2));
        if (string.Equals(from.szDevice, tgtN.Value.szDevice, StringComparison.OrdinalIgnoreCase)) return true;
        var src = from.rcWork;

        int w = Math.Min(screenRect.Width, to.Width), h = Math.Min(screenRect.Height, to.Height);
        double fx = src.Width > screenRect.Width ? (double)(screenRect.Left - src.Left) / (src.Width - screenRect.Width) : 0.5;
        double fy = src.Height > screenRect.Height ? (double)(screenRect.Top - src.Top) / (src.Height - screenRect.Height) : 0.5;
        fx = Math.Clamp(fx, 0, 1); fy = Math.Clamp(fy, 0, 1);
        int x = to.Left + (int)Math.Round((to.Width - w) * fx);
        int y = to.Top + (int)Math.Round((to.Height - h) * fy);

        wp.rcNormalPosition = new RECT { Left = x - ox, Top = y - oy, Right = x - ox + w, Bottom = y - oy + h };
        wp.showCmd = SW_SHOWMINNOACTIVE;
        return SetWindowPlacement(hwnd, ref wp);
    }

    static bool MoveRelative(IntPtr hwnd, RECT r, RECT from, RECT to)
    {
        int w = Math.Min(r.Width, to.Width);
        int h = Math.Min(r.Height, to.Height);
        double fx = from.Width > r.Width ? (double)(r.Left - from.Left) / (from.Width - r.Width) : 0.5;
        double fy = from.Height > r.Height ? (double)(r.Top - from.Top) / (from.Height - r.Height) : 0.5;
        fx = Math.Clamp(fx, 0, 1); fy = Math.Clamp(fy, 0, 1);
        int x = to.Left + (int)Math.Round((to.Width - w) * fx);
        int y = to.Top + (int)Math.Round((to.Height - h) * fy);
        bool ok = SetWindowPos(hwnd, IntPtr.Zero, x, y, w, h, SWP_NOZORDER | SWP_NOACTIVATE);
        // Changement de DPI : la fenetre a pu se redimensionner, on la recale dans l'ecran
        Thread.Sleep(80);
        GetWindowRect(hwnd, out var now);
        if (now.Right > to.Right || now.Bottom > to.Bottom)
        {
            int nx = Math.Max(to.Left, Math.Min(now.Left, to.Right - now.Width));
            int ny = Math.Max(to.Top, Math.Min(now.Top, to.Bottom - now.Height));
            SetWindowPos(hwnd, IntPtr.Zero, nx, ny, 0, 0, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOSIZE);
        }
        return ok;
    }

    static void Activate(IntPtr hwnd)
    {
        try { ForceForeground(hwnd); } catch { }
    }
}
