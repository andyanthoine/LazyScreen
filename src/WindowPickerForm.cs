using static LazyScreen.Native;

namespace LazyScreen;

/// <summary>Grille d'apercus en direct de toutes les fenetres, avec boutons "envoyer vers l'ecran X".</summary>
public class WindowPickerForm : DarkForm
{
    readonly App app;
    readonly Point anchor;
    readonly List<(IntPtr thumb, Rectangle area, IntPtr hwnd)> thumbs = new();
    List<MonitorInfo> monitors;
    MonitorInfo here;

    public WindowPickerForm(App app, Point anchor)
    {
        this.app = app;
        this.anchor = anchor;
        S = Theme.ScaleAt(anchor);
        AppWindow = true;
        Text =L.T("LazyScreen – Windows", "LazyScreen – Fenêtres");
        Build();
    }

    void Build()
    {
        monitors = DisplayManager.GetMonitors().Where(m => m.Active).ToList();
        here = DisplayManager.MonitorAt(monitors, anchor);
        var windows = WindowMover.GetWindows();

        var wa = MonitorInfoAt(anchor).rcWork.ToRectangle();
        int pad = P(22), gap = P(14);
        int headerH = P(96);
        int availW = (int)(wa.Width * 0.9) - 2 * pad;
        int availH = (int)(wa.Height * 0.9) - headerH - pad;

        // ---------- taille des tuiles : la plus grande qui tient
        int n = Math.Max(1, windows.Count);
        int btnH = P(38), titleH = P(30);
        int tileW = P(180), cols = n;
        for (int c = 1; c <= n; c++)
        {
            int rows = (n + c - 1) / c;
            int tw = Math.Min(P(360), (availW - gap * (c - 1)) / c);
            int th = (int)(tw * 0.58) + titleH + btnH + P(28);
            if (rows * th + (rows - 1) * gap <= availH) { tileW = tw; cols = c; break; }
            tileW = Math.Max(P(170), tw); cols = c;
        }
        int thumbH = (int)(tileW * 0.58);
        int tileH = thumbH + titleH + btnH + P(28);
        int rowsCount = (n + cols - 1) / cols;
        int W = Math.Max(P(560), cols * tileW + (cols - 1) * gap + 2 * pad);
        int H = headerH + rowsCount * tileH + (rowsCount - 1) * gap + pad;

        // ---------- en-tete
        AddLabel(Theme.GWindows, Theme.IconFont(22 * S), Theme.Accent, pad, P(22));
        AddLabel(L.T("Move a window", "Déplacer une fenêtre"), Theme.SemiBold(20 * S), Theme.Text, pad + P(36), P(18));
        AddLabel(L.T("Click a preview to bring the window here, or a screen to send it there.", "Cliquez sur un aperçu pour ramener la fenêtre ici, ou sur un écran pour l'y envoyer."),
            Theme.UiFont(13 * S), Theme.TextDim, pad + P(36), P(50));
        var close = new DarkButton
        {
            S = S, Glyph = Theme.GClose, Kind = ButtonKind.Ghost, Flat = true, GlyphSize = 14,
            Location = new Point(W - pad - P(34), P(18)), Size = new Size(P(36), P(36)),
        };
        close.Click += (_, _) => Close();
        Controls.Add(close);

        if (windows.Count == 0)
        {
            AddLabel(L.T("No open windows.", "Aucune fenêtre ouverte."), Theme.UiFont(15 * S), Theme.TextDim, pad, headerH + P(10));
        }

        // ---------- tuiles
        for (int i = 0; i < windows.Count; i++)
        {
            var win = windows[i];
            int cx = pad + (i % cols) * (tileW + gap);
            int cy = headerH + (i / cols) * (tileH + gap);
            bool isHere = here != null && string.Equals(win.MonitorGdi, here.GdiName, StringComparison.OrdinalIgnoreCase);
            var cur = monitors.FirstOrDefault(m => string.Equals(m.GdiName, win.MonitorGdi, StringComparison.OrdinalIgnoreCase));

            var tile = new CardPanel { S = S, Location = new Point(cx, cy), Size = new Size(tileW, tileH), Fill = Theme.Surface };
            int ip = P(10);
            var thumbArea = new Rectangle(ip, ip, tileW - 2 * ip, thumbH);

            tile.PaintContent = g =>
            {
                // fond de l'apercu (visible si la fenetre est reduite)
                using (var b = new SolidBrush(Color.FromArgb(24, 25, 30)))
                using (var path = Theme.Rounded(thumbArea, 6 * S)) g.FillPath(b, path);
                int ty = ip + thumbH + P(6);
                int tx = ip;
                if (win.Icon != null)
                {
                    try { g.DrawIcon(win.Icon, new Rectangle(tx, ty + P(3), P(20), P(20))); } catch { }
                    tx += P(28);
                }
                using var f = Theme.UiFont(13 * S, FontStyle.Bold);
                TextRenderer.DrawText(g, win.Title, f, new Rectangle(tx, ty, tileW - tx - ip, P(26)), Theme.Text,
                    TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };

            // clic sur l'apercu = ramener ici
            var hit = new Panel { Location = thumbArea.Location, Size = thumbArea.Size, BackColor = Color.Transparent, Cursor = Cursors.Hand };
            hit.Click += (_, _) => { if (here != null) MoveWin(win.Handle, here.GdiName); };
            tile.Controls.Add(hit);

            // boutons ecrans
            int by = ip + thumbH + titleH + P(8);
            int bgap = P(6);
            int bw = (tileW - 2 * ip - bgap * (monitors.Count - 1)) / Math.Max(1, monitors.Count);
            for (int k = 0; k < monitors.Count; k++)
            {
                var m = monitors[k];
                bool isCurrent = cur != null && cur.Key == m.Key;
                bool isHereMon = here != null && here.Key == m.Key;
                var b = new DarkButton
                {
                    S = S, TextSize = 12, Centered = true,
                    Text = isCurrent ? $"{m.Number} · {L.T("current", "actuel")}" : isHereMon ? $"{m.Number} · {L.T("Here", "Ici")}" : $"{m.Number} · {m.Name}",
                    Kind = isCurrent ? ButtonKind.Ghost : isHereMon ? ButtonKind.Accent : ButtonKind.Ghost,
                    Flat = isCurrent,
                    Location = new Point(ip + k * (bw + bgap), by), Size = new Size(bw, btnH),
                };
                if (isCurrent) { b.Enabled = false; }
                var target = m;
                b.Click += (_, _) => { if (!isCurrent) MoveWin(win.Handle, target.GdiName); };
                tile.Controls.Add(b);
            }

            Controls.Add(tile);
            thumbs.Add((IntPtr.Zero, new Rectangle(cx + thumbArea.X, cy + thumbArea.Y, thumbArea.Width, thumbArea.Height), win.Handle));
        }

        ClientSize = new Size(W, H);
        Location = new Point(wa.Left + (wa.Width - W) / 2, wa.Top + (wa.Height - H) / 2);
    }

    void MoveWin(IntPtr hwnd, string gdi)
    {
        app.KeepPopupOpen = true;
        try
        {
            if (!WindowMover.MoveToMonitor(hwnd, gdi))
                DarkDialog.Error(anchor, L.T("Could not move this window. If it runs as administrator, Windows does not let a normal app move it.", "Impossible de déplacer cette fenêtre. Si elle a été lancée en administrateur, Windows interdit de la déplacer depuis une appli normale."));
        }
        finally { app.KeepPopupOpen = false; }
        Close();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        RegisterThumbnails();
        ForceForeground(Handle);
        Activate();
    }

    void RegisterThumbnails()
    {
        for (int i = 0; i < thumbs.Count; i++)
        {
            var (_, area, hwnd) = thumbs[i];
            if (DwmRegisterThumbnail(Handle, hwnd, out var th) != 0) continue;
            DwmQueryThumbnailSourceSize(th, out var src);
            var dest = area;
            if (src.X > 0 && src.Y > 0)
            {
                // garder les proportions, centre dans la zone
                double r = Math.Min((double)area.Width / src.X, (double)area.Height / src.Y);
                int w = (int)(src.X * r), h = (int)(src.Y * r);
                dest = new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
            }
            var props = new DWM_THUMBNAIL_PROPERTIES
            {
                dwFlags = DWM_TNP_RECTDESTINATION | DWM_TNP_VISIBLE | DWM_TNP_OPACITY | DWM_TNP_SOURCECLIENTAREAONLY,
                rcDestination = RECT.From(dest),
                opacity = 255,
                fVisible = 1,
                fSourceClientAreaOnly = 0,
            };
            DwmUpdateThumbnailProperties(th, ref props);
            thumbs[i] = (th, area, hwnd);
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        foreach (var t in thumbs) if (t.thumb != IntPtr.Zero) DwmUnregisterThumbnail(t.thumb);
        thumbs.Clear();
        base.OnFormClosed(e);
    }
}

