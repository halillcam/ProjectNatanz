using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace ProjectNatanz.Core.Update;

/// <summary>GitHub'daki yeni sürüm: etiket, notlar ve bu sürüme (Full / NoTS) uygun güncelleme zip'i.</summary>
public sealed record UpdateInfo(Version Version, string Tag, string Notes, string AssetName, string DownloadUrl, string Sha256);

/// <summary>
/// Sunucusuz otomatik güncelleme: GitHub Releases'ten son sürümü okur, güncelleme zip'ini indirir,
/// API'nin verdiği SHA-256 özetiyle doğrular ve içindeki güncelleyiciyi yeni bir geçici klasöre çıkarır.
/// Kullanıcı ayarlarına dokunmaz; kopyalama işini güncelleyici (ProjectNatanz_Update.exe) yapar.
/// </summary>
public static class UpdateService
{
    public const string LatestReleaseUrl = "https://api.github.com/repos/halillcam/ProjectNatanz/releases/latest";
    public const string UpdaterExe = "ProjectNatanz_Update.exe";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ProjectNatanz-Updater", "1.0"));
        return client;
    }

    /// <summary>Yeni sürüm varsa bilgisi, yoksa null. Ağ / API hataları istisna olarak yükselir.</summary>
    public static async Task<UpdateInfo?> CheckAsync(Version current, string edition, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseUrl);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        using var response = await Http.SendAsync(request, timeout.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
        return ParseRelease(json, current, edition);
    }

    /// <summary>"v2.2.6" -> 2.2.6. Tanınmayan biçimde null.</summary>
    public static Version? ParseTag(string? tag) =>
        Version.TryParse(tag?.Trim().TrimStart('v', 'V'), out var v) && v.Build >= 0 ? new Version(v.Major, v.Minor, v.Build) : null;

    public static string AssetNameFor(string edition, Version v) => $"ProjectNatanz_{edition}_Update_v{v.ToString(3)}.zip";

    /// <summary>
    /// API yanıtını ayrıştırır. Sürüm yeni değilse null. Uygun zip veya SHA-256 özeti yoksa
    /// <see cref="InvalidDataException"/> (doğrulanamayan dosya asla çalıştırılmaz).
    /// </summary>
    public static UpdateInfo? ParseRelease(string json, Version current, string edition)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        string tag = root.GetProperty("tag_name").GetString() ?? "";
        var version = ParseTag(tag);
        if (version == null || version <= new Version(current.Major, current.Minor, Math.Max(0, current.Build)))
            return null;

        string notes = root.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "";
        string wanted = AssetNameFor(edition, version);
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (!string.Equals(asset.GetProperty("name").GetString(), wanted, StringComparison.OrdinalIgnoreCase))
                continue;
            string url = asset.GetProperty("browser_download_url").GetString() ?? "";
            string digest = asset.TryGetProperty("digest", out var d) ? d.GetString() ?? "" : "";
            if (!url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"{wanted}: beklenmeyen indirme adresi.");
            if (!digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) || digest.Length != 7 + 64)
                throw new InvalidDataException($"{wanted}: SHA-256 özeti yok, güncelleme uygulanmadı.");
            return new UpdateInfo(version, tag, notes, wanted, url, digest[7..]);
        }
        throw new InvalidDataException($"{tag} sürümünde {wanted} dosyası yok.");
    }

    /// <summary>Zip'i yeni bir geçici klasöre indirir, doğrular ve güncelleyici exe'nin yolunu döner.</summary>
    public static async Task<string> DownloadAsync(UpdateInfo info, CancellationToken ct = default)
    {
        string dir = Path.Combine(Path.GetTempPath(), "ProjectNatanz_update_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string zip = Path.Combine(dir, info.AssetName);
        using (var response = await Http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
        {
            response.EnsureSuccessStatusCode();
            await using var file = File.Create(zip);
            await response.Content.CopyToAsync(file, ct).ConfigureAwait(false);
        }
        return VerifyAndExtract(zip, info.Sha256, Path.Combine(dir, "files"));
    }

    /// <summary>Özet tutmazsa istisna; tutarsa zip içinden yalnızca güncelleyici çıkarılır.</summary>
    public static string VerifyAndExtract(string zipPath, string sha256, string targetDir)
    {
        using (var stream = File.OpenRead(zipPath))
        {
            string actual = Convert.ToHexString(SHA256.HashData(stream));
            if (!actual.Equals(sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("İndirilen dosyanın SHA-256 özeti uyuşmuyor, güncelleme uygulanmadı.");
        }
        Directory.CreateDirectory(targetDir);
        using var archive = ZipFile.OpenRead(zipPath);
        var entry = archive.GetEntry(UpdaterExe)
            ?? throw new InvalidDataException($"Zip içinde {UpdaterExe} yok.");
        string exe = Path.Combine(targetDir, UpdaterExe);
        entry.ExtractToFile(exe, overwrite: false);
        return exe;
    }
}
