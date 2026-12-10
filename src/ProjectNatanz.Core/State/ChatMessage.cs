namespace ProjectNatanz.Core.State;

public enum ChatChannel : byte
{
    All = 0x01,
    Private = 0x02,
    AllGm = 0x03,
    Party = 0x04,
    Guild = 0x05,
    Global = 0x06,
    /// <summary>Sunucu duyurusu (0x3026 tip 7: yalnızca metin).</summary>
    Notice = 0x07,
    Union = 0x0B,
    Academy = 0x10,
    /// <summary>0x300C kind 0x0C05: unique canavar doğdu (Text = canavar adı).</summary>
    UniqueSpawn = 0xF0,
    /// <summary>0x300C kind 0x0C06: unique öldürüldü (SenderName = öldüren, Text = canavar adı).</summary>
    UniqueKill = 0xF1,
    /// <summary>0x30CF alt tip 0x15: sunucunun özel duyurusu (yalnızca metin).</summary>
    ServerNotice = 0xF2,
    /// <summary>0x30CF duyurusu, unique ile ilgili olan.</summary>
    UniqueNotice = 0xF3,
}

public sealed record ChatMessage(ChatChannel Channel, string SenderName, uint SenderUniqueId, string Text);
