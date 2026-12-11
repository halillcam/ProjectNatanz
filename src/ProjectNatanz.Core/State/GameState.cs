using ProjectNatanz.Core.Data;

namespace ProjectNatanz.Core.State;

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
    /// <summary>0x3013'ten okunan tüm açık skiller (ID -> bilgi).</summary>
    public Dictionary<uint, SkillInfo> LearnedSkills { get; } = new();
    /// <summary>Karakter üzerindeki aktif buff'lar: token -> skillId.</summary>
    public Dictionary<uint, uint> ActiveBuffs { get; } = new();
    public object BuffLock { get; } = new();
    /// <summary>Depo (banka) içindeki dolu slotlar.</summary>
    public HashSet<byte> StorageUsedSlots { get; } = new();
    public byte StorageSize { get; set; }
    public bool StorageLoaded { get; set; }
    public int KilledMobCount { get; set; }
    public List<PartyMember> Party { get; } = new();
    public Dictionary<uint, Entity> Entities { get; } = new();

    public event Action? CharacterChanged;
    public event Action? InventoryChanged;
    public event Action? SkillsChanged;
    public event Action? EntitiesChanged;
    public event Action<Entity>? EntitySpawned;
    public event Action<Entity>? EntityStateChanged;
    /// <summary>Biri birine skill / saldırı yaptı: caster, hedef, dostça mı (buff, heal, res).</summary>
    public event Action<uint, uint, bool>? EntityTargeted;
    public event Action<Entity?>? TargetChanged;
    public event Action? PartyChanged;
    public event Action<ChatMessage>? ChatReceived;
    /// <summary>Sunucu bir unique'in doğduğunu duyurdu (0x300C); parametre canavarın görünen adı.</summary>
    public event Action<string>? UniqueAnnounced;
    /// <summary>Karakter veya pet yerden bir eşya aldı (0xB034).</summary>
    public event Action<ItemInfo>? ItemPickedUp;
    /// <summary>Karakter teleport/yeniden yükleme sonrası (0x3013) yeni bölgeye girdi.</summary>
    public event Action? Teleported;
    /// <summary>Kendi karakterimiz öldü.</summary>
    public event Action? MeDied;
    /// <summary>Kendi skill/aksiyon sonucumuz (başarılı mı, hata kodu).</summary>
    public event Action<bool, ushort, uint>? MyActionResult;

    public void RaiseCharacterChanged() => CharacterChanged?.Invoke();
    public void RaiseInventoryChanged() => InventoryChanged?.Invoke();
    public void RaiseSkillsChanged() => SkillsChanged?.Invoke();
    public void RaiseEntitiesChanged() => EntitiesChanged?.Invoke();
    public void RaiseEntitySpawned(Entity entity) => EntitySpawned?.Invoke(entity);
    public void RaiseEntityStateChanged(Entity entity) => EntityStateChanged?.Invoke(entity);
    public void RaiseEntityTargeted(uint casterUniqueId, uint targetUniqueId, bool friendly = false) =>
        EntityTargeted?.Invoke(casterUniqueId, targetUniqueId, friendly);
    public void RaiseTargetChanged(Entity? target) => TargetChanged?.Invoke(target);
    public void RaisePartyChanged() => PartyChanged?.Invoke();
    public void RaiseChatReceived(ChatMessage message) => ChatReceived?.Invoke(message);
    public void RaiseTeleported() => Teleported?.Invoke();
    public void RaiseUniqueAnnounced(string name) => UniqueAnnounced?.Invoke(name);
    public void RaiseItemPickedUp(ItemInfo item) => ItemPickedUp?.Invoke(item);
    public void RaiseMeDied() => MeDied?.Invoke();
    public void RaiseMyActionResult(bool ok, ushort error, uint skillId = 0) => MyActionResult?.Invoke(ok, error, skillId);

    public List<SkillInfo> GetLearnedSkillsSnapshot()
    {
        lock (SkillsLock)
            return LearnedSkills.Values.OrderBy(s => s.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public bool IsSkillLearned(uint id)
    {
        lock (SkillsLock)
            return LearnedSkills.ContainsKey(id);
    }

    public bool HasActiveBuff(uint skillId)
    {
        lock (BuffLock)
            return ActiveBuffs.ContainsValue(skillId);
    }

    /// <summary>Başka bir oyuncuya buff eklendi (0xB0BD). Görünmeyen varlık yoksayılır.</summary>
    public void AddPlayerBuff(uint uid, uint token, uint skillId)
    {
        Entity? e;
        lock (EntitiesLock) Entities.TryGetValue(uid, out e);
        if (e == null) return;
        lock (BuffLock) e.Buffs[token] = skillId;
    }

    /// <summary>Token'ı taşıyan görünür oyuncudan buff'ı kaldırır (0xB072). Kilit sırası: EntitiesLock → BuffLock.</summary>
    public void RemovePlayerBuff(uint token)
    {
        lock (EntitiesLock)
        lock (BuffLock)
        {
            foreach (var e in Entities.Values)
                if (e.IsPlayer && e.Buffs.Remove(token)) return;
        }
    }

    /// <summary>Oyuncuda verilen skill ailesinden herhangi bir buff var mı.</summary>
    public bool PlayerHasBuff(Entity e, Func<uint, bool> isSkill)
    {
        lock (BuffLock)
        {
            foreach (uint skillId in e.Buffs.Values)
                if (isSkill(skillId)) return true;
        }
        return false;
    }

    public List<Entity> GetEntitiesSnapshot(Func<Entity, bool>? filter = null)
    {
        lock (EntitiesLock)
            return filter == null ? Entities.Values.ToList() : Entities.Values.Where(filter).ToList();
    }

    /// <summary>Kendi karakterimize ait toplayıcı pet (yoksa saldırı peti).</summary>
    public Entity? FindMyPickupPet()
    {
        uint me = Me.UniqueId;
        if (me == 0) return null;
        lock (EntitiesLock)
        {
            return Entities.Values.FirstOrDefault(e => e.Kind == EntityKind.Cos && e.OwnerUniqueId == me && e.CosType == 4)
                ?? Entities.Values.FirstOrDefault(e => e.Kind == EntityKind.Cos && e.OwnerUniqueId == me && e.CosType == 3);
        }
    }

    /// <summary>Çantadaki (ekipman hariç) boş slot sayısı.</summary>
    public int FreeBagSlots()
    {
        lock (InventoryLock)
        {
            if (InventorySize <= FirstBagSlot) return int.MaxValue;
            int used = Inventory.Keys.Count(k => k >= FirstBagSlot && k < InventorySize);
            return Math.Max(0, InventorySize - FirstBagSlot - used);
        }
    }

    /// <summary>Envanterdeki belirli türden eşyaları RefItemId'ye göre gruplayıp toplam adetleriyle döner.</summary>
    public List<(ItemInfo Info, int Total)> GetConsumableGroups(ConsumableKind kind)
    {
        lock (InventoryLock)
        {
            return Inventory.Values
                .Where(i => i.Slot >= FirstBagSlot && i.Info != null && i.Info.ConsumableKind == kind)
                .GroupBy(i => i.RefItemId)
                .Select(g => (g.First().Info!, g.Sum(x => (int)x.StackCount)))
                .OrderBy(t => t.Item1.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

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
                LearnedSkills.TryAdd(skill.Id, skill);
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

    public InventoryItem? FindConsumable(ConsumableKind kind, uint preferredRefItemId = 0)
    {
        if (kind == ConsumableKind.None) return null;
        if (preferredRefItemId != 0)
        {
            lock (InventoryLock)
            {
                var preferred = Inventory.Values
                    .Where(i => i.Slot >= FirstBagSlot && i.StackCount > 0 && i.RefItemId == preferredRefItemId)
                    .OrderBy(i => i.Slot)
                    .FirstOrDefault();
                if (preferred != null) return preferred;
            }
        }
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
