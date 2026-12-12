using ProjectNatanz.App.Ui;
using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Modules;
using ProjectNatanz.Core.Modules.AutoLogin;
using ProjectNatanz.Core.Platform;

namespace ProjectNatanz.App;

/// <summary>Oto giriş ve kasılma alanına dönüş: modül bağlantıları ve kartları.</summary>
public sealed partial class MainForm
{
    private ReturnToAreaController CreateReturnToArea()
    {
        var module = new ReturnToAreaController(_game, _settings.Route, _settings.Attack, () => _proxy, AppendLog)
        {
            IsPaused = () => _townLoop.IsBusy,
            MapPoints = () => _itemDb?.ReverseMapPoints ?? Array.Empty<ReverseMapPoint>(),
        };
        module.Failed += _ => RaiseAutomationAlarm("toast.route");
        module.RouteChanged += () => RunOnUi(RefreshRouteStatus);
        return module;
    }

    private AutoLoginController CreateAutoLogin() => new(_game, () => _settings.Login, AppendLog)
    {
        IsClientRunning = () => _clientWindow.IsClientRunning(),
        KillClient = () => _clientWindow.Kill(AppendLog),
        LaunchClient = () => RunOnUi(() => StartBot(byUser: false)),
        ResumeBot = () => _engine.StartAutomation(),
        Save = () => RunOnUi(() =>
        {
            SaveSettings(manual: false);
            RefreshAutoLoginStatus();
        }),
        GaveUp = () => RaiseAutomationAlarm("toast.autoLogin"),
        EnteredWorld = () => RunOnUi(() =>
        {
            if (_settings.Login.AutoLogin.HideClientAfterLogin && !_clientWindow.IsHidden)
                ToggleClientVisibility();
        }),
    };

    private void RaiseAutomationAlarm(string titleKey)
    {
        _soundPlayer.Play(_settings.Alerts.RouteSoundPath, _settings.Alerts.RouteVolumePercent, AlertSound.Route);
        RunOnUi(() => ShowToast(L.T(titleKey), L.T("toast.seeLog")));
    }

    // ---- Oto giriş kartı ----

    private readonly NLabel _autoLoginStatus = Hint("");

    private NCard BuildAutoLoginCard()
    {
        var s = _settings.Login.AutoLogin;
        var card = new NCard(L.T("login.card"), L.T("login.cardSub"));
        card.Header.Controls.Add(Check(L.T("snd.on"), () => s.Enabled, v => s.Enabled = v));

        var id = new NTextBox("", L.T("login.id"));
        BindText(id, () => s.AccountId, v => s.AccountId = v);
        var character = new NTextBox("", L.T("login.character"));
        BindText(character, () => s.CharacterName, v => s.CharacterName = v);

        // Kayıtlı şifre kutuya geri yazılmaz; yalnızca yeni şifre girilir.
        var password = new NTextBox("", L.T("login.passwordNew"));
        password.Inner.UseSystemPasswordChar = true;
        var savePassword = new NButton(L.T("login.savePassword"), Glyphs.Save) { Compact = true };
        savePassword.Click += (_, _) =>
        {
            if (password.Text.Length == 0) return;
            s.PasswordProtected = SecretProtector.Protect(password.Text);
            s.PasswordRejected = false;
            password.Text = "";
            AutoSaveSettings();
            RefreshAutoLoginStatus();
        };
        var forget = new NButton(L.T("login.forget"), Glyphs.Delete, ButtonKind.DangerOutline) { Compact = true };
        forget.Click += (_, _) =>
        {
            s.PasswordProtected = "";
            s.PinPacketsProtected = "";
            s.PasswordRejected = false;
            AutoSaveSettings();
            RefreshAutoLoginStatus();
        };

        var row = new NRow { EqualHeight = false, Spacing = Theme.Px(12) };
        row.Controls.Add(Field(L.T("login.id"), id).Weight(1, 160));
        row.Controls.Add(Field(L.T("login.character"), character).Weight(1, 160));
        card.Add(row);
        card.Add(Field(L.T("login.password"), FlowRow(password.Fill(200), savePassword, forget)));

        var record = new NButton(L.T("login.recordPin"), Glyphs.Keyboard) { Compact = true };
        record.Click += (_, _) =>
        {
            _autoLogin.RecordNextLogin = true;
            AppendLog(L.T("log.pinRecordArmed"));
        };
        card.Add(FlowRow(
            Lbl(L.T("login.attempts")),
            Number(() => s.MaxAttempts, 1, 5, v => s.MaxAttempts = v),
            Lbl(L.T("login.delay")),
            Number(() => s.RetryDelaySeconds, 5, 600, v => s.RetryDelaySeconds = v, L.T("login.seconds")),
            record));
        card.Add(Check(L.T("login.resume"), () => s.ResumeBot, v => s.ResumeBot = v).NoStretch());
        card.Add(Check(L.T("login.hideClient"), () => s.HideClientAfterLogin, v => s.HideClientAfterLogin = v).NoStretch());
        card.Add(_autoLoginStatus);
        _syncUiFromSettings.Add(RefreshAutoLoginStatus);
        RefreshAutoLoginStatus();
        return WithInfo(card, "autoLogin");
    }

    private void RefreshAutoLoginStatus()
    {
        var s = _settings.Login.AutoLogin;
        string password = L.T(s.PasswordRejected ? "login.passwordRejected" : s.PasswordProtected.Length > 0 ? "login.passwordSaved" : "login.passwordMissing");
        string pin = L.T(s.PinPacketsProtected.Length > 0 ? "login.pinSaved" : "login.pinNone");
        _autoLoginStatus.Text = $"{password}  •  {pin}";
    }

    // ---- Yol ve alana dönüş kartı ----

    private readonly NLabel _routeStatus = Hint("");
    private NButton? _recordRouteButton;

    private NCard BuildRouteCard()
    {
        var r = _settings.Route;
        var card = new NCard(L.T("route.card"), L.T("route.cardSub"));
        card.Header.Controls.Add(Check(L.T("snd.on"), () => r.ReturnEnabled, v => r.ReturnEnabled = v));
        card.Add(Check(L.T("route.resurrect"), () => r.ResurrectInTown, v => r.ResurrectInTown = v).NoStretch());

        _recordRouteButton = new NButton(L.T("route.record"), Glyphs.Location);
        _recordRouteButton.Click += (_, _) =>
        {
            if (!_returnToArea.IsRecording)
            {
                if (!_game.InGame) { AppendLog(L.T("log.routeNotInGame")); return; }
                _returnToArea.StartRecording();
            }
            else if (_returnToArea.StopRecording())
            {
                AutoSaveSettings();
            }
        };
        var clear = new NButton(L.T("route.clear"), Glyphs.Delete, ButtonKind.DangerOutline);
        clear.Click += (_, _) =>
        {
            if (_returnToArea.IsRecording || r.Points.Count == 0) return;
            if (!NDialog.Confirm(this, AppTitle, L.T("dlg.clearRoute"), L.T("dlg.yes"), L.T("dlg.no"), danger: true)) return;
            r.Points = new();
            r.ReverseMapId = 0;
            r.StartsInTown = true;
            AutoSaveSettings();
            RefreshRouteStatus();
        };
        card.Add(FlowRow(_recordRouteButton, clear));
        card.Add(_routeStatus);
        _syncUiFromSettings.Add(RefreshRouteStatus);
        RefreshRouteStatus();
        return WithInfo(card, "route");
    }

    private void RefreshRouteStatus()
    {
        if (_recordRouteButton == null || _returnToArea == null) return;
        var r = _settings.Route;
        bool recording = _returnToArea.IsRecording;
        _recordRouteButton.Text = L.T(recording ? "route.stop" : "route.record");
        if (recording)
            _routeStatus.Text = L.F("route.recording", _returnToArea.RecordedCount);
        else if (r.Points.Count == 0)
            _routeStatus.Text = L.T("route.none");
        else
        {
            string start = r.StartsInTown ? L.T("route.fromTown")
                : r.ReverseMapId != 0 ? L.F("route.fromReverse", MapPointName(r.ReverseMapId))
                : L.T("route.fromScroll");
            _routeStatus.Text = L.F("route.saved", r.Points.Count, r.Points.Count(p => p.IsTeleport), start);
        }
    }

    private string MapPointName(uint id)
    {
        var point = _itemDb?.ReverseMapPoints.FirstOrDefault(p => p.Id == id);
        return point != null && _itemDb!.TryGetRegionName(point.Position.RegionId, out string name) ? name : $"#{id}";
    }
}
