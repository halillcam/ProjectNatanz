using ProjectNatanz.App.Ui;
using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Modules;

namespace ProjectNatanz.App;

/// <summary>Otomatik Res sayfası (Force / Cleric): skil, menzil ve reslenecek parti üyeleri.</summary>
public sealed partial class MainForm
{
    private readonly NComboBox _resSkillCombo = new(380);
    private readonly NListView _resTargetList = new() { VisibleRows = 6, RowHeight = Theme.Px(28), EmptyText = L.T("party.resTargetsEmpty") };
    private readonly NLabel _resTargetMode = new("", Theme.LabelStrong, Theme.OnSurfaceVariant) { Wrap = true };

    private Control BuildResPage()
    {
        var c = _settings.PartyCommand;
        var page = NewPage(L.T("res.title"), L.T("res.subtitle"));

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
        resCard.Add(BuildResTargetColumn());

        WithInfo(resCard, "autoRes");
        page.Controls.Add(resCard);
        return page;
    }

    // ---- Otomatik Res üye ataması (birden fazla res'çi aynı ölüyü kaldırmasın) ----

    private sealed record ResTargetChoice(string Name, bool InParty)
    {
        public override string ToString() => Name;
    }

    private Control BuildResTargetColumn()
    {
        _resTargetList.DrawRow = DrawResTargetRow;
        _resTargetList.ItemActivated += (_, _) => ToggleSelectedResTarget();
        _resTargetList.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSelectedResTarget(); };

        var add = new NButton(L.T("party.resAdd"), Glyphs.CheckCircle) { Compact = true };
        add.Click += (_, _) => AddSelectedResTarget();
        var remove = new NButton(L.T("party.resRemove"), null, ButtonKind.DangerOutline) { Compact = true };
        remove.Click += (_, _) => RemoveSelectedResTarget();

        var column = ListColumn(SectionLabel(L.T("party.resTargets")), _resTargetList, add, remove);
        column.Controls.Add(_resTargetMode);
        column.Controls.Add(Hint(L.T("party.resTargetsHint")));
        return column;
    }

    private string? SelectedResTargetName() => (_resTargetList.SelectedItem as ResTargetChoice)?.Name;

    private void ToggleSelectedResTarget()
    {
        if (ResTargetFilter.IsListed(SelectedResTargetName(), _settings.PartyCommand))
            RemoveSelectedResTarget();
        else
            AddSelectedResTarget();
    }

    private void AddSelectedResTarget()
    {
        string? name = SelectedResTargetName();
        if (!ResTargetFilter.Add(name, _settings.PartyCommand)) return;
        AppendLog(L.F("log.resTargetAdded", name!));
        RefreshResTargetList();
        AutoSaveSettings();
    }

    private void RemoveSelectedResTarget()
    {
        string? name = SelectedResTargetName();
        if (!ResTargetFilter.Remove(name, _settings.PartyCommand)) return;
        AppendLog(L.F("log.resTargetRemoved", name!));
        RefreshResTargetList();
        AutoSaveSettings();
    }

    private void RefreshResTargetList() =>
        RefreshResTargetList(_game.GetPartySnapshot().Select(m => m.Name));

    /// <summary>Partideki üyeler (kendimiz hariç) + listede olup partide olmayanlar (gri, "partide değil").</summary>
    private void RefreshResTargetList(IEnumerable<string> partyNames)
    {
        string myName = _game.Me.Name;
        var inParty = partyNames
            .Where(n => !string.IsNullOrWhiteSpace(n) && !n.Equals(myName, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var items = inParty.Select(n => (object)new ResTargetChoice(n, true)).ToList();
        items.AddRange(_settings.PartyCommand.ResTargets
            .Where(t => !inParty.Contains(t, StringComparer.OrdinalIgnoreCase))
            .Select(t => (object)new ResTargetChoice(t, false)));
        _resTargetList.SetItems(items);
        RefreshResTargetMode();
    }

    /// <summary>Listenin şu anki etkisini açıkça yazar: boşsa herkes, doluysa yalnızca işaretliler reslenir.</summary>
    private void RefreshResTargetMode()
    {
        int count = _settings.PartyCommand.ResTargets.Count;
        _resTargetMode.Text = count == 0 ? L.T("party.resModeAll") : L.F("party.resModeListed", count);
        _resTargetMode.ForeColor = count == 0 ? Theme.Warning : Theme.Success;
    }

    private void DrawResTargetRow(Graphics g, object item, Rectangle row, RowState state)
    {
        var choice = (ResTargetChoice)item;
        bool listed = ResTargetFilter.IsListed(choice.Name, _settings.PartyCommand);
        int w = _resTargetList.Width;
        int x = row.X + Theme.Px(10);
        Theme.Glyph(g, listed ? Glyphs.CheckCircle : Glyphs.Person, Theme.Mirror(new Rectangle(x, row.Y, Theme.Px(18), row.Height), w),
            listed ? Theme.Success : Theme.Outline, Theme.IconSmall);
        x += Theme.Px(26);

        Color fg = !choice.InParty ? Theme.Outline : listed ? Theme.OnSuccessContainer : Theme.OnSurface;
        var font = listed ? Theme.LabelStrong : Theme.Body;
        string tag = !choice.InParty ? L.T("party.notInParty")
            : listed ? L.T("party.resTagYes")
            : L.T("party.resTagNo");
        int tagW = tag.Length > 0 ? Theme.Measure(tag, Theme.SmallStrong).Width + Theme.Px(12) : 0;
        Theme.TextLeft(g, choice.Name, font, Theme.Mirror(new Rectangle(x, row.Y, row.Right - x - tagW - Theme.Px(6), row.Height), w), fg);
        if (tagW > 0)
            Theme.Text(g, tag, Theme.SmallStrong, Theme.Mirror(new Rectangle(row.Right - tagW - Theme.Px(6), row.Y, tagW, row.Height), w), Theme.Outline,
                (Theme.Rtl ? TextFormatFlags.Left : TextFormatFlags.Right) | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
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
}
