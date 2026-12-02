using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Protocol;

/// <summary>Oyun içi sohbet mesajları.</summary>
public sealed partial class AgentPacketHandler
{
    // =========================================================
    // Sohbet (0x3026): Genel, PM, Parti, Guild
    // =========================================================

    private void HandleChat(Packet packet)
    {
        if (packet.Remaining < 3) return;
        byte rawType = packet.ReadByte();
        var channel = (ChatChannel)rawType;

        string senderName = "";
        uint senderUid = 0;
        string text;

        switch (channel)
        {
            case ChatChannel.All:
            case ChatChannel.AllGm:
                if (packet.Remaining < 6) return;
                senderUid = packet.ReadUInt();
                text = packet.ReadAscii();
                if (senderUid == _game.Me.UniqueId)
                    senderName = _game.Me.Name;
                else if (_game.FindEntityById(senderUid) is { } ent)
                    senderName = ent.Name;
                break;

            case ChatChannel.Private:
            case ChatChannel.Party:
            case ChatChannel.Guild:
            case ChatChannel.Global:
            case ChatChannel.Union:
            case ChatChannel.Academy:
                if (packet.Remaining < 4) return;
                senderName = packet.ReadAscii();
                if (packet.Remaining < 2) return;
                text = packet.ReadAscii();
                break;

            default:
                return;
        }

        if (string.IsNullOrWhiteSpace(text)) return;
        _game.RaiseChatReceived(new ChatMessage(channel, senderName, senderUid, text));
    }
}
