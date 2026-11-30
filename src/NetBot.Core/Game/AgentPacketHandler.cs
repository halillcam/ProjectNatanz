using NetBot.Core.Network;

namespace NetBot.Core.Game;

/// <summary>
/// Agent sunucusu paketlerini ayrıştırıp <see cref="GameState"/> içindeki karakter, envanter,
/// çevredeki oyuncular, parti ve sohbet verilerini günceller.
/// </summary>
public sealed class AgentPacketHandler
{
    private const ushort ClientCharSelect = 0x7001;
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

    private readonly GameState _game;
    private readonly Func<ItemDatabase?>? _getItemDb;
    private readonly Dictionary<uint, uint> _recentCasts = new();
    private MemoryStream? _charDataBuffer;
    private MemoryStream? _groupSpawnBuffer;
    private byte _groupSpawnMode;
    private ushort _groupSpawnCount;

    public event Action<string>? Log;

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
        p.ReadULong();  // RemainGold
        p.ReadUInt();   // RemainSkillPoint
        p.ReadUShort(); // RemainStatPoint
        p.ReadByte();   // RemainHwanCount
        p.ReadUInt();   // GatheredExpPoint
        uint hp = p.ReadUInt();
        uint mp = p.ReadUInt();

        var me = _game.Me;
        me.Level = level;
        me.Hp = hp;
        me.Mp = mp;
        me.BadStatus = 0;
        _game.InGame = true;

        // Yeni bölge/teleport yüklendiğinde eski çevredeki varlıkları temizle.
        lock (_game.EntitiesLock)
            _game.Entities.Clear();
        _game.RaiseEntitiesChanged();
        _game.RaiseCharacterChanged();

        string nick = string.IsNullOrEmpty(me.Name) ? "-" : me.Name;
        Log?.Invoke($"Karakter verisi alındı: {nick} (Lv.{me.Level}, HP:{me.Hp}, MP:{me.Mp})");

        if (data.Length < 62) return;
        p.Position = 60;
        if (ParseInventory(p, out var db) && db != null)
            ParseAvatarMasteriesAndSkills(p, db);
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
            uint rentType = p.ReadUInt();
            switch (rentType)
            {
                case 1:
                    p.ReadUShort(); p.ReadUInt(); p.ReadUInt();
                    break;
                case 2:
                    p.ReadUShort(); p.ReadUShort(); p.ReadUInt();
                    break;
                case 3:
                    p.ReadUShort(); p.ReadUShort(); p.ReadUInt(); p.ReadUInt(); p.ReadUInt();
                    break;
            }

            uint refId = p.ReadUInt();
            if (!db.TryGet(refId, out var meta))
            {
                Log?.Invoke($"Envanter ayrıştırma durdu: bilinmeyen RefItemID={refId} (slot {slot}, sıra {i}/{itemCount}).");
                fullInventoryParsed = false;
                break;
            }

            ushort stack = 1;
            if (meta.TypeId1 == 3 && meta.TypeId2 == 1) // Equipment
            {
                p.ReadByte();   // OptLevel
                p.ReadULong();  // Variance
                p.ReadUInt();   // Durability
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

            parsed[slot] = new InventoryItem
            {
                Slot = slot,
                RefItemId = refId,
                StackCount = stack,
                Info = meta,
            };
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

    private void ParseAvatarMasteriesAndSkills(Packet p, ItemDatabase db)
    {
        if (p.Remaining < 4) return;

        // Avatar envanteri
        p.ReadByte(); // AvatarInventorySize
        byte avatarCount = p.ReadByte();
        for (int i = 0; i < avatarCount; i++)
        {
            if (p.Remaining < 9) return;
            p.ReadByte(); // slot
            uint rentType = p.ReadUInt();
            switch (rentType)
            {
                case 1: p.ReadUShort(); p.ReadUInt(); p.ReadUInt(); break;
                case 2: p.ReadUShort(); p.ReadUShort(); p.ReadUInt(); break;
                case 3: p.ReadUShort(); p.ReadUShort(); p.ReadUInt(); p.ReadUInt(); p.ReadUInt(); break;
            }
            p.ReadUInt(); // refId
            if (p.Remaining < 16) return;
            p.ReadByte();  // optLevel
            p.ReadULong(); // variance
            p.ReadUInt();  // durability
            byte magCount = p.ReadByte();
            for (int m = 0; m < magCount; m++) { p.ReadUInt(); p.ReadUInt(); }
            p.ReadByte();
            byte b1 = p.ReadByte();
            for (int b = 0; b < b1; b++) { p.ReadByte(); p.ReadUInt(); p.ReadUInt(); }
            p.ReadByte();
            byte b2 = p.ReadByte();
            for (int b = 0; b < b2; b++) { p.ReadByte(); p.ReadUInt(); p.ReadUInt(); }
        }

        if (p.Remaining < 2) return;
        p.ReadByte(); // Unk (0)

        // Masteries
        while (p.Remaining >= 1 && p.ReadByte() == 1)
        {
            if (p.Remaining < 5) return;
            p.ReadUInt(); // MasteryId
            p.ReadByte(); // Level
        }

        if (p.Remaining < 1) return;
        p.ReadByte(); // Unk (0)

        // Öğrenilmiş Skiller
        var learnedRes = new List<SkillInfo>();
        while (p.Remaining >= 1 && p.ReadByte() == 1)
        {
            if (p.Remaining < 5) break;
            uint skillId = p.ReadUInt();
            byte enabled = p.ReadByte();
            if (enabled != 0 && db.TryGetResSkill(skillId, out var resInfo))
                learnedRes.Add(resInfo);
        }

        lock (_game.SkillsLock)
        {
            _game.LearnedResSkills.Clear();
            _game.LearnedResSkills.AddRange(learnedRes.OrderBy(s => s.Id));
        }
        _game.RaiseSkillsChanged();

        if (learnedRes.Count > 0)
            Log?.Invoke($"Açık Res skilleri bulundu ({learnedRes.Count}): {string.Join(", ", learnedRes.Select(s => s.DisplayName))}");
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
        bool anyAdded = false;
        for (int i = 0; i < count && reader.Remaining >= 4; i++)
        {
            if (!TryParseSpawnEntity(reader, db, out var entity))
                break; // Bilinmeyen varlık tipinde akışı güvenle sonlandır

            if (entity != null)
            {
                lock (_game.EntitiesLock)
                    _game.Entities[entity.UniqueId] = entity;
                anyAdded = true;
            }
        }

        if (anyAdded)
            _game.RaiseEntitiesChanged();
    }

    /// <summary>
    /// Tek bir spawn kaydını okur. Oyuncu veya Mob ise <paramref name="entity"/> doldurulur.
    /// Akış ilerleyebildiyse true, bilinmeyen yapı nedeniyle sonraki kayıtlar okunamıyorsa false döner.
    /// </summary>
    private static bool TryParseSpawnEntity(Packet p, ItemDatabase db, out Entity? entity)
    {
        entity = null;
        if (p.Remaining < 4) return false;
        uint refObjId = p.ReadUInt();

        if (!db.TryGetCharacter(refObjId, out var charObj))
            return false;

        if (charObj.IsPlayer)
        {
            entity = ParsePlayerSpawn(p, refObjId, db);
            return entity != null;
        }

        if (charObj.IsMob)
        {
            entity = ParseMobSpawn(p, refObjId, charObj.CodeName);
            return entity != null;
        }

        return false;
    }

    private static Entity? ParseMobSpawn(Packet p, uint refObjId, string codeName)
    {
        if (p.Remaining < 22) return null;
        uint uniqueId = p.ReadUInt();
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
            if (p.Remaining < 2) return null;
            ushort destRegion = p.ReadUShort();
            if ((destRegion & 0x8000) != 0)
            {
                if (p.Remaining < 12) return null;
                p.ReadInt(); p.ReadInt(); p.ReadInt();
            }
            else
            {
                if (p.Remaining < 6) return null;
                p.ReadShort(); p.ReadShort(); p.ReadShort();
            }
        }
        else
        {
            if (p.Remaining < 3) return null;
            p.ReadByte();   // HasAngle
            p.ReadUShort(); // Angle
        }

        if (p.Remaining < 17) return null;
        byte lifeState = p.ReadByte();
        p.ReadByte();  // Unk
        p.ReadByte();  // MotionState
        p.ReadByte();  // Status
        p.ReadFloat(); // WalkSpeed
        p.ReadFloat(); // RunSpeed
        p.ReadFloat(); // HwanSpeed

        byte buffCount = p.ReadByte();
        for (int i = 0; i < buffCount; i++)
        {
            if (p.Remaining < 8) return null;
            p.ReadUInt(); // SkillId
            p.ReadUInt(); // Duration
        }

        if (p.Remaining < 2) return null;
        byte talkFlag = p.ReadByte();
        if (talkFlag == 2)
        {
            if (p.Remaining < 1) return null;
            byte talkCount = p.ReadByte();
            if (p.Remaining < talkCount) return null;
            p.ReadBytes(talkCount);
        }

        if (p.Remaining >= 1)
            p.ReadByte(); // Rarity

        return new Entity
        {
            UniqueId = uniqueId,
            RefObjId = refObjId,
            Name = codeName,
            IsPlayer = false,
            IsMob = true,
            IsDead = lifeState == 2,
            Position = new Position(xSector, ySector, x, y, z),
        };
    }

    private static Entity? ParsePlayerSpawn(Packet p, uint refObjId, ItemDatabase db)
    {
        if (p.Remaining < 6) return null;

        p.ReadByte(); // Scale
        p.ReadByte(); // HwanLevel
        byte pvpCape = p.ReadByte();
        p.ReadByte(); // AutoInvestExp
        p.ReadByte(); // InventorySize
        byte equipCount = p.ReadByte();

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
                    if (item.TypeId3 == 7) wearingJobSuit = true;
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
        for (int i = 0; i < avatarCount; i++)
        {
            if (p.Remaining < 5) return null;
            p.ReadUInt(); // AvatarItemId
            p.ReadByte(); // OptLevel
        }

        if (p.Remaining < 1) return null;
        byte hasMask = p.ReadByte();
        if (hasMask == 1)
        {
            if (p.Remaining < 4) return null;
            uint maskRefObjId = p.ReadUInt();
            if (db.IsPlayerObj(maskRefObjId))
            {
                if (p.Remaining < 2) return null;
                p.ReadByte(); // Scale
                byte maskItemCount = p.ReadByte();
                for (int i = 0; i < maskItemCount; i++)
                {
                    if (p.Remaining < 4) return null;
                    p.ReadUInt();
                }
            }
        }

        if (p.Remaining < 22) return null;
        uint uniqueId = p.ReadUInt();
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
            if (p.Remaining < 2) return null;
            ushort destRegion = p.ReadUShort();
            if ((destRegion & 0x8000) != 0)
            {
                if (p.Remaining < 12) return null;
                p.ReadInt(); p.ReadInt(); p.ReadInt();
            }
            else
            {
                if (p.Remaining < 6) return null;
                p.ReadShort(); p.ReadShort(); p.ReadShort();
            }
        }
        else
        {
            if (p.Remaining < 3) return null;
            p.ReadByte();   // HasAngle
            p.ReadUShort(); // Angle
        }

        if (p.Remaining < 17) return null;
        byte lifeState = p.ReadByte();
        p.ReadByte();  // Unk
        p.ReadByte();  // MotionState
        p.ReadByte();  // Status
        p.ReadFloat(); // WalkSpeed
        p.ReadFloat(); // RunSpeed
        p.ReadFloat(); // HwanSpeed

        byte buffCount = p.ReadByte();
        for (int i = 0; i < buffCount; i++)
        {
            if (p.Remaining < 8) return null;
            p.ReadUInt(); // RefSkillId
            p.ReadUInt(); // Duration / Token
        }

        if (p.Remaining < 2) return null;
        string name = p.ReadAscii();
        if (string.IsNullOrWhiteSpace(name)) return null;

        // Kuyruk (aynı 0x3019 içinde birden fazla oyuncu varsa sonraki kayda geçebilmek için)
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

            if (!wearingJobSuit && pvpCape == 0 && p.Remaining >= 2)
            {
                string guildName = p.ReadAscii();
                if (guildName.Length > 0 && p.Remaining >= 20)
                {
                    p.ReadUInt(); // GuildId
                    p.ReadAscii(); // GrantName
                    p.ReadUInt(); // GuildLastCrestRev
                    p.ReadUInt(); // UnionId
                    p.ReadUInt(); // UnionLastCrestRev
                    p.ReadByte(); // IsFriendly
                    p.ReadByte(); // SiegeAuthority
                }
            }

            if (interactMode == 4 && p.Remaining >= 6) // Stall
            {
                p.ReadAscii(); // StallName
                p.ReadUInt();  // DecorId
            }

            if (p.Remaining >= 2)
            {
                p.ReadByte(); // EquipmentCooldown
                p.ReadByte(); // PKFlag
            }
        }

        return new Entity
        {
            UniqueId = uniqueId,
            RefObjId = refObjId,
            Name = name,
            IsPlayer = true,
            IsDead = lifeState == 2,
            Position = new Position(xSector, ySector, x, y, z),
        };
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
                me.Hp = packet.ReadUInt();
                changed = true;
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
                    }
                }
            }
            if (updated != null)
                _game.RaiseEntityStateChanged(updated);
        }
    }

    /// <summary>0x30BF: Varlık durum değişikliği. stateType=0x00 -> LifeState (1=Canlı, 2=Ölü).</summary>
    private void HandleEntityState(Packet packet)
    {
        if (packet.Remaining < 6) return;
        uint uid = packet.ReadUInt();
        byte stateType = packet.ReadByte();
        byte stateValue = packet.ReadByte();

        if (stateType != 0x00) return; // 0x00 = LifeState

        bool isDead = stateValue == 2;
        Entity? updated = null;
        lock (_game.EntitiesLock)
        {
            if (_game.Entities.TryGetValue(uid, out var entity) && entity.IsDead != isDead)
            {
                entity.IsDead = isDead;
                updated = entity;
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
        if (packet.Remaining < 19) return;
        byte result = packet.ReadByte();
        if (result != 1) return;

        packet.ReadByte(); // unk (0x02)
        packet.ReadByte(); // type (0x30)
        packet.ReadUInt(); // skillId
        uint casterUid = packet.ReadUInt();
        uint castId = packet.ReadUInt();
        uint targetUid = packet.ReadUInt();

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
}
