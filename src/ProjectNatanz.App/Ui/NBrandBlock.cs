namespace ProjectNatanz.App.Ui;

/// <summary>Hakkında kartındaki büyük logo + ad + sürüm bloğu.</summary>
internal sealed class NBrandBlock : Control
{
    private readonly string _name, _version, _tagline;

    public NBrandBlock(string name, string version, string tagline)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        _name = name;
        _version = version;
        _tagline = tagline;
    }

    public override Size GetPreferredSize(Size proposedSize) =>
        new(proposedSize.Width > 0 ? proposedSize.Width : Width, Theme.Px(64));

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var b = new SolidBrush(BackColor);
        e.Graphics.FillRectangle(b, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int s = Theme.Px(56);
        BrandMark.Paint(g, Theme.Mirror(new Rectangle(0, (Height - s) / 2, s, s), Width));
        int x = s + Theme.Px(16);
        var nameSize = Theme.Measure(_name, Theme.PageTitle);
        Theme.TextLeft(g, _name, Theme.PageTitle, Theme.Mirror(new Rectangle(x, Theme.Px(4), nameSize.Width + Theme.Px(4), nameSize.Height), Width), Theme.OnSurface);
        var vr = new Rectangle(x + nameSize.Width + Theme.Px(10), Theme.Px(4) + (nameSize.Height - Theme.Px(20)) / 2, Theme.Measure(_version, Theme.MonoSmall).Width + Theme.Px(16), Theme.Px(20));
        Theme.FillRound(g, Theme.Mirror(vr, Width), vr.Height / 2, Theme.SurfaceHigh, Theme.OutlineVariant);
        Theme.TextCenter(g, _version, Theme.MonoSmall, Theme.Mirror(vr, Width), Theme.Primary);
        Theme.TextLeft(g, _tagline, Theme.Body, Theme.Mirror(new Rectangle(x, Theme.Px(8) + nameSize.Height, Width - x, Theme.Px(22)), Width), Theme.OnSurfaceVariant);
    }
}
