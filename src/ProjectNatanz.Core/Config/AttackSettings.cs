namespace ProjectNatanz.Core.Config;

/// <summary>Kasılma alanı ve saldırı ayarları.</summary>
public sealed class AttackSettings
{
    public bool Enabled { get; set; } = true;
    /// <summary>Kasılma alanı merkezi (bölge + bölge içi koordinat).</summary>
    public byte CenterXSector { get; set; }
    public byte CenterYSector { get; set; }
    public float CenterX { get; set; }
    public float CenterY { get; set; }
    public float CenterZ { get; set; }
    /// <summary>Kasılma alanı yarıçapı (metre).</summary>
    public int RadiusMeters { get; set; } = 50;
    /// <summary>Saldırılacak mob temel isimleri (Champion/Giant/General varyantları dahil).</summary>
    public List<string> TargetMobNames { get; set; } = new();
    /// <summary>Liste boşsa alandaki tüm moblara saldır.</summary>
    public bool AttackAllWhenListEmpty { get; set; } = false;
    public bool IgnorePartyMobs { get; set; } = true;
    public bool IgnoreUniques { get; set; } = false;
    public List<uint> BuffSkillIds { get; set; } = new();
    public List<uint> AttackSkillIds { get; set; } = new();
    /// <summary>Sunucu skill yanıtından sonra sıradaki skile geçmeden önce ek bekleme (ms, 0 = hiç).</summary>
    public int AfterSkillDelayMs { get; set; } = 50;
    /// <summary>El yakma (imbue) skili (0 = kullanma).</summary>
    public uint ImbueSkillId { get; set; }
    public bool UseNormalAttackWhenNoSkill { get; set; } = true;
    public bool ZerkOnGeneral { get; set; } = false;
    public bool ZerkOnGiant { get; set; } = true;
    public bool ZerkOnPartyMob { get; set; } = true;
    public bool ZerkOnUnique { get; set; } = true;
    public bool ReturnToCenterWhenIdle { get; set; } = true;
    /// <summary>Seçili unique görüş mesafesine girince mevcut hedefi bırakıp ona saldır.</summary>
    public bool UniqueAttackEnabled { get; set; }
    public List<string> UniqueAttackNames { get; set; } = new();
    /// <summary>Uniqueye kullanılacak skiller; boşsa normal saldırı skilleri.</summary>
    public List<uint> UniqueAttackSkillIds { get; set; } = new();
    /// <summary>Uniqueye vururken kullanılacak el yakma (0 = normal el yakma ile aynı).</summary>
    public uint UniqueImbueSkillId { get; set; }
}
