using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Protocol;

/// <summary>Skill başlangıç/isabet, öldürülen mob sayacı ve buff takibi.</summary>
public sealed partial class AgentPacketHandler
{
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
            _game.RaiseMyActionResult(true, 0, skillId);
        }

        // Tabloda olmayan skill saldırı kabul edilir (uyarıyı kaçırmaktansa çalmak).
        var db = _getItemDb?.Invoke();
        bool friendly = db != null && db.TryGetSkill(skillId, out var info) && info.IsFriendly;

        if (castId != 0 && casterUid != 0)
        {
            if (_recentCasts.Count > 256)
            {
                _recentCasts.Clear();
                _friendlyCasts.Clear();
            }
            _recentCasts[castId] = casterUid;
            if (friendly) _friendlyCasts.Add(castId);
            else _friendlyCasts.Remove(castId);
        }

        if (casterUid != 0 && targetUid != 0 && targetUid != casterUid)
            _game.RaiseEntityTargeted(casterUid, targetUid, friendly);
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
            _game.RaiseEntityTargeted(casterUid, targetUid, _friendlyCasts.Contains(castId));
        }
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

    /// <summary>0xB0BD: Buff eklendi (targetUid, skillId, token).</summary>
    private void HandleBuffAdd(Packet packet)
    {
        if (packet.Remaining < 12) return;
        uint target = packet.ReadUInt();
        uint skillId = packet.ReadUInt();
        uint token = packet.ReadUInt();
        if (target != _game.Me.UniqueId)
        {
            _game.AddPlayerBuff(target, token, skillId);
            return;
        }
        lock (_game.BuffLock)
            _game.ActiveBuffs[token] = skillId;
    }

    /// <summary>0xB072: Buff bitti (result, token).</summary>
    private void HandleBuffEnd(Packet packet)
    {
        if (packet.Remaining < 5) return;
        if (packet.ReadByte() != 1) return;
        uint token = packet.ReadUInt();
        bool mine;
        lock (_game.BuffLock)
            mine = _game.ActiveBuffs.Remove(token);
        if (!mine)
            _game.RemovePlayerBuff(token);
    }
}
