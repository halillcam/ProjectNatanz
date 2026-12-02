namespace ProjectNatanz.Core.State;

/// <summary>Oyun dünyasındaki konum. Silkroad bölge (region) + bölge içi koordinat kullanır.</summary>
public readonly record struct Position(byte XSector, byte YSector, float X, float Y, float Z)
{
    private const float RegionWorldSize = 192f;
    private const float LocalUnitsPerWorld = 10f;

    public bool IsValid => XSector != 0 || YSector != 0;

    /// <summary>Bölge kimliği: (YSector &lt;&lt; 8) | XSector. Zindanlarda en üst bit 1'dir.</summary>
    public ushort RegionId => (ushort)(XSector | (YSector << 8));

    public bool IsDungeon => (RegionId & 0x8000) != 0;

    /// <summary>Dünya koordinatına çevirir. Bir bölge 1920 birim, bölge içi koordinat 10'a bölünür.</summary>
    public (float X, float Y) ToWorld() =>
        ((XSector - 135) * RegionWorldSize + X / LocalUnitsPerWorld, (YSector - 92) * RegionWorldSize + Y / LocalUnitsPerWorld);

    /// <summary><see cref="ToWorld"/> tersi: dünya koordinatından bölge + bölge içi konum (yalnızca açık alan).</summary>
    public static Position FromWorld(float worldX, float worldY, float z)
    {
        int xSector = (int)MathF.Floor(worldX / RegionWorldSize) + 135;
        int ySector = (int)MathF.Floor(worldY / RegionWorldSize) + 92;
        float localX = (worldX - (xSector - 135) * RegionWorldSize) * LocalUnitsPerWorld;
        float localY = (worldY - (ySector - 92) * RegionWorldSize) * LocalUnitsPerWorld;
        return new Position((byte)Math.Clamp(xSector, 0, 255), (byte)Math.Clamp(ySector, 0, 127), localX, localY, z);
    }

    public float DistanceTo(Position other)
    {
        var a = ToWorld();
        var b = other.ToWorld();
        float dx = a.X - b.X, dy = a.Y - b.Y;
        return MathF.Sqrt(dx * dx + dy * dy);
    }
}
