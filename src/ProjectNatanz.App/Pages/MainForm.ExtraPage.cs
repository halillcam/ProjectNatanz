using ProjectNatanz.App.Ui;

namespace ProjectNatanz.App;

/// <summary>9. Ekstra (Kale &amp; Unique) sayfası.</summary>
public sealed partial class MainForm
{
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

        WithInfo(card, "extraTarget");
        WithInfo(settingsCard, "fakeConsole");

        page.Controls.Add(card);
        page.Controls.Add(settingsCard);
        return page;
    }
}
