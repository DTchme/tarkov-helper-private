using Microsoft.Data.Sqlite;

namespace TarkovHelper.Services;

public sealed partial class WikiQuestRefreshService
{
    // Reviewed English Wiki revisions, not a replacement for live Wiki revisions.
    private sealed record WinterGoal(string Text, string Type, string? Map = null, int? Count = null, string? Item = null);
    private sealed record WinterQuest(string Name, string GameId, long Revision, string Trader,
        string Maps, string? Previous, WinterGoal[] Goals, string? Requirement = null);

    private const string Guiding = "The Guiding Hand - ";
    internal const string Dinner = "Christmas Dinner (2026)";
    private static readonly WinterQuest[] WinterQuests =
    [
        new(Dinner, "6b23950e626dbe7e720e00a7", 372160, "Prapor", "", null,
            [new("레이드에서 획득한 Salty Dog 소고기 소시지 5개 전달", "HandOver", Count: 5, Item: "Salty Dog beef sausage"),
             new("레이드에서 획득한 완두콩 통조림 5개 전달", "HandOver", Count: 5, Item: "Can of green peas"),
             new("레이드에서 획득한 DevilDog 마요네즈 5개 전달", "HandOver", Count: 5, Item: "Jar of DevilDog mayo"),
             new("레이드에서 획득한 Tarkovskaya 보드카 1병 전달", "HandOver", Count: 1, Item: "Bottle of Tarkovskaya vodka"),
             new("레이드에서 획득한 Dan Jackiel 위스키 1병 전달", "HandOver", Count: 1, Item: "Bottle of Dan Jackiel whiskey"),
             new("레이드에서 획득한 피클 병 3개 전달", "HandOver", Count: 3, Item: "Jar of pickles")]),
        // Locale + trader confirmed by game logs, no verified Wiki objectives yet.
        new("No One Walks Away from This Business", "6afff81825e7cd0e1237ed7f", 0, "Ragman", "", null, [],
            "게임 로그에서 확인된 퀘스트입니다. 목표와 선행 조건은 영어 위키 갱신 대기 중입니다."),
        new("Peace Begins with Me", QuestProfileScopeService.Untar["Peace Begins with Me"], 372117, "Peacekeeper",
            "Customs, Ground Zero, Interchange, Lighthouse, Shoreline, Streets of Tarkov, Woods", null,
            [new("그라운드 제로, 인터체인지, 타르코프 시내, 세관, 삼림, 해안선 또는 등대에서 스캐브 5명 처치", "Kill", Count: 5),
             new("UNTAR 장교를 공격하지 않기", "Custom")]),
        new("Lay the Cable", QuestProfileScopeService.Untar["Lay the Cable"], 372119, "Peacekeeper",
            "Customs, Interchange", "Peace Begins with Me",
            [new("인터체인지의 세관 환승 지점 우랄 트럭 옆 탁자에 전자 부품 또는 전원 부품 1개 숨기기", "Stash", "Interchange"),
             new("인터체인지 ULTRA 쇼핑몰 남쪽 UNTAR 캠프 보관소에 전자 부품 또는 전원 부품 1개 숨기기", "Stash", "Interchange"),
             new("세관 UN 검문소 탈출구에 전자 부품 또는 전원 부품 1개 숨기기", "Stash", "Customs"),
             new("세관 신 주유소 위쪽 UNTAR 관측소의 판잣집에 전자 부품 또는 전원 부품 1개 숨기기", "Stash", "Customs"),
             new("UNTAR 장교를 공격하지 않기", "Custom")]),
        new("Rerouting...", QuestProfileScopeService.Untar["Rerouting..."], 372595, "Peacekeeper", "Woods", "Lay the Cable",
            [new("삼림에서 UNTAR 기동 부대의 정보 보고서 획득", "Collect"),
             new("정보 보고서 전달", "HandOver"), new("삼림에서 대상 10명 처치", "Kill", Count: 10),
             new("UNTAR 장교를 공격하지 않기", "Custom")]),
        new(Guiding + "Failed Retreat", "6afff81825e7cd0e1237ebb5", 372014, "Jaeger", "Reserve", null,
            [new("리저브에서 삼림 환승 지점 조사", "Visit"), new("리저브에서 첫 번째 경비대 막사 조사", "Visit"),
             new("리저브에서 두 번째 경비대 막사 조사", "Visit")],
            "예거 우호도 2단계 및 Tour 스토리에서 인터폰으로 항구 수비대와 교신 필요"),
        new(Guiding + "Trails", "6afff81825e7cd0e1237ebbb", 372029, "Jaeger", "Lighthouse, Woods, Customs", Guiding + "Failed Retreat",
            [new("등대와 해안선 사이 환승 구역에서 Povodyr의 흔적 찾기", "Collect", "Lighthouse"),
             new("등대와 삼림 사이 환승 구역에서 Povodyr의 흔적 찾기", "Collect", "Woods"),
             new("세관과 리저브 사이 환승 구역에서 Povodyr의 흔적 찾기", "Collect", "Customs")]),
        new(Guiding + "In Beast's Skin", "6b15df609298d1d930024d69", 372275, "Jaeger", "", Guiding + "Trails",
            [new("Povodyr의 시험 3개 모두 완료", "Custom", Count: 3)]),
        new(Guiding + "The Mark", "6afff81825e7cd0e1237ebd3", 372349, "Jaeger", "Lighthouse, Reserve, Shoreline", Guiding + "Trails",
            [new("등대 Mountain Pass 탈출구 모래주머니에 Killer's knife 숨기기", "Stash", "Lighthouse", 1, "Killer's knife"),
             new("리저브 Cliff Descent 탈출구 옆 빨간 모래통에 Killer's knife 숨기기", "Stash", "Reserve", 1, "Killer's knife"),
             new("해안선 Climber's Trail 탈출구 옆 가문비나무에 Killer's knife 숨기기", "Stash", "Shoreline", 1, "Killer's knife")]),
        new(Guiding + "Blind Ones", "6afff81825e7cd0e1237ebe3", 372350, "Jaeger", "Woods, Lighthouse, Reserve", Guiding + "Trails",
            [new("삼림, 등대 또는 리저브에서 사망하지 않고 PMC 2명 처치", "Kill", Count: 2)]),
        new(Guiding + "Master of The Dark", "6afff81825e7cd0e1237ebe4", 372354, "Jaeger", "Woods, Interchange, Lighthouse, Customs", Guiding + "Trails",
            [new("22:00~06:00에 삼림에서 대상 3명 처치", "Kill", "Woods", 3),
             new("22:00~06:00에 인터체인지에서 대상 3명 처치", "Kill", "Interchange", 3),
             new("22:00~06:00에 등대에서 대상 3명 처치", "Kill", "Lighthouse", 3),
             new("22:00~06:00에 세관에서 대상 3명 처치", "Kill", "Customs", 3)]),
        new(Guiding + "Invitation", "6afff81825e7cd0e1237ec0b", 372463, "Jaeger", "Woods, End of the Line", Guiding + "In Beast's Skin",
            [new("삼림에서 End of the Line으로 환승", "Survive", "Woods"),
             new("표식을 따라 보리스 찾기", "Visit", "End of the Line"),
             new("보리스의 마지막 녹음 획득", "Collect", "End of the Line"),
             new("산 아래 시설에 대한 Rostekhnadzor 보고서 획득", "Collect", "End of the Line"),
             new("보고서 전달", "HandOver"), new("시설 관련 TerraGroup 내부 자료 획득", "Collect", "End of the Line"),
             new("내부 자료 전달", "HandOver")]),
        new("Junction Station", "6afff81825e7cd0e1237ecc8", 372500, "Ragman", "End of the Line", Guiding + "Invitation",
            [new("시설 지하 기관차에서 NODE-3 물류 허브 송장 획득", "Collect"), new("송장 전달", "HandOver")])
    ];

    private static WikiQuestRow ReviewedRow(WinterQuest quest) =>
        new(quest.Name, quest.Trader, quest.Maps, FandomPageBase + BuildWikiSlug(quest.Name),
            quest.Goals.Select(goal => goal.Text).ToList(),
            Previous: quest.Previous == null ? [] : [quest.Previous],
            IsIndividualPage: true, HasPreviousField: true, RevisionId: quest.Revision,
            RawObjectives: quest.Goals.Select(goal => goal.Item == null ? goal.Text :
                goal.Type == "Stash" ? $"Stash {goal.Count} {goal.Item}" : $"Hand over {goal.Count} found in raid {goal.Item}").ToList(),
            UnverifiedRequirements: quest.Requirement == null ? [] : [quest.Requirement],
            ReviewedGoals: quest.Goals);

    internal static async Task<int> ApplyWinterAsync(string path)
    {
        await using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = SqliteOpenMode.ReadWrite, ForeignKeys = true
        }.ToString());
        await db.OpenAsync();
        await using var tx = db.BeginTransaction();
        var added = await ApplyWinterAsync(db, tx, default);
        await tx.CommitAsync();
        return added;
    }

    private static async Task EnsureWinterItemsAsync(SqliteConnection db, SqliteTransaction tx, string now, CancellationToken token)
    {
        foreach (var (id, name, ko, category) in new[]
        {
            ("67586af7036d7f3da60c3612", "Jar of pickles", "피클 병", "Food"),
            ("6afee583485e0a6ca804e6bc", "Killer's knife", "Killer's knife", "Melee weapons"),
            ("6b1fb529d53f2e7531055d06", "5.7x28mm SS201", "5.7x28mm SS201", "Rounds")
        })
        {
            await using var insert = new SqliteCommand(@"
                INSERT INTO Items (Id, BsgId, Name, NameEN, NameKO, WikiPageLink, IconUrl, Category, UpdatedAt)
                SELECT @id,@id,@name,@name,@ko,@wiki,@icon,@category,@at
                WHERE NOT EXISTS (SELECT 1 FROM Items WHERE Id=@id OR BsgId=@id OR NameEN=@name COLLATE NOCASE OR Name=@name COLLATE NOCASE)", db, tx);
            insert.Parameters.AddWithValue("@id", id);
            insert.Parameters.AddWithValue("@name", name);
            insert.Parameters.AddWithValue("@ko", ko);
            insert.Parameters.AddWithValue("@wiki", FandomPageBase + BuildWikiSlug(name));
            insert.Parameters.AddWithValue("@icon", $"https://assets.tarkov.dev/{id}-icon.webp");
            insert.Parameters.AddWithValue("@category", category);
            insert.Parameters.AddWithValue("@at", now);
            await insert.ExecuteNonQueryAsync(token);
        }
    }

    // Missing-only seed. Keep the original internal key, objectives and any newer live data.
    internal static async Task<int> ApplyWinterAsync(SqliteConnection db, SqliteTransaction tx, CancellationToken token)
    {
        await EnsureWikiMetadataTablesAsync(db, tx, token);
        var now = DateTime.UtcNow.ToString("o");
        await EnsureWinterItemsAsync(db, tx, now, token);
        IReadOnlyList<WikiItemCatalogEntry>? catalog = null;
        var existing = new Dictionary<string, ExistingQuest>();
        var added = 0;
        foreach (var quest in WinterQuests)
        {
            var row = ReviewedRow(quest);
            var matches = new List<(string Id, string? GameId)>();
            await using (var select = new SqliteCommand(@"
                SELECT Id, BsgId FROM Quests WHERE Id=@game OR BsgId=@game OR
                  (Trader=@trader COLLATE NOCASE AND (
                   NameEN=@name COLLATE NOCASE OR Name=@name COLLATE NOCASE OR
                   NameEN=@prefixed COLLATE NOCASE OR Name=@prefixed COLLATE NOCASE))", db, tx))
            {
                select.Parameters.AddWithValue("@name", quest.Name);
                select.Parameters.AddWithValue("@game", quest.GameId);
                select.Parameters.AddWithValue("@trader", quest.Trader);
                select.Parameters.AddWithValue("@prefixed", "[UNTAR Control] " + quest.Name);
                await using var reader = await select.ExecuteReaderAsync(token);
                while (await reader.ReadAsync(token))
                    matches.Add((reader.GetString(0), DbString(reader, 1)));
            }
            if (matches.Count > 1 || matches.Count == 1 && !string.IsNullOrEmpty(matches[0].GameId) &&
                matches[0].GameId != quest.GameId)
            {
                _log.Warning($"Conflicting game identity, keeping existing data: {quest.Name}");
                continue;
            }

            var id = matches.Count == 1 ? matches[0].Id : "fandom_" + StableHash(quest.Trader + "|" + quest.Name);
            existing[NormalizeQuestName(quest.Name)] = new ExistingQuest(id, quest.Name, quest.GameId, true);
            if (matches.Count == 1)
            {
                if (string.IsNullOrEmpty(matches[0].GameId) && id.StartsWith("fandom_", StringComparison.Ordinal))
                {
                    await using var identify = new SqliteCommand(@"
                        UPDATE Quests SET BsgId=@game, Location=CASE WHEN COALESCE(Location,'')='' THEN @maps ELSE Location END
                        WHERE Id=@id AND COALESCE(BsgId,'')=''", db, tx);
                    identify.Parameters.AddWithValue("@game", quest.GameId);
                    identify.Parameters.AddWithValue("@maps", quest.Maps);
                    identify.Parameters.AddWithValue("@id", id);
                    await identify.ExecuteNonQueryAsync(token);
                    // Earlier Wiki imports could contain the objectives but no ingredients:
                    // the legacy item catalog lacked both the pickle jar and Killer's knife.
                    if (quest.Goals.Any(goal => goal.Item != null))
                    {
                        await using var missing = new SqliteCommand(@"
                            SELECT count(*) FROM QuestObjectives WHERE QuestId=@id AND
                            json_extract(CASE WHEN json_valid(Conditions) THEN Conditions END,'$.revision')=@revision
                            AND NOT EXISTS (SELECT 1 FROM QuestRequiredItems WHERE QuestId=@id)", db, tx);
                        missing.Parameters.AddWithValue("@id", id);
                        missing.Parameters.AddWithValue("@revision", quest.Revision);
                        if (Convert.ToInt32(await missing.ExecuteScalarAsync(token)) == quest.Goals.Length)
                        {
                            catalog ??= await LoadItemCatalogAsync(db, tx, token);
                            await ReplaceRequiredItemsFromWikiAsync(db, tx, id, row, catalog, now, token);
                        }
                    }
                }
                continue;
            }

            await using var insert = new SqliteCommand(@"
                INSERT INTO Quests (Id, BsgId, Name, NameEN, WikiPageLink, Trader, Location, UpdatedAt)
                VALUES (@id,@game,@name,@name,@wiki,@trader,@maps,@at)", db, tx);
            insert.Parameters.AddWithValue("@id", id);
            insert.Parameters.AddWithValue("@game", quest.GameId);
            insert.Parameters.AddWithValue("@name", quest.Name);
            insert.Parameters.AddWithValue("@wiki", row.WikiLink);
            insert.Parameters.AddWithValue("@trader", quest.Trader);
            insert.Parameters.AddWithValue("@maps", quest.Maps);
            insert.Parameters.AddWithValue("@at", now);
            await insert.ExecuteNonQueryAsync(token);
            await UpsertWikiQuestMetadataAsync(db, tx, id, row.UnverifiedRequirementTexts, now, token);
            await ReplaceObjectivesFromWikiAsync(db, tx, id, row, now, token);
            await ReplacePrerequisitesFromWikiAsync(db, tx, id, row, existing, now, token);
            if (quest.Goals.Any(goal => goal.Item != null))
            {
                catalog ??= await LoadItemCatalogAsync(db, tx, token);
                await ReplaceRequiredItemsFromWikiAsync(db, tx, id, row, catalog, now, token);
            }
            added++;
        }
        return added;
    }
}
