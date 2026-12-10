using ProjectNatanz.App.Ui;
using ProjectNatanz.Core.Modules;
using ProjectNatanz.Core.Platform;

namespace ProjectNatanz.App;

/// <summary>Target Bot sayfası (master tabanlı hedef alma; eski adıyla Target Support).</summary>
public sealed partial class MainForm
{
    private readonly NLabel _targetNearbyHeader = SectionLabel(L.F("party.nearby", 0));
    private readonly NListView _partyList = new() { VisibleRows = 8, RowHeight = Theme.Px(28), EmptyText = L.T("party.noParty") };
    private readonly NListView _targetNearbyList = new() { VisibleRows = 8, RowHeight = Theme.Px(28), EmptyText = L.T("party.noPlayers") };
    private readonly NTextBox _targetMasterInput = new("", L.T("ts.manualNick"));
    private readonly NLabel _primaryLabel = new("", Theme.LabelStrong);
    private readonly NLabel _backupLabel = new("", Theme.LabelStrong);
    private readonly NPill _activeMasterPill = new("-", Theme.OnSurfaceVariant);
    private readonly NLabel _lastTargetLabel = new("", Theme.Label);
    private readonly NLabel _hotkeyStatusLabel = new("", Theme.LabelStrong, Theme.Primary) { Wrap = true };
    private readonly NHotkeyBox _hotkeyBox = new();
    private readonly NComboBox _hotkeyModeCombo = new(220);
    private NToggle? _targetSupportEnabledCheck;

    private Control BuildTargetBotPage()
    {
        var t = _settings.TargetSupport;
        var page = NewPage(L.T("ts.title"), L.T("ts.subtitle"));

        _partyList.SelectedIndexChanged += (_, _) =>
        {
            if (_partyList.SelectedItem is string n) _targetMasterInput.Text = n;
        };
        _targetNearbyList.SelectedIndexChanged += (_, _) =>
        {
            if (_targetNearbyList.SelectedItem is string n) _targetMasterInput.Text = n;
        };

        var setPrimary = new NButton(L.T("ts.setPrimary"), null, ButtonKind.Primary) { Compact = true };
        setPrimary.Click += (_, _) =>
        {
            string n = SelectedTargetCandidate();
            if (n == "") return;
            t.PrimaryMaster = n;
            RefreshTargetMasters();
            _targetSupport.RefreshMasterState();
            AutoSaveSettings();
        };
        var setBackup = new NButton(L.T("ts.setBackup"), null) { Compact = true };
        setBackup.Click += (_, _) =>
        {
            string n = SelectedTargetCandidate();
            if (n == "") return;
            t.BackupMaster = n;
            RefreshTargetMasters();
            _targetSupport.RefreshMasterState();
            AutoSaveSettings();
        };
        var clear = new NButton(L.T("ts.clear"), Glyphs.Clear, ButtonKind.DangerOutline) { Compact = true };
        clear.Click += (_, _) =>
        {
            t.PrimaryMaster = "";
            t.BackupMaster = "";
            _targetMasterInput.Text = "";
            RefreshTargetMasters();
            _targetSupport.RefreshMasterState();
            AutoSaveSettings();
        };

        _hotkeyBox.KeyCaptured += (_, e) =>
        {
            if (e.KeyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LControlKey or Keys.RControlKey or Keys.LShiftKey or Keys.RShiftKey or Keys.LMenu or Keys.RMenu)
                return;
            if (e.KeyCode == Keys.Escape)
            {
                SetTargetHotkey("");
                return;
            }
            string spec = FormatKeyEvent(e);
            if (GlobalHotkeyMonitor.TryParse(spec, out var parsed))
                SetTargetHotkey(parsed.DisplayText);
        };
        _hotkeyBox.MouseDown += (_, e) =>
        {
            string? mouseKey = e.Button switch
            {
                MouseButtons.XButton1 => "XButton1",
                MouseButtons.XButton2 => "XButton2",
                MouseButtons.Middle => "MButton",
                _ => null,
            };
            if (mouseKey == null) return;
            var mods = Control.ModifierKeys;
            var parts = new List<string>(4);
            if ((mods & Keys.Control) != 0) parts.Add("Ctrl");
            if ((mods & Keys.Alt) != 0) parts.Add("Alt");
            if ((mods & Keys.Shift) != 0) parts.Add("Shift");
            parts.Add(mouseKey);
            SetTargetHotkey(string.Join("+", parts));
        };

        _hotkeyModeCombo.SetItems(new object[] { L.T("ts.modeHold"), L.T("ts.modeToggle"), L.T("ts.modePress") }, 0);
        _hotkeyModeCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            t.HotkeyMode = _hotkeyModeCombo.SelectedIndex switch
            {
                1 => "Toggle",
                2 => "Press",
                _ => "Hold",
            };
            _targetSupport.NotifyHotkeyConfigChanged();
            AutoSaveSettings();
        };

        var clearHotkeyBtn = new NButton(L.T("ts.clearKey"), Glyphs.Clear);
        clearHotkeyBtn.Click += (_, _) => SetTargetHotkey("");
        RefreshHotkeyUi();

        var setCard = new NCard(L.T("ts.settingsCard"));
        _targetSupportEnabledCheck = Check(L.T("ts.enabled"), () => t.Enabled, v => { t.Enabled = v; _targetSupport.RefreshMasterState(); });
        setCard.Header.Controls.Add(_targetSupportEnabledCheck);
        setCard.Add(FlowRow(
            Check(L.T("ts.playersOnly"), () => t.PlayersOnly, v => t.PlayersOnly = v),
            Check(L.T("ts.returnPrimary"), () => t.ReturnToPrimaryWhenAlive, v => { t.ReturnToPrimaryWhenAlive = v; _targetSupport.RefreshMasterState(); })));
        var range = new NRow { EqualHeight = false, Spacing = Theme.Px(12) };
        range.Controls.Add(Field(L.T("ts.range"), Number(() => t.MaxRangeMeters, TargetSupportRange.MinMeters, TargetSupportRange.MaxMeters, v => t.MaxRangeMeters = v, "m"), false).Weight(1, 130));
        range.Controls.Add(Field(" ", Check(L.T("ts.unlimitedRange"), () => t.UnlimitedRange, v => t.UnlimitedRange = v), false).Weight(2, 260));
        setCard.Add(range);
        setCard.Add(Hint(L.T("ts.instantHint")));
        var hk = new NRow { EqualHeight = false, Spacing = Theme.Px(12) };
        hk.Controls.Add(Field(L.T("ts.hotkey"), FlowRow(_hotkeyBox, clearHotkeyBtn)).Weight(1.3f, 300));
        hk.Controls.Add(Field(L.T("ts.mode"), _hotkeyModeCombo, false).Weight(1, 220));
        setCard.Add(hk);
        var delay = new NRow { EqualHeight = false, Spacing = Theme.Px(12) };
        delay.Controls.Add(Field(L.T("ts.delayMin"), Number(() => t.KeyDelayMinMs, 0, 2000, v => { t.KeyDelayMinMs = v; if (t.KeyDelayMaxMs < v) t.KeyDelayMaxMs = v; }, "ms"), false).Weight(1, 150));
        delay.Controls.Add(Field(L.T("ts.delayMax"), Number(() => t.KeyDelayMaxMs, 0, 2000, v => t.KeyDelayMaxMs = Math.Max(v, t.KeyDelayMinMs), "ms"), false).Weight(1, 150));
        delay.Controls.Add(new NLabel("").Weight(2, 100));
        setCard.Add(delay);
        setCard.Add(Hint(L.T("ts.hotkeyHint")));

        var masterCard = new NCard(L.T("ts.masterCard"));
        var status = new NBox(Theme.SurfaceLow, 14);
        status.Add(_primaryLabel, _backupLabel);
        status.Add(Field(L.T("ts.manualNickLabel"), _targetMasterInput));
        status.Add(FlowRow(setPrimary, setBackup, clear));
        status.Add(FlowRow(Lbl(L.T("ts.activeMaster")), _activeMasterPill));
        status.Add(_lastTargetLabel, _hotkeyStatusLabel);
        var mrow = new NRow { EqualHeight = false };
        mrow.Controls.Add(ListColumn(SectionLabel(L.T("ts.partyMembers")), _partyList).Weight(1, 170));
        mrow.Controls.Add(ListColumn(_targetNearbyHeader, _targetNearbyList).Weight(1, 170));
        mrow.Controls.Add(status.Weight(1.25f, 260));
        masterCard.Add(mrow);

        WithInfo(setCard, "targetBot");
        WithInfo(masterCard, "targetMasters");
        page.Controls.Add(setCard);
        page.Controls.Add(masterCard);
        return page;
    }

    private void SetTargetHotkey(string spec)
    {
        _settings.TargetSupport.Hotkey = spec;
        RefreshHotkeyUi();
        _targetSupport.NotifyHotkeyConfigChanged();
        AutoSaveSettings();
        AppendLog(string.IsNullOrEmpty(spec)
            ? L.T("log.hotkeyCleared")
            : L.F("log.hotkeySet", spec, _settings.TargetSupport.HotkeyMode));
    }

    private void RefreshHotkeyUi()
    {
        var t = _settings.TargetSupport;
        _hotkeyBox.Text = string.IsNullOrWhiteSpace(t.Hotkey) ? L.T("ts.clickToAssign") : t.Hotkey;
        string mode = (t.HotkeyMode ?? "Hold").Trim();
        int idx = mode.Equals("Toggle", StringComparison.OrdinalIgnoreCase) ? 1
                : mode.Equals("Press", StringComparison.OrdinalIgnoreCase) ? 2
                : 0;
        if (_hotkeyModeCombo.Items.Count > idx)
            _hotkeyModeCombo.SelectedIndex = idx;
    }

    private static string FormatKeyEvent(KeyEventArgs e)
    {
        var parts = new List<string>(4);
        if (e.Control) parts.Add("Ctrl");
        if (e.Alt) parts.Add("Alt");
        if (e.Shift) parts.Add("Shift");
        string keyName = e.KeyCode switch
        {
            >= Keys.D0 and <= Keys.D9 => ((char)('0' + (e.KeyCode - Keys.D0))).ToString(),
            _ => e.KeyCode.ToString(),
        };
        parts.Add(keyName);
        return string.Join("+", parts);
    }

    private string SelectedTargetCandidate()
    {
        if (!string.IsNullOrWhiteSpace(_targetMasterInput.Text))
            return _targetMasterInput.Text.Trim();
        if (_partyList.SelectedItem is string p) return p;
        if (_targetNearbyList.SelectedItem is string n) return n;
        return "";
    }

    private void RefreshTargetSupportStatus(TargetSupportStatus status)
    {
        string masterText = string.IsNullOrEmpty(status.ActiveMasterName) ? "-" : status.ActiveMasterName;
        _activeMasterPill.Text = $"{masterText} ({status.MasterStatusText})";
        _activeMasterPill.Accent = status.UsingBackup
            ? Theme.Warning
            : status.MasterStatusText.StartsWith("CANLI", StringComparison.Ordinal)
                ? Theme.Success
                : Theme.Error;
        _lastTargetLabel.Text = status.LastTargetName == "-"
            ? L.F("ts.lastTarget", "-")
            : L.F("ts.lastTarget", $"{status.LastTargetName} ({status.LastTargetKind})");
        _hotkeyStatusLabel.Text = string.IsNullOrEmpty(status.HotkeyStateText) ? L.T("ts.hotkeyNone") : status.HotkeyStateText;
    }

    private void RefreshTargetMasters()
    {
        var t = _settings.TargetSupport;
        _primaryLabel.Text = L.F("ts.primary", t.PrimaryMaster == "" ? "-" : t.PrimaryMaster);
        _backupLabel.Text = L.F("ts.backup", t.BackupMaster == "" ? "-" : t.BackupMaster);
    }

    private void StopTargetSupportFromGmRadar()
    {
        bool wasEnabledOrRunning = _settings.TargetSupport.Enabled;
        _settings.TargetSupport.Enabled = false;
        _targetSupport.Stop();

        RunOnUi(() =>
        {
            _suppressAutoSave = true;
            try
            {
                if (_targetSupportEnabledCheck != null)
                    _targetSupportEnabledCheck.Checked = false;
            }
            finally
            {
                _suppressAutoSave = false;
            }
            RefreshTargetSupportStatus(_targetSupport.CurrentStatus);
        });

        if (wasEnabledOrRunning)
            AppendLog(L.T("log.gmStoppedTs"));
    }
}
