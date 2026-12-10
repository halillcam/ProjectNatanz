using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.State;
using static ProjectNatanz.Core.Protocol.AgentOpcodes;

namespace ProjectNatanz.Core.Protocol;

/// <summary>Eşya kullanımı, envanter işlemleri, dayanıklılık ve depo.</summary>
public sealed partial class AgentPacketHandler
{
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
        ItemInfo? pickedInfo = null;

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
                            try { picked = ItemParser.ReadItem(packet, db, slot); }
                            catch { picked = null; }
                        }
                        pickedInfo = picked?.Info;
                        if (picked != null && _game.Inventory.TryGetValue(slot, out var existing) && existing.RefItemId == picked.RefItemId)
                            existing.StackCount = picked.StackCount;
                        else
                            _game.Inventory[slot] = picked ?? new InventoryItem { Slot = slot, StackCount = 1 };
                        changed = true;
                        break;
                    }

                // Pet topladı: 0x11 pet çantasına, 0x1C sahibin çantasına. [pet uid][slot][eşya]
                // Yalnızca "toplandı" uyarısı için okunur.
                case 0x11:
                case 0x1C:
                    {
                        if (packet.Remaining < 5 || _getItemDb?.Invoke() is not { } petDb) break;
                        packet.ReadUInt(); // pet uid
                        byte slot = packet.ReadByte();
                        if (slot == 0xFE) break; // altın
                        try { pickedInfo = ItemParser.ReadItem(packet, petDb, slot)?.Info; }
                        catch { pickedInfo = null; }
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
        if (pickedInfo != null)
            _game.RaiseItemPickedUp(pickedInfo);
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
                if (ItemParser.ReadItem(p, db, slot) == null) break;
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
}
