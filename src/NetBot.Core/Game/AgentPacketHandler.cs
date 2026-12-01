using NetBot.Core.Network;

namespace NetBot.Core.Game;

/// <summary>
/// Agent sunucusu paketlerini ayrıştırıp <see cref="GameState"/> içindeki karakter, envanter,
/// çevredeki oyuncular, parti ve sohbet verilerini günceller.
/// </summary>
public sealed class AgentPacketHandler
{
    private const ushort ClientCharSelect = 0x7001;
    private const ushort ClientActionCommand = 0x7074;
    private const ushort ClientLogout = 0x7005;
    private const ushort ServerCharDataBegin = 0x34A5;
    private const ushort ServerCharData = 0x3013;
    private const ushort ServerCharDataEnd = 0x34A6;
    private const ushort ServerSingleSpawn = 0x3015;
    private const ushort ServerSingleDespawn = 0x3016;
    private const ushort ServerGroupSpawnBegin = 0x3017;
    private const ushort ServerGroupSpawnEnd = 0x3018;
    private const ushort ServerGroupSpawnData = 0x3019;
    private const ushort ServerCharId = 0x3020;
    private const ushort ServerChat = 0x3026;
    private const ushort ServerCharStats = 0x303D;
    private const ushort ServerLevelUp = 0x3054;
    private const ushort ServerStatusUpdate = 0x3057;
    private const ushort ServerPartyData = 0x3065;
    private const ushort ServerPartyUpdate = 0x3864;
    private const ushort ServerEntityState = 0x30BF;
    private const ushort ServerEntityMove = 0xB021;
    private const ushort ServerInventoryOp = 0xB034;
    private const ushort ServerSelectObject = 0xB045;
    private const ushort ServerItemUse = 0xB04C;
    private const ushort ServerSkillBegin = 0xB070;
    private const ushort ServerSkillEnd = 0xB071;
    private const ushort ServerSkillLearn = 0xB0A1;
    private const ushort ServerCharInfoUpdate = 0x304E;
    private const ushort ServerDurability = 0x3052;
    private const ushort ServerStorageData = 0x3049;
    private const ushort ServerStorageBegin = 0x3047;
    private const ushort ServerBuffAdd = 0xB0BD;
    private const ushort ServerBuffEnd = 0xB072;

    private readonly GameState _game;
    private readonly Func<ItemDatabase?>? _getItemDb;
    private readonly Dictionary<uint, uint> _recentCasts = new();
    private MemoryStream? _charDataBuffer;
    private MemoryStream? _groupSpawnBuffer;
    private byte _groupSpawnMode;
    private ushort _groupSpawnCount;
    private readonly HashSet<uint> _myAttackedTargets = new();
    private MemoryStream? _storageBuffer;

    public event Action<string>? Log;
    /// <summary>Client oyundan çıkış istedi (0x7005). Mod: 1 = Oyundan Çık, 2 = Karakter Seçimine Dön.</summary>
    public event Action<byte>? LogoutRequested;

    public AgentPacketHandler(GameState game, Func<ItemDatabase?>? getItemDb = null)
    {
        _game = game;
        _getItemDb = getItemDb;
    }

    public void Reset()
    {
        _charDataBuffer?.Dispose();
        _charDataBuffer = null;
        _groupSpawnBuffer?.Dispose();
        _groupSpawnBuffer = null;
        _groupSpawnMode = 0;
        _groupSpawnCount = 0;
        _recentCasts.Clear();
    }

    public Packet? Handle(ProxySession session, PacketSource source, Packet packet)
    {
        if (source == PacketSource.Client)
        {
            if (packet.Opcode == ClientCharSelect)
                HandleCharSelect(packet);
            else if (packet.Opcode == ClientActionCommand)
                HandleClientActionCommand(packet);
            else if (packet.Opcode == ClientLogout && packet.Remaining >= 1)
                LogoutRequested?.Invoke(packet.ReadByte());
            return packet;
        }

        switch (packet.Opcode)
        {
            case ServerCharDataBegin:
                _charDataBuffer?.Dispose();
                _charDataBuffer = new MemoryStream();
                break;

            case ServerCharData:
                HandleCharDataChunk(packet);
                break;

            case ServerCharDataEnd:
                HandleCharDataEnd();
                break;

            case ServerSingleSpawn:
                HandleSingleSpawn(packet);
                break;

            case ServerSingleDespawn:
                HandleSingleDespawn(packet);
                break;

            case ServerGroupSpawnBegin:
                HandleGroupSpawnBegin(packet);
                break;

            case ServerGroupSpawnData:
                HandleGroupSpawnData(packet);
                break;

            case ServerGroupSpawnEnd:
                HandleGroupSpawnEnd();
                break;

            case ServerCharId:
                HandleCharId(packet);
                break;

            case ServerChat:
                HandleChat(packet);
                break;

            case ServerCharStats:
                HandleCharStats(packet);
                break;

            case ServerLevelUp:
                HandleLevelUp(packet);
                break;

            case ServerStatusUpdate:
                HandleStatusUpdate(packet);
                break;

            case ServerPartyData:
                HandlePartyData(packet);
                break;

            case ServerPartyUpdate:
                HandlePartyUpdate(packet);
                break;

            case ServerEntityState:
                HandleEntityState(packet);
                break;

            case ServerEntityMove:
                HandleEntityMove(packet);
                break;

            case ServerSelectObject:
                HandleSelectObjectResponse(packet);
                break;

            case ServerItemUse:
                HandleItemUseResponse(packet);
                break;

            case ServerInventoryOp:
                HandleInventoryOperation(packet);
                break;

            case ServerSkillBegin:
                HandleSkillBegin(packet);
                break;

            case ServerSkillEnd:
                HandleSkillEnd(packet);
                break;

            case ServerSkillLearn:
                HandleSkillLearn(packet);
                break;

            case ServerCharInfoUpdate:
                HandleCharInfoUpdate(packet);
                break;

            case ServerDurability:
                HandleDurability(packet);
                break;

            case ServerStorageBegin:
                _storageBuffer?.Dispose();
                _storageBuffer = new MemoryStream();
                break;

            case ServerStorageData:
                HandleStorageData(packet);
                break;

            case 0x3048: // Storage data end
                HandleStorageEnd();
                break;

            case ServerBuffAdd:
                HandleBuffAdd(packet);
                break;

            case ServerBuffEnd:
                HandleBuffEnd(packet);
                break;
        }

        return packet;
    }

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
        me.BadStatus = 0;
        me.Position = default;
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
            var item = ReadItem(p, db, slot);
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
                _game.LearnedSkills[id] = ResolveSkill(id, db);
        }
        _game.RaiseSkillsChanged();
    }

    /// <summary>Media.pk2'de bulunan skilli döner; şifreli (enc) tabloda kalan skiller için yer tutucu üretir.</summary>
    private static SkillInfo ResolveSkill(uint id, ItemDatabase db)
    {
        if (db.TryGetSkill(id, out var info)) return info;
        if (db.TryGetResSkill(id, out var res)) return res;
        return new SkillInfo(id, $"SKILL_{id}", 1000, IsResSkill: false, IsGroupRes: false,
            LocalizedName: $"Skill #{id} (enc tablo)", RequiresTarget: true);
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
        if (db == null) return;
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

    // =========================================================
    // Çevredeki Oyuncular: Spawn / Despawn (0x3015..0x3019)
    // =========================================================

    private void HandleSingleSpawn(Packet packet)
    {
        var db = _getItemDb?.Invoke();
        if (db == null || packet.Remaining < 4) return;

        var p = new Packet(ServerSingleSpawn, data: packet.GetBytes());
        if (TryParseSpawnEntity(p, db, out var entity) && entity != null)
        {
            lock (_game.EntitiesLock)
                _game.Entities[entity.UniqueId] = entity;
            _game.RaiseEntitiesChanged();
            _game.RaiseEntitySpawned(entity);
        }
    }

    private void HandleSingleDespawn(Packet packet)
    {
        if (packet.Remaining < 4) return;
        uint uid = packet.ReadUInt();
        bool removed;
        lock (_game.EntitiesLock)
            removed = _game.Entities.Remove(uid);
        if (removed)
            _game.RaiseEntitiesChanged();
    }

    private void HandleGroupSpawnBegin(Packet packet)
    {
        if (packet.Remaining < 3) return;
        _groupSpawnMode = packet.ReadByte();
        _groupSpawnCount = packet.ReadUShort();
        _groupSpawnBuffer?.Dispose();
        _groupSpawnBuffer = new MemoryStream();
    }

    private void HandleGroupSpawnData(Packet packet)
    {
        if (_groupSpawnBuffer == null) return;
        _groupSpawnBuffer.Write(packet.GetBytes());
    }

    private void HandleGroupSpawnEnd()
    {
        if (_groupSpawnBuffer == null) return;
        var data = _groupSpawnBuffer.ToArray();
        byte mode = _groupSpawnMode;
        ushort count = _groupSpawnCount;

        _groupSpawnBuffer.Dispose();
        _groupSpawnBuffer = null;
        _groupSpawnMode = 0;
        _groupSpawnCount = 0;

        if (data.Length == 0 || count == 0) return;

        if (mode == 2) // Group Despawn
        {
            var p = new Packet(ServerGroupSpawnData, data: data);
            bool anyRemoved = false;
            lock (_game.EntitiesLock)
            {
                for (int i = 0; i < count && p.Remaining >= 4; i++)
                {
                    if (_game.Entities.Remove(p.ReadUInt()))
                        anyRemoved = true;
                }
            }
            if (anyRemoved)
                _game.RaiseEntitiesChanged();
            return;
        }

        if (mode != 1) return; // Group Spawn

        var db = _getItemDb?.Invoke();
        if (db == null) return;

        var reader = new Packet(ServerGroupSpawnData, data: data);
        var spawnedPlayers = new List<Entity>();
        bool anyAdded = false;
        for (int i = 0; i < count && reader.Remaining >= 4; i++)
        {
            int startPos = reader.Position;
            if (!TryParseSpawnEntity(reader, db, out var entity))
            {
                // Bilinmeyen bir varlık (portal/özel nesne vb.) gelirse akışı kesmek yerine
                // kalan tamponda sonraki geçerli oyuncu spawn kayıtlarını kurtar.
                int remainingSlots = count - i;
                var recovered = ResyncRemainingPlayers(data, startPos + 1, remainingSlots, db);
                foreach (var rec in recovered)
                {
                    lock (_game.EntitiesLock)
                        _game.Entities[rec.UniqueId] = rec;
                    anyAdded = true;
                    spawnedPlayers.Add(rec);
                }
                break;
            }

            if (entity != null)
            {
                lock (_game.EntitiesLock)
                    _game.Entities[entity.UniqueId] = entity;
                anyAdded = true;
                spawnedPlayers.Add(entity);
            }
        }

        if (anyAdded)
            _game.RaiseEntitiesChanged();

        foreach (var player in spawnedPlayers)
            _game.RaiseEntitySpawned(player);
    }

    /// <summary>
    /// Tek bir spawn kaydını okur. Oyuncu veya Mob ise <paramref name="entity"/> doldurulur.
    /// NPC, COS Pet, Yapı ve Yer Eşyası kayıtları da doğru bayt sayısıyla atlanarak
    /// aynı 0x3019 içindeki sonraki oyuncuların kaçırılması önlenir.
    /// </summary>
    private static bool TryParseSpawnEntity(Packet p, ItemDatabase db, out Entity? entity)
    {
        entity = null;
        if (p.Remaining < 4) return false;
        uint refObjId = p.ReadUInt();

        if (db.TryGetCharacter(refObjId, out var charObj))
        {
            if (charObj.IsPlayer)
            {
                entity = ParsePlayerSpawn(p, refObjId, db);
                return entity != null;
            }

            if (charObj.IsMob)
            {
                entity = ParseMobSpawn(p, refObjId, charObj, db);
                return entity != null;
            }

            if (charObj.IsNpc)
            {
                entity = ParseNpcSpawn(p, refObjId, charObj, db);
                return entity != null;
            }

            if (charObj.IsCos)
            {
                entity = ParseCosSpawn(p, refObjId, charObj, db);
                return entity != null;
            }

            if (charObj.IsStructure)
            {
                entity = ParseStructureSpawn(p, refObjId, charObj, db);
                return entity != null;
            }

            return false;
        }

        if (db.TryGet(refObjId, out var dropItem) && dropItem.TypeId1 == 3)
        {
            entity = ParseDroppedItemSpawn(p, refObjId, dropItem);
            return entity != null;
        }

        return false;
    }

    private static List<Entity> ResyncRemainingPlayers(byte[] data, int searchStart, int maxCount, ItemDatabase db)
    {
        var found = new List<Entity>();
        var seenUids = new HashSet<uint>();
        int pos = Math.Max(0, searchStart);
        int limit = data.Length - 42;

        while (pos <= limit && found.Count < maxCount)
        {
            uint refObjId = BitConverter.ToUInt32(data, pos);
            if (db.TryGetCharacter(refObjId, out var charObj) && charObj.IsPlayer)
            {
                // Hızlı ön doğrulama: Scale, Hwan, PvpCape, AutoInvest, InvSize, EquipCount makul sınırda mı?
                if (pos + 10 < data.Length &&
                    data[pos + 6] <= 5 &&      // PvpCape (0..5)
                    data[pos + 7] <= 2 &&      // AutoInvestExp (0..2)
                    data[pos + 8] is >= 30 and <= 150 && // InventorySize
                    data[pos + 9] <= 16)       // EquipCount
                {
                    var probe = new Packet(ServerGroupSpawnData, data: data) { Position = pos + 4 };
                    var candidate = ParsePlayerSpawn(probe, refObjId, db, strictValidation: true);
                    if (candidate != null && seenUids.Add(candidate.UniqueId))
                    {
                        found.Add(candidate);
                        pos = Math.Max(pos + 4, probe.Position);
                        continue;
                    }
                }
            }
            pos++;
        }

        return found;
    }

    private static bool TryReadBionicCommon(
        Packet p,
        ItemDatabase db,
        out uint uniqueId,
        out Position position,
        out byte lifeState,
        out byte status,
        out bool hasGmBuff)
    {
        uniqueId = 0;
        position = default;
        lifeState = 1;
        status = 0;
        hasGmBuff = false;

        if (p.Remaining < 22) return false;
        uniqueId = p.ReadUInt();
        byte xSector = p.ReadByte();
        byte ySector = p.ReadByte();
        float x = p.ReadFloat();
        float z = p.ReadFloat();
        float y = p.ReadFloat();
        p.ReadUShort(); // Angle

        byte hasDest = p.ReadByte();
        p.ReadByte(); // MovementType
        if (hasDest == 1)
        {
            if (p.Remaining < 2) return false;
            ushort destRegion = p.ReadUShort();
            if ((destRegion & 0x8000) != 0)
            {
                if (p.Remaining < 12) return false;
                p.ReadInt(); p.ReadInt(); p.ReadInt();
            }
            else
            {
                if (p.Remaining < 6) return false;
                p.ReadShort(); p.ReadShort(); p.ReadShort();
            }
        }
        else if (hasDest == 0)
        {
            if (p.Remaining < 3) return false;
            p.ReadByte();   // HasAngle
            p.ReadUShort(); // Angle
        }
        else
        {
            return false;
        }

        if (p.Remaining < 17) return false;
        lifeState = p.ReadByte();
        p.ReadByte();  // Unk
        p.ReadByte();  // MotionState
        status = p.ReadByte();
        p.ReadFloat(); // WalkSpeed
        p.ReadFloat(); // RunSpeed
        p.ReadFloat(); // HwanSpeed

        byte buffCount = p.ReadByte();
        if (buffCount > 64) return false;
        for (int i = 0; i < buffCount; i++)
        {
            if (p.Remaining < 8) return false;
            uint skillId = p.ReadUInt();
            p.ReadUInt(); // Duration / Token
            if (db.IsGmSkill(skillId))
                hasGmBuff = true;
            if (db.HasCreatorBuffByte(skillId))
            {
                if (p.Remaining < 1) return false;
                p.ReadByte(); // IsCreator
            }
        }

        position = new Position(xSector, ySector, x, y, z);
        return true;
    }

    private static bool SkipNpcTalkData(Packet p)
    {
        if (p.Remaining < 1) return false;
        byte talkFlag = p.ReadByte();
        if (talkFlag == 2)
        {
            if (p.Remaining < 1) return false;
            byte talkCount = p.ReadByte();
            if (p.Remaining < talkCount) return false;
            p.ReadBytes(talkCount);
        }
        return true;
    }

    private static Entity? ParseMobSpawn(Packet p, uint refObjId, CharacterObjInfo obj, ItemDatabase db)
    {
        if (!TryReadBionicCommon(p, db, out uint uniqueId, out var pos, out byte lifeState, out byte status, out _))
            return null;

        if (!SkipNpcTalkData(p)) return null;
        if (p.Remaining < 1) return null;
        byte rarity = p.ReadByte();
        if (rarity is 1 or 3 && p.Remaining >= 1)
            p.ReadByte(); // Appearance (Giant/Party/Champion varyantı)

        return new Entity
        {
            UniqueId = uniqueId,
            RefObjId = refObjId,
            Name = obj.DisplayName,
            CodeName = obj.CodeName,
            Kind = EntityKind.Mob,
            Rarity = rarity,
            IsPlayer = false,
            IsMob = true,
            IsDead = lifeState == 2,
            Status = status,
            Position = pos,
        };
    }

    private static Entity? ParseNpcSpawn(Packet p, uint refObjId, CharacterObjInfo obj, ItemDatabase db)
    {
        if (!TryReadBionicCommon(p, db, out uint uid, out var pos, out _, out _, out _))
            return null;
        if (!SkipNpcTalkData(p)) return null;
        return new Entity
        {
            UniqueId = uid,
            RefObjId = refObjId,
            Name = obj.DisplayName,
            CodeName = obj.CodeName,
            Kind = EntityKind.Npc,
            Position = pos,
        };
    }

    private static Entity? ParseCosSpawn(Packet p, uint refObjId, CharacterObjInfo charObj, ItemDatabase db)
    {
        if (!TryReadBionicCommon(p, db, out uint cosUid, out var cosPos, out _, out _, out _))
            return null;
        if (!SkipNpcTalkData(p)) return null;
        uint ownerUid = 0;

        // TypeId4: 2=Transport/Trade, 3=Growth/Attack, 4=Ability/Grab, 5=Guild/Fortress
        if (charObj.TypeId4 is 2 or 3 or 4 or 5)
        {
            if (charObj.TypeId4 is 3 or 4)
            {
                if (!TrySkipAscii(p)) return null; // PetName
            }
            if (!TrySkipAscii(p)) return null; // OwnerName
            if (p.Remaining < 1) return null;
            p.ReadByte(); // JobType
            if (charObj.TypeId4 is 2 or 3 or 5)
            {
                if (p.Remaining < 1) return null;
                p.ReadByte(); // MurderFlag
            }
            if (charObj.TypeId4 == 5)
            {
                if (p.Remaining < 4) return null;
                p.ReadUInt(); // OwnerRefObjId
            }
            if (p.Remaining < 4) return null;
            ownerUid = p.ReadUInt(); // OwnerUniqueId
        }
        return new Entity
        {
            UniqueId = cosUid,
            RefObjId = refObjId,
            Name = charObj.DisplayName,
            CodeName = charObj.CodeName,
            Kind = EntityKind.Cos,
            CosType = charObj.TypeId4,
            OwnerUniqueId = ownerUid,
            Position = cosPos,
        };
    }

    private static Entity? ParseStructureSpawn(Packet p, uint refObjId, CharacterObjInfo obj, ItemDatabase db)
    {
        if (p.Remaining < 10) return null;
        p.ReadUInt();   // Hp
        p.ReadUInt();   // RefEventStructId
        p.ReadUShort(); // State
        if (!TryReadBionicCommon(p, db, out uint uid, out var pos, out byte lifeState, out _, out _))
            return null;
        if (!SkipNpcTalkData(p)) return null;
        if (uid == 0 || !pos.IsValid) return null;
        return new Entity
        {
            UniqueId = uid,
            RefObjId = refObjId,
            Name = obj.DisplayName,
            CodeName = obj.CodeName,
            Kind = EntityKind.Structure,
            IsDead = lifeState == 2,
            Position = pos,
        };
    }

    private static Entity? ParseDroppedItemSpawn(Packet p, uint refObjId, ItemInfo item)
    {
        uint goldAmount = 0;
        if (item.TypeId2 == 1) // Equipment
        {
            if (p.Remaining < 1) return null;
            p.ReadByte(); // OptLevel
        }
        else if (item.TypeId2 == 3)
        {
            if (item.TypeId3 == 5 && item.TypeId4 == 0) // Gold
            {
                if (p.Remaining < 4) return null;
                goldAmount = p.ReadUInt(); // Amount
            }
            else if (item.TypeId3 is 8 or 9) // Trade / Quest item
            {
                if (!TrySkipAscii(p)) return null; // OwnerName
            }
        }

        // UniqueId(4) + Region(2) + X(4) + Z(4) + Y(4) + Angle(2) + HasOwner(1)
        if (p.Remaining < 21) return null;
        uint uid = p.ReadUInt();
        byte xSector = p.ReadByte();
        byte ySector = p.ReadByte();
        float x = p.ReadFloat();
        float z = p.ReadFloat();
        float y = p.ReadFloat();
        p.ReadUShort(); // Angle
        byte hasOwner = p.ReadByte();
        if (hasOwner == 1)
        {
            if (p.Remaining < 4) return null;
            p.ReadUInt(); // OwnerJID
        }
        if (p.Remaining < 1) return null;
        p.ReadByte(); // Rarity
        return new Entity
        {
            UniqueId = uid,
            RefObjId = refObjId,
            Name = item.DisplayName,
            CodeName = item.CodeName,
            Kind = EntityKind.Item,
            Item = item,
            GoldAmount = goldAmount,
            Position = new Position(xSector, ySector, x, y, z),
        };
    }

    private static bool TrySkipAscii(Packet p)
    {
        if (p.Remaining < 2) return false;
        ushort len = p.ReadUShort();
        if (len > 128 || p.Remaining < len) return false;
        p.ReadBytes(len);
        return true;
    }

    private static Entity? ParsePlayerSpawn(Packet p, uint refObjId, ItemDatabase db, bool strictValidation = false)
    {
        if (p.Remaining < 6) return null;

        p.ReadByte(); // Scale
        p.ReadByte(); // HwanLevel
        byte pvpCape = p.ReadByte();
        p.ReadByte(); // AutoInvestExp
        p.ReadByte(); // InventorySize
        byte equipCount = p.ReadByte();
        if (equipCount > 24) return null;

        bool wearingJobSuit = false;
        for (int i = 0; i < equipCount; i++)
        {
            if (p.Remaining < 4) return null;
            uint itemId = p.ReadUInt();
            if (db.TryGet(itemId, out var item))
            {
                if (item.TypeId1 == 3 && item.TypeId2 == 1)
                {
                    if (p.Remaining < 1) return null;
                    p.ReadByte(); // OptLevel
                    // Yalnızca gerçek Job kıyafetleri (TypeId3==7 ve TypeId4 1/2/3: Trader/Thief/Hunter)
                    // guild bilgisini gizler; PvP pelerini (pvpCape != 0) gizlemez.
                    if (item.TypeId3 == 7 && item.TypeId4 is 1 or 2 or 3)
                        wearingJobSuit = true;
                }
            }
            else
            {
                if (p.Remaining < 1) return null;
                p.ReadByte();
            }
        }

        if (p.Remaining < 2) return null;
        p.ReadByte(); // AvatarMaxSlots
        byte avatarCount = p.ReadByte();
        if (avatarCount > 16) return null;
        for (int i = 0; i < avatarCount; i++)
        {
            if (p.Remaining < 5) return null;
            p.ReadUInt(); // AvatarItemId
            p.ReadByte(); // OptLevel
        }

        if (p.Remaining < 1) return null;
        byte hasMask = p.ReadByte();
        if (hasMask > 1) return null;
        if (hasMask == 1)
        {
            if (p.Remaining < 4) return null;
            uint maskRefObjId = p.ReadUInt();
            if (db.IsPlayerObj(maskRefObjId))
            {
                if (p.Remaining < 2) return null;
                p.ReadByte(); // Scale
                byte maskItemCount = p.ReadByte();
                if (maskItemCount > 24) return null;
                for (int i = 0; i < maskItemCount; i++)
                {
                    if (p.Remaining < 4) return null;
                    p.ReadUInt();
                }
            }
        }

        if (!TryReadBionicCommon(p, db, out uint uniqueId, out var pos, out byte lifeState, out byte status, out bool hasGmBuff))
            return null;

        if (strictValidation)
        {
            if (uniqueId == 0 || !pos.IsValid || lifeState is not (1 or 2))
                return null;
            if (float.IsNaN(pos.X) || float.IsNaN(pos.Y) || float.IsInfinity(pos.X) || float.IsInfinity(pos.Y))
                return null;
        }

        if (p.Remaining < 2) return null;
        ushort nameLen = p.ReadUShort();
        if (nameLen == 0 || nameLen > 32 || p.Remaining < nameLen) return null;
        string name = System.Text.Encoding.ASCII.GetString(p.ReadBytes(nameLen));
        if (string.IsNullOrWhiteSpace(name)) return null;

        if (strictValidation && !IsValidPlayerName(name))
            return null;

        // Kuyruk (aynı 0x3019 içinde birden fazla varlık varsa sonraki kayda hatasız geçmek için)
        if (p.Remaining >= 8)
        {
            p.ReadByte(); // JobType
            p.ReadByte(); // JobLevel
            p.ReadByte(); // PvpState
            byte transportFlag = p.ReadByte();
            p.ReadByte(); // InCombat
            if (transportFlag == 1 && p.Remaining >= 4)
                p.ReadUInt(); // TransportUniqueId
            p.ReadByte(); // ScrollMode
            byte interactMode = p.ReadByte();
            p.ReadByte(); // Unk

            // vSRO 1.188 / ExSRO: Job kıyafeti giyilmiyorsa guild alanı (guildName boş olsa bile)
            // her zaman tam olarak yazılır (GuildName + GuildId + GrantName + Crest/Union + 2 bayrak).
            if (!wearingJobSuit && p.Remaining >= 2)
            {
                TrySkipAscii(p); // GuildName
                if (p.Remaining >= 20)
                {
                    p.ReadUInt();    // GuildId
                    TrySkipAscii(p); // GrantName
                    if (p.Remaining >= 14)
                    {
                        p.ReadUInt(); // GuildLastCrestRev
                        p.ReadUInt(); // UnionId
                        p.ReadUInt(); // UnionLastCrestRev
                        p.ReadByte(); // IsFriendly
                        p.ReadByte(); // SiegeAuthority
                    }
                }
            }

            if (interactMode == 4 && p.Remaining >= 6) // Stall
            {
                TrySkipAscii(p); // StallName
                if (p.Remaining >= 4)
                    p.ReadUInt();  // DecorId
            }

            if (p.Remaining >= 2)
            {
                p.ReadByte(); // EquipmentCooldown
                p.ReadByte(); // PKFlag
            }
        }

        bool isGmFlagged = status is 4 or 5 || hasGmBuff;

        return new Entity
        {
            UniqueId = uniqueId,
            RefObjId = refObjId,
            Name = name,
            IsPlayer = true,
            Kind = EntityKind.Player,
            IsDead = lifeState == 2,
            Status = status,
            IsGmFlagged = isGmFlagged,
            Position = pos,
        };
    }

    private static bool IsValidPlayerName(string name)
    {
        if (name.Length is < 2 or > 24) return false;
        foreach (char c in name)
        {
            if (c < 0x20 || c > 0x7E) return false;
        }
        return true;
    }

    // =========================================================
    // Hareket (0xB021)
    // =========================================================

    private void HandleEntityMove(Packet packet)
    {
        if (packet.Remaining < 13) return;
        uint uid = packet.ReadUInt();
        byte hasDest = packet.ReadByte();
        if (hasDest != 1) return;

        byte xSector = packet.ReadByte();
        byte ySector = packet.ReadByte();
        ushort region = (ushort)(xSector | (ySector << 8));
        float x, z, y;
        if ((region & 0x8000) != 0)
        {
            if (packet.Remaining < 12) return;
            x = packet.ReadInt();
            z = packet.ReadInt();
            y = packet.ReadInt();
        }
        else
        {
            if (packet.Remaining < 6) return;
            x = packet.ReadShort();
            z = packet.ReadShort();
            y = packet.ReadShort();
        }

        var pos = new Position(xSector, ySector, x, y, z);
        if (uid == _game.Me.UniqueId)
        {
            _game.Me.Position = pos;
            return;
        }

        lock (_game.EntitiesLock)
        {
            if (_game.Entities.TryGetValue(uid, out var entity))
                entity.Position = pos;
        }
    }

    // =========================================================
    // Parti (0x3065, 0x3864)
    // =========================================================

    private void HandlePartyData(Packet packet)
    {
        if (packet.Remaining < 11) return;
        packet.ReadByte(); // 0xFF
        packet.ReadUInt(); // PartyId
        packet.ReadUInt(); // LeaderId
        packet.ReadByte(); // SettingsFlag
        byte count = packet.ReadByte();

        var members = new List<PartyMember>(count);
        for (int i = 0; i < count; i++)
        {
            var m = ReadPartyMember(packet);
            if (m == null) break;
            members.Add(m);
        }

        lock (_game.PartyLock)
        {
            _game.Party.Clear();
            _game.Party.AddRange(members);
        }
        _game.RaisePartyChanged();
    }

    private void HandlePartyUpdate(Packet packet)
    {
        if (packet.Remaining < 1) return;
        byte updateType = packet.ReadByte();
        bool changed = false;

        switch (updateType)
        {
            case 0x01: // Parti dağıldı / ayrıldın
                lock (_game.PartyLock)
                {
                    if (_game.Party.Count > 0)
                    {
                        _game.Party.Clear();
                        changed = true;
                    }
                }
                break;

            case 0x02: // Yeni üye katıldı
            {
                var member = ReadPartyMember(packet);
                if (member != null)
                {
                    lock (_game.PartyLock)
                    {
                        _game.Party.RemoveAll(m => m.MemberId == member.MemberId ||
                            m.Name.Equals(member.Name, StringComparison.OrdinalIgnoreCase));
                        _game.Party.Add(member);
                    }
                    changed = true;
                }
                break;
            }

            case 0x03: // Üye ayrıldı / atıldı
            {
                if (packet.Remaining < 4) break;
                uint memberId = packet.ReadUInt();
                lock (_game.PartyLock)
                    changed = _game.Party.RemoveAll(m => m.MemberId == memberId) > 0;
                break;
            }

            case 0x06: // Üye bilgi güncellemesi
            {
                if (packet.Remaining < 5) break;
                uint memberId = packet.ReadUInt();
                byte flag = packet.ReadByte();
                lock (_game.PartyLock)
                {
                    var member = _game.Party.FirstOrDefault(m => m.MemberId == memberId);
                    if (member != null)
                    {
                        if ((flag & 0x04) != 0 && packet.Remaining >= 1)
                        {
                            member.HpMpInfo = packet.ReadByte();
                            changed = true;
                        }
                        if ((flag & 0x08) != 0 && packet.Remaining >= 1)
                        {
                            member.Level = packet.ReadByte();
                            changed = true;
                        }
                    }
                }
                break;
            }
        }

        if (changed)
            _game.RaisePartyChanged();
    }

    private static PartyMember? ReadPartyMember(Packet p)
    {
        if (p.Remaining < 7) return null;
        p.ReadByte(); // 0xFF
        uint memberId = p.ReadUInt();
        string name = p.ReadAscii();
        if (p.Remaining < 18) return new PartyMember { MemberId = memberId, Name = name };

        p.ReadUInt(); // RefObjId
        byte level = p.ReadByte();
        byte hpMp = p.ReadByte();
        ushort region = p.ReadUShort();
        if ((region & 0x8000) != 0)
        {
            if (p.Remaining >= 12) { p.ReadInt(); p.ReadInt(); p.ReadInt(); }
        }
        else
        {
            if (p.Remaining >= 6) { p.ReadShort(); p.ReadShort(); p.ReadShort(); }
        }

        if (p.Remaining >= 4) { p.ReadUShort(); p.ReadUShort(); }
        if (p.Remaining >= 2) p.ReadAscii(); // GuildName
        if (p.Remaining >= 9)
        {
            p.ReadByte(); // Unk
            p.ReadUInt(); // PrimaryMastery
            p.ReadUInt(); // SecondaryMastery
        }

        return new PartyMember
        {
            MemberId = memberId,
            Name = name,
            Level = level,
            HpMpInfo = hpMp,
        };
    }

    // =========================================================
    // Sohbet (0x3026): Genel, PM, Parti, Guild
    // =========================================================

    private void HandleChat(Packet packet)
    {
        if (packet.Remaining < 3) return;
        byte rawType = packet.ReadByte();
        var channel = (ChatChannel)rawType;

        string senderName = "";
        uint senderUid = 0;
        string text;

        switch (channel)
        {
            case ChatChannel.All:
            case ChatChannel.AllGm:
                if (packet.Remaining < 6) return;
                senderUid = packet.ReadUInt();
                text = packet.ReadAscii();
                if (senderUid == _game.Me.UniqueId)
                    senderName = _game.Me.Name;
                else if (_game.FindEntityById(senderUid) is { } ent)
                    senderName = ent.Name;
                break;

            case ChatChannel.Private:
            case ChatChannel.Party:
            case ChatChannel.Guild:
            case ChatChannel.Global:
            case ChatChannel.Union:
            case ChatChannel.Academy:
                if (packet.Remaining < 4) return;
                senderName = packet.ReadAscii();
                if (packet.Remaining < 2) return;
                text = packet.ReadAscii();
                break;

            default:
                return;
        }

        if (string.IsNullOrWhiteSpace(text)) return;
        _game.RaiseChatReceived(new ChatMessage(channel, senderName, senderUid, text));
    }

    // =========================================================
    // Kimlik, İstatistik, Level, Durum ve Envanter Güncelleme
    // =========================================================

    private void HandleCharId(Packet packet)
    {
        if (packet.Remaining < 4) return;
        _game.Me.UniqueId = packet.ReadUInt();
    }

    private void HandleCharStats(Packet packet)
    {
        if (packet.Remaining < 32) return;

        packet.Position += 24;
        var me = _game.Me;
        me.MaxHp = packet.ReadUInt();
        me.MaxMp = packet.ReadUInt();
        _game.RaiseCharacterChanged();
    }

    private void HandleLevelUp(Packet packet)
    {
        if (packet.Remaining < 4) return;
        uint uniqueId = packet.ReadUInt();
        var me = _game.Me;
        if (me.UniqueId == 0 || uniqueId != me.UniqueId) return;

        me.Level++;
        _game.RaiseCharacterChanged();
    }

    private void HandleStatusUpdate(Packet packet)
    {
        if (packet.Remaining < 7) return;

        uint uniqueId = packet.ReadUInt();
        packet.ReadUShort(); // source / reason
        byte updateType = packet.ReadByte();
        if (updateType == 0 || (updateType & ~0x07) != 0) return;

        var me = _game.Me;
        if (me.UniqueId != 0 && uniqueId == me.UniqueId)
        {
            bool changed = false;
            if ((updateType & 0x01) != 0)
            {
                if (packet.Remaining < 4) return;
                uint oldHp = me.Hp;
                me.Hp = packet.ReadUInt();
                changed = true;
                if (oldHp > 0 && me.Hp == 0)
                    _game.RaiseMeDied();
            }
            if ((updateType & 0x02) != 0)
            {
                if (packet.Remaining < 4) return;
                me.Mp = packet.ReadUInt();
                changed = true;
            }
            if ((updateType & 0x04) != 0)
            {
                if (packet.Remaining < 4) return;
                me.BadStatus = packet.ReadUInt();
                changed = true;
            }

            if (changed)
                _game.RaiseCharacterChanged();
            return;
        }

        // Çevredeki diğer varlıkların (özellikle Target Master ve hedeflerin) HP=0 ölüm / canlanma takibi.
        if ((updateType & 0x01) != 0 && packet.Remaining >= 4)
        {
            uint hp = packet.ReadUInt();
            Entity? updated = null;
            lock (_game.EntitiesLock)
            {
                if (_game.Entities.TryGetValue(uniqueId, out var entity))
                {
                    bool nowDead = hp == 0;
                    if (entity.IsDead != nowDead)
                    {
                        entity.IsDead = nowDead;
                        updated = entity;
                        if (nowDead) CountKill(entity);
                    }
                }
            }
            if (updated != null)
                _game.RaiseEntityStateChanged(updated);
        }
    }

    /// <summary>0x30BF: Varlık durum değişikliği. stateType=0x00 -> LifeState (1=Canlı, 2=Ölü), stateType=0x04 -> Status (4/5=GM).</summary>
    private void HandleEntityState(Packet packet)
    {
        if (packet.Remaining < 6) return;
        uint uid = packet.ReadUInt();
        byte stateType = packet.ReadByte();
        byte stateValue = packet.ReadByte();

        Entity? updated = null;
        if (stateType == 0x00) // LifeState
        {
            bool isDead = stateValue == 2;
            lock (_game.EntitiesLock)
            {
                if (_game.Entities.TryGetValue(uid, out var entity) && entity.IsDead != isDead)
                {
                    entity.IsDead = isDead;
                    updated = entity;
                    if (isDead) CountKill(entity);
                }
            }
        }
        else if (stateType == 0x04) // Status (4 = GM Invincible, 5 = GM Invisible)
        {
            lock (_game.EntitiesLock)
            {
                if (_game.Entities.TryGetValue(uid, out var entity))
                {
                    entity.Status = stateValue;
                    if (stateValue is 4 or 5)
                    {
                        entity.IsGmFlagged = true;
                        updated = entity;
                    }
                }
            }
        }

        if (updated != null)
            _game.RaiseEntityStateChanged(updated);
    }

    /// <summary>0xB045: Hedef seçme yanıtı (result=1 -> CurrentTargetId güncelle).</summary>
    private void HandleSelectObjectResponse(Packet packet)
    {
        if (packet.Remaining < 1) return;
        byte result = packet.ReadByte();
        if (result == 1 && packet.Remaining >= 4)
            _game.CurrentTargetId = packet.ReadUInt();
        else if (result != 1)
            _game.CurrentTargetId = 0;
    }

    /// <summary>
    /// 0xB070: Skill / saldırı başlangıcı.
    /// Format: result(1), unk(1), type(1), skillId(4), casterUid(4), castId(4), targetUid(4).
    /// </summary>
    private void HandleSkillBegin(Packet packet)
    {
        if (packet.Remaining < 1) return;
        byte result = packet.ReadByte();
        if (result != 1)
        {
            ushort err = packet.Remaining >= 2 ? packet.ReadUShort() : (ushort)0;
            _game.RaiseMyActionResult(false, err);
            return;
        }
        if (packet.Remaining < 18) return;

        packet.ReadByte(); // unk (0x02)
        packet.ReadByte(); // type (0x30)
        uint skillId = packet.ReadUInt(); // skillId
        uint casterUid = packet.ReadUInt();
        uint castId = packet.ReadUInt();
        uint targetUid = packet.ReadUInt();

        if (_game.Me.UniqueId != 0 && casterUid == _game.Me.UniqueId)
        {
            if (skillId != 0)
                TryObserveUsedResSkill(skillId, targetUid, "0xB070");
            if (targetUid != 0)
            {
                if (_myAttackedTargets.Count > 512) _myAttackedTargets.Clear();
                _myAttackedTargets.Add(targetUid);
            }
            _game.RaiseMyActionResult(true, 0);
        }

        if (castId != 0 && casterUid != 0)
        {
            if (_recentCasts.Count > 256)
                _recentCasts.Clear();
            _recentCasts[castId] = casterUid;
        }

        if (casterUid != 0 && targetUid != 0 && targetUid != casterUid)
            _game.RaiseEntityTargeted(casterUid, targetUid);
    }

    /// <summary>0xB071: Skill / saldırı isabeti. castId üzerinden caster -> target eşler.</summary>
    private void HandleSkillEnd(Packet packet)
    {
        if (packet.Remaining < 9) return;
        byte result = packet.ReadByte();
        if (result != 1) return;

        uint castId = packet.ReadUInt();
        uint targetUid = packet.ReadUInt();
        if (_recentCasts.TryGetValue(castId, out uint casterUid) &&
            casterUid != 0 && targetUid != 0 && targetUid != casterUid)
        {
            _game.RaiseEntityTargeted(casterUid, targetUid);
        }
    }

    private void HandleItemUseResponse(Packet packet)
    {
        if (packet.Remaining < 1) return;
        byte result = packet.ReadByte();
        if (result != 1 || packet.Remaining < 3) return;

        byte slot = packet.ReadByte();
        ushort remaining = packet.ReadUShort();

        bool changed = false;
        lock (_game.InventoryLock)
        {
            if (_game.Inventory.TryGetValue(slot, out var item))
            {
                if (remaining == 0)
                    _game.Inventory.Remove(slot);
                else
                    item.StackCount = remaining;
                changed = true;
            }
        }
        if (changed)
            _game.RaiseInventoryChanged();
    }

    private void HandleInventoryOperation(Packet packet)
    {
        if (packet.Remaining < 2) return;
        byte result = packet.ReadByte();
        if (result != 1) return;

        byte opType = packet.ReadByte();
        bool changed = false;

        lock (_game.InventoryLock)
        {
            switch (opType)
            {
                case 0x00:
                {
                    if (packet.Remaining < 4) break;
                    byte srcSlot = packet.ReadByte();
                    byte dstSlot = packet.ReadByte();
                    ushort count = packet.ReadUShort();

                    if (!_game.Inventory.TryGetValue(srcSlot, out var src)) break;

                    if (!_game.Inventory.TryGetValue(dstSlot, out var dst))
                    {
                        if (count == 0 || count >= src.StackCount)
                        {
                            _game.Inventory.Remove(srcSlot);
                            src.Slot = dstSlot;
                            _game.Inventory[dstSlot] = src;
                        }
                        else
                        {
                            src.StackCount -= count;
                            _game.Inventory[dstSlot] = new InventoryItem
                            {
                                Slot = dstSlot,
                                RefItemId = src.RefItemId,
                                StackCount = count,
                                Info = src.Info,
                            };
                        }
                    }
                    else if (dst.RefItemId == src.RefItemId && count > 0)
                    {
                        dst.StackCount += count;
                        if (count >= src.StackCount)
                            _game.Inventory.Remove(srcSlot);
                        else
                            src.StackCount -= count;
                    }
                    else
                    {
                        src.Slot = dstSlot;
                        dst.Slot = srcSlot;
                        _game.Inventory[dstSlot] = src;
                        _game.Inventory[srcSlot] = dst;
                    }
                    changed = true;
                    break;
                }

                case 0x02: // Envanter -> Depo
                {
                    if (packet.Remaining < 2) break;
                    byte invSlot = packet.ReadByte();
                    byte storageSlot = packet.ReadByte();
                    changed = _game.Inventory.Remove(invSlot);
                    _game.StorageUsedSlots.Add(storageSlot);
                    break;
                }

                case 0x01: // Depo -> Envanter
                {
                    if (packet.Remaining < 2) break;
                    byte storageSlot = packet.ReadByte();
                    packet.ReadByte(); // invSlot (içerik 0x3013 ile yenilenir)
                    _game.StorageUsedSlots.Remove(storageSlot);
                    break;
                }

                case 0x06: // Yerden envantere toplama
                {
                    if (packet.Remaining < 1) break;
                    byte slot = packet.ReadByte();
                    if (slot == 0xFE)
                    {
                        if (packet.Remaining >= 4)
                            _game.Me.Gold += packet.ReadUInt();
                        _game.RaiseCharacterChanged();
                        break;
                    }
                    var db = _getItemDb?.Invoke();
                    InventoryItem? picked = null;
                    if (db != null)
                    {
                        try { picked = ReadItem(packet, db, slot); }
                        catch { picked = null; }
                    }
                    if (picked != null && _game.Inventory.TryGetValue(slot, out var existing) && existing.RefItemId == picked.RefItemId)
                        existing.StackCount = picked.StackCount;
                    else
                        _game.Inventory[slot] = picked ?? new InventoryItem { Slot = slot, StackCount = 1 };
                    changed = true;
                    break;
                }

                case 0x07:
                case 0x0E:
                {
                    if (packet.Remaining < 1) break;
                    byte slot = packet.ReadByte();
                    changed = _game.Inventory.Remove(slot);
                    break;
                }

                case 0x0F:
                {
                    if (packet.Remaining < 4) break;
                    byte slot = packet.ReadByte();
                    packet.ReadByte(); // flag
                    ushort count = packet.ReadUShort();
                    if (_game.Inventory.TryGetValue(slot, out var item))
                    {
                        if (count == 0) _game.Inventory.Remove(slot);
                        else item.StackCount = count;
                        changed = true;
                    }
                    break;
                }
            }
        }

        if (changed)
            _game.RaiseInventoryChanged();
    }

    // =========================================================
    // v2: Eşya okuma, karakter bilgi güncellemesi, depo, buff, dayanıklılık
    // =========================================================

    private static void SkipRent(Packet p)
    {
        uint rentType = p.ReadUInt();
        switch (rentType)
        {
            case 1: p.ReadUShort(); p.ReadUInt(); p.ReadUInt(); break;
            case 2: p.ReadUShort(); p.ReadUShort(); p.ReadUInt(); break;
            case 3: p.ReadUShort(); p.ReadUShort(); p.ReadUInt(); p.ReadUInt(); p.ReadUInt(); break;
        }
    }

    /// <summary>RentType + RefItemId + eşya gövdesini okur (slot hariç). Bilinmeyen eşyada null döner.</summary>
    private static InventoryItem? ReadItem(Packet p, ItemDatabase db, byte slot)
    {
        if (p.Remaining < 8) return null;
        SkipRent(p);
        uint refId = p.ReadUInt();
        if (!db.TryGet(refId, out var meta)) return null;

        ushort stack = 1;
        uint durability = 0;
        if (meta.TypeId1 == 3 && meta.TypeId2 == 1) // Equipment
        {
            p.ReadByte();   // OptLevel
            p.ReadULong();  // Variance
            durability = p.ReadUInt();
            byte magCount = p.ReadByte();
            for (int m = 0; m < magCount; m++) { p.ReadUInt(); p.ReadUInt(); }

            p.ReadByte(); // Socket bind type
            byte bindCount1 = p.ReadByte();
            for (int b = 0; b < bindCount1; b++) { p.ReadByte(); p.ReadUInt(); p.ReadUInt(); }

            p.ReadByte(); // Adv Elixir bind type
            byte bindCount2 = p.ReadByte();
            for (int b = 0; b < bindCount2; b++) { p.ReadByte(); p.ReadUInt(); p.ReadUInt(); }
        }
        else if (meta.TypeId1 == 3 && meta.TypeId2 == 2) // COS / Summon / Pet
        {
            byte state = p.ReadByte();
            if (state is 2 or 3 or 4)
            {
                p.ReadUInt();   // RefObjID
                p.ReadAscii();  // Name
                if (meta.TypeId3 == 2) p.ReadUInt(); // RentEndTime
                p.ReadByte();   // Unk
            }
        }
        else if (meta.TypeId1 == 3 && meta.TypeId2 == 3) // ETC / Consumable
        {
            stack = p.ReadUShort();
            if (meta.TypeId3 == 11 && meta.TypeId4 is 1 or 2)
            {
                p.ReadByte();
            }
            else if (meta.TypeId3 == 14 && meta.TypeId4 == 2)
            {
                byte magCount = p.ReadByte();
                for (int m = 0; m < magCount; m++) { p.ReadUInt(); p.ReadUInt(); }
            }
        }

        return new InventoryItem
        {
            Slot = slot,
            RefItemId = refId,
            StackCount = stack,
            Durability = durability,
            Info = meta,
        };
    }

    private void CountKill(Entity entity)
    {
        if (!entity.IsMob) return;
        if (_myAttackedTargets.Remove(entity.UniqueId) || entity.UniqueId == _game.CurrentTargetId)
        {
            _game.KilledMobCount++;
            _game.RaiseCharacterChanged();
        }
    }

    /// <summary>0x304E: Altın (1), SP (2), Berserk (4) güncellemesi.</summary>
    private void HandleCharInfoUpdate(Packet packet)
    {
        if (packet.Remaining < 2) return;
        byte type = packet.ReadByte();
        var me = _game.Me;
        switch (type)
        {
            case 1:
                if (packet.Remaining < 8) return;
                me.Gold = packet.ReadULong();
                break;
            case 2:
                if (packet.Remaining < 4) return;
                me.SkillPoints = packet.ReadUInt();
                break;
            case 4:
                me.Berserk = packet.ReadByte();
                break;
            default:
                return;
        }
        _game.RaiseCharacterChanged();
    }

    /// <summary>0x3052: Ekipman dayanıklılık güncellemesi (slot, durability).</summary>
    private void HandleDurability(Packet packet)
    {
        if (packet.Remaining < 5) return;
        byte slot = packet.ReadByte();
        uint dur = packet.ReadUInt();
        lock (_game.InventoryLock)
        {
            if (_game.Inventory.TryGetValue(slot, out var item))
                item.Durability = dur;
        }
        _game.RaiseInventoryChanged();
    }

    private void HandleStorageData(Packet packet)
    {
        if (_storageBuffer != null)
            _storageBuffer.Write(packet.GetBytes());
    }

    private void HandleStorageEnd()
    {
        if (_storageBuffer == null) return;
        var data = _storageBuffer.ToArray();
        _storageBuffer.Dispose();
        _storageBuffer = null;
        var db = _getItemDb?.Invoke();
        if (db == null || data.Length < 2) return;

        var p = new Packet(ServerStorageData, data: data);
        byte size = p.ReadByte();
        byte count = p.ReadByte();
        var used = new HashSet<byte>();
        for (int i = 0; i < count && p.Remaining >= 9; i++)
        {
            byte slot = p.ReadByte();
            used.Add(slot);
            try
            {
                if (ReadItem(p, db, slot) == null) break;
            }
            catch
            {
                break;
            }
        }

        lock (_game.InventoryLock)
        {
            _game.StorageSize = size;
            _game.StorageUsedSlots.Clear();
            foreach (var s in used) _game.StorageUsedSlots.Add(s);
            _game.StorageLoaded = true;
        }
        Log?.Invoke($"Depo yüklendi: {used.Count}/{size} slot dolu.");
    }

    /// <summary>0xB0BD: Buff eklendi (targetUid, skillId, token).</summary>
    private void HandleBuffAdd(Packet packet)
    {
        if (packet.Remaining < 12) return;
        uint target = packet.ReadUInt();
        uint skillId = packet.ReadUInt();
        uint token = packet.ReadUInt();
        if (target != _game.Me.UniqueId) return;
        lock (_game.BuffLock)
            _game.ActiveBuffs[token] = skillId;
    }

    /// <summary>0xB072: Buff bitti (result, token).</summary>
    private void HandleBuffEnd(Packet packet)
    {
        if (packet.Remaining < 5) return;
        if (packet.ReadByte() != 1) return;
        uint token = packet.ReadUInt();
        lock (_game.BuffLock)
            _game.ActiveBuffs.Remove(token);
    }
}
