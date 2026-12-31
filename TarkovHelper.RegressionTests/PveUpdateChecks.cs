using System.Xml.Linq;
using TarkovHelper.Models;
using TarkovHelper.Models.Map;
using TarkovHelper.Services;
using TarkovHelper.Services.Map;

internal static class PveUpdateChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }

    public static void CheckDatabase(string path)
    {
        var db = new QuestDbService(path);
        Check(db.LoadQuestsAsync().GetAwaiter().GetResult(), "Cannot load DB");
        var changes = CurrentQuestTitles.Changes;
        foreach (var c in changes)
        {
            var quest = db.GetQuestById(c.Id);
            Check(quest?.Name == c.Current, $"Game ID {c.Id} mapped to {quest?.Name}, expected {c.Current}");
            Check(db.AllQuests.Count(q => q.Name == c.Current) == 1, $"Duplicate: {c.Current}");
            Check(quest!.Objectives?.Count > 0, $"No goals: {c.Current}");
            Check(quest.TaskRequirements?.Any(r => quest.Ids!.Contains(r.TaskId)) != true, $"Self dependency: {c.Current}");
        }
        var active = db.VisibleQuests(ProfileType.Pve).ToList();
        Check(!active.Any(t => t.Name.StartsWith("In and Out") || t.Name == "Illegal Logging"), "Event leaked");
        Console.WriteLine($"Checked {changes.Length} title/ID pairs, {active.Count} visible PvE quests.");
    }

    public static void Run()
    {
        var old = new TarkovTask { Name = "Ambulance", Trader = "Jaeger", Ids = ["old", "5d25e46e86f77409453bce7c"] };
        var current = new TarkovTask { Name = "First Aid", Trader = "Jaeger", Ids = ["fandom_a"], LogSyncSupported = false };
        var quests = new List<TarkovTask> { old, current };
        CurrentQuestTitles.Apply(quests);
        CurrentQuestTitles.Apply(quests);
        Check(quests.Single() == current && current.LogSyncSupported && current.NameKo == "응급 처치" &&
            current.Ids!.SequenceEqual(new[] { "fandom_a", "old", "5d25e46e86f77409453bce7c" }) &&
            CurrentQuestTitles.MatchesFormerTitle(current, "ambulance"), "Lost progress or quest alias");
        var progress = QuestProgressService.ProjectProgress(
            [("fandom_a", "first-aid", QuestStatus.Active), ("old", "ambulance", QuestStatus.Done)],
            current.Ids!.ToDictionary(id => id, _ => current));
        Check(progress["fandom_a"] == QuestStatus.Done, "Stale alias superseded later completion");
        var rotation = CurrentQuestTitles.Changes.Where(c => c.Former.StartsWith("The Punisher -")).ToList();
        var tasks = rotation.Select(c => new TarkovTask { Name = c.Former, Ids = [c.Former, c.Id] }).ToList();
        CurrentQuestTitles.Apply(tasks);
        CurrentQuestTitles.Apply(tasks);
        foreach (var change in rotation)
            Check(tasks.Single(t => t.Ids!.Contains(change.Id)).Name == change.Current, "Part number collision");

        var maps = MapConfigList.WithAdditionalMaps([]);
        MapConfigList.WithAdditionalMaps(maps);
        Check(maps.Count == 2, "Missing or duplicate maps");
        var transform = new MapCoordinateTransformer(maps);
        Check(transform.ResolveMapKey("End_of_line") == "EndOfTheLine" &&
            transform.ResolveMapKey("icebreaker") == "Icebreaker", "Log name not resolved");
        foreach (var m in maps)
        {
            var svg = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Assets", "DB", "Maps", m.SvgFileName!));
            Check((int?)svg.Root!.Attribute("width") == m.ImageWidth && (int?)svg.Root.Attribute("height") == m.ImageHeight,
                "SVG size mismatch");
            var markers = PveMapUpdate.ForMap(m.Key, [], ProfileType.Pve).ToList();
            Check(markers.Count == (m.Key == "Icebreaker" ? 1 : 3), "Incomplete exits");
            foreach (var point in markers)
            {
                var (x, y) = m.GameToScreenForPlayer(point.X, point.Z);
                var (wx, wz) = m.ScreenToGameForPlayer(x, y);
                Check(x > 0 && y > 0 && x < m.ImageWidth && y < m.ImageHeight &&
                    Math.Abs(wx - point.X) < 0.01 && Math.Abs(wz - point.Z) < 0.01, "Invalid projection");
            }
        }
        var before = new MapMarker { Name = "Crossroads", Type = MarkerType.SharedExtraction, MapKey = "Customs" };
        var updated = PveMapUpdate.ForMap("Customs", [before], ProfileType.Pve).ToList();
        Check(updated.Single(p => p.Name.Contains("Crossroads")).Name.Contains("UN Checkpoint") &&
            PveMapUpdate.ForMap("Customs", [before], ProfileType.SeasonalPvp).Single() == before, "Profile leak");
        Check(PveMapUpdate.ForMap("Woods", [], ProfileType.Pve)
            .Count(p => p.Name.StartsWith("Transit to End of the Line")) == 2, "Missing mountain transit");
        var all = PveMapUpdate.All([], ProfileType.Pve).ToList();
        Check(all.DistinctBy(p => p.Id).Count() == all.Count, "Duplicate marker identifiers");
    }
}
