using System.Text;

namespace ProjectNatanz.Core.Network;

/// <summary>Silkroad paketi: opcode + payload. Okuma ve yazma aynı sınıfta.</summary>
public sealed class Packet
{
    static Packet()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        // Client, Windows'un ANSI kod sayfasını kullanır (TR için 1254).
        TextEncoding = Encoding.GetEncoding(0);
    }

    public static Encoding TextEncoding { get; set; }

    private readonly MemoryStream _stream;
    private readonly BinaryReader _reader;
    private readonly BinaryWriter _writer;

    public ushort Opcode { get; }
    public bool Encrypted { get; }
    public bool Massive { get; }

    public Packet(ushort opcode, bool encrypted = false, bool massive = false, byte[]? data = null)
    {
        if (encrypted && massive)
            throw new ArgumentException("Paket hem massive hem encrypted olamaz.");
        Opcode = opcode;
        Encrypted = encrypted;
        Massive = massive;
        _stream = new MemoryStream();
        if (data != null)
        {
            _stream.Write(data);
            _stream.Position = 0;
        }
        _reader = new BinaryReader(_stream);
        _writer = new BinaryWriter(_stream);
    }

    public byte[] GetBytes() => _stream.ToArray();
    public int Length => (int)_stream.Length;
    public int Remaining => (int)(_stream.Length - _stream.Position);
    public int Position { get => (int)_stream.Position; set => _stream.Position = value; }

    /// <summary>Okuma konumunu başa alır.</summary>
    public Packet Rewind() { _stream.Position = 0; return this; }

    /// <summary>Aynı içerikle yeni paket (okuma konumu başta).</summary>
    public Packet Clone() => new(Opcode, Encrypted, Massive, GetBytes());

    // ---- okuma ----
    public byte ReadByte() => _reader.ReadByte();
    public bool ReadBool() => _reader.ReadByte() != 0;
    public ushort ReadUShort() => _reader.ReadUInt16();
    public short ReadShort() => _reader.ReadInt16();
    public uint ReadUInt() => _reader.ReadUInt32();
    public int ReadInt() => _reader.ReadInt32();
    public ulong ReadULong() => _reader.ReadUInt64();
    public float ReadFloat() => _reader.ReadSingle();
    public byte[] ReadBytes(int count) => _reader.ReadBytes(count);

    /// <summary>ushort uzunluk + ANSI metin.</summary>
    public string ReadAscii() => TextEncoding.GetString(_reader.ReadBytes(_reader.ReadUInt16()));

    /// <summary>ushort karakter sayısı + UTF-16 metin.</summary>
    public string ReadUnicode() => Encoding.Unicode.GetString(_reader.ReadBytes(_reader.ReadUInt16() * 2));

    // ---- yazma ----
    public Packet WriteByte(byte v) { _writer.Write(v); return this; }
    public Packet WriteBool(bool v) { _writer.Write((byte)(v ? 1 : 0)); return this; }
    public Packet WriteUShort(ushort v) { _writer.Write(v); return this; }
    public Packet WriteShort(short v) { _writer.Write(v); return this; }
    public Packet WriteUInt(uint v) { _writer.Write(v); return this; }
    public Packet WriteInt(int v) { _writer.Write(v); return this; }
    public Packet WriteULong(ulong v) { _writer.Write(v); return this; }
    public Packet WriteFloat(float v) { _writer.Write(v); return this; }
    public Packet WriteBytes(ReadOnlySpan<byte> v) { _writer.Write(v); return this; }

    public Packet WriteAscii(string v)
    {
        var bytes = TextEncoding.GetBytes(v);
        _writer.Write((ushort)bytes.Length);
        _writer.Write(bytes);
        return this;
    }

    public override string ToString() => $"0x{Opcode:X4} len={Length}{(Encrypted ? " enc" : "")}{(Massive ? " massive" : "")}";
}
