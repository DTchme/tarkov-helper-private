using System.Text.Json;
using Microsoft.Data.Sqlite;
using TarkovHelper.Models;
using TarkovHelper.Models.Map;

namespace TarkovHelper.Services;

/// <summary>Restore known world points only for the pickups confirmed in the English Wiki guide.</summary>
internal static class WikiPickupLocationPolicy
{
    private sealed record Pickup(string GameId, string Map, string Goal, string Where, LocationPoint Position, string? OlderGoal = null);
    private static readonly Pickup[] Pickups =
    {
        new("597a0b2986f77426d66c0633", "Customs", "any evidence on Customs that could help with the investigation",
            "3층 기숙사 2층 220호 · 책상 위 노트북의 플래시 드라이브", new(194.4376319697442, 0, 172.08908533865008, "level2")),
        new("597a0b2986f77426d66c0633", "Customs", "any information on Customs that could help with the investigation",
            "3층 기숙사 2층 220호 · 금속 선반 바인더 사이의 봉인된 편지", new(193.83124630685347, 0, 172.03988072735615, "level2")),
        new("5a27bc3686f7741c73584026", "Shoreline", "list of the resort's tenants on Shoreline",
            "리조트 관리동(극장동) 최상층 동쪽 사무실 책상", new(-267.2816, 2, -145.55899999999997, "level2"),
            "a list of the resort's tenants on Shoreline"),
        new("5a27bc6986f7741c7358402b", "Shoreline", "any information on Artyom's work on Shoreline",
            "리조트 동관 328호 · PC 위 하드 드라이브", new(-357.7475999999999, 3, -76.69299999999998, "level3"),
            "information on Artyom's work on Shoreline"),
        new("5edac63b930f5454f51e128b", "The Lab", "any information about Sanitar's work",
            "2층 G22 맞은편 새니타 방 · 왼쪽 책상 노트북", new(-163.17135478924376, 2, -337.81307119552105, "level2"),
            "information about Sanitar's work")
    };

    internal static async Task<int> ApplyAsync(SqliteConnection connection, SqliteTransaction transaction,
        IReadOnlySet<string> eligible, CancellationToken cancellationToken)
    {
        var changed = 0;
        foreach (var pickup in Pickups)
        {
            var matches = new List<string>();
            await using (var select = new SqliteCommand(@"
                SELECT q.Id,o.Id,o.Description,COALESCE(NULLIF(TRIM(o.MapName),''),q.Location,'')
                FROM QuestObjectives o JOIN Quests q ON q.Id=o.QuestId
                WHERE q.BsgId=@game AND o.ObjectiveType IN ('Collect','FindQuestItem');", connection, transaction))
            {
                select.Parameters.AddWithValue("@game", pickup.GameId);
                await using var reader = await select.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    if (!eligible.Contains(reader.GetString(0)) || reader.IsDBNull(2) ||
                        !MapConfig.MapNamesMatch(reader.GetString(3), pickup.Map)) continue;
                    var description = reader.GetString(2).Trim();
                    var separator = description.IndexOf(':');
                    if (separator >= 0) description = description[(separator + 1)..].Trim();
                    if (description.Equals(pickup.Goal, StringComparison.OrdinalIgnoreCase) ||
                        description.Equals(pickup.OlderGoal, StringComparison.OrdinalIgnoreCase))
                        matches.Add(reader.GetString(1));
                }
            }
            if (matches.Count != 1) continue;
            await using var update = new SqliteCommand(@"
                UPDATE QuestObjectives SET MapName=@map,LocationName=@name,LocationPoints=@points WHERE Id=@id
                AND COALESCE(TRIM(LocationPoints),'') IN ('','[]') AND COALESCE(TRIM(OptionalPoints),'') IN ('','[]');", connection, transaction);
            update.Parameters.AddWithValue("@id", matches[0]);
            update.Parameters.AddWithValue("@map", pickup.Map);
            update.Parameters.AddWithValue("@name", pickup.Where);
            update.Parameters.AddWithValue("@points", JsonSerializer.Serialize(new[] { pickup.Position }));
            changed += await update.ExecuteNonQueryAsync(cancellationToken);
        }
        return changed;
    }
}
