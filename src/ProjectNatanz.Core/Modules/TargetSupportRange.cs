using ProjectNatanz.Core.Config;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Modules;

/// <summary>Target Support menzil kuralı: sınırsız seçiliyse her mesafe; değilse kullanıcı menzili (metre).</summary>
public static class TargetSupportRange
{
    public const int MinMeters = 5;
    public const int MaxMeters = 1000;

    public static bool IsInRange(TargetSupportSettings settings, Position me, Position target)
    {
        if (settings.UnlimitedRange || !me.IsValid || !target.IsValid)
            return true;
        int maxMeters = Math.Clamp(settings.MaxRangeMeters, MinMeters, MaxMeters);
        return me.DistanceTo(target) <= maxMeters;
    }
}
