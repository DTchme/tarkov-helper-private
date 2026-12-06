namespace TarkovHelper.Models.Map;

/// <summary>Defaults for the main map tab, not the overlay minimap.</summary>
internal static class MapViewDefaults
{
    internal const double Zoom = 0.30;
    internal const bool AutoCenter = false;

    internal static bool ReadAutoCenter(string? value) =>
        bool.TryParse(value, out var enabled) ? enabled : AutoCenter;
}
