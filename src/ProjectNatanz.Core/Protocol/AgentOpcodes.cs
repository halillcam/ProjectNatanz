namespace ProjectNatanz.Core.Protocol;

/// <summary>vSRO 1.188 / ExSRO Agent sunucusu opcode'ları (C→S ve S→C).</summary>
public static class AgentOpcodes
{
    public const ushort ClientCharSelect = 0x7001;
    public const ushort ClientActionCommand = 0x7074;
    public const ushort ClientLogout = 0x7005;
    public const ushort ClientMove = 0x7021;
    public const ushort ClientResurrect = 0x3053;
    public const ushort ClientTeleport = 0x705A;
    public const ushort ServerPositionSync = 0xB023;
    public const ushort ClientInventoryOp = 0x7034;
    public const ushort ClientStorageOpen = 0x703C;
    public const ushort ClientRepair = 0x703E;
    public const ushort ClientSelect = 0x7045;
    public const ushort ClientNpcTalk = 0x7046;
    public const ushort ClientNpcClose = 0x704B;
    public const ushort ClientUseItem = 0x704C;
    public const ushort ClientSitStand = 0x704F;
    public const ushort ClientBerserk = 0x70A7;
    public const ushort ClientPetCommand = 0x70C5;
    public const ushort ServerCharDataBegin = 0x34A5;
    public const ushort ServerCharData = 0x3013;
    public const ushort ServerCharDataEnd = 0x34A6;
    public const ushort ServerSingleSpawn = 0x3015;
    public const ushort ServerSingleDespawn = 0x3016;
    public const ushort ServerGroupSpawnBegin = 0x3017;
    public const ushort ServerGroupSpawnEnd = 0x3018;
    public const ushort ServerGroupSpawnData = 0x3019;
    public const ushort ServerCharId = 0x3020;
    public const ushort ServerChat = 0x3026;
    /// <summary>Oyun duyurusu: [kind u16][refObjId u32] (+ kind 0x0C06: öldüren adı).</summary>
    public const ushort ServerGameNotify = 0x300C;
    /// <summary>ExSRO özel paketi; alt tip 0x15 = ekrandaki duyuru: [0x15][tür u8][metin][isteğe bağlı renk].</summary>
    public const ushort ServerCustom = 0x30CF;
    public const ushort ServerCharStats = 0x303D;
    public const ushort ServerLevelUp = 0x3054;
    public const ushort ServerStatusUpdate = 0x3057;
    public const ushort ServerPartyData = 0x3065;
    public const ushort ServerPartyUpdate = 0x3864;
    public const ushort ServerEntityState = 0x30BF;
    public const ushort ServerEntityMove = 0xB021;
    public const ushort ServerInventoryOp = 0xB034;
    public const ushort ServerSelectObject = 0xB045;
    public const ushort ServerItemUse = 0xB04C;
    public const ushort ServerSkillBegin = 0xB070;
    public const ushort ServerSkillEnd = 0xB071;
    public const ushort ServerSkillLearn = 0xB0A1;
    public const ushort ServerCharInfoUpdate = 0x304E;
    public const ushort ServerDurability = 0x3052;
    public const ushort ServerStorageData = 0x3049;
    public const ushort ServerStorageBegin = 0x3047;
    public const ushort ServerBuffAdd = 0xB0BD;
    public const ushort ServerBuffEnd = 0xB072;
    /// <summary>PvP pelerini / event takımı değişti: [result=1][uid][cape].</summary>
    public const ushort ServerPvpCape = 0xB516;
    public const ushort ServerStorageEnd = 0x3048;
    public const ushort ServerEntitySpeed = 0x30D0;
}
