using System.Text.Json.Serialization;

namespace ProjectNatanz.Core.Config;

/// <summary>Oto giriş. Hesaba aittir: karakter profillerinden geri yüklenmez.</summary>
public sealed class AutoLoginSettings
{
    public bool Enabled { get; set; }
    public string AccountId { get; set; } = "";
    /// <summary>DPAPI ile şifrelenmiş (<see cref="Platform.SecretProtector"/>). Düz metin hiçbir yere yazılmaz.</summary>
    public string PasswordProtected { get; set; } = "";
    public string CharacterName { get; set; } = "";
    /// <summary>Kopmadan önce bot çalışıyorsa oyuna girince yeniden başlat.</summary>
    public bool ResumeBot { get; set; } = true;
    /// <summary>Oto girişle karakter oyuna girince client penceresini gizle.</summary>
    public bool HideClientAfterLogin { get; set; }
    public int MaxAttempts { get; set; } = 3;
    public int RetryDelaySeconds { get; set; } = 30;
    /// <summary>Sunucu şifreyi reddetti: yeni şifre girilene kadar hiçbir giriş denenmez.</summary>
    public bool PasswordRejected { get; set; }
    /// <summary>Elle girişte client'ın paketinden öğrenilen locale baytı (-1 = henüz görülmedi).</summary>
    public int Locale { get; set; } = -1;
    /// <summary>Elle girişte seçilen sunucu (shard) kimliği (-1 = listedeki ilk sunucu).</summary>
    public int ShardId { get; set; } = -1;
    /// <summary>Elle girişte kaydedilen ek doğrulama (PIN) paketleri, DPAPI ile şifreli.</summary>
    public string PinPacketsProtected { get; set; } = "";

    [JsonIgnore]
    public bool IsComplete =>
        !string.IsNullOrWhiteSpace(AccountId) && PasswordProtected.Length > 0 && !string.IsNullOrWhiteSpace(CharacterName);
}
