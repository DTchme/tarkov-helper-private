namespace TarkovHelper.Models.Map;

/// <summary>Main map view defaults and extraction preferences shared with the minimap.</summary>
internal static class MapViewDefaults
{
    internal const double Zoom = 0.30;
    internal const bool AutoCenter = false;
    internal const bool ShowScavExtracts = false;

    internal static (bool Pmc, bool Scav) ExtractsForRaid(RaidType raid, bool savedPmc, bool savedScav) =>
        raid switch
        {
            RaidType.PMC => (true, false),
            RaidType.Scav => (false, true),
            _ => (savedPmc, savedScav)
        };

    internal static bool ReadAutoCenter(string? value) =>
        bool.TryParse(value, out var enabled) ? enabled : AutoCenter;
}
