using ProjectNatanz.Core.Config;
using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.Platform;
using ProjectNatanz.Core.State;
using static ProjectNatanz.Core.Protocol.AgentOpcodes;

namespace ProjectNatanz.Core.Modules;

/// <summary>
/// Koruma zamanlayıcısı:
///  - Karakterin HP/MP yüzdesi sınırın altına düştüğünde veya kötü durum (BadStatus) oluştuğunda
///    ayarlanabilir gecikme + rastgele sapma (jitter) sonrasında 0x704C gönderir.
///  - Başka bir oyuncu karakterimize saldırdığında (0xB070/0xB071) sesli uyarı çalar.
/// </summary>
public sealed class ProtectionController : IBotModule
{
    private const int TickIntervalMs = 50;
    private const int AlertCooldownMs = 3000;

    public string Name => "Koruma";
    public bool AlwaysActiveWhenConnected => true;

    private readonly GameState _game;
    private readonly ProtectionSettings _settings;
    private readonly Func<bool> _isConnected;
    private readonly Action<Packet> _sendToServer;
    private readonly AlertSoundPlayer _soundPlayer;
    private readonly Action<string>? _log;

    private readonly Timer _timer;
    private int _ticking;
    private bool _running;

    private long _lastHpMs, _pendingHpDueMs;
    private long _lastMpMs, _pendingMpDueMs;
    private long _lastVigorMs, _pendingVigorDueMs;
    private long _lastPillMs, _pendingPillDueMs;
    private long _lastAlertMs;

    public ProtectionController(
        GameState game,
        ProtectionSettings settings,
        Func<BotProxy?> getProxy,
        AlertSoundPlayer soundPlayer,
        Action<string>? log = null)
        : this(game, settings, () => getProxy()?.Agent != null, p => getProxy()?.SendToServer(p), soundPlayer, log)
    {
    }

    public ProtectionController(
        GameState game,
        ProtectionSettings settings,
        Func<bool> isConnected,
        Action<Packet> sendToServer,
        AlertSoundPlayer soundPlayer,
        Action<string>? log = null)
    {
        _game = game;
        _settings = settings;
        _isConnected = isConnected;
        _sendToServer = sendToServer;
        _soundPlayer = soundPlayer;
        _log = log;
        _timer = new Timer(_ => Tick(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Start()
    {
        if (_running) return;
        _running = true;
        _game.EntityTargeted += OnEntityTargeted;
        _timer.Change(TickIntervalMs, TickIntervalMs);
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        _game.EntityTargeted -= OnEntityTargeted;
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
        ResetCooldowns();
    }

    public void ResetCooldowns()
    {
        _lastHpMs = _pendingHpDueMs = 0;
        _lastMpMs = _pendingMpDueMs = 0;
        _lastVigorMs = _pendingVigorDueMs = 0;
        _lastPillMs = _pendingPillDueMs = 0;
        _lastAlertMs = 0;
    }

    private void OnEntityTargeted(uint casterUid, uint targetUid, bool friendly)
    {
        // Buff / heal / res, kimden gelirse gelsin saldırı değildir.
        if (friendly || !_running || !_settings.AlertOnPlayerAttack || !_isConnected())
            return;

        if (_game.Me.UniqueId == 0 || targetUid != _game.Me.UniqueId || casterUid == _game.Me.UniqueId)
            return;

        var attacker = _game.FindEntityById(casterUid);
        if (attacker == null || !attacker.IsPlayer)
            return; // Mob saldırılarında çalma

        if (_game.IsPartyMember(attacker.Name))
            return; // Parti üyeleri için uyarı yok

        long now = Environment.TickCount64;
        if (now - _lastAlertMs < AlertCooldownMs)
            return;
        _lastAlertMs = now;

        _log?.Invoke($"[Uyarı] Oyuncu saldırısı tespit edildi: {attacker.Name} (UID 0x{casterUid:X8})!");
        _soundPlayer.Play(_settings.PlayerAttackSoundPath, _settings.AlertVolumePercent, AlertSound.PlayerAttack);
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

            // 1. Vigor
            bool vigorHp = _settings.VigorForHp && me.HpPercent < _settings.VigorHpPercent;
            bool vigorMp = _settings.VigorForMp && me.MaxMp > 0 && me.MpPercent < _settings.VigorMpPercent;
            bool needVigor = _settings.UseVigorPotion && (vigorHp || vigorMp);
            ProcessDelayedUse(needVigor, now, cooldown, ref _lastVigorMs, ref _pendingVigorDueMs,
                () => TryUseConsumable(ConsumableKind.VigorPotion, $"Vigor (HP %{me.HpPercent}, MP %{me.MpPercent})", _settings.VigorPotionItemId));

            // 2. HP Pot
            bool needHp = _settings.UseHpPotion && me.HpPercent < _settings.HpPotionPercent;
            ProcessDelayedUse(needHp, now, cooldown, ref _lastHpMs, ref _pendingHpDueMs,
                () => TryUseConsumable(ConsumableKind.HpPotion, $"HP pot (HP %{me.HpPercent})", _settings.HpPotionItemId));

            // 3. MP Pot
            bool needMp = _settings.UseMpPotion && me.MaxMp > 0 && me.MpPercent < _settings.MpPotionPercent;
            ProcessDelayedUse(needMp, now, cooldown, ref _lastMpMs, ref _pendingMpDueMs,
                () => TryUseConsumable(ConsumableKind.MpPotion, $"MP pot (MP %{me.MpPercent})", _settings.MpPotionItemId));

            // 4. Universal / Purification Pill
            bool needPill = me.HasBadStatus && (_settings.UseUniversalPill || _settings.UsePurificationPill);
            ProcessDelayedUse(needPill, now, cooldown, ref _lastPillMs, ref _pendingPillDueMs, () =>
            {
                bool used = false;
                if (_settings.UseUniversalPill)
                    used = TryUseConsumable(ConsumableKind.UniversalPill, $"Universal Pill (status=0x{me.BadStatus:X})");
                if (!used && _settings.UsePurificationPill)
                    used = TryUseConsumable(ConsumableKind.PurificationPill, $"Purification Pill (status=0x{me.BadStatus:X})");
                return used;
            });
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

    private void ProcessDelayedUse(
        bool conditionMet,
        long now,
        int cooldown,
        ref long lastUseMs,
        ref long pendingDueMs,
        Func<bool> execute)
    {
        if (!conditionMet)
        {
            pendingDueMs = 0;
            return;
        }

        if (now - lastUseMs < cooldown)
            return;

        if (pendingDueMs == 0)
        {
            int baseDelay = Math.Max(0, _settings.UseDelayMs);
            int jitter = Math.Max(0, _settings.UseDelayJitterMs);
            int totalDelay = baseDelay + (jitter > 0 ? Random.Shared.Next(0, jitter + 1) : 0);
            if (totalDelay > 0)
            {
                pendingDueMs = now + totalDelay;
                return;
            }
        }
        else if (now < pendingDueMs)
        {
            return;
        }

        pendingDueMs = 0;
        if (execute())
            lastUseMs = now;
    }

    private bool TryUseConsumable(ConsumableKind kind, string reason, uint preferredRefItemId = 0)
    {
        var item = _game.FindConsumable(kind, preferredRefItemId);
        if (item?.Info == null) return false;

        var packet = new Packet(ClientUseItem, encrypted: true)
            .WriteByte(item.Slot)
            .WriteUShort(item.Info.UseTypeFlag);
        _sendToServer(packet);

        _log?.Invoke($"[Koruma] {reason} -> slot {item.Slot} ({item.Info.CodeName}, kalan ~{item.StackCount})");
        return true;
    }

    public void Dispose()
    {
        Stop();
        _timer.Dispose();
    }
}
