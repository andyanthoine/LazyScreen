using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace LazyScreen;

/// <summary>Couleurs, polices et petits composants du theme sombre.</summary>
public static class Theme
{
    public static readonly Color Bg = Color.FromArgb(28, 29, 34);
    public static readonly Color Border = Color.FromArgb(58, 61, 70);
    public static readonly Color Surface = Color.FromArgb(40, 42, 49);
    public static readonly Color SurfaceHover = Color.FromArgb(52, 55, 64);
    public static readonly Color SurfacePressed = Color.FromArgb(34, 36, 42);
    public static readonly Color Accent = Color.FromArgb(76, 141, 255);
    public static readonly Color AccentHover = Color.FromArgb(104, 160, 255);
    public static readonly Color AccentPressed = Color.FromArgb(60, 118, 220);
    public static readonly Color AccentTint = Color.FromArgb(38, 54, 86);
    public static readonly Color Text = Color.FromArgb(236, 238, 243);
    public static readonly Color TextDim = Color.FromArgb(150, 156, 168);
    public static readonly Color TextDisabled = Color.FromArgb(95, 100, 110);
    public static readonly Color Danger = Color.FromArgb(232, 84, 76);
    public static readonly Color DangerTint = Color.FromArgb(78, 38, 40);
    public static readonly Color Success = Color.FromArgb(63, 185, 80);

    public static readonly string IconFontName =
        FontFamily.Families.Any(f => f.Name == "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";

    // Glyphes (Segoe Fluent Icons / MDL2)
    public const string GMonitor = "";
    public const string GStar = "";
    public const string GStarFill = "";
    public const string GPower = "";
    public const string GVolume = "";
    public const string GSettings = "";
    public const string GClose = "";
    public const string GAdd = "";
    public const string GWindows = "";
    public const string GDownload = "";
    public const string GCheck = "";
    public const string GUndo = "";
    public const string GPin = "";
    public const string GTv = "";
    public const string GPlay = "";
    public const string GIdentify = "";

    public static Font UiFont(float px, FontStyle style = FontStyle.Regular) => new("Segoe UI", px, style, GraphicsUnit.Pixel);
    public static Font SemiBold(float px) => new("Segoe UI Semibold", px, FontStyle.Regular, GraphicsUnit.Pixel);
    public static Font IconFont(float px) => new(IconFontName, px, FontStyle.Regular, GraphicsUnit.Pixel);

    /// <summary>A passer comme "glyphe" pour afficher l'icone de l'appli (canape) au lieu d'un pictogramme.</summary>
    public const string GApp = "\u0001app";

    static Bitmap appLogo256;
    /// <summary>Icone de l'appli (image 256 px de app.ico, integree a l'exe), redimensionnee en px x px.</summary>
    public static Bitmap AppLogo(int px)
    {
        try
        {
            if (appLogo256 == null)
            {
                using var s = typeof(Theme).Assembly.GetManifestResourceStream("app.ico");
                using var icon = new Icon(s, 256, 256);
                appLogo256 = icon.ToBitmap();
            }
            var b = new Bitmap(px, px);
            using var g = Graphics.FromImage(b);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.DrawImage(appLogo256, 0, 0, px, px);
            return b;
        }
        catch { return null; }
    }

    /// <summary>Petite image de l'icone de l'appli, prete a poser dans une fenetre.</summary>
    public static Control AppLogoBox(int px, int x, int y) => new PictureBox
    {
        Image = AppLogo(px), SizeMode = PictureBoxSizeMode.Normal, BackColor = Color.Transparent,
        Location = new Point(x, y), Size = new Size(px, px),
    };

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2;
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    [DllImport("shcore.dll")]
    static extern int GetDpiForMonitor(IntPtr hmon, int type, out uint dpiX, out uint dpiY);

    /// <summary>Facteur d'echelle (1.0 = 96 dpi) de l'ecran qui contient ce point.</summary>
    public static float ScaleAt(Point p)
    {
        try
        {
            var h = Native.MonitorFromPoint(new Native.POINT { X = p.X, Y = p.Y }, Native.MONITOR_DEFAULTTONEAREST);
            if (GetDpiForMonitor(h, 0, out uint dx, out _) == 0) return dx / 96f;
        }
        catch { }
        return 1f;
    }
}

public enum ButtonKind { Normal, Accent, Ghost, Danger }

/// <summary>Bouton arrondi du theme sombre, avec icone, texte et sous-texte optionnels.</summary>
public class DarkButton : Control
{
    public string Glyph { get; set; }
    public string SubText { get; set; }
    /// <summary>Sous-texte sur plusieurs lignes si besoin (explications des reglages).</summary>
    public bool WrapSub { get; set; }
    public ButtonKind Kind { get; set; } = ButtonKind.Normal;
    public bool Selected { get; set; }
    public bool Centered { get; set; }
    public float S { get; set; } = 1f;
    public float GlyphSize { get; set; } = 16;
    public float TextSize { get; set; } = 14;
    public Color? GlyphColor { get; set; }
    public float Radius { get; set; } = 8;
    public bool Flat { get; set; }

    bool hover, pressed;

    public DarkButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        SetStyle(ControlStyles.Selectable, false);
        Cursor = Cursors.Hand;
        BackColor = Color.Transparent;
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }

    /// <summary>Largeur qu'il faut a un bouton (icone + texte en gras + marges) pour que son texte ne soit jamais coupe.</summary>
    public static int NeededWidth(string text, string glyph, float textSize, float glyphSize, float s)
    {
        int pad = (int)(12 * s), w = 2 * pad;
        if (!string.IsNullOrEmpty(glyph))
        {
            using var f = Theme.IconFont(glyphSize * s);
            w += TextRenderer.MeasureText(glyph, f, Size.Empty, TextFormatFlags.NoPadding).Width + (int)(8 * s);
        }
        using var tf = Theme.UiFont(textSize * s, FontStyle.Bold);
        w += TextRenderer.MeasureText(text ?? "", tf, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + (int)(2 * s);
        return w;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

        Color fill, fore = Theme.Text, border = Color.Empty;
        switch (Kind)
        {
            case ButtonKind.Accent:
                fill = pressed ? Theme.AccentPressed : hover ? Theme.AccentHover : Theme.Accent;
                fore = Color.White;
                break;
            case ButtonKind.Ghost:
                fill = pressed ? Theme.SurfacePressed : hover ? Theme.SurfaceHover : Color.Transparent;
                border = hover || Flat ? Color.Empty : Theme.Border;
                break;
            case ButtonKind.Danger:
                fill = pressed ? Theme.SurfacePressed : hover ? Theme.DangerTint : Theme.Surface;
                fore = hover ? Color.FromArgb(255, 160, 152) : Theme.Text;
                break;
            default:
                fill = pressed ? Theme.SurfacePressed : hover ? Theme.SurfaceHover : Theme.Surface;
                break;
        }
        if (Selected && Kind != ButtonKind.Accent)
        {
            fill = hover ? Color.FromArgb(48, 66, 104) : Theme.AccentTint;
            border = Theme.Accent;
        }
        if (!Enabled)
        {
            fore = Theme.TextDisabled;
            if (Kind == ButtonKind.Accent) fill = Theme.Surface;
            if (!Selected) border = Color.Empty;
        }

        using (var path = Theme.Rounded(rect, Radius * S))
        {
            if (fill.A > 0) using (var b = new SolidBrush(fill)) g.FillPath(b, path);
            if (!border.IsEmpty) using (var p = new Pen(border, Math.Max(1f, S))) g.DrawPath(p, path);
        }

        int pad = (int)(12 * S);
        int x = pad;
        bool hasText = !string.IsNullOrEmpty(Text);

        if (!string.IsNullOrEmpty(Glyph))
        {
            using var f = Theme.IconFont(GlyphSize * S);
            var gsz = TextRenderer.MeasureText(g, Glyph, f, Size.Empty, TextFormatFlags.NoPadding);
            Color gc = !Enabled ? Theme.TextDisabled : GlyphColor ?? (Selected ? Theme.Accent : fore);
            int gx = hasText ? x : (Width - gsz.Width) / 2;
            if (hasText && Centered)
            {
                using var tf = Theme.UiFont(TextSize * S);
                int tw = TextRenderer.MeasureText(g, Text, tf, Size.Empty, TextFormatFlags.NoPadding).Width;
                gx = (Width - (gsz.Width + (int)(8 * S) + tw)) / 2;
            }
            TextRenderer.DrawText(g, Glyph, f, new Point(gx, (Height - gsz.Height) / 2), gc, TextFormatFlags.NoPadding);
            x = gx + gsz.Width + (int)(8 * S);
            if (!hasText) return;
        }
        else if (Centered) x = 0;

        if (!hasText) return;
        using var font = Theme.UiFont(TextSize * S, Selected || Kind == ButtonKind.Accent ? FontStyle.Bold : FontStyle.Regular);
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
        if (Centered && string.IsNullOrEmpty(Glyph)) flags |= TextFormatFlags.HorizontalCenter;
        int right = Centered && string.IsNullOrEmpty(Glyph) ? Width : Width - pad;

        if (string.IsNullOrEmpty(SubText))
        {
            TextRenderer.DrawText(g, Text, font, new Rectangle(x, 0, right - x, Height), fore, flags);
        }
        else
        {
            using var sf = Theme.UiFont((TextSize - 2) * S);
            int th = TextRenderer.MeasureText(g, "Ag", font, Size.Empty, TextFormatFlags.NoPadding).Height;
            int sh = TextRenderer.MeasureText(g, "Ag", sf, Size.Empty, TextFormatFlags.NoPadding).Height;
            var subFlags = flags;
            if (WrapSub)
            {
                subFlags = TextFormatFlags.NoPadding | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis;
                sh = TextRenderer.MeasureText(g, SubText, sf, new Size(right - x, 0), subFlags).Height;
            }
            int top = (Height - th - sh - (int)(2 * S)) / 2;
            TextRenderer.DrawText(g, Text, font, new Rectangle(x, top, right - x, th), fore, flags);
            Color sc = Kind == ButtonKind.Accent && Enabled ? Color.FromArgb(220, 232, 255) : Theme.TextDim;
            TextRenderer.DrawText(g, SubText, sf, new Rectangle(x, top + th + (int)(2 * S), right - x, sh), sc, subFlags);
        }
    }
}

/// <summary>Carte arrondie sur laquelle on peut poser d'autres controles.</summary>
public class CardPanel : Panel
{
    public float S { get; set; } = 1f;
    public Color Fill { get; set; } = Theme.Surface;
    public Color? BorderColor { get; set; }
    public Action<Graphics> PaintContent { get; set; }

    public CardPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 10 * S))
        {
            using (var b = new SolidBrush(Fill)) g.FillPath(b, path);
            if (BorderColor.HasValue) using (var p = new Pen(BorderColor.Value, Math.Max(1f, S))) g.DrawPath(p, path);
        }
        PaintContent?.Invoke(g);
    }
}

/// <summary>Menus contextuels sombres.</summary>
public class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer() : base(new DarkColors()) { RoundedEdges = true; }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Theme.Text : Theme.TextDisabled;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var g = e.Graphics;
        using var f = Theme.IconFont(e.Item.Font.Size);
        var r = e.ImageRectangle;
        TextRenderer.DrawText(g, Theme.GCheck, f, r, Theme.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    class DarkColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Surface;
        public override Color ImageMarginGradientBegin => Theme.Surface;
        public override Color ImageMarginGradientMiddle => Theme.Surface;
        public override Color ImageMarginGradientEnd => Theme.Surface;
        public override Color MenuBorder => Theme.Border;
        public override Color MenuItemBorder => Theme.SurfaceHover;
        public override Color MenuItemSelected => Theme.SurfaceHover;
        public override Color MenuItemSelectedGradientBegin => Theme.SurfaceHover;
        public override Color MenuItemSelectedGradientEnd => Theme.SurfaceHover;
        public override Color SeparatorDark => Theme.Border;
        public override Color SeparatorLight => Theme.Surface;
        public override Color CheckBackground => Theme.Surface;
        public override Color CheckSelectedBackground => Theme.SurfaceHover;
        public override Color CheckPressedBackground => Theme.SurfaceHover;
    }

    public static ContextMenuStrip CreateMenu(float s)
    {
        return new ContextMenuStrip
        {
            Renderer = new DarkMenuRenderer(),
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            Font = Theme.UiFont(14 * s),
            ShowImageMargin = true,
            ShowCheckMargin = false,
        };
    }
}

/// <summary>Base des fenetres sans bordure du theme : fond sombre, coins arrondis, ombre.</summary>
public class DarkForm : Form
{
    public float S { get; protected set; } = 1f;

    public DarkForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        KeyPreview = true;
        DoubleBuffered = true;
    }

    static Icon appIcon;
    static Icon AppIcon
    {
        get
        {
            if (appIcon == null)
            {
                try { appIcon = Icon.ExtractAssociatedIcon(Environment.ProcessPath); } catch { }
            }
            return appIcon;
        }
    }

    bool appWindow;

    /// <summary>
    /// Fenetre "normale" : bouton dans la barre des taches, reductible, et ne se ferme pas quand on clique ailleurs.
    /// Elle reste au premier plan seulement tant qu'elle est active (pour passer devant un VLC plein ecran).
    /// </summary>
    protected bool AppWindow
    {
        get => appWindow;
        set
        {
            appWindow = value;
            ShowInTaskbar = value;
            if (value && AppIcon != null) Icon = AppIcon;
        }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ClassStyle |= 0x20000; // CS_DROPSHADOW
            if (appWindow) cp.Style |= 0x00020000 | 0x00080000; // WS_MINIMIZEBOX | WS_SYSMENU : clic sur la barre des taches = reduire / restaurer
            return cp;
        }
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (appWindow) TopMost = true;
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (appWindow) TopMost = false;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.ApplyDarkTitle(Handle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var p = new Pen(Theme.Border, Math.Max(1f, S));
        e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        base.OnKeyDown(e);
    }

    // ---------- deplacement a la souris : fond, textes et cartes servent de poignee

    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    void StartDrag(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(Handle, 0xA1 /* WM_NCLBUTTONDOWN */, (IntPtr)2 /* HTCAPTION */, IntPtr.Zero);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        StartDrag(this, e);
    }

    protected override void OnControlAdded(ControlEventArgs e)
    {
        base.OnControlAdded(e);
        Hook(e.Control);
    }

    void Hook(Control c)
    {
        if (c is TextLabel || c is CardPanel) c.MouseDown += StartDrag;
        if (c is CardPanel) c.ControlAdded += (_, ev) => Hook(ev.Control);
        foreach (Control child in c.Controls) Hook(child);
    }

    protected int P(float v) => (int)Math.Round(v * S);

    /// <summary>Place la fenetre pres du point donne, entierement dans la zone de travail de son ecran.</summary>
    protected void PlaceNear(Point p, bool center = false)
    {
        var mi = Native.MonitorInfoAt(p);
        var wa = mi.rcWork.ToRectangle();
        int x = center ? wa.Left + (wa.Width - Width) / 2 : p.X + P(8);
        int y = center ? wa.Top + (wa.Height - Height) / 2 : p.Y + P(8);
        if (x + Width > wa.Right) x = p.X - Width - P(8);
        if (y + Height > wa.Bottom) y = wa.Bottom - Height - P(8);
        x = Math.Max(wa.Left + P(8), Math.Min(x, wa.Right - Width - P(8)));
        y = Math.Max(wa.Top + P(8), Math.Min(y, wa.Bottom - Height - P(8)));
        Location = new Point(x, y);
    }

    protected TextLabel AddLabel(string text, Font font, Color color, int x, int y, int w = 0, int h = 0)
    {
        var l = new TextLabel(text, font, color) { Location = new Point(x, y) };
        if (w != 0) l.Size = new Size(w, h);
        else l.Size = TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding) + new Size(2, 2);
        Controls.Add(l);
        return l;
    }
}

/// <summary>Titre de section cliquable avec une fleche pour la replier / deplier.</summary>
public class SectionHeader : Control
{
    readonly Font titleFont, iconFont, summaryFont;
    readonly string summary;
    public bool Collapsed { get; }
    bool hover;

    public SectionHeader(string title, string summary, bool collapsed, float s)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Text = title;
        this.summary = summary;
        Collapsed = collapsed;
        titleFont = Theme.SemiBold(11.5f * s);
        iconFont = Theme.IconFont(9f * s);
        summaryFont = Theme.UiFont(11.5f * s);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var color = hover ? Theme.Text : Theme.TextDim;
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
        int iconW = (int)(iconFont.Size * 1.9f);
        // ChevronRight (replie) / ChevronDown (deplie)
        TextRenderer.DrawText(g, Collapsed ? "" : "", iconFont, new Rectangle(0, 0, iconW, Height), color, flags);
        var tsz = TextRenderer.MeasureText(g, Text, titleFont, Size.Empty, flags);
        TextRenderer.DrawText(g, Text, titleFont, new Rectangle(iconW, 0, tsz.Width + 2, Height), color, flags);
        if (Collapsed && !string.IsNullOrEmpty(summary))
        {
            int sx = iconW + tsz.Width + (int)(titleFont.Size * 0.8f);
            TextRenderer.DrawText(g, "·  " + summary, summaryFont, new Rectangle(sx, 0, Math.Max(0, Width - sx), Height), Theme.TextDisabled,
                flags | TextFormatFlags.EndEllipsis);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { titleFont.Dispose(); iconFont.Dispose(); summaryFont.Dispose(); }
        base.Dispose(disposing);
    }
}

/// <summary>
/// Texte simple dessine avec SA police (immunise contre le re-dimensionnement automatique
/// des polices que WinForms applique quand l'ecran est zoome).
/// </summary>
public class TextLabel : Control
{
    readonly Font textFont;
    public ContentAlignment TextAlign { get; set; } = ContentAlignment.TopLeft;
    public Color TextColor { get; set; }

    public TextLabel(string text, Font font, Color color)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Color.Transparent;
        Text = text;
        textFont = font;
        TextColor = color;
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        if (TextAlign == ContentAlignment.MiddleCenter) flags |= TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(e.Graphics, Text, textFont, ClientRectangle, TextColor, flags);
    }
}
