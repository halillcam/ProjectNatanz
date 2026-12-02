namespace ProjectNatanz.Core.State;

public enum ChatChannel : byte
{
    All = 0x01,
    Private = 0x02,
    AllGm = 0x03,
    Party = 0x04,
    Guild = 0x05,
    Global = 0x06,
    Union = 0x0B,
    Academy = 0x10,
}

public sealed record ChatMessage(ChatChannel Channel, string SenderName, uint SenderUniqueId, string Text);
