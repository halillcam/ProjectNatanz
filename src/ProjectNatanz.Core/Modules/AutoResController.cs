using ProjectNatanz.Core.Config;
using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.Protocol;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Modules;

/// <summary>
/// Otomatik Res (Force / Cleric) modülü.
/// Bot aktifken partide ölen üyeleri menzil içindeyse seçip (0x7045) seçili Res skillini (0x7074) kullanır.
/// </summary>
public sealed class AutoResController : IBotModule
{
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
    private long _lastMoveMs;
    private volatile bool _awaitingResult;
    /// <summary>Res listesinde olmadığı için atlandığı loglanan ölü üyeler (her ölüm için tek log).</summary>
    private HashSet<uint> _skipLogged = new();
    /// <summary>Son taramada menzildeki, res listesinde olmayan ölü üye sayısı.</summary>
    private int _unlistedDeadInRange;

    public string Name => "Otomatik Res";
    /// <summary>Parti & CMD bölümünün parçası: Botu Başlat/Durdur'dan bağımsız, oyuna bağlıyken hep çalışır.</summary>
    public bool AlwaysActiveWhenConnected => true;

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
        _game.MyActionResult += OnActionResult;
    }

    private void OnActionResult(bool ok, ushort error, uint skillId)
    {
        if (!_awaitingResult) return;
        _awaitingResult = false;
        if (!ok)
        {
            _log?.Invoke($"[Otomatik Res] Sunucu Res skilini reddetti (hata 0x{error:X4}). Skill seviyesi açık değilse listeden açık olan seviyeyi seçin veya skili oyunda bir kez elle kullanın.");
            _lastCastMs = Environment.TickCount64 - 2000; // kısa sürede tekrar dene
        }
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

            // Grup Res menzildeki herkesi kaldırır: listede olmayan ölü varsa kullanılmaz.
            if (resSkill.IsGroupRes && _unlistedDeadInRange > 0)
                return;

            bool targeted = resSkill.RequiresTarget && !resSkill.IsGroupRes;
            if (targeted)
            {
                // Tekli Res (Soul/Ghost/Spirit/Return/Godly Rebirth Art, Cleric Rebirth) skill menzili: 150 birim = 15 m.
                float castRange = resSkill.RangeUnits > 0 ? resSkill.RangeUnits / 10f : 15f;
                if (me.Position.IsValid && deadAlly.Position.IsValid)
                {
                    float dist = me.Position.DistanceTo(deadAlly.Position);
                    if (dist > castRange - 1f)
                    {
                        if (now - _lastMoveMs > 1500)
                        {
                            _sendToServer(GamePackets.Move(GamePackets.PointTowards(me.Position, deadAlly.Position, Math.Max(2f, castRange - 4f))));
                            _lastMoveMs = now;
                            _log?.Invoke($"[Otomatik Res] {deadAlly.Name} {dist:0} m uzakta, Res menziline ({castRange:0} m) yürünüyor.");
                        }
                        return;
                    }
                }

                _sendToServer(GamePackets.Select(deadAlly.UniqueId));
                _sendToServer(GamePackets.CastSkill(resSkill.Id, deadAlly.UniqueId));
            }
            else
            {
                _sendToServer(GamePackets.CastSkill(resSkill.Id, 0));
            }

            _awaitingResult = true;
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
            var chosen = learned.FirstOrDefault(s => s.Id == _settings.SelectedResSkillId);
            if (chosen != null) return chosen;

            // Katalogdan (sunucudaki en yüksek seviye) seçildiyse karakterin açık olan aynı aile seviyesini kullan.
            var fromCatalog = catalog.FirstOrDefault(s => s.Id == _settings.SelectedResSkillId);
            if (fromCatalog != null)
            {
                var sameFamily = learned
                    .Where(s => s.FamilyKey.Equals(fromCatalog.FamilyKey, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(s => s.Id)
                    .FirstOrDefault();
                return sameFamily ?? fromCatalog;
            }

            return new SkillInfo(
                _settings.SelectedResSkillId,
                $"RES_{_settings.SelectedResSkillId}",
                4000,
                IsResSkill: true,
                IsGroupRes: false,
                LocalizedName: "Seçili Res Skili");
        }

        // Yalnızca karakterde açık olan Res skilleri kullanılır; tekli Res (Godly Rebirth Art vb.) önceliklidir.
        if (learned.Count > 0)
            return learned.OrderBy(s => s.IsGroupRes).ThenByDescending(s => s.Id).First();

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
        Entity? found = null;
        var skipped = new List<Entity>();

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

                if (!ResTargetFilter.IsAssigned(ent.Name, _settings))
                {
                    skipped.Add(ent);
                    continue;
                }

                found ??= ent; // atlananları da toplamak için döngü sürer
            }
        }

        _unlistedDeadInRange = skipped.Count;
        LogSkippedOncePerDeath(skipped);
        return found;
    }

    /// <summary>Listede olmayan ölü üyeyi her ölüm için yalnızca bir kez loglar (dirilince / menzilden çıkınca sıfırlanır).</summary>
    private void LogSkippedOncePerDeath(List<Entity> skipped)
    {
        var current = new HashSet<uint>();
        foreach (var ent in skipped)
        {
            current.Add(ent.UniqueId);
            if (!_skipLogged.Contains(ent.UniqueId))
                _log?.Invoke($"[Otomatik Res] {ent.Name} res listende olmadığı için reslenmiyor (başka res'çiye bırakıldı).");
        }
        _skipLogged = current;
    }

    public void Dispose()
    {
        Stop();
        _game.MyActionResult -= OnActionResult;
        _timer.Dispose();
    }
}
