using NetBot.Core.Network;

namespace NetBot.Core.Game;

/// <summary>vSRO 1.188 / ExSRO istemci (C→S) paketleri için ortak üreticiler.</summary>
public static class GamePackets
{
    public const ushort ClientMove = 0x7021;
    public const ushort ClientInventoryOp = 0x7034;
    public const ushort ClientStorageOpen = 0x703C;
    public const ushort ClientRepair = 0x703E;
    public const ushort ClientSelect = 0x7045;
    public const ushort ClientNpcTalk = 0x7046;
    public const ushort ClientNpcClose = 0x704B;
    public const ushort ClientUseItem = 0x704C;
    public const ushort ClientAction = 0x7074;
    public const ushort ClientBerserk = 0x70A7;
    public const ushort ClientPetCommand = 0x70C5;

    public static Packet Select(uint uid) => new Packet(ClientSelect).WriteUInt(uid);

    /// <summary>Normal saldırı (0x7074: execute, action=1, target=entity).</summary>
    public static Packet Attack(uint uid) =>
        new Packet(ClientAction).WriteByte(1).WriteByte(1).WriteByte(1).WriteUInt(uid);

    /// <summary>Skill kullanımı. <paramref name="targetUid"/> 0 ise hedefsiz (buff / alan skili).</summary>
    public static Packet CastSkill(uint skillId, uint targetUid)
    {
        var p = new Packet(ClientAction).WriteByte(1).WriteByte(4).WriteUInt(skillId);
        if (targetUid != 0) p.WriteByte(1).WriteUInt(targetUid);
        else p.WriteByte(0);
        return p;
    }

    /// <summary>Karakter ile yerden eşya toplama (0x7074: action=2).</summary>
    public static Packet PickupByCharacter(uint itemUid) =>
        new Packet(ClientAction).WriteByte(1).WriteByte(2).WriteByte(1).WriteUInt(itemUid);

    /// <summary>Pet ile eşya toplama (0x70C5: petUid, komut=8, itemUid).</summary>
    public static Packet PickupByPet(uint petUid, uint itemUid) =>
        new Packet(ClientPetCommand).WriteUInt(petUid).WriteByte(8).WriteUInt(itemUid);

    public static Packet Berserk() => new Packet(ClientBerserk).WriteByte(1);

    public static Packet UseItem(InventoryItem item) =>
        new Packet(ClientUseItem, encrypted: true).WriteByte(item.Slot).WriteUShort(item.Info?.UseTypeFlag ?? 0);

    public static Packet NpcTalk(uint npcUid, byte option) => new Packet(ClientNpcTalk).WriteUInt(npcUid).WriteByte(option);
    public static Packet NpcClose(uint npcUid) => new Packet(ClientNpcClose).WriteUInt(npcUid);
    public static Packet StorageOpen(uint npcUid) => new Packet(ClientStorageOpen).WriteUInt(npcUid).WriteByte(0);

    /// <summary>Envanterden depoya taşıma (0x7034 tip 2).</summary>
    public static Packet StoreItem(byte invSlot, byte storageSlot, uint npcUid) =>
        new Packet(ClientInventoryOp).WriteByte(2).WriteByte(invSlot).WriteByte(storageSlot).WriteUInt(npcUid);

    /// <summary>Tüm ekipmanı tamir et (0x703E, tip 2).</summary>
    public static Packet RepairAll(uint npcUid) => new Packet(ClientRepair).WriteUInt(npcUid).WriteByte(2);

    public static Packet Move(Position pos)
    {
        ushort region = (ushort)(pos.XSector | (pos.YSector << 8));
        var p = new Packet(ClientMove).WriteByte(1).WriteByte(pos.XSector).WriteByte(pos.YSector);
        if ((region & 0x8000) != 0)
            p.WriteInt((int)pos.X).WriteInt((int)pos.Z).WriteInt((int)pos.Y);
        else
            p.WriteShort((short)pos.X).WriteShort((short)pos.Z).WriteShort((short)pos.Y);
        return p;
    }

    /// <summary>Dünya koordinatından (metre) bölge + bölge içi koordinata çevirir.</summary>
    public static Position FromWorld(float wx, float wy, float z)
    {
        int xs = (int)MathF.Floor(wx / 192f) + 135;
        int ys = (int)MathF.Floor(wy / 192f) + 92;
        xs = Math.Clamp(xs, 1, 255);
        ys = Math.Clamp(ys, 1, 127);
        float lx = (wx - (xs - 135) * 192f) * 10f;
        float ly = (wy - (ys - 92) * 192f) * 10f;
        return new Position((byte)xs, (byte)ys, lx, ly, z);
    }

    /// <summary><paramref name="from"/>'dan <paramref name="to"/>'ya doğru, hedefe <paramref name="stopMeters"/> kala duran nokta.</summary>
    public static Position PointTowards(Position from, Position to, float stopMeters)
    {
        if ((to.YSector & 0x80) != 0 || !from.IsValid) return to;
        var a = from.ToWorld();
        var b = to.ToWorld();
        float dx = b.X - a.X, dy = b.Y - a.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist <= stopMeters || dist < 0.01f) return from;
        float k = (dist - stopMeters) / dist;
        return FromWorld(a.X + dx * k, a.Y + dy * k, to.Z);
    }
}
