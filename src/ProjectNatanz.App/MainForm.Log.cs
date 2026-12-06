using ProjectNatanz.App.Ui;

namespace ProjectNatanz.App;

/// <summary>Alt dock log konsolu: sınıflandırma, filtre, çizim.</summary>
public sealed partial class MainForm
{
    private const int MaxLogEntries = 5000;

    private enum LogKind { Normal, Warning, Alarm, Network, NetAudit }

    private sealed record LogEntry(DateTime Time, string Text, LogKind Kind);
    private readonly List<LogEntry> _logEntries = new();

    private readonly NListView _log = new()
    {
        Dividers = false,
        StickToBottom = true,
        Font = Theme.Mono,
    };

    private readonly NTextBox _logSearch = new("", L.T("log.search"), Glyphs.Search) { Width = Theme.Px(190) };
    private readonly List<NChip> _logChips = new();
    private int _logFilter; // 0 tümü, 1 uyarı, 2 alarm, 3 ağ

    private static LogKind ClassifyLog(string message)
    {
        if (message.StartsWith("[AĞ DENETİMİ]", StringComparison.Ordinal)) return LogKind.NetAudit;
        if (message.Contains("[ALARM]", StringComparison.OrdinalIgnoreCase)) return LogKind.Alarm;
        if (message.Contains("[Uyarı]", StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("Uyarı:", StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("Warning:", StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("تنبيه:", StringComparison.Ordinal)) return LogKind.Warning;
        if (message.Contains("Proxy", StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("[Port", StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("hosts", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("SYN", StringComparison.Ordinal)) return LogKind.Network;
        return LogKind.Normal;
    }

    private bool LogPassesFilter(LogEntry e)
    {
        bool kindOk = _logFilter switch
        {
            1 => e.Kind == LogKind.Warning,
            2 => e.Kind == LogKind.Alarm,
            3 => e.Kind is LogKind.Network or LogKind.NetAudit,
            _ => true,
        };
        if (!kindOk) return false;
        string q = _logSearch.Text.Trim();
        return q.Length == 0 || e.Text.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private void RebuildLogView()
    {
        _log.SetItems(_logEntries.Where(LogPassesFilter));
        _log.ScrollToBottom();
    }

    private static string FormatLog(LogEntry e) => $"[{e.Time:HH:mm:ss}] {e.Text}";

    private void DrawLogRow(Graphics g, object item, Rectangle row, RowState state)
    {
        var e = (LogEntry)item;
        Color color = e.Kind switch
        {
            LogKind.NetAudit => Theme.NetAudit,
            LogKind.Alarm => Theme.Error,
            LogKind.Warning => Theme.Warning,
            _ => Theme.OnSurfaceVariant,
        };
        var font = e.Kind is LogKind.Alarm or LogKind.NetAudit ? Theme.MonoBold : Theme.Mono;
        var r = Theme.Mirror(new Rectangle(row.X + Theme.Px(8), row.Y, row.Width - Theme.Px(12), row.Height), _log.Width);
        Theme.TextLeft(g, FormatLog(e), font, r, color);
    }

    private void AppendLog(string message) => RunOnUi(() =>
    {
        if (_log.IsDisposed) return;
        var entry = new LogEntry(DateTime.Now, message, ClassifyLog(message));
        _logEntries.Add(entry);
        if (_logEntries.Count > MaxLogEntries)
        {
            int drop = MaxLogEntries / 5;
            var dropped = _logEntries.Take(drop).ToHashSet();
            _logEntries.RemoveRange(0, drop);
            int viewDrop = 0;
            while (viewDrop < _log.Count && dropped.Contains((LogEntry)_log.Items[viewDrop])) viewDrop++;
            _log.RemoveFirst(viewDrop);
        }
        if (LogPassesFilter(entry)) _log.Add(entry);
    });
}
