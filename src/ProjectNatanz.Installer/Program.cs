namespace ProjectNatanz.Installer;

internal static class Program
{
    /// <summary>
    /// Argümanlar (yalnızca botun kendi başlattığı güncellemede): --dir &lt;kurulum klasörü&gt;, --wait-pid &lt;botun süreç numarası&gt;.
    /// </summary>
    [STAThread]
    private static int Main(string[] args) => Installer.Run(Value(args, "--dir"),
        int.TryParse(Value(args, "--wait-pid"), out int pid) ? pid : 0);

    private static string? Value(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
