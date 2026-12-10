using ProjectNatanz.App.Ui;
using ProjectNatanz.Core.Modules.Targeting;
using ProjectNatanz.Core.Platform;

namespace ProjectNatanz.App;

/// <summary>Yeni Target Support sayfası: akıllı rakip seçimi (mod 3: Akıllı Target Enemy tuşu).</summary>
public sealed partial class MainForm
{
    private static readonly string[] EnemyModeKeys = { "Auto", "Ftw", "Event", "General" };

    private readonly NHotkeyBox _smartKeyBox = new();
    private readonly NLabel _smartStatusLabel = new("", Theme.LabelStrong, Theme.Primary) { Wrap = true };
    private readonly NListView _smartCandidateList = new() { VisibleRows = 8, RowHeight = Theme.Px(28), EmptyText = L.T("st.noCandidates") };

    private Control BuildSmartTargetPage()
    {
        var s = _settings.SmartTarget;
        var page = NewPage(L.T("st.title"), L.T("st.subtitle"));

        _smartKeyBox.Text = KeyText(s.TargetEnemyKey);
        _smartKeyBox.KeyCaptured += (_, e) => OnSmartKeyCaptured(e);
        _syncUiFromSettings.Add(() => { _smartKeyBox.Text = KeyText(_settings.SmartTarget.TargetEnemyKey); _smartTarget.NotifyKeyChanged(); });

        var keyCard = new NCard(L.T("st.keyCard"));
        keyCard.Header.Controls.Add(Check(L.T("st.keyEnabled"), () => s.SmartKeyEnabled, v => { s.SmartKeyEnabled = v; _smartTarget.NotifyKeyChanged(); }));
        var row = new NRow { EqualHeight = false, Spacing = Theme.Px(12) };
        row.Controls.Add(Field(L.T("st.key"), _smartKeyBox, false).Weight(1, 200));
        row.Controls.Add(Field(L.T("st.range"), Number(() => s.KeyRangeMeters, 5, TargetCandidateEngine.MaxKeyRangeMeters, v => s.KeyRangeMeters = v, "m"), false).Weight(1, 130));
        row.Controls.Add(Field(L.T("st.hold"), Number(() => s.HoldMs, 10, 100, v => s.HoldMs = v, "ms"), false).Weight(1, 130));
        keyCard.Add(row);
        keyCard.Add(Hint(L.T("st.keyHint")));

        var ruleCard = new NCard(L.T("st.ruleCard"));
        var rules = new NRow { EqualHeight = false, Spacing = Theme.Px(12) };
        rules.Controls.Add(Field(L.T("st.enemyMode"), SettingCombo(EnemyModeKeys, "st.mode", () => s.EnemyMode, v => s.EnemyMode = v), false).Weight(1, 200));
        var guild = new NTextBox("", L.T("st.guildPlaceholder"));
        BindText(guild, () => s.MyGuildName, v => s.MyGuildName = v);
        rules.Controls.Add(Field(L.T("st.guild"), guild).Weight(1, 200));
        ruleCard.Add(rules);
        ruleCard.Add(Hint(L.T("st.ruleHint")));

        var liveCard = new NCard(L.T("st.liveCard"));
        liveCard.Add(_smartStatusLabel);
        liveCard.Add(_smartCandidateList);

        WithInfo(keyCard, "smartKey");
        WithInfo(ruleCard, "enemyRules");
        WithInfo(liveCard, "candidates");
        page.Controls.Add(keyCard);
        page.Controls.Add(ruleCard);
        page.Controls.Add(liveCard);
        return page;
    }

    private static string KeyText(string spec) => string.IsNullOrWhiteSpace(spec) ? L.T("ts.clickToAssign") : spec;

    private void OnSmartKeyCaptured(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LControlKey or Keys.RControlKey
            or Keys.LShiftKey or Keys.RShiftKey or Keys.LMenu or Keys.RMenu)
            return;
        string spec = e.KeyCode == Keys.Escape ? "" : FormatMarkKey(e);
        if (spec.Length > 0 && !GlobalHotkeyMonitor.TryParse(spec, out HotkeyBinding _)) return;
        _settings.SmartTarget.TargetEnemyKey = spec;
        _smartKeyBox.Text = KeyText(spec);
        _smartTarget.NotifyKeyChanged();
        AutoSaveSettings();
    }

    /// <summary>Metin anahtarlı ayarı (ör. "Auto") açılır listeye bağlar; görünen metin Strings'ten (prefix + anahtar).</summary>
    private NComboBox SettingCombo(string[] keys, string prefix, Func<string> getter, Action<string> setter)
    {
        var combo = new NComboBox(200);
        int IndexOf(string v) => Math.Max(0, Array.FindIndex(keys, k => k.Equals(v, StringComparison.OrdinalIgnoreCase)));
        combo.SetItems(keys.Select(k => (object)L.T($"{prefix}.{k}")), IndexOf(getter()));
        combo.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressAutoSave || combo.SelectedIndex < 0) return;
            setter(keys[combo.SelectedIndex]);
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => combo.SelectedIndex = IndexOf(getter()));
        return combo;
    }

    private void RefreshSmartTargetLive()
    {
        var engine = _smartTarget.Engine;
        var ranked = engine.Rank(Math.Clamp(_settings.SmartTarget.KeyRangeMeters, 5, TargetCandidateEngine.MaxKeyRangeMeters));
        int noBuff = ranked.Count(c => c.PriorityClass == 0);
        _smartStatusLabel.Text = L.F("st.status", L.T($"st.mode.{engine.CurrentMode}"), TeamName(_game.Me.PvpCape), ranked.Count, noBuff);
        _smartCandidateList.SetItems(ranked.Take(20).Select(c => (object)L.F("st.candidate",
            c.Entity.Name, L.T(c.PriorityClass == 0 ? "st.noBuff" : "st.buffed"), (int)c.Distance)));
    }

    private static string TeamName(byte cape) => cape switch
    {
        1 => L.T("st.teamRed"),
        3 => L.T("st.teamBlue"),
        0 => L.T("st.teamNone"),
        _ => cape.ToString(),
    };

    private string? CurrentRegionName()
    {
        var pos = _game.Me.Position;
        return _itemDb != null && _itemDb.TryGetRegionName(pos.RegionId, out string name) ? name : null;
    }
}
