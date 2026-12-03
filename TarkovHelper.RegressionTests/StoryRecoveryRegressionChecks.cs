using Microsoft.Data.Sqlite;
using TarkovHelper.Services;

internal static class StoryRecoveryRegressionChecks
{
    internal static void Run()
    {
        var temp = Path.Combine(Path.GetTempPath(), "tarkov-story-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var seed = Path.Combine(temp, "Seed");
            Directory.CreateDirectory(seed);
            foreach (var file in new[] { "tarkov_data.db", "db_version.txt", "map_configs.json" })
                File.Copy(Path.Combine(AppContext.BaseDirectory, "Assets", "Seed", file), Path.Combine(seed, file));
            PackagedDataSeed.Ensure(temp);
            var database = Path.Combine(temp, "tarkov_data.db");
            var config = Path.Combine(temp, "DB", "Data", "map_configs.json");
            var version = Path.Combine(temp, "db_version.txt");
            File.WriteAllText(config, "custom map calibration");
            File.WriteAllText(version, "existing Wiki version");

            var initial = Count(database, "SELECT COUNT(*) FROM QuestObjectives;");
            Check(StoryChapterRecovery.ApplyAsync(database).GetAwaiter().GetResult() == 111, "Fresh seed must recover six chapters");
            Check(StoryChapterRecovery.ApplyAsync(database).GetAwaiter().GetResult() == 0, "Recovery must be idempotent");
            PackagedDataSeed.Ensure(temp);
            Check(File.ReadAllText(config) == "custom map calibration" && File.ReadAllText(version) == "existing Wiki version", "Seed must preserve local settings and version");
            Check(Count(database, "SELECT COUNT(*) FROM QuestObjectives;") == initial + 111, "Re-seeding must keep existing objectives");
            Check(Count(database, "SELECT COUNT(*) FROM QuestObjectives WHERE QuestId='fandom_534d9b985718ef3918d893ea';") == 6, "Restore the original chapter identity");

            var changed = Path.Combine(temp, "changed.db");
            File.Copy(Path.Combine(seed, "tarkov_data.db"), changed);
            using (var db = new SqliteConnection($"Data Source={changed}"))
            {
                db.Open();
                using var cmd = new SqliteCommand(@"
                    INSERT INTO WikiQuestSyncState VALUES ('Blue Fire',999999,'new');
                    INSERT INTO QuestObjectives (Id,QuestId,Description) VALUES ('test-preserved-goal','fandom_aa50812804b5f0e3f32a9ab1','new objective');", db);
                cmd.ExecuteNonQuery();
            }
            Check(StoryChapterRecovery.ApplyAsync(changed).GetAwaiter().GetResult() == 81, "Skip chapters with newer sources or existing goals");
            Check(Count(changed, "SELECT COUNT(*) FROM QuestObjectives WHERE QuestId='fandom_aa50812804b5f0e3f32a9ab1';") == 1, "Keep live goal unchanged");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(temp, true);
        }
    }

    private static long Count(string database, string sql)
    {
        using var db = new SqliteConnection($"Data Source={database}");
        db.Open();
        using var cmd = new SqliteCommand(sql, db);
        return (long)cmd.ExecuteScalar()!;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
