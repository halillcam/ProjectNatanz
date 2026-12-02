namespace ProjectNatanz.Core.Config;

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
    /// <summary>
    /// Bu botun reslemekten sorumlu olduğu parti üyeleri (karakter adı). Boş = tüm parti üyeleri.
    /// Partide olmayan adlar da korunur (yeniden giriş / parti yenileme sonrası atama kaybolmaz).
    /// </summary>
    public List<string> ResTargets { get; set; } = new();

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
