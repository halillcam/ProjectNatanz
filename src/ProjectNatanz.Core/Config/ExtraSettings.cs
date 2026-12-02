namespace ProjectNatanz.Core.Config;

/// <summary>Ekstra: Kale Kalbi ve Unique otomatik hedefleme.</summary>
public sealed class ExtraSettings
{
    public bool AutoSelectFortressHeart { get; set; } = false;
    public bool AutoSelectUnique { get; set; } = false;
    /// <summary>Media.pk2 ginterface.txt: Game Guide yerine Console (kamera için).</summary>
    public bool FakeConsoleEnabled { get; set; } = false;
    public int RangeMeters { get; set; } = 60;
}
