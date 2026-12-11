using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Protocol;

/// <summary>Karakter kimliği, istatistik, level, HP/MP durumu, varlık durumu ve hedef seçimi.</summary>
public sealed partial class AgentPacketHandler
{
    // =========================================================
    // Kimlik, İstatistik, Level, Durum ve Envanter Güncelleme
    // =========================================================

    private void HandleCharId(Packet packet)
    {
        if (packet.Remaining < 4) return;
        _game.Me.UniqueId = packet.ReadUInt();
        ReadSpawnPosition();
    }

    /// <summary>
    /// Giriş / teleport sonrası konum: karakter verisinde (0x3013) kendi kimliğimizin hemen ardından
    /// [region u16][x f][z f][y f] gelir (paket kayıtlarıyla doğrulandı).
    /// </summary>
    private void ReadSpawnPosition()
    {
        var data = _lastCharData;
        if (data == null) return;
        Span<byte> id = stackalloc byte[4];
        BitConverter.TryWriteBytes(id, _game.Me.UniqueId);
        int at = data.AsSpan().IndexOf(id);
        if (at < 0 || at + 18 > data.Length) return;
        var packet = new Packet(0, data: data.AsSpan(at + 4, 14).ToArray());
        if (ReadFloatPosition(packet) is not { } pos) return;
        _game.Me.Position = pos;
        _game.RaiseCharacterChanged();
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

    /// <summary>
    /// 0x30BF: Varlık durum değişikliği [uid][tip][değer].
    /// tip 0x00 → LifeState (1 = canlı, 2 = ölü); tip 0x04 → Status: 2 = dokunulmazlık koruması başladı,
    /// 0 = koruma bitti, 4/5 = GM (Invincible / Invisible).
    /// </summary>
    private void HandleEntityState(Packet packet)
    {
        if (packet.Remaining < 6) return;
        uint uid = packet.ReadUInt();
        byte stateType = packet.ReadByte();
        byte stateValue = packet.ReadByte();

        Entity? updated;
        lock (_game.EntitiesLock)
        {
            if (!_game.Entities.TryGetValue(uid, out var entity)) return;
            updated = stateType switch
            {
                0x00 => ApplyLifeState(entity, stateValue),
                0x04 => ApplyStatus(entity, stateValue),
                _ => null,
            };
        }

        if (updated != null)
            _game.RaiseEntityStateChanged(updated);
    }

    private Entity? ApplyLifeState(Entity entity, byte value)
    {
        bool isDead = value == 2;
        if (entity.IsDead == isDead) return null;
        entity.IsDead = isDead;
        if (isDead)
        {
            entity.IsProtected = false;
            entity.DiedAtMs = Environment.TickCount64;
            CountKill(entity);
        }
        return entity;
    }

    private static Entity? ApplyStatus(Entity entity, byte value)
    {
        entity.Status = value;
        switch (value)
        {
            case StatusProtected:
                entity.IsProtected = true;
                entity.ProtectedSinceMs = Environment.TickCount64;
                return entity;
            case StatusNormal:
                if (!entity.IsProtected) return null;
                entity.IsProtected = false;
                return entity;
            case 4 or 5:
                entity.IsGmFlagged = true;
                return entity;
            default:
                return null;
        }
    }

    /// <summary>0xB516: Oyuncunun (veya bizim) PvP pelerini / event takımı değişti [result=1][uid][cape].</summary>
    private void HandlePvpCape(Packet packet)
    {
        if (packet.Remaining < 6 || packet.ReadByte() != 1) return;
        uint uid = packet.ReadUInt();
        byte cape = packet.ReadByte();
        if (uid == _game.Me.UniqueId)
        {
            _game.Me.PvpCape = cape;
            return;
        }
        lock (_game.EntitiesLock)
        {
            if (_game.Entities.TryGetValue(uid, out var entity))
                entity.PvpCape = cape;
        }
    }

    private const byte StatusNormal = 0;
    private const byte StatusProtected = 2;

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

    /// <summary>0x30D0: Varlık hız güncellemesi (uid, yürüme hızı, koşu hızı). Kendi karakterimiz için canlı pozisyon tahmininde kullanılır.</summary>
    private void HandleEntitySpeed(Packet packet)
    {
        if (packet.Remaining < 12) return;
        uint uid = packet.ReadUInt();
        packet.ReadFloat(); // yürüme hızı
        float runSpeed = packet.ReadFloat();
        if (uid == _game.Me.UniqueId && runSpeed is > 1f and < 1000f)
            _game.Me.RunSpeed = runSpeed;
    }
}
