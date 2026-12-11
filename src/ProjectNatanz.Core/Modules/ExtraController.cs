using ProjectNatanz.Core.Config;
using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.Platform;
using ProjectNatanz.Core.Protocol;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Modules;

/// <summary>Ekstra: Kale Kalbi (Fortress Heart) ve Unique mobları otomatik hedef alma (0x7045).</summary>
public sealed class ExtraController : IBotModule
{
    private const int TickIntervalMs = 400;

    private readonly GameState _game;
    private readonly ExtraSettings _settings;
    private readonly Func<bool> _isConnected;
    private readonly Action<Packet> _send;
    private readonly Action<string>? _log;
    private readonly Timer _timer;
    private int _ticking;
    private bool _active;
    private long _lastSelectMs;
    private uint _lastAnnounced;

    public string Name => "Ekstra (Kale & Unique)";
    /// <summary>Botu Başlat/Durdur'dan bağımsız: kutucuk işaretliyse oyuna bağlıyken hep çalışır.</summary>
    public bool AlwaysActiveWhenConnected => true;

    public ExtraController(GameState game, ExtraSettings settings, Func<BotProxy?> getProxy, Action<string>? log = null)
        : this(game, settings, () => getProxy()?.Agent != null, p => getProxy()?.SendToServer(p), log)
    {
    }

    public ExtraController(GameState game, ExtraSettings settings, Func<bool> isConnected, Action<Packet> send, Action<string>? log = null)
    {
        _game = game;
        _settings = settings;
        _isConnected = isConnected;
        _send = send;
        _log = log;
        _timer = new Timer(_ => Tick(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Start()
    {
        _active = true;
        _timer.Change(TickIntervalMs, TickIntervalMs);
    }

    public void Stop()
    {
        _active = false;
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
    }

    internal void Tick()
    {
        if (!_active || Interlocked.Exchange(ref _ticking, 1) != 0) return;
        try
        {
            if (!_settings.AutoSelectFortressHeart && !_settings.AutoSelectUnique) return;
            if (!_isConnected() || !_game.InGame || !_game.Me.IsAlive) return;

            long now = Environment.TickCount64;
            if (now - _lastSelectMs < 1500) return;

            var mePos = _game.Me.Position;
            float range = Math.Max(5, _settings.RangeMeters);
            bool InRange(Entity e) => !mePos.IsValid || !e.Position.IsValid || mePos.DistanceTo(e.Position) <= range;

            Entity? target = null;
            if (_settings.AutoSelectFortressHeart)
                target = _game.GetEntitiesSnapshot(e => e.IsFortressHeart && !e.IsDead && InRange(e)).FirstOrDefault();
            if (target == null && _settings.AutoSelectUnique)
                target = _game.GetEntitiesSnapshot(e => e.IsUnique && !e.IsDead && InRange(e))
                    .OrderBy(e => mePos.IsValid && e.Position.IsValid ? mePos.DistanceTo(e.Position) : 0)
                    .FirstOrDefault();

            if (target == null || _game.CurrentTargetId == target.UniqueId) return;

            _send(GamePackets.Select(target.UniqueId));
            _lastSelectMs = now;
            if (_lastAnnounced != target.UniqueId)
            {
                _lastAnnounced = target.UniqueId;
                _log?.Invoke($"[Ekstra] Otomatik hedef: {target.Name} ({(target.IsFortressHeart ? "Kale Kalbi" : "Unique")})");
            }
        }
        catch (Exception ex)
        {
            _log?.Invoke($"[Ekstra] Hata: {ex.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref _ticking, 0);
        }
    }

    public void Dispose()
    {
        Stop();
        _timer.Dispose();
    }
}

public enum AlertKind { UniqueSpawned, ItemPicked }

/// <summary>Unique, toplanan eşya ve karakter ölümü uyarıları (bağlıyken hep aktif).</summary>
public sealed class AlertController : IBotModule
{
    private readonly GameState _game;
    private readonly AlertSettings _settings;
    private readonly AlertSoundPlayer _player;
    private readonly Action<string>? _log;
    private readonly Dictionary<uint, long> _announced = new();
    private bool _running;

    /// <summary>Arayüz bildirimi için: tür ve unique / eşya adı.</summary>
    public event Action<AlertKind, string>? Raised;

    public string Name => "Uyarılar";
    public bool AlwaysActiveWhenConnected => true;

    public AlertController(GameState game, AlertSettings settings, AlertSoundPlayer player, Action<string>? log = null)
    {
        _game = game;
        _settings = settings;
        _player = player;
        _log = log;
    }

    public void Start()
    {
        if (_running) return;
        _running = true;
        _game.EntitySpawned += OnSpawn;
        _game.MeDied += OnMeDied;
        _game.UniqueAnnounced += OnUniqueAnnounced;
        _game.ItemPickedUp += OnItemPickedUp;
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        _game.EntitySpawned -= OnSpawn;
        _game.MeDied -= OnMeDied;
        _game.UniqueAnnounced -= OnUniqueAnnounced;
        _game.ItemPickedUp -= OnItemPickedUp;
    }

    private void OnUniqueAnnounced(string name)
    {
        if (!_settings.UniqueAlarms.Contains(name, StringComparer.OrdinalIgnoreCase)) return;
        _log?.Invoke($"[ALARM] Unique doğdu: {name}");
        _player.Play(_settings.UniqueSoundPath, _settings.UniqueVolumePercent, AlertSound.Unique);
        Raised?.Invoke(AlertKind.UniqueSpawned, name);
    }

    private void OnItemPickedUp(ItemInfo item)
    {
        if (!_settings.ItemAlarms.Contains(item.AlarmKey, StringComparer.OrdinalIgnoreCase)) return;
        _log?.Invoke($"[ALARM] Eşya toplandı: {item.DisplayName}");
        _player.Play(_settings.ItemSoundPath, _settings.ItemVolumePercent, AlertSound.Item);
        Raised?.Invoke(AlertKind.ItemPicked, item.DisplayName);
    }

    private void OnSpawn(Entity e)
    {
        if (!_settings.UniqueSpawnAlert || !e.IsUnique || e.IsDead) return;
        long now = Environment.TickCount64;
        lock (_announced)
        {
            if (_announced.TryGetValue(e.UniqueId, out long t) && now - t < 120_000) return;
            _announced[e.UniqueId] = now;
        }
        _log?.Invoke($"[Uyarı] Alanda Unique belirdi: {e.Name}");
        _player.Play(_settings.UniqueSoundPath, _settings.UniqueVolumePercent, AlertSound.Unique);
    }

    private void OnMeDied()
    {
        if (!_settings.DeathAlert) return;
        _log?.Invoke("[ALARM] Karakter öldü!");
        _player.Play(_settings.DeathSoundPath, _settings.DeathVolumePercent, AlertSound.Death);
    }

    public void Dispose() => Stop();
}
