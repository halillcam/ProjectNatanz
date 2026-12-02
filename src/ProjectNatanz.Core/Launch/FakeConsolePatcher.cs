using System.Text;
using ProjectNatanz.Core.Network.Security;

namespace ProjectNatanz.Core.Launch;

/// <summary>
/// Media.pk2 → resinfo\ginterface.txt içindeki <c>GDR_GAMEGUIDE:CIFGameGuide</c> satırını
/// <c>CIFConsole</c> ile değiştirerek oyundaki Game Guide penceresi yerine konsolu açtırır.
/// Değişiklik dosya boyutunu korur ("CIFGameGuide\r\n" (14 bayt) ⇄ "CIFConsole\r\n\r\n" (14 bayt));
/// böylece pk2 dizin girdisine ve şifreli bloklara dokunulmaz, kapatınca birebir geri alınır.
/// </summary>
public static class FakeConsolePatcher
{
    private const string Pk2Key = "169841";
    private static readonly byte[] BaseKey = { 0x03, 0xF8, 0xE4, 0x44, 0x88, 0x99, 0x3F, 0x64, 0xFE, 0x35 };
    private static readonly byte[] Original = Encoding.ASCII.GetBytes("GDR_GAMEGUIDE:CIFGameGuide\r\n");
    private static readonly byte[] Patched = Encoding.ASCII.GetBytes("GDR_GAMEGUIDE:CIFConsole\r\n\r\n");
    private static readonly byte[] PatchedNoPad = Encoding.ASCII.GetBytes("GDR_GAMEGUIDE:CIFConsole\r\n");

    public enum State { Unknown, Disabled, Enabled, EnabledManual }

    /// <summary>Media.pk2'deki mevcut durumu okur (yalnızca okuma).</summary>
    public static State GetState(string mediaPk2Path)
    {
        using var fs = new FileStream(mediaPk2Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var (pos, size) = Locate(fs);
        var data = ReadAt(fs, pos, size);
        if (IndexOf(data, Original) >= 0) return State.Disabled;
        if (IndexOf(data, Patched) >= 0) return State.Enabled;
        if (IndexOf(data, PatchedNoPad) >= 0) return State.EnabledManual;
        return State.Unknown;
    }

    /// <summary>
    /// Fake console'u açar/kapatır. Client açıkken Media.pk2 kilitli olabilir; o durumda false döner.
    /// İlk değişiklikten önce orijinal ginterface.txt <paramref name="backupDir"/> içine yedeklenir.
    /// </summary>
    public static bool SetEnabled(string mediaPk2Path, bool enable, string backupDir, Action<string>? log)
    {
        try
        {
            using var fs = new FileStream(mediaPk2Path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
            var (pos, size) = Locate(fs);
            var data = ReadAt(fs, pos, size);

            Directory.CreateDirectory(backupDir);
            string backup = Path.Combine(backupDir, "ginterface.txt.orig");
            if (!File.Exists(backup) && IndexOf(data, Original) >= 0)
                File.WriteAllBytes(backup, data);

            byte[] from = enable ? Original : Patched;
            byte[] to = enable ? Patched : Original;
            int idx = IndexOf(data, from);
            if (idx < 0)
            {
                if (enable && IndexOf(data, Patched) >= 0 || enable && IndexOf(data, PatchedNoPad) >= 0)
                {
                    log?.Invoke("[Fake Console] Zaten açık.");
                    return true;
                }
                if (!enable && IndexOf(data, Original) >= 0)
                {
                    log?.Invoke("[Fake Console] Zaten kapalı (Game Guide).");
                    return true;
                }
                if (!enable && IndexOf(data, PatchedNoPad) >= 0)
                {
                    log?.Invoke("[Fake Console] Elle yapılmış (boyutu değişmiş) düzenleme bulundu; güvenli geri alınamaz. pk2 düzenleyiciyle CIFGameGuide olarak geri yazın.");
                    return false;
                }
                log?.Invoke("[Fake Console] ginterface.txt içinde GDR_GAMEGUIDE satırı bulunamadı.");
                return false;
            }

            fs.Position = pos + idx;
            fs.Write(to);
            fs.Flush(true);

            // Doğrula
            var check = ReadAt(fs, pos, size);
            bool ok = IndexOf(check, to) >= 0;
            log?.Invoke(ok
                ? $"[Fake Console] {(enable ? "Açıldı: Game Guide yerine Console" : "Kapatıldı: Game Guide geri yüklendi")} (client'ı yeniden başlatınca geçerli)."
                : "[Fake Console] Yazma doğrulanamadı!");
            return ok;
        }
        catch (IOException ex)
        {
            log?.Invoke($"[Fake Console] Media.pk2 yazılamadı (client açık olabilir): {ex.Message}");
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            log?.Invoke($"[Fake Console] Erişim reddedildi: {ex.Message}");
            return false;
        }
    }

    private static (long Pos, int Size) Locate(FileStream fs)
    {
        var header = new byte[256];
        fs.Position = 0;
        fs.ReadExactly(header);
        bool encrypted = header[34] != 0;
        var bf = new Blowfish();
        if (encrypted)
        {
            byte[] ascii = Encoding.ASCII.GetBytes(Pk2Key);
            var key = new byte[ascii.Length];
            for (int i = 0; i < ascii.Length; i++) key[i] = (byte)(ascii[i] ^ BaseKey[i % BaseKey.Length]);
            bf.Initialize(key);
        }

        Dictionary<string, (byte Type, long Pos, uint Size)> ReadDir(long blockPos)
        {
            var map = new Dictionary<string, (byte, long, uint)>(StringComparer.OrdinalIgnoreCase);
            var block = new byte[2560];
            while (blockPos != 0)
            {
                fs.Position = blockPos;
                fs.ReadExactly(block);
                byte[] plain = encrypted ? bf.Decode(block) : block;
                long next = 0;
                for (int i = 0; i < 20; i++)
                {
                    int o = i * 128;
                    byte type = plain[o];
                    if (type == 0) continue;
                    int end = Array.IndexOf(plain, (byte)0, o + 1, 81);
                    string name = Encoding.ASCII.GetString(plain, o + 1, end < 0 ? 81 : end - (o + 1));
                    long chain = BitConverter.ToInt64(plain, o + 118);
                    if (chain != 0) next = chain;
                    map[name] = (type, BitConverter.ToInt64(plain, o + 106), BitConverter.ToUInt32(plain, o + 114));
                }
                blockPos = next;
            }
            return map;
        }

        var root = ReadDir(256);
        if (!root.TryGetValue("resinfo", out var res) || res.Type != 1)
            throw new InvalidDataException("Media.pk2 içinde resinfo klasörü yok.");
        var dir = ReadDir(res.Pos);
        if (!dir.TryGetValue("ginterface.txt", out var file) || file.Type != 2)
            throw new InvalidDataException("resinfo\\ginterface.txt bulunamadı.");
        return (file.Pos, (int)file.Size);
    }

    private static byte[] ReadAt(FileStream fs, long pos, int size)
    {
        var data = new byte[size];
        fs.Position = pos;
        fs.ReadExactly(data);
        return data;
    }

    private static int IndexOf(byte[] haystack, byte[] needle)
    {
        for (int i = 0; i <= haystack.Length - needle.Length; i++)
        {
            int j = 0;
            while (j < needle.Length && haystack[i + j] == needle[j]) j++;
            if (j == needle.Length) return i;
        }
        return -1;
    }
}
