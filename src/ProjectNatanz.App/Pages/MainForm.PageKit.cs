using ProjectNatanz.App.Ui;

namespace ProjectNatanz.App;

/// <summary>Sayfa kurucularının ortak yardımcıları (başlık, alan, ayar bağlama).</summary>
public sealed partial class MainForm
{
    private static NStack NewPage(string title, string subtitle, params Control[] headerRight)
    {
        var page = new NStack
        {
            Padding = new Padding(Theme.Px(Theme.PageMargin)),
            Spacing = Theme.Px(Theme.Gap),
            BackColor = Theme.Background,
        };
        var head = new NFlow { SpacingX = Theme.Px(10), SpacingY = Theme.Px(10) };
        var titles = new NStack { Spacing = Theme.Px(2) };
        titles.Controls.Add(new NLabel(title, Theme.PageTitle));
        titles.Controls.Add(new NLabel(subtitle, Theme.Body, Theme.OnSurfaceVariant) { Wrap = true });
        head.Controls.Add(titles.Fill(280));
        foreach (var c in headerRight) head.Controls.Add(c);
        page.Controls.Add(head);
        return page;
    }

    private static NLabel Lbl(string text) => new(text, Theme.Label, Theme.OnSurfaceVariant);

    private static NLabel SectionLabel(string text) => new(text, Theme.LabelStrong, Theme.OnSurfaceVariant);

    private static NLabel Hint(string text) => new(text, Theme.Small, Theme.OnSurfaceVariant) { Wrap = true };

    private static NFlow FlowRow(params Control[] controls)
    {
        var f = new NFlow();
        f.Controls.AddRange(controls);
        return f;
    }

    /// <summary>Üstte küçük etiket, altta kontrol.</summary>
    private static NStack Field(string label, Control control, bool stretch = true)
    {
        var s = new NStack { Spacing = Theme.Px(5) };
        s.Controls.Add(new NLabel(label, Theme.Small, Theme.OnSurfaceVariant));
        s.Controls.Add(stretch ? control : control.NoStretch());
        return s;
    }

    /// <summary>Başlık + liste + isteğe bağlı alt düğmeler.</summary>
    private static NStack ListColumn(Control header, NListView list, params Control[] below)
    {
        var s = new NStack { Spacing = Theme.Px(8) };
        s.Controls.Add(header);
        s.Controls.Add(list);
        if (below.Length > 0) s.Controls.Add(FlowRow(below));
        return s;
    }

    private static NRow CardRow(params Control[] cards)
    {
        var r = new NRow();
        r.Controls.AddRange(cards);
        return r;
    }

    private NToggle Check(string text, Func<bool> getter, Action<bool> setter)
    {
        var t = new NToggle(text, getter());
        t.CheckedChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            setter(t.Checked);
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => t.Checked = getter());
        return t;
    }

    private NChip Chip(string text, Func<bool> getter, Action<bool> setter, Color? accent = null)
    {
        var c = new NChip(text, accent, getter()) { ShowDot = false };
        c.CheckedChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            setter(c.Checked);
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => c.Checked = getter());
        return c;
    }

    private NStepper Number(Func<int> getter, int min, int max, Action<int> setter, string suffix = "")
    {
        var n = new NStepper(min, max, getter(), suffix);
        n.ValueChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            setter(n.Value);
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => n.Value = Math.Clamp(getter(), min, max));
        return n;
    }

    private NSlider VolumeSlider(Func<int> getter, Action<int> setter, int width)
    {
        var s = new NSlider(0, 100, getter()) { Width = Theme.Px(width) };
        s.ValueChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            setter(s.Value);
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => s.Value = Math.Clamp(getter(), 0, 100));
        return s;
    }

    /// <summary>Metin kutusunu ayara bağlar (otomatik kayıt + profil senkronu).</summary>
    private void BindText(NTextBox box, Func<string> getter, Action<string> setter)
    {
        box.Text = getter();
        box.TextChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            setter(box.Text.Trim());
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => { if (box.Text.Trim() != getter()) box.Text = getter(); });
    }
}
