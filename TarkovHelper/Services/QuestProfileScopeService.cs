using TarkovHelper.Models;

namespace TarkovHelper.Services;

/// <summary>Filter at display time. Never delete progress for a previous season.</summary>
public static class QuestProfileScopeService
{
    // English Wiki Season 1: KORD BREACH, revision 371859. The Wiki omits the game prefix.
    private static readonly HashSet<string> Kord = new(StringComparer.OrdinalIgnoreCase)
    {
        "Uninvited Guests - Part 1", "Unanswered Calls", "Uninvited Guests - Part 2", "Cast the Net",
        "Know Your Enemy", "Reverse Gear", "Riding the Wave", "Key to Understanding", "What's in the Bag?",
        "Forbidden Knowledge", "Sheep in Wolf's Clothing", "Final Stretch", "Consequences of Our Decisions",
        "Desperate Assault", "Stay Clear of Blast Zone", "Break the Chain", "Digital Puzzle",
        "Price for Information", "In the Name of Humanity...", "...for the Good of the Chosen", "Historical Prospects"
    };

    // 1.4.0.0.49581 client locale: these identifiers are scoped even before the Wiki has objectives.
    internal static readonly IReadOnlyDictionary<string, string> Untar = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Reshaping the Market"] = "6b082d8218435408c90b9684",
        ["Peace Begins with Me"] = "6b13e179f59dfc4a9f698e8d",
        ["Lay the Cable"] = "6b13ebdbf644adbfe16e57c1",
        ["Rerouting..."] = "6b13eec0a832ab56bd9466c3",
        ["Decapitate the Hydra"] = "6b13f16371f5d06a080fb627",
        ["Full Disclosure"] = "6b13fa6dbe7c512e8d0f3feb",
        ["Vanguard"] = "6b13fea5c23250c6adddf5af",
        ["Roll Call"] = "6b1404c38be245a9ae414428",
        ["Battlefield Grapevine - Part 1"] = "6b140655c095bb4aad12b7b5",
        ["Battlefield Grapevine - Part 2"] = "6b140655c095bb4aad12b7b6",
        ["Crisis of Confidence"] = "6b140d01ac8a73e97bf9ba80",
        ["Counterattack"] = "6b1411152261ada99d8722e1",
        ["Field Tribunal"] = "6b14136a8b46caacdb160b3b",
        ["Winter Fishing"] = "6b1414143bb0f84cec2ebe0f",
        ["Damage Control"] = "6b14193c5dbb824fdb91bc96",
        ["A Contribution to a Worthy Cause"] = "6b153bb222aeb3a13ef81303",
        ["Quiet Shift!"] = "6b153bb222aeb3a13ef81304",
        ["A Second Life"] = "6b153bb222aeb3a13ef81305",
        ["In and Out"] = "6b153bb222aeb3a13ef81306",
        ["Catch Me If You Can"] = "6b153bb222aeb3a13ef81307",
        ["A Market of Our Own"] = "6b153bb222aeb3a13ef81308",
        ["Cash in Circulation"] = "6b153bb222aeb3a13ef81309",
        ["Unjustified Risk"] = "6b153bb222aeb3a13ef8130a",
        ["Hardware Plant"] = "6b153bb222aeb3a13ef8130b",
        ["The Powers That Be"] = "6b153bb222aeb3a13ef8130c",
    };

    private static readonly HashSet<string> UntarIds = new(Untar.Values, StringComparer.OrdinalIgnoreCase);

    // Old holiday event pages still appear in Category:Quests. Only suppress Wiki-only copies.
    private static readonly HashSet<string> PastEvents = new(StringComparer.OrdinalIgnoreCase)
    {
        "Christmas Dinner", "Christmas Dinner (2024)", "A Kind Snow Maiden", "No Gifts for You",
        "Cheer Up", "Holiday Beyond the Means", "Christmas Time - Finale", "Christmas Time - Part 1",
        "Christmas Time - Part 2", "Christmas Time - Part 3", "Christmas Time - Part 4",
        "Christmas Time - Part 5", "Christmas Time - Part 6",
        "Bad Santa", "Party Preparations", "Fairy Tale Showdown", "To the Tree!", "Disrupting the Party",
        "Home Comfort", "Stop the Fight!", "Cold Start", "Come by the Fire", "Knuckle Sandwich",
        "Self-Employed", "Stay Frosty", "Skiing with Skier", "A Small Celebration", "Kolotun",
        "In and Out", "In and Out (2024)", "Illegal Logging", "Illegal Logging (2024)",
        "Cheer Up (2024)", "Holiday Beyond the Means (2024)"
    };

    private static bool HasMarker(TarkovTask task, string marker) =>
        new[] { task.Name, task.NameKo, task.NameJa, task.NormalizedName }.Any(value =>
            value?.Replace('-', ' ').Replace('_', ' ').Contains(marker, StringComparison.OrdinalIgnoreCase) == true);

    private static bool IsUntar(TarkovTask task) =>
        task.Ids?.Any(UntarIds.Contains) == true || HasMarker(task, "UNTAR Control") || task.Name == "In and Out (2026)" ||
        (Untar.ContainsKey(task.Name) && !task.Name.Equals("In and Out", StringComparison.OrdinalIgnoreCase));

    private static bool IsKord(TarkovTask task) => Kord.Contains(task.Name) || HasMarker(task, "KORD BREACH");

    public static bool IsSeasonalOnly(TarkovTask task) => IsKord(task) || IsUntar(task);

    public static bool IsVisibleForProfile(TarkovTask task, ProfileType profileType)
    {
        if (IsUntar(task)) return profileType == ProfileType.SeasonalPvp;
        if (IsKord(task)) return false;
        return task.Ids?.Any(id => id.StartsWith("fandom_", StringComparison.OrdinalIgnoreCase)) != true ||
               task.LogSyncSupported || !PastEvents.Contains(task.Name);
    }
}
