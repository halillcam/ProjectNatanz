using System.Text;
using ProjectNatanz.Core.Network.Security;

namespace ProjectNatanz.Core.Data;

/// <summary>
/// Salt okunur Media.pk2 arşiv okuyucusu (Blowfish ile şifreli dizin blokları).
/// Klasörler <see cref="ReadDirectory(long)"/> ile gezilir, dosyalar <see cref="ReadFile"/> ile okunur.
/// </summary>
public sealed class Pk2Archive : IDisposable
{
    public const string DefaultKey = "169841";
    private const long RootBlock = 256;
    private static readonly byte[] DefaultBaseKey = { 0x03, 0xF8, 0xE4, 0x44, 0x88, 0x99, 0x3F, 0x64, 0xFE, 0x35 };

    private readonly FileStream _fs;
    private readonly bool _encrypted;
    private readonly Blowfish _blowfish = new();

    /// <summary>Dizin girdisi: Type 1 = klasör, 2 = dosya.</summary>
    public readonly record struct Entry(byte Type, long Pos, uint Size)
    {
        public bool IsFolder => Type == 1;
        public bool IsFile => Type == 2;
    }

    public Pk2Archive(string path, string key = DefaultKey)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Media.pk2 bulunamadı.", path);

        _fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        byte[] header = new byte[256];
        _fs.ReadExactly(header);
        _encrypted = header[34] != 0;

        if (_encrypted)
        {
            byte[] ascii = Encoding.ASCII.GetBytes(key);
            byte[] finalKey = new byte[ascii.Length];
            for (int i = 0; i < ascii.Length; i++)
                finalKey[i] = (byte)(ascii[i] ^ DefaultBaseKey[i % DefaultBaseKey.Length]);
            _blowfish.Initialize(finalKey);
        }
    }

    /// <summary>Kök klasörün girdileri.</summary>
    public Dictionary<string, Entry> ReadRoot() => ReadDirectory(RootBlock);

    /// <summary>Bir klasör bloğu zincirindeki tüm girdiler (ad büyük/küçük harf duyarsız).</summary>
    public Dictionary<string, Entry> ReadDirectory(long blockPos)
    {
        var map = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        byte[] block = new byte[2560];
        while (blockPos != 0)
        {
            _fs.Position = blockPos;
            _fs.ReadExactly(block);
            byte[] plain = _encrypted ? _blowfish.Decode(block) : block;

            long nextChain = 0;
            for (int i = 0; i < 20; i++)
            {
                int o = i * 128;
                byte type = plain[o];
                if (type == 0) continue;
                int nameEnd = Array.IndexOf(plain, (byte)0, o + 1, 81);
                string name = Encoding.ASCII.GetString(plain, o + 1, nameEnd < 0 ? 81 : nameEnd - (o + 1));
                long pos = BitConverter.ToInt64(plain, o + 106);
                uint size = BitConverter.ToUInt32(plain, o + 114);
                long nc = BitConverter.ToInt64(plain, o + 118);
                if (nc != 0) nextChain = nc;
                map[name] = new Entry(type, pos, size);
            }
            blockPos = nextChain;
        }
        return map;
    }

    /// <summary>Kökten başlayarak klasör yolunu izler (ör. "server_dep", "silkroad", "textdata"). Bulunamazsa null.</summary>
    public Dictionary<string, Entry>? OpenFolder(params string[] path)
    {
        var dir = ReadRoot();
        foreach (var folder in path)
        {
            if (!dir.TryGetValue(folder, out var sub) || !sub.IsFolder)
                return null;
            dir = ReadDirectory(sub.Pos);
        }
        return dir;
    }

    public byte[] ReadFile(Entry entry)
    {
        _fs.Position = entry.Pos;
        var data = new byte[entry.Size];
        _fs.ReadExactly(data);
        return data;
    }

    public void Dispose() => _fs.Dispose();
}
