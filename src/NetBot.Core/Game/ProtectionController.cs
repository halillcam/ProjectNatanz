using NetBot.Core.Config;
using NetBot.Core.Network;

namespace NetBot.Core.Game;

/// <summary>
/// Koruma zamanlayıcısı: karakterin HP/MP yüzdesi belirlenen sınırın altına düştüğünde
/// veya kötü durum (BadStatus/debuff) oluştuğunda envanterdeki uygun slota 0x704C gönderir.
/// </summary>
public sealed class ProtectionController : IBotModule
{
    private const ushort ClientUseItem = 0x704C;
    private const int TickIntervalMs = 200;

    public string Name => "Koruma";
    public bool AlwaysActiveWhenConnected => true;

    private readonly GameState _game;
    private readonly ProtectionSettings _settings;
    private readonly Func<bool> _isConnected;
    private readonly Action<Packet> _sendToServer;
    private readonly Action<string>? _log;

    private readonly Timer _timer;
    private int _ticking;
    private long _lastHpMs;
    private long _lastMpMs;
    private long _lastVigorMs;
    private long _lastPillMs;

    public ProtectionController(
        GameState game,
        ProtectionSettings settings,
        Func<BotProxy?> getProxy,
        Action<string>? log = null)
        : this(game, settings, () => getProxy()?.Agent != null, p => getProxy()?.SendToServer(p), log)
    {
    }

    public ProtectionController(
        GameState game,
        ProtectionSettings settings,
        Func<bool> isConnected,
        Action<Packet> sendToServer,
        Action<string>? log = null)
    {
        _game = game;
        _settings = settings;
        _isConnected = isConnected;
        _sendToServer = sendToServer;
        _log = log;
        _timer = new Timer(_ => Tick(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Start() => _timer.Change(TickIntervalMs, TickIntervalMs);

    public void Stop() => _timer.Change(Timeout.Infinite, Timeout.Infinite);

    public void ResetCooldowns()
    {
        _lastHpMs = 0;
        _lastMpMs = 0;
        _lastVigorMs = 0;
        _lastPillMs = 0;
    }

    internal void Tick()
    {
        if (Interlocked.Exchange(ref _ticking, 1) != 0)
            return;

        try
        {
            if (!_isConnected()) return;

            var me = _game.Me;
            if (me.UniqueId == 0 || me.MaxHp == 0 || !me.IsAlive)
                return;

            long now = Environment.TickCount64;
            int cooldown = Math.Max(100, _settings.PotionCooldownMs);

            // 1. Vigor (HP veya MP eşiğinin altında)
            if (_settings.UseVigorPotion &&
                (me.HpPercent < _settings.VigorHpPercent || (me.MaxMp > 0 && me.MpPercent < _settings.VigorMpPercent)) &&
                now - _lastVigorMs >= cooldown)
            {
                if (TryUseConsumable(ConsumableKind.VigorPotion, $"Vigor (HP %{me.HpPercent}, MP %{me.MpPercent})"))
                    _lastVigorMs = now;
            }

            // 2. HP Pot
            if (_settings.UseHpPotion &&
                me.HpPercent < _settings.HpPotionPercent &&
                now - _lastHpMs >= cooldown)
            {
                if (TryUseConsumable(ConsumableKind.HpPotion, $"HP pot (HP %{me.HpPercent})"))
                    _lastHpMs = now;
            }

            // 3. MP Pot
            if (_settings.UseMpPotion &&
                me.MaxMp > 0 &&
                me.MpPercent < _settings.MpPotionPercent &&
                now - _lastMpMs >= cooldown)
            {
                if (TryUseConsumable(ConsumableKind.MpPotion, $"MP pot (MP %{me.MpPercent})"))
                    _lastMpMs = now;
            }

            // 4. Universal / Purification Pill (BadStatus / debuff)
            if (me.HasBadStatus && now - _lastPillMs >= cooldown)
            {
                bool used = false;
                if (_settings.UseUniversalPill)
                    used = TryUseConsumable(ConsumableKind.UniversalPill, $"Universal Pill (status=0x{me.BadStatus:X})");
                if (!used && _settings.UsePurificationPill)
                    used = TryUseConsumable(ConsumableKind.PurificationPill, $"Purification Pill (status=0x{me.BadStatus:X})");

                if (used)
                    _lastPillMs = now;
            }
        }
        catch (Exception ex)
        {
            _log?.Invoke($"[Koruma] Hata: {ex.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref _ticking, 0);
        }
    }

    private bool TryUseConsumable(ConsumableKind kind, string reason)
    {
        var item = _game.FindConsumable(kind);
        if (item?.Info == null) return false;

        var packet = new Packet(ClientUseItem, encrypted: true)
            .WriteByte(item.Slot)
            .WriteUShort(item.Info.UseTypeFlag);
        _sendToServer(packet);

        _log?.Invoke($"[Koruma] {reason} -> slot {item.Slot} ({item.Info.CodeName}, kalan ~{item.StackCount})");
        return true;
    }

    public void Dispose() => _timer.Dispose();
}
