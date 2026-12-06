using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.State;
using static ProjectNatanz.Core.Protocol.AgentOpcodes;

namespace ProjectNatanz.Core.Protocol;

/// <summary>Spawn kayıtlarını (oyuncu, mob, NPC, COS, yapı, yer eşyası) ayrıştırır.</summary>
internal static class SpawnParser
{
    /// <summary>
    /// Tek bir spawn kaydını okur. Oyuncu veya Mob ise <paramref name="entity"/> doldurulur.
    /// NPC, COS Pet, Yapı ve Yer Eşyası kayıtları da doğru bayt sayısıyla atlanarak
    /// aynı 0x3019 içindeki sonraki oyuncuların kaçırılması önlenir.
    /// </summary>
    internal static bool TryParseSpawnEntity(Packet p, ItemDatabase db, out Entity? entity)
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

    internal static List<Entity> ResyncRemainingPlayers(byte[] data, int searchStart, int maxCount, ItemDatabase db)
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
        out bool hasGmBuff,
        Dictionary<uint, uint>? buffs = null)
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
            uint token = p.ReadUInt();
            if (buffs != null) buffs[token] = skillId;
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
        bool holdsStaff = false;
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
                    if (IsTwoHandStaff(item))
                        holdsStaff = true;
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

        var buffs = new Dictionary<uint, uint>();
        if (!TryReadBionicCommon(p, db, out uint uniqueId, out var pos, out byte lifeState, out byte status, out bool hasGmBuff, buffs))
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

        string guildName = "";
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
                guildName = TryReadAscii(p);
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

        var entity = new Entity
        {
            UniqueId = uniqueId,
            RefObjId = refObjId,
            Name = name,
            IsPlayer = true,
            PvpCape = pvpCape,
            GuildName = guildName,
            HoldsStaff = holdsStaff,
            IsEuropean = db.TryGetCharacter(refObjId, out var charObj) && IsEuropeanModel(charObj),
            Kind = EntityKind.Player,
            IsDead = lifeState == 2,
            Status = status,
            IsGmFlagged = isGmFlagged,
            Position = pos,
        };
        foreach (var (token, skillId) in buffs)
            entity.Buffs[token] = skillId;
        return entity;
    }

    private static bool IsEuropeanModel(CharacterObjInfo obj) =>
        obj.CodeName.StartsWith("CHAR_EU", StringComparison.OrdinalIgnoreCase);

    /// <summary>İki elli asa (EU wizard): ITEM_EU_TSTAFF_*.</summary>
    private static bool IsTwoHandStaff(ItemInfo item) =>
        item.CodeName.Contains("_TSTAFF", StringComparison.OrdinalIgnoreCase);

    private static string TryReadAscii(Packet p)
    {
        if (p.Remaining < 2) return "";
        ushort len = p.ReadUShort();
        if (len > 128 || p.Remaining < len) return "";
        return System.Text.Encoding.ASCII.GetString(p.ReadBytes(len));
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
}
