using System.Diagnostics;
using System.Reflection;

namespace ProjectNatanz.Installer;

/// <summary>Kurulum / güncelleme adımları (eski install.cmd / update.cmd mantığı).</summary>
internal static class Installer
{
#if MODE_UPDATE
    public static readonly bool IsUpdate = true;
    public const string Title = "Project Natanz Güncelleme";
#else
    public static readonly bool IsUpdate = false;
    public const string Title = "Project Natanz Kurulum";
#endif

    public static int Run(string? requestedDir = null, int waitPid = 0)
    {
        try
        {
            WaitForExit(waitPid);
            if (!CloseRunningApp()) return 1;
            // Güncelleme botun içinden başlatıldıysa çalışan kurulumun klasörü güncellenir.
            string dir = !IsUpdate ? InstallPaths.DefaultInstallDir
                : requestedDir != null && HasInstall(requestedDir) ? requestedDir
                : FindInstallDir();
            Directory.CreateDirectory(dir);

            if (!CopyProgram(dir)) return 1;
            if (IsUpdate) RemoveOldPrograms(dir);
            EnsureSettings(dir);
            WriteShortcuts(dir);
            Native.Info(Title, DoneMessage(dir));
            Launch(dir);
            return 0;
        }
        catch (Exception ex)
        {
            Native.Error(Title, $"İşlem tamamlanamadı:{Environment.NewLine}{ex.Message}");
            return 1;
        }
    }

    private static string DoneMessage(string dir)
    {
        string version = Assembly.GetExecutingAssembly().GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "";
        string nl = Environment.NewLine;
        return IsUpdate
            ? $"Project Natanz v{version} güncellemesi tamamlandı!{nl}{nl}Kurulum klasörü: {dir}{nl}Mevcut settings.json ve profiles/ ayarlarınız korundu."
            : $"Project Natanz v{version} kuruldu!{nl}Kurulum klasörü: {dir}{nl}Masaüstüne ve Başlat Menüsüne kısayol eklendi.";
    }

    /// <summary>Güncellemeyi başlatan botun kendiliğinden kapanmasını bekler (ayarlarını kaydeder).</summary>
    private static void WaitForExit(int pid)
    {
        if (pid <= 0) return;
        try
        {
            using var p = Process.GetProcessById(pid);
            p.WaitForExit(30_000);
        }
        catch (ArgumentException) { } // zaten kapanmış
    }

    /// <summary>Açık bot süreçlerini (yeni ve eski adlar) kapatır. Kapatılamazsa kullanıcıya bilgi verir.</summary>
    private static bool CloseRunningApp()
    {
        if (InstallPaths.IsSandbox) return true;
        var names = IsUpdate ? AppNames.ProcessNames : new[] { AppNames.ProcessNames[0] };
        foreach (string name in names)
        {
            foreach (var p in Process.GetProcessesByName(name))
            {
                if (!TryKill(p))
                {
                    Native.Error(Title, "Project Natanz açık ve kapatılamadı. Uygulamayı kapatıp tekrar deneyin.");
                    return false;
                }
            }
        }
        Thread.Sleep(1000);
        return true;
    }

    private static bool TryKill(Process p)
    {
        try
        {
            p.Kill(true);
            return p.WaitForExit(5000);
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            p.Dispose();
        }
    }

    /// <summary>Kısayollardan, sonra %LOCALAPPDATA% klasörlerinden mevcut kurulumu bulur; yoksa varsayılan klasör.</summary>
    private static string FindInstallDir()
    {
        var candidates = new List<string>();
        foreach (string folder in InstallPaths.ShortcutFolders)
        {
            foreach (string lnk in new[] { AppNames.ShortcutFile }.Concat(AppNames.OldShortcutFiles))
                AddShortcutDir(candidates, Path.Combine(folder, lnk));
        }
        candidates.AddRange(AppNames.Folders.Select(n => Path.Combine(InstallPaths.LocalAppData, n)));
        return candidates.FirstOrDefault(HasInstall) ?? InstallPaths.DefaultInstallDir;
    }

    private static void AddShortcutDir(List<string> candidates, string lnk)
    {
        if (!File.Exists(lnk) || Native.ReadShortcut(lnk) is not { } info) return;
        string dir = !string.IsNullOrEmpty(info.WorkDir) ? info.WorkDir
            : !string.IsNullOrEmpty(info.Target) ? Path.GetDirectoryName(info.Target) ?? "" : "";
        if (dir.Length > 0 && Directory.Exists(dir)) candidates.Add(dir);
    }

    private static bool HasInstall(string dir) =>
        File.Exists(Path.Combine(dir, "settings.json")) ||
        new[] { AppNames.Exe }.Concat(AppNames.OldExes).Any(e => File.Exists(Path.Combine(dir, e)));

    private static bool CopyProgram(string dir)
    {
        try
        {
            using var src = Resource("ProjectNatanz.exe") ?? throw new InvalidOperationException("Gömülü ProjectNatanz.exe bulunamadı.");
            string target = Path.Combine(dir, AppNames.Exe);
            string temp = target + ".new";
            using (var dst = File.Create(temp))
                src.CopyTo(dst);
            File.Move(temp, target, overwrite: true);
            return true;
        }
        catch (IOException)
        {
            Native.Error(Title, "ProjectNatanz.exe kopyalanamadı. Açık uygulama varsa kapatıp tekrar deneyin.");
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            Native.Error(Title, "ProjectNatanz.exe kopyalanamadı. Açık uygulama varsa kapatıp tekrar deneyin.");
            return false;
        }
    }

    /// <summary>Eski adlı program dosyalarını siler; settings.json, profiles\ ve backup\ klasörlerine dokunulmaz.</summary>
    private static void RemoveOldPrograms(string dir)
    {
        foreach (string old in AppNames.OldExes)
        {
            try { File.Delete(Path.Combine(dir, old)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>settings.json yalnızca hiç yoksa varsayılandan oluşturulur; var olan ASLA ezilmez.</summary>
    private static void EnsureSettings(string dir)
    {
        string path = Path.Combine(dir, "settings.json");
        if (File.Exists(path)) return;
        using var src = Resource("settings.default.json");
        if (src == null) return;
        using var dst = File.Create(path);
        src.CopyTo(dst);
    }

    private static void WriteShortcuts(string dir)
    {
        string exe = Path.Combine(dir, AppNames.Exe);
        foreach (string folder in InstallPaths.ShortcutFolders)
        {
            Directory.CreateDirectory(folder);
            if (IsUpdate)
            {
                foreach (string old in AppNames.OldShortcutFiles)
                    File.Delete(Path.Combine(folder, old));
            }
            Native.WriteShortcut(Path.Combine(folder, AppNames.ShortcutFile), exe, dir, "Project Natanz");
        }
    }

    private static void Launch(string dir)
    {
        if (InstallPaths.IsSandbox) return;
        string exe = Path.Combine(dir, AppNames.Exe);
        Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = dir });
    }

    private static Stream? Resource(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
}
