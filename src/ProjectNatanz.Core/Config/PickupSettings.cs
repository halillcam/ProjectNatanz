namespace ProjectNatanz.Core.Config;

/// <summary>Eşya toplama filtresi ve şehir/banka/tamir döngüsü.</summary>
public sealed class PickupSettings
{
    public bool Enabled { get; set; } = false;
    public bool PickSealOfStar { get; set; } = true;
    public bool PickSealOfMoon { get; set; } = true;
    public bool PickSealOfSun { get; set; } = true;
    /// <summary>Normal (SOX olmayan) ekipmanlar için seçili derece listesi (1..13).</summary>
    /// <summary>SOX olmayan (normal) ekipmanları topla; kapalıysa yalnızca SOX ve diğer kategoriler toplanır.</summary>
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
}
