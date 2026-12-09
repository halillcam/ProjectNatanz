using System.Runtime.InteropServices;

namespace ProjectNatanz.Installer;

/// <summary>Mesaj kutusu ve kısayol (WScript.Shell) yardımcıları; ek paket gerektirmez.</summary>
internal static class Native
{
    private const uint MbOk = 0x0;
    private const uint MbIconError = 0x10;
    private const uint MbIconInfo = 0x40;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    public static void Info(string title, string text) => Show(title, text, MbIconInfo);

    public static void Error(string title, string text) => Show(title, text, MbIconError);

    private static void Show(string title, string text, uint icon)
    {
        if (InstallPaths.IsSandbox)
        {
            Console.WriteLine($"[{title}] {text}");
            return;
        }
        MessageBoxW(IntPtr.Zero, text, title, MbOk | icon);
    }

    public static (string Target, string WorkDir)? ReadShortcut(string path)
    {
        object? shell = null, link = null;
        try
        {
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!);
            link = ((dynamic)shell!).CreateShortcut(path);
            dynamic l = link!;
            return ((string)l.TargetPath, (string)l.WorkingDirectory);
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            Release(link);
            Release(shell);
        }
    }

    public static void WriteShortcut(string path, string exe, string workDir, string description)
    {
        object? shell = null, link = null;
        try
        {
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!);
            link = ((dynamic)shell!).CreateShortcut(path);
            dynamic l = link!;
            l.TargetPath = exe;
            l.WorkingDirectory = workDir;
            l.IconLocation = exe + ",0";
            l.Description = description;
            l.Save();
        }
        finally
        {
            Release(link);
            Release(shell);
        }
    }

    private static void Release(object? com)
    {
        if (com != null && Marshal.IsComObject(com)) Marshal.ReleaseComObject(com);
    }
}
