using ProjectNatanz.Core.Config;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Modules.Targeting;

/// <summary>Uygun rakip ve öncelik sınıfı (0 = buff'sız, önce; 1 = buff'lı).</summary>
public sealed record TargetCandidate(Entity Entity, int PriorityClass, float Distance);

/// <summary>
/// Ortak aday motoru (Akıllı tuş, ileride Alan / Buff modları): rakip takım, korumada olmayan, menzilde,
/// sıralama = buff'sız önce → düşük can % (biliniyorsa) → en yakın. Mevcut hedef aynı öncelik sınıfındaysa korunur.
/// FTW: herkes seçilebilir, Bless'sizler önce. Diğer modlar: yalnız Bless'siz ve Earth Fence'sizler seçilir
/// (yoksa seçim kullanıcıya kalır).
/// </summary>
public sealed class TargetCandidateEngine
{
    public const int MaxKeyRangeMeters = 100;
    public const int MaxAreaRangeMeters = 50;

    private readonly GameState _game;
    private readonly SmartTargetSettings _settings;
    private readonly Func<string?> _regionName;
    private readonly Func<long> _clock;

    public TargetCandidateEngine(GameState game, SmartTargetSettings settings, Func<string?> regionName, Func<long>? clock = null)
    {
        _game = game;
        _settings = settings;
        _regionName = regionName;
        _clock = clock ?? (() => Environment.TickCount64);
    }

    public EnemyMode CurrentMode =>
        EnemyRules.Resolve(EnemyRules.Parse(_settings.EnemyMode), _game.Me.PvpCape, _regionName());

    /// <summary>Menzildeki uygun rakipler, öncelik sırasıyla.</summary>
    public List<TargetCandidate> Rank(float rangeMeters)
    {
        var mode = CurrentMode;
        long now = _clock();
        byte myCape = _game.Me.PvpCape;
        var me = _game.Me.LivePosition;
        var list = new List<TargetCandidate>();
        foreach (var e in _game.GetPlayersSnapshot())
        {
            if (e.IsDead || e.IsGmFlagged || e.UniqueId == _game.Me.UniqueId) continue;
            if (!EnemyRules.IsEnemy(e, mode, myCape, _settings, _game.IsPartyMember)) continue;
            if (EnemyRules.IsProtected(e, mode, now)) continue;
            float dist = me.IsValid && e.Position.IsValid ? me.DistanceTo(e.Position) : float.MaxValue;
            if (dist > rangeMeters) continue;
            list.Add(new TargetCandidate(e, PriorityClass(e, mode), dist));
        }
        bool useHp = list.TrueForAll(c => c.Entity.HpPercent.HasValue);
        list.Sort((a, b) => Compare(a, b, useHp));
        return list;
    }

    /// <summary>En iyi hedef uid'si (yoksa 0). Mevcut hedef hâlâ uygunsa ve aynı öncelik sınıfındaysa değişmez.</summary>
    public uint PickBest(uint currentUid, float rangeMeters)
    {
        var ranked = Rank(rangeMeters);
        if (CurrentMode != EnemyMode.Ftw)
            ranked.RemoveAll(c => c.PriorityClass != 0);
        if (ranked.Count == 0) return 0;
        var best = ranked[0];
        var current = ranked.Find(c => c.Entity.UniqueId == currentUid);
        if (current != null && current.PriorityClass <= best.PriorityClass)
            return currentUid;
        return best.Entity.UniqueId;
    }

    /// <summary>0 = buff'sız (öncelikli), 1 = Bless'i var (FTW dışında Earth Fence'i de sayılır).</summary>
    public int PriorityClass(Entity e, EnemyMode mode)
    {
        if (_game.PlayerHasBuff(e, FocusSkills.IsBless)) return 1;
        if (mode != EnemyMode.Ftw && _game.PlayerHasBuff(e, FocusSkills.IsEarthFence)) return 1;
        return 0;
    }

    /// <summary>Fareyle seçilen hedef kilitlenebilir mi: menzildeki canlı rakip oyuncu.</summary>
    public bool IsLockable(uint uid, float rangeMeters)
    {
        var e = _game.FindEntityById(uid);
        if (e == null || e.IsDead || !EnemyRules.IsEnemy(e, CurrentMode, _game.Me.PvpCape, _settings, _game.IsPartyMember))
            return false;
        return InRange(e, rangeMeters);
    }

    /// <summary>Kilit sürüyor mu: hedef görünür, kilitten sonra ölmemiş ve menzilde.</summary>
    public bool IsLockValid(uint uid, long lockedAtMs, float rangeMeters)
    {
        var e = _game.FindEntityById(uid);
        return e != null && !e.IsDead && e.DiedAtMs < lockedAtMs && InRange(e, rangeMeters);
    }

    public long Now => _clock();

    private bool InRange(Entity e, float rangeMeters)
    {
        var me = _game.Me.LivePosition;
        return me.IsValid && e.Position.IsValid && me.DistanceTo(e.Position) <= rangeMeters;
    }

    private static int Compare(TargetCandidate a, TargetCandidate b, bool useHp)
    {
        int c = a.PriorityClass.CompareTo(b.PriorityClass);
        if (c != 0) return c;
        if (useHp)
        {
            c = a.Entity.HpPercent!.Value.CompareTo(b.Entity.HpPercent!.Value);
            if (c != 0) return c;
        }
        return a.Distance.CompareTo(b.Distance);
    }
}
