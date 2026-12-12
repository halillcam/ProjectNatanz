#if DEBUG
using ProjectNatanz.App.Ui;
using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Modules;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.App;

/// <summary>
/// Yalnızca DEBUG derlemesinde: <c>--demo</c> argümanı ile listeleri örnek verilerle doldurur
/// (ekran görüntüsüyle düzen kontrolü için). Release derlemesine dahil edilmez.
/// </summary>
public sealed partial class MainForm
{
    partial void StartDemoIfRequested()
    {
        if (!Environment.GetCommandLineArgs().Contains("--demo")) return;
        var t = new System.Windows.Forms.Timer { Interval = 1200 };
        t.Tick += (_, _) =>
        {
            t.Stop();
            t.Dispose();
            FillDemo();
            StartDemoMovement();
            var argv = Environment.GetCommandLineArgs();
            int live = Array.IndexOf(argv, "--demo-theme");
            if (live >= 0 && live + 1 < argv.Length) ApplyThemeLive(argv[live + 1]);
            if (Environment.GetCommandLineArgs().Contains("--demo-update"))
                NDialog.ConfirmUpdate(this, L.T("update.title"), L.F("update.header", "2.2.8", "2.2.7"),
                    string.Join("\n", Enumerable.Range(1, 12).Select(i => $"• Örnek sürüm notu {i}: bu satır güncelleme penceresinin iki sütun düzenini denemek için uzun yazıldı.")),
                    L.T("update.footer"), L.T("update.yes"), L.T("update.later"));
            if (Environment.GetCommandLineArgs().Contains("--demo-gateway"))
                AutoFillGatewayFromClient(_clientPath.Text.Trim());
            if (Environment.GetCommandLineArgs().Contains("--demo-scroll-end"))
                foreach (var host in _pages) host.OnWheel(-120_000);
        };
        t.Start();
    }

    /// <summary>Örnek karakteri Jangan'da yürütür: Panel'deki pozisyon/bölge kutusunun canlı yenilendiğini görmek için.</summary>
    private void StartDemoMovement()
    {
        float x = 600;
        var move = new System.Windows.Forms.Timer { Interval = 400 };
        move.Tick += (_, _) =>
        {
            x = x >= 1800 ? 600 : x + 25;
            _game.Me.Position = new Position(168, 97, x, 900, 0);
        };
        move.Start();
    }

    private void FillDemo()
    {
        var skills = new[]
        {
            new SkillInfo(9001, "SKILL_CH_SWORD_SMASH_A_09", 1000, false, false, "Blade Force Strike", IsAttack: true),
            new SkillInfo(9002, "SKILL_CH_SWORD_SMASH_B_07", 1000, false, false, "Soul Cut Blade", IsAttack: true),
            new SkillInfo(9003, "SKILL_CH_SWORD_SPECIAL_A_05", 1000, false, false, "Flying Dragon Flow", IsAttack: true),
            new SkillInfo(9004, "SKILL_CH_SWORD_KNOCKDOWN_A_04", 1000, false, false, "Bloody Fire Stroke", IsAttack: true),
            new SkillInfo(9005, "SKILL_CH_SWORD_DOWNATTACK_A_03", 1000, false, false, "Final Guard of Moon", IsAttack: true),
            new SkillInfo(9006, "SKILL_CH_SWORD_SHIELD_A_08", 1000, false, false, "Shield Protection", IsBuff: true),
            new SkillInfo(9007, "SKILL_CH_WATER_SELFHEAL_A_06", 1000, false, false, "Healing Cycle", IsBuff: true),
            new SkillInfo(9008, "SKILL_CH_LIGHTNING_GIGONGTA_A_09", 1000, false, false, "Lightning Force"),
            new SkillInfo(9009, "SKILL_CH_WATER_RESURRECTION_E_04", 1000, true, false, "Godly Rebirth Art"),
            new SkillInfo(9010, "SKILL_CH_COLD_GIGONGSOO_A_07", 1000, false, false, "Snow Shield", IsBuff: true),
            new SkillInfo(9011, "SKILL_CH_SWORD_PASSIVE_A_01", 1000, false, false, "Sword Mastery"),
        };
        lock (_game.SkillsLock)
        {
            foreach (var s in skills) _game.LearnedSkills[s.Id] = s;
            for (int i = 0; i < 14; i++)
            {
                var s = new SkillInfo((uint)(9100 + i), $"SKILL_CH_BICHEON_DEMO_{i:00}", 1000, false, false, $"Chain Technique {i + 1}", IsAttack: true);
                _game.LearnedSkills[s.Id] = s;
            }
        }
        var a = _settings.Attack;
        if (!a.AttackSkillIds.Contains(9001)) a.AttackSkillIds.AddRange(new uint[] { 9001, 9002, 9003 });
        if (!a.BuffSkillIds.Contains(9006)) a.BuffSkillIds.Add(9006);
        _skillsDirty = true;

        _nearbyMobList.SetItems(new object[]
        {
            new MobChoice("Mangyang", 5, MobKind.Giant),
            new MobChoice("Keisas Berserker", 12, MobKind.Party),
            new MobChoice("Tiger Girl", 1, MobKind.Unique),
            new MobChoice("Ghost Sakyamuni", 7, MobKind.Normal),
        });
        _nearbyMobHeader.Text = L.F("atk.nearbyMobs", 25);
        var players = new object[] { "Exploits", "M3D3", "Nightfall", "AhmetBey", "Kiraz" };
        _nearbyPlayersList.SetItems(players);
#if !NO_TARGET_SUPPORT
        _targetNearbyList.SetItems(players);
        _partyList.SetItems(new object[] { "Exploits", "M3D3" });
        _smartStatusLabel.Text = L.F("st.status", L.T("st.mode.Event"), L.T("st.teamRed"), 3, 2);
        _smartCandidateList.SetItems(new object[]
        {
            L.F("st.candidate", "Kharundar", L.T("st.noBuff"), 3),
            L.F("st.candidate", "Theoden", L.T("st.noBuff"), 17),
            L.F("st.candidate", "Thoren", L.T("st.buffed"), 6),
        });
#endif
        _partyCmdList.SetItems(new object[] { "Exploits", "M3D3" });
        ResTargetFilter.Add("M3D3", _settings.PartyCommand);
        ResTargetFilter.Add("Kiraz", _settings.PartyCommand);
        RefreshResTargetList(new[] { "Exploits", "M3D3", "Nightfall", "AhmetBey" });

        var chats = new (ChatChannel Ch, string From, string Text)[]
        {
            (ChatChannel.All, "Nightfall", "selam, jangan'da party var mı?"),
            (ChatChannel.Private, "M3D3", "trace at bana, uniqe çıktı"),
            (ChatChannel.Party, "Exploits", "zerk dolunca giant'a basıyorum"),
            (ChatChannel.Global, "Kiraz", "WTS +7 Sun Blade, PM"),
            (ChatChannel.Guild, "AhmetBey", "akşam fortress war 21:00"),
            (ChatChannel.Union, "Horizon", "union toplantısı yarın"),
            (ChatChannel.Academy, "Lilo", "akademi görevi bitti"),
            (ChatChannel.Notice, "", "Fortress War 21:00'de başlayacak."),
            (ChatChannel.UniqueSpawn, "", "Tiger Girl"),
            (ChatChannel.UniqueKill, "Nightfall", "Cerberus"),
            (ChatChannel.AllGm, "[GM]Admin", "Sunucu 5 dk içinde bakıma girecek."),
        };
        foreach (var c in chats)
            AddChatMessage(new ChatMessage(c.Ch, c.From, 1, c.Text));

        AppendLog("[AĞ DENETİMİ] sro_client.exe beklenmeyen bağlantı: 203.0.113.7:443");
        AppendLog("Uyarı: Listen IP, gerçek Gateway IP ile aynı.");
        AppendLog("[ALARM] GM/Yetkili algılandı: [GM]Test");
        AppendLog("Proxy dinliyor: 127.0.0.1:15779");
        AppendLog("[Saldırı] Skill kullanılacak: Blade Force Strike (Lv.9) [#9001] (Saldırı)");
    }
}
#endif
