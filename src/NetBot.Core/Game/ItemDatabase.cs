using System.Text;
using NetBot.Core.Network.Security;

namespace NetBot.Core.Game;

public enum ConsumableKind
{
    None,
    HpPotion,
    MpPotion,
    VigorPotion,
    UniversalPill,
    PurificationPill,
    ReturnScroll,
}

public sealed record CharacterObjInfo(
    uint Id,
    string CodeName,
    byte TypeId1,
    byte TypeId2,
    byte TypeId3,
    byte TypeId4)
{
    public bool IsPlayer => TypeId1 == 1 && TypeId2 == 1;
    public bool IsMob => TypeId1 == 1 && TypeId2 == 2 && TypeId3 == 1;
}

public sealed record SkillInfo(
    uint Id,
    string CodeName,
    uint CooldownMs,
    bool IsResSkill,
    bool IsGroupRes)
{
    public string DisplayName
    {
        get
        {
            if (CodeName.StartsWith("SKILL_CH_WATER_RESURRECTION_", StringComparison.OrdinalIgnoreCase))
                return $"Force Res ({CodeName["SKILL_CH_WATER_RESURRECTION_".Length..]}) [#{Id}]";
            if (CodeName.StartsWith("SKILL_EU_CLERIC_REBIRTHA_", StringComparison.OrdinalIgnoreCase))
                return $"Cleric Res ({CodeName["SKILL_EU_CLERIC_REBIRTHA_".Length..]}) [#{Id}]";
            return $"{CodeName} [#{Id}]";
        }
    }

    public override string ToString() => DisplayName;
}

public sealed record ItemInfo(
    uint Id,
    string CodeName,
    byte CashItem,
    byte TypeId1,
    byte TypeId2,
    byte TypeId3,
    byte TypeId4)
{
    /// <summary>0x704C eşya kullanım paketindeki 16-bit tür bayrağı.</summary>
    public ushort UseTypeFlag =>
        (ushort)(CashItem | (TypeId1 << 2) | (TypeId2 << 5) | (TypeId3 << 7) | (TypeId4 << 11));

    public ConsumableKind ConsumableKind
    {
        get
        {
            if (TypeId1 != 3 || TypeId2 != 3) return ConsumableKind.None;
            if (TypeId3 == 1)
            {
                return TypeId4 switch
                {
                    1 => ConsumableKind.HpPotion,
                    2 => ConsumableKind.MpPotion,
                    3 => ConsumableKind.VigorPotion,
                    _ => ConsumableKind.None,
                };
            }
            if (TypeId3 == 2)
            {
                if (TypeId4 == 6) return ConsumableKind.UniversalPill;
                if (TypeId4 == 1 && !CodeName.StartsWith("ITEM_QNO_", StringComparison.OrdinalIgnoreCase))
                    return ConsumableKind.PurificationPill;
            }
            if (TypeId3 == 3 && TypeId4 == 1 &&
                !CodeName.Contains("THIEFDEN", StringComparison.OrdinalIgnoreCase))
            {
                return ConsumableKind.ReturnScroll;
            }
            return ConsumableKind.None;
        }
    }
}

/// <summary>
/// Media.pk2 içindeki <c>itemdata_*.txt</c> ve <c>characterdata_*.txt</c> dosyalarından
/// eşya ve karakter/mob nesne türlerini yükler.
/// </summary>
public sealed class ItemDatabase
{
    private static readonly byte[] DefaultBaseKey = { 0x03, 0xF8, 0xE4, 0x44, 0x88, 0x99, 0x3F, 0x64, 0xFE, 0x35 };

    private readonly Dictionary<uint, ItemInfo> _items = new();
    private readonly Dictionary<uint, CharacterObjInfo> _characters = new();
    private readonly Dictionary<uint, SkillInfo> _resSkills = new();

    public int Count => _items.Count;
    public int CharacterCount => _characters.Count;
    public int ResSkillCount => _resSkills.Count;

    public bool TryGet(uint refItemId, out ItemInfo info) => _items.TryGetValue(refItemId, out info!);
    public bool TryGetCharacter(uint refObjId, out CharacterObjInfo info) => _characters.TryGetValue(refObjId, out info!);
    public bool TryGetResSkill(uint skillId, out SkillInfo info) => _resSkills.TryGetValue(skillId, out info!);
    public bool IsPlayerObj(uint refObjId) => _characters.TryGetValue(refObjId, out var c) && c.IsPlayer;

    public static ItemDatabase LoadFromMediaPk2(string mediaPk2Path, string key = "169841")
    {
        var db = new ItemDatabase();
        if (!File.Exists(mediaPk2Path))
            throw new FileNotFoundException("Media.pk2 bulunamadı.", mediaPk2Path);

        using var fs = new FileStream(mediaPk2Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        byte[] header = new byte[256];
        fs.ReadExactly(header);
        bool encrypted = header[34] != 0;

        var blowfish = new Blowfish();
        if (encrypted)
        {
            byte[] ascii = Encoding.ASCII.GetBytes(key);
            byte[] finalKey = new byte[ascii.Length];
            for (int i = 0; i < ascii.Length; i++)
                finalKey[i] = (byte)(ascii[i] ^ DefaultBaseKey[i % DefaultBaseKey.Length]);
            blowfish.Initialize(finalKey);
        }

        Dictionary<string, (byte Type, long Pos, uint Size)> ReadDir(long blockPos)
        {
            var map = new Dictionary<string, (byte, long, uint)>(StringComparer.OrdinalIgnoreCase);
            byte[] block = new byte[2560];
            while (blockPos != 0)
            {
                fs.Position = blockPos;
                fs.ReadExactly(block);
                byte[] plain = encrypted ? blowfish.Decode(block) : block;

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
                    map[name] = (type, pos, size);
                }
                blockPos = nextChain;
            }
            return map;
        }

        byte[] ReadEntry(long pos, uint size)
        {
            fs.Position = pos;
            var data = new byte[size];
            fs.ReadExactly(data);
            return data;
        }

        var dir = ReadDir(256);
        foreach (var folder in new[] { "server_dep", "silkroad", "textdata" })
        {
            if (!dir.TryGetValue(folder, out var sub) || sub.Type != 1)
                throw new InvalidDataException($"Media.pk2 içinde '{folder}' klasörü bulunamadı.");
            dir = ReadDir(sub.Pos);
        }

        IEnumerable<string> itemFiles;
        if (dir.TryGetValue("itemdata.txt", out var manifest) && manifest.Type == 2)
        {
            string manifestText = DecodeText(ReadEntry(manifest.Pos, manifest.Size));
            itemFiles = manifestText
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0 && dir.TryGetValue(s, out var e) && e.Type == 2);
        }
        else
        {
            itemFiles = dir
                .Where(kv => kv.Value.Type == 2 && kv.Key.StartsWith("itemdata_", StringComparison.OrdinalIgnoreCase))
                .Select(kv => kv.Key);
        }

        foreach (var fileName in itemFiles)
        {
            var entry = dir[fileName];
            string text = DecodeText(ReadEntry(entry.Pos, entry.Size));
            ParseItemDataText(text, db._items);
        }

        IEnumerable<string> charFiles;
        if (dir.TryGetValue("characterdata.txt", out var charManifest) && charManifest.Type == 2)
        {
            string manifestText = DecodeText(ReadEntry(charManifest.Pos, charManifest.Size));
            charFiles = manifestText
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0 && dir.TryGetValue(s, out var e) && e.Type == 2);
        }
        else
        {
            charFiles = dir
                .Where(kv => kv.Value.Type == 2 && kv.Key.StartsWith("characterdata_", StringComparison.OrdinalIgnoreCase))
                .Select(kv => kv.Key);
        }

        foreach (var fileName in charFiles)
        {
            var entry = dir[fileName];
            string text = DecodeText(ReadEntry(entry.Pos, entry.Size));
            ParseCharacterDataText(text, db._characters);
        }

        IEnumerable<string> skillFiles;
        if (dir.TryGetValue("skilldata.txt", out var skillManifest) && skillManifest.Type == 2)
        {
            string manifestText = DecodeText(ReadEntry(skillManifest.Pos, skillManifest.Size));
            skillFiles = manifestText
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0 && dir.TryGetValue(s, out var e) && e.Type == 2);
        }
        else
        {
            skillFiles = dir
                .Where(kv => kv.Value.Type == 2 &&
                             kv.Key.StartsWith("skilldata_", StringComparison.OrdinalIgnoreCase) &&
                             !kv.Key.EndsWith("enc.txt", StringComparison.OrdinalIgnoreCase))
                .Select(kv => kv.Key);
        }

        foreach (var fileName in skillFiles)
        {
            var entry = dir[fileName];
            byte[] raw = ReadEntry(entry.Pos, entry.Size);
            if (raw.Length < 4 || raw[0] != 0xFF || raw[1] != 0xFE) continue;
            string text = DecodeText(raw);
            ParseResSkillsText(text, db._resSkills);
        }

        return db;
    }

    private static void ParseResSkillsText(string text, Dictionary<uint, SkillInfo> target)
    {
        var span = text.AsSpan();
        int lineStart = 0;
        while (lineStart < span.Length)
        {
            int nl = span[lineStart..].IndexOf('\n');
            var line = nl < 0 ? span[lineStart..] : span.Slice(lineStart, nl);
            lineStart = nl < 0 ? span.Length : lineStart + nl + 1;

            if (line.Length < 20 || line[0] != '1' || line[1] != '\t')
                continue;

            int pos = 2;
            uint id = 0;
            string codeName = "";
            uint cooldown = 4000;
            bool valid = true;

            for (int col = 1; col <= 14; col++)
            {
                int tab = pos < line.Length ? line[pos..].IndexOf('\t') : -1;
                var field = tab < 0 ? line[pos..] : line.Slice(pos, tab);
                if (tab < 0 && col < 14) { valid = false; break; }
                pos = tab < 0 ? line.Length : pos + tab + 1;

                switch (col)
                {
                    case 1:
                        if (!uint.TryParse(field, out id)) valid = false;
                        break;
                    case 3:
                        if (!IsResSkillCode(field)) { valid = false; break; }
                        codeName = field.ToString();
                        break;
                    case 14:
                        uint.TryParse(field.TrimEnd('\r'), out cooldown);
                        break;
                }
                if (!valid) break;
            }

            if (valid && id != 0 && codeName.Length > 0)
            {
                bool isGroup = codeName.Contains("_GROUP_", StringComparison.OrdinalIgnoreCase);
                target[id] = new SkillInfo(id, codeName, cooldown, IsResSkill: true, IsGroupRes: isGroup);
            }
        }
    }

    private static bool IsResSkillCode(ReadOnlySpan<char> code) =>
        code.StartsWith("SKILL_CH_WATER_RESURRECTION_", StringComparison.OrdinalIgnoreCase) ||
        code.StartsWith("SKILL_EU_CLERIC_REBIRTHA_", StringComparison.OrdinalIgnoreCase);

    private static void ParseCharacterDataText(string text, Dictionary<uint, CharacterObjInfo> target)
    {
        var span = text.AsSpan();
        int lineStart = 0;
        while (lineStart < span.Length)
        {
            int nl = span[lineStart..].IndexOf('\n');
            var line = nl < 0 ? span[lineStart..] : span.Slice(lineStart, nl);
            lineStart = nl < 0 ? span.Length : lineStart + nl + 1;

            if (line.Length < 10 || line[0] != '1' || line[1] != '\t')
                continue;

            int pos = 2;
            uint id = 0;
            string codeName = "";
            byte t1 = 0, t2 = 0, t3 = 0, t4 = 0;
            bool valid = true;

            for (int col = 1; col <= 12; col++)
            {
                int tab = pos < line.Length ? line[pos..].IndexOf('\t') : -1;
                var field = tab < 0 ? line[pos..] : line.Slice(pos, tab);
                if (tab < 0 && col < 12) { valid = false; break; }
                pos = tab < 0 ? line.Length : pos + tab + 1;

                switch (col)
                {
                    case 1:
                        if (!uint.TryParse(field, out id)) valid = false;
                        break;
                    case 2:
                        codeName = field.ToString();
                        break;
                    case 9:
                        byte.TryParse(field, out t1);
                        break;
                    case 10:
                        byte.TryParse(field, out t2);
                        break;
                    case 11:
                        byte.TryParse(field, out t3);
                        break;
                    case 12:
                        byte.TryParse(field.TrimEnd('\r'), out t4);
                        break;
                }
                if (!valid) break;
            }

            if (valid && id != 0)
                target[id] = new CharacterObjInfo(id, codeName, t1, t2, t3, t4);
        }
    }

    private static string DecodeText(byte[] bytes)
    {
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        return Encoding.UTF8.GetString(bytes);
    }

    private static void ParseItemDataText(string text, Dictionary<uint, ItemInfo> target)
    {
        var span = text.AsSpan();
        int lineStart = 0;
        while (lineStart < span.Length)
        {
            int nl = span[lineStart..].IndexOf('\n');
            var line = nl < 0 ? span[lineStart..] : span.Slice(lineStart, nl);
            lineStart = nl < 0 ? span.Length : lineStart + nl + 1;

            if (line.Length < 10 || line[0] != '1' || line[1] != '\t')
                continue;

            // Yalnızca ilk 13 sütun okunur: 0=Service, 1=ID, 2=CodeName128, 7=CashItem, 9..12=TypeID1..4.
            int pos = 2;
            uint id = 0;
            string codeName = "";
            byte cash = 0, t1 = 0, t2 = 0, t3 = 0, t4 = 0;
            bool valid = true;

            for (int col = 1; col <= 12; col++)
            {
                int tab = pos < line.Length ? line[pos..].IndexOf('\t') : -1;
                var field = tab < 0 ? line[pos..] : line.Slice(pos, tab);
                if (tab < 0 && col < 12) { valid = false; break; }
                pos = tab < 0 ? line.Length : pos + tab + 1;

                switch (col)
                {
                    case 1:
                        if (!uint.TryParse(field, out id)) valid = false;
                        break;
                    case 2:
                        codeName = field.ToString();
                        break;
                    case 7:
                        byte.TryParse(field, out cash);
                        break;
                    case 9:
                        byte.TryParse(field, out t1);
                        break;
                    case 10:
                        byte.TryParse(field, out t2);
                        break;
                    case 11:
                        byte.TryParse(field, out t3);
                        break;
                    case 12:
                        byte.TryParse(field.TrimEnd('\r'), out t4);
                        break;
                }
                if (!valid) break;
            }

            if (valid && id != 0)
                target[id] = new ItemInfo(id, codeName, cash, t1, t2, t3, t4);
        }
    }
}
