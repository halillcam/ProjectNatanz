namespace ProjectNatanz.App.Ui;

internal readonly record struct RowState(bool Selected, bool Hovered, int Index);

/// <summary>
/// Özel çizimli liste: sabit satır yüksekliği, ince özel kaydırma çubuğu, üzerine gelme vurgusu, isteğe bağlı satır çizgileri.
/// Liste kutuları, log konsolu, sohbet akışı ve açılır listeler bunu kullanır.
/// </summary>
internal sealed class NListView : Control, IWheelTarget
{
    private readonly List<object> _items = new();
    private int _selected = -1;
    private int _hover = -1;
    private int _scroll;
    private bool _dragBar;
    private int _dragStartY;
    private int _dragStartScroll;
    private bool _hoverBar;

    public NListView()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Font = Theme.Body;
        ForeColor = Theme.OnSurface;
        RowHeight = Theme.Px(30);
    }

    public int RowHeight { get; set; }
    /// <summary>Tercih yüksekliği için gösterilecek satır sayısı (0 = sabit Height).</summary>
    public int VisibleRows { get; set; }
    public bool Bordered { get; set; } = true;
    public bool Dividers { get; set; } = true;
    public bool HoverSelect { get; set; }
    /// <summary>Alta yapışık: en alttayken yeni satır eklenirse otomatik kaydırır.</summary>
    public bool StickToBottom { get; set; }
    public string EmptyText { get; set; } = "";
    public Color Fill { get; set; } = Theme.SurfaceLowest;
    public Func<object, Color?>? ItemColor { get; set; }
    public Func<object, string>? ItemText { get; set; }
    /// <summary>Özel satır çizimi; null ise metin çizilir.</summary>
    public Action<Graphics, object, Rectangle, RowState>? DrawRow { get; set; }

    public event EventHandler? SelectedIndexChanged;
    /// <summary>Çift tık veya Enter.</summary>
    public event EventHandler? ItemActivated;
    /// <summary>Tek tıkla satır seçildi (açılır liste için).</summary>
    public event EventHandler? ItemClicked;

    public IReadOnlyList<object> Items => _items;
    public int Count => _items.Count;

    public int SelectedIndex
    {
        get => _selected;
        set
        {
            int v = value < 0 || value >= _items.Count ? -1 : value;
            if (v == _selected) return;
            _selected = v;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public object? SelectedItem
    {
        get => _selected >= 0 && _selected < _items.Count ? _items[_selected] : null;
        set => SelectedIndex = value == null ? -1 : _items.IndexOf(value);
    }

    private int Border => Bordered ? 1 : 0;
    private int ViewHeight => Math.Max(0, Height - 2 * Border);
    private int ContentHeight => _items.Count * RowHeight;
    private int MaxScroll => Math.Max(0, ContentHeight - ViewHeight);
    private int BarW => Theme.Px(8);
    public bool AtBottom => _scroll >= MaxScroll - 2;

    /// <summary>Öğeleri değiştirir; seçili öğe (eşitlik ile) ve kaydırma konumu korunur.</summary>
    public void SetItems(IEnumerable<object> items)
    {
        var prev = SelectedItem;
        bool wasBottom = AtBottom;
        _items.Clear();
        _items.AddRange(items);
        _selected = prev == null ? -1 : _items.IndexOf(prev);
        _scroll = StickToBottom && wasBottom ? MaxScroll : Math.Clamp(_scroll, 0, MaxScroll);
        if (_hover >= _items.Count) _hover = -1;
        Invalidate();
        if (prev != null && _selected < 0) SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Add(object item)
    {
        bool wasBottom = AtBottom;
        _items.Add(item);
        if (StickToBottom && wasBottom) _scroll = MaxScroll;
        Invalidate();
    }

    /// <summary>Baştan <paramref name="count"/> öğeyi siler (log/sohbet sınırı).</summary>
    public void RemoveFirst(int count)
    {
        count = Math.Min(count, _items.Count);
        if (count <= 0) return;
        _items.RemoveRange(0, count);
        if (_selected >= 0) _selected = _selected - count < 0 ? -1 : _selected - count;
        _scroll = Math.Clamp(_scroll - count * RowHeight, 0, MaxScroll);
        Invalidate();
    }

    public void Clear() => SetItems(Array.Empty<object>());

    public void ScrollToBottom()
    {
        _scroll = MaxScroll;
        Invalidate();
    }

    public void EnsureVisible(int index)
    {
        if (index < 0 || index >= _items.Count) return;
        int top = index * RowHeight;
        if (top < _scroll) _scroll = top;
        else if (top + RowHeight > _scroll + ViewHeight) _scroll = top + RowHeight - ViewHeight;
        _scroll = Math.Clamp(_scroll, 0, MaxScroll);
        Invalidate();
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        int w = proposedSize.Width > 0 ? proposedSize.Width : Width;
        int h = VisibleRows > 0 ? VisibleRows * RowHeight + 2 * Border : Height;
        return new Size(w, h);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        _scroll = StickToBottom && _scroll > 0 && _scroll >= MaxScroll ? MaxScroll : Math.Clamp(_scroll, 0, MaxScroll);
    }

    public bool OnWheel(int delta)
    {
        if (MaxScroll == 0) return false;
        int next = Math.Clamp(_scroll - delta * RowHeight * 3 / 120, 0, MaxScroll);
        if (next == _scroll) return false;
        _scroll = next;
        Invalidate();
        return true;
    }

    private int IndexAt(Point p)
    {
        if (p.Y < Border || p.Y >= Height - Border) return -1;
        int idx = (p.Y - Border + _scroll) / RowHeight;
        return idx >= 0 && idx < _items.Count ? idx : -1;
    }

    private Rectangle TrackRect => Theme.Mirror(new Rectangle(Width - BarW - Border - Theme.Px(1), Border + Theme.Px(2), BarW, ViewHeight - Theme.Px(4)), Width);

    private Rectangle ThumbRect
    {
        get
        {
            if (MaxScroll == 0) return Rectangle.Empty;
            var t = TrackRect;
            int h = Math.Max(Theme.Px(24), t.Height * ViewHeight / Math.Max(1, ContentHeight));
            int y = t.Top + (int)((t.Height - h) * (_scroll / (float)MaxScroll));
            return new Rectangle(t.X + Theme.Px(2), y, t.Width - Theme.Px(3), h);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragBar)
        {
            var t = TrackRect;
            float ratio = MaxScroll / (float)Math.Max(1, t.Height - ThumbRect.Height);
            _scroll = Math.Clamp(_dragStartScroll + (int)((e.Y - _dragStartY) * ratio), 0, MaxScroll);
            Invalidate();
            return;
        }
        bool onBar = MaxScroll > 0 && TrackRect.Contains(e.Location);
        int idx = onBar ? -1 : IndexAt(e.Location);
        if (idx != _hover || onBar != _hoverBar)
        {
            _hover = idx;
            _hoverBar = onBar;
            if (HoverSelect && idx >= 0) _selected = idx;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = -1;
        _hoverBar = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (MaxScroll > 0 && TrackRect.Contains(e.Location))
        {
            var thumb = ThumbRect;
            if (thumb.Contains(e.Location))
            {
                _dragBar = true;
                _dragStartY = e.Y;
                _dragStartScroll = _scroll;
                Capture = true;
            }
            else
            {
                _scroll = Math.Clamp(_scroll + (e.Y < thumb.Top ? -ViewHeight : ViewHeight), 0, MaxScroll);
                Invalidate();
            }
            return;
        }
        int idx = IndexAt(e.Location);
        if (idx >= 0 && (e.Button == MouseButtons.Left || e.Button == MouseButtons.Right))
        {
            SelectedIndex = idx;
            if (e.Button == MouseButtons.Left) ItemClicked?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragBar)
        {
            _dragBar = false;
            Capture = false;
            Invalidate();
        }
    }

    protected override void OnDoubleClick(EventArgs e)
    {
        base.OnDoubleClick(e);
        if (SelectedItem != null && !_hoverBar) ItemActivated?.Invoke(this, EventArgs.Empty);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_items.Count == 0) return;
        int page = Math.Max(1, ViewHeight / RowHeight - 1);
        int target = e.KeyCode switch
        {
            Keys.Down => _selected + 1,
            Keys.Up => _selected - 1,
            Keys.PageDown => _selected + page,
            Keys.PageUp => _selected - page,
            Keys.Home => 0,
            Keys.End => _items.Count - 1,
            _ => int.MinValue,
        };
        if (target != int.MinValue)
        {
            SelectedIndex = Math.Clamp(target, 0, _items.Count - 1);
            EnsureVisible(_selected);
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Enter && SelectedItem != null)
        {
            ItemActivated?.Invoke(this, EventArgs.Empty);
            ItemClicked?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var b = new SolidBrush(BackColor);
        e.Graphics.FillRectangle(b, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var full = new Rectangle(0, 0, Width, Height);
        if (Bordered)
            Theme.FillRound(g, full, Theme.Px(Theme.Radius), Fill, Focused && ShowFocusCues ? Theme.Outline : Theme.OutlineVariant);
        else
            using (var b = new SolidBrush(Fill)) g.FillRectangle(b, full);

        var clip = new Rectangle(Border, Border + Theme.Px(1), Width - 2 * Border, ViewHeight - Theme.Px(2));
        var oldClip = g.Clip;
        g.SetClip(clip);
        int barSpace = MaxScroll > 0 ? BarW + Theme.Px(4) : 0;
        int first = _scroll / RowHeight;
        int last = Math.Min(_items.Count - 1, (_scroll + ViewHeight) / RowHeight);
        using var divider = new Pen(Theme.OutlineVariant);
        for (int i = first; i <= last; i++)
        {
            var row = new Rectangle(Border, Border + i * RowHeight - _scroll, Width - 2 * Border - barSpace, RowHeight);
            bool sel = i == _selected;
            bool hov = i == _hover;
            if (sel || hov)
            {
                var hr = Rectangle.Inflate(row, -Theme.Px(3), -Theme.Px(2));
                Theme.FillRound(g, hr, Theme.Px(6), sel ? Theme.Mix(Fill, Theme.SecondaryContainer, Focused ? 1f : .75f) : Theme.SurfaceHigh);
            }
            var item = _items[i];
            if (DrawRow != null)
            {
                DrawRow(g, item, row, new RowState(sel, hov, i));
            }
            else
            {
                Color fg = ItemColor?.Invoke(item) ?? ForeColor;
                string text = ItemText?.Invoke(item) ?? item.ToString() ?? "";
                Theme.TextLeft(g, text, Font, Theme.Mirror(new Rectangle(row.X + Theme.Px(12), row.Y, row.Width - Theme.Px(20), row.Height), Width), fg);
            }
            if (Dividers && i < _items.Count - 1 && !sel && i + 1 != _selected)
                g.DrawLine(divider, row.X + Theme.Px(8), row.Bottom - 1, row.Right - Theme.Px(8), row.Bottom - 1);
        }
        if (_items.Count == 0 && !string.IsNullOrEmpty(EmptyText))
            Theme.Text(g, EmptyText, Theme.Small, Rectangle.Inflate(clip, -Theme.Px(12), -Theme.Px(8)), Theme.Outline,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        g.Clip = oldClip;

        if (MaxScroll > 0)
        {
            var thumb = ThumbRect;
            Theme.FillRound(g, thumb, thumb.Width / 2, _dragBar || _hoverBar ? Theme.Outline : Theme.SurfaceHighest);
        }
    }
}
