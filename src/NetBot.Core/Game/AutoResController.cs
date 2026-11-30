using NetBot.Core.Config;
using NetBot.Core.Network;

namespace NetBot.Core.Game;

/// <summary>
/// Otomatik Res (Force / Cleric) modülü.
/// Bot aktifken partide ölen üyeleri menzil içindeyse seçip (0x7045) seçili Res skillini (0x7074) kullanır.
/// </summary>
public sealed class AutoResController : IBotModule
{
    private const ushort ClientSelectTarget = 0x7045;
    private const ushort ClientActionCommand = 0x7074;
    private const int TickIntervalMs = 500;

    private readonly GameState _game;
    private readonly PartyCommandSettings _settings;
    private readonly Func<bool> _isConnected;
    private readonly Action<Packet> _sendToServer;
    private readonly Action<string>? _log;

    private readonly Timer _timer;
    private int _ticking;
    private bool _active;
    private long _lastCastMs;

    public string Name => "Otomatik Res";
    public bool AlwaysActiveWhenConnected => false;

    public AutoResController(
        GameState game,
        PartyCommandSettings settings,
        Func<BotProxy?> getProxy,
        Action<string>? log = null)
        : this(game, settings, () => getProxy()?.Agent != null, p => getProxy()?.SendToServer(p), log)
    {
    }

    public AutoResController(
        GameState game,
        PartyCommandSettings settings,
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
        if (!_active || Interlocked.Exchange(ref _ticking, 1) != 0)
            return;

        try
        {
            if (!_settings.AutoResEnabled || !_isConnected())
                return;

            var me = _game.Me;
            if (me.UniqueId == 0 || !me.IsAlive)
                return;

            var resSkill = ResolveSelectedSkill();
            if (resSkill == null)
                return;

            long now = Environment.TickCount64;
            long cooldown = Math.Max(3000, resSkill.CooldownMs);
            if (now - _lastCastMs < cooldown)
                return;

            Entity? deadAlly = FindDeadPartyMemberInRange();
            if (deadAlly == null)
                return;

            if (resSkill.IsGroupRes)
            {
                _sendToServer(new Packet(ClientActionCommand)
                    .WriteByte(1)
                    .WriteByte(4)
                    .WriteUInt(resSkill.Id)
                    .WriteByte(0));
            }
            else
            {
                _sendToServer(new Packet(ClientSelectTarget).WriteUInt(deadAlly.UniqueId));
                _sendToServer(new Packet(ClientActionCommand)
                    .WriteByte(1)
                    .WriteByte(4)
                    .WriteUInt(resSkill.Id)
                    .WriteByte(1)
                    .WriteUInt(deadAlly.UniqueId));
            }

            _lastCastMs = now;
            _log?.Invoke($"[Otomatik Res] {deadAlly.Name} canlandırılıyor ({resSkill.DisplayName})");
        }
        catch (Exception ex)
        {
            _log?.Invoke($"[Otomatik Res] Hata: {ex.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref _ticking, 0);
        }
    }

    private SkillInfo? ResolveSelectedSkill()
    {
        var learned = _game.GetLearnedResSkillsSnapshot();
        var catalog = _game.GetCatalogResSkillsSnapshot();

        if (_settings.SelectedResSkillId != 0)
        {
            var chosen = learned.FirstOrDefault(s => s.Id == _settings.SelectedResSkillId)
                         ?? catalog.FirstOrDefault(s => s.Id == _settings.SelectedResSkillId);
            if (chosen != null) return chosen;

            return new SkillInfo(
                _settings.SelectedResSkillId,
                $"RES_{_settings.SelectedResSkillId}",
                4000,
                IsResSkill: true,
                IsGroupRes: false,
                LocalizedName: "Seçili Res Skili");
        }

        if (learned.Count > 0)
            return learned[^1];

        if (catalog.Count > 0)
            return catalog[0];

        return null;
    }

    private Entity? FindDeadPartyMemberInRange()
    {
        var partyNames = _game.GetPartySnapshot()
            .Select(m => m.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (partyNames.Count == 0)
            return null;

        int maxRange = Math.Max(5, _settings.ResRangeMeters);
        var me = _game.Me;

        lock (_game.EntitiesLock)
        {
            foreach (var ent in _game.Entities.Values)
            {
                if (!ent.IsPlayer || !ent.IsDead) continue;
                if (ent.UniqueId == me.UniqueId) continue;
                if (!partyNames.Contains(ent.Name)) continue;

                if (me.Position.IsValid && ent.Position.IsValid &&
                    me.Position.DistanceTo(ent.Position) > maxRange)
                    continue;

                return ent;
            }
        }

        return null;
    }

    public void Dispose()
    {
        Stop();
        _timer.Dispose();
    }
}
