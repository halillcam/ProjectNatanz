using System.Text;

namespace ProjectNatanz.Core.Network;

/// <summary>
/// Paketleri hex dump olarak dosyaya yazar. Paket yapılarını sunucuya göre çözmek için kullanılır.
/// Hesap bilgisi taşıyan paketlerin içeriği yazılmaz.
/// </summary>
public sealed class PacketLogger : IDisposable
{
    /// <summary>İçeriği hiç yazılmayan paketler: gateway login (ID/PW), agent auth (ID/PW).</summary>
    private static readonly HashSet<ushort> Redacted = new() { 0x6102, 0x6103 };

    private readonly StreamWriter _writer;
    private readonly object _lock = new();
    private readonly System.Diagnostics.Stopwatch _elapsed = System.Diagnostics.Stopwatch.StartNew();

    /// <summary>Karakter seçilmeden önce içeriği yazılabilen agent client paketleri; diğerleri PIN olabilir.</summary>
    private static readonly HashSet<ushort> SafeBeforeCharSelect = new() { 0x2001, 0x2002, 0x7007, 0x7001 };
    private bool _characterSelected;

    public string FilePath { get; }

    public PacketLogger(string directory)
    {
        Directory.CreateDirectory(directory);
        FilePath = Path.Combine(directory, $"packets_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
        _writer = new StreamWriter(FilePath, false, Encoding.UTF8) { AutoFlush = true };
    }

    public void Log(string sessionName, PacketSource source, Packet packet)
    {
        string direction = source == PacketSource.Client ? "C->S" : "S->C";
        var sb = new StringBuilder();
        sb.Append($"[{Stamp()}] {sessionName} {direction} 0x{packet.Opcode:X4} len={packet.Length}");
        if (packet.Encrypted) sb.Append(" enc");
        if (packet.Massive) sb.Append(" massive");

        // Gateway'de client'ın gönderdiği her şey hesap bilgisi taşıyabilir (login, 2. şifre, captcha).
        bool redact = Redacted.Contains(packet.Opcode) || (sessionName == "Gateway" && source == PacketSource.Client);
        if (sessionName == "Agent" && source == PacketSource.Client)
        {
            if (packet.Opcode == 0x7001) _characterSelected = true;
            else if (!_characterSelected && !SafeBeforeCharSelect.Contains(packet.Opcode)) redact = true;
        }
        if (redact)
        {
            sb.AppendLine(" [içerik gizlendi]");
        }
        else
        {
            sb.AppendLine();
            AppendHex(sb, packet.GetBytes());
        }

        lock (_lock)
            _writer.WriteLine(sb.ToString());
    }

    /// <summary>Kullanıcının yazdığı notu (ör. "event'e girildi, takım mavi") paketlerin arasına işaret olarak ekler.</summary>
    public void Mark(string note)
    {
        if (string.IsNullOrWhiteSpace(note)) return;
        lock (_lock)
            _writer.WriteLine($"========== [{Stamp()}] NOT: {note.Trim()} ==========\n");
    }

    /// <summary>Saat + kayıt başlangıcından beri geçen süre (ör. "20:31:05.123 +01:30").</summary>
    private string Stamp()
    {
        var t = _elapsed.Elapsed;
        return $"{DateTime.Now:HH:mm:ss.fff} +{(int)t.TotalMinutes:00}:{t.Seconds:00}";
    }

    private static void AppendHex(StringBuilder sb, byte[] data)
    {
        for (int i = 0; i < data.Length; i += 16)
        {
            int n = Math.Min(16, data.Length - i);
            sb.Append($"  {i:X4}  ");
            for (int j = 0; j < 16; j++)
                sb.Append(j < n ? $"{data[i + j]:X2} " : "   ");
            sb.Append(' ');
            for (int j = 0; j < n; j++)
            {
                byte b = data[i + j];
                sb.Append(b is >= 0x20 and < 0x7F ? (char)b : '.');
            }
            sb.AppendLine();
        }
    }

    public void Dispose()
    {
        lock (_lock)
            _writer.Dispose();
    }
}
