namespace ProjectNatanz.Core.Data;

public enum AlchemyKind
{
    None,
    MagicTablet,
    AttrTablet,
    MagicStone,
    AttrStone,
    ImmortalStone,
    AstralStone,
    LuckStone,
    SteadyStone,
    Other,
}

public sealed record ItemInfo(
    uint Id,
    string CodeName,
    byte CashItem,
    byte TypeId1,
    byte TypeId2,
    byte TypeId3,
    byte TypeId4,
    string? LocalizedName = null)
{
    public string DisplayName => !string.IsNullOrWhiteSpace(LocalizedName) ? LocalizedName! : ItemDatabase.PrettyCodeName(CodeName);

    /// <summary>Eşya alarmı anahtarı: ad + SOX türü (erkek / kadın kopyaları tek satır, SOS ayrı).</summary>
    public string AlarmKey => $"{DisplayName}|{SoxKind}";

    public bool IsEquipment => TypeId1 == 3 && TypeId2 == 1;
    public bool IsGold => TypeId1 == 3 && TypeId2 == 3 && TypeId3 == 5 && TypeId4 == 0;
    public bool IsQuestItem => TypeId1 == 3 && TypeId2 == 3 && TypeId3 == 9;
    public bool IsAmmo => TypeId1 == 3 && TypeId2 == 3 && TypeId3 == 4;
    public bool IsElixir => CodeName.Contains("ARCHEMY_REINFORCE_RECIPE", StringComparison.OrdinalIgnoreCase);
    /// <summary>Simya tableti / taşı türü (gerçek itemdata kod adlarına göre).</summary>
    public AlchemyKind AlchemyKind
    {
        get
        {
            bool Has(string part) => CodeName.Contains(part, StringComparison.OrdinalIgnoreCase);
            if (Has("ARCHEMY_MAGICTABLET")) return AlchemyKind.MagicTablet;
            if (Has("ARCHEMY_ATTRTABLET")) return AlchemyKind.AttrTablet;
            if (Has("ARCHEMY_ATTRSTONE")) return AlchemyKind.AttrStone;
            if (Has("ARCHEMY_MAGICSTONE"))
            {
                if (Has("MAGICSTONE_ATHANASIA")) return AlchemyKind.ImmortalStone;
                if (Has("MAGICSTONE_ASTRAL")) return AlchemyKind.AstralStone;
                if (Has("MAGICSTONE_LUCK")) return AlchemyKind.LuckStone;
                if (Has("MAGICSTONE_SOLID")) return AlchemyKind.SteadyStone;
                return TypeId4 == 1 ? AlchemyKind.MagicStone : AlchemyKind.Other;
            }
            return Has("ARCHEMY_REINFORCE_PROB_UP") ? AlchemyKind.Other : AlchemyKind.None;
        }
    }

    /// <summary>SOX türü: 0=Normal, 1=Seal of Star, 2=Seal of Moon, 3=Seal of Sun.</summary>
    public int SoxKind
    {
        get
        {
            if (!CodeName.EndsWith("_RARE", StringComparison.OrdinalIgnoreCase)) return 0;
            if (CodeName.EndsWith("_A_RARE", StringComparison.OrdinalIgnoreCase)) return 1;
            if (CodeName.EndsWith("_B_RARE", StringComparison.OrdinalIgnoreCase)) return 2;
            if (CodeName.EndsWith("_C_RARE", StringComparison.OrdinalIgnoreCase)) return 3;
            return 1;
        }
    }

    /// <summary>Ekipman / taş derecesi (ITEM_CH_SWORD_05_A -> 5). Bilinmiyorsa 0.</summary>
    public int Degree
    {
        get
        {
            var parts = CodeName.Split('_');
            for (int i = 2; i < parts.Length; i++)
            {
                if (parts[i].Length == 2 && char.IsDigit(parts[i][0]) && char.IsDigit(parts[i][1]) &&
                    int.TryParse(parts[i], out int d) && d is >= 1 and <= 16)
                    return d;
            }
            return 0;
        }
    }

    /// <summary>0x704C eşya kullanım paketindeki 16-bit tür bayrağı.</summary>
    public ushort UseTypeFlag =>
        (ushort)(CashItem | (TypeId1 << 2) | (TypeId2 << 5) | (TypeId3 << 7) | (TypeId4 << 11));

    public ConsumableKind ConsumableKind
    {
        get
        {
            if (TypeId1 != 3 || TypeId2 != 3) return ConsumableKind.None;
            if (TypeId3 == 1)
            {
                return TypeId4 switch
                {
                    1 => ConsumableKind.HpPotion,
                    2 => ConsumableKind.MpPotion,
                    3 => ConsumableKind.VigorPotion,
                    _ => ConsumableKind.None,
                };
            }
            if (TypeId3 == 2)
            {
                if (TypeId4 == 6) return ConsumableKind.UniversalPill;
                if (TypeId4 == 1 && !CodeName.StartsWith("ITEM_QNO_", StringComparison.OrdinalIgnoreCase))
                    return ConsumableKind.PurificationPill;
            }
            if (TypeId3 == 3 && TypeId4 == 1 &&
                !CodeName.Contains("THIEFDEN", StringComparison.OrdinalIgnoreCase))
            {
                return ConsumableKind.ReturnScroll;
            }
            if (TypeId3 == 3 && TypeId4 == 3)
                return ConsumableKind.ReverseScroll;
            return ConsumableKind.None;
        }
    }
}
