using System.Runtime.InteropServices;
using System.Text;

namespace ProjectNatanz.Core.Platform;

/// <summary>
/// Windows yerleşik <c>winmm.dll</c> MCI arabirimi üzerinden <c>.wav</c> ve <c>.mp3</c>
/// ses dosyalarını %0-%100 ses seviyesiyle çalar. Harici kütüphane gerektirmez.
/// </summary>
public sealed class AlertSoundPlayer : IDisposable
{
    private const string Alias = "projectnatanz_alert";
    private readonly object _lock = new();
    private bool _disposed;

    /// <summary>Genel ses seviyesi (Master Volume, %0-%100). Tüm uyarı seviyeleriyle çarpılır.</summary>
    public Func<int>? MasterVolume { get; set; }

    public void Play(string? filePath, int volumePercent)
    {
        int master = Math.Clamp(MasterVolume?.Invoke() ?? 100, 0, 100);
        int vol = Math.Clamp(volumePercent, 0, 100) * master / 100;
        if (vol == 0) return;

        lock (_lock)
        {
            if (_disposed) return;

            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                MessageBeep(0x00000030); // MB_ICONEXCLAMATION
                return;
            }

            try
            {
                SendMci($"close {Alias}");
                string safePath = Path.GetFullPath(filePath).Replace("\"", "");
                int openErr = SendMci($"open \"{safePath}\" type mpegvideo alias {Alias}");
                if (openErr != 0)
                    openErr = SendMci($"open \"{safePath}\" alias {Alias}");
                if (openErr != 0)
                {
                    MessageBeep(0x00000030);
                    return;
                }

                // MCI mpegvideo ses seviyesi 0..1000 aralığındadır.
                SendMci($"setaudio {Alias} volume to {vol * 10}");
                SendMci($"play {Alias} from 0");
            }
            catch
            {
                MessageBeep(0x00000030);
            }
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            try { SendMci($"close {Alias}"); }
            catch { }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            try { SendMci($"close {Alias}"); }
            catch { }
        }
    }

    private static int SendMci(string command) =>
        mciSendStringW(command, null, 0, IntPtr.Zero);

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern int mciSendStringW(string lpszCommand, StringBuilder? lpszReturnString, int cchReturn, IntPtr hwndCallback);

    [DllImport("user32.dll")]
    private static extern bool MessageBeep(uint uType);
}
