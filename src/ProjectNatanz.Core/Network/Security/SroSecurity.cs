namespace ProjectNatanz.Core.Network.Security;

[Flags]
public enum SecurityFlags : byte
{
    None = 0x01,
    Blowfish = 0x02,
    SecurityBytes = 0x04,
    Handshake = 0x08,
    HandshakeResponse = 0x10,
}

public sealed class SecurityException(string message) : Exception(message);

/// <summary>
/// Silkroad bağlantı güvenliği: handshake, Blowfish, count/CRC baytları ve massive paketler.
/// İki modda çalışır:
///  - Server modu: bot, gerçek client'a karşı sunucu gibi davranır (<see cref="CreateServer"/>).
///  - Client modu: bot, gerçek sunucuya karşı client gibi davranır (<see cref="CreateClient"/>).
/// Gelen ham baytlar <see cref="Feed"/> ile verilir, çözülen paketler <see cref="TakeIncoming"/> ile alınır.
/// Gönderilecek paketler <see cref="Send"/> ile kuyruğa girer, ham baytlar <see cref="TakeOutgoing"/> ile alınır.
/// Thread-safe değildir; her bağlantı tek bir thread'den kullanılmalıdır.
/// </summary>
public sealed class SroSecurity
{
    private const ushort OpHandshake = 0x5000;
    private const ushort OpHandshakeAccept = 0x9000;
    private const ushort OpMassive = 0x600D;
    private const int MassiveChunkSize = 4089;

    private readonly bool _serverMode;
    private readonly Blowfish _blowfish = new();
    private SecurityFlags _flags;
    private bool _flagsSet;

    private readonly byte[] _countSeeds = new byte[3];
    private uint[]? _crcTable;

    // Handshake değerleri
    private ulong _handshakeKey;
    private uint _g, _p, _x, _a, _b, _k;
    private bool _handshakeStarted;

    public bool HandshakeAccepted { get; private set; }

    private readonly List<byte> _recvBuffer = new();
    private readonly List<Packet> _incoming = new();
    private readonly List<byte[]> _outgoing = new();
    private readonly List<Packet> _pendingUntilAccepted = new();

    private Packet? _massivePacket;
    private int _massiveRemaining;

    private SroSecurity(bool serverMode) => _serverMode = serverMode;

    public static SroSecurity CreateClient() => new(false);

    /// <summary>Gerçek client'a gönderilecek ilk 0x5000 paketini hazırlar.</summary>
    public static SroSecurity CreateServer(
        SecurityFlags flags = SecurityFlags.Blowfish | SecurityFlags.SecurityBytes | SecurityFlags.Handshake)
    {
        var s = new SroSecurity(true);
        s.GenerateSecurity(flags);
        return s;
    }

    // =========================================================
    // Genel API
    // =========================================================

    public void Feed(ReadOnlySpan<byte> data)
    {
        foreach (var b in data) _recvBuffer.Add(b);

        while (_recvBuffer.Count >= 2)
        {
            ushort sizeField = (ushort)(_recvBuffer[0] | (_recvBuffer[1] << 8));
            bool encrypted = (sizeField & 0x8000) != 0;
            int dataLength = sizeField & 0x7FFF;
            bool useBlowfish = encrypted && _flags.HasFlag(SecurityFlags.Blowfish);
            int total = useBlowfish ? 2 + Blowfish.GetOutputLength(dataLength + 4) : 6 + dataLength;
            if (_recvBuffer.Count < total)
                break;

            var raw = _recvBuffer.GetRange(0, total).ToArray();
            _recvBuffer.RemoveRange(0, total);

            byte[] plain;
            if (useBlowfish)
            {
                var decoded = _blowfish.Decode(raw.AsSpan(2));
                plain = new byte[6 + dataLength];
                plain[0] = raw[0];
                plain[1] = raw[1];
                Array.Copy(decoded, 0, plain, 2, dataLength + 4);
            }
            else
            {
                plain = raw;
            }

            ushort opcode = (ushort)(plain[2] | (plain[3] << 8));

            if (_serverMode && _flags.HasFlag(SecurityFlags.SecurityBytes))
            {
                byte expectedCount = GenerateCountByte();
                if (plain[4] != expectedCount)
                    throw new SecurityException($"Count byte hatası (0x{opcode:X4}).");
                byte crc = plain[5];
                plain[5] = 0;
                if (crc != GenerateCheckByte(plain))
                    throw new SecurityException($"CRC byte hatası (0x{opcode:X4}).");
            }

            var payload = plain.AsSpan(6, dataLength).ToArray();

            if (opcode is OpHandshake or OpHandshakeAccept)
            {
                if (encrypted)
                    throw new SecurityException("Şifreli handshake paketi alındı.");
                Handshake(new Packet(opcode, data: payload));
                continue;
            }

            if (_serverMode && !HandshakeAccepted)
                throw new SecurityException("Client handshake'i tamamlamadan paket gönderdi.");

            if (opcode == OpMassive && !_serverMode)
            {
                HandleMassive(payload);
                continue;
            }

            _incoming.Add(new Packet(opcode, encrypted, data: payload));
        }
    }

    public List<Packet> TakeIncoming()
    {
        var list = new List<Packet>(_incoming);
        _incoming.Clear();
        return list;
    }

    public void Send(Packet packet)
    {
        if (packet.Opcode is OpHandshake or OpHandshakeAccept)
            throw new SecurityException("Handshake paketleri Send ile gönderilemez.");
        if (!HandshakeAccepted)
        {
            _pendingUntilAccepted.Add(packet);
            return;
        }
        FormatAndQueue(packet);
    }

    public List<byte[]> TakeOutgoing()
    {
        var list = new List<byte[]>(_outgoing);
        _outgoing.Clear();
        return list;
    }

    // =========================================================
    // Handshake
    // =========================================================

    private void GenerateSecurity(SecurityFlags flags)
    {
        _flags = flags;
        _flagsSet = true;
        var response = new Packet(OpHandshake);
        response.WriteByte((byte)flags);

        if (flags.HasFlag(SecurityFlags.Blowfish))
        {
            ulong initialKey = NextULong();
            _blowfish.Initialize(BitConverter.GetBytes(initialKey));
            response.WriteULong(initialKey);
        }
        if (flags.HasFlag(SecurityFlags.SecurityBytes))
        {
            uint countSeed = (byte)Random.Shared.Next(256);
            uint crcSeed = (byte)Random.Shared.Next(256);
            SetupCountByte(countSeed);
            SetupCrc(crcSeed);
            response.WriteUInt(countSeed);
            response.WriteUInt(crcSeed);
        }
        if (flags.HasFlag(SecurityFlags.Handshake))
        {
            _handshakeKey = NextULong();
            _x = NextUInt() & 0x7FFFFFFF;
            _g = NextUInt() & 0x7FFFFFFF;
            _p = (NextUInt() & 0x7FFFFFFF) | 0x10000; // çok küçük modülü önle
            _a = PowMod(_p, _x, _g);
            response.WriteULong(_handshakeKey);
            response.WriteUInt(_g);
            response.WriteUInt(_p);
            response.WriteUInt(_a);
        }

        // İlk 0x5000 şifresiz ve security baytsız gider.
        _outgoing.Add(BuildRaw(OpHandshake, response.GetBytes(), encrypt: false, securityBytes: false));
        if (!flags.HasFlag(SecurityFlags.Handshake))
            _handshakeStarted = true;
    }

    private void Handshake(Packet packet)
    {
        if (_serverMode)
            ServerHandshake(packet);
        else
            ClientHandshake(packet);
    }

    private void ServerHandshake(Packet packet)
    {
        if (packet.Opcode == OpHandshakeAccept)
        {
            if (HandshakeAccepted)
                throw new SecurityException("Tekrarlanan 0x9000.");
            if (!_handshakeStarted)
                throw new SecurityException("Sırasız 0x9000.");
            Accept();
            return;
        }

        if (!_flags.HasFlag(SecurityFlags.Handshake))
            throw new SecurityException("Handshake olmadan 0x5000 alındı.");
        if (_handshakeStarted)
            throw new SecurityException("Tekrarlanan 0x5000.");

        _b = packet.ReadUInt();
        ulong clientKey = packet.ReadULong();
        _k = PowMod(_p, _x, _b);

        _blowfish.Initialize(KeyFrom(_a, _b, (byte)(_k & 3)));

        var expected = _blowfish.Encode(KeyFrom(_b, _a, (byte)(_b & 7)));
        if (BitConverter.ToUInt64(expected, 0) != clientKey)
            throw new SecurityException("Client imza hatası.");

        var challenge = _blowfish.Encode(KeyFrom(_a, _b, (byte)(_a & 7)));
        var response = new Packet(OpHandshake)
            .WriteByte((byte)SecurityFlags.HandshakeResponse)
            .WriteBytes(challenge);
        _outgoing.Add(BuildRaw(OpHandshake, response.GetBytes(), encrypt: false, securityBytes: false));

        var finalKey = BitConverter.GetBytes(_handshakeKey);
        KeyTransform(finalKey, _k, 3);
        _blowfish.Initialize(finalKey);
        _handshakeStarted = true;
    }

    private void ClientHandshake(Packet packet)
    {
        if (packet.Opcode != OpHandshake)
            throw new SecurityException("Sunucudan beklenmeyen 0x9000.");
        if (HandshakeAccepted)
            throw new SecurityException("Handshake bittikten sonra 0x5000 alındı.");

        var flags = (SecurityFlags)packet.ReadByte();
        if (!_flagsSet)
        {
            _flags = flags;
            _flagsSet = true;
        }

        if (flags.HasFlag(SecurityFlags.Blowfish))
            _blowfish.Initialize(BitConverter.GetBytes(packet.ReadULong()));

        if (flags.HasFlag(SecurityFlags.SecurityBytes))
        {
            SetupCountByte(packet.ReadUInt());
            SetupCrc(packet.ReadUInt());
        }

        if (flags.HasFlag(SecurityFlags.Handshake))
        {
            _handshakeKey = packet.ReadULong();
            _g = packet.ReadUInt();
            _p = packet.ReadUInt();
            _a = packet.ReadUInt();
            _x = NextUInt() & 0x7FFFFFFF;
            _b = PowMod(_p, _x, _g);
            _k = PowMod(_p, _x, _a);

            _blowfish.Initialize(KeyFrom(_a, _b, (byte)(_k & 3)));
            var signature = _blowfish.Encode(KeyFrom(_b, _a, (byte)(_b & 7)));

            var response = new Packet(OpHandshake).WriteUInt(_b).WriteBytes(signature);
            _outgoing.Add(BuildRaw(OpHandshake, response.GetBytes(), encrypt: false,
                securityBytes: _flags.HasFlag(SecurityFlags.SecurityBytes)));
            _handshakeStarted = true;
        }

        if (flags.HasFlag(SecurityFlags.HandshakeResponse))
        {
            if (!_handshakeStarted)
                throw new SecurityException("Handshake başlamadan cevap alındı.");
            ulong challenge = packet.ReadULong();
            var expected = _blowfish.Encode(KeyFrom(_a, _b, (byte)(_a & 7)));
            if (BitConverter.ToUInt64(expected, 0) != challenge)
                throw new SecurityException("Sunucu imza hatası.");

            var finalKey = BitConverter.GetBytes(_handshakeKey);
            KeyTransform(finalKey, _k, 3);
            _blowfish.Initialize(finalKey);
            SendAccept();
            return;
        }

        if (!flags.HasFlag(SecurityFlags.Handshake))
            SendAccept();
    }

    private void SendAccept()
    {
        _outgoing.Add(BuildRaw(OpHandshakeAccept, Array.Empty<byte>(), encrypt: false,
            securityBytes: _flags.HasFlag(SecurityFlags.SecurityBytes)));
        Accept();
    }

    private void Accept()
    {
        HandshakeAccepted = true;
        foreach (var p in _pendingUntilAccepted)
            FormatAndQueue(p);
        _pendingUntilAccepted.Clear();
    }

    /// <summary>İki uint'ten 8 baytlık anahtar yapar ve K ile dönüştürür.</summary>
    private byte[] KeyFrom(uint first, uint second, byte keyByte)
    {
        var key = new byte[8];
        BitConverter.TryWriteBytes(key.AsSpan(0), first);
        BitConverter.TryWriteBytes(key.AsSpan(4), second);
        KeyTransform(key, _k, keyByte);
        return key;
    }

    private static void KeyTransform(byte[] val, uint key, byte keyByte)
    {
        byte k0 = (byte)key, k1 = (byte)(key >> 8), k2 = (byte)(key >> 16), k3 = (byte)(key >> 24);
        val[0] ^= (byte)(val[0] + k0 + keyByte);
        val[1] ^= (byte)(val[1] + k1 + keyByte);
        val[2] ^= (byte)(val[2] + k2 + keyByte);
        val[3] ^= (byte)(val[3] + k3 + keyByte);
        val[4] ^= (byte)(val[4] + k0 + keyByte);
        val[5] ^= (byte)(val[5] + k1 + keyByte);
        val[6] ^= (byte)(val[6] + k2 + keyByte);
        val[7] ^= (byte)(val[7] + k3 + keyByte);
    }

    private static uint PowMod(uint p, uint x, uint g)
    {
        ulong result = 1, mult = g;
        if (x == 0) return 1;
        while (x != 0)
        {
            if ((x & 1) != 0) result = mult * result % p;
            x >>= 1;
            mult = mult * mult % p;
        }
        return (uint)result;
    }

    // =========================================================
    // Paket biçimlendirme
    // =========================================================

    private void FormatAndQueue(Packet packet)
    {
        var data = packet.GetBytes();
        if (!packet.Massive)
        {
            _outgoing.Add(BuildRaw(packet.Opcode, data, packet.Encrypted,
                securityBytes: !_serverMode && _flags.HasFlag(SecurityFlags.SecurityBytes)));
            return;
        }

        int parts = (data.Length + MassiveChunkSize - 1) / MassiveChunkSize;
        var header = new Packet(OpMassive).WriteByte(1).WriteUShort((ushort)parts).WriteUShort(packet.Opcode);
        _outgoing.Add(BuildRaw(OpMassive, header.GetBytes(), false, !_serverMode && _flags.HasFlag(SecurityFlags.SecurityBytes)));
        for (int offset = 0; offset < data.Length; offset += MassiveChunkSize)
        {
            int len = Math.Min(MassiveChunkSize, data.Length - offset);
            var chunk = new Packet(OpMassive).WriteByte(0).WriteBytes(data.AsSpan(offset, len));
            _outgoing.Add(BuildRaw(OpMassive, chunk.GetBytes(), false, !_serverMode && _flags.HasFlag(SecurityFlags.SecurityBytes)));
        }
    }

    private byte[] BuildRaw(ushort opcode, byte[] data, bool encrypt, bool securityBytes)
    {
        if (data.Length >= 0x8000)
            throw new SecurityException("Paket çok büyük.");

        bool setFlag = encrypt && (_flags.HasFlag(SecurityFlags.Blowfish) || _flags.HasFlag(SecurityFlags.SecurityBytes));
        bool useBlowfish = encrypt && _flags.HasFlag(SecurityFlags.Blowfish);

        var raw = new byte[6 + data.Length];
        ushort sizeField = (ushort)(data.Length | (setFlag ? 0x8000 : 0));
        BitConverter.TryWriteBytes(raw.AsSpan(0), sizeField);
        BitConverter.TryWriteBytes(raw.AsSpan(2), opcode);
        data.CopyTo(raw, 6);

        if (securityBytes)
        {
            raw[4] = GenerateCountByte();
            raw[5] = GenerateCheckByte(raw);
        }

        if (!useBlowfish)
        {
            // Blowfish yokken bayrak sadece CRC hesabına girer, gönderilen pakette silinir.
            if (setFlag)
                BitConverter.TryWriteBytes(raw.AsSpan(0), (ushort)data.Length);
            return raw;
        }

        var encoded = _blowfish.Encode(raw.AsSpan(2, data.Length + 4));
        var result = new byte[2 + encoded.Length];
        result[0] = raw[0];
        result[1] = raw[1];
        encoded.CopyTo(result, 2);
        return result;
    }

    private void HandleMassive(byte[] payload)
    {
        var p = new Packet(OpMassive, data: payload);
        byte mode = p.ReadByte();
        if (mode == 1)
        {
            _massiveRemaining = p.ReadUShort();
            ushort opcode = p.ReadUShort();
            _massivePacket = new Packet(opcode, massive: true);
            return;
        }
        if (_massivePacket == null)
            throw new SecurityException("Başlıksız massive paket parçası.");
        _massivePacket.WriteBytes(p.ReadBytes(p.Remaining));
        if (--_massiveRemaining <= 0)
        {
            _incoming.Add(new Packet(_massivePacket.Opcode, massive: true, data: _massivePacket.GetBytes()));
            _massivePacket = null;
        }
    }

    // =========================================================
    // Count ve CRC baytları
    // =========================================================

    private void SetupCountByte(uint seed)
    {
        if (seed == 0) seed = 0x9ABFB3B6;
        uint mut = seed;
        uint mut1 = GenerateValue(ref mut);
        uint mut2 = GenerateValue(ref mut);
        uint mut3 = GenerateValue(ref mut);
        GenerateValue(ref mut);
        byte byte1 = (byte)((mut & 0xFF) ^ (mut3 & 0xFF));
        byte byte2 = (byte)((mut1 & 0xFF) ^ (mut2 & 0xFF));
        if (byte1 == 0) byte1 = 1;
        if (byte2 == 0) byte2 = 1;
        _countSeeds[0] = (byte)(byte1 ^ byte2);
        _countSeeds[1] = byte2;
        _countSeeds[2] = byte1;
    }

    private static uint GenerateValue(ref uint val)
    {
        for (int i = 0; i < 32; i++)
        {
            val = (((((((((((val >> 2) ^ val) >> 2) ^ val) >> 1) ^ val) >> 1) ^ val) >> 1) ^ val) & 1)
                  | ((((val & 1) << 31) | (val >> 1)) & 0xFFFFFFFE);
        }
        return val;
    }

    private byte GenerateCountByte()
    {
        byte result = (byte)(_countSeeds[2] * (~_countSeeds[0] + _countSeeds[1]));
        result = (byte)(result ^ (result >> 4));
        _countSeeds[0] = result;
        return result;
    }

    private void SetupCrc(uint seed)
    {
        uint poly = SecurityTables.CrcBase[seed & 0xFF];
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint v = i >> 1;
            if ((i & 1) != 0) v ^= poly;
            for (int bit = 0; bit < 7; bit++)
                v = (v & 1) != 0 ? (v >> 1) ^ poly : v >> 1;
            table[i] = v;
        }
        _crcTable = table;
    }

    private byte GenerateCheckByte(byte[] stream)
    {
        var table = _crcTable ?? throw new SecurityException("CRC tablosu hazır değil.");
        uint checksum = 0xFFFFFFFF;
        foreach (byte b in stream)
            checksum = (checksum >> 8) ^ table[(b ^ checksum) & 0xFF];
        return (byte)((checksum >> 24) + (checksum >> 8) + (checksum >> 16) + checksum);
    }

    private static uint NextUInt() => (uint)Random.Shared.NextInt64(0, 1L << 32);
    private static ulong NextULong() => ((ulong)NextUInt() << 32) | NextUInt();
}
