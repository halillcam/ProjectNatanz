using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.State;
using static ProjectNatanz.Core.Protocol.AgentOpcodes;

namespace ProjectNatanz.Core.Protocol;

/// <summary>Çevredeki varlıklar: spawn / despawn / grup spawn ve hareket.</summary>
public sealed partial class AgentPacketHandler
{
    // =========================================================
    // Çevredeki Oyuncular: Spawn / Despawn (0x3015..0x3019)
    // =========================================================

    private void HandleSingleSpawn(Packet packet)
    {
        var db = _getItemDb?.Invoke();
        if (db == null || packet.Remaining < 4) return;

        var p = new Packet(ServerSingleSpawn, data: packet.GetBytes());
        if (SpawnParser.TryParseSpawnEntity(p, db, out var entity) && entity != null)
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
            if (!SpawnParser.TryParseSpawnEntity(reader, db, out var entity))
            {
                // Bilinmeyen bir varlık (portal/özel nesne vb.) gelirse akışı kesmek yerine
                // kalan tamponda sonraki geçerli oyuncu spawn kayıtlarını kurtar.
                int remainingSlots = count - i;
                var recovered = SpawnParser.ResyncRemainingPlayers(data, startPos + 1, remainingSlots, db);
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
            var from = TryReadMoveSource(packet) ?? _game.Me.LivePosition;
            _game.Me.BeginMove(from, pos);
            return;
        }

        lock (_game.EntitiesLock)
        {
            if (_game.Entities.TryGetValue(uid, out var entity))
                entity.Position = pos;
        }
    }

    /// <summary>0xB023: durma / konum düzeltme [uid][region u16][x f][z f][y f][açı u16]. Yalnızca kendi karakterimiz.</summary>
    private void HandlePositionSync(Packet packet)
    {
        if (packet.Remaining < 18 || packet.ReadUInt() != _game.Me.UniqueId) return;
        if (ReadFloatPosition(packet) is { } pos)
            _game.Me.Position = pos;
    }

    /// <summary>[region u16][x f][z f][y f]; açık alanda makul aralıkta değilse null.</summary>
    private static Position? ReadFloatPosition(Packet packet)
    {
        byte xSector = packet.ReadByte();
        byte ySector = packet.ReadByte();
        float x = packet.ReadFloat();
        float z = packet.ReadFloat();
        float y = packet.ReadFloat();
        var pos = new Position(xSector, ySector, x, y, z);
        if (!pos.IsValid) return null;
        if (!pos.IsDungeon && !(x >= 0 && x <= 1920 && y >= 0 && y <= 1920)) return null;
        return pos;
    }

    /// <summary>
    /// 0xB021 kaynak bloğu: hasSource(1) [region(2), x*10(2), z(4 float), y*10(2)].
    /// Hareketin başladığı gerçek konum; yalnızca açık alanda ve makul aralıktaysa kullanılır.
    /// </summary>
    private static Position? TryReadMoveSource(Packet packet)
    {
        if (packet.Remaining < 11 || packet.ReadByte() != 1) return null;
        byte xSector = packet.ReadByte();
        byte ySector = packet.ReadByte();
        float x = packet.ReadShort() / 10f;
        float z = packet.ReadFloat();
        float y = packet.ReadShort() / 10f;
        var source = new Position(xSector, ySector, x, y, z);
        if (!source.IsValid || source.IsDungeon || x < 0 || x > 1920 || y < 0 || y > 1920) return null;
        return source;
    }
}
