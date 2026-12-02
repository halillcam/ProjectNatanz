using System.Collections;
using System.Reflection;

namespace ProjectNatanz.Core.Config;

public static class SettingsCopier
{
    /// <summary>
    /// <paramref name="source"/> nesnesinin yazılabilir tüm özelliklerini, mevcut referansı bozmadan
    /// <paramref name="target"/> üzerine kopyalar (listeler kopyalanarak yeni örnek oluşturulur).
    /// </summary>
    public static void CopyInto<T>(T source, T target) where T : class
    {
        foreach (var prop in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!prop.CanRead || !prop.CanWrite) continue;
            object? value = prop.GetValue(source);
            if (value is IList list && prop.PropertyType.IsGenericType)
            {
                var copy = (IList)Activator.CreateInstance(prop.PropertyType)!;
                foreach (var item in list) copy.Add(item);
                value = copy;
            }
            prop.SetValue(target, value);
        }
    }
}
