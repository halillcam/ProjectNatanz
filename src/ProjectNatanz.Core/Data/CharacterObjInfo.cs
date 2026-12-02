namespace ProjectNatanz.Core.Data;

public sealed record CharacterObjInfo(
    uint Id,
    string CodeName,
    byte TypeId1,
    byte TypeId2,
    byte TypeId3,
    byte TypeId4,
    string? LocalizedName = null)
{
    /// <summary>Oyundaki görünen ad (Mangyang, Movoi...); yoksa kod adından türetilir.</summary>
    public string DisplayName => !string.IsNullOrWhiteSpace(LocalizedName) ? LocalizedName! : ItemDatabase.PrettyCodeName(CodeName);

    public bool IsPlayer => TypeId1 == 1 && TypeId2 == 1;
    public bool IsMob => TypeId1 == 1 && TypeId2 == 2 && TypeId3 == 1;
    public bool IsNpc => TypeId1 == 1 && TypeId2 == 2 && TypeId3 == 2;
    public bool IsCos => TypeId1 == 1 && TypeId2 == 2 && TypeId3 == 3;
    public bool IsStructure => TypeId1 == 1 && TypeId2 == 2 && TypeId3 is 4 or 5;
}
