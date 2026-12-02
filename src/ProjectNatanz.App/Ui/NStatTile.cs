namespace ProjectNatanz.App.Ui;

/// <summary>Panel sayfasındaki istatistik kutucuğu: etiket + ikon, büyük değer, alt bilgi.</summary>
internal sealed class NStatTile : NPanel
{
    private readonly string _glyph;
    private readonly Color _accent;
    private string _label = "", _value = "-", _sub = "";

    public NStatTile(string glyph, Color accent)
    {
        _glyph = glyph;
        _accent = accent;
        BackColor = Theme.Surface;
        Lay.Weight(this, 1, 200);
    }

    public string Label { get => _label; set { if (_label != value) { _label = value; Invalidate(); } } }
    public string Value { get => _value; set { if (_value != value) { _value = value; Invalidate(); } } }
    public string Sub { get => _sub; set { if (_sub != value) { _sub = value; Invalidate(); } } }

    public override Size GetPreferredSize(Size proposedSize) =>
        new(proposedSize.Width > 0 ? proposedSize.Width : Width, Theme.Px(108));

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using (var b = new SolidBrush(Parent?.BackColor ?? Theme.Background))
            e.Graphics.FillRectangle(b, ClientRectangle);
        Theme.FillRound(e.Graphics, new Rectangle(0, 0, Width, Height), Theme.Px(Theme.RadiusCard), Theme.Surface, Theme.OutlineVariant);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int pad = Theme.Px(16);
        int y = pad;
        int lh = Theme.Measure(_label, Theme.Label).Height;
        Theme.TextLeft(g, _label, Theme.Label, Theme.Mirror(new Rectangle(pad, y, Width - 2 * pad - Theme.Px(24), lh), Width), Theme.OnSurfaceVariant);
        Theme.Glyph(g, _glyph, Theme.Mirror(new Rectangle(Width - pad - Theme.Px(20), y - Theme.Px(1), Theme.Px(20), lh + Theme.Px(2)), Width), _accent);
        y += lh + Theme.Px(8);
        int vh = Theme.Measure(_value, Theme.TileValue).Height;
        Theme.TextLeft(g, _value, Theme.TileValue, Theme.Mirror(new Rectangle(pad, y, Width - 2 * pad, vh), Width), Theme.OnSurface);
        int sh = Theme.Measure(_sub, Theme.Small).Height;
        Theme.TextLeft(g, _sub, Theme.Small, Theme.Mirror(new Rectangle(pad, Height - pad - sh, Width - 2 * pad, sh), Width), Theme.OnSurfaceVariant);
    }
}
