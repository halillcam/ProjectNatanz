namespace ProjectNatanz.Core.Config;

/// <summary>Yeni Target Support (akıllı rakip seçimi) ayarları.</summary>
public sealed class SmartTargetSettings
{
    /// <summary>Mod 3: oyundaki Target Enemy tuşuyla seçilen hedefi en iyi adayla değiştir.</summary>
    public bool SmartKeyEnabled { get; set; } = false;
    /// <summary>Oyundaki "Target Enemy" tuşu (aynı tuş).</summary>
    public string TargetEnemyKey { get; set; } = "";
    /// <summary>Mod 3 menzili (metre).</summary>
    public int KeyRangeMeters { get; set; } = 40;
    /// <summary>Rakip tanımı: Auto / Ftw / Event / General.</summary>
    public string EnemyMode { get; set; } = "Auto";
    /// <summary>FTW'de dost sayılan kendi guild adımız (boşsa FTW'de parti kuralı kullanılır).</summary>
    public string MyGuildName { get; set; } = "";
    /// <summary>Client'ın 0x7045 paketini tuş basışı beklerken tutma süresi (ms).</summary>
    public int HoldMs { get; set; } = 30;
    /// <summary>Otomatik modlarda hedef almadan önceki gecikme (ms) — ileride Alan/Buff modu için.</summary>
    public int AutoDelayMinMs { get; set; } = 80;
    public int AutoDelayMaxMs { get; set; } = 100;
    /// <summary>Alan modu yarıçapı (metre) — ileride Alan modu için.</summary>
    public int AreaRangeMeters { get; set; } = 16;
}
