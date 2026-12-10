using ProjectNatanz.Core.Config;
using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.Protocol;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Modules;

/// <summary>
/// Yere düşen eşyaları (0x3015/0x3019 item spawn) filtreye göre pet (0x70C5) veya karakter (0x7074) ile toplar.
/// </summary>
public sealed class PickupController : IBotModule
{
    private const int TickIntervalMs = 300;

    private readonly GameState _game;
    private readonly PickupSettings _settings;
    private readonly Func<bool> _isConnected;
    private readonly Action<Packet> _send;
    private readonly Action<string>? _log;
    private readonly Timer _timer;
    private readonly Dictionary<uint, int> _attempts = new();
    private readonly Dictionary<uint, long> _petRequested = new();
    private int _ticking;
    private bool _active;
    private long _charBusyUntil;
    private long _lastCharPickMs;

    public Func<bool>? IsPaused { get; set; }

    public string Name => "Eşya Toplama";
    public bool AlwaysActiveWhenConnected => false;

    /// <summary>Karakter bir eşyayı toplamaya yürürken saldırı modülü bekler.</summary>
    public bool IsCharacterBusy => _active && Environment.TickCount64 < _charBusyUntil;

    public PickupController(GameState game, PickupSettings settings, Func<BotProxy?> getProxy, Action<string>? log = null)
    {
        _game = game;
        _settings = settings;
        _isConnected = () => getProxy()?.Agent != null;
        _send = p => getProxy()?.SendToServer(p);
        _log = log;
        _timer = new Timer(_ => Tick(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Start()
    {
        _active = true;
        _attempts.Clear();
        _petRequested.Clear();
        _timer.Change(TickIntervalMs, TickIntervalMs);
    }

    public void Stop()
    {
        _active = false;
        _charBusyUntil = 0;
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
    }

    /// <summary>Eşya filtresi: SOX türü, derece, kategori.</summary>
    public bool Matches(Entity drop)
    {
        var item = drop.Item;
        if (item == null) return false;
        if (item.IsGold) return _settings.PickGold;
        if (item.IsQuestItem) return _settings.PickQuestItems;
        if (item.IsAmmo) return _settings.PickAmmo;
        if (item.IsElixir) return _settings.PickElixirs;
        var alchemy = item.AlchemyKind;
        if (alchemy != AlchemyKind.None)
        {
            if (!WantsAlchemy(alchemy)) return false;
            int d = item.Degree;
            return d == 0 || _settings.AlchemyDegrees.Count == 0 || _settings.AlchemyDegrees.Contains(d);
        }
        if (item.ConsumableKind is ConsumableKind.HpPotion or ConsumableKind.MpPotion or ConsumableKind.VigorPotion
            or ConsumableKind.UniversalPill or ConsumableKind.PurificationPill or ConsumableKind.ReturnScroll)
            return _settings.PickPotions;
        return item.IsEquipment && MatchesGear(item);
    }

    private bool MatchesGear(ItemInfo item)
    {
        // Gruplara girmeyen ekipman (job kıyafeti, avatar vb.): yalnızca SOX olanlar.
        if (!GearCatalog.TryClassify(item, out string groupId, out string typeKey))
            return item.SoxKind > 0;

        var group = _settings.GearGroups.FirstOrDefault(g => g.Id == groupId);
        if (group == null || !group.Types.Contains(typeKey)) return false;

        int degree = item.Degree;
        bool degreeSelected = degree != 0 && group.Degrees.Contains(degree);
        bool soxDegreeOk = !group.SoxByDegree || degreeSelected;
        return item.SoxKind switch
        {
            1 => group.SealOfStar && soxDegreeOk,
            2 => group.SealOfMoon && soxDegreeOk,
            3 => group.SealOfSun && soxDegreeOk,
            _ => group.Clean && degreeSelected,
        };
    }

    private bool WantsAlchemy(AlchemyKind kind) => kind switch
    {
        AlchemyKind.MagicTablet => _settings.PickMagicTablets,
        AlchemyKind.AttrTablet => _settings.PickAttrTablets,
        AlchemyKind.MagicStone => _settings.PickMagicStones,
        AlchemyKind.AttrStone => _settings.PickAttrStones,
        AlchemyKind.ImmortalStone => _settings.PickImmortalStones,
        AlchemyKind.AstralStone => _settings.PickAstralStones,
        AlchemyKind.LuckStone => _settings.PickLuckStones,
        AlchemyKind.SteadyStone => _settings.PickSteadyStones,
        _ => _settings.PickOtherAlchemy,
    };

    internal void Tick()
    {
        if (!_active || Interlocked.Exchange(ref _ticking, 1) != 0) return;
        try
        {
            if (!_settings.Enabled || !_isConnected() || !_game.InGame) return;
            var me = _game.Me;
            if (me.UniqueId == 0 || !me.IsAlive) return;
            if (IsPaused?.Invoke() == true) return;

            long now = Environment.TickCount64;
            float range = Math.Max(5, _settings.RangeMeters);
            var drops = _game.GetEntitiesSnapshot(e => e.Kind == EntityKind.Item && e.Item != null);
            if (drops.Count == 0) { _charBusyUntil = 0; return; }

            var mePos = me.Position;
            var wanted = drops
                .Where(d => Matches(d))
                .Where(d => !mePos.IsValid || !d.Position.IsValid || mePos.DistanceTo(d.Position) <= range)
                .Where(d => !_attempts.TryGetValue(d.UniqueId, out int a) || a < 3)
                .OrderBy(d => mePos.IsValid && d.Position.IsValid ? mePos.DistanceTo(d.Position) : 0)
                .ToList();
            if (wanted.Count == 0) { _charBusyUntil = 0; return; }

            var pet = _game.FindMyPickupPet();
            bool bagFull = _game.FreeBagSlots() == 0;

            foreach (var drop in wanted)
            {
                bool isGold = drop.Item!.IsGold;
                if (!isGold && bagFull) continue;

                bool usePet = pet != null && (isGold ? _settings.GoldWithPet : _settings.ItemsWithPet);
                if (usePet)
                {
                    if (_petRequested.TryGetValue(drop.UniqueId, out long reqAt) && now - reqAt < 3000) continue;
                    _petRequested[drop.UniqueId] = now;
                    _attempts[drop.UniqueId] = _attempts.GetValueOrDefault(drop.UniqueId) + 1;
                    _send(GamePackets.PickupByPet(pet!.UniqueId, drop.UniqueId));
                    continue; // pet paralel toplar, sıradaki eşyaya geç
                }

                if (!_settings.PickWithCharacter) continue;
                if (now - _lastCharPickMs < 1200) return;

                _attempts[drop.UniqueId] = _attempts.GetValueOrDefault(drop.UniqueId) + 1;
                _send(GamePackets.PickupByCharacter(drop.UniqueId));
                _lastCharPickMs = now;
                _charBusyUntil = now + 2500;
                _log?.Invoke($"[Toplama] {drop.Name}{(isGold ? $" ({drop.GoldAmount} altın)" : "")} toplanıyor.");
                return;
            }

            if (_attempts.Count > 2000) _attempts.Clear();
            if (_petRequested.Count > 2000) _petRequested.Clear();
        }
        catch (Exception ex)
        {
            _log?.Invoke($"[Toplama] Hata: {ex.Message}");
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
