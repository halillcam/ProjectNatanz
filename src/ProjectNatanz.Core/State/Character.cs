namespace ProjectNatanz.Core.State;

public sealed class Character
{
    public uint UniqueId { get; set; }
    public string Name { get; set; } = "";
    public byte Level { get; set; }
    public uint Hp { get; set; }
    public uint MaxHp { get; set; }
    public uint Mp { get; set; }
    public uint MaxMp { get; set; }
    public uint BadStatus { get; set; }
    public Position Position { get; set; }
    public ulong Gold { get; set; }
    public uint SkillPoints { get; set; }
    /// <summary>Berserk (Hwan) dolum sayısı (0..5).</summary>
    public byte Berserk { get; set; }
    public bool IsAlive => Hp > 0;
    public bool HasBadStatus => BadStatus != 0;

    public int HpPercent => MaxHp == 0 ? 0 : (int)((ulong)Hp * 100 / MaxHp);
    public int MpPercent => MaxMp == 0 ? 0 : (int)((ulong)Mp * 100 / MaxMp);
}
