namespace ProjectNatanz.Core.Modules.Targeting;

/// <summary>Target Support'un izlediği buff aileleri (herhangi bir seviye "buff var" sayılır).</summary>
public static class FocusSkills
{
    /// <summary>Bless Spell (SKILL_EU_CLERIC_RECOVERYA_HEALSHIELD_*), Lv1–17.</summary>
    public static bool IsBless(uint skillId) => skillId is >= 11752 and <= 11768;

    /// <summary>Earth Fence (SKILL_EU_WIZARD_EARTHA_GUARD_B_*), Lv1–3.</summary>
    public static bool IsEarthFence(uint skillId) => skillId is >= 10077 and <= 10079;
}
