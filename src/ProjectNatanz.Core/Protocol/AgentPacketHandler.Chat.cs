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

            case ChatChannel.Notice:
                text = packet.ReadAscii();
                break;

            default:
                return;
        }

        if (string.IsNullOrWhiteSpace(text)) return;
        _game.RaiseChatReceived(new ChatMessage(channel, senderName, senderUid, text));
    }

    private const ushort NotifyUniqueSpawn = 0x0C05;
    private const ushort NotifyUniqueKill = 0x0C06;

    /// <summary>0x300C: unique doğdu / öldürüldü duyurusu (gerçek kayıtla doğrulanmış iki tür).</summary>
    private void HandleGameNotify(Packet packet)
    {
        if (packet.Remaining < 6) return;
        ushort kind = packet.ReadUShort();
        uint refId = packet.ReadUInt();
        string mob = _getItemDb?.Invoke() is { } db && db.TryGetCharacter(refId, out var info) ? info.DisplayName : "?";

        if (kind == NotifyUniqueSpawn)
        {
            _game.RaiseChatReceived(new ChatMessage(ChatChannel.UniqueSpawn, "", 0, mob));
        }
        else if (kind == NotifyUniqueKill && packet.Remaining >= 2)
        {
            string killer = packet.ReadAscii();
            _game.RaiseChatReceived(new ChatMessage(ChatChannel.UniqueKill, killer, 0, mob));
        }
        else
        {
            Log?.Invoke($"0x300C bilinmeyen tür 0x{kind:X4} (ref {refId})");
        }
    }
}
