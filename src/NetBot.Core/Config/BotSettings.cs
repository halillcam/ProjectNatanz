using System.Text.Json;

namespace NetBot.Core.Config;

/// <summary>Tüm bot ayarları. settings.json dosyasına kaydedilir.</summary>
public sealed class BotSettings
{
    public LoginSettings Login { get; set; } = new();
    public ProtectionSettings Protection { get; set; } = new();
    public GmRadarSettings GmRadar { get; set; } = new();
    public PartyCommandSettings PartyCommand { get; set; } = new();
    public TargetSupportSettings TargetSupport { get; set; } = new();

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly object IoLock = new();

    public static BotSettings Load(string path)
    {
        if (!File.Exists(path))
            return new BotSettings();
        var loaded = JsonSerializer.Deserialize<BotSettings>(File.ReadAllText(path), JsonOptions) ?? new BotSettings();
        loaded.Login.LogPackets = false;
        loaded.PartyCommand.EnsureMigrated();
        return loaded;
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
        var sp = source.Protection;
        Protection.UseHpPotion = sp.UseHpPotion;
        Protection.HpPotionPercent = sp.HpPotionPercent;
        Protection.UseMpPotion = sp.UseMpPotion;
        Protection.MpPotionPercent = sp.MpPotionPercent;
        Protection.UseVigorPotion = sp.UseVigorPotion;
        Protection.VigorHpPercent = sp.VigorHpPercent;
        Protection.VigorMpPercent = sp.VigorMpPercent;
        Protection.UseUniversalPill = sp.UseUniversalPill;
        Protection.UsePurificationPill = sp.UsePurificationPill;
        Protection.PotionCooldownMs = sp.PotionCooldownMs;
        Protection.UseDelayMs = sp.UseDelayMs;
        Protection.UseDelayJitterMs = sp.UseDelayJitterMs;
        Protection.AlertOnPlayerAttack = sp.AlertOnPlayerAttack;
        Protection.PlayerAttackSoundPath = sp.PlayerAttackSoundPath;
        Protection.AlertVolumePercent = sp.AlertVolumePercent;

        var sg = source.GmRadar;
        GmRadar.Enabled = sg.Enabled;
        GmRadar.StopTargetSupportOnGm = sg.StopTargetSupportOnGm;
        GmRadar.AlarmSoundPath = sg.AlarmSoundPath;
        GmRadar.AlarmVolumePercent = sg.AlarmVolumePercent;
        GmRadar.WatchList = new List<string>(sg.WatchList);
        GmRadar.WhitelistCsv = sg.WhitelistCsv;

        var sc = source.PartyCommand;
        PartyCommand.Enabled = sc.Enabled;
        PartyCommand.CommanderName = sc.CommanderName;
        PartyCommand.Commanders = new List<string>(sc.Commanders);
        PartyCommand.MaxRange = sc.MaxRange;
        PartyCommand.AllowTrace = sc.AllowTrace;
        PartyCommand.AllowMove = sc.AllowMove;
        PartyCommand.AllowStop = sc.AllowStop;
        PartyCommand.AllowSit = sc.AllowSit;
        PartyCommand.AllowReturn = sc.AllowReturn;
        PartyCommand.AutoResEnabled = sc.AutoResEnabled;
        PartyCommand.SelectedResSkillId = sc.SelectedResSkillId;
        PartyCommand.ResRangeMeters = sc.ResRangeMeters;
        PartyCommand.EnsureMigrated();

        var st = source.TargetSupport;
        TargetSupport.Enabled = st.Enabled;
        TargetSupport.PrimaryMaster = st.PrimaryMaster;
        TargetSupport.BackupMaster = st.BackupMaster;
        TargetSupport.MaxRange = st.MaxRange;
        TargetSupport.MaxRangeMeters = st.MaxRangeMeters;
        TargetSupport.MinDelayMs = st.MinDelayMs;
        TargetSupport.MaxDelayMs = st.MaxDelayMs;
        TargetSupport.SwitchCooldownMs = st.SwitchCooldownMs;
        TargetSupport.PlayersOnly = st.PlayersOnly;
        TargetSupport.ReturnToPrimaryWhenAlive = st.ReturnToPrimaryWhenAlive;
        TargetSupport.Hotkey = st.Hotkey;
        TargetSupport.HotkeyMode = st.HotkeyMode;
    }
}

public sealed class LoginSettings
{
    /// <summary>sro_client.exe dosyasının tam yolu.</summary>
    public string ClientPath { get; set; } = "";
    /// <summary>sro_client.exe argümanları. vSRO 1.188 için "0 /22 0 0" (22 = locale).</summary>
    public string ClientArguments { get; set; } = "0 /22 0 0";
    /// <summary>Gerçek gateway sunucusunun adresi (IP veya host).</summary>
    public string GatewayHost { get; set; } = "";
    /// <summary>Gerçek gateway portu.</summary>
    public int GatewayPort { get; set; } = 7001;
    /// <summary>Paketleri logs klasörüne kaydet (varsayılan kapalı — disk logu yazılmaz).</summary>
    public bool LogPackets { get; set; } = false;
    /// <summary>Bot'un client için dinleyeceği yerel gateway portu.</summary>
    public int LocalGatewayPort { get; set; } = 7001;
    /// <summary>Bot'un client için dinleyeceği yerel agent portu.</summary>
    public int LocalAgentPort { get; set; } = 16001;
    /// <summary>Windows netsh interface portproxy yönlendirmesi açılsın mı.</summary>
    public bool UsePortProxy { get; set; } = false;
    /// <summary>netsh portproxy dinleme IPv4 adresi (ör. 127.0.0.1 veya loopback alias IP).</summary>
    public string PortProxyListenAddress { get; set; } = "127.0.0.1";
    /// <summary>Client'ın bağlandığı sunucu alan adı (hosts yönlendirmesi için).</summary>
    public string GatewayDomain { get; set; } = "";
    /// <summary>Başlatırken Windows hosts dosyasına geçici 127.0.0.1 kaydı eklensin mi.</summary>
    public bool UseHostsRedirect { get; set; } = true;
    /// <summary>Client'ın bağlandığı hedef portları pktmon SYN + GetExtendedTcpTable ile logla.</summary>
    public bool MonitorClientPorts { get; set; } = true;
}

public sealed class ProtectionSettings
{
    public bool UseHpPotion { get; set; } = true;
    public int HpPotionPercent { get; set; } = 70;
    public bool UseMpPotion { get; set; } = true;
    public int MpPotionPercent { get; set; } = 50;
    public bool UseVigorPotion { get; set; } = true;
    public int VigorHpPercent { get; set; } = 40;
    public int VigorMpPercent { get; set; } = 30;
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

public sealed class PartyCommandSettings
{
    public bool Enabled { get; set; }
    /// <summary>Eski tekli komutan alanı (geriye dönük uyumluluk için korunur).</summary>
    public string CommanderName { get; set; } = "";
    /// <summary>CMD yetkisi verilen tüm komutan adları (parti içi veya dışı).</summary>
    public List<string> Commanders { get; set; } = new();
    /// <summary>Komut sadece bu menzilde (oyun birimi) çalışır.</summary>
    public int MaxRange { get; set; } = 1000;
    public bool AllowTrace { get; set; } = true;
    public bool AllowMove { get; set; } = true;
    public bool AllowStop { get; set; } = true;
    public bool AllowSit { get; set; } = true;
    public bool AllowReturn { get; set; } = true;
    /// <summary>Bot aktifken ölen parti üyelerini otomatik canlandır.</summary>
    public bool AutoResEnabled { get; set; } = false;
    /// <summary>Kullanılacak Force/Cleric Res skili ID'si (0 = en yüksek açık Res).</summary>
    public uint SelectedResSkillId { get; set; } = 0;
    /// <summary>Otomatik Res menzili (metre).</summary>
    public int ResRangeMeters { get; set; } = 30;

    public void EnsureMigrated()
    {
        if (!string.IsNullOrWhiteSpace(CommanderName) &&
            !Commanders.Any(n => n.Equals(CommanderName.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            Commanders.Add(CommanderName.Trim());
        }
    }

    public bool IsCommander(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        EnsureMigrated();
        return Commanders.Any(c => c.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public bool AddCommander(string name)
    {
        string trimmed = name.Trim();
        if (string.IsNullOrEmpty(trimmed)) return false;
        EnsureMigrated();
        if (Commanders.Any(c => c.Equals(trimmed, StringComparison.OrdinalIgnoreCase)))
            return false;
        Commanders.Add(trimmed);
        CommanderName = Commanders[0];
        return true;
    }

    public bool RemoveCommander(string name)
    {
        EnsureMigrated();
        int removed = Commanders.RemoveAll(c => c.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));
        CommanderName = Commanders.Count > 0 ? Commanders[0] : "";
        return removed > 0;
    }
}

public sealed class TargetSupportSettings
{
    public bool Enabled { get; set; }
    public string PrimaryMaster { get; set; } = "";
    public string BackupMaster { get; set; } = "";
    /// <summary>Eski menzil alanı (geriye dönük uyumluluk).</summary>
    public int MaxRange { get; set; } = 500;
    /// <summary>Maksimum hedef menzili (metre, varsayılan 30m).</summary>
    public int MaxRangeMeters { get; set; } = 30;
    /// <summary>Hedef alma minimum gecikmesi (ms).</summary>
    public int MinDelayMs { get; set; } = 350;
    /// <summary>Hedef alma maksimum gecikmesi (ms).</summary>
    public int MaxDelayMs { get; set; } = 850;
    /// <summary>Hedef değiştirme soğuma süresi (ms).</summary>
    public int SwitchCooldownMs { get; set; } = 1200;
    /// <summary>İşaretliyse yalnızca oyuncu hedefleri kilitlenir, mob hedefleri yoksayılır.</summary>
    public bool PlayersOnly { get; set; } = false;
    /// <summary>1. Target Master canlanıp alana döndüğünde otomatik geri geçilsin mi.</summary>
    public bool ReturnToPrimaryWhenAlive { get; set; } = true;
    /// <summary>Target Support kısayol tuşu/kombinasyonu (ör. F1, Alt+Q, XButton1). Boşsa sürekli aktif.</summary>
    public string Hotkey { get; set; } = "";
    /// <summary>Kısayol çalışma modu: "Hold" (Basılı Tut), "Toggle" (Aç-Kapa), "Press" (Tek Basış).</summary>
    public string HotkeyMode { get; set; } = "Hold";
}

public sealed class GmRadarSettings
{
    /// <summary>GM / GA / Event erken uyarı radarı aktif mi.</summary>
    public bool Enabled { get; set; } = true;
    /// <summary>GM/Yetkili alana girdiğinde aktif Target Support modülünü otomatik durdur.</summary>
    public bool StopTargetSupportOnGm { get; set; } = true;
    /// <summary>GM/Yetkili tespiti için özel alarm ses dosyası (.wav / .mp3).</summary>
    public string AlarmSoundPath { get; set; } = "";
    /// <summary>GM/Yetkili alarm ses seviyesi (%0 - %100).</summary>
    public int AlarmVolumePercent { get; set; } = 100;
    /// <summary>Kullanıcının elle eklediği GM/Yetkili izleme listesi.</summary>
    public List<string> WatchList { get; set; } = new();
    /// <summary>GM/Yetkili alarmında yoksayılacak zararsız isimler (virgülle ayrılmış).</summary>
    public string WhitelistCsv { get; set; } = "Apo_EventBot";

    public bool IsWhitelisted(string? characterName)
    {
        if (string.IsNullOrWhiteSpace(characterName) || string.IsNullOrWhiteSpace(WhitelistCsv))
            return false;

        string target = characterName.Trim();
        foreach (var raw in WhitelistCsv.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string entry = raw.Trim();
            if (entry.Length > 0 && target.Equals(entry, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public bool AddWatchName(string name)
    {
        string trimmed = name.Trim();
        if (string.IsNullOrEmpty(trimmed)) return false;
        if (WatchList.Any(w => w.Equals(trimmed, StringComparison.OrdinalIgnoreCase)))
            return false;
        WatchList.Add(trimmed);
        return true;
    }

    public bool RemoveWatchName(string name)
    {
        string trimmed = name.Trim();
        return WatchList.RemoveAll(w => w.Equals(trimmed, StringComparison.OrdinalIgnoreCase)) > 0;
    }

    public bool MatchesWatchList(string? characterName)
    {
        if (string.IsNullOrWhiteSpace(characterName)) return false;
        string trimmed = characterName.Trim();
        return WatchList.Any(w =>
            !string.IsNullOrWhiteSpace(w) &&
            (trimmed.Equals(w.Trim(), StringComparison.OrdinalIgnoreCase) ||
             trimmed.Contains(w.Trim(), StringComparison.OrdinalIgnoreCase)));
    }
}
