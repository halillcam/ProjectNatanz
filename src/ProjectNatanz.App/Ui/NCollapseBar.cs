namespace ProjectNatanz.App.Ui;

/// <summary>İnce açılır/kapanır çubuk: ortada ok + etiket; tıklayınca <see cref="ExpandedChanged"/> tetiklenir.</summary>
internal sealed class NCollapseBar : NControl
{
    private readonly string _text;
    private bool _expanded;

    public NCollapseBar(string text, bool expanded = false)
    {
        _text = text;
        _expanded = expanded;
        Font = Theme.LabelStrong;
    }

    public event EventHandler? ExpandedChanged;

    public bool Expanded
    {
        get => _expanded;
        set
        {
            if (_expanded == value) return;
            _expanded = value;
            Invalidate();
            ExpandedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public override Size GetPreferredSize(Size proposedSize) =>
        new(proposedSize.Width > 0 ? proposedSize.Width : Width, Theme.Px(30));

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Expanded = !Expanded;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = new Rectangle(0, 0, Width, Height);
        var bg = Hovered ? Theme.SurfaceHigh : Theme.Surface;
        Theme.FillRound(g, r, Theme.Px(Theme.Radius), bg, Hovered ? Theme.Primary : Theme.OutlineVariant);

        int textW = Theme.Measure(_text, Theme.LabelStrong).Width;
        int icon = Theme.Px(18);
        int total = icon + Theme.Px(6) + textW;
        int x = Math.Max(Theme.Px(8), (Width - total) / 2);
        var color = Hovered ? Theme.Primary : Theme.OnSurfaceVariant;
        Theme.Glyph(g, _expanded ? Glyphs.ChevronUp : Glyphs.ChevronDown,
            Theme.Mirror(new Rectangle(x, 0, icon, Height), Width), color, Theme.IconSmall);
        Theme.TextLeft(g, _text, Theme.LabelStrong,
            Theme.Mirror(new Rectangle(x + icon + Theme.Px(6), 0, textW + Theme.Px(4), Height), Width), color);
    }
}
