using System.Diagnostics.CodeAnalysis;
using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace Attention.UI;

/// <summary>Barcha maxsus kontrollar uchun umumiy asos: double-buffer, shaffof fon.</summary>
internal abstract class PaintedControl : Control
{
    protected PaintedControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        ForeColor = Theme.Text;
    }
}

internal class RoundPanel : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = 16;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Fill { get; set; } = Theme.Surface;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Stroke { get; set; } = Theme.Border;

    public RoundPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.HighQuality(e.Graphics);
        using var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Radius);
        using var fill = new SolidBrush(Fill);
        e.Graphics.FillPath(fill, path);
        using var pen = new Pen(Stroke);
        e.Graphics.DrawPath(pen, path);
        base.OnPaint(e);
    }
}

public enum FancyStyle { Primary, Secondary, Danger, Ghost }

internal sealed class FancyButton : PaintedControl
{
    private bool _hover, _down;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public FancyStyle Style { get; set; } = FancyStyle.Primary;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? Glyph { get; set; }

    public FancyButton()
    {
        Font = Theme.UI(10f, FontStyle.Bold);
        Cursor = Cursors.Hand;
        Size = new Size(150, 42);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.HighQuality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        if (_down) r.Inflate(-1, -1);
        using var path = Theme.Round(r, 10);
        Color text = Theme.Text;

        switch (Style)
        {
            case FancyStyle.Primary:
                var a = _hover ? Theme.Blend(Theme.Accent, Color.White, 0.12f) : Theme.Accent;
                var b = _hover ? Theme.Blend(Theme.Accent2, Color.White, 0.12f) : Theme.Accent2;
                if (!Enabled) { a = Theme.Blend(a, Theme.Surface, 0.6f); b = Theme.Blend(b, Theme.Surface, 0.6f); }
                using (var br = new LinearGradientBrush(r, a, b, 0f)) g.FillPath(br, path);
                text = Color.White;
                break;
            case FancyStyle.Secondary:
                using (var br = new SolidBrush(_hover ? Theme.SurfaceHover : Theme.Surface2)) g.FillPath(br, path);
                using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, path);
                break;
            case FancyStyle.Danger:
                using (var br = new SolidBrush(Color.FromArgb(_hover ? 70 : 32, Theme.Danger))) g.FillPath(br, path);
                using (var pen = new Pen(Color.FromArgb(160, Theme.Danger))) g.DrawPath(pen, path);
                text = Color.FromArgb(255, 170, 170);
                break;
            case FancyStyle.Ghost:
                if (_hover) using (var br = new SolidBrush(Theme.Surface2)) g.FillPath(br, path);
                text = Theme.TextSoft;
                break;
        }
        if (!Enabled) text = Theme.Muted;

        const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        var textSize = TextRenderer.MeasureText(g, Text, Font, Size.Empty, flags);
        int glyphW = 0, gap = 0;
        var iconFont = Theme.Icon(Font.Size * 1.05f);
        if (!string.IsNullOrEmpty(Glyph))
        {
            glyphW = TextRenderer.MeasureText(g, Glyph, iconFont, Size.Empty, flags).Width;
            gap = string.IsNullOrEmpty(Text) ? 0 : 8;
        }
        int x = (Width - (glyphW + gap + textSize.Width)) / 2;
        if (glyphW > 0)
            TextRenderer.DrawText(g, Glyph, iconFont, new Rectangle(x, 1, glyphW, Height), text, flags);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(x + glyphW + gap, 0, textSize.Width + 2, Height), text, flags);
    }
}

internal sealed class ToggleSwitch : PaintedControl
{
    private readonly System.Windows.Forms.Timer _anim = new() { Interval = 12 };
    private bool _checked;
    private float _pos;

    public event EventHandler? CheckedChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            _anim.Start();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public ToggleSwitch()
    {
        Size = new Size(46, 26);
        Cursor = Cursors.Hand;
        _anim.Tick += (_, _) =>
        {
            float target = _checked ? 1 : 0;
            _pos += Math.Sign(target - _pos) * 0.16f;
            if (Math.Abs(target - _pos) < 0.16f) { _pos = target; _anim.Stop(); }
            Invalidate();
        };
    }

    /// <summary>Hodisa ko'tarmasdan qiymat o'rnatadi (UI'ni sinxronlash uchun).</summary>
    public void SetSilently(bool value) { _checked = value; _pos = value ? 1 : 0; Invalidate(); }

    protected override void OnClick(EventArgs e) { if (Enabled) Checked = !Checked; base.OnClick(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.HighQuality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.Round(r, r.Height / 2);
        using (var off = new SolidBrush(Theme.Border)) g.FillPath(off, path);
        if (_pos > 0)
        {
            int alpha = (int)(255 * _pos * (Enabled ? 1 : 0.5f));
            using var on = new LinearGradientBrush(r, Color.FromArgb(alpha, Theme.Accent), Color.FromArgb(alpha, Theme.Accent2), 0f);
            g.FillPath(on, path);
        }
        float d = r.Height - 6;
        float x = 3 + _pos * (r.Width - d - 6);
        using var knob = new SolidBrush(Enabled ? Color.White : Theme.Muted);
        g.FillEllipse(knob, x + 0.5f, 3.5f, d, d);
    }
}

internal sealed class Stepper : PaintedControl
{
    private int _value, _hoverZone;

    public event EventHandler? ValueChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public int Minimum { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public int Maximum { get; set; } = 100;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public string Suffix { get; set; } = "";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _value;
        set
        {
            value = Math.Clamp(value, Minimum, Maximum);
            if (_value == value) return;
            _value = value;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public Stepper() { Size = new Size(112, 32); Font = Theme.UI(9.5f, FontStyle.Bold); }

    public void SetSilently(int v) { _value = Math.Clamp(v, Minimum, Maximum); Invalidate(); }

    private int Zone(Point p) => p.X < Height ? -1 : p.X > Width - Height ? 1 : 0;

    protected override void OnMouseMove(MouseEventArgs e) { var z = Zone(e.Location); if (z != _hoverZone) { _hoverZone = z; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { _hoverZone = 0; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (Enabled) Value += Zone(e.Location); base.OnMouseDown(e); }
    protected override void OnMouseWheel(MouseEventArgs e) { if (Enabled) Value += Math.Sign(e.Delta); base.OnMouseWheel(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.HighQuality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.Round(r, 9);
        using (var br = new SolidBrush(Theme.Surface2)) g.FillPath(br, path);
        using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, path);

        var color = Enabled ? Theme.Text : Theme.Muted;
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        int h = Height;
        foreach (var (zone, glyph, rect) in new[] { (-1, "", new Rectangle(0, 0, h, h)), (1, "", new Rectangle(Width - h, 0, h, h)) })
        {
            if (_hoverZone == zone && Enabled)
            {
                using var hb = new SolidBrush(Theme.SurfaceHover);
                var hr = new RectangleF(rect.X + 4, rect.Y + 4, rect.Width - 8, rect.Height - 8);
                using var hp = Theme.Round(hr, 6);
                g.FillPath(hb, hp);
            }
            TextRenderer.DrawText(g, glyph, Theme.Icon(8.5f), rect, _hoverZone == zone ? Theme.Accent2 : Theme.Muted, flags);
        }
        TextRenderer.DrawText(g, $"{_value}{Suffix}", Font, new Rectangle(h, 0, Width - h * 2, h), color, flags);
    }
}

/// <summary>Yumaloq, qorong'i TextBox o'rami.</summary>
internal sealed class InputField : Panel
{
    public TextBox Box { get; }

    public InputField()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.IBeam;
        Box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Surface2,
            ForeColor = Theme.Text,
            Font = Theme.UI(10.5f),
        };
        Box.GotFocus += (_, _) => Invalidate();
        Box.LostFocus += (_, _) => Invalidate();
        Box.EnabledChanged += (_, _) => Invalidate();
        Controls.Add(Box);
        Height = 42; // Box yaratilgandan keyin: o'lcham o'zgarishi OnLayout'ni chaqiradi
    }

    // Base Control konstruktori Box yaratilishidan oldin Text/OnLayout'ni chaqirishi mumkin
    [AllowNull]
    public override string Text { get => Box?.Text ?? ""; set { if (Box != null) Box.Text = value ?? ""; } }

    protected override void OnClick(EventArgs e) { Box.Focus(); base.OnClick(e); }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        Box?.SetBounds(14, (Height - Box.Height) / 2, Width - 28, Box.Height);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.HighQuality(e.Graphics);
        using var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 10);
        using var br = new SolidBrush(Theme.Surface2);
        e.Graphics.FillPath(br, path);
        var stroke = Box.Focused ? Theme.Accent : Theme.Border;
        using var pen = new Pen(stroke, Box.Focused ? 1.6f : 1f);
        e.Graphics.DrawPath(pen, path);
        Box.BackColor = Theme.Surface2;
        Box.ForeColor = Box.Enabled ? Theme.Text : Theme.Muted;
    }
}

internal sealed class NavButton : PaintedControl
{
    private bool _hover, _selected;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public string Glyph { get; set; } = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public int Badge { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected { get => _selected; set { _selected = value; Invalidate(); } }

    public NavButton() { Size = new Size(196, 44); Cursor = Cursors.Hand; Font = Theme.UI(10.5f, FontStyle.Bold); }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.HighQuality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        if (_selected || _hover)
        {
            using var path = Theme.Round(r, 10);
            using var br = new SolidBrush(_selected ? Theme.Surface2 : Color.FromArgb(120, Theme.Surface2));
            g.FillPath(br, path);
        }
        if (_selected)
        {
            var bar = new RectangleF(0, 10, 4, Height - 20);
            using var bp = Theme.Round(bar, 2);
            using var bb = new LinearGradientBrush(bar, Theme.Accent, Theme.Accent2, 90f);
            g.FillPath(bb, bp);
        }
        var color = _selected ? Theme.Text : Theme.Muted;
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        TextRenderer.DrawText(g, Glyph, Theme.Icon(12f), new Rectangle(18, 1, 24, Height), _selected ? Theme.Accent2 : color, flags);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(50, 0, Width - 60, Height), color, flags);

        if (Badge > 0)
        {
            string s = Badge > 99 ? "99+" : Badge.ToString();
            var size = TextRenderer.MeasureText(s, Theme.UI(8f, FontStyle.Bold));
            var br = new RectangleF(Width - 16 - Math.Max(22, size.Width + 10), (Height - 22) / 2f, Math.Max(22, size.Width + 10), 22);
            using var bp = Theme.Round(br, 11);
            using var bb = new LinearGradientBrush(br, Theme.Pink, Theme.Accent, 0f);
            g.FillPath(bb, bp);
            TextRenderer.DrawText(g, s, Theme.UI(8f, FontStyle.Bold), Rectangle.Round(br), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}

/// <summary>Holat ko'rsatkichi: rangli nuqta + matn, yumaloq "pill".</summary>
internal sealed class StatusPill : PaintedControl
{
    private Color _dot = Theme.Muted;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public bool OnGradient { get; set; }

    public StatusPill() { Size = new Size(170, 30); Font = Theme.UI(9f, FontStyle.Bold); }

    public void Set(string text, Color dot) { Text = text; _dot = dot; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.HighQuality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.Round(r, r.Height / 2);
        using var br = new SolidBrush(OnGradient ? Color.FromArgb(60, 0, 0, 0) : Color.FromArgb(40, _dot));
        g.FillPath(br, path);
        float d = 9;
        using (var glow = new SolidBrush(Color.FromArgb(70, _dot))) g.FillEllipse(glow, 10, (Height - d - 6) / 2f, d + 6, d + 6);
        using (var dot = new SolidBrush(_dot)) g.FillEllipse(dot, 13, (Height - d) / 2f, d, d);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(32, 0, Width - 40, Height), OnGradient ? Color.White : Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }
}

/// <summary>Gradientli "hero" banner — hisob ma'lumotlari uchun.</summary>
internal sealed class HeroBanner : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public string Initials { get; set; } = "?";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public long Seed { get; set; }

    public HeroBanner()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.HighQuality(g);
        var r = new RectangleF(0, 0, Width - 1, Height - 1);
        using var path = Theme.Round(r, 18);
        using (var br = new LinearGradientBrush(r, Theme.Accent, Theme.Accent2, 15f)) g.FillPath(br, path);
        g.SetClip(path);
        using (var c1 = new SolidBrush(Color.FromArgb(28, Color.White))) g.FillEllipse(c1, Width - 210, -90, 260, 260);
        using (var c2 = new SolidBrush(Color.FromArgb(18, Color.White))) g.FillEllipse(c2, Width - 330, 40, 180, 180);
        using (var c3 = new SolidBrush(Color.FromArgb(22, Theme.Pink))) g.FillEllipse(c3, -60, Height - 70, 200, 140);
        g.ResetClip();

        var av = new RectangleF(26, (Height - 72) / 2f, 72, 72);
        using (var ring = new SolidBrush(Color.FromArgb(70, Color.White))) g.FillEllipse(ring, RectangleF.Inflate(av, 4, 4));
        Theme.DrawAvatar(g, av, Initials, Seed, 20f);
        base.OnPaint(e);
    }
}

internal sealed class StatTile : PaintedControl
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public string Glyph { get; set; } = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public string Caption { get; set; } = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Color AccentA { get; set; } = Theme.Accent;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Color AccentB { get; set; } = Theme.Accent2;

    public StatTile() => Size = new Size(210, 88);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.HighQuality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.Round(r, 16);
        using (var br = new SolidBrush(Theme.Surface)) g.FillPath(br, path);
        using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, path);

        var ic = new RectangleF(18, (Height - 44) / 2f, 44, 44);
        using (var ip = Theme.Round(ic, 12))
        using (var ib = new LinearGradientBrush(ic, Color.FromArgb(70, AccentA), Color.FromArgb(70, AccentB), 45f))
            g.FillPath(ib, ip);
        TextRenderer.DrawText(g, Glyph, Theme.Icon(14f), Rectangle.Round(ic), AccentB == Theme.Accent2 ? Theme.Accent2 : Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        TextRenderer.DrawText(g, Text, Theme.UI(18f, FontStyle.Bold), new Rectangle(76, 14, Width - 86, 34), Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Caption, Theme.UI(9f), new Rectangle(77, 48, Width - 86, 22), Theme.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }
}

internal static class Ui
{
    public static Label Label(string text, float size, Color color, FontStyle style = FontStyle.Regular, int maxWidth = 0) => new()
    {
        Text = text,
        Font = Theme.UI(size, style),
        ForeColor = color,
        BackColor = Color.Transparent,
        AutoSize = true,
        MaximumSize = maxWidth > 0 ? new Size(maxWidth, 0) : Size.Empty,
    };

    public static T At<T>(this T c, int x, int y, int w = 0, int h = 0) where T : Control
    {
        c.Location = new Point(x, y);
        if (w > 0) c.Width = w;
        if (h > 0) c.Height = h;
        return c;
    }
}
