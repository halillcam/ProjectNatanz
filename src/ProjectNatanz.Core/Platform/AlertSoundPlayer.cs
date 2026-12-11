using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;

namespace ProjectNatanz.Core.Platform;

/// <summary>
/// Windows yerleşik <c>winmm.dll</c> MCI arabirimi üzerinden <c>.wav</c> ve <c>.mp3</c>
/// ses dosyalarını %0-%100 ses seviyesiyle çalar. Harici kütüphane gerektirmez.
/// <para>
/// MCI cihaz/alias'ı onu açan thread'e bağlıdır: "Test Et" (UI thread'i) ile gerçek uyarılar
/// (ağ thread'leri) farklı thread'lerden çağırınca alias kapatılamayıp yeni dosya açılamıyordu.
/// Bu yüzden tüm MCI komutları tek, özel bir thread'de sırayla çalıştırılır; dosya yolu ve
/// ses seviyesi her çağrıda ayarlardan canlı okunur.
/// </para>
/// </summary>
public sealed class AlertSoundPlayer : IDisposable
{
    private const string Alias = "projectnatanz_alert";
    private const uint BeepExclamation = 0x00000030;

    private readonly BlockingCollection<Action> _queue = new();
    private readonly Func<string, int> _mci;
    private readonly Action _beep;
    private readonly Thread _worker;
    private bool _disposed;

    /// <summary>Genel ses seviyesi (Master Volume, %0-%100). Tüm uyarı seviyeleriyle çarpılır.</summary>
    public Func<int>? MasterVolume { get; set; }

    public AlertSoundPlayer() : this(SendMci, () => MessageBeep(BeepExclamation)) { }

    /// <summary>Test için: MCI komut gönderici ve bip yerine sahte uygulamalar verilebilir.</summary>
    public AlertSoundPlayer(Func<string, int> mciSend, Action beep)
    {
        _mci = mciSend;
        _beep = beep;
        _worker = new Thread(RunWorker) { IsBackground = true, Name = "AlertSound" };
        if (OperatingSystem.IsWindows()) _worker.SetApartmentState(ApartmentState.STA);
        _worker.Start();
    }

    /// <summary>
    /// Kullanıcının dosyasını çalar; seçilmemişse veya bulunamıyorsa uyarının gömülü varsayılanını,
    /// o da yoksa Windows bip sesini.
    /// </summary>
    public void Play(string? filePath, int volumePercent, AlertSound sound)
    {
        int master = Math.Clamp(MasterVolume?.Invoke() ?? 100, 0, 100);
        int vol = Math.Clamp(volumePercent, 0, 100) * master / 100;
        if (vol == 0) return;
        Enqueue(() => PlayOnWorker(
            !string.IsNullOrWhiteSpace(filePath) && File.Exists(filePath) ? filePath : DefaultSounds.GetPath(sound), vol));
    }

    public void Stop() => Enqueue(() => _mci($"close {Alias}"));

    /// <summary>Kuyruktaki tüm komutlar çalışana kadar bekler (test ve kapanış için).</summary>
    public bool Flush(int timeoutMs = 2000)
    {
        using var done = new ManualResetEventSlim();
        if (!Enqueue(done.Set)) return false;
        return done.Wait(timeoutMs);
    }

    public void Dispose()
    {
        if (_disposed) return;
        Enqueue(() => _mci($"close {Alias}"));
        _disposed = true;
        _queue.CompleteAdding();
        _worker.Join(1000);
    }

    private bool Enqueue(Action action)
    {
        if (_disposed) return false;
        try { _queue.Add(action); return true; }
        catch (InvalidOperationException) { return false; }
    }

    private void RunWorker()
    {
        foreach (var action in _queue.GetConsumingEnumerable())
        {
            try { action(); }
            catch { }
        }
    }

    private void PlayOnWorker(string? filePath, int vol)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            _beep();
            return;
        }

        _mci($"close {Alias}");
        string safePath = Path.GetFullPath(filePath).Replace("\"", "");
        int openErr = _mci($"open \"{safePath}\" type mpegvideo alias {Alias}");
        if (openErr != 0)
            openErr = _mci($"open \"{safePath}\" alias {Alias}");
        if (openErr != 0)
        {
            _beep();
            return;
        }

        // MCI mpegvideo ses seviyesi 0..1000 aralığındadır.
        _mci($"setaudio {Alias} volume to {vol * 10}");
        _mci($"play {Alias} from 0");
    }

    private static int SendMci(string command) =>
        mciSendStringW(command, null, 0, IntPtr.Zero);

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern int mciSendStringW(string lpszCommand, StringBuilder? lpszReturnString, int cchReturn, IntPtr hwndCallback);

    [DllImport("user32.dll")]
    private static extern bool MessageBeep(uint uType);
}
