using System.Diagnostics;

namespace ProjectNatanz.Core.Launch;

/// <summary>
/// sro_client.exe dosyasını standart Silkroad başlatma argümanlarıyla (locale dahil) temiz başlatır.
/// Bellek yaması veya API hook kullanmaz.
/// </summary>
public static class ClientLauncher
{
    public const string DefaultArguments = "0 /22 0 0";

    private static readonly List<Mutex> LauncherMutexes = new();

    /// <summary>Client'ı başlatır ve process id döner.</summary>
    /// <param name="clientPath">sro_client.exe tam yolu.</param>
    /// <param name="arguments">Client argümanları. Boşsa vSRO varsayılanı ("0 /22 0 0") kullanılır.</param>
    public static int Launch(string clientPath, string? arguments, Action<string>? log = null)
    {
        if (!File.Exists(clientPath))
            throw new FileNotFoundException("Client exe bulunamadı.", clientPath);

        EnsureLauncherMutexes();

        string args = string.IsNullOrWhiteSpace(arguments) ? DefaultArguments : arguments.Trim();
        var psi = new ProcessStartInfo
        {
            FileName = clientPath,
            Arguments = args,
            WorkingDirectory = Path.GetDirectoryName(clientPath) ?? "",
            UseShellExecute = false,
        };

        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException($"{Path.GetFileName(clientPath)} başlatılamadı.");

        log?.Invoke($"Client başlatıldı: \"{clientPath}\" {args} (pid {process.Id})");
        return process.Id;
    }

    /// <summary>
    /// vSRO client'ı launcher (silkroad.exe) üzerinden açıldığını bu mutex'lerle kontrol eder.
    /// Bot açık kaldıkça mutex nesneleri canlı tutulur.
    /// </summary>
    private static void EnsureLauncherMutexes()
    {
        if (LauncherMutexes.Count > 0) return;
        foreach (var name in new[] { "Silkroad Online Launcher", "Ready" })
            LauncherMutexes.Add(new Mutex(false, name));
    }
}
