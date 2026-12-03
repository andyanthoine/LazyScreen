using static LazyScreen.Native;

namespace LazyScreen;

public class MonitorInfo
{
    public string Key;          // identifiant stable (chemin du peripherique)
    public string Name;         // nom lisible ("LG TV", "DELL U2719D"...)
    public LUID AdapterId;
    public uint TargetId;
    public bool Active;
    public bool Primary;
    public string GdiName;      // \\.\DISPLAY1 (actif seulement)
    public Rectangle Bounds;    // en pixels physiques (actif seulement)
    public int Number;          // numero affiche (1, 2, 3...)
    public bool IsTvLike;       // HDMI / nom contenant TV
    public double RefreshHz;    // frequence de rafraichissement (actif seulement)
    public string RefreshText => RefreshHz <= 0 ? "" : $"{Math.Round(RefreshHz)} Hz";
    public override string ToString() => $"{Number} · {Name}";
}

/// <summary>Instantane complet de la configuration (pour annuler).</summary>
public class DisplaySnapshot
{
    public DISPLAYCONFIG_PATH_INFO[] Paths;
    public DISPLAYCONFIG_MODE_INFO[] Modes;
}

public static class DisplayManager
{
    const uint ApplyFlags = SDC_APPLY | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_SAVE_TO_DATABASE | SDC_ALLOW_CHANGES;

    // ------------------------------------------------------------------ lecture

    static (DISPLAYCONFIG_PATH_INFO[] paths, DISPLAYCONFIG_MODE_INFO[] modes) Query(uint flags)
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            int err = GetDisplayConfigBufferSizes(flags, out uint np, out uint nm);
            if (err != ERROR_SUCCESS) throw new InvalidOperationException($"GetDisplayConfigBufferSizes : erreur {err}");
            var paths = new DISPLAYCONFIG_PATH_INFO[np];
            var modes = new DISPLAYCONFIG_MODE_INFO[nm];
            err = QueryDisplayConfig(flags, ref np, paths, ref nm, modes, IntPtr.Zero);
            if (err == ERROR_INSUFFICIENT_BUFFER) continue;
            if (err != ERROR_SUCCESS) throw new InvalidOperationException($"QueryDisplayConfig : erreur {err}");
            Array.Resize(ref paths, (int)np);
            Array.Resize(ref modes, (int)nm);
            return (paths, modes);
        }
        throw new InvalidOperationException(L.T("QueryDisplayConfig: the configuration keeps changing.", "QueryDisplayConfig : la configuration change sans arrêt."));
    }

    static DISPLAYCONFIG_TARGET_DEVICE_NAME TargetName(LUID adapter, uint targetId)
    {
        var req = new DISPLAYCONFIG_TARGET_DEVICE_NAME();
        req.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME;
        req.header.size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<DISPLAYCONFIG_TARGET_DEVICE_NAME>();
        req.header.adapterId = adapter;
        req.header.id = targetId;
        DisplayConfigGetDeviceInfo(ref req);
        return req;
    }

    static string SourceGdiName(LUID adapter, uint sourceId)
    {
        var req = new DISPLAYCONFIG_SOURCE_DEVICE_NAME();
        req.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
        req.header.size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<DISPLAYCONFIG_SOURCE_DEVICE_NAME>();
        req.header.adapterId = adapter;
        req.header.id = sourceId;
        DisplayConfigGetDeviceInfo(ref req);
        return req.viewGdiDeviceName;
    }

    static string MakeKey(DISPLAYCONFIG_TARGET_DEVICE_NAME tn, LUID adapter, uint targetId)
        => !string.IsNullOrEmpty(tn.monitorDevicePath) ? tn.monitorDevicePath : $"{adapter}:{targetId}";

    static bool SameTarget(DISPLAYCONFIG_PATH_TARGET_INFO t, LUID a, uint id)
        => t.id == id && t.adapterId.LowPart == a.LowPart && t.adapterId.HighPart == a.HighPart;

    /// <summary>Tous les ecrans branches, actifs puis eteints, numerotes de gauche a droite.</summary>
    public static List<MonitorInfo> GetMonitors()
    {
        var result = new List<MonitorInfo>();
        var seen = new HashSet<string>();

        var (paths, modes) = Query(QDC_ONLY_ACTIVE_PATHS);
        foreach (var p in paths)
        {
            var tn = TargetName(p.targetInfo.adapterId, p.targetInfo.id);
            string key = MakeKey(tn, p.targetInfo.adapterId, p.targetInfo.id);
            if (!seen.Add(key)) continue;
            var m = new MonitorInfo
            {
                Key = key,
                Name = CleanName(tn.monitorFriendlyDeviceName),
                AdapterId = p.targetInfo.adapterId,
                TargetId = p.targetInfo.id,
                Active = true,
                GdiName = SourceGdiName(p.sourceInfo.adapterId, p.sourceInfo.id),
                IsTvLike = LooksLikeTv(tn),
                RefreshHz = p.targetInfo.refreshRate.Denominator == 0 ? 0
                    : (double)p.targetInfo.refreshRate.Numerator / p.targetInfo.refreshRate.Denominator,
            };
            if (p.sourceInfo.modeInfoIdx != DISPLAYCONFIG_PATH_MODE_IDX_INVALID && p.sourceInfo.modeInfoIdx < modes.Length)
            {
                var sm = modes[p.sourceInfo.modeInfoIdx].sourceMode;
                m.Bounds = new Rectangle(sm.position.x, sm.position.y, (int)sm.width, (int)sm.height);
                m.Primary = sm.position.x == 0 && sm.position.y == 0;
            }
            result.Add(m);
        }

        var (allPaths, _) = Query(QDC_ALL_PATHS);
        foreach (var p in allPaths)
        {
            if (p.targetInfo.targetAvailable == 0) continue;
            var tn = TargetName(p.targetInfo.adapterId, p.targetInfo.id);
            if (string.IsNullOrEmpty(tn.monitorDevicePath) && string.IsNullOrEmpty(tn.monitorFriendlyDeviceName)) continue;
            string key = MakeKey(tn, p.targetInfo.adapterId, p.targetInfo.id);
            if (!seen.Add(key)) continue;
            result.Add(new MonitorInfo
            {
                Key = key,
                Name = CleanName(tn.monitorFriendlyDeviceName),
                AdapterId = p.targetInfo.adapterId,
                TargetId = p.targetInfo.id,
                Active = false,
                IsTvLike = LooksLikeTv(tn),
            });
        }

        // Ordre : actifs de gauche a droite, puis eteints (ordre stable par nom)
        var ordered = result.Where(m => m.Active).OrderBy(m => m.Bounds.X).ThenBy(m => m.Bounds.Y)
            .Concat(result.Where(m => !m.Active).OrderBy(m => m.Name).ThenBy(m => m.Key)).ToList();
        for (int i = 0; i < ordered.Count; i++)
        {
            ordered[i].Number = i + 1;
            if (string.IsNullOrWhiteSpace(ordered[i].Name)) ordered[i].Name = L.T($"Screen {i + 1}", $"Écran {i + 1}");
        }
        if (!suppressRemember) RememberPositions(ordered);
        return ordered;
    }

    static string CleanName(string n) => (n ?? "").Trim();

    static bool LooksLikeTv(DISPLAYCONFIG_TARGET_DEVICE_NAME tn)
    {
        string n = (tn.monitorFriendlyDeviceName ?? "").ToUpperInvariant();
        return n.Contains("TV") || n.Contains("BRAVIA") || n.Contains("OLED");
    }

    /// <summary>Ecran (dans la liste) qui contient le point donne.</summary>
    public static MonitorInfo MonitorAt(List<MonitorInfo> monitors, Point p)
    {
        var mi = MonitorInfoAt(p);
        return monitors.FirstOrDefault(m => m.Active && string.Equals(m.GdiName, mi.szDevice, StringComparison.OrdinalIgnoreCase))
               ?? monitors.FirstOrDefault(m => m.Active && m.Bounds.Contains(p));
    }

    // ------------------------------------------------------------------ instantane / annulation

    public static DisplaySnapshot TakeSnapshot()
    {
        var (p, m) = Query(QDC_ONLY_ACTIVE_PATHS);
        return new DisplaySnapshot { Paths = p, Modes = m };
    }

    public static void Restore(DisplaySnapshot s)
    {
        int err = SetDisplayConfig((uint)s.Paths.Length, s.Paths, (uint)s.Modes.Length, s.Modes, ApplyFlags);
        if (err != ERROR_SUCCESS)
        {
            // Dernier recours : tout rallumer en mode etendu
            SetDisplayConfig(0, null, 0, null, SDC_APPLY | SDC_TOPOLOGY_EXTEND);
            throw new InvalidOperationException(L.T($"Could not restore the exact settings (error {err}). All screens were turned back on.", $"Impossible de restaurer exactement la configuration (erreur {err}). Tous les écrans ont été rallumés."));
        }
    }

    // ------------------------------------------------------------------ actions

    /// <summary>Fait de cet ecran l'ecran principal (il passe en position 0,0, les autres suivent).</summary>
    public static void SetPrimary(string key)
    {
        var (paths, modes) = Query(QDC_ONLY_ACTIVE_PATHS);
        int idx = FindPathIndex(paths, key);
        if (idx < 0) throw new InvalidOperationException(L.T("This screen is not on.", "Cet écran n'est pas allumé."));
        uint mi = paths[idx].sourceInfo.modeInfoIdx;
        var pos = modes[mi].sourceMode.position;
        if (pos.x == 0 && pos.y == 0) return;
        for (int i = 0; i < modes.Length; i++)
        {
            if (modes[i].infoType != MODE_INFO_TYPE_SOURCE) continue;
            modes[i].sourceMode.position.x -= pos.x;
            modes[i].sourceMode.position.y -= pos.y;
        }
        Apply(paths, modes);
    }

    /// <summary>
    /// Applique une disposition : exactement ces ecrans allumes, celui-ci en principal.
    /// Sert pour allumer, couper, et pour les profils.
    /// </summary>
    public static void ApplyLayout(ICollection<string> wantedActive, string wantedPrimary, Dictionary<string, int[]> exactLayout = null)
    {
        var monitors = GetMonitors();
        var wanted = new HashSet<string>(wantedActive.Where(k => monitors.Any(m => m.Key == k)));
        if (wanted.Count == 0) throw new InvalidOperationException(L.T("None of the requested screens is connected.", "Aucun des écrans demandés n'est branché."));
        bool hasLayout = exactLayout != null && exactLayout.Count > 0;

        // 1) Allumer ceux qui manquent
        var toEnable = monitors.Where(m => wanted.Contains(m.Key) && !m.Active).Select(m => m.Key).ToList();
        if (toEnable.Count > 0)
        {
            try
            {
                EnableInternal(toEnable, restoreFromMemory: !hasLayout);
            }
            catch
            {
                // Plan B : mode "Etendre" de Windows
                int err = SetDisplayConfig(0, null, 0, null, SDC_APPLY | SDC_TOPOLOGY_EXTEND);
                if (err != ERROR_SUCCESS) throw new InvalidOperationException(L.T($"Could not turn the screen on (error {err}).", $"Impossible d'allumer l'écran (erreur {err})."));
            }
            Thread.Sleep(400);
            monitors = GetMonitors();
            if (monitors.Any(m => toEnable.Contains(m.Key) && !m.Active))
                throw new InvalidOperationException(L.T("Windows did not turn the screen back on. Check that it is powered and connected.", "Windows n'a pas rallumé l'écran. Vérifiez qu'il est bien allumé et branché."));
        }

        // 2) Couper ceux en trop
        var toDisable = monitors.Where(m => m.Active && !wanted.Contains(m.Key)).Select(m => m.Key).ToList();
        string primary = wantedPrimary != null && wanted.Contains(wantedPrimary) ? wantedPrimary : null;
        if (toDisable.Count > 0) DisableInternal(toDisable, primary);

        // 3) Disposition exacte du profil (positions, definitions, Hz)
        if (hasLayout) ApplyExactLayout(exactLayout, primary);

        // 4) Ecran principal (garantie)
        if (primary != null)
        {
            var now = GetMonitors().FirstOrDefault(m => m.Key == primary);
            if (now != null && now.Active && !now.Primary) SetPrimary(primary);
        }
    }

    /// <summary>Vrai si les ecrans sont bien dans l'etat voulu (allumes, ecran principal, definitions du profil).</summary>
    public static bool Matches(ICollection<string> wantedActive, string wantedPrimary, Dictionary<string, int[]> layout = null)
    {
        var monitors = GetMonitorsNoRemember();
        var wanted = wantedActive.Where(k => monitors.Any(m => m.Key == k)).ToHashSet();
        if (wanted.Count == 0) return true; // ecrans debranches : rien a corriger
        if (!monitors.Where(m => m.Active).Select(m => m.Key).ToHashSet().SetEquals(wanted)) return false;
        if (wantedPrimary != null && wanted.Contains(wantedPrimary) && monitors.FirstOrDefault(m => m.Primary)?.Key != wantedPrimary) return false;
        if (layout != null)
            foreach (var m in monitors.Where(m => m.Active))
                if (layout.TryGetValue(m.Key, out var l) && l.Length >= 4 && (m.Bounds.Width != l[2] || m.Bounds.Height != l[3])) return false;
        return true;
    }

    /// <summary>
    /// Rallume des ecrans en activant directement leur chemin (sortie carte graphique -> ecran),
    /// puis les replace du cote ou ils etaient la derniere fois.
    /// </summary>
    static void EnableInternal(List<string> keys, bool restoreFromMemory)
    {
        var memory = LoadPositions(); // lu AVANT tout changement (sinon on memoriserait le mode choisi par Windows)
        var (allPaths, allModes) = Query(QDC_ALL_PATHS);
        var active = allPaths.Where(p => (p.flags & DISPLAYCONFIG_PATH_ACTIVE) != 0).ToList();
        var newPaths = new List<DISPLAYCONFIG_PATH_INFO>(active);

        foreach (var key in keys)
        {
            bool found = false;
            foreach (var cand in allPaths)
            {
                if ((cand.flags & DISPLAYCONFIG_PATH_ACTIVE) != 0 || cand.targetInfo.targetAvailable == 0) continue;
                var tn = TargetName(cand.targetInfo.adapterId, cand.targetInfo.id);
                if (MakeKey(tn, cand.targetInfo.adapterId, cand.targetInfo.id) != key) continue;
                // la sortie (source) ne doit pas deja etre utilisee par un autre ecran
                bool sourceUsed = newPaths.Any(p => p.sourceInfo.id == cand.sourceInfo.id &&
                    p.sourceInfo.adapterId.LowPart == cand.sourceInfo.adapterId.LowPart &&
                    p.sourceInfo.adapterId.HighPart == cand.sourceInfo.adapterId.HighPart);
                if (sourceUsed) continue;
                var p2 = cand;
                p2.flags |= DISPLAYCONFIG_PATH_ACTIVE;
                p2.sourceInfo.modeInfoIdx = DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
                p2.targetInfo.modeInfoIdx = DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
                newPaths.Add(p2);
                found = true;
                break;
            }
            if (!found) throw new InvalidOperationException(L.T("No free output to turn this screen on.", "Aucune sortie libre pour rallumer cet écran."));
        }

        // modes : seulement ceux des ecrans deja allumes (Windows choisit pour les nouveaux)
        var modes = new List<DISPLAYCONFIG_MODE_INFO>();
        var remap = new Dictionary<uint, uint>();
        uint Map(uint old)
        {
            if (old == DISPLAYCONFIG_PATH_MODE_IDX_INVALID || old >= allModes.Length) return DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
            if (!remap.TryGetValue(old, out uint n)) { n = (uint)modes.Count; modes.Add(allModes[old]); remap[old] = n; }
            return n;
        }
        var arr = newPaths.ToArray();
        for (int i = 0; i < arr.Length; i++)
        {
            arr[i].sourceInfo.modeInfoIdx = Map(arr[i].sourceInfo.modeInfoIdx);
            arr[i].targetInfo.modeInfoIdx = Map(arr[i].targetInfo.modeInfoIdx);
        }
        Apply(arr, modes.ToArray());
        Thread.Sleep(300);
        if (!restoreFromMemory) return;

        // a) Retrouver la definition et la frequence d'avant
        bool modeChanged = false;
        foreach (var key in keys)
        {
            if (!memory.TryGetValue(key, out var mem) || mem.Length < 5) continue;
            var m = GetMonitorsNoRemember().FirstOrDefault(x => x.Key == key && x.Active);
            if (m == null) continue;
            if (m.Bounds.Width == mem[2] && m.Bounds.Height == mem[3] && (int)Math.Round(m.RefreshHz) == mem[4]) continue;
            modeChanged |= SetModeForKey(m.Key, mem[2], mem[3], mem[4]);
        }
        if (modeChanged) Thread.Sleep(300);

        // b) Remettre les ecrans dans l'ordre gauche -> droite memorise (le principal reste le meme)
        var (paths, cur) = Query(QDC_ONLY_ACTIVE_PATHS);
        int primaryIdx = Enumerable.Range(0, cur.Length).FirstOrDefault(i =>
            cur[i].infoType == MODE_INFO_TYPE_SOURCE && cur[i].sourceMode.position.x == 0 && cur[i].sourceMode.position.y == 0, -1);
        for (int i = 0; i < paths.Length; i++)
        {
            uint mi = paths[i].sourceInfo.modeInfoIdx;
            if (mi >= cur.Length) continue;
            var tn = TargetName(paths[i].targetInfo.adapterId, paths[i].targetInfo.id);
            string key = MakeKey(tn, paths[i].targetInfo.adapterId, paths[i].targetInfo.id);
            if (memory.TryGetValue(key, out var pos) && pos.Length >= 2) cur[mi].sourceMode.position.x = pos[0];
            else if (keys.Contains(key)) cur[mi].sourceMode.position.x = int.MaxValue / 2; // inconnu : a droite
            cur[mi].sourceMode.position.y = 0;
        }
        Compact(cur, primaryIdx);
        Apply(paths, cur);
    }

    /// <summary>Applique exactement une disposition enregistree : definition, Hz, ordre et ecran principal.</summary>
    static void ApplyExactLayout(Dictionary<string, int[]> layout, string primary)
    {
        bool modeChanged = false;
        foreach (var m in GetMonitorsNoRemember().Where(x => x.Active))
        {
            if (!layout.TryGetValue(m.Key, out var l) || l.Length < 5) continue;
            if (m.Bounds.Width == l[2] && m.Bounds.Height == l[3] && (int)Math.Round(m.RefreshHz) == l[4]) continue;
            modeChanged |= SetModeForKey(m.Key, l[2], l[3], l[4]);
        }
        if (modeChanged) Thread.Sleep(300);

        var (paths, cur) = Query(QDC_ONLY_ACTIVE_PATHS);
        int primaryIdx = -1;
        for (int i = 0; i < paths.Length; i++)
        {
            uint mi = paths[i].sourceInfo.modeInfoIdx;
            if (mi >= cur.Length) continue;
            var tn = TargetName(paths[i].targetInfo.adapterId, paths[i].targetInfo.id);
            string key = MakeKey(tn, paths[i].targetInfo.adapterId, paths[i].targetInfo.id);
            if (layout.TryGetValue(key, out var l) && l.Length >= 2)
            {
                cur[mi].sourceMode.position.x = l[0];
                cur[mi].sourceMode.position.y = l[1];
            }
            if (key == primary) primaryIdx = (int)mi;
        }
        Compact(cur, primaryIdx);
        Apply(paths, cur);
    }

    /// <summary>Change la definition et/ou la frequence d'un ecran, puis recolle les ecrans.</summary>
    public static void ChangeMode(string key, int width, int height, int hz)
    {
        if (!SetModeForKey(key, width, height, hz))
            throw new InvalidOperationException(L.T($"Windows refused {width}×{height} at {hz} Hz.", $"Windows a refusé le mode {width}×{height} à {hz} Hz."));
        Thread.Sleep(300);
        var (paths, cur) = Query(QDC_ONLY_ACTIVE_PATHS);
        int primaryIdx = Enumerable.Range(0, cur.Length).FirstOrDefault(i =>
            cur[i].infoType == MODE_INFO_TYPE_SOURCE && cur[i].sourceMode.position.x == 0 && cur[i].sourceMode.position.y == 0, -1);
        Compact(cur, primaryIdx);
        Apply(paths, cur);
    }

    /// <summary>Definitions disponibles (largeur, hauteur), de la plus grande a la plus petite.</summary>
    public static List<(int w, int h)> GetResolutions(string gdiName)
    {
        var set = new HashSet<(int, int)>();
        if (string.IsNullOrEmpty(gdiName)) return new();
        var dm = new DEVMODE { dmSize = (short)System.Runtime.InteropServices.Marshal.SizeOf<DEVMODE>() };
        for (int i = 0; EnumDisplaySettings(gdiName, i, ref dm); i++)
        {
            if (dm.dmPelsWidth >= 1024 && dm.dmPelsHeight >= 600) set.Add((dm.dmPelsWidth, dm.dmPelsHeight));
            dm = new DEVMODE { dmSize = (short)System.Runtime.InteropServices.Marshal.SizeOf<DEVMODE>() };
        }
        return set.OrderByDescending(r => r.Item1 * r.Item2).ThenByDescending(r => r.Item1).ToList();
    }

    /// <summary>Disposition actuelle complete (pour l'enregistrer dans un profil).</summary>
    public static Dictionary<string, int[]> CurrentLayout()
        => GetMonitors().Where(m => m.Active).ToDictionary(m => m.Key,
            m => new[] { m.Bounds.X, m.Bounds.Y, m.Bounds.Width, m.Bounds.Height, (int)Math.Round(m.RefreshHz) });

    /// <summary>
    /// Nom GDI fiable d'un ecran. Juste apres un changement, Windows renumerote les DISPLAYn avec un temps
    /// de retard : on attend que les deux API soient d'accord (meme nom, meme position, meme taille).
    /// </summary>
    static string ResolveGdi(string key)
    {
        for (int t = 0; t < 30; t++)
        {
            var m = GetMonitorsNoRemember().FirstOrDefault(x => x.Key == key && x.Active);
            string g = GdiNameForMonitorPath(key);
            if (m != null && g != null && string.Equals(g, m.GdiName, StringComparison.OrdinalIgnoreCase))
            {
                var dm = new DEVMODE { dmSize = (short)System.Runtime.InteropServices.Marshal.SizeOf<DEVMODE>() };
                if (EnumDisplaySettings(g, ENUM_CURRENT_SETTINGS, ref dm) &&
                    dm.dmPositionX == m.Bounds.X && dm.dmPositionY == m.Bounds.Y &&
                    dm.dmPelsWidth == m.Bounds.Width && dm.dmPelsHeight == m.Bounds.Height)
                    return g;
            }
            Thread.Sleep(100);
        }
        return null;
    }

    /// <summary>Change le mode de l'ecran designe par sa cle (identifiant materiel), pas par son numero.</summary>
    public static bool SetModeForKey(string key, int width, int height, int hz)
    {
        string g = ResolveGdi(key);
        if (g == null) throw new InvalidOperationException(L.T("Windows has not finished reconfiguring the screens, try again.", "Windows n'a pas fini de reconfigurer les écrans, réessayez."));
        return SetMode(g, width, height, hz);
    }

    /// <summary>Change la definition / frequence d'un ecran allume, si ce mode existe. Renvoie true si change.</summary>
    static bool SetMode(string gdiName, int width, int height, int hz)
    {
        if (string.IsNullOrEmpty(gdiName)) return false;
        DEVMODE best = default;
        bool found = false;
        int bestDiff = int.MaxValue;
        var dm = new DEVMODE { dmSize = (short)System.Runtime.InteropServices.Marshal.SizeOf<DEVMODE>() };
        for (int i = 0; EnumDisplaySettings(gdiName, i, ref dm); i++)
        {
            if (dm.dmPelsWidth != width || dm.dmPelsHeight != height) continue;
            int diff = Math.Abs(dm.dmDisplayFrequency - hz);
            if (diff < bestDiff || (diff == bestDiff && dm.dmBitsPerPel > best.dmBitsPerPel)) { best = dm; bestDiff = diff; found = true; }
            dm = new DEVMODE { dmSize = (short)System.Runtime.InteropServices.Marshal.SizeOf<DEVMODE>() };
        }
        if (!found) return false;
        best.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY;
        return ChangeDisplaySettingsEx(gdiName, ref best, IntPtr.Zero, CDS_UPDATEREGISTRY, IntPtr.Zero) == 0;
    }

    /// <summary>Frequences disponibles (Hz, du plus haut au plus bas) pour cet ecran dans cette definition.</summary>
    public static List<int> GetRefreshRates(string gdiName, int width, int height)
    {
        var rates = new SortedSet<int>(Comparer<int>.Create((a, b) => b.CompareTo(a)));
        if (string.IsNullOrEmpty(gdiName)) return rates.ToList();
        var dm = new DEVMODE { dmSize = (short)System.Runtime.InteropServices.Marshal.SizeOf<DEVMODE>() };
        for (int i = 0; EnumDisplaySettings(gdiName, i, ref dm); i++)
        {
            if (dm.dmPelsWidth == width && dm.dmPelsHeight == height && dm.dmDisplayFrequency > 1) rates.Add(dm.dmDisplayFrequency);
            dm = new DEVMODE { dmSize = (short)System.Runtime.InteropServices.Marshal.SizeOf<DEVMODE>() };
        }
        return rates.ToList();
    }

    /// <summary>Remet chaque ecran allume dans le mode memorise, puis recolle les ecrans (depannage).</summary>
    public static void ApplyRememberedModes(Dictionary<string, int[]> overrides = null)
    {
        var memory = LoadPositions();
        if (overrides != null) foreach (var kv in overrides) memory[kv.Key] = kv.Value;
        bool changed = false;
        foreach (var m in GetMonitorsNoRemember().Where(x => x.Active))
        {
            if (!memory.TryGetValue(m.Key, out var mem) || mem.Length < 5) continue;
            if (m.Bounds.Width == mem[2] && m.Bounds.Height == mem[3] && (int)Math.Round(m.RefreshHz) == mem[4]) continue;
            changed |= SetModeForKey(m.Key, mem[2], mem[3], mem[4]);
        }
        if (!changed) return;
        Thread.Sleep(300);
        var (paths, cur) = Query(QDC_ONLY_ACTIVE_PATHS);
        int primaryIdx = Enumerable.Range(0, cur.Length).FirstOrDefault(i =>
            cur[i].infoType == MODE_INFO_TYPE_SOURCE && cur[i].sourceMode.position.x == 0 && cur[i].sourceMode.position.y == 0, -1);
        Compact(cur, primaryIdx);
        Apply(paths, cur);
    }

    // ------------------------------------------------------------------ memoire des positions

    static bool suppressRemember;

    static List<MonitorInfo> GetMonitorsNoRemember()
    {
        suppressRemember = true;
        try { return GetMonitors(); }
        finally { suppressRemember = false; }
    }

    static readonly string PosFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LazyScreen", "positions.json");

    static Dictionary<string, int[]> LoadPositions()
    {
        try
        {
            if (File.Exists(PosFile))
                return System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, int[]>>(File.ReadAllText(PosFile)) ?? new();
        }
        catch { }
        return new();
    }

    static void RememberPositions(List<MonitorInfo> monitors)
    {
        try
        {
            var mem = LoadPositions();
            bool changed = false;
            var actives = monitors.Where(m => m.Active).ToList();
            foreach (var m in actives)
            {
                // [x, y, largeur, hauteur, Hz]. Position memorisee seulement si plusieurs ecrans sont allumes
                // (un ecran seul est toujours en 0,0 : ca effacerait sa vraie place).
                mem.TryGetValue(m.Key, out var p);
                int x = m.Bounds.X, y = m.Bounds.Y;
                if (actives.Count < 2 && p != null && p.Length >= 2) { x = p[0]; y = p[1]; }
                var now = new[] { x, y, m.Bounds.Width, m.Bounds.Height, (int)Math.Round(m.RefreshHz) };
                if (p != null && p.SequenceEqual(now)) continue;
                mem[m.Key] = now;
                changed = true;
            }
            if (!changed) return;
            Directory.CreateDirectory(Path.GetDirectoryName(PosFile));
            File.WriteAllText(PosFile, System.Text.Json.JsonSerializer.Serialize(mem));
        }
        catch { }
    }

    static void DisableInternal(List<string> keys, string preferredPrimary)
    {
        var (paths, modes) = Query(QDC_ONLY_ACTIVE_PATHS);
        var keep = new List<DISPLAYCONFIG_PATH_INFO>();
        foreach (var p in paths)
        {
            var tn = TargetName(p.targetInfo.adapterId, p.targetInfo.id);
            if (!keys.Contains(MakeKey(tn, p.targetInfo.adapterId, p.targetInfo.id))) keep.Add(p);
        }
        if (keep.Count == 0) throw new InvalidOperationException(L.T("You cannot turn off every screen.", "Impossible de couper tous les écrans."));
        if (keep.Count == paths.Length) return;

        // Reconstruire la liste des modes avec seulement ceux encore utilises
        var newModes = new List<DISPLAYCONFIG_MODE_INFO>();
        var remap = new Dictionary<uint, uint>();
        uint Map(uint old)
        {
            if (old == DISPLAYCONFIG_PATH_MODE_IDX_INVALID || old >= modes.Length) return DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
            if (!remap.TryGetValue(old, out uint n)) { n = (uint)newModes.Count; newModes.Add(modes[old]); remap[old] = n; }
            return n;
        }
        var newPaths = keep.ToArray();
        for (int i = 0; i < newPaths.Length; i++)
        {
            newPaths[i].sourceInfo.modeInfoIdx = Map(newPaths[i].sourceInfo.modeInfoIdx);
            newPaths[i].targetInfo.modeInfoIdx = Map(newPaths[i].targetInfo.modeInfoIdx);
        }
        var modeArr = newModes.ToArray();

        // Recoller les ecrans restants (pas de trou) et garder un ecran principal en 0,0
        int primaryModeIdx = -1;
        if (preferredPrimary != null)
        {
            int pi = FindPathIndex(newPaths, preferredPrimary);
            if (pi >= 0) primaryModeIdx = (int)newPaths[pi].sourceInfo.modeInfoIdx;
        }
        Compact(modeArr, primaryModeIdx);

        Apply(newPaths, modeArr);
    }

    /// <summary>
    /// Si les ecrans sont sur une seule rangee horizontale, on les recolle cote a cote
    /// (sinon Windows refuse ou laisse un trou). Puis on remet l'ecran principal en 0,0.
    /// </summary>
    static void Compact(DISPLAYCONFIG_MODE_INFO[] modes, int primaryIdx)
    {
        var src = Enumerable.Range(0, modes.Length).Where(i => modes[i].infoType == MODE_INFO_TYPE_SOURCE).ToList();
        if (src.Count == 0) return;

        // Ecran principal : celui demande, sinon celui deja en 0,0, sinon le plus proche de l'origine
        if (primaryIdx < 0 || !src.Contains(primaryIdx))
        {
            primaryIdx = src.FirstOrDefault(i => modes[i].sourceMode.position.x == 0 && modes[i].sourceMode.position.y == 0, -1);
            if (primaryIdx < 0)
                primaryIdx = src.OrderBy(i => Math.Abs((long)modes[i].sourceMode.position.x) + Math.Abs((long)modes[i].sourceMode.position.y)).First();
        }

        bool oneRow = true;
        foreach (var a in src)
            foreach (var b in src)
            {
                var ma = modes[a].sourceMode; var mb = modes[b].sourceMode;
                if (ma.position.y >= mb.position.y + mb.height || mb.position.y >= ma.position.y + ma.height) oneRow = false;
            }

        if (oneRow && src.Count > 1)
        {
            int x = 0;
            foreach (var i in src.OrderBy(i => modes[i].sourceMode.position.x))
            {
                modes[i].sourceMode.position.x = x;
                x += (int)modes[i].sourceMode.width;
            }
        }

        var origin = modes[primaryIdx].sourceMode.position;
        foreach (var i in src)
        {
            modes[i].sourceMode.position.x -= origin.x;
            modes[i].sourceMode.position.y -= origin.y;
        }
    }

    static int FindPathIndex(DISPLAYCONFIG_PATH_INFO[] paths, string key)
    {
        for (int i = 0; i < paths.Length; i++)
        {
            var tn = TargetName(paths[i].targetInfo.adapterId, paths[i].targetInfo.id);
            if (MakeKey(tn, paths[i].targetInfo.adapterId, paths[i].targetInfo.id) == key) return i;
        }
        return -1;
    }

    static void Apply(DISPLAYCONFIG_PATH_INFO[] paths, DISPLAYCONFIG_MODE_INFO[] modes)
    {
        int err = SetDisplayConfig((uint)paths.Length, paths, (uint)modes.Length, modes, ApplyFlags);
        if (err != ERROR_SUCCESS) throw new InvalidOperationException(L.T($"Windows refused these settings (error {err}).", $"Windows a refusé la configuration (erreur {err})."));
    }
}
