using ProjectNatanz.App.Ui;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.App;

/// <summary>7. Sohbet sayfası.</summary>
public sealed partial class MainForm
{
    private int _chatPageIndex = -1;
    private const int MaxChatEntries = 3000;

    private enum ChatFilter { General, Pm, Party, Global, Guild, Union, Notice, Unique }

    private sealed record ChatEntry(DateTime Time, ChatFilter Filter, ChatChannel Channel, string Sender, string Text);
    private readonly List<ChatEntry> _chatEntries = new();
    private readonly NListView _chatList = new() { Dividers = false, StickToBottom = true, EmptyText = L.T("chat.empty") };
    private readonly NTextBox _chatSearch = new("", L.T("chat.search"), Glyphs.Search) { Width = Theme.Px(220) };
    private readonly Dictionary<ChatFilter, NChip> _chatChips = new();
    private readonly NLabel _chatCount = new("", Theme.Small, Theme.OnSurfaceVariant);

    private static ChatFilter FilterOf(ChatChannel ch) => ch switch
    {
        ChatChannel.Private => ChatFilter.Pm,
        ChatChannel.Party => ChatFilter.Party,
        ChatChannel.Global => ChatFilter.Global,
        ChatChannel.Guild or ChatChannel.Academy => ChatFilter.Guild,
        ChatChannel.Union => ChatFilter.Union,
        ChatChannel.Notice or ChatChannel.ServerNotice or ChatChannel.AllGm => ChatFilter.Notice,
        ChatChannel.UniqueSpawn or ChatChannel.UniqueKill or ChatChannel.UniqueNotice => ChatFilter.Unique,
        _ => ChatFilter.General,
    };

    private static Color ColorOf(ChatFilter f) => f switch
    {
        ChatFilter.Pm => Theme.ChatPm,
        ChatFilter.Party => Theme.ChatParty,
        ChatFilter.Global => Theme.ChatGlobal,
        ChatFilter.Guild => Theme.ChatGuild,
        ChatFilter.Union => Theme.ChatUnion,
        ChatFilter.Notice => Theme.ChatNotice,
        ChatFilter.Unique => Theme.ChatGm,
        _ => Theme.ChatAll,
    };

    private static string TagOf(ChatChannel ch) => ch switch
    {
        ChatChannel.Private => L.T("chat.pm"),
        ChatChannel.Party => L.T("chat.party"),
        ChatChannel.Global => L.T("chat.global"),
        ChatChannel.Guild => L.T("chat.guild"),
        ChatChannel.Academy => L.T("chat.academy"),
        ChatChannel.Union => L.T("chat.union"),
        ChatChannel.AllGm => L.T("chat.gm"),
        ChatChannel.Notice or ChatChannel.ServerNotice => L.T("chat.notice"),
        ChatChannel.UniqueSpawn or ChatChannel.UniqueKill or ChatChannel.UniqueNotice => L.T("chat.unique"),
        _ => L.T("chat.general"),
    };

    private Control BuildChatPage()
    {
        var page = new NFillLast
        {
            FillParent = true,
            Padding = new Padding(Theme.Px(Theme.PageMargin)),
            Spacing = Theme.Px(Theme.Gap),
            BackColor = Theme.Background,
            MinFillHeight = Theme.Px(260),
        };
        var header = NewPage(L.T("chat.title"), L.T("chat.subtitle"));
        header.Padding = Padding.Empty;

        var toolbar = new NFlow { SpacingX = Theme.Px(6) };
        var allChip = new NChip(L.T("chat.all"), Theme.Primary, true) { AutoCheck = false };
        toolbar.Controls.Add(allChip);
        var filters = new (ChatFilter F, string Key)[]
        {
            (ChatFilter.General, "chat.general"), (ChatFilter.Pm, "chat.pm"), (ChatFilter.Party, "chat.party"),
            (ChatFilter.Global, "chat.global"), (ChatFilter.Guild, "chat.guild"), (ChatFilter.Union, "chat.union"),
            (ChatFilter.Notice, "chat.notice"), (ChatFilter.Unique, "chat.unique"),
        };
        foreach (var (f, key) in filters)
        {
            var chip = new NChip(L.T(key), ColorOf(f), true) { ShowDot = true };
            chip.CheckedChanged += (_, _) =>
            {
                allChip.Checked = _chatChips.Values.All(x => x.Checked);
                RebuildChatView();
            };
            _chatChips[f] = chip;
            toolbar.Controls.Add(chip);
        }
        allChip.Click += (_, _) =>
        {
            bool target = !_chatChips.Values.All(x => x.Checked);
            foreach (var c in _chatChips.Values) c.Checked = target;
            allChip.Checked = target;
        };
        toolbar.Controls.Add(new NLabel("").Fill(10));
        _chatSearch.TextChanged += (_, _) => RebuildChatView();
        toolbar.Controls.Add(_chatSearch);
        var autoScroll = new NToggle(L.T("chat.autoScroll"), true);
        autoScroll.CheckedChanged += (_, _) =>
        {
            _chatList.StickToBottom = autoScroll.Checked;
            if (autoScroll.Checked) _chatList.ScrollToBottom();
        };
        toolbar.Controls.Add(autoScroll);
        var clearBtn = new NButton(L.T("chat.clear"), Glyphs.Clear) { Compact = true };
        clearBtn.Click += (_, _) =>
        {
            _chatEntries.Clear();
            _chatList.Clear();
            UpdateChatCount();
        };
        toolbar.Controls.Add(clearBtn);
        toolbar.Controls.Add(InfoButton("chat", L.T("chat.title")));

        _chatList.RowHeight = Theme.Px(26);
        _chatList.DrawRow = DrawChatRow;
        _chatList.ContextMenuStrip = BuildCopyMenu(_chatList, o => FormatChat((ChatEntry)o));
        _chatList.KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.C && _chatList.SelectedItem is ChatEntry ce)
                Clipboard.SetText(FormatChat(ce));
        };

        var bar = new NCard();
        bar.Padding = new Padding(Theme.Px(12));
        bar.Add(toolbar);
        bar.Add(_chatCount);

        page.Controls.Add(header);
        page.Controls.Add(bar);
        page.Controls.Add(_chatList);
        UpdateChatCount();
        return page;
    }

    private static string FormatChat(ChatEntry e) => $"[{e.Time:HH:mm:ss}] [{TagOf(e.Channel)}] {e.Sender}: {e.Text}";

    private bool ChatPasses(ChatEntry e)
    {
        if (_chatChips.TryGetValue(e.Filter, out var chip) && !chip.Checked) return false;
        string q = _chatSearch.Text.Trim();
        return q.Length == 0 || e.Text.Contains(q, StringComparison.OrdinalIgnoreCase) || e.Sender.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private void RebuildChatView()
    {
        _chatList.SetItems(_chatEntries.Where(ChatPasses));
        if (_chatList.StickToBottom) _chatList.ScrollToBottom();
        UpdateChatCount();
    }

    private void UpdateChatCount() =>
        _chatCount.Text = L.F("chat.count", _chatList.Count, _chatEntries.Count);

    private void AddChatMessage(ChatMessage m)
    {
        var (sender, text) = DescribeChat(m);
        var entry = new ChatEntry(DateTime.Now, FilterOf(m.Channel), m.Channel, sender, text);
        _chatEntries.Add(entry);
        if (_chatEntries.Count > MaxChatEntries)
        {
            _chatEntries.RemoveRange(0, MaxChatEntries / 5);
            RebuildChatView();
            return;
        }
        if (ChatPasses(entry)) _chatList.Add(entry);
        UpdateChatCount();
    }

    /// <summary>Gönderen + metin: sunucu duyuruları ve unique olayları yerelleştirilmiş sistem satırına çevrilir.</summary>
    private static (string Sender, string Text) DescribeChat(ChatMessage m) => m.Channel switch
    {
        ChatChannel.Notice or ChatChannel.ServerNotice or ChatChannel.UniqueNotice => (L.T("chat.system"), m.Text),
        ChatChannel.UniqueSpawn => (L.T("chat.system"), L.F("chat.uniqueSpawn", m.Text)),
        ChatChannel.UniqueKill => (L.T("chat.system"), L.F("chat.uniqueKill", m.SenderName, m.Text)),
        _ => (string.IsNullOrWhiteSpace(m.SenderName) ? "?" : m.SenderName, m.Text ?? ""),
    };

    private void DrawChatRow(Graphics g, object item, Rectangle row, RowState state)
    {
        var e = (ChatEntry)item;
        int w = _chatList.Width;
        Color color = ColorOf(e.Filter);
        // Satır zemini: aralıklı hafif şerit + kanal renginde sol çizgi.
        if (state.Index % 2 == 1 && !state.Selected && !state.Hovered)
            using (var stripe = new SolidBrush(Theme.Mix(Theme.SurfaceLowest, Theme.Surface, .45f)))
                g.FillRectangle(stripe, Theme.Mirror(new Rectangle(row.X + 1, row.Y, row.Width - 2, row.Height), w));
        using (var bar = new SolidBrush(Color.FromArgb(200, color)))
            g.FillRectangle(bar, Theme.Mirror(new Rectangle(row.X + 1, row.Y + Theme.Px(4), Theme.Px(3), row.Height - Theme.Px(8)), w));

        int x = row.X + Theme.Px(14);
        string time = e.Time.ToString("HH:mm:ss");
        int tw = Theme.Measure("00:00:00", Theme.MonoSmall).Width + Theme.Px(12);
        Theme.TextLeft(g, time, Theme.MonoSmall, Theme.Mirror(new Rectangle(x, row.Y, tw, row.Height), w), Theme.Outline, false);
        x += tw;

        // Kanal etiketi: hepsi aynı genişlikte, ortalı.
        string tag = TagOf(e.Channel);
        int tagW = Theme.Px(70), tagH = Theme.Px(20);
        var tr = Theme.Mirror(new Rectangle(x, row.Y + (row.Height - tagH) / 2, tagW, tagH), w);
        Theme.FillRound(g, tr, tagH / 2, Theme.Mix(Theme.SurfaceLowest, color, .16f), Color.FromArgb(110, color));
        Theme.TextCenter(g, tag, Theme.SmallStrong, tr, Theme.Emphasize(color, .35f));
        x += tagW + Theme.Px(12);

        // Nick: sabit genişlikli sütun, taşarsa kısaltılır; mesaj hep aynı hizadan başlar.
        int nickW = Theme.Px(150);
        Theme.TextLeft(g, e.Sender, Theme.LabelStrong, Theme.Mirror(new Rectangle(x, row.Y, nickW, row.Height), w), Theme.Emphasize(color, .25f));
        x += nickW;
        using (var sep = new Pen(Theme.OutlineVariant))
        {
            int sx = Theme.Mirror(new Rectangle(x, 0, 1, 1), w).X;
            g.DrawLine(sep, sx, row.Y + Theme.Px(5), sx, row.Bottom - Theme.Px(5));
        }
        x += Theme.Px(12);

        bool system = e.Filter is ChatFilter.Notice or ChatFilter.Unique;
        Theme.TextLeft(g, e.Text, Theme.Body, Theme.Mirror(new Rectangle(x, row.Y, row.Right - x - Theme.Px(10), row.Height), w),
            system ? Theme.Emphasize(color, .2f) : Theme.OnSurface);
    }
}
