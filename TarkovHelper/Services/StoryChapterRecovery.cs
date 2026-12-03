using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TarkovHelper.Services;

/// <summary>Replays only missing story objectives from the reviewed pre-update snapshot.</summary>
internal static class StoryChapterRecovery
{
    private static readonly string Snapshot = Path.Combine(AppContext.BaseDirectory, "Assets", "DB", "Data", "story_chapters_recovery.json");

    internal static async Task<int> ApplyAsync(string databasePath, CancellationToken cancellationToken = default)
    {
        await using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath, Mode = SqliteOpenMode.ReadWrite, ForeignKeys = true
        }.ToString());
        await db.OpenAsync(cancellationToken);
        await using var tx = db.BeginTransaction();
        async Task<int> Execute(string sql, params (string Key, object Value)[] parameters)
        {
            await using var command = new SqliteCommand(sql, db, tx);
            foreach (var (key, value) in parameters) command.Parameters.AddWithValue(key, value);
            return await command.ExecuteNonQueryAsync(cancellationToken);
        }
        async Task<object?> Scalar(string sql, params (string Key, object Value)[] parameters)
        {
            await using var command = new SqliteCommand(sql, db, tx);
            foreach (var (key, value) in parameters) command.Parameters.AddWithValue(key, value);
            return await command.ExecuteScalarAsync(cancellationToken);
        }
        await Execute("CREATE TABLE IF NOT EXISTS StoryRecoveryState (Version INTEGER PRIMARY KEY);");
        if (await Scalar("SELECT Version FROM StoryRecoveryState WHERE Version=1;") != null) return 0;
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(Snapshot, cancellationToken));
        var chapters = document.RootElement.EnumerateArray().ToArray();
        if (chapters.Length != 6 || chapters.Sum(c => c.GetProperty("Objectives").GetArrayLength()) != 111)
            throw new InvalidDataException("Incomplete story chapter recovery snapshot.");
        await Execute(@"
            CREATE TABLE IF NOT EXISTS WikiQuestSyncState (PageTitle TEXT PRIMARY KEY,RevisionId INTEGER NOT NULL,UpdatedAt TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS WikiQuestMetadata (
                QuestId TEXT PRIMARY KEY,RequirementNotes TEXT,HasUnverifiedRequirements INTEGER NOT NULL DEFAULT 0,UpdatedAt TEXT NOT NULL);");

        // Use only static table names and intersect snapshot fields with the installed schema.
        var tableColumns = new Dictionary<string, HashSet<string>>();
        foreach (var table in new[] { "Quests", "QuestObjectives", "QuestRequiredItems", "WikiQuestMetadata", "WikiQuestSyncState" })
        {
            await using var cmd = new SqliteCommand($"PRAGMA table_info({table});", db, tx);
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            var columns = new HashSet<string>(StringComparer.Ordinal);
            while (await reader.ReadAsync(cancellationToken)) columns.Add(reader.GetString(1));
            if (columns.Count == 0) throw new InvalidDataException($"Missing table {table}.");
            tableColumns.Add(table, columns);
        }
        async Task<int> Insert(string table, JsonElement row, bool skipExisting = false)
        {
            var fields = row.EnumerateObject().Where(field => tableColumns[table].Contains(field.Name)).ToArray();
            var parameters = new (string Key, object Value)[fields.Length];
            for (var i = 0; i < fields.Length; i++)
            {
                var field = fields[i];
                object value = field.Value.ValueKind switch
                {
                    JsonValueKind.Null => DBNull.Value,
                    JsonValueKind.String => field.Value.GetString()!,
                    JsonValueKind.Number => field.Value.GetInt64(),
                    _ => throw new InvalidDataException($"Unexpected field: {field.Name}")
                };
                if (field.Name == "ItemId" && value is string item &&
                    await Scalar("SELECT 1 FROM Items WHERE Id=@id;", ("@id", item)) == null) value = DBNull.Value;
                parameters[i] = ($"@p{i}", value);
            }
            var columns = string.Join(",", fields.Select(f => "\"" + f.Name.Replace("\"", "\"\"") + "\""));
            var values = string.Join(",", parameters.Select(p => p.Key));
            return await Execute($"INSERT INTO {table} ({columns}) VALUES ({values})" +
                (skipExisting ? " ON CONFLICT DO NOTHING;" : ";"), parameters);
        }

        var restored = 0;
        foreach (var chapter in chapters)
        {
            var quest = chapter.GetProperty("Quest");
            var id = quest.GetProperty("Id").GetString()!;
            var title = quest.GetProperty("NameEN").GetString()!;
            var revision = chapter.GetProperty("Revision");
            var verified = revision.GetProperty("RevisionId").GetInt64();
            var observed = await Scalar("SELECT RevisionId FROM WikiQuestSyncState WHERE PageTitle=@title;", ("@title", title));
            if (observed is long newer && newer > verified) continue;
            if (await Scalar("SELECT 1 FROM QuestObjectives WHERE QuestId=@id LIMIT 1;", ("@id", id)) != null) continue;
            if (await Scalar("SELECT 1 FROM Quests WHERE NameEN=@title AND Id<>@id;", ("@title", title), ("@id", id)) != null) continue;
            if (await Scalar("SELECT 1 FROM Quests WHERE Id=@id AND (COALESCE(BsgId,'')<>'' OR COALESCE(NameEN,'')<>@title);",
                ("@id", id), ("@title", title)) != null) throw new InvalidDataException($"Story quest ID collision: {title}");
            await Insert("Quests", quest, skipExisting: true);
            var location = quest.GetProperty("Location").GetString();
            if (!string.IsNullOrWhiteSpace(location))
                await Execute("UPDATE Quests SET Location=@map WHERE Id=@id AND COALESCE(TRIM(Location),'')='';", ("@map", location), ("@id", id));
            foreach (var objective in chapter.GetProperty("Objectives").EnumerateArray())
                restored += await Insert("QuestObjectives", objective);
            if (await Scalar("SELECT 1 FROM QuestRequiredItems WHERE QuestId=@id LIMIT 1;", ("@id", id)) == null)
                foreach (var item in chapter.GetProperty("Items").EnumerateArray()) await Insert("QuestRequiredItems", item);
            foreach (var meta in chapter.GetProperty("Metadata").EnumerateArray()) await Insert("WikiQuestMetadata", meta, skipExisting: true);
            await Insert("WikiQuestSyncState", revision, skipExisting: true);
            await Execute("UPDATE WikiQuestSyncState SET RevisionId=@revision, UpdatedAt=@updated WHERE PageTitle=@title AND RevisionId<@revision;",
                ("@revision", verified), ("@updated", revision.GetProperty("UpdatedAt").GetString()!), ("@title", title));
        }
        await Execute("INSERT INTO StoryRecoveryState VALUES (1);");
        await tx.CommitAsync(cancellationToken);
        return restored;
    }
}
