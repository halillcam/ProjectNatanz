namespace ProjectNatanz.Installer;

/// <summary>
/// Kurulum yolları. NATANZ_INSTALLER_SANDBOX ortam değişkeni bir klasöre ayarlıysa (yalnızca test için)
/// tüm yollar o klasörün altına taşınır; süreç kapatma, açılış ve mesaj kutuları devre dışı kalır.
/// </summary>
internal static class InstallPaths
{
    private static readonly string? Sandbox = Environment.GetEnvironmentVariable("NATANZ_INSTALLER_SANDBOX");

    public static bool IsSandbox => !string.IsNullOrWhiteSpace(Sandbox);

    public static string LocalAppData => IsSandbox
        ? Path.Combine(Sandbox!, "Local")
        : Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    public static string Desktop => IsSandbox ? Path.Combine(Sandbox!, "Desktop") : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    public static string StartMenu => IsSandbox ? Path.Combine(Sandbox!, "Programs") : Environment.GetFolderPath(Environment.SpecialFolder.Programs);

    public static string DefaultInstallDir => Path.Combine(LocalAppData, AppNames.Folder);

    public static IEnumerable<string> ShortcutFolders => new[] { Desktop, StartMenu };
}

internal static class AppNames
{
    public const string Folder = "ProjectNatanz";
    public const string Exe = "ProjectNatanz.exe";
    public const string ShortcutFile = "Project Natanz.lnk";
    public static readonly string[] OldShortcutFiles = { "CapCut Video Capture.lnk", "NetBot.lnk" };
    /// <summary>Eski sürümlerin klasör adları (arama sırası: yeni, sonra eskiler).</summary>
    public static readonly string[] Folders = { "ProjectNatanz", "CapCutVideoCapture", "NetBot" };
    public static readonly string[] OldExes = { "CapCutVideoCapture.exe", "NetBot.App.exe" };
    /// <summary>Kapatılacak süreç adları (gerçek CapCut.exe'ye dokunulmaz).</summary>
    public static readonly string[] ProcessNames = { "ProjectNatanz", "CapCutVideoCapture", "NetBot.App" };
}
