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

    // =========================================================
    // Sunucu duyuruları (0x30CF alt tip 0x15) — gerçek kayıtlarla doğrulandı
    // =========================================================

    private const byte CustomNotice = 0x15;
    /// <summary>Yalnızca bize dönen eylem uyarıları ("Bu skill bekleme süresinde"): duyuru değil.</summary>
    private const byte NoticeActionFeedback = 2;
    private const byte NoticeUniqueKill = 11;
    private const int NoticeRepeatMs = 10_000;
    private const int AnnouncementEchoMs = 5_000;

    /// <summary>Aynı metin birkaç türde birden gelir (ör. 9 ve 12); kısa sürede tekrarı gösterilmez.</summary>
    private readonly Dictionary<string, long> _recentNotices = new();
    /// <summary>0x300C ile az önce gösterilen unique olayı (canavar adı, öldüren); aynı olayın metni tekrarlanmasın.</summary>
    private (string Mob, string Killer, long At) _lastUniqueEvent;

    private void HandleServerCustom(Packet packet)
    {
        if (packet.Remaining < 4 || packet.ReadByte() != CustomNotice) return;
        byte type = packet.ReadByte();
        ushort length = packet.ReadUShort();
        if (type == NoticeActionFeedback || length == 0 || length > packet.Remaining) return;
        string text = Packet.TextEncoding.GetString(packet.ReadBytes(length)).Trim();
        if (text.Length == 0) return;

        long now = Environment.TickCount64;
        if (_recentNotices.TryGetValue(text, out long seen) && now - seen < NoticeRepeatMs) return;
        if (_recentNotices.Count > 200) _recentNotices.Clear();
        _recentNotices[text] = now;

        var last = _lastUniqueEvent;
        if (last.At != 0 && now - last.At < AnnouncementEchoMs && text.Contains(last.Mob, StringComparison.OrdinalIgnoreCase) &&
            (last.Killer.Length == 0 || text.Contains(last.Killer, StringComparison.OrdinalIgnoreCase)))
            return;

        bool unique = type == NoticeUniqueKill ||
                      text.Contains("unique", StringComparison.OrdinalIgnoreCase) ||
                      _getItemDb?.Invoke()?.MentionsUnique(text) == true;
        _game.RaiseChatReceived(new ChatMessage(unique ? ChatChannel.UniqueNotice : ChatChannel.ServerNotice, "", 0, text));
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
            _lastUniqueEvent = (mob, "", Environment.TickCount64);
            _game.RaiseChatReceived(new ChatMessage(ChatChannel.UniqueSpawn, "", 0, mob));
            _game.RaiseUniqueAnnounced(mob);
        }
        else if (kind == NotifyUniqueKill && packet.Remaining >= 2)
        {
            string killer = packet.ReadAscii();
            _lastUniqueEvent = (mob, killer, Environment.TickCount64);
            _game.RaiseChatReceived(new ChatMessage(ChatChannel.UniqueKill, killer, 0, mob));
        }
        else
        {
            Log?.Invoke($"0x300C bilinmeyen tür 0x{kind:X4} (ref {refId})");
        }
    }
}
