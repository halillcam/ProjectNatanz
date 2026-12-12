using System.Reflection;

namespace ProjectNatanz.App.Ui;

/// <summary>
/// Canlı tema değişimi: kontroller ctor'da tema renklerini saklar (BackColor, Accent, renk dizileri...).
/// Eski tema renginin yeni temadaki karşılığı bulunur ve açık kontrol ağacındaki tüm renk alanları yerinde güncellenir.
/// Çizim anında Theme.X okuyan yerler zaten yeni renkleri kullanır.
/// </summary>
internal static class ThemeRemap
{
    private static readonly FieldInfo[] ThemeColors = typeof(Theme)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.FieldType == typeof(Color))
        .ToArray();

    private static readonly Dictionary<Type, FieldInfo[]> FieldCache = new();

    /// <summary>Temayı değiştirir ve eski renk → yeni renk eşlemesini döndürür.</summary>
    public static Dictionary<int, Color> Switch(string id)
    {
        var before = ThemeColors.Select(f => (Color)f.GetValue(null)!).ToArray();
        Theme.Apply(id);
        var map = new Dictionary<int, Color>();
        for (int i = 0; i < ThemeColors.Length; i++)
        {
            var oldC = before[i];
            var newC = (Color)ThemeColors[i].GetValue(null)!;
            int key = oldC.ToArgb();
            if (oldC.A == 0 || key == Color.White.ToArgb() || key == Color.Black.ToArgb()) continue;
            map.TryAdd(key, newC);
        }
        return map;
    }

    private static Color Map(Color c, Dictionary<int, Color> map) => map.TryGetValue(c.ToArgb(), out var n) ? n : c;

    public static void Apply(Control root, Dictionary<int, Color> map)
    {
        RemapObject(root, map);
        root.BackColor = Map(root.BackColor, map);
        root.ForeColor = Map(root.ForeColor, map);
        if (root.ContextMenuStrip is { } cms) RemapMenu(cms, map);
        foreach (Control child in root.Controls)
            Apply(child, map);
    }

    public static void RemapMenu(ToolStrip strip, Dictionary<int, Color> map)
    {
        strip.BackColor = Map(strip.BackColor, map);
        strip.ForeColor = Map(strip.ForeColor, map);
        foreach (ToolStripItem item in strip.Items)
        {
            item.BackColor = Map(item.BackColor, map);
            item.ForeColor = Map(item.ForeColor, map);
        }
    }

    /// <summary>Kontrolün kendi (WinForms taban sınıfları dışındaki) Color / Color? / Color[] alanlarını eşler.</summary>
    private static void RemapObject(object o, Dictionary<int, Color> map)
    {
        var type = o.GetType();
        if (!FieldCache.TryGetValue(type, out var fields))
        {
            var list = new List<FieldInfo>();
            for (var t = type; t != null && t.Namespace?.StartsWith("System.Windows.Forms") != true; t = t.BaseType)
                foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                    if (f.FieldType == typeof(Color) || f.FieldType == typeof(Color?) || f.FieldType == typeof(Color[]))
                        list.Add(f);
            FieldCache[type] = fields = list.ToArray();
        }
        foreach (var f in fields)
        {
            try
            {
                switch (f.GetValue(o))
                {
                    case Color c: f.SetValue(o, Map(c, map)); break;
                    case Color[] arr:
                        for (int i = 0; i < arr.Length; i++) arr[i] = Map(arr[i], map);
                        break;
                }
            }
            catch (FieldAccessException) { }
        }
    }
}
