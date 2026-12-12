using System.Text.Json;

namespace ProjectNatanz.Core.Config;

/// <summary>Tüm bot ayarları. settings.json dosyasına kaydedilir.</summary>
public sealed class BotSettings
{
    public LoginSettings Login { get; set; } = new();
    public ProtectionSettings Protection { get; set; } = new();
    public GmRadarSettings GmRadar { get; set; } = new();
    public PartyCommandSettings PartyCommand { get; set; } = new();
    public TargetSupportSettings TargetSupport { get; set; } = new();
    public SmartTargetSettings SmartTarget { get; set; } = new();
    public AttackSettings Attack { get; set; } = new();
    public PickupSettings Pickup { get; set; } = new();
    public AlertSettings Alerts { get; set; } = new();
    public RouteSettings Route { get; set; } = new();
    public ExtraSettings Extra { get; set; } = new();

    /// <summary>Arayüz dili (tr / en / ar). Uygulama geneli; karakter profillerine kopyalanmaz.</summary>
    public string Language { get; set; } = "tr";

    /// <summary>Arayüz teması (natanz, github, dracula, nord, onedark, tokyo, catppuccin, monokai, gruvbox, solarized, silkroad, light). Uygulama geneli.</summary>
    public string Theme { get; set; } = "natanz";

    /// <summary>
    /// Ayar şeması sürümü. Eski dosyalarda yoktur (0); <see cref="Load"/> tek seferlik geçişleri uygular.
    /// 1: "İsteğe bağlı port izleme" varsayılanı kapalıya alındı.
    /// </summary>
    public int SettingsVersion { get; set; }

    public const int CurrentSettingsVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly object IoLock = new();

    public static BotSettings Load(string path)
    {
        if (!File.Exists(path))
        {
            var fresh = new BotSettings { SettingsVersion = CurrentSettingsVersion };
            fresh.Pickup.EnsureMigrated();
            return fresh;
        }
        var loaded = JsonSerializer.Deserialize<BotSettings>(File.ReadAllText(path), JsonOptions) ?? new BotSettings();
        loaded.Login.LogPackets = false;
        loaded.PartyCommand.EnsureMigrated();
        loaded.Pickup.EnsureMigrated();
        loaded.MigrateSchema();
        return loaded;
    }

    private void MigrateSchema()
    {
        if (SettingsVersion < 1)
            Login.MonitorClientPorts = false;
        SettingsVersion = CurrentSettingsVersion;
    }

    public void Save(string path)
    {
        string fullPath = Path.GetFullPath(path);
        string? dir = Path.GetDirectoryName(fullPath);
        string json = JsonSerializer.Serialize(this, JsonOptions);
        lock (IoLock)
        {
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(fullPath, json);
        }
    }

    public static string? GetProfilePath(string? characterName, string mainSettingsPath)
    {
        if (string.IsNullOrWhiteSpace(characterName))
            return null;

        var invalid = Path.GetInvalidFileNameChars();
        var clean = new char[characterName.Trim().Length];
        string trimmed = characterName.Trim();
        for (int i = 0; i < trimmed.Length; i++)
            clean[i] = Array.IndexOf(invalid, trimmed[i]) >= 0 ? '_' : trimmed[i];

        string baseDir = Path.GetDirectoryName(Path.GetFullPath(mainSettingsPath)) ?? AppContext.BaseDirectory;
        return Path.Combine(baseDir, "profiles", $"{new string(clean)}.json");
    }

    /// <summary>Hem ana settings.json dosyasına hem aktif karakter profiline yazar.</summary>
    public string? SaveAll(string mainSettingsPath, string? characterName)
    {
        Save(mainSettingsPath);
        string? profilePath = GetProfilePath(characterName, mainSettingsPath);
        if (profilePath != null)
            Save(profilePath);
        return profilePath;
    }

    /// <summary>
    /// Karakter profilini yükler (varsa ayarları yerinde uygular, true döner; yoksa mevcut ayarlarla oluşturur, false döner).
    /// </summary>
    public bool LoadOrCreateCharacterProfile(string mainSettingsPath, string characterName, out string profilePath)
    {
        profilePath = GetProfilePath(characterName, mainSettingsPath)
            ?? throw new ArgumentException("Geçersiz karakter adı.", nameof(characterName));

        if (File.Exists(profilePath))
        {
            var loaded = Load(profilePath);
            CopyCharacterSettingsFrom(loaded);
            return true;
        }

        Save(profilePath);
        return false;
    }

    /// <summary>
    /// Mevcut Protection/PartyCommand/TargetSupport nesne referanslarını bozmadan profil değerlerini kopyalar.
    /// </summary>
    public void CopyCharacterSettingsFrom(BotSettings source)
    {
        SettingsCopier.CopyInto(source.Protection, Protection);
        SettingsCopier.CopyInto(source.GmRadar, GmRadar);
        SettingsCopier.CopyInto(source.PartyCommand, PartyCommand);
        PartyCommand.EnsureMigrated();
        SettingsCopier.CopyInto(source.TargetSupport, TargetSupport);
        SettingsCopier.CopyInto(source.SmartTarget, SmartTarget);
        SettingsCopier.CopyInto(source.Attack, Attack);
        SettingsCopier.CopyInto(source.Pickup, Pickup);
        Pickup.EnsureMigrated();
        SettingsCopier.CopyInto(source.Alerts, Alerts);
        SettingsCopier.CopyInto(source.Extra, Extra);
        SettingsCopier.CopyInto(source.Route, Route);
    }
}
