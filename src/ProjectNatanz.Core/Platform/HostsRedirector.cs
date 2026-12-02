using System.Net;
using System.Text;

namespace ProjectNatanz.Core.Platform;

/// <summary>
/// Windows <c>hosts</c> dosyasına geçici <c>&lt;ip&gt; &lt;domain&gt;</c> kaydı ekler,
/// kapanışta yalnızca kendi eklediği satırları temizler. Yönetici yetkisi gerektirir.
/// </summary>
public sealed class HostsRedirector : IDisposable
{
    private const string Marker = "# ProjectNatanz";
    /// <summary>Eski sürümlerin (NetBot) yazdığı satırlar da temizlenir.</summary>
    private const string LegacyMarker = "# NetBot";
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly string _hostsPath;
    private readonly string _domain;
    private readonly string _targetIp;
    private readonly Action<string>? _log;
    private bool _active;

    public HostsRedirector(string domain, string targetIp = "127.0.0.1", Action<string>? log = null, string? hostsPath = null)
    {
        string trimmed = domain.Trim();
        if (!IsValidDomain(trimmed))
            throw new ArgumentException($"Geçersiz alan adı: {domain}", nameof(domain));
        if (!IPAddress.TryParse(targetIp, out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            throw new ArgumentException($"Geçersiz IPv4 adresi: {targetIp}", nameof(targetIp));

        _domain = trimmed;
        _targetIp = ip.ToString();
        _log = log;
        _hostsPath = hostsPath ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");
    }

    public void Start()
    {
        if (_active) return;

        try
        {
            var lines = ReadWithoutMarker();
            lines.Add($"{_targetIp} {_domain} {Marker}");
            WriteLines(lines);
            _active = true;
            _log?.Invoke($"hosts kaydı eklendi: {_targetIp} {_domain}");
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new InvalidOperationException("hosts dosyasına yazılamadı (yönetici yetkisi gerekli).", ex);
        }
    }

    public void Dispose()
    {
        if (!_active) return;
        _active = false;
        try
        {
            var lines = ReadWithoutMarker();
            WriteLines(lines);
            _log?.Invoke($"hosts kaydı temizlendi: {_domain}");
        }
        catch (Exception ex)
        {
            _log?.Invoke($"hosts kaydı temizlenemedi: {ex.Message}");
        }
    }

    private List<string> ReadWithoutMarker()
    {
        if (!File.Exists(_hostsPath))
            return new List<string>();

        var result = new List<string>();
        foreach (var line in File.ReadAllLines(_hostsPath))
        {
            string trimmedLine = line.TrimEnd();
            if (trimmedLine.EndsWith(Marker, StringComparison.Ordinal) || trimmedLine.EndsWith(LegacyMarker, StringComparison.Ordinal))
                continue;
            result.Add(line);
        }
        return result;
    }

    private void WriteLines(List<string> lines) =>
        File.WriteAllLines(_hostsPath, lines, Utf8NoBom);

    private static bool IsValidDomain(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 253) return false;
        if (IPAddress.TryParse(value, out _)) return false;
        foreach (char c in value)
        {
            bool ok = (c is >= 'a' and <= 'z') || (c is >= 'A' and <= 'Z') || (c is >= '0' and <= '9') || c is '-' or '.';
            if (!ok) return false;
        }
        return value.Contains('.') && !value.StartsWith('.') && !value.EndsWith('.');
    }
}
