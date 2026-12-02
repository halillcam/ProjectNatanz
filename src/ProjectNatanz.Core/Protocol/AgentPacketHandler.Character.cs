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
