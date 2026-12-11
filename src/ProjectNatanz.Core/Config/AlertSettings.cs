namespace ProjectNatanz.Core.Config;

/// <summary>Merkezi ses & uyarı ayarları.</summary>
public sealed class AlertSettings
{
    public int MasterVolumePercent { get; set; } = 100;
    public bool UniqueSpawnAlert { get; set; } = false;
    public string UniqueSoundPath { get; set; } = "";
    public int UniqueVolumePercent { get; set; } = 90;
    public bool DeathAlert { get; set; } = false;
    public string DeathSoundPath { get; set; } = "";
    public int DeathVolumePercent { get; set; } = 90;

    /// <summary>Doğduğu duyurulunca alarm çalınacak unique adları.</summary>
    public List<string> UniqueAlarms { get; set; } = new();
    /// <summary>Karakter veya pet toplayınca alarm çalınacak eşyalar (<see cref="Data.ItemInfo.AlarmKey"/>).</summary>
    public List<string> ItemAlarms { get; set; } = new();
    public string ItemSoundPath { get; set; } = "";
    public int ItemVolumePercent { get; set; } = 90;
    /// <summary>Alana dönülemedi / oto giriş vazgeçti alarmı.</summary>
    public string RouteSoundPath { get; set; } = "";
    public int RouteVolumePercent { get; set; } = 90;

    public int Effective(int perAlertPercent) =>
        Math.Clamp(perAlertPercent, 0, 100) * Math.Clamp(MasterVolumePercent, 0, 100) / 100;
}
