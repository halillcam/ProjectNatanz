using ProjectNatanz.Core.Data;

namespace ProjectNatanz.Core.State;

public enum EntityKind : byte
{
    Unknown,
    Player,
    Mob,
    Npc,
    Cos,
    Structure,
    Item,
}

/// <summary>Etrafta görünen oyuncu veya mob.</summary>
public sealed class Entity
{
    public uint UniqueId { get; set; }
    public uint RefObjId { get; set; }
    public string Name { get; set; } = "";
    public bool IsPlayer { get; set; }
    public bool IsMob { get; set; }
    public bool IsDead { get; set; }
    public byte Status { get; set; }
    public bool IsGmFlagged { get; set; }
    public Position Position { get; set; }
    public EntityKind Kind { get; set; }
    /// <summary>Media.pk2 kod adı (MOB_CH_MANGYANG, NPC_CH_SMITH vb.).</summary>
    public string CodeName { get; set; } = "";
    /// <summary>Mob nadirlik değeri: 0=Genel, 1=Champion, 3=Unique, 4=Giant, 5=Titan, 6/7=Elite, 8=Unique, 16=Party, 17=Champion Party, 20=Giant Party.</summary>
    public byte Rarity { get; set; }
    /// <summary>Yerdeki eşyanın bilgisi.</summary>
    public ItemInfo? Item { get; set; }
    /// <summary>Yerdeki altın miktarı (eşya altınsa).</summary>
    public uint GoldAmount { get; set; }
    /// <summary>COS (pet) sahibi UniqueId.</summary>
    public uint OwnerUniqueId { get; set; }
    /// <summary>COS TypeId4 (2=At/Trade, 3=Saldırı, 4=Toplayıcı pet, 5=Guild).</summary>
    public byte CosType { get; set; }

    public bool IsUnique => IsMob && Rarity is 3 or 8;
    public bool IsGiant => IsMob && Rarity is 4 or 5 or 20;
    public bool IsPartyMob => IsMob && Rarity >= 16;
    public bool IsFortressHeart =>
        CodeName.Contains("FORT_STONE", StringComparison.OrdinalIgnoreCase) ||
        CodeName.Contains("FORTRESS_HEART", StringComparison.OrdinalIgnoreCase) ||
        (Kind == EntityKind.Structure && CodeName.Contains("HEART", StringComparison.OrdinalIgnoreCase));
}
