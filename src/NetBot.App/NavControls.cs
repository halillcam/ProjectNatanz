using System.Drawing.Drawing2D;

namespace NetBot.App;

/// <summary>phBot tarzı ikonlu dikey sol menü öğesi.</summary>
internal sealed record NavItem(string Glyph, string Title, Control Page)
{
    public override string ToString() => Title;
}

/// <summary>
/// phBot düzenindeki gibi ikonlu, koyu temalı, sahibi çizimli dikey gezinme listesi.
/// Seçili öğe buz mavisi degrade ile vurgulanır; beyaz parlama olmadan çift tamponlu çizilir.
/// </summary>
internal sealed class SroNavList : ListBox
{
    private static readonly Font GlyphFont = CreateGlyphFont();
    private int _hoverIndex = -1;

    public SroNavList()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 32;
        BorderStyle = BorderStyle.None;
        BackColor = DarkTheme.Surface;
        ForeColor = DarkTheme.Text;
        Font = DarkTheme.UiFont;
        IntegralHeight = false;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        DoubleBuffered = true;
    }

    private static Font CreateGlyphFont()
    {
        using var probe = new Font("Segoe MDL2 Assets", 12f);
        return probe.Name.Equals("Segoe MDL2 Assets", StringComparison.OrdinalIgnoreCase)
            ? new Font("Segoe MDL2 Assets", 12f)
            : new Font("Segoe UI Symbol", 11f);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int idx = IndexFromPoint(e.Location);
        if (idx != _hoverIndex)
        {
            int old = _hoverIndex;
            _hoverIndex = idx;
            if (old >= 0 && old < Items.Count) Invalidate(GetItemRectangle(old));
            if (idx >= 0) Invalidate(GetItemRectangle(idx));
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverIndex >= 0 && _hoverIndex < Items.Count)
            Invalidate(GetItemRectangle(_hoverIndex));
        _hoverIndex = -1;
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        using var b = new SolidBrush(DarkTheme.Surface);
        pevent.Graphics.FillRectangle(b, ClientRectangle);
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count) return;
        var g = e.Graphics;
        var r = e.Bounds;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        bool hover = e.Index == _hoverIndex;

        if (selected)
        {
            using var grad = new LinearGradientBrush(r, DarkTheme.TabActiveTop, DarkTheme.TabActiveBottom, LinearGradientMode.Vertical);
            g.FillRectangle(grad, r);
            using var edge = new SolidBrush(DarkTheme.TabActiveBorder);
            g.FillRectangle(edge, r.X, r.Y, 3, r.Height);
        }
        else
        {
            using var bg = new SolidBrush(hover ? DarkTheme.TabHoverTop : DarkTheme.Surface);
            g.FillRectangle(bg, r);
        }

        using (var sep = new Pen(DarkTheme.BorderSubtle))
            g.DrawLine(sep, r.Left + 8, r.Bottom - 1, r.Right - 8, r.Bottom - 1);

        if (Items[e.Index] is NavItem item)
        {
            var iconRect = new Rectangle(r.X + 10, r.Y, 26, r.Height);
            TextRenderer.DrawText(g, item.Glyph, GlyphFont, iconRect,
                selected ? Color.White : DarkTheme.GoldTitle,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            var textRect = new Rectangle(r.X + 42, r.Y, r.Width - 46, r.Height);
            TextRenderer.DrawText(g, item.Title, selected ? DarkTheme.BoldFont : DarkTheme.UiFont, textRect,
                selected ? Color.White : DarkTheme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}

/// <summary>Koyu temalı radyo düğmesi (Berserk Evet/Hayır seçimleri).</summary>
internal sealed class SroRadio : RadioButton
{
    public SroRadio()
    {
        AutoSize = true;
        ForeColor = DarkTheme.Text;
        BackColor = Color.Transparent;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.CheckedBackColor = DarkTheme.CheckTick;
        Margin = new Padding(6, 4, 6, 2);
    }
}
