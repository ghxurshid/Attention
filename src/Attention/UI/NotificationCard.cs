using System.Drawing.Drawing2D;
using System.Media;
using Attention.Core;

namespace Attention.UI;

/// <summary>
/// Ekranning o'ng pastki burchagida chiqadigan, fokusni o'g'irlamaydigan, doim ustda turadigan karta.
/// Chap tugma — xabarni Telegram'da ochadi, o'ng tugma yoki ✕ — yopadi. Sichqoncha ustida turganda taymer to'xtaydi.
/// </summary>
internal sealed class NotificationCard : Form
{
    private const int WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, CS_DROPSHADOW = 0x20000;
    private const double MaxOpacity = 0.97;

    private readonly AttentionEvent _ev;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private readonly double _totalMs;
    private readonly float _s;
    private double _remainingMs;
    private Point _target;
    private bool _closing, _hover, _hoverClose;
    private DateTime _last;

    public event EventHandler? Activated2;

    public NotificationCard(AttentionEvent ev, int seconds)
    {
        _ev = ev;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Theme.Surface;
        DoubleBuffered = true;
        Opacity = 0;
        Cursor = Cursors.Hand;
        _s = DeviceDpi / 96f;
        Size = new Size(S(396), S(118));
        _totalMs = _remainingMs = seconds * 1000.0;
        _timer.Tick += OnTick;
    }

    private int S(float v) => (int)Math.Round(v * _s);

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            cp.ClassStyle |= CS_DROPSHADOW;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.RoundCorners(this);
    }

    public void ShowAt(Point target)
    {
        _target = target;
        Location = new Point(target.X + S(60), target.Y);
        Show();
        _last = DateTime.UtcNow;
        _timer.Start();
    }

    public void MoveTo(Point target)
    {
        _target = target;
        _timer.Start();
    }

    public void BeginClose()
    {
        if (_closing) return;
        _closing = true;
        _target = new Point(_target.X + S(40), _target.Y);
        _timer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        double dt = (now - _last).TotalMilliseconds;
        _last = now;

        // Silliq harakat (ease-out)
        var loc = Location;
        int Step(int from, int to) => Math.Abs(to - from) <= 1 ? to : from + (int)Math.Round((to - from) * 0.22);
        var next = new Point(Step(loc.X, _target.X), Step(loc.Y, _target.Y));
        if (next != loc) Location = next;

        if (_closing)
        {
            Opacity = Math.Max(0, Opacity - 0.09);
            if (Opacity <= 0.02) { _timer.Stop(); Close(); }
            return;
        }
        if (Opacity < MaxOpacity) Opacity = Math.Min(MaxOpacity, Opacity + 0.08);

        if (_totalMs > 0 && !_hover)
        {
            _remainingMs -= dt;
            Invalidate(new Rectangle(0, Height - S(4), Width, S(4)));
            if (_remainingMs <= 0) { BeginClose(); return; }
        }

        bool settled = next == _target && Opacity >= MaxOpacity;
        if (settled && (_totalMs <= 0 || _hover)) _timer.Stop();
    }

    private Rectangle CloseRect => new(Width - S(36), S(12), S(24), S(24));

    protected override void OnMouseMove(MouseEventArgs e)
    {
        bool hc = CloseRect.Contains(e.Location);
        if (!_hover || hc != _hoverClose) { _hover = true; _hoverClose = hc; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = _hoverClose = false;
        _last = DateTime.UtcNow;
        _timer.Start();
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && !CloseRect.Contains(e.Location)) Activated2?.Invoke(this, EventArgs.Empty);
        if (e.Button is MouseButtons.Left or MouseButtons.Right or MouseButtons.Middle) BeginClose();
        base.OnMouseUp(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Dispose();
        base.OnFormClosed(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.HighQuality(g);
        var (ca, cb) = Theme.KindColors(_ev.Kind);
        var full = new Rectangle(0, 0, Width, Height);

        g.Clear(Theme.Surface);
        using (var glow = new LinearGradientBrush(full, Color.FromArgb(38, ca), Color.FromArgb(0, ca), 0f))
            g.FillRectangle(glow, full);
        using (var bar = new LinearGradientBrush(new Rectangle(0, 0, S(4), Height), ca, cb, 90f))
            g.FillRectangle(bar, 0, 0, S(4), Height);

        // Avatar
        var av = new RectangleF(S(20), S(22), S(48), S(48));
        Theme.DrawAvatar(g, av, Theme.Initials(_ev.IsPrivate ? _ev.Sender : _ev.ChatTitle), _ev.ChatId, 13f);
        // Avatar burchagida tur belgisi
        var mini = new RectangleF(av.Right - S(18), av.Bottom - S(18), S(20), S(20));
        using (var ring = new SolidBrush(Theme.Surface)) g.FillEllipse(ring, RectangleF.Inflate(mini, S(2), S(2)));
        using (var mb = new LinearGradientBrush(mini, ca, cb, 45f)) g.FillEllipse(mb, mini);
        TextRenderer.DrawText(g, _ev.Kind == AttentionKind.Mention ? "@" : "",
            _ev.Kind == AttentionKind.Mention ? Theme.UI(8f, FontStyle.Bold) : Theme.Icon(7f),
            Rectangle.Round(mini), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        int left = S(84), right = Width - S(16);
        const TextFormatFlags one = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter;

        // Badge
        var badgeFont = Theme.UI(7.5f, FontStyle.Bold);
        string badge = _ev.Kind == AttentionKind.Mention ? "MENTION" : "REPLY";
        var bs = TextRenderer.MeasureText(badge, badgeFont);
        var br = new RectangleF(left, S(16), bs.Width + S(14), S(20));
        using (var bp = Theme.Round(br, br.Height / 2))
        using (var bb = new SolidBrush(Color.FromArgb(50, ca)))
            g.FillPath(bb, bp);
        TextRenderer.DrawText(g, badge, badgeFont, Rectangle.Round(br), Theme.Blend(ca, Color.White, 0.45f),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // Vaqt
        string time = (DateTime.Now - _ev.Date).TotalMinutes < 1 ? "hozir" : _ev.Date.ToString("HH:mm");
        TextRenderer.DrawText(g, time, Theme.UI(8.5f), new Rectangle((int)br.Right + S(8), S(16), S(120), S(20)), Theme.Muted, one);

        // Yopish tugmasi
        var cr = CloseRect;
        if (_hoverClose)
            using (var hb = new SolidBrush(Theme.SurfaceHover)) g.FillEllipse(hb, cr);
        if (_hover)
            TextRenderer.DrawText(g, "", Theme.Icon(8f), cr, _hoverClose ? Theme.Text : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // Sarlavha va matn
        string title = _ev.IsPrivate ? _ev.Sender : _ev.ChatTitle;
        TextRenderer.DrawText(g, title, Theme.UI(10.5f, FontStyle.Bold), new Rectangle(left, S(40), right - left, S(22)), Theme.Text, one);
        string body = _ev.IsPrivate || _ev.Sender == _ev.ChatTitle ? _ev.Text : $"{_ev.Sender}: {_ev.Text}";
        TextRenderer.DrawText(g, body, Theme.UI(9.5f), new Rectangle(left, S(64), right - left, S(40)), Theme.TextSoft,
            TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl);

        // Taymer
        if (_totalMs > 0)
        {
            float w = (float)(Width * Math.Clamp(_remainingMs / _totalMs, 0, 1));
            if (w > 1)
                using (var pb = new LinearGradientBrush(new RectangleF(0, 0, Width, S(3)), ca, cb, 0f))
                    g.FillRectangle(pb, 0, Height - S(3), w, S(3));
        }
        else
        {
            using var pin = new SolidBrush(Color.FromArgb(90, ca));
            g.FillRectangle(pin, 0, Height - S(2), Width, S(2));
        }

        if (_hover)
        {
            using var pen = new Pen(Color.FromArgb(160, ca), 1.2f);
            using var path = Theme.Round(new RectangleF(0.6f, 0.6f, Width - 1.8f, Height - 1.8f), S(8));
            g.DrawPath(pen, path);
        }
    }
}

/// <summary>Kartalarni pastdan yuqoriga taxlaydi, limitdan oshganlarini navbatga qo'yadi.</summary>
internal sealed class NotificationManager
{
    private readonly AppSettings _settings;
    private readonly List<NotificationCard> _cards = new();
    private readonly Queue<AttentionEvent> _pending = new();
    private readonly Action<AttentionEvent> _onOpen;
    private SoundPlayer? _player;
    private DateTime _lastSound;

    public NotificationManager(AppSettings settings, Action<AttentionEvent> onOpen)
    {
        _settings = settings;
        _onOpen = onOpen;
    }

    public void Show(AttentionEvent ev)
    {
        PlaySound();
        if (_cards.Count >= _settings.MaxCards) { _pending.Enqueue(ev); return; }
        Open(ev);
    }

    public void CloseAll()
    {
        _pending.Clear();
        foreach (var c in _cards.ToArray()) c.BeginClose();
    }

    private void Open(AttentionEvent ev)
    {
        var card = new NotificationCard(ev, _settings.ForceMode ? 0 : _settings.CardSeconds);
        card.Activated2 += (_, _) => _onOpen(ev);
        card.FormClosed += (_, _) =>
        {
            _cards.Remove(card);
            card.Dispose();
            if (_pending.Count > 0 && _cards.Count < _settings.MaxCards) Open(_pending.Dequeue());
            else Relayout(null);
        };
        _cards.Insert(0, card);
        Relayout(card);
    }

    private void Relayout(NotificationCard? fresh)
    {
        var area = Screen.PrimaryScreen?.WorkingArea ?? Screen.GetWorkingArea(Point.Empty);
        int margin = 14, gap = 10, y = area.Bottom - margin;
        foreach (var c in _cards)
        {
            y -= c.Height;
            var p = new Point(area.Right - margin - c.Width, y);
            if (c == fresh) c.ShowAt(p); else c.MoveTo(p);
            y -= gap;
        }
    }

    private void PlaySound()
    {
        if (!_settings.PlaySound || (DateTime.UtcNow - _lastSound).TotalMilliseconds < 800) return;
        _lastSound = DateTime.UtcNow;
        try
        {
            if (_player == null)
            {
                var media = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");
                var file = new[] { "Windows Notify Messaging.wav", "Windows Notify System Generic.wav", "notify.wav" }
                    .Select(f => Path.Combine(media, f)).FirstOrDefault(File.Exists);
                if (file == null) { SystemSounds.Asterisk.Play(); return; }
                _player = new SoundPlayer(file);
                _player.Load();
            }
            _player.Play();
        }
        catch (Exception ex) { AppLog.Error(ex, "Sound"); }
    }
}
