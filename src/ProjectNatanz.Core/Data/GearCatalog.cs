namespace ProjectNatanz.Core.Data;

/// <summary>Ekipman türü (kılıç, Garment seti, yüzük...). TypeId4 = 0 ise TypeId3'teki tüm parçalar (set türü).</summary>
public sealed record GearType(string Key, byte TypeId3, byte TypeId4);

/// <summary>Toplama filtresinde kendi derece / SOX ayarı olan grup (ör. CH Zırh).</summary>
public sealed record GearGroupDef(string Id, IReadOnlyList<GearType> Types);

/// <summary>
/// Ekipmanların toplama gruplarına dağılımı. TypeId değerleri gerçek Media.pk2 itemdata'sından doğrulandı
/// (TypeId3: 1-3 CH zırh, 4 kalkan, 5 CH aksesuar, 6 silah, 9-11 EU zırh, 12 EU aksesuar).
/// </summary>
public static class GearCatalog
{
    public static readonly IReadOnlyList<GearGroupDef> Groups = new GearGroupDef[]
    {
        new("CH.Weapon", new GearType[]
        {
            new("CH.Sword", 6, 2), new("CH.Blade", 6, 3), new("CH.Spear", 6, 4), new("CH.Glaive", 6, 5),
            new("CH.Bow", 6, 6), new("CH.Shield", 4, 1),
        }),
        new("CH.Armor", new GearType[]
        {
            new("CH.Garment", 1, 0), new("CH.Protector", 2, 0), new("CH.HeavyArmor", 3, 0),
        }),
        new("CH.Accessory", new GearType[]
        {
            new("CH.Ring", 5, 3), new("CH.Earring", 5, 1), new("CH.Necklace", 5, 2),
        }),
        new("EU.Weapon", new GearType[]
        {
            new("EU.OneHandSword", 6, 7), new("EU.TwoHandSword", 6, 8), new("EU.DualAxe", 6, 9),
            new("EU.WarlockRod", 6, 10), new("EU.WizardStaff", 6, 11), new("EU.Crossbow", 6, 12),
            new("EU.Dagger", 6, 13), new("EU.Harp", 6, 14), new("EU.ClericRod", 6, 15), new("EU.Shield", 4, 2),
        }),
        new("EU.Armor", new GearType[]
        {
            new("EU.Robe", 9, 0), new("EU.Light", 10, 0), new("EU.Heavy", 11, 0),
        }),
        new("EU.Accessory", new GearType[]
        {
            new("EU.Ring", 12, 3), new("EU.Earring", 12, 1), new("EU.Necklace", 12, 2),
        }),
    };

    /// <summary>Eşyanın grubu ve türü; avatar, job kıyafeti vb. gruplara girmeyen eşyada false.</summary>
    public static bool TryClassify(ItemInfo item, out string groupId, out string typeKey)
    {
        if (item.IsEquipment)
        {
            foreach (var group in Groups)
            {
                foreach (var type in group.Types)
                {
                    if (type.TypeId3 != item.TypeId3 || (type.TypeId4 != 0 && type.TypeId4 != item.TypeId4)) continue;
                    groupId = group.Id;
                    typeKey = type.Key;
                    return true;
                }
            }
        }
        groupId = typeKey = "";
        return false;
    }
}
