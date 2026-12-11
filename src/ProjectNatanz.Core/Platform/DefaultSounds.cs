using System.Reflection;

namespace ProjectNatanz.Core.Platform;

/// <summary>
/// Programa gömülü varsayılan uyarı seslerini geçici klasöre çıkarır (MCI yalnızca dosyadan çalar).
/// Önce uyarıya özel dosya, yoksa "Default" aranır.
/// </summary>
internal static class DefaultSounds
{
    private const string Prefix = "sound.";
    private static readonly string[] Extensions = { ".wav", ".mp3" };

    public static string? GetPath(AlertSound sound) => Extract(sound.ToString()) ?? Extract("Default");

    private static string? Extract(string name)
    {
        var assembly = typeof(DefaultSounds).Assembly;
        foreach (string ext in Extensions)
        {
            using var source = assembly.GetManifestResourceStream(Prefix + name + ext);
            if (source == null) continue;
            try
            {
                // Sürüm klasörü: güncellemede değişen ses eski kopyanın arkasında kalmaz.
                string version = assembly.GetName().Version?.ToString() ?? "0";
                string dir = Path.Combine(Path.GetTempPath(), "ProjectNatanz", "sounds", version);
                string path = Path.Combine(dir, name + ext);
                if (!File.Exists(path) || new FileInfo(path).Length != source.Length)
                {
                    Directory.CreateDirectory(dir);
                    using var target = File.Create(path);
                    source.CopyTo(target);
                }
                return path;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
        return null;
    }
}
