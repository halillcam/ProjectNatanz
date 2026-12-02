using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Protocol;

/// <summary>Parti verisi ve parti güncellemeleri.</summary>
public sealed partial class AgentPacketHandler
{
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
}
