namespace NetBot.Core.Game;

public enum ChatChannel : byte
{
    All = 0x01,
    Private = 0x02,
    AllGm = 0x03,
    Party = 0x04,
    Guild = 0x05,
    Global = 0x06,
    Union = 0x0B,
    Academy = 0x10,
}

public sealed record ChatMessage(ChatChannel Channel, string SenderName, uint SenderUniqueId, string Text);

/// <summary>Oyun dünyasındaki konum. Silkroad bölge (region) + bölge içi koordinat kullanır.</summary>
public readonly record struct Position(byte XSector, byte YSector, float X, float Y, float Z)
{
    public bool IsValid => XSector != 0 || YSector != 0;

    /// <summary>Dünya koordinatına çevirir. Bir bölge 1920 birim, bölge içi koordinat 10'a bölünür.</summary>
    public (float X, float Y) ToWorld() =>
        ((XSector - 135) * 192f + X / 10f, (YSector - 92) * 192f + Y / 10f);

    public float DistanceTo(Position other)
    {
        var a = ToWorld();
        var b = other.ToWorld();
        float dx = a.X - b.X, dy = a.Y - b.Y;
        return MathF.Sqrt(dx * dx + dy * dy);
    }
}

public sealed class Character
{
    public uint UniqueId { get; set; }
    public string Name { get; set; } = "";
    public byte Level { get; set; }
    public uint Hp { get; set; }
    public uint MaxHp { get; set; }
    public uint Mp { get; set; }
    public uint MaxMp { get; set; }
    public uint BadStatus { get; set; }
    public Position Position { get; set; }
    public bool IsAlive => Hp > 0;
    public bool HasBadStatus => BadStatus != 0;

    public int HpPercent => MaxHp == 0 ? 0 : (int)((ulong)Hp * 100 / MaxHp);
    public int MpPercent => MaxMp == 0 ? 0 : (int)((ulong)Mp * 100 / MaxMp);
}

public sealed class InventoryItem
{
    public byte Slot { get; set; }
    public uint RefItemId { get; set; }
    public ushort StackCount { get; set; }
    public ItemInfo? Info { get; set; }
}

public sealed class PartyMember
{
    public uint MemberId { get; set; }
    public string Name { get; set; } = "";
    public byte Level { get; set; }
    public byte HpMpInfo { get; set; }
}

/// <summary>Etrafta görünen oyuncu veya mob.</summary>
public sealed class Entity
{
    public uint UniqueId { get; set; }
    public uint RefObjId { get; set; }
    public string Name { get; set; } = "";
    public bool IsPlayer { get; set; }
    public bool IsMob { get; set; }
    public bool IsDead { get; set; }
    public byte Status { get; set; }
    public bool IsGmFlagged { get; set; }
    public Position Position { get; set; }
}

/// <summary>Bot'un bildiği tüm oyun durumu. Paket ayrıştırıcıları burayı günceller.</summary>
public sealed class GameState
{
    public const byte FirstBagSlot = 13;

    public object InventoryLock { get; } = new();
    public object EntitiesLock { get; } = new();
    public object PartyLock { get; } = new();
    public object SkillsLock { get; } = new();

    public bool InGame { get; set; }
    public Character Me { get; } = new();
    public uint CurrentTargetId { get; set; }
    public byte InventorySize { get; set; }
    public Dictionary<byte, InventoryItem> Inventory { get; } = new();
    public List<SkillInfo> LearnedResSkills { get; } = new();
    public List<SkillInfo> CatalogResSkills { get; } = new();
    public List<PartyMember> Party { get; } = new();
    public Dictionary<uint, Entity> Entities { get; } = new();

    public event Action? CharacterChanged;
    public event Action? InventoryChanged;
    public event Action? SkillsChanged;
    public event Action? EntitiesChanged;
    public event Action<Entity>? EntitySpawned;
    public event Action<Entity>? EntityStateChanged;
    public event Action<uint, uint>? EntityTargeted;
    public event Action<Entity?>? TargetChanged;
    public event Action? PartyChanged;
    public event Action<ChatMessage>? ChatReceived;

    public void RaiseCharacterChanged() => CharacterChanged?.Invoke();
    public void RaiseInventoryChanged() => InventoryChanged?.Invoke();
    public void RaiseSkillsChanged() => SkillsChanged?.Invoke();
    public void RaiseEntitiesChanged() => EntitiesChanged?.Invoke();
    public void RaiseEntitySpawned(Entity entity) => EntitySpawned?.Invoke(entity);
    public void RaiseEntityStateChanged(Entity entity) => EntityStateChanged?.Invoke(entity);
    public void RaiseEntityTargeted(uint casterUniqueId, uint targetUniqueId) => EntityTargeted?.Invoke(casterUniqueId, targetUniqueId);
    public void RaiseTargetChanged(Entity? target) => TargetChanged?.Invoke(target);
    public void RaisePartyChanged() => PartyChanged?.Invoke();
    public void RaiseChatReceived(ChatMessage message) => ChatReceived?.Invoke(message);

    public List<SkillInfo> GetLearnedResSkillsSnapshot()
    {
        lock (SkillsLock)
            return LearnedResSkills.ToList();
    }

    public List<SkillInfo> GetCatalogResSkillsSnapshot()
    {
        lock (SkillsLock)
            return CatalogResSkills.ToList();
    }

    public void SetCatalogResSkills(IEnumerable<SkillInfo> skills)
    {
        lock (SkillsLock)
        {
            CatalogResSkills.Clear();
            CatalogResSkills.AddRange(skills);
        }
        RaiseSkillsChanged();
    }

    public bool AddLearnedResSkill(SkillInfo skill)
    {
        bool added;
        lock (SkillsLock)
        {
            if (LearnedResSkills.Any(s => s.Id == skill.Id))
            {
                added = false;
            }
            else
            {
                LearnedResSkills.Add(skill);
                LearnedResSkills.Sort((a, b) => a.Id.CompareTo(b.Id));
                added = true;
            }
        }
        if (added)
            RaiseSkillsChanged();
        return added;
    }

    public bool IsPartyMember(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        lock (PartyLock)
            return Party.Any(m => m.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public InventoryItem? FindConsumable(ConsumableKind kind)
    {
        if (kind == ConsumableKind.None) return null;
        lock (InventoryLock)
        {
            InventoryItem? best = null;
            foreach (var item in Inventory.Values)
            {
                if (item.Slot < FirstBagSlot || item.StackCount == 0) continue;
                if (item.Info?.ConsumableKind != kind) continue;
                if (best == null || item.Slot < best.Slot)
                    best = item;
            }
            return best;
        }
    }

    public int CountConsumableSlots(ConsumableKind kind)
    {
        lock (InventoryLock)
        {
            int count = 0;
            foreach (var item in Inventory.Values)
            {
                if (item.Slot >= FirstBagSlot && item.StackCount > 0 && item.Info?.ConsumableKind == kind)
                    count++;
            }
            return count;
        }
    }

    public Entity? FindPlayer(string name)
    {
        lock (EntitiesLock)
        {
            return Entities.Values.FirstOrDefault(e =>
                e.IsPlayer && e.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }
    }

    public Entity? FindEntityById(uint uniqueId)
    {
        lock (EntitiesLock)
            return Entities.TryGetValue(uniqueId, out var e) ? e : null;
    }

    public List<Entity> GetPlayersSnapshot()
    {
        lock (EntitiesLock)
        {
            return Entities.Values
                .Where(e => e.IsPlayer && !string.IsNullOrEmpty(e.Name))
                .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    public List<PartyMember> GetPartySnapshot()
    {
        lock (PartyLock)
            return Party.ToList();
    }
}
