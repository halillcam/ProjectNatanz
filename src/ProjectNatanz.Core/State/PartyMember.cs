namespace ProjectNatanz.Core.State;

public sealed class PartyMember
{
    public uint MemberId { get; set; }
    public string Name { get; set; } = "";
    public byte Level { get; set; }
    public byte HpMpInfo { get; set; }
}
