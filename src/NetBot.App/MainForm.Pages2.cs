using System.Diagnostics;
using NetBot.App.Ui;
using NetBot.Core.Config;
using NetBot.Core.Game;
using NetBot.Core.Launch;

namespace NetBot.App;

public sealed partial class MainForm
{
    private const int ChatPageIndex = 7;
    private const int MaxChatEntries = 3000;
    private const string SoundFilter = "Ses Dosyaları (*.wav;*.mp3)|*.wav;*.mp3|WAV|*.wav|MP3|*.mp3|*.*|*.*";

    // ---- Ses & Uyarılar / GM ----
    private readonly NTextBox _gmWhitelistBox = new();
    private readonly NListView _gmWatchList = new() { VisibleRows = 5, RowHeight = Theme.Px(28), EmptyText = L.T("snd.watchEmpty") };
    private readonly NTextBox _gmWatchInput = new("", L.T("snd.watchInput"));

    // ---- Parti & CMD ----
    private readonly NLabel _partyNearbyHeader = SectionLabel(L.F("party.nearby", 0));
    private readonly NListView _nearbyPlayersList = new() { VisibleRows = 8, RowHeight = Theme.Px(28), EmptyText = L.T("party.noPlayers") };
    private readonly NListView _partyCmdList = new() { VisibleRows = 8, RowHeight = Theme.Px(28), EmptyText = L.T("party.noParty") };
    private readonly NListView _commandersList = new() { VisibleRows = 8, RowHeight = Theme.Px(28), EmptyText = L.T("party.noCommanders") };
    private readonly NTextBox _commanderInput = new("", L.T("party.nickInput"));
    private readonly NComboBox _resSkillCombo = new(380);

    // ---- Target Support ----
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

    // ---- Sohbet ----
    private enum ChatFilter { General, Pm, Party, Global, Guild, Union }
    private sealed record ChatEntry(DateTime Time, ChatFilter Filter, ChatChannel Channel, string Sender, string Text);
    private readonly List<ChatEntry> _chatEntries = new();
    private readonly NListView _chatList = new() { Dividers = false, StickToBottom = true, EmptyText = L.T("chat.empty") };
    private readonly NTextBox _chatSearch = new("", L.T("chat.search"), Glyphs.Search) { Width = Theme.Px(220) };
    private readonly Dictionary<ChatFilter, NChip> _chatChips = new();
    private readonly NLabel _chatCount = new("", Theme.Small, Theme.OnSurfaceVariant);

    // ---- Ayarlar ----
    private readonly NLabel _settingsPathLabel = new("", Theme.Mono, Theme.OnSurface) { Wrap = true };
    private readonly NLabel _profilePathLabel = new("", Theme.Mono, Theme.OnSurface) { Wrap = true };

    // =====================================================================
    // 5. Parti & CMD + Otomatik Res
    // =====================================================================
    private Control BuildPartyPage()
    {
        var c = _settings.PartyCommand;
        var page = NewPage(L.T("party.title"), L.T("party.subtitle"));

        _nearbyPlayersList.SelectedIndexChanged += (_, _) =>
        {
            if (_nearbyPlayersList.SelectedItem is string name) _commanderInput.Text = name;
        };
        _nearbyPlayersList.ItemActivated += (_, _) => AddCommanderFromName(_nearbyPlayersList.SelectedItem as string);
        _partyCmdList.SelectedIndexChanged += (_, _) =>
        {
            if (_partyCmdList.SelectedItem is string name) _commanderInput.Text = name;
        };
        _partyCmdList.ItemActivated += (_, _) => AddCommanderFromName(_partyCmdList.SelectedItem as string);

        var addBtn = new NButton(L.T("party.addCommander"), Glyphs.Add, ButtonKind.Primary);
        addBtn.Click += (_, _) => AddCommanderFromName(_commanderInput.Text);
        var removeBtn = new NButton(L.T("party.removeCommander"), Glyphs.Delete, ButtonKind.DangerOutline);
        removeBtn.Click += (_, _) => RemoveSelectedCommander();
        _commandersList.ItemActivated += (_, _) => RemoveSelectedCommander();
        _commandersList.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSelectedCommander(); };

        var traceBtn = new NButton(L.T("party.trace"), Glyphs.Location);
        traceBtn.Click += (_, _) =>
        {
            string? selected = SelectedPartyOrNearbyPlayer();
            if (string.IsNullOrWhiteSpace(selected))
            {
                AppendLog(L.T("log.traceSelect"));
                return;
            }
            _partyCommand.TracePlayerByName(selected);
        };
        var stopTraceBtn = new NButton(L.T("party.stopTrace"), Glyphs.Stop, ButtonKind.DangerOutline);
        stopTraceBtn.Click += (_, _) => _partyCommand.StopManualTrace();

        var cmdCard = new NCard(L.T("party.cmdCard"), L.T("party.cmdCardSub"));
        cmdCard.Header.Controls.Add(Check(L.T("party.cmdEnabled"), () => c.Enabled, v => c.Enabled = v));
        cmdCard.Add(FlowRow(Lbl(L.T("party.range")), Number(() => c.MaxRange, 10, 5000, v => c.MaxRange = v, "m"),
            new NLabel("").Fill(10), Lbl(L.T("party.allowed")),
            Chip("trace", () => c.AllowTrace, v => c.AllowTrace = v),
            Chip("move", () => c.AllowMove, v => c.AllowMove = v),
            Chip("stop", () => c.AllowStop, v => c.AllowStop = v),
            Chip("sit", () => c.AllowSit, v => c.AllowSit = v),
            Chip(L.T("party.returnCmd"), () => c.AllowReturn, v => c.AllowReturn = v)));
        var lists = new NRow { EqualHeight = false };
        lists.Controls.Add(ListColumn(_partyNearbyHeader, _nearbyPlayersList).Weight(1, 170));
        lists.Controls.Add(ListColumn(SectionLabel(L.T("party.partyList")), _partyCmdList).Weight(1, 170));
        lists.Controls.Add(ListColumn(SectionLabel(L.T("party.commanders")), _commandersList).Weight(1, 170));
        cmdCard.Add(lists);
        _commanderInput.Width = Theme.Px(220);
        cmdCard.Add(FlowRow(_commanderInput.Fill(180), addBtn, removeBtn));
        cmdCard.Add(FlowRow(traceBtn, stopTraceBtn, Hint(L.T("party.traceHint")).Fill(200)));

        var resCard = new NCard(L.T("party.resCard"), L.T("party.resCardSub"));
        resCard.Header.Controls.Add(Check(L.T("party.resEnabled"), () => c.AutoResEnabled, v => c.AutoResEnabled = v));
        _resSkillCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            if (_resSkillCombo.SelectedItem is ResSkillChoice choice)
            {
                c.SelectedResSkillId = choice.Skill.Id;
                AutoSaveSettings();
                AppendLog(L.F("log.resSelected", choice.Skill.Id == 0 ? choice.Label : choice.Skill.DisplayName));
            }
        };
        var resRow = new NRow { EqualHeight = false, Spacing = Theme.Px(12) };
        resRow.Controls.Add(Field(L.T("party.resSkill"), _resSkillCombo).Weight(3, 260));
        resRow.Controls.Add(Field(L.T("party.resRange"), Number(() => c.ResRangeMeters, 5, 80, v => c.ResRangeMeters = v, "m"), false).Weight(1, 130));
        resCard.Add(resRow);
        resCard.Add(Hint(L.T("party.resHint")));

        page.Controls.Add(cmdCard);
        page.Controls.Add(resCard);
        return page;
    }

    private void RemoveSelectedCommander()
    {
        if (_commandersList.SelectedItem is not string selected) return;
        if (_settings.PartyCommand.RemoveCommander(selected))
        {
            RefreshCommandersList();
            AutoSaveSettings();
            AppendLog(L.F("log.commanderRemoved", selected));
        }
    }

    private string? SelectedPartyOrNearbyPlayer()
    {
        if (!string.IsNullOrWhiteSpace(_commanderInput.Text))
            return _commanderInput.Text.Trim();
        if (_nearbyPlayersList.SelectedItem is string n) return n;
        if (_partyCmdList.SelectedItem is string p) return p;
        return null;
    }

    private sealed record ResSkillChoice(SkillInfo Skill, string Label)
    {
        public override string ToString() => Label;
    }

    private void RefreshResSkillsCombo()
    {
        if (_resSkillCombo.DroppedDown) return;
        var learned = _game.GetLearnedResSkillsSnapshot();
        var choices = new List<ResSkillChoice>();
        var addedIds = new HashSet<uint>();

        foreach (var s in learned)
        {
            if (addedIds.Add(s.Id))
                choices.Add(new ResSkillChoice(s, L.F("party.resLearned", s.UiName)));
        }
        // Yalnızca karakterde açık olan Res skilleri listelenir (sunucu kataloğu gösterilmez).
        uint savedId = _settings.PartyCommand.SelectedResSkillId;
        if (choices.Count > 0)
            choices.Insert(0, new ResSkillChoice(
                new SkillInfo(0, "AUTO", 4000, IsResSkill: true, IsGroupRes: false, LocalizedName: "Auto"),
                L.T("party.resAuto")));

        bool prevSuppress = _suppressAutoSave;
        _suppressAutoSave = true;
        try
        {
            if (choices.Count == 0)
            {
                _resSkillCombo.SetItems(new object[] { _game.InGame ? L.T("party.resNone") : L.T("party.resWaiting") }, 0);
                return;
            }
            int idx = choices.FindIndex(x => x.Skill.Id == savedId);
            _resSkillCombo.SetItems(choices, Math.Max(0, idx));
        }
        finally
        {
            _suppressAutoSave = prevSuppress;
        }
    }

    private void AddCommanderFromName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        string trimmed = name.Trim();
        if (_settings.PartyCommand.AddCommander(trimmed))
        {
            RefreshCommandersList();
            AutoSaveSettings();
            AppendLog(L.F("log.commanderAdded", trimmed));
        }
        _commanderInput.Text = "";
    }

    private void RefreshNearbyPlayers()
    {
        var players = _game.GetPlayersSnapshot();
        string headerText = L.F("party.nearby", players.Count);
        _partyNearbyHeader.Text = headerText;
        _targetNearbyHeader.Text = headerText;
        var names = players.Select(p => (object)p.Name).ToList();
        _nearbyPlayersList.SetItems(names);
        _targetNearbyList.SetItems(names);
    }

    private void RefreshCommandersList()
    {
        _settings.PartyCommand.EnsureMigrated();
        _commandersList.SetItems(_settings.PartyCommand.Commanders.Cast<object>());
    }

    private void RefreshParty()
    {
        var members = _game.GetPartySnapshot().Select(m => (object)m.Name).ToList();
        _partyList.SetItems(members);
        _partyCmdList.SetItems(members);
    }

    // =====================================================================
    // 6. Target Support
    // =====================================================================
    private Control BuildTargetSupportPage()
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
        var delays = new NRow { EqualHeight = false, Spacing = Theme.Px(12) };
        delays.Controls.Add(Field(L.T("ts.minDelay"), Number(() => t.MinDelayMs, 0, 5000, v => t.MinDelayMs = v, "ms"), false).Weight(1, 130));
        delays.Controls.Add(Field(L.T("ts.maxDelay"), Number(() => t.MaxDelayMs, 0, 5000, v => t.MaxDelayMs = v, "ms"), false).Weight(1, 130));
        delays.Controls.Add(Field(L.T("ts.cooldown"), Number(() => t.SwitchCooldownMs, 0, 10000, v => t.SwitchCooldownMs = v, "ms"), false).Weight(1, 130));
        delays.Controls.Add(Field(L.T("ts.range"), Number(() => t.MaxRangeMeters, 5, 150, v => t.MaxRangeMeters = v, "m"), false).Weight(1, 130));
        setCard.Add(delays);
        var hk = new NRow { EqualHeight = false, Spacing = Theme.Px(12) };
        hk.Controls.Add(Field(L.T("ts.hotkey"), FlowRow(_hotkeyBox, clearHotkeyBtn)).Weight(1.3f, 300));
        hk.Controls.Add(Field(L.T("ts.mode"), _hotkeyModeCombo, false).Weight(1, 220));
        setCard.Add(hk);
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

    // =====================================================================
    // 7. Sohbet
    // =====================================================================
    private static ChatFilter FilterOf(ChatChannel ch) => ch switch
    {
        ChatChannel.Private => ChatFilter.Pm,
        ChatChannel.Party => ChatFilter.Party,
        ChatChannel.Global => ChatFilter.Global,
        ChatChannel.Guild or ChatChannel.Academy => ChatFilter.Guild,
        ChatChannel.Union => ChatFilter.Union,
        _ => ChatFilter.General,
    };

    private static Color ColorOf(ChatFilter f) => f switch
    {
        ChatFilter.Pm => Theme.ChatPm,
        ChatFilter.Party => Theme.ChatParty,
        ChatFilter.Global => Theme.ChatGlobal,
        ChatFilter.Guild => Theme.ChatGuild,
        ChatFilter.Union => Theme.ChatUnion,
        _ => Theme.ChatAll,
    };

    private static string TagOf(ChatChannel ch) => ch switch
    {
        ChatChannel.Private => L.T("chat.pm"),
        ChatChannel.Party => L.T("chat.party"),
        ChatChannel.Global => L.T("chat.global"),
        ChatChannel.Guild => L.T("chat.guild"),
        ChatChannel.Academy => L.T("chat.academy"),
        ChatChannel.Union => L.T("chat.union"),
        ChatChannel.AllGm => L.T("chat.gm"),
        _ => L.T("chat.general"),
    };

    private Control BuildChatPage()
    {
        var page = new NFillLast
        {
            FillParent = true,
            Padding = new Padding(Theme.Px(Theme.PageMargin)),
            Spacing = Theme.Px(Theme.Gap),
            BackColor = Theme.Background,
            MinFillHeight = Theme.Px(260),
        };
        var header = NewPage(L.T("chat.title"), L.T("chat.subtitle"));
        header.Padding = Padding.Empty;

        var toolbar = new NFlow { SpacingX = Theme.Px(6) };
        var allChip = new NChip(L.T("chat.all"), Theme.Primary, true) { AutoCheck = false };
        toolbar.Controls.Add(allChip);
        var filters = new (ChatFilter F, string Key)[]
        {
            (ChatFilter.General, "chat.general"), (ChatFilter.Pm, "chat.pm"), (ChatFilter.Party, "chat.party"),
            (ChatFilter.Global, "chat.global"), (ChatFilter.Guild, "chat.guild"), (ChatFilter.Union, "chat.union"),
        };
        foreach (var (f, key) in filters)
        {
            var chip = new NChip(L.T(key), ColorOf(f), true) { ShowDot = true };
            chip.CheckedChanged += (_, _) =>
            {
                allChip.Checked = _chatChips.Values.All(x => x.Checked);
                RebuildChatView();
            };
            _chatChips[f] = chip;
            toolbar.Controls.Add(chip);
        }
        allChip.Click += (_, _) =>
        {
            bool target = !_chatChips.Values.All(x => x.Checked);
            foreach (var c in _chatChips.Values) c.Checked = target;
            allChip.Checked = target;
        };
        toolbar.Controls.Add(new NLabel("").Fill(10));
        _chatSearch.TextChanged += (_, _) => RebuildChatView();
        toolbar.Controls.Add(_chatSearch);
        var autoScroll = new NToggle(L.T("chat.autoScroll"), true);
        autoScroll.CheckedChanged += (_, _) =>
        {
            _chatList.StickToBottom = autoScroll.Checked;
            if (autoScroll.Checked) _chatList.ScrollToBottom();
        };
        toolbar.Controls.Add(autoScroll);
        var clearBtn = new NButton(L.T("chat.clear"), Glyphs.Clear) { Compact = true };
        clearBtn.Click += (_, _) =>
        {
            _chatEntries.Clear();
            _chatList.Clear();
            UpdateChatCount();
        };
        toolbar.Controls.Add(clearBtn);

        _chatList.RowHeight = Theme.Px(26);
        _chatList.DrawRow = DrawChatRow;
        _chatList.ContextMenuStrip = BuildCopyMenu(_chatList, o => FormatChat((ChatEntry)o));
        _chatList.KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.C && _chatList.SelectedItem is ChatEntry ce)
                Clipboard.SetText(FormatChat(ce));
        };

        var bar = new NCard();
        bar.Padding = new Padding(Theme.Px(12));
        bar.Add(toolbar);
        bar.Add(_chatCount);

        page.Controls.Add(header);
        page.Controls.Add(bar);
        page.Controls.Add(_chatList);
        UpdateChatCount();
        return page;
    }

    private static string FormatChat(ChatEntry e) => $"[{e.Time:HH:mm:ss}] [{TagOf(e.Channel)}] {e.Sender}: {e.Text}";

    private bool ChatPasses(ChatEntry e)
    {
        if (_chatChips.TryGetValue(e.Filter, out var chip) && !chip.Checked) return false;
        string q = _chatSearch.Text.Trim();
        return q.Length == 0 || e.Text.Contains(q, StringComparison.OrdinalIgnoreCase) || e.Sender.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private void RebuildChatView()
    {
        _chatList.SetItems(_chatEntries.Where(ChatPasses));
        if (_chatList.StickToBottom) _chatList.ScrollToBottom();
        UpdateChatCount();
    }

    private void UpdateChatCount() =>
        _chatCount.Text = L.F("chat.count", _chatList.Count, _chatEntries.Count);

    private void AddChatMessage(ChatMessage m)
    {
        var entry = new ChatEntry(DateTime.Now, FilterOf(m.Channel), m.Channel,
            string.IsNullOrWhiteSpace(m.SenderName) ? "?" : m.SenderName, m.Text ?? "");
        _chatEntries.Add(entry);
        if (_chatEntries.Count > MaxChatEntries)
        {
            _chatEntries.RemoveRange(0, MaxChatEntries / 5);
            RebuildChatView();
            return;
        }
        if (ChatPasses(entry)) _chatList.Add(entry);
        UpdateChatCount();
    }

    private void DrawChatRow(Graphics g, object item, Rectangle row, RowState state)
    {
        var e = (ChatEntry)item;
        int w = _chatList.Width;
        Color color = ColorOf(e.Filter);
        int x = row.X + Theme.Px(10);
        string time = e.Time.ToString("HH:mm:ss");
        int tw = Theme.Measure("00:00:00", Theme.MonoSmall).Width + Theme.Px(10);
        Theme.TextLeft(g, time, Theme.MonoSmall, Theme.Mirror(new Rectangle(x, row.Y, tw, row.Height), w), Theme.Outline, false);
        x += tw;
        string tag = TagOf(e.Channel);
        int tagW = Theme.Px(86);
        var tsz = NPill.Measure(tag, Theme.SmallStrong);
        var tr = new Rectangle(x, row.Y + (row.Height - tsz.Height) / 2, Math.Min(tagW - Theme.Px(6), tsz.Width), tsz.Height);
        NPill.Draw(g, Theme.Mirror(tr, w), tag, color, Theme.SmallStrong);
        x += tagW;
        string sender = e.Sender + ":";
        int sw = Math.Min(Theme.Measure(sender, Theme.LabelStrong).Width + Theme.Px(6), Theme.Px(180));
        Theme.TextLeft(g, sender, Theme.LabelStrong, Theme.Mirror(new Rectangle(x, row.Y, sw, row.Height), w), Theme.Mix(color, Color.White, .25f));
        x += sw + Theme.Px(4);
        Theme.TextLeft(g, e.Text, Theme.Body, Theme.Mirror(new Rectangle(x, row.Y, row.Right - x - Theme.Px(8), row.Height), w), Theme.OnSurface);
    }

    // =====================================================================
    // 8. Ses & Uyarılar
    // =====================================================================
    private Control BuildSoundPage()
    {
        var page = NewPage(L.T("snd.title"), L.T("snd.subtitle"));
        var p = _settings.Protection;
        var g = _settings.GmRadar;
        var al = _settings.Alerts;

        var masterCard = new NCard(L.T("snd.masterCard"));
        masterCard.Add(FlowRow(new NLabel(L.T("snd.master"), Theme.LabelStrong), VolumeSlider(() => al.MasterVolumePercent, v => al.MasterVolumePercent = v, 360)));

        var attackCard = new NCard(L.T("snd.attackCard"), L.T("snd.attackCardSub"));
        attackCard.Header.Controls.Add(Check(L.T("snd.on"), () => p.AlertOnPlayerAttack, v => p.AlertOnPlayerAttack = v));
        attackCard.Add(SoundRow(() => p.PlayerAttackSoundPath, v => p.PlayerAttackSoundPath = v,
            () => p.AlertVolumePercent, v => p.AlertVolumePercent = v, L.T("snd.nameAttack")));

        var gmCard = new NCard(L.T("snd.gmCard"), L.T("snd.gmCardSub"));
        gmCard.Header.Controls.Add(Check(L.T("snd.on"), () => g.Enabled, v => g.Enabled = v));
        gmCard.Add(Check(L.T("snd.gmStopTs"), () => g.StopTargetSupportOnGm, v => g.StopTargetSupportOnGm = v).NoStretch());
        gmCard.Add(SoundRow(() => g.AlarmSoundPath, v => g.AlarmSoundPath = v,
            () => g.AlarmVolumePercent, v => g.AlarmVolumePercent = v, L.T("snd.nameGm")));

        BindText(_gmWhitelistBox, () => g.WhitelistCsv, v => g.WhitelistCsv = v);

        var addGmWatchBtn = new NButton(L.T("snd.add"), Glyphs.Add) { Compact = true };
        addGmWatchBtn.Click += (_, _) =>
        {
            string nick = _gmWatchInput.Text.Trim();
            if (nick.Length == 0) return;
            if (g.AddWatchName(nick))
            {
                RefreshGmWatchList();
                AutoSaveSettings();
                AppendLog(L.F("log.gmWatchAdded", nick));
            }
            _gmWatchInput.Text = "";
        };
        var removeGmWatchBtn = new NButton(L.T("snd.remove"), Glyphs.Delete, ButtonKind.DangerOutline) { Compact = true };
        removeGmWatchBtn.Click += (_, _) =>
        {
            if (_gmWatchList.SelectedItem is string sel && g.RemoveWatchName(sel))
            {
                RefreshGmWatchList();
                AutoSaveSettings();
                AppendLog(L.F("log.gmWatchRemoved", sel));
            }
        };
        _gmWatchList.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) removeGmWatchBtn.PerformClick(); };
        _gmWatchInput.Height = addGmWatchBtn.Height;

        var watchCol = ListColumn(SectionLabel(L.T("snd.watchlist")), _gmWatchList);
        watchCol.Controls.Add(FlowRow(_gmWatchInput.Fill(140), addGmWatchBtn, removeGmWatchBtn));
        var whiteCol = new NStack { Spacing = Theme.Px(8) };
        whiteCol.Controls.Add(SectionLabel(L.T("snd.whitelist")));
        whiteCol.Controls.Add(_gmWhitelistBox);
        whiteCol.Controls.Add(Hint(L.T("snd.whitelistHint")));
        var gmRow = new NRow { EqualHeight = false };
        gmRow.Controls.Add(watchCol.Weight(1, 260));
        gmRow.Controls.Add(whiteCol.Weight(1, 260));
        gmCard.Add(gmRow);

        var otherCard = new NCard(L.T("snd.otherCard"));
        var uniqueBox = new NBox();
        uniqueBox.Add(Check(L.T("snd.unique"), () => al.UniqueSpawnAlert, v => al.UniqueSpawnAlert = v).NoStretch());
        uniqueBox.Add(SoundRow(() => al.UniqueSoundPath, v => al.UniqueSoundPath = v,
            () => al.UniqueVolumePercent, v => al.UniqueVolumePercent = v, L.T("snd.nameUnique")));
        var deathBox = new NBox();
        deathBox.Add(Check(L.T("snd.death"), () => al.DeathAlert, v => al.DeathAlert = v).NoStretch());
        deathBox.Add(SoundRow(() => al.DeathSoundPath, v => al.DeathSoundPath = v,
            () => al.DeathVolumePercent, v => al.DeathVolumePercent = v, L.T("snd.nameDeath")));
        otherCard.Add(uniqueBox);
        otherCard.Add(deathBox);

        page.Controls.Add(masterCard);
        page.Controls.Add(attackCard);
        page.Controls.Add(gmCard);
        page.Controls.Add(otherCard);
        return page;
    }

    private Control SoundRow(Func<string> getPath, Action<string> setPath, Func<int> getVol, Action<int> setVol, string name)
    {
        var path = new NTextBox("", L.T("snd.pathPlaceholder"), Glyphs.Volume);
        BindText(path, getPath, setPath);

        var browse = new NButton(L.T("snd.browse"), Glyphs.Folder);
        browse.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = SoundFilter };
            if (dlg.ShowDialog(this) == DialogResult.OK)
                path.Text = dlg.FileName;
        };
        var test = new NButton(L.T("snd.test"), Glyphs.PlaySound);
        test.Click += (_, _) =>
        {
            _soundPlayer.Play(getPath(), getVol());
            AppendLog(L.F("log.soundTested", name, getVol(), _settings.Alerts.MasterVolumePercent));
        };
        return FlowRow(path.Fill(200), browse, test, VolumeSlider(getVol, setVol, 200));
    }

    private void RefreshGmWatchList() =>
        _gmWatchList.SetItems(_settings.GmRadar.WatchList.Cast<object>());

    // =====================================================================
    // 9. Ekstra (Kale & Unique)
    // =====================================================================
    private Control BuildExtraPage()
    {
        var page = NewPage(L.T("extra.title"), L.T("extra.subtitle"));
        var x = _settings.Extra;

        var card = new NCard(L.T("extra.targetCard"), L.T("extra.targetCardSub"));
        card.Add(Check(L.T("extra.fortress"), () => x.AutoSelectFortressHeart, v => x.AutoSelectFortressHeart = v).NoStretch());
        card.Add(Check(L.T("extra.unique"), () => x.AutoSelectUnique, v => x.AutoSelectUnique = v).NoStretch());
        card.Add(FlowRow(Lbl(L.T("extra.range")), Number(() => x.RangeMeters, 5, 200, v => x.RangeMeters = v, "m")));
        card.Add(Hint(L.T("extra.targetHint")));

        var settingsCard = new NCard(L.T("extra.settingsCard"));
        settingsCard.Add(Check(L.T("extra.fakeConsole"),
            () => x.FakeConsoleEnabled,
            v =>
            {
                x.FakeConsoleEnabled = v;
                string client = _settings.Login.ClientPath;
                if (File.Exists(client))
                    Task.Run(() => ApplyFakeConsoleSetting(client, quietIfUnchanged: false));
                else
                    AppendLog(L.T("log.fcSelectClient"));
            }).NoStretch());
        settingsCard.Add(Hint(L.T("extra.fakeConsoleHint")));

        page.Controls.Add(card);
        page.Controls.Add(settingsCard);
        return page;
    }

    // =====================================================================
    // 10. Ayarlar & Hakkında
    // =====================================================================
    private Control BuildSettingsPage()
    {
        var page = NewPage(L.T("set.title"), L.T("set.subtitle"));

        var langCard = new NCard(L.T("set.langCard"));
        var lang = new NSegmented(new[] { "Türkçe", "English", "العربية" }, new[] { Theme.PrimaryContainer, Theme.PrimaryContainer, Theme.PrimaryContainer });
        lang.DisabledOptions.Add(1);
        lang.DisabledOptions.Add(2);
        langCard.Add(lang.NoStretch());
        langCard.Add(Hint(L.T("set.langHint")));

        var uiCard = new NCard(L.T("set.uiCard"));
        var collapse = new NToggle(L.T("set.collapseSidebar"), _sidebar.Collapsed);
        collapse.CheckedChanged += (_, _) => _sidebar.Collapsed = collapse.Checked;
        _sidebarCollapsedToggle = () => collapse.Checked = _sidebar.Collapsed;
        uiCard.Add(collapse.NoStretch());
        uiCard.Add(Hint(L.T("set.uiHint")));

        var filesCard = new NCard(L.T("set.filesCard"), L.T("set.filesCardSub"));
        filesCard.Add(Field(L.T("set.settingsFile"), _settingsPathLabel));
        filesCard.Add(Field(L.T("set.profileFile"), _profilePathLabel));
        var save = new NButton(L.T("act.save"), Glyphs.Save, ButtonKind.Primary);
        save.Click += (_, _) => SaveSettings(manual: true);
        var open = new NButton(L.T("set.openFolder"), Glyphs.Folder);
        open.Click += (_, _) =>
        {
            try
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(SettingsFile)) ?? AppContext.BaseDirectory;
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                AppendLog(L.F("log.openFolderFailed", ex.Message));
            }
        };
        filesCard.Add(FlowRow(save, open));
        RefreshSettingsPageInfo();

        var aboutCard = new NCard(L.T("set.aboutCard"));
        var brand = new NBrandBlock(L.T("app.title"), L.T("app.version"), L.T("set.aboutTagline"));
        aboutCard.Add(brand);
        aboutCard.Add(Hint(L.T("set.aboutText")));
        aboutCard.Add(FlowRow(
            new NPill($".NET {Environment.Version.Major}.{Environment.Version.Minor}", Theme.Info),
            new NPill(Environment.Is64BitProcess ? "x64" : "x86", Theme.OnSurfaceVariant),
            new NPill("vSRO 1.188", Theme.Primary)));

        page.Controls.Add(CardRow(langCard.Weight(1, 300), uiCard.Weight(1, 300)));
        page.Controls.Add(filesCard);
        page.Controls.Add(aboutCard);
        return page;
    }

    private void RefreshSettingsPageInfo()
    {
        _settingsPathLabel.Text = Path.GetFullPath(SettingsFile);
        string name = _game.Me.Name;
        _profilePathLabel.Text = string.IsNullOrWhiteSpace(name)
            ? L.T("set.profileNone")
            : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(SettingsFile)) ?? "", "profiles", $"{name}.json"));
    }
}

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
