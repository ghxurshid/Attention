using System.Diagnostics;
using Attention.Core;

namespace Attention.UI;

/// <summary>Tray ikonkasidan ochiladigan asosiy oyna: hisob, sozlamalar, tarix.</summary>
internal sealed class MainForm : Form
{
    private const int ContentW = 664;

    private readonly TrayContext _app;
    private readonly Dictionary<NavButton, Control> _pages = new();
    private readonly NavButton _navHistory;
    private readonly StatusPill _sideStatus;

    // Hisob
    private HeroBanner _hero = null!;
    private Label _heroName = null!, _heroSub = null!;
    private StatusPill _heroPill = null!;
    private StatTile _statMention = null!, _statReply = null!, _statTotal = null!;
    private InputField _apiId = null!, _apiHash = null!, _phone = null!;
    private FancyButton _connectBtn = null!, _logoutBtn = null!;
    private Label _formError = null!;

    // Sozlamalar
    private ToggleSwitch _tStartup = null!, _tSound = null!, _tForce = null!, _tPause = null!, _tMention = null!, _tReply = null!;
    private Stepper _sSeconds = null!, _sMax = null!;

    // Tarix
    private ListBox _list = null!;
    private Label _historyCount = null!, _historyEmpty = null!;

    public MainForm(TrayContext app)
    {
        _app = app;
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Attention — Telegram e'tibor markazi";
        Icon = AppIcons.App;
        ClientSize = new Size(940, 640);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.UI(9.5f);
        DoubleBuffered = true;

        var content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(28, 24, 28, 24), BackColor = Theme.Bg };
        var sidebar = new SidebarPanel { Size = new Size(220, 640), Dock = DockStyle.Left };

        var logo = new PictureBox { Image = AppIcons.RenderLogo(44), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent }.At(20, 24, 44, 44);
        sidebar.Controls.Add(logo);
        sidebar.Controls.Add(Ui.Label("Attention", 15f, Theme.Text, FontStyle.Bold).At(72, 22));
        sidebar.Controls.Add(Ui.Label("Telegram e'tibor markazi", 8.5f, Theme.Muted).At(74, 50));

        var navAccount = new NavButton { Text = "Hisob", Glyph = "" }.At(12, 104);
        var navSettings = new NavButton { Text = "Sozlamalar", Glyph = "" }.At(12, 152);
        _navHistory = new NavButton { Text = "Tarix", Glyph = "" }.At(12, 200);
        sidebar.Controls.AddRange([navAccount, navSettings, _navHistory]);

        _sideStatus = new StatusPill { Anchor = AnchorStyles.Left | AnchorStyles.Bottom }.At(20, 640 - 86, 180, 30);
        var ver = Ui.Label($"v{Application.ProductVersion.Split('+')[0]}", 8f, Theme.Muted).At(22, 640 - 44);
        ver.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        sidebar.Controls.AddRange([_sideStatus, ver]);

        var accountPage = BuildAccountPage();
        var settingsPage = BuildSettingsPage();
        var historyPage = BuildHistoryPage();
        _pages[navAccount] = accountPage;
        _pages[navSettings] = settingsPage;
        _pages[_navHistory] = historyPage;
        foreach (var (nav, page) in _pages)
        {
            page.Visible = false;
            content.Controls.Add(page);
            nav.Click += (_, _) => Navigate(nav);
        }

        Controls.Add(content);
        Controls.Add(sidebar);
        ResumeLayout(false);
        PerformLayout();

        Navigate(navAccount);
        _app.Telegram.StateChanged += RefreshState;
        _app.History.Changed += RefreshHistory;
        _app.SettingsChanged += RefreshSettings;
        RefreshState();
        RefreshSettings();
        RefreshHistory();
    }

    public void ShowHistory() => Navigate(_navHistory);

    private void Navigate(NavButton nav)
    {
        foreach (var (n, p) in _pages)
        {
            n.Selected = n == nav;
            p.Visible = n == nav;
        }
        if (nav == _navHistory) _app.ResetUnread();
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkChrome(this); }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Oyna yopilganda ilova tray'da ishlashda davom etadi
        if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; }
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _app.Telegram.StateChanged -= RefreshState;
        _app.History.Changed -= RefreshHistory;
        _app.SettingsChanged -= RefreshSettings;
        base.OnFormClosed(e);
    }

    // ================================================================ Hisob sahifasi

    private Control BuildAccountPage()
    {
        var page = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };

        _hero = new HeroBanner().At(0, 0, ContentW, 128);
        _heroName = Ui.Label("Hisobga kirilmagan", 17f, Color.White, FontStyle.Bold).At(118, 30);
        _heroSub = Ui.Label("", 9.5f, Color.FromArgb(225, 230, 255)).At(121, 70);
        _heroPill = new StatusPill { OnGradient = true }.At(ContentW - 24 - 200, 22, 200, 30);
        _hero.Controls.AddRange([_heroName, _heroSub, _heroPill]);

        int tw = (ContentW - 24) / 3;
        _statMention = new StatTile { Glyph = "", Caption = "Bugungi mention'lar", AccentA = Theme.Accent, AccentB = Theme.Pink }.At(0, 144, tw, 88);
        _statReply = new StatTile { Glyph = "", Caption = "Bugungi reply'lar", AccentA = Theme.Accent2, AccentB = Theme.Accent2 }.At(tw + 12, 144, tw, 88);
        _statTotal = new StatTile { Glyph = "", Caption = "Tarixda jami", AccentA = Theme.Success, AccentB = Theme.Accent2 }.At((tw + 12) * 2, 144, tw, 88);

        var card = new RoundPanel().At(0, 248, ContentW, 320);
        card.Controls.Add(Ui.Label("Ulanish sozlamalari", 12f, Theme.Text, FontStyle.Bold).At(22, 18));
        card.Controls.Add(Ui.Label("API ID va API Hash'ni my.telegram.org → API development tools bo'limidan oling. " +
                                   "Ular kompyuteringizda Windows DPAPI bilan shifrlangan holda saqlanadi.", 9f, Theme.Muted, maxWidth: 620).At(23, 46));

        card.Controls.Add(Ui.Label("API ID", 9f, Theme.TextSoft, FontStyle.Bold).At(22, 94));
        _apiId = new InputField().At(22, 116, 190, 42);
        _apiId.Box.PlaceholderText = "1234567";
        _apiId.Box.KeyPress += (_, e) => { if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) e.Handled = true; };

        card.Controls.Add(Ui.Label("API Hash", 9f, Theme.TextSoft, FontStyle.Bold).At(226, 94));
        _apiHash = new InputField().At(226, 116, ContentW - 226 - 22, 42);
        _apiHash.Box.UseSystemPasswordChar = true;
        _apiHash.Box.PlaceholderText = "0123456789abcdef0123456789abcdef";

        card.Controls.Add(Ui.Label("Telefon raqam", 9f, Theme.TextSoft, FontStyle.Bold).At(22, 170));
        _phone = new InputField().At(22, 192, 260, 42);
        _phone.Box.PlaceholderText = "+998 90 123 45 67";

        var link = new LinkLabel
        {
            Text = "my.telegram.org ni ochish  ↗",
            Font = Theme.UI(9.5f, FontStyle.Bold),
            LinkColor = Theme.Accent2,
            ActiveLinkColor = Theme.Text,
            LinkBehavior = LinkBehavior.HoverUnderline,
            BackColor = Color.Transparent,
            AutoSize = true,
        }.At(300, 204);
        link.LinkClicked += (_, _) => OpenUrl("https://my.telegram.org/apps");

        _connectBtn = new FancyButton { Text = "Ulanish", Glyph = "" }.At(22, 254, 180, 44);
        _logoutBtn = new FancyButton { Text = "Chiqish", Glyph = "", Style = FancyStyle.Danger }.At(214, 254, 150, 44);
        _formError = Ui.Label("", 9f, Theme.Danger, maxWidth: 270).At(378, 260);
        _connectBtn.Click += async (_, _) => await ConnectClicked();
        _logoutBtn.Click += async (_, _) => await LogoutClicked();

        card.Controls.AddRange([_apiId, _apiHash, _phone, link, _connectBtn, _logoutBtn, _formError]);
        page.Controls.AddRange([_hero, _statMention, _statReply, _statTotal, card]);
        return page;
    }

    private async Task ConnectClicked()
    {
        _formError.Text = "";
        if (!int.TryParse(_apiId.Text.Trim(), out var id) || id <= 0) { _formError.Text = "API ID raqam bo'lishi kerak"; _apiId.Box.Focus(); return; }
        if (_apiHash.Text.Trim().Length < 16) { _formError.Text = "API Hash noto'g'ri ko'rinadi"; _apiHash.Box.Focus(); return; }
        var phone = new string(_phone.Text.Where(c => char.IsDigit(c) || c == '+').ToArray());
        if (phone.Length < 7) { _formError.Text = "Telefon raqamni kiriting"; _phone.Box.Focus(); return; }

        var s = _app.Settings;
        bool credsChanged = s.ApiId != id || s.ApiHash != _apiHash.Text.Trim() || s.Phone != phone;
        if (credsChanged && File.Exists(AppPaths.Session))
        {
            // Boshqa akkaunt/kalitlar bilan eski sessiya ishlamaydi
            AppPaths.TryDelete(AppPaths.Session);
            AppPaths.TryDelete(AppPaths.UpdatesState);
        }
        s.ApiId = id;
        s.ApiHash = _apiHash.Text.Trim();
        s.Phone = phone;
        s.Save();
        await _app.Telegram.StartAsync(interactive: true);
    }

    private async Task LogoutClicked()
    {
        var r = MessageBox.Show(this, "Telegram sessiyasi yopiladi va bu kompyuterdan o'chiriladi. Davom etasizmi?",
            "Hisobdan chiqish", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (r == DialogResult.Yes) await _app.Telegram.LogoutAsync();
    }

    private void RefreshState()
    {
        if (IsDisposed) return;
        var tg = _app.Telegram;
        var (color, label) = StateVisual(tg.State);
        _heroPill.Set(label, color);
        _sideStatus.Set(label, color);
        _formError.Text = tg.State is ConnectionState.Error or ConnectionState.NeedsLogin ? tg.StatusText : "";
        _formError.ForeColor = tg.State == ConnectionState.Error ? Theme.Danger : Theme.Warning;

        if (tg.Account is { } acc)
        {
            _heroName.Text = acc.Name;
            _heroSub.Text = string.Join("  ·  ", new[] { acc.Username is null ? null : "@" + acc.Username, acc.Phone }.Where(x => x != null));
            _hero.Initials = Theme.Initials(acc.Name);
            _hero.Seed = acc.Id;
        }
        else
        {
            _heroName.Text = "Hisobga kirilmagan";
            _heroSub.Text = tg.StatusText;
            _hero.Initials = "@";
            _hero.Seed = 1;
        }
        _hero.Invalidate();

        bool busy = tg.State == ConnectionState.Connecting;
        bool connected = tg.State == ConnectionState.Connected;
        _connectBtn.Enabled = !busy;
        _connectBtn.Text = busy ? "Ulanmoqda…" : connected ? "Qayta ulanish" : "Ulanish";
        _logoutBtn.Enabled = !busy && (connected || File.Exists(AppPaths.Session));
        _apiId.Box.Enabled = _apiHash.Box.Enabled = _phone.Box.Enabled = !connected && !busy;

        var s = _app.Settings;
        if (!_apiId.Box.Focused) _apiId.Text = s.ApiId > 0 ? s.ApiId.ToString() : "";
        if (!_apiHash.Box.Focused) _apiHash.Text = s.ApiHash ?? "";
        if (!_phone.Box.Focused) _phone.Text = s.Phone ?? "";
    }

    public static (Color, string) StateVisual(ConnectionState state) => state switch
    {
        ConnectionState.Connected => (Theme.Success, "Faol · kuzatilmoqda"),
        ConnectionState.Connecting => (Theme.Warning, "Ulanmoqda…"),
        ConnectionState.NeedsLogin => (Theme.Warning, "Kirish talab qilinadi"),
        ConnectionState.Error => (Theme.Danger, "Aloqa xatosi"),
        ConnectionState.NotConfigured => (Theme.Muted, "Sozlanmagan"),
        _ => (Theme.Muted, "Ulanmagan"),
    };

    // ================================================================ Sozlamalar sahifasi

    private Control BuildSettingsPage()
    {
        var page = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        page.Controls.Add(Ui.Label("Sozlamalar", 18f, Theme.Text, FontStyle.Bold).At(0, 0));
        page.Controls.Add(Ui.Label("Bildirishnomalar qanday va qachon ko'rinishini boshqaring", 9.5f, Theme.Muted).At(2, 40));

        int cw = (ContentW - 12) / 2;
        var general = SettingsCard("Umumiy", 0, 84, cw);
        _tStartup = AddToggleRow(general, 0, "Windows bilan ishga tushish", "Kompyuter yonganda tray'da avtomatik ishga tushadi");
        _tSound = AddToggleRow(general, 1, "Ovozli signal", "Yangi bildirishnoma kelganda ovoz chiqaradi");
        _tForce = AddToggleRow(general, 2, "Majburiy rejim", "Kartalar siz yopmaguningizcha ekranda qoladi");
        _tPause = AddToggleRow(general, 3, "Bezovta qilmaslik", "Kartalar ko'rsatilmaydi, faqat tarixga yoziladi");

        var notify = SettingsCard("Bildirishnomalar", cw + 12, 84, cw);
        _tMention = AddToggleRow(notify, 0, "Mention'lar", "Sizni @username yoki ism orqali belgilashsa");
        _tReply = AddToggleRow(notify, 1, "Reply'lar", "Sizning xabaringizga javob yozishsa");
        _sSeconds = AddStepperRow(notify, 2, "Ko'rinish vaqti", "Karta avtomatik yopilishi", 3, 120, " s");
        _sMax = AddStepperRow(notify, 3, "Kartalar soni", "Bir vaqtda ekrandagi maksimum", 1, 8, "");
        page.Controls.AddRange([general, notify]);

        foreach (var t in new[] { _tStartup, _tSound, _tForce, _tPause, _tMention, _tReply }) t.CheckedChanged += (_, _) => SaveSettings();
        _sSeconds.ValueChanged += (_, _) => SaveSettings();
        _sMax.ValueChanged += (_, _) => SaveSettings();

        var tools = new RoundPanel().At(0, 408, ContentW, 150);
        tools.Controls.Add(Ui.Label("Asboblar", 12f, Theme.Text, FontStyle.Bold).At(22, 18));
        tools.Controls.Add(Ui.Label("Kartaning ko'rinishini sinab ko'ring yoki diagnostika uchun log fayllarini oching.", 9f, Theme.Muted, maxWidth: 620).At(23, 46));
        var test = new FancyButton { Text = "Test bildirishnoma", Glyph = "" }.At(22, 84, 200, 44);
        var logs = new FancyButton { Text = "Loglar", Glyph = "", Style = FancyStyle.Secondary }.At(234, 84, 130, 44);
        var data = new FancyButton { Text = "Ma'lumotlar papkasi", Glyph = "", Style = FancyStyle.Secondary }.At(376, 84, 200, 44);
        test.Click += (_, _) => _app.ShowTestNotification();
        logs.Click += (_, _) => OpenUrl(AppPaths.Logs);
        data.Click += (_, _) => OpenUrl(AppPaths.Root);
        tools.Controls.AddRange([test, logs, data]);
        page.Controls.Add(tools);
        return page;
    }

    private static RoundPanel SettingsCard(string title, int x, int y, int w)
    {
        var card = new RoundPanel().At(x, y, w, 308);
        card.Controls.Add(Ui.Label(title, 12f, Theme.Text, FontStyle.Bold).At(20, 18));
        return card;
    }

    private static int RowY(int i) => 60 + i * 60;

    private static ToggleSwitch AddToggleRow(RoundPanel card, int i, string title, string desc)
    {
        AddRowLabels(card, i, title, desc, card.Width - 100);
        var t = new ToggleSwitch().At(card.Width - 20 - 46, RowY(i) + 8);
        card.Controls.Add(t);
        return t;
    }

    private static Stepper AddStepperRow(RoundPanel card, int i, string title, string desc, int min, int max, string suffix)
    {
        AddRowLabels(card, i, title, desc, card.Width - 160);
        var s = new Stepper { Minimum = min, Maximum = max, Suffix = suffix }.At(card.Width - 20 - 112, RowY(i) + 5);
        card.Controls.Add(s);
        return s;
    }

    private static void AddRowLabels(RoundPanel card, int i, string title, string desc, int maxW)
    {
        int y = RowY(i);
        if (i > 0) card.Controls.Add(new Panel { BackColor = Theme.Border }.At(20, y - 8, card.Width - 40, 1));
        card.Controls.Add(Ui.Label(title, 10f, Theme.Text, FontStyle.Bold).At(20, y));
        card.Controls.Add(Ui.Label(desc, 8.5f, Theme.Muted, maxWidth: maxW).At(21, y + 21));
    }

    private bool _syncing;

    private void SaveSettings()
    {
        if (_syncing) return;
        var s = _app.Settings;
        s.StartWithWindows = _tStartup.Checked;
        s.PlaySound = _tSound.Checked;
        s.ForceMode = _tForce.Checked;
        s.Paused = _tPause.Checked;
        s.NotifyMentions = _tMention.Checked;
        s.NotifyReplies = _tReply.Checked;
        s.CardSeconds = _sSeconds.Value;
        s.MaxCards = _sMax.Value;
        _sSeconds.Enabled = !s.ForceMode;
        _app.ApplySettings();
    }

    private void RefreshSettings()
    {
        if (IsDisposed) return;
        _syncing = true;
        var s = _app.Settings;
        _tStartup.SetSilently(s.StartWithWindows);
        _tSound.SetSilently(s.PlaySound);
        _tForce.SetSilently(s.ForceMode);
        _tPause.SetSilently(s.Paused);
        _tMention.SetSilently(s.NotifyMentions);
        _tReply.SetSilently(s.NotifyReplies);
        _sSeconds.SetSilently(s.CardSeconds);
        _sMax.SetSilently(s.MaxCards);
        _sSeconds.Enabled = !s.ForceMode;
        _syncing = false;
    }

    // ================================================================ Tarix sahifasi

    private Control BuildHistoryPage()
    {
        var page = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        page.Controls.Add(Ui.Label("Tarix", 18f, Theme.Text, FontStyle.Bold).At(0, 0));
        _historyCount = Ui.Label("", 9.5f, Theme.Muted).At(2, 40);
        var clear = new FancyButton { Text = "Tozalash", Glyph = "", Style = FancyStyle.Secondary }.At(ContentW - 140, 4, 140, 40);
        clear.Click += (_, _) =>
        {
            if (_app.History.Items.Count > 0 &&
                MessageBox.Show(this, "Butun tarix o'chirilsinmi?", "Tarix", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                _app.History.Clear();
        };

        var frame = new RoundPanel { Padding = new Padding(8) }.At(0, 84, ContentW, 508);
        _list = new ListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 70,
            IntegralHeight = false,
        };
        _list.HandleCreated += (_, _) => Theme.DarkScrollbars(_list);
        _list.DrawItem += DrawHistoryItem;
        _list.DoubleClick += (_, _) => { if (_list.SelectedItem is AttentionEvent ev) _app.OpenEvent(ev); };
        _list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter && _list.SelectedItem is AttentionEvent ev) _app.OpenEvent(ev); };
        _list.MouseMove += (_, e) => _list.Cursor = _list.IndexFromPoint(e.Location) >= 0 ? Cursors.Hand : Cursors.Default;

        _historyEmpty = Ui.Label("Hozircha hech narsa yo'q.\nSizni mention qilishsa yoki xabaringizga reply yozishsa, shu yerda ko'rinadi.",
            10f, Theme.Muted);
        _historyEmpty.AutoSize = false;
        _historyEmpty.TextAlign = ContentAlignment.MiddleCenter;
        _historyEmpty.BackColor = Theme.Surface;
        _historyEmpty.Dock = DockStyle.Fill;

        frame.Controls.Add(_historyEmpty);
        frame.Controls.Add(_list);
        page.Controls.AddRange([_historyCount, clear, frame]);
        return page;
    }

    private void DrawHistoryItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || _list.Items[e.Index] is not AttentionEvent ev) return;
        var g = e.Graphics;
        Theme.HighQuality(g);
        var b = e.Bounds;
        using (var bg = new SolidBrush(Theme.Surface)) g.FillRectangle(bg, b);
        bool sel = (e.State & DrawItemState.Selected) != 0;
        var card = new RectangleF(b.X + 2, b.Y + 3, b.Width - 4, b.Height - 6);
        if (sel)
        {
            using var p = Theme.Round(card, 12);
            using var sb = new SolidBrush(Theme.Surface2);
            g.FillPath(sb, p);
        }
        var (ca, cb) = Theme.KindColors(ev.Kind);
        var av = new RectangleF(b.X + 14, b.Y + (b.Height - 42) / 2f, 42, 42);
        Theme.DrawAvatar(g, av, Theme.Initials(ev.IsPrivate ? ev.Sender : ev.ChatTitle), ev.ChatId, 11f);

        const TextFormatFlags one = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter;
        int left = (int)av.Right + 14, right = b.Right - 16;

        string when = ev.Date.Date == DateTime.Today ? ev.Date.ToString("HH:mm") : ev.Date.ToString("dd.MM  HH:mm");
        var whenSize = TextRenderer.MeasureText(when, Theme.UI(8.5f));
        TextRenderer.DrawText(g, when, Theme.UI(8.5f), new Rectangle(right - whenSize.Width, b.Y + 14, whenSize.Width, 20), Theme.Muted, one);

        var badgeFont = Theme.UI(7f, FontStyle.Bold);
        string badge = ev.Kind == AttentionKind.Mention ? "MENTION" : "REPLY";
        var bs = TextRenderer.MeasureText(badge, badgeFont);
        var br = new RectangleF(right - whenSize.Width - bs.Width - 22, b.Y + 14, bs.Width + 12, 18);
        using (var bp = Theme.Round(br, 9))
        using (var bb = new SolidBrush(Color.FromArgb(50, ca)))
            g.FillPath(bb, bp);
        TextRenderer.DrawText(g, badge, badgeFont, Rectangle.Round(br), Theme.Blend(ca, Color.White, 0.45f),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        string title = ev.IsPrivate ? ev.Sender : ev.ChatTitle;
        TextRenderer.DrawText(g, title, Theme.UI(10f, FontStyle.Bold), new Rectangle(left, b.Y + 12, (int)br.X - left - 8, 22), Theme.Text, one);
        string body = ev.IsPrivate || ev.Sender == ev.ChatTitle ? ev.Text : $"{ev.Sender}: {ev.Text}";
        TextRenderer.DrawText(g, body.Replace('\n', ' '), Theme.UI(9f), new Rectangle(left, b.Y + 36, right - left, 22), Theme.TextSoft, one);

        if (e.Index < _list.Items.Count - 1 && !sel)
            using (var pen = new Pen(Color.FromArgb(120, Theme.Border))) g.DrawLine(pen, left, b.Bottom - 1, right, b.Bottom - 1);
    }

    private void RefreshHistory()
    {
        if (IsDisposed) return;
        var items = _app.History.Items;
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var i in items) _list.Items.Add(i);
        _list.EndUpdate();
        _historyEmpty.Visible = items.Count == 0;
        _list.Visible = items.Count > 0;
        _historyCount.Text = items.Count == 0 ? "Bildirishnomalar tarixi" : $"Oxirgi {items.Count} ta bildirishnoma · ochish uchun ikki marta bosing";

        int m = _app.History.CountToday(AttentionKind.Mention), r = _app.History.CountToday(AttentionKind.Reply);
        _statMention.Text = m.ToString();
        _statReply.Text = r.ToString();
        _statTotal.Text = items.Count.ToString();
        _statMention.Invalidate(); _statReply.Invalidate(); _statTotal.Invalidate();
        RefreshBadge();
    }

    public void RefreshBadge()
    {
        _navHistory.Badge = _app.Unread;
        _navHistory.Invalidate();
    }

    private static void OpenUrl(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
        catch (Exception ex) { AppLog.Error(ex, "Open " + target); }
    }

    private sealed class SidebarPanel : Panel
    {
        public SidebarPanel()
        {
            BackColor = Theme.Sidebar;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawLine(pen, Width - 1, 0, Width - 1, Height);
        }
    }
}
