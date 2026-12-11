using System.Diagnostics;
using System.Net.NetworkInformation;
using Attention.Core;
using Attention.UI;
using Microsoft.Win32;

namespace Attention;

/// <summary>Ilovaning markazi: tray ikonka, Telegram servisi, bildirishnomalar va oynalarni bog'laydi.</summary>
internal sealed class TrayContext : ApplicationContext
{
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _statusItem, _pauseItem;
    private readonly NotificationManager _notifier;
    private readonly SynchronizationContext _ui;
    private readonly RegisteredWaitHandle _showWait;
    private readonly Control _marshal;
    private MainForm? _main;
    private Icon? _icon;

    public AppSettings Settings { get; }
    public HistoryStore History { get; }
    public TelegramService Telegram { get; }
    public int Unread { get; private set; }

    public event Action? SettingsChanged;

    public TrayContext(EventWaitHandle showEvent, bool startMinimized)
    {
        _marshal = new Control();
        _marshal.CreateControl(); // WindowsFormsSynchronizationContext o'rnatiladi
        _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

        Settings = AppSettings.Load();
        History = HistoryStore.Load();
        StartupManager.Sync(Settings.StartWithWindows);

        _notifier = new NotificationManager(Settings, OpenEvent);
        Telegram = new TelegramService(Settings, what => Task.FromResult(InputDialog.Ask(EnsureMain(), what)));
        Telegram.StateChanged += OnStateChanged;
        Telegram.AttentionReceived += OnAttention;

        var menu = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), ShowImageMargin = false, Font = Theme.UI(9.5f) };
        _statusItem = new ToolStripMenuItem("Attention") { Enabled = false };
        _pauseItem = new ToolStripMenuItem("Bezovta qilmaslik") { CheckOnClick = true, Checked = Settings.Paused };
        _pauseItem.CheckedChanged += (_, _) => { Settings.Paused = _pauseItem.Checked; ApplySettings(); };
        menu.Items.AddRange(
        [
            _statusItem,
            new ToolStripSeparator(),
            new ToolStripMenuItem("Oynani ochish", null, (_, _) => ShowMain()) { Font = Theme.UI(9.5f, FontStyle.Bold) },
            new ToolStripMenuItem("Tarix", null, (_, _) => ShowMain(history: true)),
            _pauseItem,
            new ToolStripMenuItem("Test bildirishnoma", null, (_, _) => ShowTestNotification()),
            new ToolStripMenuItem("Kartalarni yopish", null, (_, _) => _notifier.CloseAll()),
            new ToolStripMenuItem("Qayta ulanish", null, async (_, _) => await Telegram.StartAsync(true)),
            new ToolStripSeparator(),
            new ToolStripMenuItem("Chiqish", null, (_, _) => ExitThread()),
        ]);

        _tray = new NotifyIcon { ContextMenuStrip = menu, Visible = true };
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowMain(Unread > 0); };
        UpdateTray();

        // Ikkinchi nusxa ishga tushirilsa — mavjud oynani ko'rsatamiz
        _showWait = ThreadPool.RegisterWaitForSingleObject(showEvent, (_, _) => _ui.Post(_ => ShowMain(), null), null, Timeout.Infinite, false);

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        NetworkChange.NetworkAvailabilityChanged += OnNetworkChanged;

        bool canAutoConnect = Settings.IsConfigured && File.Exists(AppPaths.Session);
        if (canAutoConnect) _ = Telegram.StartAsync(interactive: false);
        if (!startMinimized || !canAutoConnect) ShowMain();
    }

    // ---------------------------------------------------------------- ochiq API (MainForm uchun)

    public void ApplySettings()
    {
        Settings.Save();
        StartupManager.Sync(Settings.StartWithWindows);
        if (_pauseItem.Checked != Settings.Paused) _pauseItem.Checked = Settings.Paused;
        UpdateTray();
        SettingsChanged?.Invoke();
    }

    public void ResetUnread()
    {
        if (Unread == 0) return;
        Unread = 0;
        UpdateTray();
        _main?.RefreshBadge();
    }

    public void ShowTestNotification()
    {
        var name = Telegram.Account?.Name ?? "Siz";
        var ev = new AttentionEvent
        {
            Kind = Random.Shared.Next(2) == 0 ? AttentionKind.Mention : AttentionKind.Reply,
            ChatId = Random.Shared.Next(),
            ChatTitle = "Attention · Test guruh",
            Sender = "Test bot",
            Text = $"Salom, {name}! Bu sinov bildirishnomasi — karta shunday ko'rinadi. Bosing yoki yoping.",
            Date = DateTime.Now,
        };
        _notifier.Show(ev);
    }

    public void OpenEvent(AttentionEvent ev)
    {
        if (ev.Link != null)
        {
            try { Process.Start(new ProcessStartInfo(ev.Link) { UseShellExecute = true }); return; }
            catch (Exception ex) { AppLog.Error(ex, "Open link"); }
        }
        ShowMain(history: true);
    }

    // ---------------------------------------------------------------- hodisalar

    private void OnAttention(AttentionEvent ev)
    {
        History.Add(ev);
        if (Settings.Paused) return;
        Unread++;
        UpdateTray();
        _main?.RefreshBadge();
        _notifier.Show(ev);
    }

    private void OnStateChanged()
    {
        UpdateTray();
        if (Telegram.State == ConnectionState.NeedsLogin && _main is not { Visible: true })
            _tray.ShowBalloonTip(5000, "Attention", "Telegram'ga qayta kirish talab qilinadi. Bosib oching.", ToolTipIcon.Warning);
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
            _ui.Post(_ => Telegram.Reconnect(), null);
    }

    private void OnNetworkChanged(object? sender, NetworkAvailabilityEventArgs e)
    {
        if (e.IsAvailable)
            _ui.Post(_ => { if (Telegram.State == ConnectionState.Error) Telegram.Reconnect(); }, null);
    }

    // ---------------------------------------------------------------- UI yordamchilari

    private void UpdateTray()
    {
        var (color, label) = UI.MainForm.StateVisual(Telegram.State);
        if (Settings.Paused && Telegram.State == ConnectionState.Connected) { color = Theme.Muted; label = "Bezovta qilmaslik"; }
        var old = _icon;
        _icon = AppIcons.Create(Math.Max(16, SystemInformation.SmallIconSize.Width * 2), color, Unread > 0);
        _tray.Icon = _icon;
        old?.Dispose();

        string acc = Telegram.Account is { } a ? $" — {a.Name}" : "";
        string unread = Unread > 0 ? $"\n{Unread} ta yangi bildirishnoma" : "";
        var tip = $"Attention · {label}{acc}{unread}";
        _tray.Text = tip.Length > 127 ? tip[..127] : tip;
        _statusItem.Text = $"●  {label}{acc}";
        _statusItem.ForeColor = color;
    }

    private MainForm EnsureMain()
    {
        if (_main == null || _main.IsDisposed) _main = new MainForm(this);
        return _main;
    }

    private void ShowMain(bool history = false)
    {
        var f = EnsureMain();
        if (!f.Visible) f.Show();
        if (f.WindowState == FormWindowState.Minimized) f.WindowState = FormWindowState.Normal;
        if (history) f.ShowHistory();
        f.Activate();
        f.BringToFront();
    }

    protected override void ExitThreadCore()
    {
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkChanged;
        _showWait.Unregister(null);
        _notifier.CloseAll();
        Telegram.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        _icon?.Dispose();
        if (_main is { IsDisposed: false }) _main.Dispose();
        _marshal.Dispose();
        AppLog.Info("Exit");
        base.ExitThreadCore();
    }
}
