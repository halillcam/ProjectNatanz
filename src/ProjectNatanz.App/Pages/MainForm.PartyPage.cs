using ProjectNatanz.App.Ui;
using ProjectNatanz.Core.Data;

namespace ProjectNatanz.App;

/// <summary>5. Parti &amp; CMD + Otomatik Res sayfası.</summary>
public sealed partial class MainForm
{
    private readonly NLabel _partyNearbyHeader = SectionLabel(L.F("party.nearby", 0));
    private readonly NListView _nearbyPlayersList = new() { VisibleRows = 8, RowHeight = Theme.Px(28), EmptyText = L.T("party.noPlayers") };
    private readonly NListView _partyCmdList = new() { VisibleRows = 8, RowHeight = Theme.Px(28), EmptyText = L.T("party.noParty") };
    private readonly NListView _commandersList = new() { VisibleRows = 8, RowHeight = Theme.Px(28), EmptyText = L.T("party.noCommanders") };
    private readonly NTextBox _commanderInput = new("", L.T("party.nickInput"));
    private readonly NComboBox _resSkillCombo = new(380);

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
#if !NO_TARGET_SUPPORT
        _targetNearbyHeader.Text = headerText;
#endif
        var names = players.Select(p => (object)p.Name).ToList();
        _nearbyPlayersList.SetItems(names);
#if !NO_TARGET_SUPPORT
        _targetNearbyList.SetItems(names);
#endif
    }

    private void RefreshCommandersList()
    {
        _settings.PartyCommand.EnsureMigrated();
        _commandersList.SetItems(_settings.PartyCommand.Commanders.Cast<object>());
    }

    private void RefreshParty()
    {
        var members = _game.GetPartySnapshot().Select(m => (object)m.Name).ToList();
#if !NO_TARGET_SUPPORT
        _partyList.SetItems(members);
#endif
        _partyCmdList.SetItems(members);
    }
}
