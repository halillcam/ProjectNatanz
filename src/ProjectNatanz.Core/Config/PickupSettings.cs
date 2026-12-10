using ProjectNatanz.Core.Data;

namespace ProjectNatanz.Core.Config;

/// <summary>Bir ekipman grubunun (ör. CH Silah/Kalkan) kendi toplama ayarları.</summary>
public sealed class GearGroupSettings
{
    public string Id { get; set; } = "";
    /// <summary>Toplanacak tür anahtarları (<see cref="GearCatalog"/>).</summary>
    public List<string> Types { get; set; } = new();
    /// <summary>Seçili dereceler (1..13). Normal ekipman yalnızca bu derecelerde toplanır.</summary>
    public List<int> Degrees { get; set; } = new();
    public bool SealOfStar { get; set; } = true;
    public bool SealOfMoon { get; set; } = true;
    public bool SealOfSun { get; set; } = true;
    /// <summary>Normal (SOX olmayan) ekipman.</summary>
    public bool Clean { get; set; }
    /// <summary>Açıksa SOX eşyalar da yalnızca seçili derecelerde toplanır; kapalıysa her derecede.</summary>
    public bool SoxByDegree { get; set; }
}

/// <summary>Eşya toplama filtresi ve şehir/banka/tamir döngüsü.</summary>
public sealed class PickupSettings
{
    public const int CurrentSchema = 1;

    public bool Enabled { get; set; } = false;

    /// <summary>0 = v2.2.5 ve öncesi (tek SOX/derece ayarı); <see cref="EnsureMigrated"/> gruplara çevirir.</summary>
    public int Schema { get; set; }
    public List<GearGroupSettings> GearGroups { get; set; } = new();

    public bool PickMagicTablets { get; set; } = true;
    public bool PickAttrTablets { get; set; } = true;
    public bool PickMagicStones { get; set; } = true;
    public bool PickAttrStones { get; set; } = true;
    public bool PickImmortalStones { get; set; } = true;
    public bool PickAstralStones { get; set; } = true;
    public bool PickLuckStones { get; set; } = true;
    public bool PickSteadyStones { get; set; } = true;
    public bool PickOtherAlchemy { get; set; } = true;
    /// <summary>Tablet / taş dereceleri; boşsa hepsi.</summary>
    public List<int> AlchemyDegrees { get; set; } = new();

    // v2.2.5 alanları: yalnızca eski ayar dosyalarından geçiş için okunur.
    public bool PickSealOfStar { get; set; } = true;
    public bool PickSealOfMoon { get; set; } = true;
    public bool PickSealOfSun { get; set; } = true;
    public bool PickNormalEquipment { get; set; } = true;
    public List<int> Degrees { get; set; } = new();
    public bool PickTablets { get; set; } = true;

    public bool PickElixirs { get; set; } = true;
    public bool PickGold { get; set; } = true;
    public bool PickAmmo { get; set; } = false;
    public bool PickQuestItems { get; set; } = true;
    public bool PickPotions { get; set; } = false;
    /// <summary>Toplama menzili (metre).</summary>
    public int RangeMeters { get; set; } = 40;
    public bool ItemsWithPet { get; set; } = true;
    public bool GoldWithPet { get; set; } = true;
    public bool PickWithCharacter { get; set; } = true;
    public bool TownWhenInventoryFull { get; set; } = false;
    /// <summary>Çantada bu kadar veya daha az boş slot kalınca şehre dön.</summary>
    public int FreeSlotThreshold { get; set; } = 2;
    public bool StoreToBank { get; set; } = true;
    public bool TownWhenWeaponBroken { get; set; } = false;
    /// <summary>Silah dayanıklılığı bu değerin altına inince şehre dön.</summary>
    public int DurabilityThreshold { get; set; } = 5;
    public bool RepairInTown { get; set; } = true;

    public GearGroupSettings Group(string id)
    {
        var group = GearGroups.FirstOrDefault(g => g.Id == id);
        if (group == null)
        {
            group = new GearGroupSettings { Id = id };
            GearGroups.Add(group);
        }
        return group;
    }

    /// <summary>Eski tek ayarı tüm gruplara kopyalar (davranış aynı kalır), sonra eksik grupları ekler.</summary>
    public void EnsureMigrated()
    {
        if (Schema < CurrentSchema)
        {
            GearGroups = GearCatalog.Groups.Select(def => new GearGroupSettings
            {
                Id = def.Id,
                Types = def.Types.Select(t => t.Key).ToList(),
                Degrees = Degrees.ToList(),
                SealOfStar = PickSealOfStar,
                SealOfMoon = PickSealOfMoon,
                SealOfSun = PickSealOfSun,
                Clean = PickNormalEquipment && Degrees.Count > 0,
            }).ToList();
            PickMagicTablets = PickAttrTablets = PickMagicStones = PickAttrStones = PickTablets;
            PickImmortalStones = PickAstralStones = PickLuckStones = PickSteadyStones = PickOtherAlchemy = PickTablets;
            AlchemyDegrees = Degrees.ToList();
            Schema = CurrentSchema;
        }
        foreach (var def in GearCatalog.Groups)
            Group(def.Id);
    }
}
