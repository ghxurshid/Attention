using System.Net.Sockets;
using TL;
using WTelegram;
using TMessage = TL.Message;
using TUser = TL.User;

namespace Attention.Core;

public enum ConnectionState { NotConfigured, Disconnected, Connecting, NeedsLogin, Connected, Error }

public sealed record AccountInfo(long Id, string Name, string? Username, string? Phone);

/// <summary>
/// Telegram akkauntiga MTProto sessiya ochadi, barcha update'larni tinglaydi va
/// foydalanuvchi mention qilingan yoki uning xabariga reply qilingan xabarlarni ajratib beradi.
/// Ommaviy metodlar UI thread'dan chaqirilishi kerak; hodisalar UI thread'da ko'tariladi.
/// </summary>
internal sealed class TelegramService : IDisposable
{
    private static readonly int[] RetryDelays = [3, 10, 30, 60, 120, 300];
    private static readonly TimeSpan MaxMessageAge = TimeSpan.FromHours(12);

    private readonly AppSettings _settings;
    private readonly Func<string, Task<string?>> _prompt;
    private readonly SynchronizationContext _ui;
    private IDictionary<long, TUser> _users = new Dictionary<long, TUser>();
    private IDictionary<long, ChatBase> _chats = new Dictionary<long, ChatBase>();
    private readonly object _ownLock = new();
    private readonly HashSet<(long Peer, int Id)> _ownMessages = new();
    private readonly Queue<(long Peer, int Id)> _ownOrder = new();

    private Client? _client;
    private UpdateManager? _manager;
    private int _generation;
    private bool _busy;
    private CancellationTokenSource? _retryCts;

    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;
    public string StatusText { get; private set; } = "Ulanmagan";
    public AccountInfo? Account { get; private set; }

    public event Action? StateChanged;
    public event Action<AttentionEvent>? AttentionReceived;

    public TelegramService(AppSettings settings, Func<string, Task<string?>> prompt)
    {
        _settings = settings;
        _prompt = prompt;
        _ui = SynchronizationContext.Current ?? throw new InvalidOperationException("UI SynchronizationContext kerak");
        Helpers.Log = (level, message) => { if (level >= 3) AppLog.Write("TG" + level, message); };
        if (!settings.IsConfigured) State = ConnectionState.NotConfigured;
    }

    public bool IsBusy => _busy;

    /// <param name="interactive">true bo'lsa — kerakli ma'lumot (kod, parol) foydalanuvchidan so'raladi.</param>
    public Task<bool> StartAsync(bool interactive) => StartCoreAsync(interactive, 0);

    /// <summary>Tarmoq/uyqu rejimidan keyin jim qayta ulanish.</summary>
    public void Reconnect()
    {
        if (_busy || State is ConnectionState.NotConfigured or ConnectionState.NeedsLogin) return;
        if (!File.Exists(AppPaths.Session)) return;
        _ = StartCoreAsync(false, 0);
    }

    private async Task<bool> StartCoreAsync(bool interactive, int attempt)
    {
        if (_busy) return false;
        _busy = true;
        _retryCts?.Cancel();
        try
        {
            CloseClient();
            if (!_settings.IsConfigured)
            {
                SetState(ConnectionState.NotConfigured, "API ID va API Hash kiritilmagan");
                return false;
            }
            if (!interactive && !File.Exists(AppPaths.Session))
                return NeedLogin("Hisobga kirilmagan");

            SetState(ConnectionState.Connecting, attempt > 0 ? $"Qayta ulanmoqda ({attempt})…" : "Ulanmoqda…");

            var client = new Client(Config);
            int gen = ++_generation;
            _client = client;
            client.OnOther += o => OnOther(o, gen);
            _manager = client.WithUpdateManager(u => OnUpdate(u, gen), AppPaths.UpdatesState);
            _users = _manager.Users;
            _chats = _manager.Chats;

            string? loginInfo = _settings.Phone;
            if (string.IsNullOrWhiteSpace(loginInfo))
            {
                if (!interactive) return NeedLogin("Telefon raqam kiritilmagan");
                loginInfo = await _prompt("phone_number");
                if (string.IsNullOrWhiteSpace(loginInfo)) return NeedLogin("Kirish bekor qilindi");
                _settings.Phone = loginInfo.Trim();
                _settings.Save();
            }

            string? what = await client.Login(loginInfo);
            while (what != null)
            {
                if (!interactive) return NeedLogin("Qayta kirish talab qilinadi");
                SetState(ConnectionState.Connecting, what switch
                {
                    "verification_code" => "Tasdiqlash kodi kutilmoqda…",
                    "password" => "2FA parol kutilmoqda…",
                    _ => "Ma'lumot kutilmoqda…",
                });
                var value = await _prompt(what);
                if (value == null || gen != _generation) return NeedLogin("Kirish bekor qilindi");
                if (what == "phone_number") { _settings.Phone = value.Trim(); _settings.Save(); }
                what = await client.Login(value);
            }

            if (gen != _generation) return false;
            var me = client.User;
            Account = new AccountInfo(me.id, $"{me.first_name} {me.last_name}".Trim(), me.MainUsername,
                string.IsNullOrEmpty(me.phone) ? _settings.Phone : "+" + me.phone);
            SetState(ConnectionState.Connected, "Ulangan · kuzatilmoqda");
            AppLog.Info($"Connected as {me.id}");
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "Telegram start");
            CloseClient();
            if (IsAuthError(ex))
            {
                AppPaths.TryDelete(AppPaths.Session);
                AppPaths.TryDelete(AppPaths.UpdatesState);
                return NeedLogin("Sessiya bekor qilingan — qayta kiring");
            }
            SetState(ConnectionState.Error, Friendly(ex));
            if (IsTransient(ex)) ScheduleReconnect(attempt);
            return false;
        }
        finally { _busy = false; }
    }

    public async Task LogoutAsync()
    {
        _retryCts?.Cancel();
        try { if (_client?.User != null) await _client.Auth_LogOut(); }
        catch (Exception ex) { AppLog.Error(ex, "Logout"); }
        CloseClient();
        AppPaths.TryDelete(AppPaths.Session);
        AppPaths.TryDelete(AppPaths.UpdatesState);
        Account = null;
        lock (_ownLock) { _ownMessages.Clear(); _ownOrder.Clear(); }
        SetState(_settings.IsConfigured ? ConnectionState.Disconnected : ConnectionState.NotConfigured, "Hisobdan chiqildi");
    }

    private string? Config(string what) => what switch
    {
        "api_id" => _settings.ApiId.ToString(),
        "api_hash" => _settings.ApiHash,
        "session_pathname" => AppPaths.Session,
        "device_model" => "Attention for Windows",
        "system_version" => Environment.OSVersion.VersionString,
        "app_version" => Application.ProductVersion,
        _ => null, // qolganlari Login() orqali interaktiv beriladi
    };

    private bool NeedLogin(string message)
    {
        CloseClient();
        Account = null;
        SetState(ConnectionState.NeedsLogin, message);
        return false;
    }

    private void ScheduleReconnect(int attempt)
    {
        _retryCts?.Cancel();
        var cts = _retryCts = new CancellationTokenSource();
        int seconds = RetryDelays[Math.Min(attempt, RetryDelays.Length - 1)];
        SetState(ConnectionState.Error, $"{StatusText} · {seconds} s dan so'ng qayta urinish");
        _ = RetryAsync();

        async Task RetryAsync()
        {
            try { await Task.Delay(TimeSpan.FromSeconds(seconds), cts.Token); }
            catch (OperationCanceledException) { return; }
            await StartCoreAsync(false, attempt + 1);
        }
    }

    private void CloseClient()
    {
        _generation++;
        try { _manager?.SaveState(AppPaths.UpdatesState); } catch (Exception ex) { AppLog.Error(ex, "SaveState"); }
        try { _client?.Dispose(); } catch (Exception ex) { AppLog.Error(ex, "Dispose client"); }
        _client = null;
        _manager = null;
    }

    private void SetState(ConnectionState state, string text)
    {
        State = state;
        StatusText = text;
        StateChanged?.Invoke();
    }

    private Task OnOther(IObject obj, int gen)
    {
        if (obj is ReactorError err && gen == _generation)
        {
            AppLog.Warn("Reactor error: " + err.Exception?.Message);
            _ui.Post(_ =>
            {
                if (gen != _generation) return;
                CloseClient();
                SetState(ConnectionState.Error, "Aloqa uzildi");
                ScheduleReconnect(0);
            }, null);
        }
        return Task.CompletedTask;
    }

    // ---------------------------------------------------------------- update tahlili

    private async Task OnUpdate(Update update, int gen)
    {
        if (gen != _generation) return;
        // UpdateNewChannelMessage ham UpdateNewMessage'dan meros oladi
        if (update is not UpdateNewMessage { message: TMessage msg }) return;
        try
        {
            var ev = await AnalyzeAsync(msg);
            if (ev != null && gen == _generation)
                _ui.Post(_ => AttentionReceived?.Invoke(ev), null);
        }
        catch (Exception ex) { AppLog.Error(ex, "Analyze message"); }
    }

    private async Task<AttentionEvent?> AnalyzeAsync(TMessage msg)
    {
        var client = _client;
        var me = client?.User;
        if (client == null || me == null) return null;

        // O'zim yozgan xabarlarni eslab qolamiz — keyinchalik reply'larni tez aniqlash uchun
        if (msg.flags.HasFlag(TMessage.Flags.out_) || msg.from_id?.ID == me.id)
        {
            RememberOwn(msg.peer_id.ID, msg.id);
            return null;
        }
        if (DateTime.UtcNow - msg.date > MaxMessageAge) return null;

        bool isReply = false;
        if (msg.reply_to is MessageReplyHeader rh && rh.reply_to_msg_id != 0
            && (rh.reply_to_peer_id == null || rh.reply_to_peer_id.ID == msg.peer_id.ID))
        {
            // Forum topic'dagi oddiy xabar topic ildiziga "reply" bo'lib keladi — uni hisobga olmaymiz
            bool topicRootOnly = rh.flags.HasFlag(MessageReplyHeader.Flags.forum_topic)
                                 && !rh.flags.HasFlag(MessageReplyHeader.Flags.has_reply_to_top_id);
            if (!topicRootOnly)
                isReply = await IsMyMessageAsync(client, me, msg.peer_id, rh.reply_to_msg_id);
        }

        // "mentioned" bayrog'i reply'larda ham qo'yiladi, shuning uchun haqiqiy mention'ni entity'dan tekshiramiz
        bool explicitMention = msg.entities?.Any(e => e switch
        {
            MessageEntityMentionName mn => mn.user_id == me.id,
            MessageEntityMention m => me.MainUsername is { } un && msg.message.Length >= m.offset + m.length &&
                                      msg.message.Substring(m.offset, m.length).Equals("@" + un, StringComparison.OrdinalIgnoreCase),
            _ => false,
        }) == true;
        bool mentioned = explicitMention || (msg.flags.HasFlag(TMessage.Flags.mentioned) && !isReply);

        bool notifyReply = isReply && _settings.NotifyReplies;
        bool notifyMention = mentioned && _settings.NotifyMentions;
        if (!notifyReply && !notifyMention) return null;

        string chatTitle = PeerName(msg.peer_id);
        string sender = msg.from_id != null ? PeerName(msg.from_id) : chatTitle;
        string text = string.IsNullOrWhiteSpace(msg.message) ? MediaLabel(msg.media) : msg.message;

        return new AttentionEvent
        {
            Kind = notifyReply ? AttentionKind.Reply : AttentionKind.Mention,
            ChatId = msg.peer_id.ID,
            MessageId = msg.id,
            ChatTitle = chatTitle,
            Sender = sender,
            Text = text.Trim(),
            IsPrivate = msg.peer_id is PeerUser,
            Date = msg.date.ToLocalTime(),
            Link = BuildLink(msg.peer_id, msg.id),
        };
    }

    private async Task<bool> IsMyMessageAsync(Client client, TUser me, Peer peer, int id)
    {
        lock (_ownLock) if (_ownMessages.Contains((peer.ID, id))) return true;
        try
        {
            Messages_MessagesBase res;
            if (peer is PeerChannel pc)
            {
                if (!_chats.TryGetValue(pc.channel_id, out var cb) || cb is not Channel channel) return false;
                res = await client.Channels_GetMessages(channel, new InputMessageID { id = id });
            }
            else
            {
                res = await client.Messages_GetMessages(new InputMessageID { id = id });
            }
            bool mine = res.Messages.OfType<TMessage>()
                .Any(m => m.id == id && (m.flags.HasFlag(TMessage.Flags.out_) || m.from_id?.ID == me.id));
            if (mine) RememberOwn(peer.ID, id);
            return mine;
        }
        catch (RpcException ex)
        {
            AppLog.Warn($"GetMessages failed: {ex.Message}");
            return false;
        }
    }

    private void RememberOwn(long peer, int id)
    {
        lock (_ownLock)
        {
            if (!_ownMessages.Add((peer, id))) return;
            _ownOrder.Enqueue((peer, id));
            while (_ownOrder.Count > 5000) _ownMessages.Remove(_ownOrder.Dequeue());
        }
    }

    private string PeerName(Peer peer) => peer switch
    {
        PeerUser pu when _users.TryGetValue(pu.user_id, out var u) =>
            $"{u.first_name} {u.last_name}".Trim() is { Length: > 0 } n ? n : u.MainUsername ?? "Foydalanuvchi",
        PeerChat pch when _chats.TryGetValue(pch.chat_id, out var c) => c.Title,
        PeerChannel pc when _chats.TryGetValue(pc.channel_id, out var c) => c.Title,
        _ => "Noma'lum",
    };

    private string? BuildLink(Peer peer, int msgId) => peer switch
    {
        PeerChannel pc when _chats.TryGetValue(pc.channel_id, out var c) && c is Channel ch =>
            ch.MainUsername is { } un ? $"tg://resolve?domain={un}&post={msgId}" : $"tg://privatepost?channel={ch.id}&post={msgId}",
        PeerUser pu when _users.TryGetValue(pu.user_id, out var u) =>
            u.MainUsername is { } un ? $"tg://resolve?domain={un}" : $"tg://openmessage?user_id={u.id}",
        PeerChat pch => $"tg://openmessage?chat_id={pch.chat_id}",
        _ => null,
    };

    private static string MediaLabel(MessageMedia? media) => media switch
    {
        null => "",
        MessageMediaPhoto => "[Rasm]",
        MessageMediaDocument => "[Fayl / Media]",
        MessageMediaGeo or MessageMediaVenue or MessageMediaGeoLive => "[Joylashuv]",
        MessageMediaPoll => "[So'rovnoma]",
        MessageMediaContact => "[Kontakt]",
        _ => "[Media]",
    };

    private static bool IsAuthError(Exception ex) => ex is RpcException rpc && rpc.Message is
        "AUTH_KEY_UNREGISTERED" or "SESSION_REVOKED" or "SESSION_EXPIRED" or "USER_DEACTIVATED" or "USER_DEACTIVATED_BAN" or "AUTH_KEY_DUPLICATED";

    private static bool IsTransient(Exception ex) =>
        ex is SocketException or IOException or TimeoutException or TaskCanceledException ||
        ex is WTException && ex is not RpcException ||
        ex is RpcException { Code: >= 500 };

    private static string Friendly(Exception ex) => ex switch
    {
        RpcException { Message: "PHONE_NUMBER_INVALID" } => "Telefon raqam noto'g'ri",
        RpcException { Message: "PHONE_CODE_INVALID" or "PHONE_CODE_EXPIRED" } => "Kod noto'g'ri yoki eskirgan",
        RpcException { Message: "PASSWORD_HASH_INVALID" } => "2FA parol noto'g'ri",
        RpcException { Message: "API_ID_INVALID" or "API_ID_PUBLISHED_FLOOD" } => "API ID yoki API Hash noto'g'ri",
        RpcException { Code: 420 } r => $"Juda ko'p urinish, {r.X} soniya kuting",
        RpcException r => "Telegram xatosi: " + r.Message,
        SocketException or IOException or TimeoutException => "Internetga ulanib bo'lmadi",
        WTException w when w.Message.Contains("session", StringComparison.OrdinalIgnoreCase)
            => "Sessiya fayli o'qilmadi — \"Chiqish\" bosib qayta kiring",
        _ => ex.Message,
    };

    public void Dispose()
    {
        _retryCts?.Cancel();
        CloseClient();
    }
}
