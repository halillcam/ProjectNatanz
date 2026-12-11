using ProjectNatanz.Core.Network;

namespace ProjectNatanz.Core.Modules.AutoLogin;

/// <summary>
/// Giriş paketleri (vSRO 1.188 / ExSRO).
/// Paket kayıtlarından doğrulananlar: 0xA101 sunucu listesi, 0xA102 hatalı şifre yanıtı, 0x7001 karakter seçimi,
/// 0x6102 / 0x6103 uzunlukları. 0x6102 / 0x6103 içerikleri kayıtta gizlendiği için alan düzeni standart vSRO
/// düzenidir (uzunluklar bununla tutarlı).
/// </summary>
public static class LoginPackets
{
    public const ushort ServerList = 0xA101;
    public const ushort LoginRequest = 0x6102;
    public const ushort LoginResponse = 0xA102;
    public const ushort AgentAuthRequest = 0x6103;
    public const ushort AgentAuthResponse = 0xA103;
    public const ushort CharListResponse = 0xB007;
    public const ushort CharSelect = 0x7001;
    public const ushort CharSelectResponse = 0xB001;

    /// <summary>A102 hata kodları: tekrar denemek hesabı kilitleyebilir.</summary>
    public const byte ErrorWrongPassword = 1;
    public const byte ErrorBlocked = 2;

    /// <summary>[locale u8][id][şifre][shard u16]</summary>
    public static Packet Login(byte locale, string id, string password, ushort shardId) =>
        new Packet(LoginRequest, encrypted: true).WriteByte(locale).WriteAscii(id).WriteAscii(password).WriteUShort(shardId);

    /// <summary>Client'ın kendi giriş paketinden yalnızca locale ve shard okunur; düzen uymazsa false.</summary>
    public static bool TryReadLogin(Packet packet, out byte locale, out ushort shardId)
    {
        locale = 0;
        shardId = 0;
        var p = packet.Clone();
        if (p.Remaining < 7) return false;
        locale = p.ReadByte();
        if (!TrySkipString(p) || !TrySkipString(p) || p.Remaining != 2) return false;
        shardId = p.ReadUShort();
        return true;
    }

    /// <summary>
    /// Client'ın agent doğrulamasındaki ([token u32][id][şifre][locale u8][mac 6]) ID ve şifreyi değiştirir.
    /// Giriş paketi bottan gittiği için client'ta bu alanlar boştur. Düzen uymazsa null.
    /// </summary>
    public static Packet? WithCredentials(Packet auth, string id, string password)
    {
        var p = auth.Clone();
        if (p.Remaining < 4) return null;
        uint token = p.ReadUInt();
        if (!TrySkipString(p) || !TrySkipString(p) || p.Remaining != 7) return null;
        return new Packet(AgentAuthRequest, encrypted: true)
            .WriteUInt(token).WriteAscii(id).WriteAscii(password).WriteBytes(p.ReadBytes(7));
    }

    public static Packet SelectCharacter(string name) => new Packet(CharSelect).WriteAscii(name);

    /// <summary>
    /// 0xA101: ([01][farmId u8][ad])* [00] ([01][shardId u16][ad][oyuncu u16][kapasite u16][açık u8][farmId u8])* [00]
    /// </summary>
    public static List<ushort> ReadShardIds(Packet packet)
    {
        var ids = new List<ushort>();
        var p = packet.Clone();
        while (p.Remaining >= 1 && p.ReadByte() == 1)
        {
            if (p.Remaining < 1) return ids;
            p.ReadByte();
            if (!TrySkipString(p)) return ids;
        }
        while (p.Remaining >= 1 && p.ReadByte() == 1)
        {
            if (p.Remaining < 2) return ids;
            ushort id = p.ReadUShort();
            if (!TrySkipString(p) || p.Remaining < 6) return ids;
            p.ReadBytes(6);
            ids.Add(id);
        }
        return ids;
    }

    private static bool TrySkipString(Packet p)
    {
        if (p.Remaining < 2) return false;
        int length = p.ReadUShort();
        if (p.Remaining < length) return false;
        p.ReadBytes(length);
        return true;
    }
}
