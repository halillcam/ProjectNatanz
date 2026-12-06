using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Protocol;

/// <summary>Envanter / depo / spawn içindeki eşya gövdesini okur.</summary>
internal static class ItemParser
{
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
    internal static InventoryItem? ReadItem(Packet p, ItemDatabase db, byte slot)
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
                // Toplayıcı / ability pet (TypeId3=1, TypeId4=2) ve TypeId3=2: kira bitiş süresi (sn).
                if ((meta.TypeId3 == 1 && meta.TypeId4 == 2) || meta.TypeId3 == 2) p.ReadUInt(); // RentEndTime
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
}
