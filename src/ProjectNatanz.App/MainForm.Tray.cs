using ProjectNatanz.App.Ui;

namespace ProjectNatanz.App;

/// <summary>Sistem tepsisi, bot / client penceresini gizleme ve pencere başlığı.</summary>
public sealed partial class MainForm
{
    // Sistem tepsisi: gizli durum yalnızca tepsiden "Botu Göster" / çift tıkla kaldırılır.
    private readonly NotifyIcon _trayIcon;
    private readonly ToolStripMenuItem _trayToggleBot = new(L.T("tray.hideBot"));
    private readonly ToolStripMenuItem _trayToggleClient = new(L.T("tray.hideClient"));
    private bool _isBotHidden;
    private Icon? _trayIconImage;

    private NotifyIcon BuildTrayIcon()
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new NMenuRenderer(),
            BackColor = Theme.Surface,
            ForeColor = Theme.OnSurface,
        };
        _trayToggleBot.Click += (_, _) => { if (_isBotHidden) ShowBotWindow(); else HideBotWindow(); };
        _trayToggleClient.Click += (_, _) => ToggleClientVisibility();
        var exitItem = new ToolStripMenuItem(L.T("tray.exit"));
        exitItem.Click += (_, _) => { _isBotHidden = false; Close(); };

        menu.Items.Add(_trayToggleBot);
        menu.Items.Add(_trayToggleClient);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _trayIconImage = AppIcon.CreateIcon(SystemInformation.SmallIconSize);
        var tray = new NotifyIcon
        {
            Icon = _trayIconImage ?? _appIcon ?? Icon ?? SystemIcons.Application,
            Text = AppTitle,
            ContextMenuStrip = menu,
            Visible = true,
        };
        tray.DoubleClick += (_, _) => ShowBotWindow();
        return tray;
    }

    private void HideBotWindow()
    {
        // ShowInTaskbar değiştirilmez: bu özellik pencere tutamacını yeniden oluşturup formu kendiliğinden geri gösterebiliyordu.
        _isBotHidden = true;
        _trayToggleBot.Text = L.T("tray.showBot");
        _trayToggleBot.Checked = true;
        Hide();
    }

    private void ShowBotWindow()
    {
        _isBotHidden = false;
        _trayToggleBot.Text = L.T("tray.hideBot");
        _trayToggleBot.Checked = false;
        Show();
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
        Activate();
        _entitiesDirty = _inventoryDirty = _skillsDirty = true;
    }

    private void ToggleClientVisibility()
    {
        bool hidden = _clientWindow.Toggle(AppendLog);
        _trayToggleClient.Checked = hidden;
        _trayToggleClient.Text = hidden ? L.T("tray.showClient") : L.T("tray.hideClient");
        _clientHideButton.Text = hidden ? L.T("act.showClient") : L.T("act.hideClient");
        _clientHideButton.Glyph = hidden ? Glyphs.View : Glyphs.Hide;
    }

    private void RefreshBotControls(bool running)
    {
        _botStartButton.Enabled = !running;
        _botStopButton.Enabled = running;
        if (running && _botStartedAt == null) _botStartedAt = DateTime.Now;
        if (!running) _botStartedAt = null;
        _statusBar.SetBot(running ? L.T("bot.running") : L.T("bot.stopped"), running ? Theme.Success : Theme.Error);
        UpdateTitle();
    }

    private void UpdateTitle()
    {
        string nick = string.IsNullOrEmpty(_game.Me.Name) ? "N/A" : _game.Me.Name;
        string text = $"{AppTitle} - {nick} - {_connectionText}";
        if (Text != text) Text = text;
        _trayIcon.Text = text.Length > 63 ? text[..63] : text;
    }
}
