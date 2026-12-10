namespace ProjectNatanz.App.Ui;

/// <summary>Seçilebilir satır: <see cref="Key"/> ayara yazılan değer, <see cref="Text"/> ekranda görünen.</summary>
internal sealed record PickEntry(string Key, string Text);

/// <summary>
/// Arama kutulu işaretleme listesi. Arama boşken yalnızca işaretliler (veya <see cref="ShowAllWhenEmpty"/> ise hepsi)
/// görünür. Sağ tık menüsü veya çift tık işareti değiştirir.
/// </summary>
internal sealed class NSearchPicker : NStack
{
    private const int MaxResults = 300;

    private readonly NTextBox _search;
    private readonly NListView _list = new() { RowHeight = Theme.Px(28) };
    private readonly Func<IReadOnlyList<PickEntry>> _source;
    private readonly Func<IReadOnlyList<string>> _selected;
    private readonly Action<string, bool> _set;
    private readonly Func<string, string> _textOfMissing;

    /// <param name="source">Tüm seçenekler (veri henüz yüklenmediyse boş).</param>
    /// <param name="selected">İşaretli anahtarlar.</param>
    /// <param name="textOfMissing">Seçenek listesinde olmayan işaretli anahtarın görünen adı.</param>
    public NSearchPicker(Func<IReadOnlyList<PickEntry>> source, Func<IReadOnlyList<string>> selected, Action<string, bool> set,
        string placeholder, string emptyText, string menuOn, string menuOff, Func<string, string>? textOfMissing = null, int rows = 8)
    {
        _source = source;
        _selected = selected;
        _set = set;
        _textOfMissing = textOfMissing ?? (k => k);
        Spacing = Theme.Px(8);
        _search = new NTextBox("", placeholder, Glyphs.Search);
        _search.TextChanged += (_, _) => Reload();
        _list.VisibleRows = rows;
        _list.EmptyText = emptyText;
        _list.DrawRow = DrawRow;
        _list.ItemActivated += (_, _) => Toggle();

        var menu = new ContextMenuStrip { Renderer = new NMenuRenderer(), BackColor = Theme.Surface, ForeColor = Theme.OnSurface };
        var on = new ToolStripMenuItem(menuOn);
        on.Click += (_, _) => Apply(true);
        var off = new ToolStripMenuItem(menuOff);
        off.Click += (_, _) => Apply(false);
        menu.Items.Add(on);
        menu.Items.Add(off);
        menu.Opening += (_, e) =>
        {
            if (_list.SelectedItem is not PickEntry entry) { e.Cancel = true; return; }
            on.Enabled = !IsSelected(entry.Key);
            off.Enabled = !on.Enabled;
        };
        _list.ContextMenuStrip = menu;

        Controls.Add(_search);
        Controls.Add(_list);
    }

    /// <summary>Arama boşken tüm seçenekleri göster (kısa listeler için).</summary>
    public bool ShowAllWhenEmpty { get; init; }

    private bool IsSelected(string key) => _selected().Contains(key, StringComparer.OrdinalIgnoreCase);

    public void Reload()
    {
        string q = _search.Text.Trim();
        var all = _source();
        var chosen = _selected();
        var chosenSet = new HashSet<string>(chosen, StringComparer.OrdinalIgnoreCase);
        IEnumerable<PickEntry> rows;
        if (q.Length > 0)
        {
            rows = all.Where(e => e.Text.Contains(q, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(e => chosenSet.Contains(e.Key));
        }
        else
        {
            var known = all.Where(e => chosenSet.Contains(e.Key)).ToList();
            var knownKeys = new HashSet<string>(known.Select(e => e.Key), StringComparer.OrdinalIgnoreCase);
            rows = known.Concat(chosen.Where(k => !knownKeys.Contains(k)).Select(k => new PickEntry(k, _textOfMissing(k))));
            if (ShowAllWhenEmpty) rows = rows.Concat(all.Where(e => !chosenSet.Contains(e.Key)));
        }
        _list.SetItems(rows.Take(MaxResults));
    }

    private void Toggle()
    {
        if (_list.SelectedItem is PickEntry entry) Apply(!IsSelected(entry.Key));
    }

    private void Apply(bool on)
    {
        if (_list.SelectedItem is not PickEntry entry || IsSelected(entry.Key) == on) return;
        _set(entry.Key, on);
        Reload();
    }

    private void DrawRow(Graphics g, object item, Rectangle row, RowState state)
    {
        var entry = (PickEntry)item;
        bool on = IsSelected(entry.Key);
        int w = _list.Width;
        int x = row.X + Theme.Px(10);
        Theme.Glyph(g, on ? Glyphs.CheckCircle : Glyphs.Add, Theme.Mirror(new Rectangle(x, row.Y, Theme.Px(18), row.Height), w),
            on ? Theme.Success : Theme.Outline, Theme.IconSmall);
        x += Theme.Px(26);
        Theme.TextLeft(g, entry.Text, on ? Theme.LabelStrong : Theme.Body, Theme.Mirror(new Rectangle(x, row.Y, row.Right - x - Theme.Px(6), row.Height), w),
            on ? Theme.OnSuccessContainer : Theme.OnSurface);
    }
}
