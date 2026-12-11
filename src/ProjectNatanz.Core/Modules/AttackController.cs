using ProjectNatanz.Core.Config;
using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.Protocol;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Modules;

/// <summary>
/// mBot tarzı kesintisiz saldırı: kasılma alanındaki tüm moblara (Party/Unique filtreleri hariç) vurur.
/// Bir skill gönderildikten sonra sunucu yanıtı (0xB070) gelir gelmez sıradaki hazır skill gönderilir;
/// cooldown'daki skiller atlanır, hiçbiri hazır değilse normal vuruş yapılır.
/// Cooldown sunucunun kabul ettiği andan sayılır; reddedilen skill hazır sayılmaya devam eder.
/// El yakma (imbue) skili her saldırıdan önce aktif değilse yenilenir.
/// </summary>
public sealed class AttackController : IBotModule
{
    private const int TickIntervalMs = 60;
    private const int CastTimeoutMs = 1200;
    private const int StuckTargetMs = 15_000;

    private readonly GameState _game;
    private readonly AttackSettings _settings;
    private readonly Func<bool> _isConnected;
    private readonly Action<Packet> _send;
    private readonly Action<string>? _log;
    private readonly Timer _timer;
    /// <summary>Cooldown yalnızca sunucu skili kabul edince (0xB070) başlar: skillId → kabul anı.</summary>
    private readonly Dictionary<uint, long> _lastCastBySkill = new();
    /// <summary>Reddedilen / yanıtsız kalan skill: kısa süre sonra yeniden denenir (cooldown harcanmaz).</summary>
    private readonly Dictionary<uint, (long Until, int Failures)> _retryBySkill = new();
    private const int RetryStepMs = 250;
    private const int MaxRetryMs = 3000;
    private readonly Dictionary<uint, long> _blacklist = new();
    private readonly object _sync = new();
    private int _ticking;
    private bool _active;

    private uint _targetUid;
    private int _rotationIndex;
    private bool _castPending;
    private uint _pendingSkillId;
    private long _castSentMs, _resultMs, _lastNormalAttackMs, _lastZerkMs, _lastMoveMs, _lastProgressMs, _lastImbueMs;

    /// <summary>True döndüğünde saldırı bekler (karakterle toplama, şehir döngüsü).</summary>
    public Func<bool>? IsPaused { get; set; }

    public string Name => "Saldırı";
    public bool AlwaysActiveWhenConnected => false;

    public AttackController(GameState game, AttackSettings settings, Func<BotProxy?> getProxy, Action<string>? log = null)
    {
        _game = game;
        _settings = settings;
        _isConnected = () => getProxy()?.Agent != null;
        _send = p => getProxy()?.SendToServer(p);
        _log = log;
        _timer = new Timer(_ => Tick(), null, Timeout.Infinite, Timeout.Infinite);
        _game.MyActionResult += OnActionResult;
    }

    public void Start()
    {
        _active = true;
        _targetUid = 0;
        _castPending = false;
        _timer.Change(TickIntervalMs, TickIntervalMs);
    }

    public void Stop()
    {
        _active = false;
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
        _targetUid = 0;
        _castPending = false;
    }

    private void OnActionResult(bool ok, ushort error, uint skillId)
    {
        if (!_active) return;
        long now = Environment.TickCount64;
        lock (_sync)
        {
            if (ok)
            {
                _lastProgressMs = now;
                if (skillId != 0)
                {
                    // Geç gelen onaylar ve elle kullanılan skiller de cooldown'u başlatır.
                    _lastCastBySkill[skillId] = now;
                    _retryBySkill.Remove(skillId);
                }
                // Araya giren normal vuruş yanıtı bekleyen skili onaylamaz.
                if (_pendingSkillId != 0 && skillId != _pendingSkillId) return;
            }
            else if (_pendingSkillId != 0)
            {
                // Reddedilen skill (hedef öldü / önceki animasyon / MP / mesafe): cooldown başlamadı.
                DelayRetry(_pendingSkillId, now);
            }
            _castPending = false;
            _pendingSkillId = 0;
            _resultMs = now;
        }
        // Yanıt gelir gelmez sıradaki skill (mBot gibi bekleme yok).
        ThreadPool.QueueUserWorkItem(_ => Tick());
    }

    /// <summary>Art arda başarısız oldukça bekleme uzar (250 ms … 3 sn). <see cref="_sync"/> altında çağrılır.</summary>
    private void DelayRetry(uint skillId, long now)
    {
        int failures = _retryBySkill.TryGetValue(skillId, out var r) ? r.Failures + 1 : 1;
        _retryBySkill[skillId] = (now + Math.Min(MaxRetryMs, RetryStepMs * failures), failures);
    }

    public Position Center =>
        new(_settings.CenterXSector, _settings.CenterYSector, _settings.CenterX, _settings.CenterY, _settings.CenterZ);

    public bool IsInArea(Position pos)
    {
        var center = Center;
        if (!center.IsValid || !pos.IsValid) return true;
        return center.DistanceTo(pos) <= Math.Max(5, _settings.RadiusMeters);
    }

    private bool IsValidTarget(Entity e, long now)
    {
        if (!e.IsMob || e.IsDead) return false;
        if (_settings.IgnorePartyMobs && e.IsPartyMob) return false;
        if (_settings.IgnoreUniques && e.IsUnique) return false;
        if (_blacklist.TryGetValue(e.UniqueId, out long until) && until > now) return false;
        return IsInArea(e.Position);
    }

    private SkillInfo? Learned(uint id)
    {
        lock (_game.SkillsLock)
            return _game.LearnedSkills.TryGetValue(id, out var s) ? s : null;
    }

    private bool IsReady(uint id, SkillInfo skill, long now, long minCooldown)
    {
        lock (_sync)
        {
            if (_retryBySkill.TryGetValue(id, out var r) && now < r.Until) return false;
            return !_lastCastBySkill.TryGetValue(id, out long last) || now - last >= Math.Max(minCooldown, skill.CooldownMs);
        }
    }

    private void Cast(uint skillId, uint targetUid, long now)
    {
        lock (_sync)
        {
            _castPending = true;
            _pendingSkillId = skillId;
            _castSentMs = now;
        }
        _send(GamePackets.CastSkill(skillId, targetUid));
    }

    internal void Tick()
    {
        if (!_active || Interlocked.Exchange(ref _ticking, 1) != 0) return;
        try
        {
            if ((!_settings.Enabled && !_settings.UniqueAttackEnabled) || !_isConnected()) return;
            var me = _game.Me;
            if (me.UniqueId == 0 || !me.IsAlive || !_game.InGame) return;
            if (IsPaused?.Invoke() == true) return;

            long now = Environment.TickCount64;
            lock (_sync)
            {
                if (_castPending)
                {
                    if (now - _castSentMs < CastTimeoutMs) return;
                    if (_pendingSkillId != 0) DelayRetry(_pendingSkillId, now);
                    _pendingSkillId = 0;
                    _castPending = false;
                }
                if (now - _resultMs < Math.Max(0, _settings.AfterSkillDelayMs)) return;
            }

            // Seçili unique görünüyorsa her şeyden önceliklidir; yoksa normal kasılma.
            Entity? unique = FindWantedUnique(now);
            if (unique == null && !_settings.Enabled)
            {
                _targetUid = 0;
                return;
            }

            // 1. Süresi biten buff'lar (hedefsiz)
            foreach (uint buffId in _settings.BuffSkillIds.ToList())
            {
                var skill = Learned(buffId);
                if (skill == null || _game.HasActiveBuff(buffId) || !IsReady(buffId, skill, now, 3000)) continue;
                Cast(buffId, 0, now);
                _log?.Invoke($"[Saldırı] Buff: {skill.DisplayName}");
                return;
            }

            // 2. Hedef
            Entity? target = _targetUid != 0 ? _game.FindEntityById(_targetUid) : null;
            if (unique != null)
            {
                if (_targetUid != unique.UniqueId)
                {
                    _targetUid = unique.UniqueId;
                    _lastProgressMs = now;
                    _send(GamePackets.Select(unique.UniqueId));
                    _log?.Invoke($"[Saldırı] Unique saldırısı: {unique.Name}");
                }
                target = unique;
            }
            else if (target != null && !IsValidTarget(target, now)) target = null;
            if (target != null && now - _lastProgressMs > StuckTargetMs)
            {
                _blacklist[target.UniqueId] = now + 20_000;
                _log?.Invoke($"[Saldırı] {target.Name} 15 sn vurulamadı (engel/menzil), 20 sn atlanıyor.");
                target = null;
                unique = null;
            }

            if (target == null)
            {
                // Yalnızca unique saldırısı açıkken sıradan moblara vurulmaz.
                if (!_settings.Enabled)
                {
                    _targetUid = 0;
                    return;
                }
                target = FindNearestTarget(now);
                if (target == null)
                {
                    _targetUid = 0;
                    ReturnToCenterIfNeeded(now);
                    return;
                }
                _targetUid = target.UniqueId;
                _lastProgressMs = now;
                _send(GamePackets.Select(target.UniqueId));
            }

            // 3. Berserk
            if (me.Berserk >= 5 && now - _lastZerkMs > 3000 && ShouldZerk(target))
            {
                _send(GamePackets.Berserk());
                _lastZerkMs = now;
                _log?.Invoke($"[Saldırı] Berserk açıldı ({DescribeKind(target)}: {target.Name}).");
            }

            // 4. El yakma (imbue)
            uint imbueId = unique != null && _settings.UniqueImbueSkillId != 0
                ? _settings.UniqueImbueSkillId
                : _settings.ImbueSkillId;
            if (imbueId != 0 && now - _lastImbueMs > 800)
            {
                var imbue = Learned(imbueId);
                if (imbue != null && !_game.HasActiveBuff(imbue.Id) && IsReady(imbue.Id, imbue, now, 1000))
                {
                    _lastImbueMs = now;
                    Cast(imbue.Id, 0, now);
                    return;
                }
            }

            // 5. Saldırı skill rotasyonu (cooldown'da olmayan ilk skill)
            var attackIds = unique != null && _settings.UniqueAttackSkillIds.Count > 0
                ? _settings.UniqueAttackSkillIds.ToList()
                : _settings.AttackSkillIds.ToList();
            for (int i = 0; i < attackIds.Count; i++)
            {
                int idx = (_rotationIndex + i) % attackIds.Count;
                uint id = attackIds[idx];
                var skill = Learned(id);
                if (skill == null || !IsReady(id, skill, now, 300)) continue;

                Cast(id, target.UniqueId, now);
                _rotationIndex = (idx + 1) % attackIds.Count;
                return;
            }

            // 6. Hazır skill yoksa normal vuruş (oyun otomatik vurmaya devam eder)
            if (_settings.UseNormalAttackWhenNoSkill && now - _lastNormalAttackMs > 1500)
            {
                _send(GamePackets.Attack(target.UniqueId));
                _lastNormalAttackMs = now;
            }
        }
        catch (Exception ex)
        {
            _log?.Invoke($"[Saldırı] Hata: {ex.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref _ticking, 0);
        }
    }

    /// <summary>Unique saldırısı için seçilmiş, görüş mesafesindeki canlı unique (şu anki hedef öncelikli, sonra en yakın).</summary>
    private Entity? FindWantedUnique(long now)
    {
        if (!_settings.UniqueAttackEnabled || _settings.UniqueAttackNames.Count == 0) return null;
        var names = new HashSet<string>(_settings.UniqueAttackNames, StringComparer.OrdinalIgnoreCase);
        var found = _game.GetEntitiesSnapshot(e => e.IsUnique && !e.IsDead && names.Contains(e.Name) &&
            !(_blacklist.TryGetValue(e.UniqueId, out long until) && until > now));
        if (found.Count == 0) return null;
        var mePos = _game.Me.Position;
        return found.FirstOrDefault(e => e.UniqueId == _targetUid)
            ?? found.OrderBy(e => mePos.IsValid && e.Position.IsValid ? mePos.DistanceTo(e.Position) : float.MaxValue).First();
    }

    private Entity? FindNearestTarget(long now)
    {
        var mePos = _game.Me.Position;
        var candidates = _game.GetEntitiesSnapshot(e => IsValidTarget(e, now));
        if (candidates.Count == 0) return null;
        if (!mePos.IsValid) return candidates[0];
        return candidates.OrderBy(e => e.Position.IsValid ? mePos.DistanceTo(e.Position) : float.MaxValue).First();
    }

    private void ReturnToCenterIfNeeded(long now)
    {
        if (!_settings.ReturnToCenterWhenIdle) return;
        var center = Center;
        var me = _game.Me.Position;
        if (!center.IsValid || !me.IsValid || now - _lastMoveMs < 3000) return;
        if (center.DistanceTo(me) <= Math.Max(5, _settings.RadiusMeters) * 0.5f) return;
        if (center.DistanceTo(me) > 1500) return; // farklı bölgedeyiz (şehir vb.)
        _send(GamePackets.Move(center));
        _lastMoveMs = now;
    }

    private bool ShouldZerk(Entity t)
    {
        if (t.IsUnique) return _settings.ZerkOnUnique;
        if (t.IsPartyMob) return _settings.ZerkOnPartyMob;
        if (t.IsGiant) return _settings.ZerkOnGiant;
        return _settings.ZerkOnGeneral;
    }

    private static string DescribeKind(Entity t) =>
        t.IsUnique ? "Unique" : t.IsPartyMob ? "Party Mob" : t.IsGiant ? "Giant" : "Genel Mob";

    public void Dispose()
    {
        Stop();
        _game.MyActionResult -= OnActionResult;
        _timer.Dispose();
    }
}
