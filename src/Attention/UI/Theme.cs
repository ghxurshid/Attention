using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace Attention.UI;

internal static class Theme
{
    public static readonly Color Bg = Color.FromArgb(13, 15, 22);
    public static readonly Color Sidebar = Color.FromArgb(18, 20, 29);
    public static readonly Color Surface = Color.FromArgb(24, 27, 38);
    public static readonly Color Surface2 = Color.FromArgb(32, 36, 50);
    public static readonly Color SurfaceHover = Color.FromArgb(42, 47, 65);
    public static readonly Color Border = Color.FromArgb(46, 52, 70);
    public static readonly Color Text = Color.FromArgb(236, 238, 245);
    public static readonly Color TextSoft = Color.FromArgb(200, 204, 218);
    public static readonly Color Muted = Color.FromArgb(140, 146, 165);
    public static readonly Color Accent = Color.FromArgb(124, 92, 255);
    public static readonly Color Accent2 = Color.FromArgb(0, 194, 255);
    public static readonly Color Pink = Color.FromArgb(236, 72, 153);
    public static readonly Color Success = Color.FromArgb(34, 197, 94);
    public static readonly Color Warning = Color.FromArgb(245, 158, 11);
    public static readonly Color Danger = Color.FromArgb(239, 68, 68);

    private static readonly Dictionary<(string, float, FontStyle), Font> Fonts = new();
    private static string? _iconFamily;

    public static Font UI(float size, FontStyle style = FontStyle.Regular) => Get("Segoe UI", size, style);

    public static Font Icon(float size) => Get(IconFamily, size, FontStyle.Regular);

    private static string IconFamily => _iconFamily ??= new InstalledFontCollection().Families
        .Any(f => f.Name == "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";

    private static Font Get(string family, float size, FontStyle style)
    {
        var key = (family, size, style);
        if (!Fonts.TryGetValue(key, out var f)) Fonts[key] = f = new Font(family, size, style);
        return f;
    }

    public static (Color A, Color B) KindColors(Core.AttentionKind kind) =>
        kind == Core.AttentionKind.Mention ? (Accent, Pink) : (Accent2, Accent);

    private static readonly (Color, Color)[] AvatarPalette =
    [
        (Color.FromArgb(124, 92, 255), Color.FromArgb(236, 72, 153)),
        (Color.FromArgb(0, 194, 255), Color.FromArgb(124, 92, 255)),
        (Color.FromArgb(34, 197, 94), Color.FromArgb(0, 194, 255)),
        (Color.FromArgb(245, 158, 11), Color.FromArgb(239, 68, 68)),
        (Color.FromArgb(236, 72, 153), Color.FromArgb(245, 158, 11)),
    ];

    public static (Color, Color) AvatarColors(long seed) => AvatarPalette[(int)(Math.Abs(seed) % AvatarPalette.Length)];

    public static string Initials(string? name)
    {
        var parts = (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => char.IsLetterOrDigit(p[0])).Take(2).Select(p => char.ToUpperInvariant(p[0]));
        var s = new string(parts.ToArray());
        return s.Length == 0 ? "?" : s;
    }

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Color Blend(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
        (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    public static void HighQuality(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    }

    public static void DrawAvatar(Graphics g, RectangleF r, string initials, long seed, float fontSize)
    {
        var (a, b) = AvatarColors(seed);
        using var br = new LinearGradientBrush(r, a, b, 45f);
        g.FillEllipse(br, r);
        TextRenderer.DrawText(g, initials, UI(fontSize, FontStyle.Bold), Rectangle.Round(r), Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    // ---------------------------------------------------------------- DWM (Windows 11 oyna bezaklari)

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? app, string? idList);

    public static void DarkChrome(Form f)
    {
        int on = 1;
        DwmSetWindowAttribute(f.Handle, 20, ref on, 4);              // DWMWA_USE_IMMERSIVE_DARK_MODE
        int caption = ColorTranslator.ToWin32(Sidebar);
        DwmSetWindowAttribute(f.Handle, 35, ref caption, 4);         // DWMWA_CAPTION_COLOR
        int border = ColorTranslator.ToWin32(Border);
        DwmSetWindowAttribute(f.Handle, 34, ref border, 4);          // DWMWA_BORDER_COLOR
    }

    public static void RoundCorners(Form f)
    {
        int round = 2;                                               // DWMWCP_ROUND
        DwmSetWindowAttribute(f.Handle, 33, ref round, 4);
    }

    public static void DarkScrollbars(Control c) => SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
}

internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer() : base(new Colors()) => RoundedEdges = false;

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Muted;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Theme.Muted;
        base.OnRenderArrow(e);
    }

    private sealed class Colors : ProfessionalColorTable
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
        public override Color MenuItemPressedGradientBegin => Theme.Surface2;
        public override Color MenuItemPressedGradientEnd => Theme.Surface2;
        public override Color SeparatorDark => Theme.Border;
        public override Color SeparatorLight => Theme.Surface;
        public override Color CheckBackground => Theme.Accent;
        public override Color CheckSelectedBackground => Theme.Accent;
        public override Color CheckPressedBackground => Theme.Accent;
        public override Color ButtonCheckedHighlight => Theme.Accent;
    }
}

/// <summary>Tray va oyna ikonkalarini runtime'da chizadi (resurs fayllarisiz).</summary>
internal static class AppIcons
{
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    public static Bitmap RenderLogo(int size, Color? status = null, bool badge = false)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        float pad = size * 0.04f;
        var r = new RectangleF(pad, pad, size - pad * 2, size - pad * 2);
        using (var path = Theme.Round(r, size * 0.28f))
        using (var br = new LinearGradientBrush(r, Theme.Accent, Theme.Accent2, 45f))
            g.FillPath(br, path);

        using (var font = new Font("Segoe UI", size * 0.5f, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            g.DrawString("@", font, Brushes.White, new RectangleF(r.X, r.Y - size * 0.04f, r.Width, r.Height), sf);

        float d = size * 0.38f;
        if (status is { } st)
        {
            var dot = new RectangleF(size - d, size - d, d - 0.5f, d - 0.5f);
            using var ring = new SolidBrush(Theme.Bg);
            g.FillEllipse(ring, dot);
            dot.Inflate(-size * 0.06f, -size * 0.06f);
            using var b = new SolidBrush(st);
            g.FillEllipse(b, dot);
        }
        if (badge)
        {
            var dot = new RectangleF(size - d, 0, d - 0.5f, d - 0.5f);
            using var ring = new SolidBrush(Theme.Bg);
            g.FillEllipse(ring, dot);
            dot.Inflate(-size * 0.06f, -size * 0.06f);
            using var b = new SolidBrush(Theme.Danger);
            g.FillEllipse(b, dot);
        }
        return bmp;
    }

    public static Icon Create(int size, Color? status = null, bool badge = false)
    {
        using var bmp = RenderLogo(size, status, badge);
        IntPtr h = bmp.GetHicon();
        try { using var tmp = Icon.FromHandle(h); return (Icon)tmp.Clone(); }
        finally { DestroyIcon(h); }
    }

    private static Icon? _app;
    public static Icon App => _app ??= Create(48);
}
