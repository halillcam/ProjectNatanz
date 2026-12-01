using System.Collections;
using System.Reflection;

namespace NetBot.Core.Config;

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
}

/// <summary>Eşya toplama filtresi ve şehir/banka/tamir döngüsü.</summary>
public sealed class PickupSettings
{
    public bool Enabled { get; set; } = true;
    public bool PickSealOfStar { get; set; } = true;
    public bool PickSealOfMoon { get; set; } = true;
    public bool PickSealOfSun { get; set; } = true;
    /// <summary>Normal (SOX olmayan) ekipmanlar için seçili derece listesi (1..13).</summary>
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

/// <summary>Merkezi ses & uyarı ayarları.</summary>
public sealed class AlertSettings
{
    public int MasterVolumePercent { get; set; } = 100;
    public bool UniqueSpawnAlert { get; set; } = false;
    public string UniqueSoundPath { get; set; } = "";
    public int UniqueVolumePercent { get; set; } = 90;
    public bool DeathAlert { get; set; } = false;
    public string DeathSoundPath { get; set; } = "";
    public int DeathVolumePercent { get; set; } = 90;

    public int Effective(int perAlertPercent) =>
        Math.Clamp(perAlertPercent, 0, 100) * Math.Clamp(MasterVolumePercent, 0, 100) / 100;
}

/// <summary>Ekstra: Kale Kalbi ve Unique otomatik hedefleme.</summary>
public sealed class ExtraSettings
{
    public bool AutoSelectFortressHeart { get; set; } = false;
    public bool AutoSelectUnique { get; set; } = false;
    /// <summary>Media.pk2 ginterface.txt: Game Guide yerine Console (kamera için).</summary>
    public bool FakeConsoleEnabled { get; set; } = false;
    public int RangeMeters { get; set; } = 60;
}

public static class SettingsCopier
{
    /// <summary>
    /// <paramref name="source"/> nesnesinin yazılabilir tüm özelliklerini, mevcut referansı bozmadan
    /// <paramref name="target"/> üzerine kopyalar (listeler kopyalanarak yeni örnek oluşturulur).
    /// </summary>
    public static void CopyInto<T>(T source, T target) where T : class
    {
        foreach (var prop in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!prop.CanRead || !prop.CanWrite) continue;
            object? value = prop.GetValue(source);
            if (value is IList list && prop.PropertyType.IsGenericType)
            {
                var copy = (IList)Activator.CreateInstance(prop.PropertyType)!;
                foreach (var item in list) copy.Add(item);
                value = copy;
            }
            prop.SetValue(target, value);
        }
    }
}
