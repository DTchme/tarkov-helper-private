using System.IO;
using System.Net.Http;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TarkovHelper.Models;

namespace TarkovHelper.Services;

// Keep temporary modules out of the permanent Wiki station reconciliation.
internal static class WinterHideout
{
    internal const string TreeId = "5df8a81f8f77747fcf5f5702";
    private const string Generator = "5d3b396e33c48f02b81cd9f3";
    private const string StateKey = "holiday.tree.1.4";
    private static readonly (string Id, string Color, string Ko)[] Ornaments =
    [
        ("5df8a6a186f77412640e2e80", "Red", "빨간색"),
        ("5df8a72c86f77412640e2e83", "Silver", "은색"),
        ("5df8a77486f77412672a1e3f", "Violet", "보라색")
    ];

    // Offline fallback for this release only, not an assumed official end date or annual recurrence.
    internal static bool InWinterWindow(DateTimeOffset now) =>
        now.UtcDateTime is { Year: 2026, Month: 12 } or { Year: 2027, Month: 1 };

    internal static bool IsAvailable(string json)
    {
        using var document = JsonDocument.Parse(json);
        var data = document.RootElement.GetProperty("data");
        if (!data.TryGetProperty(Generator, out _) || data.EnumerateObject().Count() < 20)
            throw new InvalidDataException("은신처 활성화 자료 불완전");
        if (!data.TryGetProperty(TreeId, out var tree)) return false;
        var level = tree.GetProperty("levels")[0];
        var items = level.GetProperty("itemRequirements");
        var station = level.GetProperty("stationLevelRequirements");
        // English Wiki Hideout rev 370568: one of each ornament (FIR), generator level 1.
        if (tree.GetProperty("areaType").GetInt32() != 21 || level.GetProperty("level").GetInt32() != 1 ||
            station.GetArrayLength() != 1 || station[0].GetProperty("station").GetString() != Generator ||
            station[0].GetProperty("level").GetInt32() != 1 || items.GetArrayLength() != Ornaments.Length ||
            !Ornaments.All(o => items.EnumerateArray().Any(i => i.GetProperty("item").GetString() == o.Id &&
                i.GetProperty("count").GetInt32() == 1 && i.GetProperty("attributes").GetProperty("foundInRaid").GetBoolean())))
            throw new InvalidDataException("크리스마스트리 조건 재확인 필요");
        return true;
    }

    internal static async Task<bool> RefreshAsync(string path, HttpClient client, CancellationToken token = default)
    {
        if (!InWinterWindow(DateTimeOffset.UtcNow)) return false;
        var enabled = IsAvailable(await client.GetStringAsync("https://json.tarkov.dev/regular/hideout", token));
        await using var db = new SqliteConnection($"Data Source={path};Mode=ReadWrite");
        await db.OpenAsync(token);
        await using var update = new SqliteCommand(@"
            INSERT INTO AppSettings (Key,Value,UpdatedAt) VALUES (@key,@state,@time)
            ON CONFLICT(Key) DO UPDATE SET Value=excluded.Value,UpdatedAt=excluded.UpdatedAt
            WHERE AppSettings.Value<>excluded.Value", db);
        update.Parameters.AddWithValue("@key", StateKey);
        update.Parameters.AddWithValue("@state", enabled ? "1" : "0");
        update.Parameters.AddWithValue("@time", DateTime.UtcNow.ToString("o"));
        return await update.ExecuteNonQueryAsync(token) > 0;
    }

    internal static async Task<bool> IsEnabledAsync(SqliteConnection db, DateTimeOffset now)
    {
        if (!InWinterWindow(now)) return false;
        await using var query = new SqliteCommand("SELECT Value FROM AppSettings WHERE Key=@key", db);
        query.Parameters.AddWithValue("@key", StateKey);
        return await query.ExecuteScalarAsync() is not "0";
    }

    internal static async Task AddTreeAsync(SqliteConnection db, List<HideoutModule> stations, DateTimeOffset now)
    {
        if (!InWinterWindow(now) || stations.Any(s => s.Id == TreeId || s.NormalizedName == "christmas-tree")) return;
        var generator = stations.FirstOrDefault(s => s.Id == Generator);
        if (generator == null) return;
        if (!await IsEnabledAsync(db, now)) return;
        var level = new HideoutLevel { Level = 1 };
        level.StationLevelRequirements.Add(new HideoutStationRequirement
        {
            StationId = generator.Id, StationName = generator.Name, StationNameKo = generator.NameKo,
            StationNameJa = generator.NameJa, Level = 1
        });
        foreach (var item in OrnamentItems())
            level.ItemRequirements.Add(new HideoutItemRequirement
            {
                ItemId = item.Id, ItemNormalizedName = item.Id, ItemName = item.Name,
                ItemNameKo = item.NameKo, Count = 1, FoundInRaid = true, IconLink = item.IconLink
            });
        stations.Add(new HideoutModule
        {
            Id = TreeId, NormalizedName = "christmas-tree", Name = "Christmas Tree",
            NameKo = "크리스마스트리 (기간 한정)", Levels = [level],
            ImageLink = "https://assets.tarkov.dev/station-christmas-tree.png"
        });
    }

    internal static IEnumerable<TarkovItem> OrnamentItems() => Ornaments.Select(o => new TarkovItem
    {
        Id = o.Id, Name = $"Christmas tree ornament ({o.Color})", NameKo = $"크리스마스트리 장식 ({o.Ko})",
        NormalizedName = "christmas-tree-ornament-" + o.Color.ToLowerInvariant(),
        WikiLink = $"https://escapefromtarkov.fandom.com/wiki/Christmas_tree_ornament_({o.Color})",
        IconLink = $"https://assets.tarkov.dev/{o.Id}-icon.webp", Category = "Barter item"
    });
}
