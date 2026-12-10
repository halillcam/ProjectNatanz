using ProjectNatanz.App.Ui;
using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Modules;

namespace ProjectNatanz.App;

/// <summary>Sağ üst bildirimler, unique / eşya seçim listeleri ve bilgi (ⓘ) düğmeleri.</summary>
public sealed partial class MainForm
{
    private const int MaxToasts = 4;
    private readonly List<NToast> _toasts = new();
    private readonly List<NSearchPicker> _dataPickers = new();
    private readonly ToolTip _infoTip = new();
    private IReadOnlyList<PickEntry> _uniqueEntries = Array.Empty<PickEntry>();
    private IReadOnlyList<PickEntry> _itemEntries = Array.Empty<PickEntry>();

    // ---- Bildirimler ----

    private void OnAlertRaised(AlertKind kind, string name)
    {
        string title = L.T(kind == AlertKind.UniqueSpawned ? "toast.unique" : "toast.item");
        RunOnUi(() => ShowToast(title, name));
    }

    private void ShowToast(string title, string message)
    {
        if (_isBotHidden)
        {
            _trayIcon.ShowBalloonTip(5000, title, message, ToolTipIcon.Info);
            return;
        }
        if (_toasts.Count >= MaxToasts)
        {
            var oldest = _toasts[0];
            _toasts.RemoveAt(0);
            oldest.Dispose();
        }
        var toast = new NToast(title, message) { Anchor = AnchorStyles.Top | (Theme.Rtl ? AnchorStyles.Left : AnchorStyles.Right) };
        toast.Dismissed += t =>
        {
            _toasts.Remove(t);
            ArrangeToasts();
        };
        _toasts.Add(toast);
        Controls.Add(toast);
        ArrangeToasts();
        toast.BringToFront();
    }

    private void ArrangeToasts()
    {
        for (int i = 0; i < _toasts.Count; i++)
        {
            var t = _toasts[i];
            int x = ClientSize.Width - t.Width - Theme.Px(16);
            // RightToLeftLayout pencerede koordinatlar zaten aynalanır.
            t.Location = new Point(x, Theme.Px(72) + i * (t.Height + Theme.Px(8)));
        }
    }

    // ---- Unique / eşya listeleri (Media.pk2) ----

    private NSearchPicker UniquePicker(Func<List<string>> selected, string menuOn, string menuOff) =>
        RegisterPicker(new NSearchPicker(() => _uniqueEntries, selected, (key, on) => SetListed(selected(), key, on),
            L.T("pick.searchUnique"), L.T("pick.uniqueEmpty"), menuOn, menuOff)
        { ShowAllWhenEmpty = true });

    private NSearchPicker ItemPicker(Func<List<string>> selected) =>
        RegisterPicker(new NSearchPicker(() => _itemEntries, selected, (key, on) => SetListed(selected(), key, on),
            L.T("pick.searchItem"), L.T("pick.itemEmpty"), L.T("menu.setAlarm"), L.T("menu.removeAlarm"), ItemKeyText));

    private NSearchPicker RegisterPicker(NSearchPicker picker)
    {
        _dataPickers.Add(picker);
        _syncUiFromSettings.Add(picker.Reload);
        picker.Reload();
        return picker;
    }

    private void SetListed(List<string> list, string key, bool on)
    {
        list.RemoveAll(k => k.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (on) list.Add(key);
        AutoSaveSettings();
    }

    private static string ItemKeyText(string key)
    {
        int bar = key.LastIndexOf('|');
        if (bar < 0) return key;
        string sox = key[(bar + 1)..] switch { "1" => " (SOS)", "2" => " (SOM)", "3" => " (SUN)", _ => "" };
        return key[..bar] + sox;
    }

    /// <summary>Media.pk2 yüklenince (arka planda) seçim listelerini doldurur.</summary>
    private void LoadPickerData(ItemDatabase db)
    {
        var uniques = db.UniqueNames.Select(n => new PickEntry(n, n)).ToList();
        var items = db.Items
            .Where(i => !i.IsGold)
            .Select(i => i.AlarmKey)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(k => new PickEntry(k, ItemKeyText(k)))
            .OrderBy(e => e.Text, StringComparer.OrdinalIgnoreCase)
            .ToList();
        RunOnUi(() =>
        {
            _uniqueEntries = uniques;
            _itemEntries = items;
            foreach (var picker in _dataPickers) picker.Reload();
        });
    }

    // ---- Bilgi düğmeleri ----

    /// <summary>ⓘ düğmesi: help.{key} metnini (ne işe yarar, nasıl kullanılır, ne zaman çalışır) açar.</summary>
    private NButton InfoButton(string key, string title)
    {
        var button = new NButton("", Glyphs.Info, ButtonKind.Ghost) { IconOnly = true, Compact = true };
        _infoTip.SetToolTip(button, L.T("help.tooltip"));
        button.Click += (_, _) => NDialog.Info(this, title, L.T("help." + key), L.T("dlg.ok"));
        return button;
    }

    /// <summary>Kart başlığının sağına ⓘ ekler.</summary>
    private NCard WithInfo(NCard card, string key)
    {
        card.Header.Controls.Add(InfoButton(key, card.Title ?? AppTitle));
        return card;
    }
}
