namespace ProjectNatanz.Core.State;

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
