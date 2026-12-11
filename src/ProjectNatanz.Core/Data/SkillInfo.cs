namespace ProjectNatanz.Core.Data;

public sealed record SkillInfo(
    uint Id,
    string CodeName,
    uint CooldownMs,
    bool IsResSkill,
    bool IsGroupRes,
    string? LocalizedName = null,
    bool RequiresTarget = true,
    bool IsAttack = false,
    bool IsBuff = false,
    int RangeUnits = 0,
    bool IsFriendly = false)
{
    /// <summary>Hiçbir skill tablosunda bulunamayan, yalnızca kimliği bilinen skill (anahtarsız sürümler).</summary>
    public bool IsUnknown => CodeName.Length > 6 && CodeName.StartsWith("SKILL_", StringComparison.Ordinal) && char.IsDigit(CodeName[6]);

    /// <summary>El yakma (imbue) skili: Ice/Lightning/Fire Force (SKILL_CH_*_GIGONGTA_*) veya EU *_IMBUE_*.</summary>
    public bool IsImbue =>
        CodeName.Contains("_GIGONGTA_", StringComparison.OrdinalIgnoreCase) ||
        CodeName.Contains("_IMBUE", StringComparison.OrdinalIgnoreCase);

    /// <summary>Skill seviyesi hariç aile anahtarı (SKILL_CH_SWORD_SMASH_D_05 -> SKILL_CH_SWORD_SMASH_D).</summary>
    public string FamilyKey
    {
        get
        {
            int lastUnderscore = CodeName.LastIndexOf('_');
            if (lastUnderscore > 0 && int.TryParse(CodeName[(lastUnderscore + 1)..], out _))
                return CodeName[..lastUnderscore];
            return CodeName;
        }
    }

    /// <summary>Log metni: seviye içermez, yalnızca isim ve iç ID (ID'ler sadece logda görünür).</summary>
    public string DisplayName => $"{UiName} [#{Id}]";

    /// <summary>
    /// Arayüz için skill adı: seviye ("Lv.x") ve iç kimlik ("[#id]") içermez.
    /// Log satırlarında <see cref="DisplayName"/> kullanılmaya devam eder.
    /// </summary>
    public string UiName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(LocalizedName))
                return LocalizedName!.Trim();
            if (CodeName.StartsWith("SKILL_CH_WATER_RESURRECTION_E_", StringComparison.OrdinalIgnoreCase) ||
                CodeName.Contains("SKILL_CH_FORCE_REVIVAL", StringComparison.OrdinalIgnoreCase))
                return "Godly Rebirth Art";
            if (CodeName.StartsWith("SKILL_CH_WATER_RESURRECTION_", StringComparison.OrdinalIgnoreCase))
                return "Force Res";
            if (CodeName.StartsWith("SKILL_EU_CLERIC_REBIRTHB_", StringComparison.OrdinalIgnoreCase) ||
                CodeName.Contains("SKILL_EU_CLERIC_RECOVERYA_GROUP", StringComparison.OrdinalIgnoreCase))
                return "Reverse Immolation";
            if (CodeName.StartsWith("SKILL_EU_CLERIC_REBIRTH", StringComparison.OrdinalIgnoreCase))
                return "Cleric Res";
            return ItemDatabase.PrettyCodeName(FamilyKey);
        }
    }

    public override string ToString() => DisplayName;
}
