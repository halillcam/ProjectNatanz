namespace NetBot.Core.Game;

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

/// <summary>
/// Tüm otomasyon ve koruma modüllerinin yaşam döngüsünü yöneten merkez motor.
/// </summary>
public sealed class BotEngine : IDisposable
{
    private readonly List<IBotModule> _modules = new();
    private readonly object _lock = new();

    public bool IsConnected { get; private set; }
    public bool IsRunning { get; private set; }

    public event Action<bool>? RunningChanged;
    public event Action<string>? Log;

    public void RegisterModule(IBotModule module)
    {
        lock (_lock)
            _modules.Add(module);
    }

    public void OnAgentConnected()
    {
        lock (_lock)
        {
            IsConnected = true;
            foreach (var m in _modules)
            {
                if (m.AlwaysActiveWhenConnected || IsRunning)
                    m.Start();
            }
        }
    }

    public void OnAgentDisconnected()
    {
        bool wasRunning;
        lock (_lock)
        {
            IsConnected = false;
            wasRunning = IsRunning;
            IsRunning = false;
            foreach (var m in _modules)
                m.Stop();
        }
        if (wasRunning)
            RunningChanged?.Invoke(false);
    }

    /// <summary>Otomasyon modüllerini (Saldırı, Target Support, Kervan, Kasılma vb.) başlatır.</summary>
    public void StartAutomation()
    {
        lock (_lock)
        {
            if (IsRunning) return;
            IsRunning = true;

            if (IsConnected)
            {
                foreach (var m in _modules)
                    m.Start();
            }
        }

        Log?.Invoke(IsConnected
            ? "Bot başlatıldı (otomasyon modülleri aktif)."
            : "Bot başlatıldı (oyuna bağlanınca otomasyon devreye girecek).");
        RunningChanged?.Invoke(true);
    }

    /// <summary>
    /// Aktif otomasyon döngülerini durdurur; oyun bağlantısını kesmez,
    /// Koruma (Otomatik Pot/Pill) ve Party CMD dinleyicisini aktif bırakır.
    /// </summary>
    public void StopAutomation()
    {
        lock (_lock)
        {
            if (!IsRunning) return;
            IsRunning = false;

            foreach (var m in _modules)
            {
                if (!m.AlwaysActiveWhenConnected)
                    m.Stop();
            }
        }

        Log?.Invoke("Bot durduruldu (oyun bağlantısı, Koruma ve Party CMD aktif kalmaya devam ediyor).");
        RunningChanged?.Invoke(false);
    }

    public void Dispose()
    {
        lock (_lock)
        {
            foreach (var m in _modules)
                m.Dispose();
            _modules.Clear();
        }
    }
}
