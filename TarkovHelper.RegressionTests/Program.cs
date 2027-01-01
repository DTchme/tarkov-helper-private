using Microsoft.Data.Sqlite;
using TarkovHelper.Debug;
using TarkovHelper.Models;
using TarkovHelper.Models.Map;
using TarkovHelper.Services;
using TarkovHelper.Services.Map;

var failures = new List<string>();
if (args.Length == 2 && args[0] == "--check-pve-update")
{
    PveUpdateChecks.CheckDatabase(args[1]);
    return 0;
}
if (args.Length == 2 && args[0] == "--apply-winter")
{
    Console.WriteLine($"Winter quests added: {WikiQuestRefreshService.ApplyWinterAsync(args[1]).GetAwaiter().GetResult()}");
    return 0;
}
if (args.Length == 0) PackagedDataSeed.Ensure(Path.Combine(AppContext.BaseDirectory, "Assets"));

if (args.Length == 2 && args[0] == "--restore-story-chapters")
{
    var count = StoryChapterRecovery.ApplyAsync(args[1]).GetAwaiter().GetResult();
    Console.WriteLine($"Restored story objectives: {count}");
    return 0;
}

if (args.Length == 3 && args[0] == "--build-map-evidence")
{
    var sources = WikiMapEvidence.ReadPages(File.ReadAllText(args[1])).GroupBy(page => page.Title).ToList();
    if (sources.Count != 14) throw new InvalidDataException("Expected ten quest and four map sources.");
    var evidence = sources.ToDictionary(group => group.Key, group =>
    {
        var revisions = group.OrderByDescending(page => page.Revision).Select(WikiMapEvidence.Describe).ToArray();
        if (revisions.Skip(1).Any(old => old with { Revision = revisions[0].Revision } != revisions[0]))
            throw new InvalidDataException($"Relevant source content changed; review the coordinates first: {group.Key}");
        return revisions[0];
    });
    File.WriteAllText(args[2], System.Text.Json.JsonSerializer.Serialize(evidence,
        new System.Text.Json.JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
    return 0;
}

if (args.Length == 2 && args[0] == "--repair-map-locations")
{
    Console.WriteLine($"Verified location rows applied: {CuratedQuestDataService.RestoreBundledLocationsAsync(args[1]).GetAwaiter().GetResult()}");
    return 0;
}

if (args.Length == 2 && args[0] == "--apply-wiki-map-catalog")
{
    Console.WriteLine($"Extraction entries imported: {ExtractionCatalogService.ApplyBundledAsync(args[1]).GetAwaiter().GetResult()}");
    return 0;
}

if (args.Length == 3 && args[0] == "--build-hideout-snapshot")
{
    var snapshot = HideoutWikiParser.ParseApiResponse(File.ReadAllText(args[1]));
    File.WriteAllText(args[2], System.Text.Json.JsonSerializer.Serialize(snapshot, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"Snapshot: {snapshot.Stations.Count} stations / {snapshot.Stations.Sum(station => station.Levels.Count)} levels / " +
        $"{snapshot.Stations.Sum(station => station.Levels.Sum(level => level.Items.Count))} material requirements");
    return 0;
}
if (args.Length == 2 && args[0] == "--apply-hideout-wiki")
{
    var result = HideoutWikiRefreshService.ApplyBundledAsync(args[1]).GetAwaiter().GetResult();
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(result));
    return 0;
}
if (args.Length == 2 && args[0] == "--refresh-hideout-wiki")
{
    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(90) };
    var result = new HideoutWikiRefreshService(client).RefreshAsync(args[1]).GetAwaiter().GetResult();
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(result));
    return 0;
}

if (args.Length == 2 && args[0] == "--apply-reviewed-map-data")
{
    using (var connection = new SqliteConnection($"Data Source={args[1]};Mode=ReadWrite"))
    {
        connection.Open();
        using var transaction = connection.BeginTransaction();
        var corrected = CuratedQuestDataService.ApplyAsync(connection, transaction).GetAwaiter().GetResult();
        transaction.Commit();
        Console.WriteLine($"Reviewed quest corrections: {corrected}");
    }
    Console.WriteLine($"Extraction entries imported: {ExtractionCatalogService.ApplyBundledAsync(args[1]).GetAwaiter().GetResult()}");
    return 0;
}

if (args.Length >= 2 && args[0] == "--audit-map-data")
{
    var report = MapDataAuditService.InspectAsync(args[1]).GetAwaiter().GetResult();
    if (args.Length == 3) File.WriteAllText(args[2], report.ToDisplayText());
    Console.WriteLine($"Audited {report.QuestCount} quests and {report.ObjectiveCount} objectives. " +
        $"Review candidates (not confirmed errors): {report.Issues.Count}");
    foreach (var group in report.Issues.GroupBy(issue => issue.Kind)) Console.WriteLine($"{group.Key}: {group.Count()}");
    return report.Issues.Any(issue => issue.Kind == "좌표 형식 확인") ? 1 : 0;
}

if (args.Length == 2 && args[0] == "--check-extraction-wiki")
{
    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(90) };
    client.DefaultRequestHeaders.UserAgent.ParseAdd("TarkovHelper/1.5.41 (+English Wiki extraction check)");
    var changed = ExtractionCatalogService.CheckWikiRevisionsAsync(args[1], client).GetAwaiter().GetResult();
    Console.WriteLine($"Changed extraction review flags: {changed}");
    return 0;
}

if (args.Length == 2 &&
    args[0].Equals("--validate-static-feed", StringComparison.OrdinalIgnoreCase))
{
    var directory = args[1];
    string Read(string name) => File.ReadAllText(Path.Combine(directory, name + ".json"));
    var adapted = TarkovDevStaticTaskAdapter.Adapt(
        Read("tasks"), Read("tasks_en"), Read("tasks_ko"), Read("tasks_ja"),
        Read("traders"), Read("traders_en"), Read("maps"), Read("maps_en"), Read("items_en"));
    using var document = System.Text.Json.JsonDocument.Parse(adapted);
    var tasks = document.RootElement.GetProperty("data").GetProperty("en");
    var supervisor = tasks.EnumerateArray().Single(task =>
        task.GetProperty("id").GetString() == "5ae449d986f774453a54a7e1");
    var objectiveCount = supervisor.GetProperty("objectives").GetArrayLength();
    if (objectiveCount != 6)
        throw new InvalidOperationException($"Expected 6 current Supervisor objectives, got {objectiveCount}.");
    Console.WriteLine(
        $"Validated {tasks.GetArrayLength()} live tasks; Supervisor has {objectiveCount} current objectives.");
    return 0;
}

if (args.Length == 3 &&
    args[0].Equals("--refresh-quest-data", StringComparison.OrdinalIgnoreCase))
{
    var profile = args[1].Equals("pve", StringComparison.OrdinalIgnoreCase)
        ? ProfileType.Pve
        : ProfileType.Pvp;
    using var httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
    var result = new QuestApiRefreshService(httpClient)
        .RefreshAsync(profile, args[2])
        .GetAwaiter()
        .GetResult();
    Console.WriteLine(
        $"Refreshed {result.QuestCount} quests and {result.ObjectiveCount} objectives " +
        $"from json.tarkov.dev ({result.GameMode}). Backup: {result.BackupPath}");
    return 0;
}

if (args.Length == 2 &&
    args[0].Equals("--refresh-wiki-quest-data", StringComparison.OrdinalIgnoreCase))
{
    using var httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
    var result = new WikiQuestRefreshService(httpClient)
        .RefreshAsync(args[1])
        .GetAwaiter()
        .GetResult();
    Console.WriteLine(
        $"Refreshed {result.WikiQuestCount} Wiki quests from {result.IndividualPageCount} " +
        $"changed individual pages; added {result.AddedQuestCount}, replaced " +
        $"{result.ObjectivesFilledCount} objectives, {result.PrerequisiteCount} prerequisites, " +
        $"and {result.RequiredItemCount} required items. " +
        $"Backup: {result.BackupPath}");
    return 0;
}

if (args.Length == 2 &&
    args[0].Equals("--apply-v3-location-correction", StringComparison.OrdinalIgnoreCase))
{
    using var connection = new SqliteConnection($"Data Source={args[1]};Mode=ReadWrite");
    connection.Open();
    using var transaction = connection.BeginTransaction();
    var changed = V3FlashDriveLocationPolicy.ApplyAsync(connection, transaction)
        .GetAwaiter()
        .GetResult();
    transaction.Commit();
    Console.WriteLine($"Corrected {changed} Secure Flash drive V3 location objectives.");
    return 0;
}

if (args.Length == 2 &&
    args[0].Equals("--apply-fuel-crisis-location-correction", StringComparison.OrdinalIgnoreCase))
{
    using var connection = new SqliteConnection($"Data Source={args[1]};Mode=ReadWrite");
    connection.Open();
    using var transaction = connection.BeginTransaction();
    var changed = FuelCrisisLocationPolicy.ApplyAsync(connection, transaction)
        .GetAwaiter()
        .GetResult();
    transaction.Commit();
    Console.WriteLine($"Corrected {changed} Fuel Crisis location objectives.");
    return 0;
}

if (args.Length == 2 &&
    args[0].Equals("--apply-revision-reserve-locations", StringComparison.OrdinalIgnoreCase))
{
    using var connection = new SqliteConnection($"Data Source={args[1]};Mode=ReadWrite");
    connection.Open();
    using var transaction = connection.BeginTransaction();
    var changed = RevisionReserveLocationPolicy.ApplyAsync(connection, transaction).GetAwaiter().GetResult();
    transaction.Commit();
    Console.WriteLine($"Corrected {changed} Revision - Reserve inspection/marking objective locations.");
    return changed == 8 ? 0 : 1;
}

if (args.Length == 2 &&
    args[0].Equals("--apply-postman-pat-location", StringComparison.OrdinalIgnoreCase))
{
    using var connection = new SqliteConnection($"Data Source={args[1]};Mode=ReadWrite");
    connection.Open();
    using var transaction = connection.BeginTransaction();
    var changed = PostmanPatLocationPolicy.ApplyAsync(connection, transaction).GetAwaiter().GetResult();
    transaction.Commit();
    Console.WriteLine($"Restored {changed} Postman Pat letter pickup marker(s).");
    return changed > 0 ? 0 : 1;
}

if (args.Length == 2 &&
    args[0].Equals("--apply-metal-birds-current-identity", StringComparison.OrdinalIgnoreCase))
{
    using var connection = new SqliteConnection($"Data Source={args[1]};Mode=ReadWrite");
    connection.Open();
    using var transaction = connection.BeginTransaction();
    var changed = MetalBirdsQuestPolicy.ApplyAsync(connection, transaction)
        .GetAwaiter()
        .GetResult();
    transaction.Commit();
    Console.WriteLine($"Corrected Metal Birds current identity ({changed} affected identity rows).");
    return 0;
}

if (args.Length == 2 &&
    args[0].Equals("--migrate-metal-birds-user-progress", StringComparison.OrdinalIgnoreCase))
{
    using var connection = new SqliteConnection($"Data Source={args[1]};Mode=ReadWrite");
    connection.Open();
    var changed = MetalBirdsQuestPolicy.MigrateUserProgressAsync(connection)
        .GetAwaiter()
        .GetResult();
    Console.WriteLine($"Migrated Metal Birds user progress ({changed} affected rows).");
    return 0;
}

if (args.Length == 2 &&
    args[0].Equals("--inspect-metal-birds-user-progress", StringComparison.OrdinalIgnoreCase))
{
    using var connection = new SqliteConnection($"Data Source={args[1]};Mode=ReadOnly");
    connection.Open();

    static string ScalarText(SqliteConnection database, string sql)
    {
        using var command = database.CreateCommand();
        command.CommandText = sql;
        return Convert.ToString(command.ExecuteScalar()) ?? string.Empty;
    }

    var integrity = ScalarText(connection, "PRAGMA quick_check");
    var questCount = ScalarText(connection, "SELECT COUNT(*) FROM QuestProgress");
    var objectiveCount = ScalarText(connection, "SELECT COUNT(*) FROM ObjectiveProgress");
    var canonical = ScalarText(connection, $@"
        SELECT COALESCE(group_concat(ProfileType || ':' || Status || ':' || COALESCE(NormalizedName, ''), ','), '')
        FROM QuestProgress
        WHERE Id='{MetalBirdsQuestPolicy.CanonicalQuestId}'");
    var duplicateCount = ScalarText(connection, $@"
        SELECT COUNT(*) FROM QuestProgress
        WHERE Id IN ('{MetalBirdsQuestPolicy.DuplicateWikiQuestId}', '{MetalBirdsQuestPolicy.GameQuestId}')");

    Console.WriteLine(
        $"Integrity={integrity}; QuestProgress={questCount}; ObjectiveProgress={objectiveCount}; " +
        $"MetalBirds={canonical}; DuplicateRows={duplicateCount}");
    return integrity.Equals("ok", StringComparison.OrdinalIgnoreCase) && duplicateCount == "0" ? 0 : 1;
}

if (args.Length == 2 &&
    args[0].Equals("--validate-wiki-lighthouse-data", StringComparison.OrdinalIgnoreCase))
{
    using var connection = new SqliteConnection($"Data Source={args[1]};Mode=ReadOnly");
    connection.Open();
    var expected = new Dictionary<string, (int Objectives, string? Previous, string Trader, string Location)>(StringComparer.OrdinalIgnoreCase)
    {
        ["Fog of War"] = (3, null, "Prapor", "Lighthouse"),
        ["Number Temporarily Unavailable"] = (3, "Fog of War", "Prapor", "Lighthouse"),
        ["All-Inclusive Support"] = (3, "Number Temporarily Unavailable", "Prapor", "Lighthouse"),
        ["Invasive Therapy"] = (5, null, "Therapist", "Lighthouse"),
        ["To the Light - The Other Side"] = (3, "To the Light - A Time to Gather Stones", "Mechanic", "Reserve"),
        ["To the Light - Getting Acquainted"] = (4, "To the Light - The Other Side", "Mechanic", "Lighthouse")
    };

    foreach (var item in expected)
    {
        using var quest = connection.CreateCommand();
        quest.CommandText = @"
            SELECT q.Id, q.Trader, q.Location,
                   (SELECT COUNT(*) FROM QuestObjectives o WHERE o.QuestId=q.Id)
            FROM Quests q
            WHERE lower(COALESCE(NULLIF(q.NameEN, ''), q.Name))=lower(@name)
            LIMIT 1";
        quest.Parameters.AddWithValue("@name", item.Key);
        using var reader = quest.ExecuteReader();
        if (!reader.Read())
            throw new InvalidOperationException($"Missing Wiki quest: {item.Key}");
        var questId = reader.GetString(0);
        var trader = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
        var location = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
        var objectiveCount = reader.GetInt32(3);
        if (objectiveCount != item.Value.Objectives)
            throw new InvalidOperationException(
                $"{item.Key}: expected {item.Value.Objectives} objectives, got {objectiveCount}.");
        if (!trader.Equals(item.Value.Trader, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"{item.Key}: expected trader {item.Value.Trader}, got {trader}.");
        if (!location.Contains(item.Value.Location, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"{item.Key}: expected location containing {item.Value.Location}, got {location}.");

        if (item.Value.Previous != null)
        {
            using var prerequisite = connection.CreateCommand();
            prerequisite.CommandText = @"
                SELECT COUNT(*)
                FROM QuestRequirements r
                JOIN Quests p ON p.Id=r.RequiredQuestId
                WHERE r.QuestId=@id
                  AND lower(COALESCE(NULLIF(p.NameEN, ''), p.Name))=lower(@previous)
                  AND lower(r.RequirementType)='complete'";
            prerequisite.Parameters.AddWithValue("@id", questId);
            prerequisite.Parameters.AddWithValue("@previous", item.Value.Previous);
            if (Convert.ToInt32(prerequisite.ExecuteScalar()) != 1)
                throw new InvalidOperationException(
                    $"{item.Key}: missing prerequisite {item.Value.Previous}.");
        }

        Console.WriteLine($"Validated {item.Key}: {trader}, {location}, objectives={objectiveCount}");
    }

    var newQuestPages = new[]
    {
        "A Familiar Face...",
        "Pay the Fare!",
        "Price for Information",
        "In the Name of Humanity...",
        "To the Light - False Call",
        "To the Light - Trust but Verify",
        "To the Light - Clip Their Wings",
        "To the Light - Dangerous Ambitions",
        "To the Light - Fallen Bird",
        "To the Light - Bite the Dust",
        "To the Light - A time to Throw Stones",
        "To the Light - A Time to Gather Stones",
        "...for the Good of the Chosen"
    };
    foreach (var questName in newQuestPages)
    {
        using var present = connection.CreateCommand();
        present.CommandText = @"
            SELECT COUNT(*) FROM Quests
            WHERE lower(COALESCE(NULLIF(NameEN, ''), Name))=lower(@name)";
        present.Parameters.AddWithValue("@name", questName);
        if (Convert.ToInt32(present.ExecuteScalar()) != 1)
        {
            using var similar = connection.CreateCommand();
            similar.CommandText = @"
                SELECT group_concat(COALESCE(NULLIF(NameEN, ''), Name), ' | ')
                FROM Quests
                WHERE lower(COALESCE(NULLIF(NameEN, ''), Name)) LIKE '%throw%stones%'";
            var similarNames = similar.ExecuteScalar()?.ToString() ?? "none";
            throw new InvalidOperationException(
                $"Missing new English Wiki quest: {questName}. Similar rows: {similarNames}");
        }
    }

    using (var excluded = connection.CreateCommand())
    {
        excluded.CommandText = @"
            SELECT COUNT(*) FROM Quests
            WHERE lower(replace(replace(COALESCE(NULLIF(NameEN, ''), Name), ' ', ''), '-', ''))='swiftone'
               OR lower(COALESCE(Location, ''))='arena'";
        if (Convert.ToInt32(excluded.ExecuteScalar()) != 0)
            throw new InvalidOperationException("Excluded Swift One or Arena quests reappeared after Wiki refresh.");
    }

    using (var coordinates = connection.CreateCommand())
    {
        coordinates.CommandText = @"
            SELECT COUNT(*) FROM QuestObjectives
            WHERE NULLIF(LocationPoints, '') IS NOT NULL
               OR NULLIF(OptionalPoints, '') IS NOT NULL";
        var coordinateCount = Convert.ToInt32(coordinates.ExecuteScalar());
        if (coordinateCount == 0)
            throw new InvalidOperationException("Wiki refresh erased every supplemental map coordinate.");
        Console.WriteLine($"Preserved supplemental coordinates on {coordinateCount} objectives.");
    }

    Console.WriteLine("English Wiki Lighthouse quest validation passed.");
    return 0;
}

if (args.Length == 2 &&
    (args[0].Equals("--remove-excluded-quests", StringComparison.OrdinalIgnoreCase) ||
     args[0].Equals("--remove-arena-quests", StringComparison.OrdinalIgnoreCase)))
{
    var databasePath = args[1];
    using var connection = new SqliteConnection($"Data Source={databasePath};Mode=ReadWrite");
    connection.Open();
    using var transaction = connection.BeginTransaction();
    var removed = QuestExclusionPolicy.RemoveExcludedRowsAsync(connection, transaction)
        .GetAwaiter()
        .GetResult();
    transaction.Commit();
    using (var compact = connection.CreateCommand())
    {
        compact.CommandText = "PRAGMA optimize; VACUUM;";
        compact.ExecuteNonQuery();
    }
    Console.WriteLine($"Removed {removed} excluded quests from {databasePath}");
    return 0;
}

Run("V3 flash drive location policy targets acquisition objectives only", () =>
{
    Assert(V3FlashDriveLocationPolicy.IsTargetObjective(
            V3FlashDriveLocationPolicy.MakeAmendsBsgId,
            "Make Amends",
            "Collect",
            "Obtain the V3 flash drive on Lighthouse",
            "Secure Flash drive V3"),
        "the Make Amends acquisition objective must receive the current Wiki locations");
    Assert(!V3FlashDriveLocationPolicy.IsTargetObjective(
            V3FlashDriveLocationPolicy.MakeAmendsBsgId,
            "Make Amends",
            "HandOver",
            "Hand over the V3 flash drive",
            "Secure Flash drive V3"),
        "the V3 hand-over objective must not create duplicate map markers");
    Assert(!V3FlashDriveLocationPolicy.IsTargetObjective(
            null,
            "Unrelated Quest",
            "Collect",
            "Obtain a V3 flash drive",
            "Secure Flash drive V3"),
        "an unrelated quest must not receive Make Amends markers");
    using var points = System.Text.Json.JsonDocument.Parse(
        V3FlashDriveLocationPolicy.OptionalPointsJson);
    Assert(points.RootElement.GetArrayLength() == 2,
        "the current Wiki guide must produce one chalet marker and one tennis-court marker");
});

Run("Postman Pat restores only the Factory letter pickup and keeps objective identity", () =>
{
    using var connection = new SqliteConnection("Data Source=:memory:");
    connection.Open();
    using (var schema = connection.CreateCommand())
    {
        schema.CommandText = @"
            CREATE TABLE Quests (Id TEXT PRIMARY KEY, BsgId TEXT, Name TEXT, NameEN TEXT);
            CREATE TABLE QuestObjectives (
                Id TEXT PRIMARY KEY, QuestId TEXT, ObjectiveType TEXT, Description TEXT,
                MapName TEXT, LocationName TEXT, LocationPoints TEXT, OptionalPoints TEXT);
            INSERT INTO Quests VALUES
                ('part1', '59675ea386f77414b32bded2', 'Postman Pat - Part 1', 'Postman Pat - Part 1'),
                ('part2', '596760e186f7741e11214d58', 'Postman Pat - Part 2', 'Postman Pat - Part 2'),
                ('other', NULL, 'Unrelated Quest', 'Unrelated Quest');
            INSERT INTO QuestObjectives (Id, QuestId, ObjectiveType, Description, MapName) VALUES
                ('pickup', 'part1', 'Collect', 'Find the dead messenger and obtain his letter on Factory', 'Factory'),
                ('survive', 'part1', 'Survive', 'Survive and extract from Factory', 'Factory'),
                ('handover', 'part1', 'HandOver', 'Hand over the letter to Therapist', 'Factory'),
                ('part2-handover', 'part2', 'HandOver', 'Hand over the letter', 'Factory'),
                ('other-pickup', 'other', 'Collect', 'Obtain the letter on Factory', 'Factory');";
        schema.ExecuteNonQuery();
    }

    // Simulate a Wiki refresh with no coordinates, then a repeat refresh.
    for (var attempt = 0; attempt < 2; attempt++)
    {
        using var transaction = connection.BeginTransaction();
        Assert(PostmanPatLocationPolicy.ApplyAsync(connection, transaction).GetAwaiter().GetResult() == 1,
            "only the Part 1 letter pickup should be corrected");
        transaction.Commit();
    }

    Assert(ScalarCount(connection, "SELECT COUNT(*) FROM QuestObjectives") == 5,
        "restoring coordinates must not replace or duplicate objective IDs");
    Assert(ScalarCount(connection, @"
        SELECT COUNT(*) FROM QuestObjectives
        WHERE Id='pickup' AND MapName='Factory' AND LocationName LIKE '%1986%'
          AND json_array_length(LocationPoints)=1
          AND json_extract(LocationPoints, '$[0].FloorId')='main'
          AND ABS(json_extract(LocationPoints, '$[0].X') - (-19.9610023)) < 0.000001
          AND ABS(json_extract(LocationPoints, '$[0].Z') - 21.9430027) < 0.000001
          AND OptionalPoints IS NULL") == 1,
        "the pickup must have one ground-floor marker at the current letter position");
    Assert(ScalarCount(connection, @"
        SELECT COUNT(*) FROM QuestObjectives
        WHERE Id<>'pickup' AND LocationPoints IS NULL AND OptionalPoints IS NULL") == 4,
        "survival, handover, Part 2, and unrelated objectives must remain unchanged");
    Assert(PostmanPatLocationPolicy.IsTargetObjective(null, "The Postman Pat - Part 1", "Visit",
            "Locate the dead messenger and obtain his letter on Factory"),
        "Wiki-only identities and visit-style pickup wording must also be supported");
    Assert(!PostmanPatLocationPolicy.IsTargetObjective(PostmanPatLocationPolicy.QuestBsgId,
            "Postman Pat - Part 1", "Custom", "Hand over the letter to Therapist"),
        "custom delivery objectives must never receive the pickup marker");
});

Run("Revision Reserve restores four vehicle pairs without replacing objective IDs", () =>
{
    using var connection = new SqliteConnection("Data Source=:memory:");
    connection.Open();
    using (var schema = connection.CreateCommand())
    {
        schema.CommandText = @"
            CREATE TABLE Quests (Id TEXT PRIMARY KEY, BsgId TEXT, Name TEXT, NameEN TEXT);
            CREATE TABLE QuestObjectives (
                Id TEXT PRIMARY KEY, QuestId TEXT, ObjectiveType TEXT, Description TEXT,
                MapName TEXT, LocationName TEXT, LocationPoints TEXT, OptionalPoints TEXT);
            INSERT INTO Quests VALUES
                ('reserve', '6086c852c945025d41566124', 'Revision - Reserve', 'Revision - Reserve'),
                ('other', 'other-game-id', 'Other Quest', 'Other Quest');
            INSERT INTO QuestObjectives (Id, QuestId, ObjectiveType, Description) VALUES
                ('unrelated', 'other', 'Mark', 'Mark the first BMP-2 with an MS2000 Marker'),
                ('old-lav', 'reserve', 'Visit', 'Locate and inspect the first LAV III on Reserve'),
                ('survive', 'reserve', 'Survive', 'Survive and extract from Reserve');";
        schema.ExecuteNonQuery();
    }

    var ordinals = new[] { "first", "second", "third", "fourth" };
    for (var index = 0; index < ordinals.Length; index++)
    {
        foreach (var type in new[] { "Visit", "Mark" })
        {
            using var seed = connection.CreateCommand();
            seed.CommandText = @"
                INSERT INTO QuestObjectives (Id, QuestId, ObjectiveType, Description, LocationPoints)
                VALUES (@id, 'reserve', @type, @description, @points)";
            seed.Parameters.AddWithValue("@id", $"{index + 1}-{type}");
            seed.Parameters.AddWithValue("@type", type);
            seed.Parameters.AddWithValue("@description", $"{ordinals[index]} BMP-2 on Reserve");
            seed.Parameters.AddWithValue("@points", type == "Mark"
                ? "[{\"X\":0,\"Y\":1,\"Z\":0,\"FloorId\":\"bunker\"}]"
                : DBNull.Value);
            seed.ExecuteNonQuery();
        }
    }

    for (var attempt = 0; attempt < 2; attempt++)
    {
        using var transaction = connection.BeginTransaction();
        Assert(RevisionReserveLocationPolicy.ApplyAsync(connection, transaction).GetAwaiter().GetResult() == 8,
            "all four inspection/marking pairs should be corrected on every refresh");
        transaction.Commit();
    }

    // Expected world centers from the current game zones, independently captured
    // alongside the current Wiki's four BMP-2 guide locations.
    var expected = new (string Id, double X, double Z)[]
    {
        ("1-Visit", -100.4, -155.69), ("1-Mark", -100.62, -155.97),
        ("2-Visit", 79.01, -31.55), ("2-Mark", 79.03, -31.79),
        ("3-Visit", 103.38, 63.87), ("3-Mark", 101.73, 64.44),
        ("4-Visit", 53.83, 122.03), ("4-Mark", 53.62, 122.66)
    };
    foreach (var target in expected)
    {
        using var verify = connection.CreateCommand();
        verify.CommandText = @"
            SELECT LocationPoints FROM QuestObjectives WHERE Id=@id AND MapName='Reserve'";
        verify.Parameters.AddWithValue("@id", target.Id);
        var objective = new QuestObjective { LocationPointsJson = (string?)verify.ExecuteScalar() };
        Assert(objective.HasCoordinates && objective.LocationPoints.Count == 1,
            $"{target.Id} must retain its ID and expose a point marker");
        var point = objective.LocationPoints.Single();
        Assert(Math.Abs(point.X - target.X) < 0.000001 && Math.Abs(point.Z - target.Z) < 0.000001,
            $"{target.Id} must use the correct vehicle's world coordinates");
        Assert(point.FloorId == "main", "negative world height must not put Reserve BMPs in the bunker");
    }
    Assert(ScalarCount(connection, "SELECT COUNT(*) FROM QuestObjectives") == 11,
        "location repair must not add, remove, or replace objective rows");
    Assert(ScalarCount(connection, @"
        SELECT COUNT(*) FROM QuestObjectives
        WHERE Id IN ('unrelated', 'old-lav', 'survive') AND LocationPoints IS NULL") == 3,
        "unrelated quests, obsolete vehicle types, and extraction objectives must be untouched");
});

Run("Fuel Crisis location policy groups all four Wiki tankers correctly", () =>
{
    Assert(FuelCrisisLocationPolicy.GetTargetArea(
            "Fuel Crisis",
            "Mark",
            "Locate and mark any fuel tank near the power station with an MS2000 Marker on Interchange") ==
           FuelCrisisArea.PowerStation,
        "the power-station objective must receive Wiki markers 1 and 3");
    Assert(FuelCrisisLocationPolicy.GetTargetArea(
            "Fuel Crisis",
            "Mark",
            "Locate and mark any fuel tank in the northern territory with an MS2000 Marker on Interchange") ==
           FuelCrisisArea.NorthernTerritory,
        "the northern-territory objective must receive Wiki markers 2 and 4");
    Assert(FuelCrisisLocationPolicy.GetTargetArea(
            "Unrelated Quest",
            "Mark",
            "Locate a fuel tank near the power station") == FuelCrisisArea.None,
        "an unrelated Interchange quest must not receive Fuel Crisis markers");

    using var powerPoints = System.Text.Json.JsonDocument.Parse(
        FuelCrisisLocationPolicy.PowerStationPointsJson);
    using var northernPoints = System.Text.Json.JsonDocument.Parse(
        FuelCrisisLocationPolicy.NorthernTerritoryPointsJson);
    Assert(powerPoints.RootElement.GetArrayLength() == 2,
        "the power-station objective must expose both valid Wiki tankers");
    Assert(northernPoints.RootElement.GetArrayLength() == 2,
        "the northern-territory objective must expose both valid Wiki tankers");
});

Run("supported static tarkov.dev feed preserves current Supervisor objectives", () =>
{
    const string taskId = "5ae449d986f774453a54a7e1";
    const string traderId = "5ac3b934156ae10c4430e83c";
    const string mapId = "5714dbc024597771384a510d";
    const string itemId = "5ad7247386f7747487619dc3";
    const string stashObjectiveId = "6a60aab8ada1a08abcaa3649";
    const string findObjectiveId = "5ae9e55886f77445315f662a";

    var adapted = TarkovDevStaticTaskAdapter.Adapt(
        $$$$$"""
        {"data":{"tasks":{"{{{{{taskId}}}}}":{"id":"{{{{{taskId}}}}}","name":"{{{{{taskId}}}}} name","trader":"{{{{{traderId}}}}}","map":"{{{{{mapId}}}}}","wikiLink":"https://escapefromtarkov.fandom.com/wiki/Supervisor","minPlayerLevel":0,"kappaRequired":false,"taskRequirements":[],"objectives":[{"id":"{{{{{stashObjectiveId}}}}}","description":"{{{{{stashObjectiveId}}}}}","type":"plantItem","count":1,"optional":false,"items":["{{{{{itemId}}}}}"],"maps":["{{{{{mapId}}}}}"]},{"id":"{{{{{findObjectiveId}}}}}","description":"{{{{{findObjectiveId}}}}}","type":"findItem","count":1,"optional":true,"items":["{{{{{itemId}}}}}"],"maps":[]}],"failConditions":[],"normalizedName":"supervisor","factionName":"Any"}}}}
        """,
        $$$$$"""{"data":{"{{{{{taskId}}}}} name":"Supervisor","{{{{{stashObjectiveId}}}}}":"Stash the Goshan cash register key at the BIZARRO store fitting rooms on Interchange","{{{{{findObjectiveId}}}}}":"Obtain the Goshan cash register key"}}""",
        $$$$$"""{"data":{"{{{{{taskId}}}}} name":"감독관"}}""",
        $$$$$"""{"data":{"{{{{{taskId}}}}} name":"監督者"}}""",
        $$$$$"""{"data":{"{{{{{traderId}}}}}":{"id":"{{{{{traderId}}}}}","name":"{{{{{traderId}}}}} Nickname","normalizedName":"ragman"}}}""",
        $$$$$"""{"data":{"{{{{{traderId}}}}} Nickname":"Ragman"}}""",
        $$$$$"""{"data":{"maps":{"{{{{{mapId}}}}}":{"id":"{{{{{mapId}}}}}","name":"{{{{{mapId}}}}} Name","normalizedName":"interchange"}}}}""",
        $$$$$"""{"data":{"{{{{{mapId}}}}} Name":"Interchange"}}""",
        $$$$$"""{"data":{"{{{{{itemId}}}}} Name":"Goshan cash register key"}}"""
    );

    using var document = System.Text.Json.JsonDocument.Parse(adapted);
    var data = document.RootElement.GetProperty("data");
    var task = data.GetProperty("en")[0];
    Assert(task.GetProperty("name").GetString() == "Supervisor", "Supervisor name must be translated");
    Assert(task.GetProperty("trader").GetProperty("name").GetString() == "Ragman", "trader ID must be resolved");
    Assert(task.GetProperty("map").GetProperty("name").GetString() == "Interchange", "map ID must be resolved");
    var objectives = task.GetProperty("objectives");
    Assert(objectives.GetArrayLength() == 2, "mandatory and optional objectives must both survive adaptation");
    Assert(objectives[0].GetProperty("description").GetString()!.Contains("BIZARRO"), "current stash objective must be translated");
    Assert(!objectives[0].GetProperty("optional").GetBoolean(), "Wiki-listed stash objective must be mandatory");
    Assert(objectives[1].GetProperty("optional").GetBoolean(), "key acquisition helper objective must stay optional");
    Assert(objectives[0].GetProperty("items")[0].GetProperty("name").GetString() == "Goshan cash register key", "item ID must be resolved");
    Assert(data.GetProperty("ko")[0].GetProperty("name").GetString() == "감독관", "Korean quest name must be retained");
});

Run("English Wiki metadata preserves OR prerequisites and uncertain requirements", () =>
{
    var prerequisites = WikiQuestMetadataParser.ParsePrerequisites(
        "[[First Path]]<br/>or<br/>[[Second Path]] and [[Shared Gate]]",
        "Current Quest");
    Assert(prerequisites.IsResolved, "plain linked prerequisites must be fully resolved");
    Assert(prerequisites.Prerequisites.Count == 3, "all prerequisite links must be retained");
    Assert(prerequisites.Prerequisites[0].GroupId > 0, "the first OR option must have a group ID");
    Assert(prerequisites.Prerequisites[0].GroupId == prerequisites.Prerequisites[1].GroupId,
        "adjacent OR options must share one group ID");
    Assert(prerequisites.Prerequisites[2].GroupId == 0,
        "an AND prerequisite must remain mandatory");

    var unresolved = WikiQuestMetadataParser.ParsePrerequisites("See the event requirements", "Current Quest");
    Assert(!unresolved.IsResolved, "unstructured requirement prose must not erase stored prerequisites");

    var requirements = WikiQuestMetadataParser.ParseRequirements(new[]
    {
        "Must reach PMC level 17",
        "Must reach Loyalty Level 3 with Therapist"
    });
    Assert(requirements.MinimumLevel == 17, "explicit PMC level must be parsed");
    Assert(requirements.UnverifiedRequirements.Count == 1 &&
           requirements.UnverifiedRequirements[0].Contains("Loyalty Level 3", StringComparison.OrdinalIgnoreCase),
        "non-level conditions must remain visible as unverified notes");
});

Run("English Wiki objectives produce complete item requirements", () =>
{
    var catalog = new[]
    {
        new WikiItemCatalogEntry("p22", "P22 stimulant injector"),
        new WikiItemCatalogEntry("xtg", "XTG-12 antidote injector"),
        new WikiItemCatalogEntry("obdolbos", "Obdolbos cocktail injector"),
        new WikiItemCatalogEntry("roubles", "Roubles"),
        new WikiItemCatalogEntry("v3", "Secure Flash drive V3"),
        new WikiItemCatalogEntry("svds", "SVDS 7.62x54R sniper rifle")
    };
    var items = WikiQuestMetadataParser.ParseRequiredItems(new[]
    {
        "Hand over 5 found in raid P22 stimulant injectors",
        "Hand over 5 found in raid XTG-12 antidote injectors",
        "Stash an Obdolbos cocktail injector in the first location",
        "Stash an Obdolbos cocktail injector in the second location",
        "Stash an Obdolbos cocktail injector in the third location",
        "Hand over 1,000,000 Roubles to Mechanic",
        "Obtain Secure Flash drive V3 on Lighthouse",
        "Hand over Secure Flash drive V3 to Mechanic",
        "Hand over the 4 found in raid SVDS 7.62x54R sniper rifles"
    }, catalog);

    Assert(items.Count == 6, "all Invasive Therapy and Make Amends item types must be resolved");
    Assert(items.Single(item => item.ItemId == "p22").Count == 5, "P22 count must be five");
    Assert(items.Single(item => item.ItemId == "p22").RequiresFir, "P22 must require FIR");
    Assert(items.Single(item => item.ItemId == "xtg").Count == 5, "XTG-12 count must be five");
    var obd = items.Single(item => item.ItemId == "obdolbos");
    Assert(obd.Count == 3 && obd.RequirementType == "Stash",
        "three individual Obdolbos stash goals must aggregate to three");
    Assert(items.Single(item => item.ItemId == "roubles").Count == 1_000_000,
        "Make Amends - Buyout must require one million roubles");
    var v3 = items.Single(item => item.ItemId == "v3");
    Assert(v3.Count == 1 && v3.RequiresFir,
        "the Make Amends V3 flash drive must be inferred from its obtain and hand-over objectives");
    var svds = items.Single(item => item.ItemId == "svds");
    Assert(svds.Count == 4 && svds.RequiresFir,
        "Make Amends - Equipment must require four FIR SVDS rifles");
    Assert(WikiQuestMetadataParser.ParseObjectiveCount("Eliminate 25 Raiders on Reserve") == 25,
        "explicit kill counts must be parsed");
    Assert(WikiQuestMetadataParser.ParseObjectiveCount("Obtain Secure Flash drive V3 on Lighthouse") == null,
        "the V3 model suffix must never be mistaken for an objective count");
});

Run("Wiki objective IDs recover from database-wide collisions", () =>
{
    var tempRoot = Path.Combine(Path.GetTempPath(), "TarkovHelperWikiObjectiveRegression", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempRoot);
    var databasePath = Path.Combine(tempRoot, "objective-collision.db");

    try
    {
        using var connection = new SqliteConnection($"Data Source={databasePath}");
        connection.Open();
        using (var create = connection.CreateCommand())
        {
            create.CommandText = @"
                CREATE TABLE QuestObjectives (
                    Id TEXT PRIMARY KEY,
                    QuestId TEXT NOT NULL
                );
                INSERT INTO QuestObjectives (Id, QuestId)
                VALUES ('shared-objective-id', 'older-quest');";
            create.ExecuteNonQuery();
        }

        var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var resolved = WikiQuestRefreshService.ResolveUniqueObjectiveIdAsync(
                connection,
                null,
                "shared-objective-id",
                "new-quest",
                0,
                "Locate the objective",
                usedIds)
            .GetAwaiter()
            .GetResult();

        Assert(resolved != "shared-objective-id",
            "an ID owned by another quest must receive a quest-scoped fallback");
        Assert(resolved.StartsWith("fandomobj_", StringComparison.Ordinal),
            "the fallback objective ID must use the Wiki objective namespace");
        Assert(usedIds.Contains(resolved),
            "the resolved ID must be reserved for the remainder of the quest refresh");

        var freeId = WikiQuestRefreshService.ResolveUniqueObjectiveIdAsync(
                connection,
                null,
                "free-objective-id",
                "new-quest",
                1,
                "Survive and extract",
                usedIds)
            .GetAwaiter()
            .GetResult();
        Assert(freeId == "free-objective-id",
            "an available existing objective ID must be preserved for progress continuity");
    }
    finally
    {
        try { Directory.Delete(tempRoot, recursive: true); } catch { }
    }
});

Run("quest list keeps log identity warnings in details only", () =>
{
    var questPage = File.ReadAllText(Path.Combine("TarkovHelper", "Pages", "QuestListPage.xaml"));
    Assert(!questPage.Contains("LOG?", StringComparison.Ordinal),
        "the quest list must not repeat the ambiguous LOG? badge");
    Assert(questPage.Contains("x:Name=\"LogSyncNotice\"", StringComparison.Ordinal),
        "the quest detail panel must retain a log synchronization notice");
    Assert(questPage.Contains("로그 자동 동기화 미확인", StringComparison.Ordinal),
        "the detail notice must use a clear Korean label");
});

Run("startup initialization applies the complete database schema", () =>
{
    var tempRoot = Path.Combine(Path.GetTempPath(), "TarkovHelperRegression", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempRoot);
    AppEnv.ConfigPath = tempRoot;
    var databasePath = Path.Combine(tempRoot, "user_data.db");

    try
    {
        using (var connection = new SqliteConnection($"Data Source={databasePath}"))
        {
            connection.Open();
            using var create = connection.CreateCommand();
            create.CommandText = @"
                CREATE TABLE QuestProgress (
                    Id TEXT PRIMARY KEY,
                    NormalizedName TEXT,
                    Status TEXT NOT NULL,
                    UpdatedAt TEXT NOT NULL
                )";
            create.ExecuteNonQuery();
        }

        UserDataDbService.Instance.EnsureInitialized();

        using var verified = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly");
        verified.Open();
        Assert(TableExists(verified, "RaidHistory"), "RaidHistory must exist after startup initialization");
        Assert(TableExists(verified, "CustomMapMarkers"), "CustomMapMarkers must exist after startup initialization");
        Assert(File.Exists(databasePath + ".bak"), "startup must create a consistent database backup");
        verified.Dispose();

        using (var seed = new SqliteConnection($"Data Source={databasePath}"))
        {
            seed.Open();
            using var insert = seed.CreateCommand();
            insert.CommandText = @"
                INSERT INTO QuestProgress (Id, ProfileType, NormalizedName, Status, UpdatedAt)
                    VALUES ('pve-quest', 1, 'pve quest', 'Completed', CURRENT_TIMESTAMP),
                           ('pvp-quest', 0, 'pvp quest', 'Completed', CURRENT_TIMESTAMP);
                INSERT INTO ObjectiveProgress (Id, ProfileType, QuestId, IsCompleted, UpdatedAt)
                    VALUES ('pve-objective', 1, 'pve-quest', 1, CURRENT_TIMESTAMP),
                           ('pvp-objective', 0, 'pvp-quest', 1, CURRENT_TIMESTAMP);
                INSERT INTO HideoutProgress (StationId, ProfileType, Level, UpdatedAt)
                    VALUES ('pve-station', 1, 3, CURRENT_TIMESTAMP),
                           ('pvp-station', 0, 2, CURRENT_TIMESTAMP);
                INSERT INTO ItemInventory (ItemNormalizedName, ProfileType, FirQuantity, NonFirQuantity, UpdatedAt)
                    VALUES ('pve-item', 1, 4, 5, CURRENT_TIMESTAMP),
                           ('pvp-item', 0, 6, 7, CURRENT_TIMESTAMP);
                INSERT INTO UserSettings (Key, ProfileType, Value)
                    VALUES ('app.playerLevel', 1, '44'),
                           ('app.scavRep', 1, '7.5'),
                           ('app.dspDecodeCount', 1, '2'),
                           ('app.prestigeLevel', 1, '0'),
                           ('app.playerLevel', 0, '55');";
            insert.ExecuteNonQuery();
        }

        UserDataDbService.Instance
            .ResetProfileForPrestigeAsync(ProfileType.Pve, 1)
            .GetAwaiter()
            .GetResult();

        using (var resetVerified = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly"))
        {
            resetVerified.Open();
            foreach (var table in new[]
                     {
                         "QuestProgress",
                         "ObjectiveProgress",
                         "HideoutProgress",
                         "ItemInventory"
                     })
            {
                Assert(
                    ScalarCount(resetVerified, $"SELECT COUNT(*) FROM {table} WHERE ProfileType = 1") == 0,
                    $"Prestige reset must clear PVE rows from {table}");
                Assert(
                    ScalarCount(resetVerified, $"SELECT COUNT(*) FROM {table} WHERE ProfileType = 0") == 1,
                    $"Prestige reset must preserve PVP rows in {table}");
            }

            Assert(
                ScalarCount(resetVerified,
                    "SELECT COUNT(*) FROM UserSettings WHERE ProfileType=1 AND Key='app.playerLevel' AND Value='1'") == 1,
                "Prestige reset must restore the PVE PMC level to 1");
            Assert(
                ScalarCount(resetVerified,
                    "SELECT COUNT(*) FROM UserSettings WHERE ProfileType=1 AND Key='app.scavRep' AND Value='0'") == 1,
                "Prestige reset must restore the PVE scav reputation to 0");
            Assert(
                ScalarCount(resetVerified,
                    "SELECT COUNT(*) FROM UserSettings WHERE ProfileType=1 AND Key='app.dspDecodeCount' AND Value='0'") == 1,
                "Prestige reset must clear the PVE DSP decode count");
            Assert(
                ScalarCount(resetVerified,
                    "SELECT COUNT(*) FROM UserSettings WHERE ProfileType=1 AND Key='app.prestigeLevel' AND Value='1'") == 1,
                "Prestige reset must store the selected PVE Prestige level");
            Assert(
                ScalarCount(resetVerified,
                    "SELECT COUNT(*) FROM UserSettings WHERE ProfileType=0 AND Key='app.playerLevel' AND Value='55'") == 1,
                "Prestige reset must preserve PVP settings");
        }

        Assert(SettingsService.MaxPrestigeLevel == 6,
            "the current Prestige selector must allow all six Prestige levels");

        ProfileService.Instance.CurrentProfile = ProfileType.Pve;
        SettingsService.Instance.ReloadSettings();

        var automaticQuest = new TarkovTask
        {
            Ids = new List<string> { "automatic-quest" },
            Name = "Automatic Quest",
            NormalizedName = "automatic-quest",
            Trader = "Fence",
            RequiredScavKarma = 1
        };
        var rootQuest = new TarkovTask
        {
            Ids = new List<string> { "root-quest" },
            Name = "Root Quest",
            NormalizedName = "root-quest",
            Trader = "Prapor"
        };
        var linkedQuest = new TarkovTask
        {
            Ids = new List<string> { "linked-quest" },
            Name = "Linked Quest",
            NormalizedName = "linked-quest",
            Trader = "Prapor",
            TaskRequirements = new List<TaskRequirement>
            {
                new()
                {
                    TaskId = "root-quest",
                    TaskNormalizedName = "root-quest",
                    Status = new List<string> { "active" }
                }
            }
        };
        var alternativeQuest = new TarkovTask
        {
            Ids = new List<string> { "alternative-quest" },
            Name = "Alternative Quest",
            NormalizedName = "alternative-quest",
            Trader = "Therapist",
            AlternativeQuests = new List<string> { "another-choice" }
        };
        var skillQuest = new TarkovTask
        {
            Ids = new List<string> { "skill-quest" },
            Name = "Skill Quest",
            NormalizedName = "skill-quest",
            Trader = "Mechanic",
            RequiredSkills = new List<SkillRequirement>
            {
                new() { SkillNormalizedName = "strength", Level = 10 }
            }
        };
        var unresolvedQuest = new TarkovTask
        {
            Ids = new List<string> { "unresolved-quest" },
            Name = "Unresolved Quest",
            NormalizedName = "unresolved-quest",
            Trader = "Ragman",
            UnverifiedRequirementNotes = "Loyalty Level 2"
        };

        QuestProgressService.ResetInstance();
        var questProgress = QuestProgressService.Instance;
        questProgress.InitializeAsync(
                new List<TarkovTask>
                {
                    automaticQuest,
                    rootQuest,
                    linkedQuest,
                    alternativeQuest,
                    skillQuest,
                    unresolvedQuest
                },
                ProfileType.Pve)
            .GetAwaiter()
            .GetResult();

        Assert(questProgress.GetStatus(automaticQuest) == QuestStatus.LevelLocked,
            "a standalone quest must remain locked until its Fence reputation requirement is met");
        SettingsService.Instance.ScavRep = 1;
        Assert(questProgress.GetStatus(automaticQuest) == QuestStatus.Active,
            "a standalone quest must become active when its tracked reputation requirement is met");
        Assert(questProgress.GetStatus(rootQuest) == QuestStatus.Available,
            "a standalone quest without an explicit reputation requirement must not be inferred as active");
        questProgress.ApplyQuestChangesBatchAsync(
                new[] { (rootQuest, QuestStatus.Done) },
                profileType: ProfileType.Pve)
            .GetAwaiter()
            .GetResult();
        Assert(questProgress.GetStatus(linkedQuest) == QuestStatus.Available,
            "a linked quest must wait for a log or manual confirmation even when its prerequisite is satisfied");
        Assert(questProgress.GetStatus(alternativeQuest) == QuestStatus.Available,
            "a mutually exclusive quest choice must never be auto-activated");
        Assert(questProgress.GetStatus(skillQuest) == QuestStatus.Available,
            "an untracked skill requirement must never be auto-activated");
        Assert(questProgress.GetStatus(unresolvedQuest) == QuestStatus.Available,
            "an unresolved Wiki requirement must never be auto-activated");

        questProgress.ApplyQuestChangesBatchAsync(
                new[] { (linkedQuest, QuestStatus.Done) },
                profileType: ProfileType.Pve)
            .GetAwaiter()
            .GetResult();
        questProgress.MarkQuestActiveAsync(linkedQuest).GetAwaiter().GetResult();
        Assert(questProgress.GetStatus(linkedQuest) == QuestStatus.Active,
            "the manual in-progress action must correct a completed quest back to active");
        Assert(questProgress.IsQuestExplicitlyActive(linkedQuest),
            "the manual in-progress action must be distinguishable from an inferred active state");

        using (var activeVerified = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly"))
        {
            activeVerified.Open();
            Assert(
                ScalarCount(activeVerified,
                    "SELECT COUNT(*) FROM QuestProgress WHERE Id='linked-quest' AND ProfileType=1 AND Status='Active'") == 1,
                "the manual in-progress correction must be persisted for the current profile");
            Assert(
                ScalarCount(activeVerified,
                    "SELECT COUNT(*) FROM QuestProgress WHERE Id='linked-quest' AND ProfileType=0") == 0,
                "the manual in-progress correction must not leak into PVP");
        }

        Assert(!questProgress.IsQuestExplicitlyActive(automaticQuest),
            "an inferred active quest must not be exposed as a cancellable explicit state");
        Assert(!questProgress.CancelQuestActiveAsync(automaticQuest).GetAwaiter().GetResult(),
            "cancelling in-progress must not remove an inferred active state");
        Assert(questProgress.GetStatus(automaticQuest) == QuestStatus.Active,
            "an inferred active quest must remain active after a cancellation attempt");

        Assert(questProgress.CancelQuestActiveAsync(linkedQuest).GetAwaiter().GetResult(),
            "an explicitly active quest must support cancelling in-progress");
        Assert(!questProgress.IsQuestExplicitlyActive(linkedQuest),
            "cancelling in-progress must remove the explicit active state");
        Assert(questProgress.GetStatus(linkedQuest) == QuestStatus.Available,
            "a cancelled quest must return to its requirements-derived status");
        Assert(!questProgress.CancelQuestActiveAsync(linkedQuest).GetAwaiter().GetResult(),
            "cancelling in-progress twice must be a safe no-op");

        using (var cancelledVerified = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly"))
        {
            cancelledVerified.Open();
            Assert(
                ScalarCount(cancelledVerified,
                    "SELECT COUNT(*) FROM QuestProgress WHERE Id='linked-quest' AND ProfileType=1") == 0,
                "cancelling in-progress must delete the stored state for the current profile");
        }

        var archive = QuestLogArchiveService.Instance;
        archive.InitializeAsync().GetAwaiter().GetResult();
        archive.ArchiveEventsAsync(new[]
        {
            new QuestLogEvent
            {
                QuestId = "old-wipe-quest",
                EventType = QuestEventType.Completed,
                SourceProfile = LogProfileKind.Pve,
                CharacterProfileId = "aaaaaaaaaaaaaaaaaaaaaaaa",
                Timestamp = DateTimeOffset.FromUnixTimeSeconds(1_700_000_010).LocalDateTime
            }
        }).GetAwaiter().GetResult();
        archive.ArchiveEventsAsync(new[]
        {
            new QuestLogEvent
            {
                QuestId = "new-wipe-quest",
                EventType = QuestEventType.Started,
                SourceProfile = LogProfileKind.Pve,
                CharacterProfileId = "bbbbbbbbbbbbbbbbbbbbbbbb",
                Timestamp = DateTimeOffset.FromUnixTimeSeconds(1_700_000_011).LocalDateTime
            }
        }).GetAwaiter().GetResult();

        var currentEvents = archive.LoadEventsAsync(ProfileType.Pve).GetAwaiter().GetResult();
        Assert(currentEvents.Count == 1, "only the active character generation must be loaded");
        Assert(currentEvents[0].QuestId == "new-wipe-quest", "old-wipe events must stay archived but inactive");
        Assert(archive.CachedStats.InactiveGenerations == 1, "the previous generation must remain retained");

        archive.StartNewGenerationAsync(ProfileType.Pve).GetAwaiter().GetResult();
        currentEvents = archive.LoadEventsAsync(ProfileType.Pve).GetAwaiter().GetResult();
        Assert(currentEvents.Count == 0, "a manual new-wipe generation must start empty");

        var logFolder = Path.Combine(tempRoot, "Logs", "session-1");
        Directory.CreateDirectory(logFolder);
        File.WriteAllText(
            Path.Combine(logFolder, "application.log"),
            "SelectProfile ProfileId:cccccccccccccccccccccccc AccountId:12345\nSession mode: Pve\n");
        var notificationLog = Path.Combine(logFolder, "push-notifications.log");
        File.WriteAllText(
            notificationLog,
            "connected wsn-pve-live\n" + QuestJson("incremental-1", 10, 1_700_000_020) + "\n");

        var firstScan = LogSyncService.Instance
            .ArchiveExistingQuestLogsAsync(Path.Combine(tempRoot, "Logs"))
            .GetAwaiter().GetResult();
        Assert(firstScan.EventsAdded == 1, "the first scan must archive the initial event");

        File.AppendAllText(notificationLog, QuestJson("incremental-2", 12, 1_700_000_021) + "\n");
        var secondScan = LogSyncService.Instance
            .ArchiveExistingQuestLogsAsync(Path.Combine(tempRoot, "Logs"))
            .GetAwaiter().GetResult();
        Assert(secondScan.EventsAdded == 1, "an appended scan must archive only the new event");

        var unchangedScan = LogSyncService.Instance
            .ArchiveExistingQuestLogsAsync(Path.Combine(tempRoot, "Logs"))
            .GetAwaiter().GetResult();
        Assert(unchangedScan.FilesSkippedUnchanged == 1, "an unchanged file must be skipped by its cursor");
        var checkpoint = archive.GetFileCheckpointAsync(notificationLog).GetAwaiter().GetResult();
        Assert(checkpoint?.LastReadOffset == new FileInfo(notificationLog).Length, "the file cursor must reach EOF");

        currentEvents = archive.LoadEventsAsync(ProfileType.Pve).GetAwaiter().GetResult();
        Assert(currentEvents.Count == 2, "the active generation must contain both incremental events once");
        Assert(
            currentEvents.All(evt => evt.CharacterProfileId == "cccccccccccccccccccccccc"),
            "application-log profile IDs must be attached to archived events");

        var eft12Folder = Path.Combine(tempRoot, "Logs", "session-1.2");
        Directory.CreateDirectory(eft12Folder);
        File.WriteAllText(
            Path.Combine(eft12Folder, "2026.10.07_0-13-35_1.2.0.0.47888 application_000.log"),
            "Session mode: Pve\n");
        var eft12NotificationLog = Path.Combine(eft12Folder, "push-notifications_000.log");
        File.WriteAllText(
            eft12NotificationLog,
            QuestJson("eft-1.2-recovered", 10, 1_700_000_022) + "\n");

        // Reproduce the v1.5.32 state: the file was read to EOF but its events were
        // discarded because the push log did not contain a wsn-pve marker.
        var eft12File = new FileInfo(eft12NotificationLog);
        archive.ArchiveFileEventsAsync(
                eft12NotificationLog,
                eft12File.Length,
                eft12File.LastWriteTimeUtc.Ticks,
                Array.Empty<QuestLogEvent>(),
                eft12File.Length,
                LogProfileKind.Unknown,
                string.Empty)
            .GetAwaiter()
            .GetResult();

        var recoveredScan = LogSyncService.Instance
            .ArchiveExistingQuestLogsAsync(Path.Combine(tempRoot, "Logs"))
            .GetAwaiter()
            .GetResult();
        Assert(recoveredScan.EventsAdded == 1,
            "an unchanged EFT 1.2 log checkpointed as Unknown must be re-read and recovered");

        currentEvents = archive.LoadEventsAsync(ProfileType.Pve).GetAwaiter().GetResult();
        Assert(currentEvents.Any(evt => evt.QuestId == "eft-1.2-recovered"),
            "the companion application log must classify an EFT 1.2 push event as PVE");
        var recoveredCheckpoint = archive.GetFileCheckpointAsync(eft12NotificationLog)
            .GetAwaiter()
            .GetResult();
        Assert(recoveredCheckpoint?.LastSourceProfile == LogProfileKind.Pve,
            "the recovered EFT 1.2 checkpoint must persist the PVE profile cursor");
    }
    finally
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(tempRoot, recursive: true);
    }
});

Run("profile markers are applied in sequence", () =>
{
    var content = string.Join('\n',
        "connected wsn-pve-live",
        QuestJson("pve-quest", 10, 1_700_000_000),
        "connected wsn-pvp-live",
        QuestJson("pvp-quest", 12, 1_700_000_001));
    var parsed = LogSyncService.Instance.ParseLogContentBatch(
        content,
        "push-notifications.log",
        LogProfileKind.Unknown);

    Assert(parsed.Events.Count == 2, "expected two quest events");
    Assert(parsed.Events[0].SourceProfile == LogProfileKind.Pve, "first event must be PVE");
    Assert(parsed.Events[1].SourceProfile == LogProfileKind.Pvp, "second event must be PVP");
    Assert(parsed.FinalSourceProfile == LogProfileKind.Pvp, "final cursor profile must be PVP");
});

Run("removed and Arena-only quests are excluded without hiding live EFT quests", () =>
{
    Assert(
        QuestExclusionPolicy.IsExcludedStoredQuest(
            "quest-arena",
            "bsg-arena",
            "Arena Task",
            "Ref",
            "Arena",
            isApproved: true),
        "an explicitly Arena-located quest must be excluded");
    Assert(
        QuestExclusionPolicy.IsExcludedStoredQuest(
            "fandom_arena_business",
            null,
            "Arena Business",
            "Ref",
            null,
            isApproved: false),
        "a Wiki-only Ref quest must be excluded as an Arena quest line");
    Assert(
        !QuestExclusionPolicy.IsExcludedStoredQuest(
            "easy-money-part-1",
            "6658a15615cbb1b876c4d754",
            "Easy Money - Part 1",
            "Ref",
            "Customs",
            isApproved: true),
        "a structured Ref quest completed in EFT must remain visible");
    Assert(
        !QuestExclusionPolicy.IsExcludedWikiQuest(
            "Easy Money - Part 1",
            "Ref",
            "Customs",
            hasStructuredQuest: true),
        "the Wiki may update an existing structured main-game Ref quest");
    Assert(
        QuestExclusionPolicy.IsArenaLocation("Customs; Arena"),
        "Arena must be recognized in a multi-location value");
    Assert(
        QuestExclusionPolicy.IsExplicitlyRemovedQuest("60e729cf5698ee7b05057439", "outdated label"),
        "Swift One must be excluded by its stable BSG id");
    Assert(
        QuestExclusionPolicy.IsExplicitlyRemovedQuest(null, "Swift One"),
        "a stale Wiki-only Swift One row must be excluded by exact normalized name");
    Assert(
        !QuestExclusionPolicy.IsExplicitlyRemovedQuest(null, "Swift Strike"),
        "similar live quest names must not be excluded");
    Assert(
        QuestExclusionPolicy.IsExcludedApiQuest(
            "60e729cf5698ee7b05057439",
            "Swift One",
            "Woods"),
        "a stale structured API payload must not re-add Swift One");
});

Run("excluded quest cleanup removes dependencies and preserves live EFT quests", () =>
{
    var tempRoot = Path.Combine(Path.GetTempPath(), "TarkovHelperArenaRegression", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempRoot);
    var databasePath = Path.Combine(tempRoot, "arena-cleanup.db");

    try
    {
        using var connection = new SqliteConnection($"Data Source={databasePath}");
        connection.Open();
        using (var schema = connection.CreateCommand())
        {
            schema.CommandText = @"
                CREATE TABLE Quests (
                    Id TEXT PRIMARY KEY, BsgId TEXT, Name TEXT, NameEN TEXT,
                    Trader TEXT, Location TEXT, IsApproved INTEGER NOT NULL);
                CREATE TABLE QuestRequirements (QuestId TEXT, RequiredQuestId TEXT);
                CREATE TABLE QuestObjectives (QuestId TEXT);
                CREATE TABLE QuestRequiredItems (QuestId TEXT);
                CREATE TABLE OptionalQuests (QuestId TEXT, AlternativeQuestId TEXT);
                CREATE TABLE ApiMarkers (QuestBsgId TEXT, QuestNameEn TEXT);

                INSERT INTO Quests VALUES
                    ('arena', 'arena-bsg', 'Arena Task', 'Arena Task', 'Ref', 'Arena', 1),
                    ('fandom_arena', NULL, 'Arena Business', 'Arena Business', 'Ref', NULL, 0),
                    ('swift-one', '60e729cf5698ee7b05057439', 'Swift One', 'Swift One', 'Jaeger', 'Woods', 1),
                    ('eft-ref', 'eft-bsg', 'Easy Money - Part 1', 'Easy Money - Part 1', 'Ref', 'Customs', 1),
                    ('after-arena', 'after-bsg', 'After Arena', 'After Arena', 'Prapor', 'Customs', 1),
                    ('after-swift', 'after-swift-bsg', 'After Swift', 'After Swift', 'Jaeger', 'Woods', 1);
                INSERT INTO QuestRequirements VALUES
                    ('after-arena', 'arena'), ('eft-ref', 'after-arena'), ('after-swift', 'swift-one');
                INSERT INTO QuestObjectives VALUES ('arena'), ('fandom_arena'), ('swift-one'), ('eft-ref');
                INSERT INTO QuestRequiredItems VALUES ('arena'), ('eft-ref');
                INSERT INTO OptionalQuests VALUES ('arena', 'eft-ref'), ('eft-ref', 'fandom_arena');
                INSERT INTO ApiMarkers VALUES
                    ('arena-bsg', 'Arena Task'),
                    ('60e729cf5698ee7b05057439', 'Swift One'),
                    ('eft-bsg', 'Easy Money - Part 1');";
            schema.ExecuteNonQuery();
        }

        using var transaction = connection.BeginTransaction();
        var removed = QuestExclusionPolicy.RemoveExcludedRowsAsync(connection, transaction)
            .GetAwaiter()
            .GetResult();
        transaction.Commit();

        Assert(removed == 3, "both Arena representations and Swift One must be removed");
        Assert(ScalarCount(connection, "SELECT COUNT(*) FROM Quests WHERE Id='eft-ref'") == 1,
            "the main-game Ref quest must remain");
        Assert(ScalarCount(connection, "SELECT COUNT(*) FROM QuestRequirements WHERE RequiredQuestId='arena'") == 0,
            "incoming prerequisite links to deleted Arena quests must be removed");
        Assert(ScalarCount(connection, "SELECT COUNT(*) FROM QuestRequirements WHERE RequiredQuestId='swift-one'") == 0,
            "incoming prerequisite links to deleted Swift One must be removed");
        Assert(ScalarCount(connection, "SELECT COUNT(*) FROM QuestObjectives WHERE QuestId IN ('arena','fandom_arena','swift-one')") == 0,
            "excluded quest objectives must be removed");
        Assert(ScalarCount(connection, "SELECT COUNT(*) FROM QuestRequiredItems WHERE QuestId='arena'") == 0,
            "Arena required items must be removed");
        Assert(ScalarCount(connection, "SELECT COUNT(*) FROM OptionalQuests") == 0,
            "both sides of optional Arena links must be removed");
        Assert(ScalarCount(connection, "SELECT COUNT(*) FROM ApiMarkers WHERE QuestBsgId='arena-bsg'") == 0,
            "Arena API markers must be removed");
        Assert(ScalarCount(connection, "SELECT COUNT(*) FROM ApiMarkers WHERE QuestBsgId='60e729cf5698ee7b05057439'") == 0,
            "Swift One API markers must be removed");
        Assert(ScalarCount(connection, "SELECT COUNT(*) FROM ApiMarkers WHERE QuestBsgId='eft-bsg'") == 1,
            "main-game API markers must remain");
    }
    finally
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(tempRoot, recursive: true);
    }
});

Run("Metal Birds policy keeps the current Peacekeeper quest on its stable game identity", () =>
{
    var tempRoot = Path.Combine(Path.GetTempPath(), "TarkovHelperMetalBirdsRegression", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempRoot);
    var sourcePath = Path.GetFullPath(Path.Combine("TarkovHelper", "Assets", "tarkov_data.db"));
    var databasePath = Path.Combine(tempRoot, "metal-birds.db");
    File.Copy(sourcePath, databasePath);

    try
    {
        using var connection = new SqliteConnection($"Data Source={databasePath}");
        connection.Open();
        using (var seed = connection.CreateCommand())
        {
            seed.CommandText = @"
                INSERT OR IGNORE INTO Quests (
                    Id, BsgId, Name, NameEN, Trader, Location, UpdatedAt)
                VALUES (
                    @duplicateId, NULL, 'Metal Birds', 'Metal Birds',
                    'Peacekeeper', 'Woods', '2026-10-15T00:00:00Z');
                INSERT OR IGNORE INTO QuestObjectives (
                    Id, QuestId, SortOrder, ObjectiveType, Description, UpdatedAt)
                VALUES (
                    'metal-birds-regression-objective', @duplicateId, 0,
                    'Collect', 'duplicate objective', '2026-10-15T00:00:00Z');";
            seed.Parameters.AddWithValue("@duplicateId", MetalBirdsQuestPolicy.DuplicateWikiQuestId);
            seed.ExecuteNonQuery();
        }

        using (var transaction = connection.BeginTransaction())
        {
            var changed = MetalBirdsQuestPolicy.ApplyAsync(connection, transaction)
                .GetAwaiter()
                .GetResult();
            transaction.Commit();
            Assert(changed >= 2, "the canonical and duplicate identities must both be handled");
        }

        using (var transaction = connection.BeginTransaction())
        {
            MetalBirdsQuestPolicy.ApplyAsync(connection, transaction).GetAwaiter().GetResult();
            transaction.Commit();
        }

        Assert(ScalarCount(connection, $@"
                SELECT COUNT(*) FROM Quests
                WHERE BsgId='{MetalBirdsQuestPolicy.GameQuestId}'
                  AND NameEN='Metal Birds'
                  AND Trader='Peacekeeper'
                  AND Location='Woods'") == 1,
            "Metal Birds must retain the old stable BSG ID with current metadata");
        Assert(ScalarCount(connection, $@"
                SELECT COUNT(*) FROM Quests
                WHERE Id='{MetalBirdsQuestPolicy.DuplicateWikiQuestId}'") == 0,
            "the Wiki-only duplicate must be removed");
        Assert(ScalarCount(connection, $@"
                SELECT COUNT(*) FROM QuestObjectives objective
                JOIN Quests quest ON quest.Id=objective.QuestId
                WHERE quest.BsgId='{MetalBirdsQuestPolicy.GameQuestId}'") == 4,
            "Metal Birds must contain the four current Wiki objectives");
        Assert(ScalarCount(connection, $@"
                SELECT COUNT(*) FROM QuestObjectives objective
                JOIN Quests quest ON quest.Id=objective.QuestId
                WHERE quest.BsgId='{MetalBirdsQuestPolicy.GameQuestId}'
                  AND objective.ObjectiveType='Collect'
                  AND objective.MapName='Woods'
                  AND objective.LocationPoints IS NOT NULL") == 2,
            "both Woods acquisition objectives must retain map coordinates");
        Assert(ScalarCount(connection, $@"
                SELECT COUNT(*) FROM QuestRequiredItems item
                JOIN Quests quest ON quest.Id=item.QuestId
                WHERE quest.BsgId='{MetalBirdsQuestPolicy.GameQuestId}'") == 2,
            "Metal Birds must require only the current controller and gyroscope");
    }
    finally
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(tempRoot, recursive: true);
    }
});

Run("Metal Birds user progress migration preserves quest and objective state", () =>
{
    var tempRoot = Path.Combine(Path.GetTempPath(), "TarkovHelperMetalBirdsProgress", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempRoot);
    var databasePath = Path.Combine(tempRoot, "user_data.db");

    try
    {
        using var connection = new SqliteConnection($"Data Source={databasePath}");
        connection.Open();
        using (var schema = connection.CreateCommand())
        {
            schema.CommandText = $@"
                CREATE TABLE QuestProgress (
                    Id TEXT, ProfileType INTEGER NOT NULL, NormalizedName TEXT,
                    Status TEXT NOT NULL, UpdatedAt TEXT NOT NULL,
                    PRIMARY KEY (Id, ProfileType));
                CREATE TABLE ObjectiveProgress (
                    Id TEXT, ProfileType INTEGER NOT NULL, QuestId TEXT,
                    IsCompleted INTEGER NOT NULL, UpdatedAt TEXT NOT NULL,
                    PRIMARY KEY (Id, ProfileType));
                INSERT INTO QuestProgress VALUES
                    ('{MetalBirdsQuestPolicy.CanonicalQuestId}', 1, 'lend-lease---part-1', 'Active', '2026-10-07T00:00:00Z'),
                    ('{MetalBirdsQuestPolicy.DuplicateWikiQuestId}', 1, 'metal-birds', 'Done', '2026-10-15T00:00:00Z');
                INSERT INTO ObjectiveProgress VALUES
                    ('fandomobj_770a194e667df32c86d1ce7f', 1, '{MetalBirdsQuestPolicy.DuplicateWikiQuestId}', 1, '2026-10-15T00:00:00Z');";
            schema.ExecuteNonQuery();
        }

        MetalBirdsQuestPolicy.MigrateUserProgressAsync(connection).GetAwaiter().GetResult();
        MetalBirdsQuestPolicy.MigrateUserProgressAsync(connection).GetAwaiter().GetResult();

        Assert(ScalarCount(connection, $@"
                SELECT COUNT(*) FROM QuestProgress
                WHERE Id='{MetalBirdsQuestPolicy.CanonicalQuestId}'
                  AND ProfileType=1
                  AND NormalizedName='metal-birds'
                  AND Status='Done'") == 1,
            "the strongest current progress state must move to the canonical quest");
        Assert(ScalarCount(connection, $@"
                SELECT COUNT(*) FROM QuestProgress
                WHERE Id='{MetalBirdsQuestPolicy.DuplicateWikiQuestId}'") == 0,
            "duplicate quest progress must be removed after migration");
        Assert(ScalarCount(connection, $@"
                SELECT COUNT(*) FROM ObjectiveProgress
                WHERE Id='0BlpeIPS1xfwFMYIHimXQ0'
                  AND QuestId='{MetalBirdsQuestPolicy.CanonicalQuestId}'
                  AND IsCompleted=1") == 1,
            "completed objective state must move to the canonical objective ID");
    }
    finally
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(tempRoot, recursive: true);
    }
});

Run("packaged Postman Pat pickup loads into Factory map objectives", () =>
{
    var service = QuestObjectiveDbService.Instance;
    Assert(service.LoadObjectivesAsync().GetAwaiter().GetResult(),
        "the production map objective loader must load the packaged database");
    var factory = new MapConfig
    {
        Key = "Factory", DisplayName = "Factory",
        Aliases = new List<string> { "factory4_day", "factory4_night", "Night Factory" }
    };
    var canonicalId = "aHR0cHM6Ly9lc2NhcGVmcm9tdGFya292LmZhbmRvbS5jb20vd2lraS9Qb3N0bWFuX1BhdF8tX1BhcnRfMQ==";
    var pickups = service.GetObjectivesForMap("Factory", factory)
        .Where(objective => objective.QuestId == canonicalId).ToList();
    Assert(pickups.Count == 1 && pickups[0].ObjectiveType == QuestObjectiveType.Collect,
        "Factory must load only the letter pickup, not delivery or extraction duplicates");
    Assert(pickups[0].HasCoordinates && pickups[0].LocationPoints.Single().FloorId == "main",
        "the production loader must expose the pickup's ground-floor marker");
});

Run("packaged Revision Reserve loads all four inspection and marking locations", () =>
{
    var service = QuestObjectiveDbService.Instance;
    Assert(service.LoadObjectivesAsync().GetAwaiter().GetResult(), "map objectives must load");
    var reserve = new MapConfig { Key = "Reserve", DisplayName = "Reserve" };
    var objectives = service.GetObjectivesForMap("Reserve", reserve)
        .Where(objective => objective.QuestName == "Revision - Reserve").ToList();
    Assert(objectives.Count == 8, "all eight current Wiki objectives must be available on Reserve");
    Assert(objectives.Count(objective => objective.ObjectiveType == QuestObjectiveType.Visit) == 4 &&
           objectives.Count(objective => objective.ObjectiveType == QuestObjectiveType.Mark) == 4,
        "each of the four vehicles must have separate inspection and marking objectives");
    Assert(objectives.All(objective => objective.LocationPoints.Single().FloorId == "main"),
        "all four vehicles must be displayed on Reserve's ground floor");
    Assert(objectives.Min(objective => objective.LocationPoints[0].Z) < -150 &&
           objectives.Max(objective => objective.LocationPoints[0].Z) > 120,
        "vehicle markers must span their real Reserve locations, not the old central cluster");
});

Run("packaged quest database contains no excluded rows or orphaned links", () =>
{
    var databasePath = Path.GetFullPath(Path.Combine("TarkovHelper", "Assets", "tarkov_data.db"));
    Assert(File.Exists(databasePath), $"the packaged quest database must exist: {databasePath}");

    using var connection = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly");
    connection.Open();
    using (var command = connection.CreateCommand())
    {
        command.CommandText = "SELECT Id, BsgId, COALESCE(NameEN, Name, ''), Trader, Location, IsApproved FROM Quests";
        using var reader = command.ExecuteReader();
        var excludedNames = new List<string>();
        while (reader.Read())
        {
            var id = reader.GetString(0);
            var bsgId = reader.IsDBNull(1) ? null : reader.GetString(1);
            var name = reader.GetString(2);
            var trader = reader.IsDBNull(3) ? null : reader.GetString(3);
            var location = reader.IsDBNull(4) ? null : reader.GetString(4);
            var isApproved = !reader.IsDBNull(5) && reader.GetInt32(5) == 1;
            if (QuestExclusionPolicy.IsExcludedStoredQuest(
                    id,
                    bsgId,
                    name,
                    trader,
                    location,
                    isApproved))
            {
                excludedNames.Add(id);
            }
        }

        Assert(excludedNames.Count == 0,
            $"the packaged database still contains excluded quests: {string.Join(", ", excludedNames)}");
    }

    Assert(ScalarCount(connection,
            "SELECT COUNT(*) FROM Quests WHERE NameEN='Provide Viewership' AND Trader='Ref' AND Location='Customs'") == 1,
        "the EFT Customs quest Provide Viewership must remain packaged");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*)
            FROM QuestObjectives objective
            JOIN Quests quest ON quest.Id=objective.QuestId
            WHERE quest.BsgId='5ae449d986f774453a54a7e1'") == 3,
        "packaged Supervisor must contain exactly the three current Wiki stash goals");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*)
            FROM QuestObjectives objective
            JOIN Quests quest ON quest.Id=objective.QuestId
            WHERE quest.BsgId='5ae449d986f774453a54a7e1'
              AND objective.ObjectiveType='Stash'
              AND objective.MapName='Interchange'") == 3,
        "the three Wiki-listed Supervisor goals must be Interchange stash objectives");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*)
            FROM QuestRequiredItems item
            JOIN Quests quest ON quest.Id=item.QuestId
            WHERE quest.BsgId='5ae449d986f774453a54a7e1'") == 3,
        "Supervisor must require exactly the three keys used by its Wiki objectives");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*)
            FROM QuestObjectives objective
            JOIN Quests quest ON quest.Id=objective.QuestId
            WHERE quest.BsgId='5ae449d986f774453a54a7e1'
              AND objective.Description LIKE 'Hand over%'") == 0,
        "the obsolete Supervisor hand-over objective must not remain");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*)
            FROM QuestRequirements requirement
            LEFT JOIN Quests quest ON quest.Id=requirement.QuestId
            LEFT JOIN Quests required ON required.Id=requirement.RequiredQuestId
            WHERE quest.Id IS NULL OR required.Id IS NULL") == 0,
        "quest prerequisites must not reference deleted Arena quests");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*)
            FROM OptionalQuests optionalQuest
            LEFT JOIN Quests quest ON quest.Id=optionalQuest.QuestId
            LEFT JOIN Quests alternative ON alternative.Id=optionalQuest.AlternativeQuestId
            WHERE quest.Id IS NULL OR alternative.Id IS NULL") == 0,
        "optional quest links must not reference deleted Arena quests");

    Assert(TableExists(connection, "WikiQuestMetadata"),
        "the packaged database must include Wiki requirement metadata");
    Assert(TableExists(connection, "QuestIdentityAliases"),
        "the packaged database must support future game-log ID aliases");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*)
            FROM QuestRequiredItems item
            JOIN Quests quest ON quest.Id=item.QuestId
            WHERE quest.NameEN='Invasive Therapy'
              AND item.ItemName LIKE 'P22%'
              AND item.Count=5
              AND item.RequiresFIR=1
              AND item.RequirementType='Handover'") == 1,
        "Invasive Therapy must require five FIR P22 injectors");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*)
            FROM QuestRequiredItems item
            JOIN Quests quest ON quest.Id=item.QuestId
            WHERE quest.NameEN='Invasive Therapy'
              AND item.ItemName LIKE '%XTG-12%'
              AND item.Count=5
              AND item.RequiresFIR=1
              AND item.RequirementType='Handover'") == 1,
        "Invasive Therapy must require five FIR XTG-12 injectors");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*)
            FROM QuestRequiredItems item
            JOIN Quests quest ON quest.Id=item.QuestId
            WHERE quest.NameEN='Invasive Therapy'
              AND item.ItemName LIKE 'Obdolbos%'
              AND item.Count=3
              AND item.RequirementType='Stash'") == 1,
        "Invasive Therapy must require three Obdolbos stash items");
    Assert(ScalarCount(connection, "SELECT COUNT(*) FROM QuestRequirements WHERE GroupId > 0") > 0,
        "Wiki OR prerequisite groups must be preserved in the packaged database");
    Assert(ScalarCount(connection, $@"
            SELECT COUNT(*) FROM Quests
            WHERE BsgId='{MetalBirdsQuestPolicy.GameQuestId}'
              AND NameEN='Metal Birds'
              AND Trader='Peacekeeper'
              AND Location='Woods'") == 1,
        "packaged Metal Birds must use the current Peacekeeper identity");
    Assert(ScalarCount(connection, $@"
            SELECT COUNT(*) FROM Quests
            WHERE Id='{MetalBirdsQuestPolicy.DuplicateWikiQuestId}'
               OR NameEN='Lend-Lease - Part 1'") == 0,
        "packaged data must not retain the duplicate or old Metal Birds identity");
    Assert(ScalarCount(connection, $@"
            SELECT COUNT(*) FROM QuestObjectives objective
            JOIN Quests quest ON quest.Id=objective.QuestId
            WHERE quest.BsgId='{MetalBirdsQuestPolicy.GameQuestId}'") == 4,
        "packaged Metal Birds must contain four current objectives");
    Assert(ScalarCount(connection, $@"
            SELECT COUNT(*) FROM QuestRequiredItems item
            JOIN Quests quest ON quest.Id=item.QuestId
            WHERE quest.BsgId='{MetalBirdsQuestPolicy.GameQuestId}'") == 2,
        "packaged Metal Birds must require only two current quest items");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*)
            FROM WikiQuestMetadata metadata
            JOIN Quests quest ON quest.Id=metadata.QuestId
            WHERE quest.NameEN='Invasive Therapy'
              AND metadata.HasUnverifiedRequirements=1
              AND metadata.RequirementNotes LIKE '%Loyalty Level 3%Therapist%'") == 1,
        "Invasive Therapy must retain the Therapist loyalty requirement restored by the current English Wiki");

    Assert(ScalarCount(connection, @"
            SELECT COUNT(*) FROM Quests
            WHERE NameEN IN (
                'Make Amends', 'Make Amends - Buyout', 'Make Amends - Equipment',
                'Make Amends - Quarantine', 'Make Amends - Security',
                'Make Amends - Software', 'Make Amends - Sweep Up')") == 7,
        "the complete seven-quest Make Amends chain must be packaged");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*) FROM QuestObjectives objective
            JOIN Quests quest ON quest.Id=objective.QuestId
            WHERE quest.NameEN='Make Amends'") == 4,
        "Make Amends must contain the four current Wiki objectives");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*) FROM QuestObjectives objective
            JOIN Quests quest ON quest.Id=objective.QuestId
            WHERE quest.NameEN='Make Amends'
              AND objective.ObjectiveType='Collect'
              AND objective.Description LIKE '%V3%'
              AND objective.MapName='Lighthouse'
              AND objective.LocationPoints IS NULL
              AND json_array_length(objective.OptionalPoints)=2
              AND objective.LocationName LIKE '%샬레%테니스%' ") == 1,
        "Make Amends must use the two current Wiki V3 drive areas");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*)
            FROM QuestObjectives objective
            JOIN Quests quest ON quest.Id=objective.QuestId
            JOIN json_each(objective.OptionalPoints) point
            WHERE quest.NameEN='Make Amends'
              AND objective.ObjectiveType='Collect'
              AND objective.Description LIKE '%V3%'
              AND (
                  (ABS(json_extract(point.value, '$.X') - (-123.6628770633024)) < 0.000001
                   AND ABS(json_extract(point.value, '$.Z') - 104.05403435728749) < 0.000001)
                  OR
                  (ABS(json_extract(point.value, '$.X') - (-71.172)) < 0.000001
                   AND ABS(json_extract(point.value, '$.Z') - 131.3706) < 0.000001)
              )") == 2,
        "Make Amends must mark the southern chalet and tennis-court tent");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*)
            FROM QuestObjectives objective
            JOIN Quests quest ON quest.Id=objective.QuestId
            WHERE quest.NameEN IN (
                    'Getting Acquainted',
                    'Make Amends',
                    'To the Light - Getting Acquainted')
              AND objective.Description LIKE '%V3%'
              AND objective.ObjectiveType<>'HandOver'
              AND objective.LocationPoints IS NULL
              AND json_array_length(objective.OptionalPoints)=2") == 3,
        "all V3 drive acquisition quests must share the corrected Wiki locations");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*) FROM QuestRequiredItems item
            JOIN Quests quest ON quest.Id=item.QuestId
            WHERE quest.NameEN='Make Amends'
              AND item.ItemName='Secure Flash drive V3'
              AND item.Count=1
              AND item.RequiresFIR=1
              AND item.RequirementType='Handover'") == 1,
        "Make Amends must require exactly one FIR Secure Flash drive V3");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*) FROM QuestRequiredItems item
            JOIN Quests quest ON quest.Id=item.QuestId
            WHERE quest.NameEN='Make Amends'") == 1,
        "obsolete Make Amends key requirements must not remain");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*) FROM QuestRequiredItems item
            JOIN Quests quest ON quest.Id=item.QuestId
            WHERE quest.NameEN='Make Amends - Buyout'
              AND item.ItemName='Roubles'
              AND item.Count=1000000
              AND item.RequirementType='Handover'") == 1,
        "Make Amends - Buyout must require 1,000,000 RUB");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*) FROM QuestRequiredItems item
            JOIN Quests quest ON quest.Id=item.QuestId
            WHERE quest.NameEN='Make Amends - Equipment'
              AND item.ItemName LIKE 'SVDS%'
              AND item.Count=4
              AND item.RequiresFIR=1
              AND item.RequirementType='Handover'") == 1,
        "Make Amends - Equipment must require four FIR SVDS rifles");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*) FROM QuestRequiredItems item
            JOIN Quests quest ON quest.Id=item.QuestId
            WHERE quest.NameEN='Make Amends - Security'
              AND item.ItemName LIKE '%Camera%'
              AND item.Count=4
              AND item.RequirementType='Stash'") == 1,
        "Make Amends - Security must require four camera placements");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*) FROM QuestRequiredItems item
            JOIN Quests quest ON quest.Id=item.QuestId
            WHERE quest.NameEN='Make Amends - Software'
              AND item.ItemName='Secure Flash drive'
              AND item.Count=15
              AND item.RequiresFIR=1
              AND item.RequirementType='Handover'") == 1,
        "Make Amends - Software must require fifteen FIR Secure Flash drives");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*) FROM QuestObjectives objective
            JOIN Quests quest ON quest.Id=objective.QuestId
            WHERE quest.NameEN='Make Amends - Sweep Up'
              AND objective.ObjectiveType='Kill'
              AND objective.TargetCount=25") == 1,
        "Make Amends - Sweep Up must require 25 Raider eliminations");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*) FROM Quests
            WHERE (NameEN='Make Amends - Buyout' AND RequiredDecodeCount=1)
               OR (NameEN='Make Amends - Security' AND RequiredDecodeCount=2)
               OR (NameEN='Make Amends - Software' AND RequiredDecodeCount=3)") == 3,
        "the three decoded transmitter branches must use decode counts 1, 2, and 3");
    Assert(ScalarCount(connection, @"
            SELECT COUNT(*) FROM QuestRequirements requirement
            JOIN Quests quest ON quest.Id=requirement.QuestId
            JOIN Quests required ON required.Id=requirement.RequiredQuestId
            WHERE quest.NameEN='Make Amends'
              AND required.NameEN IN (
                  'Make Amends - Equipment',
                  'Make Amends - Quarantine',
                  'Make Amends - Sweep Up')
              AND requirement.GroupId > 0") == 3,
        "Make Amends must retain all three alternative branch prerequisites");
});

Run("incomplete JSON is carried into the next chunk", () =>
{
    var json = QuestJson("chunked-quest", 10, 1_700_000_002);
    var splitAt = json.Length / 2;
    var first = LogSyncService.Instance.ParseLogContentBatch(
        "connected wsn-pve-live\n" + json[..splitAt],
        "push-notifications.log",
        LogProfileKind.Unknown);
    Assert(first.Events.Count == 0, "partial JSON must not emit an event");
    Assert(first.PendingText.Length > 0, "partial JSON must be retained");

    var second = LogSyncService.Instance.ParseLogContentBatch(
        first.PendingText + json[splitAt..],
        "push-notifications.log",
        first.FinalSourceProfile);
    Assert(second.Events.Count == 1, "completed JSON must emit one event");
    Assert(second.Events[0].QuestId == "chunked-quest", "quest ID must survive chunking");
    Assert(second.Events[0].SourceProfile == LogProfileKind.Pve, "profile cursor must survive chunking");
});

Run("archive keys isolate profile families", () =>
{
    var timestamp = DateTimeOffset.FromUnixTimeSeconds(1_700_000_003).LocalDateTime;
    var pve = new QuestLogEvent
    {
        QuestId = "same-quest",
        EventType = QuestEventType.Completed,
        SourceProfile = LogProfileKind.Pve,
        Timestamp = timestamp
    };
    var pvp = new QuestLogEvent
    {
        QuestId = "same-quest",
        EventType = QuestEventType.Completed,
        SourceProfile = LogProfileKind.Pvp,
        Timestamp = timestamp
    };

    Assert(
        QuestLogArchiveService.GetEventKey(pve) != QuestLogArchiveService.GetEventKey(pvp),
        "PVE and PVP events must not share an archive key");
});

Run("current EFT screenshot filenames expose coordinates", () =>
{
    var parser = new ScreenshotCoordinateParser();
    var parsed = parser.TryParse(
        "2026-08-13[19-57]_-169.17, 6.19, -475.66_0.08716, 0.80955, -0.12443, 0.56705_19.68 (0).png",
        out var position);

    Assert(parsed, "the current EFT screenshot filename format must be recognized");
    Assert(position != null, "a recognized screenshot must return coordinates");
    Assert(Math.Abs(position!.X - (-169.17)) < 0.001, "the screenshot X coordinate must be preserved");
    Assert(Math.Abs(position.Y - 6.19) < 0.001, "the screenshot height coordinate must be preserved");
    Assert(Math.Abs((position.Z ?? 0) - (-475.66)) < 0.001, "the screenshot Z coordinate must be preserved");
    Assert(position.Angle.HasValue, "the screenshot quaternion must produce a facing angle");
});

Run("map marker grouping keeps distant quest locations separate", () =>
{
    var chain = new[]
    {
        (Id: "a", X: 0.0, Y: 0.0),
        (Id: "b", X: 30.0, Y: 0.0),
        (Id: "c", X: 60.0, Y: 0.0)
    };

    Assert(MapMarkerGroupingPolicy.AreAnchorsClose(0, 0, 30, 0),
        "nearby quest markers must remain eligible for label grouping");
    Assert(!MapMarkerGroupingPolicy.AreAnchorsClose(0, 0, 60, 0),
        "distant quest markers must not be grouped because their labels overlap");

    var clusters = MapMarkerGroupingPolicy.PartitionByAnchorProximity(
        chain,
        marker => (marker.X, marker.Y));

    Assert(clusters.Count == 2,
        "a chain of nearby overlaps must be split before it merges distant endpoints");
    Assert(clusters.All(cluster =>
            cluster.All(first => cluster.All(second =>
                MapMarkerGroupingPolicy.AreAnchorsClose(first.X, first.Y, second.X, second.Y)))),
        "every grouped quest marker must be close to every other marker in that group");
});

Run("screenshot watcher emits a parsed position for a new EFT screenshot", () =>
{
    var tempRoot = Path.Combine(Path.GetTempPath(), "TarkovHelperScreenshotRegression", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempRoot);

    try
    {
        var detected = new TaskCompletionSource<TarkovHelper.Models.Map.EftPosition>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var watcher = new ScreenshotWatcherService(new ScreenshotCoordinateParser())
        {
            DebounceDelayMs = 50
        };
        watcher.PositionDetected += (_, args) => detected.TrySetResult(args.Position);

        Assert(watcher.StartWatching(tempRoot), "the screenshot watcher must start for an existing folder");
        var fileName = "2026-08-13[19-57]_-169.17, 6.19, -475.66_0.08716, 0.80955, -0.12443, 0.56705_19.68 (0).png";
        File.WriteAllText(Path.Combine(tempRoot, fileName), "regression");

        var position = detected.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        Assert(Math.Abs(position.X - (-169.17)) < 0.001, "the watcher must emit the parsed X coordinate");
        Assert(Math.Abs((position.Z ?? 0) - (-475.66)) < 0.001, "the watcher must emit the parsed Z coordinate");
    }
    finally
    {
        Directory.Delete(tempRoot, recursive: true);
    }
});

Run("multi-map and all-map kill objectives apply without map markers", () =>
{
    var labs = new MapConfig
    {
        Key = "Labs",
        DisplayName = "The Lab",
        Aliases = new List<string> { "labs", "lab" }
    };
    var streets = new MapConfig
    {
        Key = "StreetsOfTarkov",
        DisplayName = "Streets of Tarkov",
        Aliases = new List<string> { "streets" }
    };

    Assert(labs.MatchesMapExpression("Reserve, The Lab"), "a multi-map expression must match The Lab");
    Assert(streets.MatchesMapExpression("Streets of Tarkov, Interchange"), "spaced map names must match map keys");
    Assert(labs.MatchesMapExpression("Any"), "Any must match every map");

    var listOnlyKill = new TaskObjectiveWithLocation
    {
        ObjectiveId = "kill-on-labs",
        Type = "kill",
        ApplicableMapNames = new List<string> { "The Lab", "Reserve" }
    };
    Assert(listOnlyKill.Locations.Count == 0, "a list-only kill objective must not invent a marker location");
    Assert(listOnlyKill.AppliesToMap("Labs", labs), "a list-only kill objective must appear on its matching map");
    Assert(!listOnlyKill.AppliesToMap("StreetsOfTarkov", streets), "a list-only kill objective must stay off unrelated maps");

    listOnlyKill.AppliesToAllMaps = true;
    Assert(listOnlyKill.AppliesToMap("StreetsOfTarkov", streets), "an all-map kill objective must appear on every map");
});

Run("screenshot cleanup preview only selects safe top-level PNG files", () =>
{
    var tempRoot = Path.Combine(Path.GetTempPath(), "TarkovHelperCleanupRegression", Guid.NewGuid().ToString("N"));
    var screenshotFolder = Path.Combine(tempRoot, "Screenshots");
    var nestedFolder = Path.Combine(screenshotFolder, "nested");
    Directory.CreateDirectory(nestedFolder);

    try
    {
        var oldPng = Path.Combine(screenshotFolder, "old.png");
        var uppercasePng = Path.Combine(screenshotFolder, "older.PNG");
        var recentPng = Path.Combine(screenshotFolder, "recent.png");
        File.WriteAllText(oldPng, "old");
        File.WriteAllText(uppercasePng, "older");
        File.WriteAllText(recentPng, "recent");
        File.WriteAllText(Path.Combine(screenshotFolder, "keep.txt"), "keep");
        File.WriteAllText(Path.Combine(nestedFolder, "keep.png"), "keep");

        var now = DateTime.UtcNow;
        File.SetLastWriteTimeUtc(oldPng, now.AddMinutes(-2));
        File.SetLastWriteTimeUtc(uppercasePng, now.AddMinutes(-1));
        File.SetLastWriteTimeUtc(recentPng, now);

        var valid = ScreenshotFolderCleanupService.TryCreatePreview(
            screenshotFolder,
            out var preview,
            out var error,
            now);

        Assert(valid, $"a valid Screenshots folder must be accepted: {error}");
        Assert(preview != null, "cleanup preview must be returned");
        Assert(preview!.Files.Count == 2, "only old top-level PNG files must be selected");
        Assert(preview.SkippedRecentCount == 1, "a recently written PNG must be protected");
        Assert(preview.Files.All(path => Path.GetDirectoryName(path) == screenshotFolder), "nested files must never be selected");

        Assert(
            !ScreenshotFolderCleanupService.TryCreatePreview(tempRoot, out _, out _, now),
            "a folder not named Screenshots must be rejected");
    }
    finally
    {
        Directory.Delete(tempRoot, recursive: true);
    }
});

Run("user database read and write connections use isolated caches", () =>
{
    var tempRoot = Path.Combine(Path.GetTempPath(), "TarkovHelperSqliteRegression", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempRoot);
    var databasePath = Path.Combine(tempRoot, "user_data.db");
    var readOnly = new SqliteConnectionStringBuilder(
        UserDataDbService.BuildApplicationConnectionString(databasePath, readOnly: true));
    var writable = new SqliteConnectionStringBuilder(
        UserDataDbService.BuildApplicationConnectionString(databasePath));

    Assert(readOnly.Mode == SqliteOpenMode.ReadOnly, "read connections must remain read-only");
    Assert(writable.Mode == SqliteOpenMode.ReadWriteCreate, "archive connections must remain writable");
    Assert(readOnly.Cache == SqliteCacheMode.Private, "read connections must use a private cache");
    Assert(writable.Cache == SqliteCacheMode.Private, "write connections must use a private cache");

    try
    {
        using (var create = new SqliteConnection(writable.ConnectionString))
        {
            create.Open();
            using var command = create.CreateCommand();
            command.CommandText = "CREATE TABLE ArchiveProbe (Id INTEGER PRIMARY KEY)";
            command.ExecuteNonQuery();
        }

        using (var read = new SqliteConnection(readOnly.ConnectionString))
        {
            read.Open();
            using var command = read.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM ArchiveProbe";
            _ = command.ExecuteScalar();
        }

        using (var write = new SqliteConnection(writable.ConnectionString))
        {
            write.Open();
            using var command = write.CreateCommand();
            command.CommandText = "INSERT INTO ArchiveProbe DEFAULT VALUES";
            command.ExecuteNonQuery();
        }
    }
    finally
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(tempRoot, recursive: true);
    }
});

Run("reviewed map data matching, source guards and extraction regression checks", MapDataRegressionChecks.Run);
Run("SCAV exits default off and automatic raid filters do not replace user preferences", () =>
{
    var defaults = new MapTrackerSettings();
    Assert(defaults.ShowPmcExtracts && !defaults.ShowScavExtracts && defaults.ShowTransitExtracts,
        "Default to PMC and transit exits without SCAV-only markers");
    Assert(MapViewDefaults.ExtractsForRaid(RaidType.Unknown, defaults.ShowPmcExtracts, defaults.ShowScavExtracts) == (true, false),
        "Unidentified raid must not force SCAV exits on");
    Assert(MapViewDefaults.ExtractsForRaid(RaidType.PMC, false, true) == (true, false) &&
           MapViewDefaults.ExtractsForRaid(RaidType.Scav, true, false) == (false, true),
        "Keep temporary filters for identified PMC and SCAV raids");
    Assert(MapViewDefaults.ExtractsForRaid(RaidType.Unknown, false, true) == (false, true) &&
           MapViewDefaults.ExtractsForRaid(RaidType.Unknown, true, true) == (true, true),
        "Restore explicit saved filters outside raids");
});
Run("main map opens at 30 percent with fixed view unless tracking was selected", () =>
{
    var defaults = new TarkovHelper.Models.Map.MapTrackerSettings();
    Assert(defaults.LastZoomLevel == 0.30 && !defaults.AutoCenterOnPosition,
        "The main map defaults must be 30 percent and fixed view");
    Assert(!MapViewDefaults.ReadAutoCenter(null) && !MapViewDefaults.ReadAutoCenter("False") &&
           !MapViewDefaults.ReadAutoCenter("invalid") && MapViewDefaults.ReadAutoCenter("True"),
        "Restore an explicit tracking choice without using it as the default");
});
Run("updates preserve the live DB and recover only missing story chapters", StoryRecoveryRegressionChecks.Run);
Run("Wiki hideout refresh preserves identities and applies profile-specific FIR safely", HideoutWikiRegressionChecks.Run);
Run("UNTAR scopes, winter Wiki seed and temporary Christmas requirements", WinterRegressionChecks.Run);
Run("current quest titles, PvE maps and profile-specific exits", PveUpdateChecks.Run);

if (failures.Count > 0)
{
    Console.Error.WriteLine($"Regression checks failed ({failures.Count}):");
    foreach (var failure in failures)
        Console.Error.WriteLine($"- {failure}");
    return 1;
}

Console.WriteLine("All TarkovHelper regression checks passed.");
return 0;

void Run(string name, Action test)
{
    try
    {
        test();
        Console.WriteLine($"PASS: {name}");
    }
    catch (Exception ex)
    {
        failures.Add($"{name}: {ex}");
    }
}

static void Assert(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static bool TableExists(SqliteConnection connection, string tableName)
{
    using var command = connection.CreateCommand();
    command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @name";
    command.Parameters.AddWithValue("@name", tableName);
    return Convert.ToInt32(command.ExecuteScalar()) == 1;
}

static int ScalarCount(SqliteConnection connection, string sql)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    return Convert.ToInt32(command.ExecuteScalar());
}

static string QuestJson(string questId, int messageType, long timestamp)
{
    return $$"""
        {
          "type": "new_message",
          "dialogId": "test-trader",
          "message": {
            "type": {{messageType}},
            "templateId": "{{questId}}",
            "dt": {{timestamp}}
          }
        }
        """;
}
