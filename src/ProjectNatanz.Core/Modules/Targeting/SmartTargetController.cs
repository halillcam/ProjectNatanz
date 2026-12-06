using ProjectNatanz.Core.Config;
using ProjectNatanz.Core.Platform;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Modules.Targeting;

/// <summary>
/// Yeni Target Support modülü. Şimdilik mod 3 (Akıllı Target Enemy tuşu): tuş kancası + 0x7045 interceptor
/// + ortak aday motoru. Kullanıcı tetiklediği için bağlıyken hep açıktır; ayardaki anahtarla devreye girer.
/// </summary>
public sealed class SmartTargetController : IBotModule
{
    private readonly GameState _game;
    private readonly SmartTargetSettings _settings;
    private readonly Action<string>? _log;
    private readonly KeyDownMonitor _keys = new();
    private bool _running;
    private uint _lockUid;
    private long _lockedAtMs;

    public string Name => "Target Support";
    public bool AlwaysActiveWhenConnected => true;
    public TargetCandidateEngine Engine { get; }
    public SmartTargetKeyInterceptor Interceptor { get; }

    public SmartTargetController(GameState game, SmartTargetSettings settings, Func<string?> regionName, Action<string>? log = null)
    {
        _game = game;
        _settings = settings;
        _log = log;
        Engine = new TargetCandidateEngine(game, settings, regionName);
        Interceptor = new SmartTargetKeyInterceptor(ChooseFor, () => _running && _settings.SmartKeyEnabled, () => _settings.HoldMs);
        Interceptor.Replaced += OnReplaced;
        Interceptor.ManualSelected += OnManualSelected;
        _keys.Pressed += Interceptor.OnKeyPressed;
    }

    public void Start()
    {
        _running = true;
        NotifyKeyChanged();
    }

    public void Stop()
    {
        _running = false;
        _keys.Configure(null);
        Interceptor.Dispose();
    }

    /// <summary>Tuş veya anahtar değişince kancayı yeniden ayarlar.</summary>
    public void NotifyKeyChanged() =>
        _keys.Configure(_running && _settings.SmartKeyEnabled ? _settings.TargetEnemyKey : null);

    private int Range => Math.Clamp(_settings.KeyRangeMeters, 5, TargetCandidateEngine.MaxKeyRangeMeters);

    /// <summary>Fareyle seçilen rakip, ölene veya menzilden çıkana kadar tuşla değiştirilmez.</summary>
    private uint ChooseFor(uint clientUid)
    {
        uint locked = _lockUid;
        if (locked != 0)
        {
            if (Engine.IsLockValid(locked, _lockedAtMs, Range)) return locked;
            _lockUid = 0;
        }
        return Engine.PickBest(_game.CurrentTargetId, Range);
    }

    private void OnManualSelected(uint uid)
    {
        if (Engine.IsLockable(uid, Range))
        {
            _lockedAtMs = Engine.Now;
            _lockUid = uid;
        }
        else
        {
            _lockUid = 0;
        }
    }

    private void OnReplaced(uint clientUid, uint chosenUid)
    {
        string name = _game.FindEntityById(chosenUid)?.Name ?? $"0x{chosenUid:X8}";
        _log?.Invoke($"[TargetSupport] Target Enemy → {name}");
    }

    public void Dispose()
    {
        Stop();
        _keys.Dispose();
    }
}
