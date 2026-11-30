using NetBot.Core.Config;
using NetBot.Core.Launch;

namespace NetBot.Core.Game;

public sealed record GmAlertEvent(string CharacterName, uint UniqueId, string Reason);

/// <summary>
/// GM / GA / Event / Yetkili erken uyarı radarı.
/// Spawn paketlerinde (0x3015 / 0x3019), durum güncellemelerinde (0x30BF) veya GM sohbetinde (0x3026)
/// yetkili/GM tespit edildiğinde alarm sesi çalar, kırmızı konsol uyarısı üretir ve
/// ayar işaretliyse Target Support modülünü anında durdurur.
/// </summary>
public sealed class GmRadarController : IBotModule
{
    private const int PerEntityCooldownMs = 15_000;

    private readonly GameState _game;
    private readonly GmRadarSettings _settings;
    private readonly ProtectionSettings _protectionSettings;
    private readonly AlertSoundPlayer _soundPlayer;
    private readonly Action? _onAutoStopTargetSupport;
    private readonly Action<string>? _log;
    private readonly Dictionary<string, long> _recentAlerts = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();
    private bool _running;

    public string Name => "GM Radarı";
    public bool AlwaysActiveWhenConnected => true;

    public event Action<GmAlertEvent>? GmDetected;

    public GmRadarController(
        GameState game,
        GmRadarSettings settings,
        ProtectionSettings protectionSettings,
        AlertSoundPlayer soundPlayer,
        Action? onAutoStopTargetSupport = null,
        Action<string>? log = null)
    {
        _game = game;
        _settings = settings;
        _protectionSettings = protectionSettings;
        _soundPlayer = soundPlayer;
        _onAutoStopTargetSupport = onAutoStopTargetSupport;
        _log = log;
    }

    public void Start()
    {
        if (_running) return;
        _running = true;
        _game.EntitySpawned += OnEntityInspected;
        _game.EntityStateChanged += OnEntityInspected;
        _game.ChatReceived += OnChatReceived;
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        _game.EntitySpawned -= OnEntityInspected;
        _game.EntityStateChanged -= OnEntityInspected;
        _game.ChatReceived -= OnChatReceived;
        lock (_lock)
            _recentAlerts.Clear();
    }

    public void ResetCooldowns()
    {
        lock (_lock)
            _recentAlerts.Clear();
    }

    private void OnEntityInspected(Entity entity)
    {
        if (!_running || !_settings.Enabled || !entity.IsPlayer)
            return;

        if (entity.UniqueId != 0 && entity.UniqueId == _game.Me.UniqueId)
            return;

        if (_settings.IsWhitelisted(entity.Name))
            return;

        string? reason = EvaluateEntity(entity);
        if (reason == null)
            return;

        TriggerAlert(entity.Name, entity.UniqueId, reason);
    }

    private void OnChatReceived(ChatMessage message)
    {
        if (!_running || !_settings.Enabled)
            return;

        if (message.Channel == ChatChannel.AllGm)
        {
            if (_settings.IsWhitelisted(message.SenderName))
                return;

            string nick = string.IsNullOrWhiteSpace(message.SenderName)
                ? $"UID:0x{message.SenderUniqueId:X8}"
                : message.SenderName;
            TriggerAlert(nick, message.SenderUniqueId, "GM Sohbet Kanalı");
        }
    }

    private string? EvaluateEntity(Entity entity)
    {
        if (entity.IsGmFlagged || entity.Status is 4 or 5)
            return entity.Status == 5 ? "GM Görünmezlik Bayrağı" : "GM Yetki/Görünmezlik Bayrağı";

        if (string.IsNullOrWhiteSpace(entity.Name))
            return null;

        if (_settings.MatchesWatchList(entity.Name))
            return "İzleme Listesi";

        if (MatchesStaffKeyword(entity.Name))
            return "Yetkili/GM İsim Eşleşmesi";

        return null;
    }

    public static bool MatchesStaffKeyword(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;

        string trimmed = name.Trim();

        if (trimmed.Contains("Event", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("Admin", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("Support", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("GM", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // 2 harfli "GA" için normal kelimelerle (ör. Galaxy, Mega, Gazi) yanlış alarmı önle,
        // [GA], (GA), GA_, _GA, -GA, GA1, GANick, NickGA gibi yetkili etiketlerini yakala.
        if (trimmed.Equals("GA", StringComparison.OrdinalIgnoreCase))
            return true;

        int idx = 0;
        while ((idx = trimmed.IndexOf("GA", idx, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            bool leftBoundary = idx == 0 || !char.IsLetter(trimmed[idx - 1]);
            bool rightBoundary = idx + 2 >= trimmed.Length || !char.IsLetter(trimmed[idx + 2]);
            bool startsWithGaUpper = idx == 0 && idx + 2 < trimmed.Length &&
                                     char.IsUpper(trimmed[0]) && char.IsUpper(trimmed[1]) &&
                                     (char.IsUpper(trimmed[2]) || !char.IsLetter(trimmed[2]));
            bool endsWithGaUpper = idx + 2 == trimmed.Length &&
                                   char.IsUpper(trimmed[idx]) && char.IsUpper(trimmed[idx + 1]);

            if ((leftBoundary && rightBoundary) || startsWithGaUpper || endsWithGaUpper ||
                (leftBoundary && idx + 2 < trimmed.Length && char.IsDigit(trimmed[idx + 2])))
            {
                return true;
            }

            idx += 2;
        }

        return false;
    }

    private void TriggerAlert(string nick, uint uniqueId, string reason)
    {
        string displayNick = string.IsNullOrWhiteSpace(nick) ? $"UID:0x{uniqueId:X8}" : nick.Trim();
        string key = uniqueId != 0 ? $"uid:{uniqueId}" : $"name:{displayNick}";
        long now = Environment.TickCount64;

        lock (_lock)
        {
            if (_recentAlerts.TryGetValue(key, out long lastTick) && now - lastTick < PerEntityCooldownMs)
                return;
            _recentAlerts[key] = now;
        }

        string soundPath = !string.IsNullOrWhiteSpace(_settings.AlarmSoundPath)
            ? _settings.AlarmSoundPath
            : _protectionSettings.PlayerAttackSoundPath;

        _soundPlayer.Play(soundPath, _settings.AlarmVolumePercent);
        _log?.Invoke($"[ALARM] Alana Yetkili/GM girdi: {displayNick} ({reason})");

        if (_settings.StopTargetSupportOnGm)
            _onAutoStopTargetSupport?.Invoke();

        GmDetected?.Invoke(new GmAlertEvent(displayNick, uniqueId, reason));
    }

    public void Dispose() => Stop();
}
