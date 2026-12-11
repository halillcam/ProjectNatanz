using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.State;
using static ProjectNatanz.Core.Protocol.AgentOpcodes;

namespace ProjectNatanz.Core.Protocol;

/// <summary>Karakter verisi, envanter ilk yüklemesi, mastery/skill listesi ve Res skili tespiti.</summary>
public sealed partial class AgentPacketHandler
{
    // =========================================================
    // Karakter verisi ve Envanter (0x7001, 0x34A5/0x3013/0x34A6)
    // =========================================================

    private void HandleCharSelect(Packet packet)
    {
        if (packet.Remaining < 2) return;
        string name = packet.ReadAscii();
        if (string.IsNullOrWhiteSpace(name)) return;

        _game.Me.Name = name;
        _game.RaiseCharacterChanged();
    }

    private void HandleCharDataChunk(Packet packet)
    {
        var bytes = packet.GetBytes();
        if (_charDataBuffer != null)
        {
            _charDataBuffer.Write(bytes);
            return;
        }

        ParseCharData(bytes);
    }

    private void HandleCharDataEnd()
    {
        if (_charDataBuffer == null) return;
        var bytes = _charDataBuffer.ToArray();
        _charDataBuffer.Dispose();
        _charDataBuffer = null;
        ParseCharData(bytes);
    }

    /// <summary>0x3013 karakter verisinde kendi PvP pelerini / event takım baytının konumu.</summary>
    private const int CharDataPvpCapeOffset = 59;

    private void ParseCharData(byte[] data)
    {
        if (data.Length < 50) return;

        var p = new Packet(ServerCharData, data: data);
        p.ReadUInt();   // ServerTime
        p.ReadUInt();   // RefObjID
        p.ReadByte();   // Scale
        byte level = p.ReadByte();
        p.ReadByte();   // MaxLevel
        p.ReadULong();  // ExpOffset
        p.ReadUInt();   // SExpOffset
        ulong gold = p.ReadULong();  // RemainGold
        uint sp = p.ReadUInt();      // RemainSkillPoint
        p.ReadUShort();              // RemainStatPoint
        byte hwan = p.ReadByte();    // RemainHwanCount (Berserk)
        p.ReadUInt();   // GatheredExpPoint
        uint hp = p.ReadUInt();
        uint mp = p.ReadUInt();

        var me = _game.Me;
        me.Level = level;
        me.Hp = hp;
        me.Mp = mp;
        me.Gold = gold;
        me.SkillPoints = sp;
        me.Berserk = hwan;
        me.PvpCape = data.Length > CharDataPvpCapeOffset ? data[CharDataPvpCapeOffset] : (byte)0;
        me.BadStatus = 0;
        me.Position = default;
        _lastCharData = data;
        _game.InGame = true;
        _myAttackedTargets.Clear();
        lock (_game.BuffLock)
            _game.ActiveBuffs.Clear();
        _game.StorageLoaded = false;

        // Yeni bölge/teleport yüklendiğinde eski çevredeki varlıkları temizle.
        lock (_game.EntitiesLock)
            _game.Entities.Clear();
        _game.RaiseEntitiesChanged();
        _game.RaiseCharacterChanged();
        _game.RaiseTeleported();

        string nick = string.IsNullOrEmpty(me.Name) ? "-" : me.Name;
        Log?.Invoke($"Karakter verisi alındı: {nick} (Lv.{me.Level}, HP:{me.Hp}, MP:{me.Mp})");

        if (data.Length < 62) return;
        p.Position = 60;
        bool invOk = ParseInventory(p, out var db);
        if (db == null) return;

        int parsedSkills = 0;
        if (invOk)
            parsedSkills = ParseAvatarMasteriesAndSkills(p, db);

        if (parsedSkills == 0)
        {
            int fallbackSkills = TryScanMasteriesAndSkillsFallback(data, db);
            if (fallbackSkills > 0)
                Log?.Invoke($"Açık skiller yedek tarayıcıyla okundu ({fallbackSkills} skill).");
            else
            {
                int runSkills = ScanLearnedSkillRun(data, db);
                Log?.Invoke(runSkills > 0
                    ? $"Açık skiller imza taramasıyla okundu ({runSkills} skill)."
                    : "Uyarı: 0x3013 içinde açık skill bloğu bulunamadı.");
            }
        }
        else
        {
            Log?.Invoke($"Açık skiller okundu: {parsedSkills} skill.");
        }

        // Doğrudan 0x3013 ham verisinde Media.pk2'den bilinen Res skill ID'lerini tara (ek güvence).
        int directFound = ScanDirectResSkillIdsInCharData(data, db);
        if (directFound > 0)
            Log?.Invoke($"0x3013 doğrudan taramada {directFound} Res skili eşleştirildi.");
    }

    private bool ParseInventory(Packet p, out ItemDatabase? db)
    {
        byte invSize = p.ReadByte();
        byte itemCount = p.ReadByte();
        _game.InventorySize = invSize;

        db = _getItemDb?.Invoke();
        if (db == null || db.Count == 0)
        {
            Log?.Invoke("Envanter ayrıştırılamadı: Media.pk2 eşya veritabanı yüklü değil.");
            return false;
        }

        bool fullInventoryParsed = true;
        var parsed = new Dictionary<byte, InventoryItem>(itemCount);
        for (int i = 0; i < itemCount; i++)
        {
            if (p.Remaining < 9) { fullInventoryParsed = false; break; }
            byte slot = p.ReadByte();
            var item = ItemParser.ReadItem(p, db, slot);
            if (item == null)
            {
                Log?.Invoke($"Envanter ayrıştırma durdu: bilinmeyen eşya (slot {slot}, sıra {i}/{itemCount}).");
                fullInventoryParsed = false;
                break;
            }

            parsed[slot] = item;
        }

        lock (_game.InventoryLock)
        {
            _game.Inventory.Clear();
            foreach (var kv in parsed)
                _game.Inventory[kv.Key] = kv.Value;
        }
        _game.RaiseInventoryChanged();

        int hp = _game.CountConsumableSlots(ConsumableKind.HpPotion);
        int mp = _game.CountConsumableSlots(ConsumableKind.MpPotion);
        int vigor = _game.CountConsumableSlots(ConsumableKind.VigorPotion);
        int uni = _game.CountConsumableSlots(ConsumableKind.UniversalPill);
        int puri = _game.CountConsumableSlots(ConsumableKind.PurificationPill);
        int ret = _game.CountConsumableSlots(ConsumableKind.ReturnScroll);
        Log?.Invoke($"Envanter yüklendi ({parsed.Count}/{itemCount}): HP:{hp}, MP:{mp}, Vigor:{vigor}, Uni:{uni}, Puri:{puri}, Return:{ret} slot.");
        return fullInventoryParsed;
    }

    private int ParseAvatarMasteriesAndSkills(Packet p, ItemDatabase db)
    {
        if (p.Remaining < 4) return 0;

        // Avatar envanteri
        p.ReadByte(); // AvatarInventorySize
        byte avatarCount = p.ReadByte();
        for (int i = 0; i < avatarCount; i++)
        {
            if (p.Remaining < 9) return 0;
            p.ReadByte(); // slot
            uint rentType = p.ReadUInt();
            switch (rentType)
            {
                case 1: p.ReadUShort(); p.ReadUInt(); p.ReadUInt(); break;
                case 2: p.ReadUShort(); p.ReadUShort(); p.ReadUInt(); break;
                case 3: p.ReadUShort(); p.ReadUShort(); p.ReadUInt(); p.ReadUInt(); p.ReadUInt(); break;
            }
            p.ReadUInt(); // refId
            if (p.Remaining < 16) return 0;
            p.ReadByte();  // optLevel
            p.ReadULong(); // variance
            p.ReadUInt();  // durability
            byte magCount = p.ReadByte();
            if (p.Remaining < magCount * 8) return 0;
            for (int m = 0; m < magCount; m++) { p.ReadUInt(); p.ReadUInt(); }
            if (p.Remaining < 2) return 0;
            p.ReadByte();
            byte b1 = p.ReadByte();
            if (p.Remaining < b1 * 9) return 0;
            for (int b = 0; b < b1; b++) { p.ReadByte(); p.ReadUInt(); p.ReadUInt(); }
            if (p.Remaining < 2) return 0;
            p.ReadByte();
            byte b2 = p.ReadByte();
            if (p.Remaining < b2 * 9) return 0;
            for (int b = 0; b < b2; b++) { p.ReadByte(); p.ReadUInt(); p.ReadUInt(); }
        }

        if (p.Remaining < 2) return 0;
        p.ReadByte(); // Unk (0)

        // Masteries
        while (p.Remaining >= 1 && p.ReadByte() == 1)
        {
            if (p.Remaining < 5) return 0;
            p.ReadUInt(); // MasteryId
            p.ReadByte(); // Level
        }

        if (p.Remaining < 1) return 0;
        p.ReadByte(); // Unk (0)

        // Öğrenilmiş Skiller
        int totalSkills = 0;
        var learnedRes = new Dictionary<uint, SkillInfo>();
        var allLearned = new List<uint>();
        while (p.Remaining >= 1 && p.ReadByte() == 1)
        {
            if (p.Remaining < 5) break;
            uint skillId = p.ReadUInt();
            byte enabled = p.ReadByte();
            totalSkills++;
            if (enabled != 0)
                allLearned.Add(skillId);
            if (enabled != 0 && db.TryGetResSkill(skillId, out var resInfo))
                learnedRes[skillId] = resInfo;
        }

        if (totalSkills > 0)
        {
            CommitLearnedSkills(allLearned, db);
            CommitLearnedResSkills(learnedRes.Values, totalSkills);
        }
        return totalSkills;
    }

    /// <summary>
    /// Envanter veya avatar bölümünde sunucuya özel bilinmeyen bir eşya akışı bozarsa
    /// 0x3013 ham verisindeki Mastery + Skill bloğunu doğrudan imzasından tarar.
    /// </summary>
    private int TryScanMasteriesAndSkillsFallback(byte[] data, ItemDatabase db)
    {
        if (data.Length < 80) return 0;

        for (int offset = 60; offset <= data.Length - 20; offset++)
        {
            // Mastery bloğu: [01][masteryId: 257..525][level: 0..150] ... [02][00]
            if (data[offset] != 0x01) continue;

            int pos = offset;
            int masteryCount = 0;
            bool masteryOk = true;
            while (pos < data.Length && data[pos] == 0x01)
            {
                if (pos + 6 > data.Length) { masteryOk = false; break; }
                uint masteryId = BitConverter.ToUInt32(data, pos + 1);
                byte level = data[pos + 5];
                if (masteryId is < 255 or > 530 || level > 160)
                {
                    masteryOk = false;
                    break;
                }
                masteryCount++;
                pos += 6;
                if (masteryCount > 24) { masteryOk = false; break; }
            }

            if (!masteryOk || masteryCount < 2 || pos + 2 >= data.Length)
                continue;
            if (data[pos] != 0x02 || data[pos + 1] != 0x00)
                continue;

            pos += 2;
            int skillCount = 0;
            var learnedRes = new Dictionary<uint, SkillInfo>();
            var allLearned = new List<uint>();
            bool skillsOk = true;

            while (pos < data.Length && data[pos] == 0x01)
            {
                if (pos + 6 > data.Length) { skillsOk = false; break; }
                uint skillId = BitConverter.ToUInt32(data, pos + 1);
                byte enabled = data[pos + 5];
                if (skillId == 0 || skillId > 500_000 || enabled > 1)
                {
                    skillsOk = false;
                    break;
                }
                skillCount++;
                if (enabled != 0)
                    allLearned.Add(skillId);
                if (enabled != 0 && db.TryGetResSkill(skillId, out var resInfo))
                    learnedRes[skillId] = resInfo;
                pos += 6;
                if (skillCount > 500) { skillsOk = false; break; }
            }

            if (skillsOk && skillCount >= 1 && pos < data.Length && data[pos] == 0x02)
            {
                CommitLearnedSkills(allLearned, db);
                CommitLearnedResSkills(learnedRes.Values, skillCount);
                return skillCount;
            }
        }

        return 0;
    }

    /// <summary>
    /// 0x3013 ham verisinde [01][skillId][enabled] kayıtlarından oluşan, Media.pk2'de bilinen
    /// skill ID'lerine sahip en uzun ardışık diziyi bulur (sunucuya özel envanter alanları akışı bozsa bile).
    /// </summary>
    private int ScanLearnedSkillRun(byte[] data, ItemDatabase db)
    {
        List<uint>? best = null;
        for (int start = 60; start <= data.Length - 6; start++)
        {
            if (data[start] != 0x01) continue;
            var run = new List<uint>();
            int pos = start;
            while (pos + 6 <= data.Length && data[pos] == 0x01)
            {
                uint id = BitConverter.ToUInt32(data, pos + 1);
                if (data[pos + 5] > 1 || !(db.TryGetSkill(id, out _) || db.TryGetResSkill(id, out _))) break;
                run.Add(id);
                pos += 6;
            }
            if (run.Count >= 3 && (best == null || run.Count > best.Count))
                best = run;
        }
        if (best == null) return 0;

        CommitLearnedSkills(best, db);
        var res = best.Where(id => db.TryGetResSkill(id, out _))
            .Select(id => { db.TryGetResSkill(id, out var r); return r; }).ToList();
        CommitLearnedResSkills(res, best.Count);
        return best.Count;
    }

    private void CommitLearnedSkills(IEnumerable<uint> ids, ItemDatabase db)
    {
        lock (_game.SkillsLock)
        {
            _game.LearnedSkills.Clear();
            foreach (uint id in ids)
            {
                if (db.IsPassive(id)) continue;
                _game.LearnedSkills[id] = ResolveSkill(id, db);
            }
        }
        _game.RaiseSkillsChanged();
    }

    /// <summary>Media.pk2'de bulunan skilli döner; hiçbir tabloda olmayan skiller için kimlik içermeyen yer tutucu üretir.</summary>
    private static SkillInfo ResolveSkill(uint id, ItemDatabase db)
    {
        if (db.TryGetSkill(id, out var info)) return info;
        if (db.TryGetResSkill(id, out var res)) return res;
        return new SkillInfo(id, $"SKILL_{id}", 1000, IsResSkill: false, IsGroupRes: false,
            LocalizedName: "?", RequiresTarget: true);
    }

    private void CommitLearnedResSkills(IEnumerable<SkillInfo> resSkills, int totalSkills)
    {
        var ordered = resSkills.OrderBy(s => s.Id).ToList();
        lock (_game.SkillsLock)
        {
            _game.LearnedResSkills.Clear();
            _game.LearnedResSkills.AddRange(ordered);
        }
        _game.RaiseSkillsChanged();

        if (ordered.Count > 0)
            Log?.Invoke($"Açık Res skilleri bulundu ({ordered.Count} / toplam {totalSkills} skill): {string.Join(", ", ordered.Select(s => s.DisplayName))}");
        else
            Log?.Invoke($"Açık skiller okundu ({totalSkills} skill, Res skili yok).");
    }

    private void HandleSkillLearn(Packet packet)
    {
        if (packet.Remaining < 5) return;
        byte result = packet.ReadByte();
        if (result != 1) return;
        uint skillId = packet.ReadUInt();

        var db = _getItemDb?.Invoke();
        if (db == null || db.IsPassive(skillId)) return;
        lock (_game.SkillsLock)
        {
            // Yeni seviye öğrenildiğinde aynı ailenin eski seviyesini kaldır.
            var learned = ResolveSkill(skillId, db);
            foreach (var old in _game.LearnedSkills.Values.Where(s => s.FamilyKey == learned.FamilyKey && s.CodeName != $"SKILL_{s.Id}").ToList())
                _game.LearnedSkills.Remove(old.Id);
            _game.LearnedSkills[skillId] = learned;
        }
        _game.RaiseSkillsChanged();
        if (!db.TryGetResSkill(skillId, out var resInfo)) return;

        bool added;
        lock (_game.SkillsLock)
        {
            if (_game.LearnedResSkills.Any(s => s.Id == skillId))
                added = false;
            else
            {
                _game.LearnedResSkills.Add(resInfo);
                _game.LearnedResSkills.Sort((a, b) => a.Id.CompareTo(b.Id));
                added = true;
            }
        }

        if (added)
        {
            _game.RaiseSkillsChanged();
            Log?.Invoke($"Yeni Res skili öğrenildi: {resInfo.DisplayName}");
        }
    }

    private int ScanDirectResSkillIdsInCharData(byte[] data, ItemDatabase db)
    {
        if (data.Length < 70 || db.ResSkillCount == 0) return 0;

        int addedCount = 0;
        for (int i = 60; i <= data.Length - 6; i++)
        {
            if (data[i] != 0x01 || data[i + 5] != 0x01)
                continue;

            uint candidateId = BitConverter.ToUInt32(data, i + 1);
            if (db.TryGetResSkill(candidateId, out var resInfo))
            {
                if (_game.AddLearnedResSkill(resInfo))
                    addedCount++;
            }
        }
        return addedCount;
    }

    /// <summary>0x7074 (C->S): Oyuncu skill barından bir Res skili kullandığında ID'yi anında algıla.</summary>
    private void HandleClientActionCommand(Packet packet)
    {
        if (packet.Remaining < 6) return;
        byte flag = packet.ReadByte();
        byte action = packet.ReadByte();
        if (flag != 1 || action != 4) return; // 1=execute, 4=use skill

        uint skillId = packet.ReadUInt();
        if (skillId == 0) return;

        uint targetUid = 0;
        if (packet.Remaining >= 5 && packet.ReadByte() == 1)
            targetUid = packet.ReadUInt();

        TryObserveUsedResSkill(skillId, targetUid, "0x7074");
    }

    private void TryObserveUsedResSkill(uint skillId, uint targetUid, string sourceTag)
    {
        if (skillId == 0) return;

        var db = _getItemDb?.Invoke();
        if (db != null && db.TryGetResSkill(skillId, out var knownRes))
        {
            if (_game.AddLearnedResSkill(knownRes))
                Log?.Invoke($"[Otomatik Res] Kullanılan Res skili algılandı ({sourceTag}): {knownRes.DisplayName}");
            return;
        }

        // Media.pk2'de şifreli/özel ID varsa bile ölü bir oyuncuya atılan skili doğrudan Res skili olarak öğren.
        if (targetUid != 0 && _game.FindEntityById(targetUid) is { IsPlayer: true, IsDead: true })
        {
            var autoSkill = new SkillInfo(
                skillId,
                $"AUTO_RES_{skillId}",
                4000,
                IsResSkill: true,
                IsGroupRes: false,
                LocalizedName: "Algılanan Res Skili");
            if (_game.AddLearnedResSkill(autoSkill))
                Log?.Invoke($"[Otomatik Res] Ölü hedefe kullanılan Res skili kaydedildi ({sourceTag}): {autoSkill.DisplayName}");
        }
    }
}
