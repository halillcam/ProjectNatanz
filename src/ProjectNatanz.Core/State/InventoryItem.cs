using ProjectNatanz.Core.Data;

namespace ProjectNatanz.Core.State;

public sealed class InventoryItem
{
    public byte Slot { get; set; }
    public uint RefItemId { get; set; }
    public ushort StackCount { get; set; }
    public uint Durability { get; set; }
    public ItemInfo? Info { get; set; }
}
