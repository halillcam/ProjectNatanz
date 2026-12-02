namespace ProjectNatanz.Core.Config;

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
        // Yalnızca tam isim eşleşmesi (kelime içi harf eşleşmesi yanlış alarm üretir).
        return WatchList.Any(w =>
            !string.IsNullOrWhiteSpace(w) &&
            trimmed.Equals(w.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
