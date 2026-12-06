using ProjectNatanz.Core.Config;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Modules.Targeting;

public enum EnemyMode { Auto, Ftw, Event, General }

/// <summary>
/// Rakip tanımı: FTW = kendi guild'imiz dışındaki herkes; Event = pelerin (takım) rengi bizimkinden farklı olan
/// (herkesin pelerini aynıysa, ör. 5: pelerinli ve partimiz dışındaki herkes);
/// Genel = partimiz dışındaki herkes. Otomatik: kendi pelerinimiz varsa Event, bölge adı kale ise FTW, değilse Genel.
/// </summary>
public static class EnemyRules
{
    public const long ProtectionTimeoutFtwMs = 10_000;
    public const long ProtectionTimeoutOtherMs = 6_500;

    public static EnemyMode Parse(string? text) =>
        Enum.TryParse(text, true, out EnemyMode m) ? m : EnemyMode.Auto;

    public static EnemyMode Resolve(EnemyMode configured, byte myCape, string? regionName)
    {
        if (configured != EnemyMode.Auto) return configured;
        if (myCape != 0) return EnemyMode.Event;
        if (regionName != null && regionName.Contains("Fortress", StringComparison.OrdinalIgnoreCase))
            return EnemyMode.Ftw;
        return EnemyMode.General;
    }

    /// <summary>Takım renkli event pelerini: 1 = kırmızı, 3 = mavi. Diğer değerler (ör. 5, herkes aynı) takımsız: parti esas alınır.</summary>
    public static bool IsTeamColor(byte cape) => cape is 1 or 3;

    public static bool IsEventBot(Entity e) =>
        e.Name.StartsWith("exsrobots", StringComparison.OrdinalIgnoreCase);

    public static bool IsEnemy(Entity e, EnemyMode mode, byte myCape, SmartTargetSettings s, Func<string, bool> isPartyMember)
    {
        if (!e.IsPlayer || IsEventBot(e)) return false;
        return mode switch
        {
            EnemyMode.Event when IsTeamColor(myCape) => e.PvpCape != 0 && e.PvpCape != myCape,
            EnemyMode.Event => e.PvpCape != 0 && !isPartyMember(e.Name),
            EnemyMode.Ftw when s.MyGuildName.Trim().Length > 0 =>
                !e.GuildName.Equals(s.MyGuildName.Trim(), StringComparison.OrdinalIgnoreCase) && !isPartyMember(e.Name),
            _ => !isPartyMember(e.Name),
        };
    }

    /// <summary>Koruma (dokunulmazlık) hâlâ sürüyor mu; bitiş paketi kaçarsa zaman aşımıyla düşer.</summary>
    public static bool IsProtected(Entity e, EnemyMode mode, long nowMs)
    {
        if (!e.IsProtected) return false;
        long timeout = mode == EnemyMode.Ftw ? ProtectionTimeoutFtwMs : ProtectionTimeoutOtherMs;
        return nowMs - e.ProtectedSinceMs < timeout;
    }
}
