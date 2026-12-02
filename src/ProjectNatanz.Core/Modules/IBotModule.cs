namespace ProjectNatanz.Core.Modules;

/// <summary>
/// Bot modülü sözleşmesi.
/// <see cref="AlwaysActiveWhenConnected"/> değeri true olan modüller (Koruma, Party CMD)
/// Botu Durdur'a basılsa bile oyun bağlantısı devam ettiği sürece çalışmayı sürdürür.
/// false olan modüller (Saldırı, Target Support, Kervan, Kasılma) Botu Başlat / Botu Durdur ile yönetilir.
/// </summary>
public interface IBotModule : IDisposable
{
    string Name { get; }
    bool AlwaysActiveWhenConnected { get; }
    void Start();
    void Stop();
}
