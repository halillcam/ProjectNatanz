using ProjectNatanz.Core.Config;

namespace ProjectNatanz.Core.Modules;

/// <summary>
/// Otomatik Res üye ataması: partide birden fazla res'çi varken her biri yalnızca kendi listesindeki üyeleri kaldırır.
/// Liste boşsa tüm parti üyeleri reslenir (eski davranış). Ad eşleşmesi büyük/küçük harf duyarsızdır.
/// </summary>
public static class ResTargetFilter
{
    /// <summary>Bu bot <paramref name="name"/> adlı üyeyi resleyebilir mi?</summary>
    public static bool IsAssigned(string? name, PartyCommandSettings settings)
    {
        if (settings.ResTargets.Count == 0) return true;
        return IsListed(name, settings);
    }

    /// <summary>Üye res listesinde açıkça var mı? (Boş liste = hiçbiri.)</summary>
    public static bool IsListed(string? name, PartyCommandSettings settings)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        string trimmed = name.Trim();
        return settings.ResTargets.ToArray().Any(t => t.Trim().Equals(trimmed, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Listeye ekler; zaten varsa false.</summary>
    public static bool Add(string? name, PartyCommandSettings settings)
    {
        if (string.IsNullOrWhiteSpace(name) || IsListed(name, settings)) return false;
        settings.ResTargets.Add(name.Trim());
        return true;
    }

    /// <summary>Listeden çıkarır; yoksa false.</summary>
    public static bool Remove(string? name, PartyCommandSettings settings)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        string trimmed = name.Trim();
        return settings.ResTargets.RemoveAll(t => t.Trim().Equals(trimmed, StringComparison.OrdinalIgnoreCase)) > 0;
    }
}
