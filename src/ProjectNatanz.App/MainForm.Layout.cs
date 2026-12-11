using ProjectNatanz.App.Ui;

namespace ProjectNatanz.App;

/// <summary>Kabuk düzeni: sol menü + üst durum çubuğu + sayfa alanı + alt dock.</summary>
public sealed partial class MainForm
{
    private void BuildLayout()
    {
        var pages = new List<(NavEntry Nav, Control Page)>
        {
            (new(Glyphs.Dashboard, L.T("nav.dashboard")), BuildStatsPage()),
            (new(Glyphs.Connection, L.T("nav.connection")), BuildConnectionPage()),
            (new(Glyphs.Shield, L.T("nav.protection")), BuildProtectionPage()),
            (new(Glyphs.Attack, L.T("nav.attack")), BuildAttackPage()),
            (new(Glyphs.Pickup, L.T("nav.pickup")), BuildPickupPage()),
            (new(Glyphs.Star, L.T("nav.unique")), BuildUniquePage()),
            (new(Glyphs.Party, L.T("nav.party")), BuildPartyPage()),
            (new(Glyphs.Heart, L.T("nav.res")), BuildResPage()),
#if !NO_TARGET_SUPPORT
            (new(Glyphs.Target, L.T("nav.target")), BuildTargetBotPage()),
            (new(Glyphs.SmartTarget, L.T("nav.smartTarget")), BuildSmartTargetPage()),
#endif
            (new(Glyphs.Chat, L.T("nav.chat")), BuildChatPage()),
            (new(Glyphs.Alert, L.T("nav.sounds")), BuildSoundPage()),
            (new(Glyphs.Extra, L.T("nav.extra")), BuildExtraPage()),
            (new(Glyphs.Settings, L.T("nav.settings")), BuildSettingsPage()),
        };

        _chatPageIndex = pages.FindIndex(p => p.Nav.Glyph == Glyphs.Chat);
        foreach (var (nav, page) in pages)
        {
            var host = new NScrollHost { BackColor = Theme.Background, Padding = Padding.Empty };
            host.Content = page;
            host.Visible = false;
            _pages.Add(host);
            _pageHost.Controls.Add(host);
            _sidebar.AddItem(nav);
        }

        _sidebar.Dock = Theme.Rtl ? DockStyle.Right : DockStyle.Left;
        _sidebar.Width = NSidebar.ExpandedWidth;
        _sidebar.CollapseTooltip = L.T("nav.collapse");
        _sidebar.ExpandTooltip = L.T("nav.expand");
        BindLanguageSelector(_sidebar.Language);
        _sidebar.SelectedIndexChanged += (_, _) => ShowPage(_sidebar.SelectedIndex);
        _sidebar.CollapsedChanged += (_, _) => _sidebarCollapsedToggle?.Invoke();

        _statusBar.HpLabel = L.T("status.hp");
        _statusBar.MpLabel = L.T("status.mp");
        _statusBar.ZerkLabel = L.T("status.zerk");

        int startPage = 0;
        var args = Environment.GetCommandLineArgs();
        int pageArg = Array.IndexOf(args, "--page");
        if (pageArg >= 0 && pageArg + 1 < args.Length && int.TryParse(args[pageArg + 1], out int pg))
            startPage = Math.Clamp(pg, 0, pages.Count - 1);
        if (args.Contains("--collapsed")) _sidebar.Collapsed = true;

        var main = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        main.Controls.Add(_pageHost);
        main.Controls.Add(BuildBottomDock());
        main.Controls.Add(_statusBar);

        Controls.Add(main);
        Controls.Add(_sidebar);

        _sidebar.SelectedIndex = startPage;
        ShowPage(startPage);
    }

    private Action? _sidebarCollapsedToggle;

    private void ShowPage(int index)
    {
        if (index < 0 || index >= _pages.Count) return;
        _pageHost.SuspendLayout();
        for (int i = 0; i < _pages.Count; i++)
            _pages[i].Visible = i == index;
        _pageHost.ResumeLayout(true);
        _pages[index].PerformLayout();
        if (index == _chatPageIndex) _chatList.Invalidate();
    }

    private Control BuildBottomDock()
    {
        var dock = new NRow
        {
            Dock = DockStyle.Bottom,
            Height = Theme.Px(212),
            BackColor = Theme.SurfaceLow,
            Padding = new Padding(Theme.Px(12)),
            Spacing = Theme.Px(12),
            FillHeight = true,
            AutoHeight = false,
        };
        dock.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.OutlineVariant);
            e.Graphics.DrawLine(pen, 0, 0, dock.Width, 0);
        };

        // ---- Log ----
        var toolbar = new NFlow { SpacingX = Theme.Px(6) };
        string[] chipKeys = { "log.all", "log.warning", "log.alarm", "log.network" };
        Color[] chipColors = { Theme.Primary, Theme.Warning, Theme.Error, Theme.Network };
        for (int i = 0; i < chipKeys.Length; i++)
        {
            int idx = i;
            var chip = new NChip(L.T(chipKeys[i]), chipColors[i], i == 0) { AutoCheck = false };
            chip.Click += (_, _) =>
            {
                _logFilter = idx;
                for (int j = 0; j < _logChips.Count; j++) _logChips[j].Checked = j == idx;
                RebuildLogView();
            };
            _logChips.Add(chip);
            toolbar.Controls.Add(chip);
        }
        toolbar.Controls.Add(new NLabel("").Fill(10));
        _logSearch.TextChanged += (_, _) => RebuildLogView();
        toolbar.Controls.Add(_logSearch);
        var clearLog = new NButton(L.T("log.clear"), Glyphs.Clear) { Compact = true };
        clearLog.Click += (_, _) =>
        {
            _logEntries.Clear();
            _log.Clear();
        };
        toolbar.Controls.Add(clearLog);

        _log.RowHeight = Theme.Px(19);
        _log.DrawRow = DrawLogRow;
        _log.ContextMenuStrip = BuildCopyMenu(_log, o => FormatLog((LogEntry)o));
        _log.KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.C && _log.SelectedItem is LogEntry le)
                Clipboard.SetText(FormatLog(le));
        };

        var logPanel = new NFillLast { Spacing = Theme.Px(8), MinFillHeight = Theme.Px(60) };
        logPanel.Controls.Add(toolbar);
        logPanel.Controls.Add(_log);
        logPanel.Weight(2.1f, 380);

        // ---- Aksiyonlar ----
        var actions = new NStack { Spacing = Theme.Px(6) };
        actions.Controls.Add(ButtonRow(_clientStartButton, _clientKillButton));
        actions.Controls.Add(ButtonRow(_clientHideButton, _townButton));
        actions.Controls.Add(ButtonRow(_botStartButton, _botStopButton));
        actions.Controls.Add(ButtonRow(_saveSettingsButton));
        actions.Weight(1f, 280);

        _clientStartButton.Click += (_, _) => StartBot();
        _botStartButton.Click += (_, _) => _engine.StartAutomation();
        _botStopButton.Click += (_, _) => _engine.StopAutomation();
        _clientKillButton.Click += (_, _) =>
        {
            if (!NDialog.Confirm(this, AppTitle, L.T("dlg.killClient"), L.T("dlg.yes"), L.T("dlg.no"), danger: true))
                return;
            _autoLogin.Cancel();
            _clientWindow.Kill(AppendLog);
        };
        _clientHideButton.Click += (_, _) => ToggleClientVisibility();
        _townButton.Click += (_, _) =>
        {
            if (_proxy?.Agent == null) { AppendLog(L.T("log.townNotConnected")); return; }
            _townLoop.UseReturnScroll();
        };
        _saveSettingsButton.Click += (_, _) => SaveSettings(manual: true);

        dock.Controls.Add(logPanel);
        dock.Controls.Add(actions);
        return dock;
    }

    private static NRow ButtonRow(params Control[] buttons)
    {
        var row = new NRow { Spacing = Theme.Px(6) };
        foreach (var b in buttons) row.Controls.Add(b.Weight(1f, 60));
        return row;
    }

    private ContextMenuStrip BuildCopyMenu(NListView list, Func<object, string> format)
    {
        var menu = new ContextMenuStrip { Renderer = new NMenuRenderer(), BackColor = Theme.Surface, ForeColor = Theme.OnSurface };
        var copy = new ToolStripMenuItem(L.T("menu.copy"));
        copy.Click += (_, _) => { if (list.SelectedItem is { } o) Clipboard.SetText(format(o)); };
        var copyAll = new ToolStripMenuItem(L.T("menu.copyAll"));
        copyAll.Click += (_, _) =>
        {
            if (list.Count == 0) return;
            Clipboard.SetText(string.Join(Environment.NewLine, list.Items.Select(format)));
        };
        menu.Items.Add(copy);
        menu.Items.Add(copyAll);
        menu.Opening += (_, _) => copy.Enabled = list.SelectedItem != null;
        return menu;
    }
}
