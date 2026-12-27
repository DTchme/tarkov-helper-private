using Microsoft.Data.Sqlite;
using TarkovHelper.Models;
using TarkovHelper.Services;

internal static class WinterRegressionChecks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        var visible = QuestProfileScopeService.IsVisibleForProfile;
        foreach (var pair in QuestProfileScopeService.Untar)
        {
            var task = new TarkovTask { Name = pair.Key, Ids = [pair.Value] };
            Check(visible(task, ProfileType.SeasonalPvp) && !visible(task, ProfileType.Pve) &&
                !visible(task, ProfileType.Pvp), pair.Key + " leaked across profiles");
        }
        Check(!visible(new() { Name = "Lay the Cable" }, ProfileType.Pve), "bare Wiki title");
        Check(!visible(new() { Name = "Uninvited Guests - Part 1" }, ProfileType.SeasonalPvp), "past season");
        Check(!visible(new() { Name = "In and Out", Ids = ["fandom_old"], LogSyncSupported = false },
            ProfileType.SeasonalPvp), "old event reused as UNTAR");
        Check(visible(new() { Name = "The Guiding Hand - Invitation" }, ProfileType.Pve), "shared task hidden");
        Check(visible(new() { Name = "Peacekeeping Mission" }, ProfileType.Pvp), "unrelated task hidden");
        var car = new MapMarker { Name = "Dorms V-Ex", MapKey = "Customs", Type = MarkerType.PmcExtraction,
            ExtractionDetails = new ExtractionCatalogEntry { Name = "Dorms V-Ex", Requirements = "5000 RUB" } };
        var seasonal = TarkovHelper.Services.Map.ExtractService.TooltipFor(car, ProfileType.SeasonalPvp);
        Check(seasonal.Contains("EUR") && !seasonal.Contains("RUB") &&
            TarkovHelper.Services.Map.ExtractService.TooltipFor(car, ProfileType.Pve).Contains("RUB"),
            "vehicle currency must not cross profiles");

        using var db = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        db.Open();
        using (var seed = new SqliteConnection("Data Source=TarkovHelper/Assets/tarkov_data.db;Mode=ReadOnly"))
        {
            seed.Open();
            seed.BackupDatabase(db);
        }
        using var tx = db.BeginTransaction();
        object? Scalar(string sql)
        {
            using var command = new SqliteCommand(sql, db, tx);
            return command.ExecuteScalar();
        }
        int Apply() => WikiQuestRefreshService.ApplyWinterAsync(db, tx, default).GetAwaiter().GetResult();
        Check(Apply() == 13, "expected twelve reviewed quests and one log identity on the previous seed");
        Check((long)Scalar("SELECT sum(Count) FROM QuestRequiredItems WHERE QuestId IN (SELECT Id FROM Quests WHERE NameEN='Christmas Dinner (2026)') AND RequiresFIR=1")! == 20,
            "Christmas Dinner needs six FIR ingredients totalling twenty items");
        Check((long)Scalar("SELECT sum(Count) FROM QuestRequiredItems WHERE QuestId IN (SELECT Id FROM Quests WHERE NameEN='The Guiding Hand - The Mark')")! == 3,
            "three different knife placements must aggregate");
        Check((long)Scalar("SELECT count(*) FROM QuestRequirements WHERE QuestId IN (SELECT Id FROM Quests WHERE NameEN='Lay the Cable')")! == 1,
            "missing UNTAR chain");
        Check((long)Scalar("SELECT count(*) FROM QuestObjectives WHERE QuestId IN (SELECT Id FROM Quests WHERE NameEN LIKE '%Master of The Dark') AND ObjectiveType='Kill' AND TargetCount=3")! == 4,
            "night kill targets lost their counts");
        Scalar("UPDATE QuestObjectives SET Description='newer revision' WHERE QuestId IN (SELECT Id FROM Quests WHERE NameEN='Junction Station')");
        Check(Apply() == 0 && (long)Scalar("SELECT count(*) FROM QuestObjectives WHERE Description='newer revision'")! == 2,
            "repeated seed overwrote live objectives");
        Check(Equals(Scalar("PRAGMA quick_check"), "ok"), "winter SQLite integrity");
        tx.Commit();

        var now = new DateTimeOffset(2026,12,28,0,0,0,TimeSpan.Zero);
        List<HideoutModule> facilities = [new() { Id = "5d3b396e33c48f02b81cd9f3", Name = "Generator" }];
        void AddTree(DateTimeOffset date) => WinterHideout.AddTreeAsync(db, facilities, date).GetAwaiter().GetResult();
        AddTree(now.AddYears(1));
        Check(facilities.Count == 1, "old tree repeated next year");
        AddTree(now);
        AddTree(now);
        var level = facilities.Single(s => s.Id == WinterHideout.TreeId).Levels.Single();
        Check(level.StationLevelRequirements.Single().Level == 1 && level.ItemRequirements.Count == 3 &&
            level.ItemRequirements.All(i => i.FoundInRaid && i.Count == 1), "Christmas tree recipe");
        using var disable = new SqliteCommand("INSERT OR REPLACE INTO AppSettings VALUES ('holiday.tree.1.4','0','test')", db);
        disable.ExecuteNonQuery();
        facilities.RemoveAll(s => s.Id == WinterHideout.TreeId);
        AddTree(now);
        Check(facilities.Count == 1, "tree remained after event ended");
    }
}
