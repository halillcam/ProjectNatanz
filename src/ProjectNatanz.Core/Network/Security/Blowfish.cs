namespace ProjectNatanz.Core.Network.Security;

/// <summary>
/// Silkroad Blowfish'i: standart Blowfish (ECB), ama 32-bit kelimeler little-endian okunur/yazılır.
/// </summary>
internal sealed class Blowfish
{
    private readonly uint[] _p = new uint[18];
    private readonly uint[] _s = new uint[1024];

    public void Initialize(ReadOnlySpan<byte> key)
    {
        Array.Copy(SecurityTables.BlowfishP, _p, 18);
        Array.Copy(SecurityTables.BlowfishS, _s, 1024);

        int j = 0;
        for (int i = 0; i < 18; i++)
        {
            uint data = 0;
            for (int k = 0; k < 4; k++)
            {
                data = (data << 8) | key[j];
                j = (j + 1) % key.Length;
            }
            _p[i] ^= data;
        }

        uint l = 0, r = 0;
        for (int i = 0; i < 18; i += 2)
        {
            Encipher(ref l, ref r);
            _p[i] = l;
            _p[i + 1] = r;
        }
        for (int i = 0; i < 1024; i += 2)
        {
            Encipher(ref l, ref r);
            _s[i] = l;
            _s[i + 1] = r;
        }
    }

    public static int GetOutputLength(int length) => (length + 7) & ~7;

    /// <summary>Veriyi 8 bayta tamamlayıp şifreler.</summary>
    public byte[] Encode(ReadOnlySpan<byte> input)
    {
        var output = new byte[GetOutputLength(input.Length)];
        input.CopyTo(output);
        for (int i = 0; i < output.Length; i += 8)
        {
            uint l = BitConverter.ToUInt32(output, i);
            uint r = BitConverter.ToUInt32(output, i + 4);
            Encipher(ref l, ref r);
            BitConverter.TryWriteBytes(output.AsSpan(i), l);
            BitConverter.TryWriteBytes(output.AsSpan(i + 4), r);
        }
        return output;
    }

    /// <summary>Uzunluğu 8'in katı olan veriyi çözer.</summary>
    public byte[] Decode(ReadOnlySpan<byte> input)
    {
        if (input.Length % 8 != 0)
            throw new ArgumentException("Blowfish girdisi 8'in katı olmalı.");
        var output = input.ToArray();
        for (int i = 0; i < output.Length; i += 8)
        {
            uint l = BitConverter.ToUInt32(output, i);
            uint r = BitConverter.ToUInt32(output, i + 4);
            Decipher(ref l, ref r);
            BitConverter.TryWriteBytes(output.AsSpan(i), l);
            BitConverter.TryWriteBytes(output.AsSpan(i + 4), r);
        }
        return output;
    }

    private uint F(uint x) =>
        ((_s[x >> 24] + _s[256 + ((x >> 16) & 0xFF)]) ^ _s[512 + ((x >> 8) & 0xFF)]) + _s[768 + (x & 0xFF)];

    private void Encipher(ref uint l, ref uint r)
    {
        for (int i = 0; i < 16; i++)
        {
            l ^= _p[i];
            r ^= F(l);
            (l, r) = (r, l);
        }
        (l, r) = (r, l);
        r ^= _p[16];
        l ^= _p[17];
    }

    private void Decipher(ref uint l, ref uint r)
    {
        for (int i = 17; i > 1; i--)
        {
            l ^= _p[i];
            r ^= F(l);
            (l, r) = (r, l);
        }
        (l, r) = (r, l);
        r ^= _p[1];
        l ^= _p[0];
    }
}
