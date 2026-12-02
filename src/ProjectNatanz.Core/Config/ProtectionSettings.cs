namespace ProjectNatanz.Core.Config;

public sealed class ProtectionSettings
{
    public bool UseHpPotion { get; set; } = true;
    public int HpPotionPercent { get; set; } = 70;
    public bool UseMpPotion { get; set; } = true;
    public int MpPotionPercent { get; set; } = 50;
    public bool UseVigorPotion { get; set; } = true;
    public int VigorHpPercent { get; set; } = 40;
    public int VigorMpPercent { get; set; } = 30;
    /// <summary>Vigor HP düşüşünde kullanılsın.</summary>
    public bool VigorForHp { get; set; } = true;
    /// <summary>Vigor MP düşüşünde kullanılsın.</summary>
    public bool VigorForMp { get; set; } = true;
    /// <summary>Kullanıcının çantadan seçtiği spesifik pot RefItemId'leri (0 = otomatik).</summary>
    public uint HpPotionItemId { get; set; }
    public uint MpPotionItemId { get; set; }
    public uint VigorPotionItemId { get; set; }
    public bool UseUniversalPill { get; set; } = true;
    public bool UsePurificationPill { get; set; } = false;
    /// <summary>Aynı tip pot iki kez basılmasın diye bekleme süresi (ms).</summary>
    public int PotionCooldownMs { get; set; } = 1000;
    /// <summary>Pot/Pill kullanım gecikmesi (ms).</summary>
    public int UseDelayMs { get; set; } = 250;
    /// <summary>Gecikmeye eklenecek rastgele sapma (0..ms).</summary>
    public int UseDelayJitterMs { get; set; } = 120;
    /// <summary>Bir oyuncu karakterimize saldırdığında sesli uyarı çalsın mı.</summary>
    public bool AlertOnPlayerAttack { get; set; } = false;
    /// <summary>Uyarı için seçilen .wav veya .mp3 dosya yolu.</summary>
    public string PlayerAttackSoundPath { get; set; } = "";
    /// <summary>Uyarı ses seviyesi (%0 - %100).</summary>
    public int AlertVolumePercent { get; set; } = 80;
}
