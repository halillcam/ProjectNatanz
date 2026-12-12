using System.Text.Json;
using ProjectNatanz.Core.Config;
using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.Platform;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Modules.AutoLogin;

/// <summary>
/// Oto giriş: client çökünce / bağlantı kopunca client'ı yeniden açtırır, giriş paketini proxy üzerinden gönderir,
/// kayıtlı karakteri seçer ve botu kaldığı yerden devam ettirir. Hatalı şifrede asla tekrar denemez;
/// diğer hatalarda beklemeli olarak en fazla <see cref="AutoLoginSettings.MaxAttempts"/> kez dener.
/// Şifre ve PIN loglanmaz.
/// </summary>
public sealed class AutoLoginController : IDisposable
{
    private const int LoginDelayMs = 4000;
    private const int StepDelayMs = 1500;
    private const int LoginTimeoutMs = 150_000;
    private const int ProcessGraceMs = 25_000;
    private const int StableInWorldMs = 120_000;
    private const int ResumeDelayMs = 10_000;
    private const int MaxPinPackets = 3;

    /// <summary>Girişte client'ın her zaman gönderdiği (kayıtlarda görülen) paketler; bunların dışındakiler PIN sayılır.</summary>
    private static readonly HashSet<ushort> UsualClientPackets = new()
    {
        0x2001, 0x2002, 0x5000, 0x9000, 0x6100, 0x6101, 0x6106, 0x6102, 0x6103, 0x6323, 0x7007, 0x7001,
        0xA175, 0xA277, 0xA119,
    };

    private enum Phase { Idle, LoggingIn, InWorld, Waiting }

    private sealed record PinPacket(bool Gateway, ushort Opcode, bool Encrypted, byte[] Data, ushort Trigger);

    private readonly GameState _game;
    private readonly Func<LoginSettings> _login;
    private readonly Action<string>? _log;
    private readonly Timer _timer;
    private readonly object _sync = new();

    private Phase _phase = Phase.Idle;
    private long _phaseSinceMs;
    private long _retryAtMs;
    private long _resumeAtMs;
    private int _attempts;
    private bool _resumeWanted;
    /// <summary>Bu denemede giriş paketini bot gönderecek / gönderdi.</summary>
    private bool _botLogsIn;
    private bool _loginSent;
    private bool _charSelectSent;
    private ushort _firstShard;
    private bool _shardListed;
    private List<PinPacket> _pin = new();
    private List<PinPacket>? _recording;
    private ushort _lastGatewayServerOpcode;
    private ushort _lastAgentServerOpcode;

    private AutoLoginSettings Settings => _login().AutoLogin;

    public required Func<bool> IsClientRunning { get; init; }
    public required Action KillClient { get; init; }
    public required Action LaunchClient { get; init; }
    public required Action ResumeBot { get; init; }
    /// <summary>Öğrenilen değerler (locale, shard, PIN, reddedilen şifre) değişince ayarları kaydet.</summary>
    public required Action Save { get; init; }
    /// <summary>Oto giriş vazgeçti (kullanıcıya alarm).</summary>
    public required Action GaveUp { get; init; }

    /// <summary>Bot giriş yaptıktan sonra karakter oyuna girince çağrılır (ör. client'ı gizlemek için).</summary>
    public Action? EnteredWorld { get; init; }

    /// <summary>Bir sonraki client açılışında bot giriş yapmaz; kullanıcının elle girişi (PIN dahil) kaydedilir.</summary>
    public bool RecordNextLogin { get; set; }

    public AutoLoginController(GameState game, Func<LoginSettings> login, Action<string>? log = null)
    {
        _game = game;
        _login = login;
        _log = log;
        _timer = new Timer(_ => Tick(), null, 1000, 1000);
    }

    /// <summary>Client açılıyor. <paramref name="byUser"/> true ise deneme sayacı sıfırlanır.</summary>
    public void OnClientLaunching(bool byUser)
    {
        lock (_sync)
        {
            var s = Settings;
            if (byUser)
            {
                _attempts = 0;
                _resumeWanted = false;
            }
            _botLogsIn = s.Enabled && s.IsComplete && !s.PasswordRejected && !RecordNextLogin;
            if (s.Enabled && !_botLogsIn)
            {
                if (RecordNextLogin) _log?.Invoke("[Oto giriş] Kayıt modu: girişi elle yapın.");
                else if (s.PasswordRejected) _log?.Invoke("[Oto giriş] Şifre daha önce reddedildi; yeni şifre girilene kadar bot giriş yapmaz.");
                else _log?.Invoke("[Oto giriş] ID, şifre ve karakter adı doldurulmadan bot giriş yapamaz.");
            }
            _loginSent = _charSelectSent = _shardListed = false;
            _recording = null;
            _pin = LoadPin(s);
            SetPhase(_botLogsIn ? Phase.LoggingIn : Phase.Idle);
        }
    }

    /// <summary>Kullanıcı client'ı kapattı / oyundan çıktı: hiçbir şey yeniden açılmaz.</summary>
    public void Cancel()
    {
        lock (_sync)
        {
            _botLogsIn = false;
            _resumeAtMs = 0;
            SetPhase(Phase.Idle);
        }
    }

    /// <summary>Oyun (agent) bağlantısı koptu.</summary>
    public void OnDisconnected(bool userExit, bool botWasRunning)
    {
        if (userExit)
        {
            Cancel();
            return;
        }
        bool retry;
        lock (_sync)
        {
            var s = Settings;
            if (!s.Enabled || !s.IsComplete || s.PasswordRejected || _phase == Phase.Waiting) return;
            // Karakter seçimine hiç girmemiş, elle açılmış oturum yeniden açılmaz.
            if (_phase == Phase.Idle && !_game.InGame && _resumeAtMs == 0) return;
            _resumeWanted |= botWasRunning;
            retry = ScheduleRetry("Bağlantı koptu");
        }
        AfterSchedule(retry);
    }

    /// <summary>Gateway paketleri (yalnızca botun client'ı). Paket değiştirilmez.</summary>
    public void OnGatewayPacket(ProxySession session, PacketSource source, Packet packet)
    {
        if (source == PacketSource.Client)
        {
            lock (_sync)
            {
                if (packet.Opcode == LoginPackets.LoginRequest) LearnFromClientLogin(packet);
                else RecordIfPin(true, packet, _lastGatewayServerOpcode);
            }
            return;
        }

        bool retry = false, gaveUp = false;
        lock (_sync)
        {
            if (packet.Opcode != 0x2002) _lastGatewayServerOpcode = packet.Opcode;
            if (!_botLogsIn) return;
            if (packet.Opcode == LoginPackets.ServerList && !_loginSent)
            {
                var shards = LoginPackets.ReadShardIds(packet);
                if (shards.Count > 0)
                {
                    _shardListed = shards.Contains((ushort)Math.Max(0, Settings.ShardId));
                    _firstShard = shards[0];
                    _loginSent = true;
                    SendLater(session, LoginDelayMs, BuildLogin);
                }
            }
            else if (packet.Opcode == LoginPackets.LoginResponse && _loginSent && packet.Length >= 2)
            {
                var p = packet.Clone();
                if (p.ReadByte() != 1)
                {
                    byte code = p.ReadByte();
                    if (code is LoginPackets.ErrorWrongPassword or LoginPackets.ErrorBlocked)
                    {
                        Settings.PasswordRejected = true;
                        _botLogsIn = false;
                        SetPhase(Phase.Idle);
                        gaveUp = true;
                        _log?.Invoke(code == LoginPackets.ErrorWrongPassword
                            ? "[Oto giriş] Sunucu ID / şifreyi reddetti. Tekrar denenmeyecek; şifreyi düzeltin."
                            : "[Oto giriş] Hesap engelli görünüyor. Tekrar denenmeyecek.");
                    }
                    else
                    {
                        retry = ScheduleRetry($"Giriş reddedildi (kod {code})");
                    }
                }
            }
            SendPinFor(session, true, packet.Opcode);
        }
        if (gaveUp)
        {
            Save();
            GaveUp();
        }
        if (retry) AfterSchedule(true);
    }

    /// <summary>Agent paketleri. Dönen paket iletilir (client'ın doğrulama paketine ID / şifre yazılır).</summary>
    public Packet OnAgentPacket(ProxySession session, PacketSource source, Packet packet)
    {
        bool retry = false;
        lock (_sync)
        {
            if (source == PacketSource.Client)
            {
                if (packet.Opcode == LoginPackets.AgentAuthRequest && _botLogsIn && _loginSent)
                {
                    var s = Settings;
                    var rewritten = LoginPackets.WithCredentials(packet, s.AccountId, SecretProtector.Unprotect(s.PasswordProtected));
                    if (rewritten != null) return rewritten;
                    _log?.Invoke("[Oto giriş] Client'ın doğrulama paketi beklenen düzende değil; değiştirilmeden gönderildi.");
                }
                else if (packet.Opcode == LoginPackets.CharSelect)
                {
                    FinishRecording();
                }
                else
                {
                    RecordIfPin(false, packet, _lastAgentServerOpcode);
                }
                return packet;
            }

            if (packet.Opcode != 0x2002) _lastAgentServerOpcode = packet.Opcode;
            if (!_botLogsIn || _phase != Phase.LoggingIn) return packet;
            var r = packet.Clone();
            if (packet.Opcode == LoginPackets.AgentAuthResponse && r.Remaining >= 1 && r.ReadByte() != 1)
            {
                retry = ScheduleRetry("Oyun sunucusu doğrulamayı reddetti");
            }
            else if (packet.Opcode == LoginPackets.CharListResponse && !_charSelectSent && r.Remaining >= 1 && r.ReadByte() == 2)
            {
                _charSelectSent = true;
                string name = Settings.CharacterName.Trim();
                _log?.Invoke($"[Oto giriş] Karakter seçiliyor: {name}");
                SendLater(session, StepDelayMs, () => LoginPackets.SelectCharacter(name));
            }
            else if (packet.Opcode == LoginPackets.CharSelectResponse && _charSelectSent && r.Remaining >= 1 && r.ReadByte() != 1)
            {
                retry = ScheduleRetry("Karakter seçilemedi (isim doğru mu?)");
            }
            SendPinFor(session, false, packet.Opcode);
        }
        if (retry) AfterSchedule(true);
        return packet;
    }

    private Packet BuildLogin()
    {
        var s = Settings;
        byte locale = s.Locale >= 0 ? (byte)s.Locale : LocaleFromArguments(_login().ClientArguments);
        ushort shard = _shardListed ? (ushort)s.ShardId : _firstShard;
        _log?.Invoke("[Oto giriş] Giriş bilgileri gönderiliyor.");
        return LoginPackets.Login(locale, s.AccountId, SecretProtector.Unprotect(s.PasswordProtected), shard);
    }

    /// <summary>"0 /22 0 0" argümanındaki locale; bulunamazsa 22 (vSRO).</summary>
    internal static byte LocaleFromArguments(string arguments)
    {
        foreach (var part in arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (part.StartsWith('/') && byte.TryParse(part.AsSpan(1), out byte locale))
                return locale;
        return 22;
    }

    // Paket kancaları oturum kilidi altında çağrılır; gönderim kilit dışında, gecikmeli yapılır.
    private static void SendLater(ProxySession session, int delayMs, Func<Packet> build) =>
        Task.Delay(delayMs).ContinueWith(_ =>
        {
            try { session.SendToServer(build()); }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException) { }
        }, TaskScheduler.Default);

    private void LearnFromClientLogin(Packet packet)
    {
        var s = Settings;
        // Kullanıcı elle giriş yapıyor: bot araya girmez.
        _botLogsIn = false;
        SetPhase(Phase.Idle);
        if (!s.Enabled) return;
        _recording = new List<PinPacket>();
        if (!LoginPackets.TryReadLogin(packet, out byte locale, out ushort shard))
        {
            _log?.Invoke("[Oto giriş] Uyarı: client'ın giriş paketi beklenen düzende değil; bu sunucuda oto giriş çalışmayabilir.");
            return;
        }
        s.Locale = locale;
        s.ShardId = shard;
        Save();
        _log?.Invoke("[Oto giriş] Giriş paketi düzeni doğrulandı.");
    }

    private void RecordIfPin(bool gateway, Packet packet, ushort trigger)
    {
        if (_recording == null || _recording.Count >= MaxPinPackets || UsualClientPackets.Contains(packet.Opcode)) return;
        _recording.Add(new PinPacket(gateway, packet.Opcode, packet.Encrypted, packet.GetBytes(), trigger));
    }

    private void FinishRecording()
    {
        if (_recording == null) return;
        var s = Settings;
        s.PinPacketsProtected = _recording.Count == 0 ? "" : SecretProtector.Protect(JsonSerializer.Serialize(_recording));
        _log?.Invoke(_recording.Count == 0
            ? "[Oto giriş] Elle girişte ek PIN paketi görülmedi."
            : $"[Oto giriş] PIN adımı kaydedildi ({_recording.Count} paket, şifreli).");
        _recording = null;
        RecordNextLogin = false;
        Save();
    }

    private static List<PinPacket> LoadPin(AutoLoginSettings s)
    {
        string json = SecretProtector.Unprotect(s.PinPacketsProtected);
        if (json.Length == 0) return new List<PinPacket>();
        try { return JsonSerializer.Deserialize<List<PinPacket>>(json) ?? new List<PinPacket>(); }
        catch (JsonException) { return new List<PinPacket>(); }
    }

    /// <summary>Kayıtta PIN'den hemen önce gelen sunucu paketi tekrar gelince PIN'i bir kez gönderir.</summary>
    private void SendPinFor(ProxySession session, bool gateway, ushort serverOpcode)
    {
        if (!_botLogsIn || !_loginSent) return;
        foreach (var pin in _pin.Where(p => p.Gateway == gateway && p.Trigger == serverOpcode).ToList())
        {
            _pin.Remove(pin);
            _log?.Invoke("[Oto giriş] Kayıtlı PIN gönderiliyor.");
            SendLater(session, StepDelayMs, () => new Packet(pin.Opcode, pin.Encrypted, data: pin.Data));
        }
    }

    /// <summary><see cref="_sync"/> altında çağrılır. Deneme hakkı bittiyse false.</summary>
    private bool ScheduleRetry(string reason)
    {
        var s = Settings;
        int max = Math.Clamp(s.MaxAttempts, 1, 5);
        _botLogsIn = false;
        _resumeAtMs = 0;
        if (_attempts >= max)
        {
            SetPhase(Phase.Idle);
            _log?.Invoke($"[Oto giriş] {reason}. {max} deneme başarısız, vazgeçildi.");
            return false;
        }
        _attempts++;
        int delay = Math.Clamp(s.RetryDelaySeconds, 5, 600);
        _retryAtMs = Environment.TickCount64 + delay * 1000L;
        SetPhase(Phase.Waiting);
        _log?.Invoke($"[Oto giriş] {reason}. {delay} sn sonra yeniden denenecek ({_attempts}/{max}).");
        return true;
    }

    /// <summary>Kilit dışında: asılı kalan client'ı kapatır veya vazgeçildiğini bildirir.</summary>
    private void AfterSchedule(bool retrying)
    {
        if (!retrying)
            GaveUp();
        else if (IsClientRunning())
            KillClient();
    }

    private void SetPhase(Phase phase)
    {
        _phase = phase;
        _phaseSinceMs = Environment.TickCount64;
    }

    internal void Tick()
    {
        bool launch = false, resume = false, failed = false, retrying = false, entered = false;
        lock (_sync)
        {
            long now = Environment.TickCount64;
            var s = Settings;
            if (!s.Enabled && _phase is Phase.Waiting or Phase.LoggingIn)
            {
                _botLogsIn = false;
                SetPhase(Phase.Idle);
            }
            switch (_phase)
            {
                case Phase.LoggingIn when _game.InGame:
                    SetPhase(Phase.InWorld);
                    entered = _botLogsIn;
                    _botLogsIn = false;
                    if (_resumeWanted && s.ResumeBot) _resumeAtMs = now + ResumeDelayMs;
                    _log?.Invoke("[Oto giriş] Oyuna girildi.");
                    break;
                case Phase.Idle when _game.InGame && s.Enabled && s.IsComplete:
                    // Elle yapılan giriş de koparsa yeniden bağlanılır.
                    SetPhase(Phase.InWorld);
                    break;
                case Phase.LoggingIn:
                    bool processGone = now - _phaseSinceMs > ProcessGraceMs && !IsClientRunning();
                    if (processGone || now - _phaseSinceMs > LoginTimeoutMs)
                    {
                        retrying = ScheduleRetry(processGone ? "Client kapandı" : "Giriş zaman aşımı");
                        failed = true;
                    }
                    break;
                case Phase.InWorld:
                    if (_attempts > 0 && now - _phaseSinceMs > StableInWorldMs) _attempts = 0;
                    break;
                case Phase.Waiting when now >= _retryAtMs && !IsClientRunning():
                    SetPhase(Phase.LoggingIn);
                    launch = true;
                    break;
            }
            if (_resumeAtMs != 0 && now >= _resumeAtMs && _game.InGame)
            {
                _resumeAtMs = 0;
                _resumeWanted = false;
                resume = true;
            }
        }
        if (failed) AfterSchedule(retrying);
        if (launch) LaunchClient();
        if (entered) EnteredWorld?.Invoke();
        if (resume)
        {
            _log?.Invoke("[Oto giriş] Bot kaldığı yerden devam ediyor.");
            ResumeBot();
        }
    }

    public void Dispose() => _timer.Dispose();
}
