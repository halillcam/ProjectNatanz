using System.Diagnostics;
using ProjectNatanz.App.Ui;
using ProjectNatanz.Core.Platform;
using ProjectNatanz.Core.Update;

namespace ProjectNatanz.App;

/// <summary>Otomatik güncelleme: açılışta ve açıkken GitHub'dan kontrol eder, onaylanırsa güncelleyiciyi çalıştırır.</summary>
public sealed partial class MainForm
{
#if NO_TARGET_SUPPORT
    private const string Edition = "NoTS";
#else
    private const string Edition = "Full";
#endif
    private const int FirstUpdateCheckMs = 200;
    private const int UpdateCheckIntervalMs = 3 * 60 * 60 * 1000;

    private readonly System.Windows.Forms.Timer _updateTimer = new() { Interval = FirstUpdateCheckMs };
    private bool _updateBusy;
    private Version? _declinedUpdate;

    private static Version CurrentVersion => typeof(MainForm).Assembly.GetName().Version ?? new Version(0, 0, 0);

    private void StartUpdateChecks()
    {
        _updateTimer.Tick += async (_, _) =>
        {
            _updateTimer.Interval = UpdateCheckIntervalMs;
            await CheckForUpdateAsync();
        };
        _updateTimer.Start();
    }

    private async Task CheckForUpdateAsync()
    {
        // Tepsiye gizliyken pencere açılmaz; bir sonraki kontrolde sorulur.
        if (_updateBusy || _isBotHidden) return;
        _updateBusy = true;
        try
        {
            UpdateInfo? info;
            try
            {
                info = await UpdateService.CheckAsync(CurrentVersion, Edition);
            }
            catch (Exception ex)
            {
                // İnternet yok / API sınırı: kullanıcıyı rahatsız etme, yalnızca kaydet.
                DiagnosticsLog.Error("Güncelleme kontrolü başarısız", ex);
                AppendLog(L.F("update.checkFailed", ex.Message));
                return;
            }
            if (info == null || info.Version == _declinedUpdate || IsDisposed || _isBotHidden) return;

            string header = L.F("update.header", info.Version.ToString(3), CurrentVersion.ToString(3));
            if (!NDialog.ConfirmUpdate(this, L.T("update.title"), header, ShortNotes(info.Notes), L.T("update.footer"), L.T("update.yes"), L.T("update.later")))
            {
                _declinedUpdate = info.Version;
                return;
            }
            await InstallUpdateAsync(info);
        }
        finally
        {
            _updateBusy = false;
        }
    }

    private async Task InstallUpdateAsync(UpdateInfo info)
    {
        try
        {
            AppendLog(L.F("update.downloading", info.AssetName));
            string updater = await UpdateService.DownloadAsync(info);
            AppendLog(L.T("update.starting"));
            SaveSettings(manual: false);

            var psi = new ProcessStartInfo(updater) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(updater)! };
            psi.ArgumentList.Add("--dir");
            psi.ArgumentList.Add(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
            psi.ArgumentList.Add("--wait-pid");
            psi.ArgumentList.Add(Environment.ProcessId.ToString());
            using (Process.Start(psi)) { }
            // Güncelleyici bu sürecin kapanmasını bekler, dosyayı değiştirir ve botu yeniden açar.
            Close();
        }
        catch (Exception ex)
        {
            DiagnosticsLog.Error("Güncelleme başarısız", ex);
            AppendLog(L.F("update.failed", ex.Message));
            NDialog.Info(this, L.T("update.title"), L.F("update.failed", ex.Message), L.T("dlg.ok"));
        }
    }

    /// <summary>Sürüm notlarından arayüz diline uygun bölümü alır, markdown işaretlerini temizler ve kısaltır.</summary>
    private static string ShortNotes(string notes)
    {
        const int maxLines = 16, maxLineLength = 160;
        var lines = notes.Replace("\r", "").Split('\n').ToList();
        int start = lines.FindIndex(l => l.StartsWith("## ") && l.Contains(L.Language == "tr" ? "Türkçe" : "English"));
        if (start >= 0)
        {
            int end = lines.FindIndex(start + 1, l => l.StartsWith("## "));
            lines = lines.GetRange(start + 1, (end < 0 ? lines.Count : end) - start - 1);
        }
        var clean = lines
            .Select(l => l.Replace("**", "").Replace("`", "").TrimStart('#').Trim())
            .Where(l => l.Length > 0)
            .Select(l => l.StartsWith("- ") ? "• " + l[2..] : l)
            .Select(l => l.Length > maxLineLength ? l[..maxLineLength] + "…" : l)
            .ToList();
        if (clean.Count > maxLines)
            clean = clean.Take(maxLines).Append("…").ToList();
        return string.Join("\n", clean);
    }
}
