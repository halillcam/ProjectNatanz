using System.Text;

namespace ProjectNatanz.Core.Data;

/// <summary>
/// Media.pk2 içindeki <c>itemdata_*.txt</c> ve <c>characterdata_*.txt</c> dosyalarından
/// eşya ve karakter/mob nesne türlerini yükler.
/// </summary>
public sealed class ItemDatabase
{
    private readonly Dictionary<uint, ItemInfo> _items = new();
    private readonly Dictionary<uint, CharacterObjInfo> _characters = new();
    private readonly Dictionary<uint, SkillInfo> _resSkills = new();
    private readonly Dictionary<uint, SkillInfo> _skills = new();
    private readonly HashSet<uint> _gmSkillIds = new();
    private readonly HashSet<uint> _passiveSkillIds = new();
    private readonly HashSet<uint> _creatorBuffSkillIds = new();
    private readonly Dictionary<ushort, string> _regionNames = new();

    public int Count => _items.Count;
    public int CharacterCount => _characters.Count;
    public int ResSkillCount => _resSkills.Count;
    public int SkillFilesFound { get; private set; }
    public int SkillFilesParsed { get; private set; }

    public bool TryGet(uint refItemId, out ItemInfo info) => _items.TryGetValue(refItemId, out info!);
    public bool TryGetCharacter(uint refObjId, out CharacterObjInfo info) => _characters.TryGetValue(refObjId, out info!);
    public bool TryGetResSkill(uint skillId, out SkillInfo info) => _resSkills.TryGetValue(skillId, out info!);
    private readonly List<ReverseMapPoint> _reverseMapPoints = new();

    /// <summary>Reverse Return Scroll harita noktaları.</summary>
    public IReadOnlyList<ReverseMapPoint> ReverseMapPoints => _reverseMapPoints;

    public bool TryGetSkill(uint skillId, out SkillInfo info) => _skills.TryGetValue(skillId, out info!);
    public int SkillCount => _skills.Count;

    /// <summary>Pasif / mastery skili (activity=0 veya *_PASSIVE_*): saldırı ve buff listelerine girmez.</summary>
    public bool IsPassive(uint skillId) => _passiveSkillIds.Contains(skillId);
    public int RegionNameCount => _regionNames.Count;

    /// <summary>Bölge (region) kimliğinden oyun içi bölge adı (textzonename.txt). Zindanlar dahil.</summary>
    public bool TryGetRegionName(ushort regionId, out string name) => _regionNames.TryGetValue(regionId, out name!);

    /// <summary>MOB_CH_MANGYANG_CLON -> Mangyang Clon; ITEM_ETC_HP_POTION_01 -> Hp Potion 01.</summary>
    public static string PrettyCodeName(string codeName)
    {
        if (string.IsNullOrWhiteSpace(codeName)) return "?";
        var parts = codeName.Split('_', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (parts.Count > 0 && parts[0] is "MOB" or "NPC" or "ITEM" or "COS" or "STRUCTURE" or "CHAR")
            parts.RemoveAt(0);
        if (parts.Count > 1 && parts[0] is "CH" or "EU" or "OA" or "SD" or "TK" or "KK" or "RM" or "WC" or "AM" or "CA" or "TQ" or "JUPITER" or "ETC" or "EVENT")
            parts.RemoveAt(0);
        return string.Join(" ", parts.Select(p => p.Length <= 1 ? p : char.ToUpperInvariant(p[0]) + p[1..].ToLowerInvariant()));
    }
    public IReadOnlyCollection<SkillInfo> GetAllResSkills() => _resSkills.Values;
    private List<string>? _uniqueNames;

    /// <summary>Media.pk2'deki tüm uniquelerin görünen adları (aynı adlı kopyalar tek satır).</summary>
    public IReadOnlyList<string> UniqueNames => _uniqueNames ??= _characters.Values
        .Where(c => c.IsUnique)
        .Select(c => c.DisplayName.Trim())
        .Where(n => n.Length > 1)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
        .ToList();

    /// <summary>Metinde bir unique adı tam kelime olarak geçiyor mu ("serisini" içindeki "Eris" sayılmaz; "Jupiter Room" oda adıdır).</summary>
    public bool MentionsUnique(string text) => UniqueNames.Any(n => n.Length >= 3 && ContainsWord(text, n));

    private static bool ContainsWord(string text, string word)
    {
        for (int i = text.IndexOf(word, StringComparison.OrdinalIgnoreCase); i >= 0;
             i = text.IndexOf(word, i + 1, StringComparison.OrdinalIgnoreCase))
        {
            int end = i + word.Length;
            if ((i == 0 || !char.IsLetterOrDigit(text[i - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end])) &&
                !text.AsSpan(end).StartsWith(" Room", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public IEnumerable<ItemInfo> Items => _items.Values;

    public bool IsPlayerObj(uint refObjId) => _characters.TryGetValue(refObjId, out var c) && c.IsPlayer;
    public bool IsGmSkill(uint skillId) => _gmSkillIds.Contains(skillId);
    public bool HasCreatorBuffByte(uint skillId) => _creatorBuffSkillIds.Contains(skillId);

    /// <summary>
    /// Media.pk2'den yüklenen tüm Res skilleri arasından her skill serisinin en yüksek seviyesini döner;
    /// Godly Rebirth Art ve Reverse Immolation en üstte önceliklendirilir.
    /// </summary>
    public List<SkillInfo> GetCatalogResSkills()
    {
        return _resSkills.Values
            .GroupBy(GetSkillFamilyKey, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(s => s.Id).First())
            .OrderByDescending(IsPriorityResSkill)
            .ThenBy(s => s.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string GetSkillFamilyKey(SkillInfo skill)
    {
        if (!string.IsNullOrWhiteSpace(skill.LocalizedName))
            return skill.LocalizedName.Trim();

        int lastUnderscore = skill.CodeName.LastIndexOf('_');
        if (lastUnderscore > 0 && int.TryParse(skill.CodeName[(lastUnderscore + 1)..], out _))
            return skill.CodeName[..lastUnderscore];
        return skill.CodeName;
    }

    private static int IsPriorityResSkill(SkillInfo s)
    {
        string name = s.LocalizedName ?? "";
        string code = s.CodeName;
        if (name.Contains("Godly Rebirth Art", StringComparison.OrdinalIgnoreCase) ||
            code.Contains("SKILL_CH_FORCE_REVIVAL", StringComparison.OrdinalIgnoreCase) ||
            code.StartsWith("SKILL_CH_WATER_RESURRECTION_E_", StringComparison.OrdinalIgnoreCase))
            return 3;
        if (name.Contains("Reverse Immolation", StringComparison.OrdinalIgnoreCase) ||
            code.Contains("SKILL_EU_CLERIC_RECOVERYA_GROUP", StringComparison.OrdinalIgnoreCase) ||
            code.StartsWith("SKILL_EU_CLERIC_REBIRTHB_", StringComparison.OrdinalIgnoreCase))
            return 2;
        if (name.Contains("Rebirth", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Reverse", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Resurrection", StringComparison.OrdinalIgnoreCase))
            return 1;
        return 0;
    }

    public static ItemDatabase LoadFromMediaPk2(string mediaPk2Path, string key = Pk2Archive.DefaultKey)
    {
        var db = new ItemDatabase();
        using var pk2 = new Pk2Archive(mediaPk2Path, key);
        var dir = pk2.ReadRoot();
        foreach (var folder in new[] { "server_dep", "silkroad", "textdata" })
        {
            if (!dir.TryGetValue(folder, out var sub) || !sub.IsFolder)
                throw new InvalidDataException($"Media.pk2 içinde '{folder}' klasörü bulunamadı.");
            dir = pk2.ReadDirectory(sub.Pos);
        }

        byte[] ReadEntry(long pos, uint size) => pk2.ReadFile(new Pk2Archive.Entry(2, pos, size));

        // Tüm SN_* isim çevirilerini (mob, eşya, skill) önce yükle.
        var nameMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tf in dir
            .Where(kv => kv.Value.Type == 2 &&
                         (kv.Key.StartsWith("textdata_equip&skill", StringComparison.OrdinalIgnoreCase) ||
                          kv.Key.StartsWith("textdata_object", StringComparison.OrdinalIgnoreCase)))
            .Select(kv => kv.Key)
            .ToList())
        {
            var entry = dir[tf];
            byte[] raw = ReadEntry(entry.Pos, entry.Size);
            if (!TryDecodePlainText(raw, out string text)) continue;
            ParseSkillNameLookup(text, nameMap);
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
            ParseItemDataText(text, db._items, nameMap);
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
            ParseCharacterDataText(text, db._characters, nameMap);
        }

        if (dir.TryGetValue("refoptionalteleport.txt", out var reverseEntry) && reverseEntry.Type == 2)
            ParseReverseMapPoints(DecodeText(ReadEntry(reverseEntry.Pos, reverseEntry.Size)), db._reverseMapPoints);

        if (dir.TryGetValue("textzonename.txt", out var zoneEntry) && zoneEntry.Type == 2 &&
            TryDecodePlainText(ReadEntry(zoneEntry.Pos, zoneEntry.Size), out string zoneText))
        {
            ParseZoneNames(zoneText, db._regionNames);
        }

        var skillNameMap = nameMap;

        // Hem skilldata.txt manifestindeki hem de klasördeki tüm skilldata_*.txt dosyalarını topla.
        var skillFileSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (dir.TryGetValue("skilldata.txt", out var skillManifest) && skillManifest.Type == 2)
        {
            string manifestText = DecodeText(ReadEntry(skillManifest.Pos, skillManifest.Size));
            foreach (var rawLine in manifestText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string s = rawLine.Trim();
                if (s.Length == 0) continue;
                if (dir.TryGetValue(s, out var e) && e.Type == 2)
                    skillFileSet.Add(s);
                if (s.EndsWith("enc.txt", StringComparison.OrdinalIgnoreCase))
                {
                    string plainSibling = s[..^7] + ".txt";
                    if (dir.TryGetValue(plainSibling, out var pe) && pe.Type == 2)
                        skillFileSet.Add(plainSibling);
                }
            }
        }

        foreach (var kv in dir)
        {
            if (kv.Value.Type == 2 &&
                kv.Key.StartsWith("skilldata_", StringComparison.OrdinalIgnoreCase) &&
                kv.Key.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            {
                skillFileSet.Add(kv.Key);
            }
        }

        // Düz metin (.txt) dosyalarını önce, enc dosyalarını sonra (eğer düz metin iseler) işle.
        db.SkillFilesFound = skillFileSet.Count;
        foreach (var fileName in skillFileSet.OrderBy(f => f.EndsWith("enc.txt", StringComparison.OrdinalIgnoreCase) ? 1 : 0))
        {
            var entry = dir[fileName];
            byte[] raw = ReadEntry(entry.Pos, entry.Size);
            if (fileName.EndsWith("enc.txt", StringComparison.OrdinalIgnoreCase) && !(raw.Length >= 2 && raw[0] == 0xFF && raw[1] == 0xFE))
                raw = DecryptSkillData(raw);
            if (!TryDecodePlainText(raw, out string text)) continue;
            db.SkillFilesParsed++;
            ParseSkillsText(text, skillNameMap, db._resSkills, db._gmSkillIds, db._creatorBuffSkillIds, db._skills, db._passiveSkillIds);
        }

        return db;
    }

    private static byte[]? _skillKey;

    /// <summary>
    /// skilldata_*enc.txt çözücü: şifreli bayt = düz bayt + anahtar[i % 82665] (mod 256).
    /// Anahtar, aynı Media.pk2'deki düz/enc dosya çiftlerinden çıkarılıp gömülü kaynak olarak eklendi.
    /// </summary>
    public static byte[] DecryptSkillData(byte[] data)
    {
        _skillKey ??= LoadSkillKey();
        if (_skillKey == null || _skillKey.Length == 0) return data;
        var key = _skillKey;
        var output = new byte[data.Length];
        for (int i = 0; i < data.Length; i++)
            output[i] = (byte)(data[i] - key[i % key.Length]);
        return output;
    }

    private static byte[]? LoadSkillKey()
    {
        using var s = typeof(ItemDatabase).Assembly.GetManifestResourceStream("skilldata_enc.key");
        if (s == null) return null;
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    /// <summary>refoptionalteleport.txt: <c>1, id, ad, SN, regionId, x, yükseklik, y, ...</c></summary>
    private static void ParseReverseMapPoints(string text, List<ReverseMapPoint> target)
    {
        foreach (var rawLine in text.Split('\n'))
        {
            var cols = rawLine.TrimEnd('\r').Split('\t');
            if (cols.Length < 8 || cols[0] != "1") continue;
            if (!uint.TryParse(cols[1], out uint id) || !int.TryParse(cols[4], out int region) ||
                !int.TryParse(cols[5], out int x) || !int.TryParse(cols[6], out int z) || !int.TryParse(cols[7], out int y))
                continue;
            ushort r = unchecked((ushort)region);
            target.Add(new ReverseMapPoint(id, new State.Position((byte)r, (byte)(r >> 8), x, y, z)));
        }
    }

    /// <summary>
    /// textzonename.txt (sekmeyle ayrılmış): <c>1, regionId, ..., [9] varsayılan ad, ..., [12] yerel ad</c>.
    /// Yerel (ör. Türkçe) ad varsa o, yoksa varsayılan ad kullanılır. Zindan kimlikleri negatif yazılır.
    /// </summary>
    private static void ParseZoneNames(string text, Dictionary<ushort, string> target)
    {
        foreach (var rawLine in text.Split('\n'))
        {
            var cols = rawLine.TrimEnd('\r').Split('\t');
            if (cols.Length < 10 || cols[0] != "1") continue;
            if (!int.TryParse(cols[1], out int id) || id < short.MinValue || id > ushort.MaxValue) continue;

            string name = cols.Length > 12 && IsZoneName(cols[12]) ? cols[12].Trim() : cols[9].Trim();
            if (!IsZoneName(name)) continue;
            target[unchecked((ushort)id)] = name;
        }
    }

    private static bool IsZoneName(string value) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim() is not ("0" or "xxx");

    private static bool TryDecodePlainText(byte[] raw, out string text)
    {
        text = "";
        if (raw.Length < 4) return false;

        if (raw[0] == 0xFF && raw[1] == 0xFE)
        {
            text = Encoding.Unicode.GetString(raw, 2, raw.Length - 2);
            return true;
        }

        if (raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF)
        {
            text = Encoding.UTF8.GetString(raw, 3, raw.Length - 3);
            return true;
        }

        // Şifreli (enc) ikili dosyaları hızlıca ele: düz metin dosyalar satır başında ASCII karakterler ve tab içerir.
        int sampleLen = Math.Min(raw.Length, 256);
        int printable = 0;
        bool hasTab = false;
        for (int i = 0; i < sampleLen; i++)
        {
            byte b = raw[i];
            if (b == (byte)'\t') { hasTab = true; printable++; }
            else if (b is (byte)'\r' or (byte)'\n' or (>= 0x20 and <= 0x7E)) printable++;
            else if (b == 0) return false;
        }

        if (!hasTab && printable < sampleLen * 8 / 10)
            return false;

        text = Encoding.UTF8.GetString(raw);
        return text.IndexOf('\t') >= 0;
    }

    private static void ParseSkillNameLookup(string text, Dictionary<string, string> map)
    {
        var span = text.AsSpan();
        int lineStart = 0;
        while (lineStart < span.Length)
        {
            int nl = span[lineStart..].IndexOf('\n');
            var line = nl < 0 ? span[lineStart..] : span.Slice(lineStart, nl);
            lineStart = nl < 0 ? span.Length : lineStart + nl + 1;

            if (line.Length < 12 || line[0] != '1' || line[1] != '\t')
                continue;

            int tab1 = line[2..].IndexOf('\t');
            if (tab1 <= 0) continue;
            var keySpan = line.Slice(2, tab1);
            if (!keySpan.StartsWith("SN_", StringComparison.OrdinalIgnoreCase) ||
                keySpan.EndsWith("_TT_DESC", StringComparison.OrdinalIgnoreCase) ||
                keySpan.EndsWith("_STUDY", StringComparison.OrdinalIgnoreCase))
                continue;

            // Sütun 8 genelde İngilizce isimdir; boşsa satırdaki ilk anlamlı İngilizce sütunu seç.
            int pos = 2 + tab1 + 1;
            string? english = null;
            string? fallback = null;
            for (int col = 2; col <= 10 && pos < line.Length; col++)
            {
                int tab = line[pos..].IndexOf('\t');
                var field = (tab < 0 ? line[pos..] : line.Slice(pos, tab)).Trim();
                pos = tab < 0 ? line.Length : pos + tab + 1;

                if (field.Length == 0 || field.Equals("0", StringComparison.Ordinal))
                    continue;

                if (col == 8)
                {
                    english = field.ToString();
                    break;
                }

                if (fallback == null && ContainsAsciiLetter(field))
                    fallback = field.ToString();
            }

            string? chosen = english ?? fallback;
            if (!string.IsNullOrWhiteSpace(chosen))
                map[keySpan.ToString()] = chosen;
        }
    }

    private static bool ContainsAsciiLetter(ReadOnlySpan<char> s)
    {
        foreach (char c in s)
        {
            if (c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z'))
                return true;
        }
        return false;
    }

    private static void ParseSkillsText(
        string text,
        Dictionary<string, string> skillNameMap,
        Dictionary<uint, SkillInfo> resTarget,
        HashSet<uint> gmSkillIds,
        HashSet<uint> creatorBuffSkillIds,
        Dictionary<uint, SkillInfo> allSkills,
        HashSet<uint> passiveSkillIds)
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
            string basicName = "";
            string uiSkillNameKey = "";
            uint cooldown = 4000;
            bool selectDeadBody = false;
            byte activity = 2;
            int range = 0;
            bool targetRequired = false, groupSelf = false, groupAlly = false, groupParty = false, enemyMob = false, enemyPlayer = false;
            bool hasCreatorByte = false;
            bool valid = true;

            int col = 1;
            while (pos < line.Length && col <= 125)
            {
                int tab = line[pos..].IndexOf('\t');
                var field = tab < 0 ? line[pos..] : line.Slice(pos, tab);
                pos = tab < 0 ? line.Length : pos + tab + 1;

                switch (col)
                {
                    case 1:
                        if (!uint.TryParse(field, out id)) valid = false;
                        break;
                    case 3:
                        codeName = field.ToString();
                        break;
                    case 4:
                        basicName = field.ToString();
                        break;
                    case 8:
                        byte.TryParse(field, out activity);
                        break;
                    case 14:
                        uint.TryParse(field.TrimEnd('\r'), out cooldown);
                        break;
                    case 21:
                        int.TryParse(field, out range);
                        break;
                    case 22:
                        targetRequired = field.Length == 1 && field[0] == '1';
                        break;
                    case 26:
                        groupSelf = field.Length == 1 && field[0] == '1';
                        break;
                    case 27:
                        groupAlly = field.Length == 1 && field[0] == '1';
                        break;
                    case 28:
                        groupParty = field.Length == 1 && field[0] == '1';
                        break;
                    case 29:
                        enemyMob = field.Length == 1 && field[0] == '1';
                        break;
                    case 30:
                        enemyPlayer = field.Length == 1 && field[0] == '1';
                        break;
                    case 33:
                        // _RefSkill.TargetEtc_SelectDeadBody = 1 (canlandırma skillerine özgü bayrak)
                        if (field.Length == 1 && field[0] == '1')
                            selectDeadBody = true;
                        break;
                    default:
                        // UI_SkillName sütunu sunucu sürümüne göre 61..65 arasında kayabilir; SN_SKILL_ önekini dinamik yakala.
                        if (col is >= 55 and <= 70 && uiSkillNameKey.Length == 0 &&
                            field.StartsWith("SN_SKILL_", StringComparison.OrdinalIgnoreCase))
                        {
                            uiSkillNameKey = field.Trim().ToString();
                        }
                        // Parametre sütunlarında 1701213281 ("egta") varsa spawn buff listesinde +1 byte IsCreator bulunur.
                        else if (col >= 68 && field.Length == 10 && field.SequenceEqual("1701213281"))
                        {
                            hasCreatorByte = true;
                        }
                        break;
                }

                if (!valid) break;
                col++;
                if (tab < 0) break;
            }

            if (!valid || id == 0 || codeName.Length == 0)
                continue;

            if (hasCreatorByte)
                creatorBuffSkillIds.Add(id);

            if (codeName.StartsWith("SKILL_OP_", StringComparison.OrdinalIgnoreCase) ||
                codeName.StartsWith("SKILL_GM_", StringComparison.OrdinalIgnoreCase))
            {
                gmSkillIds.Add(id);
            }

            string? localizedName = null;
            if (!string.IsNullOrEmpty(uiSkillNameKey) && skillNameMap.TryGetValue(uiSkillNameKey, out var mappedName))
                localizedName = mappedName;
            else if (skillNameMap.TryGetValue("SN_" + codeName, out var byCodeName))
                localizedName = byCodeName;

            bool isPlayerSkill = codeName.StartsWith("SKILL_CH_", StringComparison.OrdinalIgnoreCase) ||
                                 codeName.StartsWith("SKILL_EU_", StringComparison.OrdinalIgnoreCase);
            bool isRes = IsResSkill(codeName, basicName, localizedName, uiSkillNameKey, selectDeadBody);
            if (isRes)
            {
                // Hedef gerektirmeyen (Target_Required=0) canlandırma skilleri alan/grup Res'tir (Reverse Immolation vb.).
                bool isGroup = !targetRequired ||
                               codeName.Contains("_GROUP", StringComparison.OrdinalIgnoreCase);
                resTarget[id] = new SkillInfo(id, codeName, cooldown == 0 ? 4000u : cooldown, IsResSkill: true, IsGroupRes: isGroup,
                    LocalizedName: localizedName, RequiresTarget: targetRequired, RangeUnits: range);
            }

            bool isPassive = activity == 0 || codeName.Contains("_PASSIVE", StringComparison.OrdinalIgnoreCase);
            if (isPlayerSkill && isPassive)
                passiveSkillIds.Add(id);

            if (isPlayerSkill && !isPassive)
            {
                bool isAttack = targetRequired && enemyMob;
                bool isBuff = !isRes && !enemyMob && (!targetRequired || groupSelf || groupAlly || groupParty);
                allSkills[id] = new SkillInfo(id, codeName, cooldown == 0 ? 1000u : cooldown, IsResSkill: isRes, IsGroupRes: isRes && !targetRequired,
                    LocalizedName: localizedName, RequiresTarget: targetRequired, IsAttack: isAttack, IsBuff: isBuff, RangeUnits: range,
                    // Düşmana kullanılamayan skill (buff, heal, res, cure) saldırı sayılmaz.
                    IsFriendly: !enemyMob && !enemyPlayer);
            }
        }
    }

    private static bool IsResSkill(string code, string basicName, string? localizedName, string uiSkillNameKey, bool selectDeadBody)
    {
        bool isPlayerSkill = code.StartsWith("SKILL_CH_", StringComparison.OrdinalIgnoreCase) ||
                             code.StartsWith("SKILL_EU_", StringComparison.OrdinalIgnoreCase);

        // ExSRO & vSRO Force (Godly Rebirth Art / Revival / Resurrection) ve Cleric (Reverse Immolation / Rebirth / Recovery Group)
        if (code.Contains("SKILL_CH_FORCE_REVIVAL", StringComparison.OrdinalIgnoreCase) ||
            code.Contains("SKILL_CH_WATER_RESURRECTION", StringComparison.OrdinalIgnoreCase) ||
            code.Contains("SKILL_CH_WATER_REBIRTH", StringComparison.OrdinalIgnoreCase) ||
            code.Contains("SKILL_CH_FORCE_RESURRECT", StringComparison.OrdinalIgnoreCase) ||
            code.Contains("SKILL_EU_CLERIC_RECOVERYA_GROUP", StringComparison.OrdinalIgnoreCase) ||
            code.Contains("SKILL_EU_CLERIC_REBIRTH", StringComparison.OrdinalIgnoreCase) ||
            code.Contains("SKILL_EU_CLERIC_REVERSE", StringComparison.OrdinalIgnoreCase) ||
            code.Contains("SKILL_EU_CLERIC_IMMOLATION", StringComparison.OrdinalIgnoreCase) ||
            code.Contains("SKILL_EU_CLERIC_OBLATION", StringComparison.OrdinalIgnoreCase) ||
            code.Contains("SKILL_EU_CLERIC_RESURRECT", StringComparison.OrdinalIgnoreCase) ||
            code.Contains("SKILL_EU_CLERIC_REVIVAL", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (isPlayerSkill && selectDeadBody)
            return true;

        if (MatchesResDisplayName(localizedName) || MatchesResDisplayName(basicName) || MatchesResDisplayName(uiSkillNameKey))
            return isPlayerSkill || code.StartsWith("SKILL_", StringComparison.OrdinalIgnoreCase);

        return false;
    }

    private static bool MatchesResDisplayName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        return name.Contains("Godly Rebirth Art", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("Rebirth Art", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("Reverse Immolation", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("Reverse Oblation", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("Group Reverse", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("Grand Reverse", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("Grad Reverse", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("Resurrection", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("FORCE_REVIVAL", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("CLERIC_RECOVERYA_GROUP", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("Reverse", StringComparison.OrdinalIgnoreCase);
    }

    private static void ParseCharacterDataText(string text, Dictionary<uint, CharacterObjInfo> target, Dictionary<string, string> nameMap)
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
            string nameKey = "";
            byte t1 = 0, t2 = 0, t3 = 0, t4 = 0, rarity = 0;
            bool valid = true;

            for (int col = 1; col <= 15; col++)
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
                    case 5:
                        nameKey = field.ToString();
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
                    case 15:
                        byte.TryParse(field.TrimEnd('\r'), out rarity);
                        break;
                }
                if (!valid || tab < 0) break;
            }

            if (valid && id != 0)
            {
                nameMap.TryGetValue(nameKey, out var localized);
                target[id] = new CharacterObjInfo(id, codeName, t1, t2, t3, t4, localized, rarity);
            }
        }
    }

    private static string DecodeText(byte[] bytes)
    {
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        return Encoding.UTF8.GetString(bytes);
    }

    private static void ParseItemDataText(string text, Dictionary<uint, ItemInfo> target, Dictionary<string, string> nameMap)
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
            string nameKey = "";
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
                    case 5:
                        nameKey = field.ToString();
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
            {
                nameMap.TryGetValue(nameKey, out var localized);
                target[id] = new ItemInfo(id, codeName, cash, t1, t2, t3, t4, localized);
            }
        }
    }
}
