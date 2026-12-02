using ProjectNatanz.App.Ui;

namespace ProjectNatanz.App;

/// <summary>0. Panel (İstatistikler &amp; Durum) sayfası.</summary>
public sealed partial class MainForm
{
    private readonly NStatTile _tileChar = new(Glyphs.Person, Theme.Primary);
    private readonly NStatTile _tileLevel = new(Glyphs.Star, Theme.Primary);
    private readonly NStatTile _tileSp = new(Glyphs.Bolt, Theme.Primary);
    private readonly NStatTile _tileGold = new(Glyphs.Coins, Theme.Warning);
    private readonly NStatTile _tileKills = new(Glyphs.Attack, Theme.Primary);
    private readonly NStatTile _tileUptime = new(Glyphs.Timer, Theme.Success);
    private readonly NStatTile _tileClient = new(Glyphs.Desktop, Theme.Info);
    private readonly NStatTile _tileInGame = new(Glyphs.Clock, Theme.Info);
    private readonly NStatTile _tilePos = new(Glyphs.Location, Theme.Primary);
    private readonly NLabel _hpText = new("-", Theme.Mono);
    private readonly NLabel _mpText = new("-", Theme.Mono);
    private readonly NLabel _zerkText = new("-", Theme.Mono, Theme.Warning);
    private readonly NBar _hpBar = new(Theme.Hp);
    private readonly NBar _mpBar = new(Theme.Mp);
    private readonly NSegmentBar _zerkBar = new();
    private readonly NPill _badStatusPill = new("-", Theme.Success);
    private readonly NPill _botStatePill = new("-", Theme.Error, Glyphs.Bolt);

    private Control BuildStatsPage()
    {
        var reset = new NButton(L.T("dash.resetCounters"), Glyphs.Reset);
        reset.Click += (_, _) => { _game.KilledMobCount = 0; RefreshCharacter(); };
        var page = NewPage(L.T("dash.title"), L.T("dash.subtitle"), _botStatePill, reset);

        _hpBar.Height = _mpBar.Height = _zerkBar.Height = Theme.Px(12);
        NStack Vital(string label, Control valueLabel, Control bar)
        {
            var s = new NStack { Spacing = Theme.Px(8) };
            s.Controls.Add(FlowRow(Lbl(label), new NLabel("").Fill(10), valueLabel));
            s.Controls.Add(bar);
            return s;
        }
        var vitals = new NCard(L.T("dash.vitals"));
        vitals.Header.Controls.Add(_badStatusPill);
        var vrow = new NRow();
        vrow.Controls.Add(Vital(L.T("dash.hp"), _hpText, _hpBar));
        vrow.Controls.Add(Vital(L.T("dash.mp"), _mpText, _mpBar));
        vrow.Controls.Add(Vital(L.T("dash.zerk"), _zerkText, _zerkBar));
        vitals.Add(vrow);

        _tileChar.Label = L.T("dash.character");
        _tileLevel.Label = L.T("dash.level");
        _tileSp.Label = L.T("dash.sp");
        _tileGold.Label = L.T("dash.gold");
        _tileKills.Label = L.T("dash.kills");
        _tileUptime.Label = L.T("dash.botUptime");
        _tileClient.Label = L.T("dash.clientUptime");
        _tileInGame.Label = L.T("dash.inGameTime");
        _tilePos.Label = L.T("dash.position");
        _tileChar.Sub = L.T("dash.charSub");
        _tileLevel.Sub = L.T("dash.levelSub");
        _tileSp.Sub = L.T("dash.spSub");
        _tileGold.Sub = L.T("dash.goldSub");
        _tileKills.Sub = L.T("dash.killsSub");

        page.Controls.Add(vitals);
        page.Controls.Add(CardRow(_tileChar, _tileLevel, _tileSp));
        page.Controls.Add(CardRow(_tileGold, _tileKills, _tileUptime));
        page.Controls.Add(CardRow(_tileClient, _tileInGame, _tilePos));
        return page;
    }
}
