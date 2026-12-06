namespace ProjectNatanz.Core.Config;

public sealed class TargetSupportSettings
{
    public bool Enabled { get; set; }
    public string PrimaryMaster { get; set; } = "";
    public string BackupMaster { get; set; } = "";
    /// <summary>Eski menzil alanı (geriye dönük uyumluluk).</summary>
    public int MaxRange { get; set; } = 500;
    /// <summary>Maksimum hedef menzili (metre, varsayılan 30m, en fazla 1000m).</summary>
    public int MaxRangeMeters { get; set; } = 30;
    /// <summary>İşaretliyse menzil sınırı yok: Master'ın hedefi ne kadar uzakta olursa olsun alınır.</summary>
    public bool UnlimitedRange { get; set; } = false;
    /// <summary>Kullanılmıyor (v2.2.3'te gecikme kaldırıldı); eski ayar dosyalarıyla uyum için korunur.</summary>
    public int MinDelayMs { get; set; } = 350;
    /// <summary>Kullanılmıyor (v2.2.3'te gecikme kaldırıldı); eski ayar dosyalarıyla uyum için korunur.</summary>
    public int MaxDelayMs { get; set; } = 850;
    /// <summary>Kullanılmıyor (v2.2.3'te soğuma kaldırıldı); eski ayar dosyalarıyla uyum için korunur.</summary>
    public int SwitchCooldownMs { get; set; } = 1200;
    /// <summary>İşaretliyse yalnızca oyuncu hedefleri kilitlenir, mob hedefleri yoksayılır.</summary>
    public bool PlayersOnly { get; set; } = false;
    /// <summary>1. Target Master canlanıp alana döndüğünde otomatik geri geçilsin mi.</summary>
    public bool ReturnToPrimaryWhenAlive { get; set; } = true;
    /// <summary>Target Support kısayol tuşu/kombinasyonu (ör. F1, Alt+Q, XButton1). Boşsa sürekli aktif.</summary>
    public string Hotkey { get; set; } = "";
    /// <summary>Kısayol çalışma modu: "Hold" (Basılı Tut), "Toggle" (Aç-Kapa), "Press" (Tek Basış).</summary>
    public string HotkeyMode { get; set; } = "Press";
    /// <summary>Kısayola basıldıktan sonra Master'ın hedefini almadan önceki rastgele gecikmenin alt sınırı (ms, 0 = anında).</summary>
    public int KeyDelayMinMs { get; set; } = 0;
    /// <summary>Kısayol gecikmesinin üst sınırı (ms).</summary>
    public int KeyDelayMaxMs { get; set; } = 0;
}
