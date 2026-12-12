namespace ProjectNatanz.App.Ui;

internal sealed record NavEntry(string Glyph, string Title);

/// <summary>
/// Daraltılabilir sol menü: marka başlığı, ikonlu gezinme öğeleri, altta dil seçici ve sürüm.
/// Daraltılınca yalnızca ikonlar kalır (ipucu ile başlık gösterilir).
/// </summary>
internal sealed class NSidebar : NPanel
{
    private readonly List<NavEntry> _items = new();
    private readonly NButton _collapse = new("", Glyphs.ChevronLeft, ButtonKind.Ghost) { IconOnly = true, Compact = true };
    private readonly ToolTip _tip = new() { OwnerDraw = true, InitialDelay = 250, ReshowDelay = 100 };
    private int _selected;
    private int _hover = -1;
    private bool _collapsed;
    private int _tipIndex = -1;

    public NSidebar(string brand, string tagline, string version)
    {
        Brand = brand;
        Tagline = tagline;
        Version = version;
        AutoHeight = false;
        BackColor = Theme.SurfaceLow;
        Language = new NSegmented(new[] { "TR", "EN", "AR" }, new[] { Theme.SurfaceHighest, Theme.SurfaceHighest, Theme.SurfaceHighest });
        Language.Font = Theme.SmallStrong;
        Controls.Add(_collapse);
        Controls.Add(Language);
        _collapse.Click += (_, _) => Collapsed = !Collapsed;
        _tip.Draw += (_, e) =>
        {
            Theme.FillRound(e.Graphics, e.Bounds, Theme.Px(4), Theme.SurfaceHighest, Theme.OutlineVariant);
            Theme.TextCenter(e.Graphics, e.ToolTipText ?? "", Theme.Label, e.Bounds, Theme.OnSurface);
        };
        _tip.Popup += (_, e) =>
        {
            var s = Theme.Measure(_tip.GetToolTip(this) ?? "", Theme.Label);
            e.ToolTipSize = new Size(s.Width + Theme.Px(16), s.Height + Theme.Px(10));
        };
        Cursor = Cursors.Default;
    }

    public string Brand { get; }
    public string Tagline { get; set; }
    public string Version { get; }
    public NSegmented Language { get; }
    public event EventHandler? SelectedIndexChanged;
    public event EventHandler? CollapsedChanged;

    public static int ExpandedWidth => Theme.Px(220);
    public static int CollapsedWidth => Theme.Px(64);

    public string CollapseTooltip { get; set; } = "";
    public string ExpandTooltip { get; set; } = "";

    public void AddItem(NavEntry entry)
    {
        _items.Add(entry);
        Invalidate();
    }

    public bool Collapsed
    {
        get => _collapsed;
        set
        {
            if (_collapsed == value) return;
            _collapsed = value;
            _collapse.Glyph = (value ^ Theme.Rtl) ? Glyphs.ChevronRight : Glyphs.ChevronLeft;
            Width = value ? CollapsedWidth : ExpandedWidth;
            Lay.SetShown(Language, !value);
            PerformLayout();
            Invalidate();
            CollapsedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public int SelectedIndex
    {
        get => _selected;
        set
        {
            if (value < 0 || value >= _items.Count || value == _selected) return;
            _selected = value;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private int HeaderH => Theme.Px(56);
    private int ItemH => Theme.Px(36);
    private int FooterH => _collapsed ? Theme.Px(40) : Theme.Px(84);

    private Rectangle ItemRect(int i)
    {
        int pad = Theme.Px(8);
        var r = new Rectangle(pad, HeaderH + pad + i * (ItemH + Theme.Px(3)), Width - 2 * pad, ItemH);
        return Theme.Mirror(r, Width);
    }

    protected override void Arrange()
    {
        int b = Theme.Px(28);
        var cr = _collapsed
            ? new Rectangle((Width - b) / 2, HeaderH + 0, b, b)
            : new Rectangle(Width - b - Theme.Px(12), (HeaderH - b) / 2, b, b);
        if (_collapsed)
        {
            // Daraltılmışken düğme menünün en altında, sürümün üstünde.
            cr = new Rectangle((Width - b) / 2, Height - FooterH - b - Theme.Px(6), b, b);
        }
        Place(_collapse, cr, Width);
        var lang = Language.GetPreferredSize(Size.Empty);
        int lw = Width - Theme.Px(24);
        Place(Language, new Rectangle(Theme.Px(12), Height - FooterH + Theme.Px(12), lw, lang.Height), Width);
        _tip.SetToolTip(_collapse, _collapsed ? ExpandTooltip : CollapseTooltip);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int idx = -1;
        for (int i = 0; i < _items.Count; i++)
            if (ItemRect(i).Contains(e.Location)) { idx = i; break; }
        if (idx != _hover)
        {
            _hover = idx;
            Cursor = idx >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
        if (_collapsed && idx != _tipIndex)
        {
            _tipIndex = idx;
            _tip.SetToolTip(this, idx >= 0 ? _items[idx].Title : "");
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = -1;
        _tipIndex = -1;
        _tip.SetToolTip(this, "");
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        for (int i = 0; i < _items.Count; i++)
            if (ItemRect(i).Contains(e.Location)) { SelectedIndex = i; break; }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using var line = new Pen(Theme.OutlineVariant);
        int edgeX = Theme.Rtl ? 0 : Width - 1;
        g.DrawLine(line, edgeX, 0, edgeX, Height);
        g.DrawLine(line, 0, HeaderH, Width, HeaderH);

        int logo = Theme.Px(26);
        var logoRect = _collapsed
            ? new Rectangle((Width - logo) / 2, (HeaderH - logo) / 2, logo, logo)
            : Theme.Mirror(new Rectangle(Theme.Px(14), (HeaderH - logo) / 2, logo, logo), Width);
        AppIcon.Paint(g, logoRect);
        if (!_collapsed)
        {
            var tr = Theme.Mirror(new Rectangle(Theme.Px(48), 0, Width - Theme.Px(48) - Theme.Px(44), HeaderH), Width);
            Theme.TextLeft(g, Brand, Theme.Brand, tr, Theme.OnSurface);
        }

        for (int i = 0; i < _items.Count; i++)
        {
            var r = ItemRect(i);
            bool sel = i == _selected;
            bool hov = i == _hover;
            if (sel)
            {
                Theme.FillRound(g, r, Theme.Px(Theme.Radius), Theme.SecondaryContainer);
                var bar = Theme.Mirror(new Rectangle(Theme.Px(12), r.Y + (r.Height - Theme.Px(16)) / 2, Theme.Px(3), Theme.Px(16)), Width);
                Theme.FillRound(g, bar, Theme.Px(2), Theme.Primary);
            }
            else if (hov)
            {
                Theme.FillRound(g, r, Theme.Px(Theme.Radius), Theme.SurfaceHigh);
            }
            Color fg = sel ? Theme.Primary : hov ? Theme.OnSurface : Theme.OnSurfaceVariant;
            if (_collapsed)
            {
                Theme.Glyph(g, _items[i].Glyph, r, fg);
            }
            else
            {
                var ir = Theme.Mirror(new Rectangle(Theme.Px(20), r.Y, Theme.Px(22), r.Height), Width);
                Theme.Glyph(g, _items[i].Glyph, ir, fg);
                var tr = Theme.Mirror(new Rectangle(Theme.Px(52), r.Y, Width - Theme.Px(64), r.Height), Width);
                Theme.TextLeft(g, _items[i].Title, Theme.LabelStrong, tr, sel ? Theme.Primary : hov ? Theme.OnSurface : Theme.OnSurfaceVariant);
            }
        }

        int fy = Height - FooterH;
        g.DrawLine(line, 0, fy, Width, fy);
        if (_collapsed)
        {
            Theme.TextCenter(g, Version, Theme.MonoSmall, new Rectangle(0, fy, Width, FooterH), Theme.OnSurfaceVariant);
        }
        else
        {
            int y = fy + Theme.Px(12) + Language.Height + Theme.Px(8);
            var row = new Rectangle(Theme.Px(14), y, Width - Theme.Px(28), Theme.Px(20));
            Theme.TextLeft(g, Tagline, Theme.Small, Theme.Mirror(row, Width), Theme.OnSurfaceVariant);
            Theme.Text(g, Version, Theme.MonoSmall, Theme.Mirror(row, Width), Theme.OnSurfaceVariant,
                (Theme.Rtl ? TextFormatFlags.Left : TextFormatFlags.Right) | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>Üst durum çubuğu: karakter + seviye, HP/MP mini çubuklar, 5 parçalı Berserk, bağlantı ve bot hapları, süre.</summary>
internal sealed class NStatusBar : Control
{
    private string _charName = "-";
    private string _level = "";
    private int _hp, _mp, _zerk;
    private string _conn = "", _bot = "", _uptime = "00:00:00";
    private Color _connColor = Theme.OnSurfaceVariant, _botColor = Theme.OnSurfaceVariant;

    public NStatusBar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Theme.SurfaceLow;
        Height = Theme.Px(56);
        ThemeCombo.BackColor = Theme.SurfaceLow;
        Controls.Add(ThemeCombo);
    }

    /// <summary>Tema seçici: palet simgesinin yanında seçili temayı gösteren açılır liste (MainForm doldurur).</summary>
    public NComboBox ThemeCombo { get; } = new(174) { Height = Theme.Px(28) };

    private int ThemeIconWidth => Theme.Px(24);
    private int ThemeButtonSpace => ThemeIconWidth + ThemeCombo.Width + Theme.Px(16);

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int pad = Theme.Px(Theme.PageMargin);
        var r = new Rectangle(Width - pad - ThemeCombo.Width, (Height - ThemeCombo.Height) / 2, ThemeCombo.Width, ThemeCombo.Height);
        ThemeCombo.Bounds = Theme.Mirror(r, Width);
    }

    public string HpLabel { get; set; } = "HP";
    public string MpLabel { get; set; } = "MP";
    public string ZerkLabel { get; set; } = "Zerk";

    private void Set<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Invalidate();
    }

    public string CharName { get => _charName; set => Set(ref _charName, value); }
    public string LevelText { get => _level; set => Set(ref _level, value); }
    public int Hp { get => _hp; set => Set(ref _hp, value); }
    public int Mp { get => _mp; set => Set(ref _mp, value); }
    public int Berserk { get => _zerk; set => Set(ref _zerk, value); }
    public string Uptime { get => _uptime; set => Set(ref _uptime, value); }

    public void SetConnection(string text, Color color)
    {
        Set(ref _conn, text);
        Set(ref _connColor, color);
    }

    public void SetBot(string text, Color color)
    {
        Set(ref _bot, text);
        Set(ref _botColor, color);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var b = new SolidBrush(BackColor);
        e.Graphics.FillRectangle(b, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var line = new Pen(Theme.OutlineVariant))
            g.DrawLine(line, 0, Height - 1, Width, Height - 1);

        int pad = Theme.Px(Theme.PageMargin);
        int midY = Height / 2;
        int pillH = Theme.Px(24);

        // ---- Sağ blok: bağlantı, bot, süre ----
        var upSize = Theme.Measure(_uptime, Theme.Mono);
        int upW = upSize.Width + Theme.Px(20);
        var connSize = NPill.Measure(_conn, Theme.SmallStrong);
        var botSize = NPill.Measure(_bot, Theme.SmallStrong);
        int connW = connSize.Width + Theme.Px(18);
        int botW = botSize.Width + Theme.Px(18);
        int right = Width - pad - ThemeButtonSpace;
        var upRect = new Rectangle(right - upW, midY - pillH / 2, upW, pillH);
        var botRect = new Rectangle(upRect.X - Theme.Px(10) - botW, midY - pillH / 2, botW, pillH);
        var connRect = new Rectangle(botRect.X - Theme.Px(10) - connW, midY - pillH / 2, connW, pillH);
        int rightBlockLeft = connRect.X - Theme.Px(20);

        var iconR = new Rectangle(Width - pad - ThemeCombo.Width - ThemeIconWidth, 0, ThemeIconWidth, Height);
        Theme.Glyph(g, Glyphs.Palette, Theme.Mirror(iconR, Width), Theme.OnSurfaceVariant);
        var mUp = Theme.Mirror(upRect, Width);
        Theme.FillRound(g, mUp, Theme.Px(6), Theme.SurfaceLowest, Theme.OutlineVariant);
        Theme.TextCenter(g, _uptime, Theme.Mono, mUp, Theme.OnSurface);
        NPill.Draw(g, Theme.Mirror(botRect, Width), _bot, _botColor, Theme.SmallStrong, Glyphs.Robot);
        NPill.Draw(g, Theme.Mirror(connRect, Width), _conn, _connColor, Theme.SmallStrong, Glyphs.Wifi);

        // ---- Sol blok ----
        int x = pad;
        var nameSize = Theme.Measure(_charName, Theme.CardTitle);
        int nameW = Math.Min(nameSize.Width + Theme.Px(4), Math.Max(Theme.Px(40), rightBlockLeft - x - Theme.Px(70)));
        Theme.TextLeft(g, _charName, Theme.CardTitle, Theme.Mirror(new Rectangle(x, 0, nameW, Height), Width), Theme.OnSurface);
        x += nameW + Theme.Px(8);
        if (!string.IsNullOrEmpty(_level))
        {
            int lw = Theme.Measure(_level, Theme.MonoSmall).Width + Theme.Px(16);
            if (x + lw < rightBlockLeft)
            {
                var lr = Theme.Mirror(new Rectangle(x, midY - Theme.Px(10), lw, Theme.Px(20)), Width);
                Theme.FillRound(g, lr, lr.Height / 2, Theme.SurfaceHigh, Theme.OutlineVariant);
                Theme.TextCenter(g, _level, Theme.MonoSmall, lr, Theme.Primary);
                x += lw;
            }
        }
        x += Theme.Px(20);

        int barBlock = Theme.Px(132);
        void MiniBar(string label, int value, Color color)
        {
            var lsz = Theme.Measure(label, Theme.SmallStrong);
            Theme.TextLeft(g, label, Theme.SmallStrong, Theme.Mirror(new Rectangle(x, 0, lsz.Width + Theme.Px(2), Height), Width), Theme.OnSurfaceVariant, false);
            var br = Theme.Mirror(new Rectangle(x + lsz.Width + Theme.Px(8), midY - Theme.Px(4), barBlock - lsz.Width - Theme.Px(8), Theme.Px(8)), Width);
            NBar.Draw(g, br, value, color);
            x += barBlock + Theme.Px(18);
        }

        if (x + barBlock < rightBlockLeft) MiniBar(HpLabel, _hp, Theme.Hp);
        if (x + barBlock < rightBlockLeft) MiniBar(MpLabel, _mp, Theme.Mp);
        var zsz = Theme.Measure(ZerkLabel, Theme.SmallStrong);
        int zerkW = zsz.Width + Theme.Px(8) + 5 * Theme.Px(12) + 4 * Theme.Px(4);
        if (x + zerkW < rightBlockLeft)
        {
            Theme.TextLeft(g, ZerkLabel, Theme.SmallStrong, Theme.Mirror(new Rectangle(x, 0, zsz.Width + Theme.Px(2), Height), Width), Theme.OnSurfaceVariant, false);
            var zr = new Rectangle(x + zsz.Width + Theme.Px(8), midY - Theme.Px(4), 5 * Theme.Px(12) + 4 * Theme.Px(4), Theme.Px(8));
            NSegmentBar.Draw(g, Theme.Mirror(zr, Width), _zerk, 5, Theme.Px(4));
        }
    }
}

/// <summary>Tepsi ve açılır menüleri tema renkleriyle çizer.</summary>
internal sealed class NMenuRenderer : ToolStripProfessionalRenderer
{
    public NMenuRenderer() : base(new Table()) { RoundedEdges = false; }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Theme.OnSurface : Theme.Disabled;
        e.TextFont = Theme.Label;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var r = e.ImageRectangle;
        Theme.Glyph(e.Graphics, Glyphs.Check, r, Theme.Primary, Theme.IconSmall);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var p = new Pen(Theme.OutlineVariant);
        e.Graphics.DrawRectangle(p, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
    }

    private sealed class Table : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Surface;
        public override Color MenuBorder => Theme.OutlineVariant;
        public override Color MenuItemBorder => Theme.SurfaceHighest;
        public override Color MenuItemSelected => Theme.SurfaceHigh;
        public override Color MenuItemSelectedGradientBegin => Theme.SurfaceHigh;
        public override Color MenuItemSelectedGradientEnd => Theme.SurfaceHigh;
        public override Color CheckBackground => Theme.Surface;
        public override Color CheckPressedBackground => Theme.Surface;
        public override Color CheckSelectedBackground => Theme.SurfaceHigh;
        public override Color ImageMarginGradientBegin => Theme.Surface;
        public override Color ImageMarginGradientMiddle => Theme.Surface;
        public override Color ImageMarginGradientEnd => Theme.Surface;
        public override Color SeparatorDark => Theme.OutlineVariant;
        public override Color SeparatorLight => Theme.Surface;
    }
}

/// <summary>Tema renklerinde onay / bilgi penceresi (MessageBox yerine).</summary>
internal sealed class NDialog : Form
{
    private static readonly Lazy<Icon?> DialogIcon = new(AppIcon.CreateWindowIcon);

    private NDialog(string title, string message, string okText, string? cancelText, ButtonKind okKind, Control? header = null, Control? body = null, int width = 380)
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Surface;
        Font = Theme.Body;
        ClientSize = new Size(Theme.Px(width), Theme.Px(150));
        Icon = DialogIcon.Value;

        var msg = new NLabel(message, Theme.Body) { Wrap = true };
        var ok = new NButton(okText, null, okKind);
        ok.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        var buttons = new NFlow { SpacingX = Theme.Px(8) };
        if (cancelText != null)
        {
            var cancel = new NButton(cancelText);
            cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
            buttons.Controls.Add(cancel);
        }
        buttons.Controls.Add(ok);

        var stack = new NStack { Dock = DockStyle.Fill, Padding = new Padding(Theme.Px(20)), BackColor = Theme.Surface, Spacing = Theme.Px(18) };
        if (header != null) stack.Controls.Add(header);
        stack.Controls.Add(body ?? msg);
        stack.Controls.Add(buttons.NoStretch());
        Controls.Add(stack);
        Shown += (_, _) => ok.Focus();
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
        };
        Load += (_, _) =>
        {
            int h = stack.GetPreferredSize(new Size(ClientSize.Width, 0)).Height;
            int max = Screen.FromControl(this).WorkingArea.Height - Theme.Px(80);
            ClientSize = new Size(ClientSize.Width, Math.Min(h, max));
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.ApplyDarkTitleBar(Handle);
    }

    public static bool Confirm(IWin32Window owner, string title, string message, string okText, string cancelText, bool danger = false)
    {
        using var d = new NDialog(title, message, okText, cancelText, danger ? ButtonKind.Danger : ButtonKind.Primary);
        return d.ShowDialog(owner) == DialogResult.OK;
    }

    /// <summary>Güncelleme sorusu: sürüm notları iki sütun (yatay) olarak gösterilir, düğmeler her zaman görünür kalır.</summary>
    public static bool ConfirmUpdate(IWin32Window owner, string title, string header, string notes, string footer, string okText, string cancelText)
    {
        var lines = notes.Split('\n').Where(l => l.Length > 0).ToList();
        int half = (lines.Count + 1) / 2;
        var body = new NStack { Spacing = Theme.Px(12) };
        body.Controls.Add(new NLabel(header, Theme.BodyBold) { Wrap = true });
        var cols = new NRow { Spacing = Theme.Px(20), EqualHeight = false };
        cols.Controls.Add(new NLabel(string.Join("\n", lines.Take(half)), Theme.Body) { Wrap = true }.Weight(1, 200));
        if (lines.Count > half)
            cols.Controls.Add(new NLabel(string.Join("\n", lines.Skip(half)), Theme.Body) { Wrap = true }.Weight(1, 200));
        body.Controls.Add(cols);
        body.Controls.Add(new NLabel(footer, Theme.Body) { Wrap = true });
        using var d = new NDialog(title, "", okText, cancelText, ButtonKind.Primary, null, body, 760);
        return d.ShowDialog(owner) == DialogResult.OK;
    }

    /// <summary>Logo + ad + sürüm başlıklı bilgi penceresi (güncelleme notları).</summary>
    public static void WhatsNew(IWin32Window owner, string name, string version, string tagline, string message, string okText)
    {
        using var d = new NDialog(name, message, okText, null, ButtonKind.Primary, new NBrandBlock(name, version, tagline));
        d.ShowDialog(owner);
    }

    public static void Info(IWin32Window owner, string title, string message, string okText)
    {
        using var d = new NDialog(title, message, okText, null, ButtonKind.Primary);
        d.ShowDialog(owner);
    }
}
