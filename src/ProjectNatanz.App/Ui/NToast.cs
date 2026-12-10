namespace ProjectNatanz.App.Ui;

/// <summary>Pencerenin sağ üstünde birkaç saniye görünen bildirim kutusu; tıklayınca kapanır.</summary>
internal sealed class NToast : Control
{
    private const int LifetimeMs = 10_000;

    private readonly string _title;
    private readonly string _message;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = LifetimeMs };

    public NToast(string title, string message)
    {
        _title = title;
        _message = message;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Size = new Size(Theme.Px(320), Theme.Px(62));
        BackColor = Theme.Background;
        Cursor = Cursors.Hand;
        _timer.Tick += (_, _) => Dismiss();
        _timer.Start();
        Click += (_, _) => Dismiss();
    }

    public event Action<NToast>? Dismissed;

    private void Dismiss()
    {
        _timer.Stop();
        Dismissed?.Invoke(this);
        Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.FillRound(g, new Rectangle(0, 0, Width, Height), Theme.Px(Theme.Radius), Theme.SurfaceHigh, Theme.Primary);
        Theme.Glyph(g, Glyphs.Alert, Theme.Mirror(new Rectangle(Theme.Px(10), 0, Theme.Px(24), Height), Width), Theme.Primary);
        var title = new Rectangle(Theme.Px(44), Theme.Px(10), Width - Theme.Px(56), Theme.Px(20));
        var body = new Rectangle(Theme.Px(44), Theme.Px(32), Width - Theme.Px(56), Theme.Px(20));
        Theme.TextLeft(g, _title, Theme.LabelStrong, Theme.Mirror(title, Width), Theme.OnSurface);
        Theme.TextLeft(g, _message, Theme.Body, Theme.Mirror(body, Width), Theme.OnSurfaceVariant);
    }
}
