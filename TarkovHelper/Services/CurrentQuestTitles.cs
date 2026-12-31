using TarkovHelper.Models;

namespace TarkovHelper.Services;

// English Wiki Quests rev 374763; paired by PvE game ID, not by series number.
// Keep this projection out of both SQLite databases: newer Wiki objectives already
// belong to the current title, while saved progress may refer to either row.
internal static class CurrentQuestTitles
{
    internal sealed record Change(string Id, string Former, string Current, string? Korean);
    internal static readonly Change[] Changes =
    [
        new("5c0bde0986f77479cf22c2f8", "A Shooter Born in Heaven", "Shooter Born in Heaven", "천국에서 태어난 저격수"),
        new("5d25e46e86f77409453bce7c", "Ambulance", "First Aid", "응급 처치"),
        new("64f3176921045e77405d63b5", "Ambulances Again", "Paramedic", "응급구조사"),
        new("59c124d686f774189b3c843f", "BP Depot", "Oil Run", "연료 수송"),
        new("64f5e20652fc01298e2c61e3", "Beyond the Red Meat - Part 1", "Beyond the Red Meat", "고기 그 이상"),
        new("64f6aafd67e11a7c6206e0d0", "Beyond the Red Meat - Part 2", "The Secret Recipe", "비밀 레시피"),
        new("5a27bb1e86f7741f27621b7e", "Cargo X - Part 1", "Cargo X", "화물 X"),
        new("5a27bb3d86f77411ea361a21", "Cargo X - Part 2", "Tracker", "추적기"),
        new("61958c366726521dd96828ec", "Cargo X - Part 4", "Gifts from Tarkov", null),
        new("5edab736cc183c769d778bc2", "Colleagues - Part 1", "Colleagues", "동료들"),
        new("5edaba7c0c502106f869bc02", "Colleagues - Part 2", "Tarkov-Style Diplomacy", "타르코프식 외교"),
        new("5edac34d0bb72a50635c2bfa", "Colleagues - Part 3", "A Difficult Choice", "어려운 결정"),
        new("5ae4493486f7744efa289417", "Database - Part 1", "Inventory Files", "재고 목록 문서"),
        new("5ae4493d86f7744b8e15aa8f", "Database - Part 2", "A Big Loss", "큰 손실"),
        new("65733403eefc2c312a759ddb", "Developer's Secrets - Part 1", "Corporate Perks", "기업 특전"),
        new("6573382e557ff128bf3da536", "Developer's Secrets - Part 2", "The Secret to Productivity", "생산성의 비결"),
        new("6179ac7511973d018217d0b9", "Easy Job - Part 1", "Easy Job", "쉬운 일"),
        new("5ac345dc86f774288030817f", "Farming - Part 1", "Playing the Market", "시세 조작"),
        new("5ac3462b86f7741d6118b983", "Farming - Part 3", "Farming", "채굴"),
        new("5ac3464c86f7741d651d6877", "Farming - Part 4", "Semiconductor Crisis", "반도체 위기"),
        new("5a27c99a86f7747d2c6bdd8e", "Friend From the West - Part 1", "Friend From the West", "서쪽에서 온 친구"),
        new("64e7b9bffd30422ed03dad38", "Gendarmerie - District Patrol", "District Patrol", "구역 순찰"),
        new("625d700cc48e6c62a440fab5", "Getting Acquainted", "To the Light - Getting Acquainted", "빛을 향하여 - 첫 인사"),
        new("64f5aac4b63b74469b6c14c2", "Glory to CPSU - Part 2", "Glory to CPSU", "소련 공산당에 영광을"),
        new("676529af9c90953d090882e7", "Gunsmith - Old Friend's Request", "Gunsmith Master - Part 12", null),
        new("5ac23c6186f7741247042bad", "Gunsmith - Part 1", "Gunsmith - MP-133", "건스미스 - MP-133"),
        new("5ae327c886f7745c7b3f2f3f", "Gunsmith - Part 10", "Gunsmith - AK-105", "건스미스 - AK-105"),
        new("639872fc93ae507d5858c3a6", "Gunsmith - Part 11", "Gunsmith - Vector 9x19", "건스미스 - 벡터 9x19"),
        new("5b47799d86f7746c5d6a5fd8", "Gunsmith - Part 12", "Gunsmith - MPX", "건스미스 - MPX"),
        new("5ac244c486f77413e12cf945", "Gunsmith - Part 13", "Gunsmith Master - Part 2", "건스미스 마스터 - 파트 2"),
        new("639872fe8871e1272b10ccf6", "Gunsmith - Part 14", "Gunsmith Master - Part 1", "건스미스 마스터 - 파트 1"),
        new("5ae3280386f7742a41359364", "Gunsmith - Part 15", "Gunsmith - AS VAL", "건스미스 - AS VAL"),
        new("5ac242ab86f77412464f68b4", "Gunsmith - Part 16", "Gunsmith Master - Part 3", "건스미스 마스터 - 파트 3"),
        new("5b47749f86f7746c5d6a5fd4", "Gunsmith - Part 17", "Gunsmith Master - Part 4", "건스미스 마스터 - 파트 4"),
        new("5b477b6f86f7747290681823", "Gunsmith - Part 18", "Gunsmith Master - Part 5", "건스미스 마스터 - 파트 5"),
        new("639873003693c63d86328f25", "Gunsmith - Part 19", "Gunsmith Master - Part 6", null),
        new("5ac2426c86f774138762edfe", "Gunsmith - Part 2", "Gunsmith - AKS-74U", "건스미스 - AKS-74U"),
        new("5b477f7686f7744d1b23c4d2", "Gunsmith - Part 20", "Gunsmith Master - Part 7", "건스미스 마스터 - 파트 7"),
        new("63987301e11ec11ff5504036", "Gunsmith - Part 21", "Gunsmith Master - Part 8", null),
        new("5b47825886f77468074618d3", "Gunsmith - Part 22", "Gunsmith Master - Part 9", "건스미스 마스터 - 파트 9"),
        new("64f83bb69878a0569d6ecfbe", "Gunsmith - Part 23", "Gunsmith Master - Part 10", null),
        new("64f83bcdde58fc437700d8fa", "Gunsmith - Part 24", "Gunsmith Master - Part 11", null),
        new("64f83bd983cfca080a362c82", "Gunsmith - Part 25", "Gunsmith Master - Part 13", null),
        new("5ac2428686f77412450b42bf", "Gunsmith - Part 3", "Gunsmith - HK MP5", "건스미스 - HK MP5"),
        new("639872f9decada40426d3447", "Gunsmith - Part 4", "Gunsmith - OP-SKS", "건스미스 - OP-SKS"),
        new("5ae3267986f7742a413592fe", "Gunsmith - Part 5", "Gunsmith - Model 870", "건스미스 - 모델 870"),
        new("5ae3270f86f77445ba41d4dd", "Gunsmith - Part 6", "Gunsmith - AKM", "건스미스 - AKM"),
        new("5ac244eb86f7741356335af1", "Gunsmith - Part 7", "Gunsmith - M4A1", "건스미스 - M4A1"),
        new("5ae3277186f7745973054106", "Gunsmith - Part 8", "Gunsmith - AKS-74N", "건스미스 - AKS-74N"),
        new("639872fa9b4fb827b200d8e5", "Gunsmith - Part 9", "Gunsmith - P226R", "건스미스 - P226R"),
        new("6740a2c17e3818d5bb0648b6", "Half Empty", "Half-Empty", "반쪽짜리 상자"),
        new("639135c3744e452011470807", "House Arrest - Part 1", "House Arrest", "가택 연금"),
        new("600302d73b897b11364cd161", "Hunter", "All This Filth...", "이 역겨운 놈들을..."),
        new("608974af4b05530f55550c21", "Inventory Check", "Reserve Expert", "리저브 전문가"),
        new("5c0d0f1886f77457b8210226", "Lend-Lease - Part 2", "From Hand to Hand", "손에서 손으로"),
        new("5b47891f86f7744d1b23c571", "Living High is Not a Crime - Part 1", "Living High is Not a Crime", "잘 사는 건 죄가 아니야"),
        new("5c1141f386f77430ff393792", "Living High is Not a Crime - Part 2", "Antique Enthusiast", "골동품 매니아"),
        new("66aa58245ab22944110db6e9", "New Day, New Paths", "New Paths", null),
        new("59ca1a6286f774509a270942", "No Offence", "Ironclad Proof", "확실한 증거"),
        new("59689fbd86f7740d137ebfc4", "Operation Aquarius - Part 1", "Operation Aquarius", "물병자리 작전"),
        new("5968eb3186f7741dde183a4d", "Operation Aquarius - Part 2", "Blood in the Water", "피비린내 나는 물"),
        new("5969f90786f77420d2328015", "Painkiller", "Charity", "자선"),
        new("64f731ab83cfca080a361e42", "Pets Won't Need It - Part 1", "Pets Won't Need It", "동물들에겐 필요 없는 것"),
        new("5ae449c386f7744bde357697", "Sales Night", "Pathfinder", "길잡이"),
        new("59689ee586f7740d1570bbd5", "Sanitary Standards - Part 1", "Sanitary Standards", "위생 표준"),
        new("5ae4495c86f7744e87761355", "Sew it Good - Part 2", "Sew it Good - Part 3", "솜씨 좋은 바느질 - 파트 3"),
        new("5ae4496986f774459e77beb6", "Sew it Good - Part 3", "Sew it Good - Part 4", "솜씨 좋은 바느질 - 파트 4"),
        new("5ae4497b86f7744cf402ed00", "Sew it Good - Part 4", "Sew it Good - Part 2", "솜씨 좋은 바느질 - 파트 2"),
        new("5ac3467986f7741d6224abc2", "Signal - Part 1", "Ill-Wisher", "악의를 품은 자"),
        new("5ac346a886f7744e1b083d67", "Signal - Part 2", "Rat Hunting", "쥐 잡기"),
        new("5a03153686f77442d90e2171", "Spa Tour - Part 1", "One-Way Ticket", "편도행 티켓"),
        new("5a0327ba86f77456b9154236", "Spa Tour - Part 3", "Fuel Shortage", "연료 부족"),
        new("5a03296886f774569778596a", "Spa Tour - Part 4", "I Need More Power", null),
        new("5a0449d586f77474e66227b7", "Spa Tour - Part 5", "Master Key", "마스터키"),
        new("5a27bafb86f7741c73584017", "Spa Tour - Part 7", "Chemical Experiments", null),
        new("5c0bd94186f7747a727f09b2", "Test Drive - Part 1", "The Tarkov Import", "타르코프 수입품"),
        new("63a5cf262964a7488f5243ce", "Test Drive - Part 2", "Power of Persuasion", "설득의 힘"),
        new("64f5deac39e45b527a7c4232", "Test Drive - Part 3", "Job for a Patriot", "애국자를 위한 일거리"),
        new("6574e0dedc0d635f633a5805", "Test Drive - Part 4", "Getting Some Air", "환기하기"),
        new("669fa3a40c828825de06d6a1", "Test Drive - Part 5", "Easy-Breezy", "순풍만범"),
        new("675c1ff1a757ddd00404f0aa", "Test Drive - Part 6", "Unique Experience", "독특한 경험"),
        new("5ae448f286f77448d73c0131", "The Blood of War - Part 1", "Fuel Crisis", "연료 위기"),
        new("5c10f94386f774227172c572", "The Blood of War - Part 3", "Small Things, Big Help", "소소하지만 큰 도움"),
        new("5ede55112c95834b583f052a", "The Bunker - Part 1", "The Bunker", "벙커"),
        new("5a27b9de86f77464e5044585", "The Cult - Part 1", "The Cult", "광신도"),
        new("5a27ba1c86f77461ea5a3c56", "The Cult - Part 2", "Weapons Circulation", null),
        new("5d25e44f86f77443e625e385", "The Huntsman Path - Eraser - Part 1", "The Huntsman Path - Eraser", "사냥꾼의 길 - 지우개"),
        new("5d25e45e86f77408251c4bfa", "The Huntsman Path - Eraser - Part 2", "The Huntsman Path - Liberation", "사냥꾼의 길 - 해방"),
        new("5d25e44386f77409453bce7b", "The Huntsman Path - Evil Watchman", "The Huntsman Path - Angry Watchman", "사냥꾼의 길 - 사악한 경비원"),
        new("59c50a9e86f7745fef66f4ff", "The Punisher - Part 1", "The Punisher - Part 2", "퍼니셔 - 파트 2"),
        new("59c50c8886f7745fed3193bf", "The Punisher - Part 2", "The Punisher - Part 3", "퍼니셔 - 파트 3"),
        new("59c512ad86f7741f0d09de9b", "The Punisher - Part 3", "The Punisher - Part 1", "퍼니셔 - 파트 1"),
        new("5bc4836986f7740c0152911c", "The Tarkov Shooter - Part 6", "The Tarkov Shooter - Part 5", "타르코프의 명사수 - 파트 5"),
        new("5bc4856986f77454c317bea7", "The Tarkov Shooter - Part 7", "The Tarkov Shooter - Part 6", "타르코프의 명사수 - 파트 6"),
        new("5bc4893c86f774626f5ebf3e", "The Tarkov Shooter - Part 8", "The Tarkov Shooter - Part 7", "타르코프의 명사수 - 파트 7"),
        new("59c9392986f7742f6923add2", "Trust Regain", "Aid Stations", "구호소"),
        new("5b478eca86f7744642012254", "Vitamins - Part 1", "Vitamins", "비타민"),
        new("5b478ff486f7744d184ecbbf", "Vitamins - Part 2", "Supplements", "영양제"),
    ];

    internal static bool MatchesFormerTitle(TarkovTask quest, string search) =>
        Changes.Any(c => c.Current == quest.Name && c.Former.Contains(search, StringComparison.OrdinalIgnoreCase)
            && !Changes.Any(other => other.Current == c.Former));

    internal static void Apply(List<TarkovTask> quests)
    {
        var byTitle = quests.ToLookup(q => q.Name, StringComparer.OrdinalIgnoreCase);
        var byId = quests.SelectMany(q => (q.Ids ?? []).Select(id => (id, q)))
            .ToLookup(pair => pair.id, pair => pair.q, StringComparer.OrdinalIgnoreCase);
        void BindWiki(string name, string id, string trader, string? previous = null)
        {
            var current = byTitle[name].Where(q => q.Trader == trader).ToArray();
            if (current.Length != 1 || byId[id].Any() || current[0].LogSyncSupported) return;
            var target = current[0];
            target.Ids!.Add(id);
            target.LogSyncSupported = true;
            if (previous == null) return;
            foreach (var old in byTitle[previous].Where(q => q.Trader == trader && !q.LogSyncSupported))
            {
                target.Ids.AddRange(old.Ids!);
                quests.Remove(old);
            }
        }
        BindWiki("In and Out (2026)", "6b153bb222aeb3a13ef81306", "Peacekeeper", "In and Out (UNTAR Control)");
        BindWiki("Cheer Up (2026)", "6b23954a94fc85aa490af7d4", "Prapor");
        BindWiki("Holiday Beyond the Means (2026)", "6b2396a07833ef20140f9f64", "Skier");
        BindWiki("Illegal Logging (2026)", "6b239795eceaeca68203fa4d", "Jaeger");
        BindWiki("The Guiding Hand - Price of Scientific Discovery", "6afff81825e7cd0e1237ec23", "Prapor");
        BindWiki("Suspicious Med History", "6afff81825e7cd0e1237ec7d", "Therapist");
        BindWiki("Risk Management", "6afff81825e7cd0e1237eca6", "Peacekeeper");
        BindWiki("Strategic Reserve - Reconnaissance", "6afff81825e7cd0e1237ed09", "Prapor");
        var numbered = Changes.Where(c => c.Former.StartsWith("The Punisher - Part ") ||
                                           c.Former.StartsWith("The Tarkov Shooter - Part ") ||
                                           c.Former.StartsWith("Sew it Good - Part "))
                              .GroupBy(c => c.Former.Split(" - ")[0]);
        foreach (var group in numbered)
        {
            // Rebind a complete set together. Never resolve a partial permutation by title alone.
            if (group.Any(c => byTitle[c.Current].Count() != 1 || byId[c.Id].Count() != 1 ||
                (byId[c.Id].First().Name != c.Former && byId[c.Id].First().Name != c.Current))) continue;
            if (group.Any(c => byId[c.Id].First().Ids![0] == c.Id)) continue;
            foreach (var change in group)
                byId[change.Id].First().Ids!.Remove(change.Id);
            foreach (var change in group)
            {
                var current = byTitle[change.Current].First();
                current.Ids!.Add(change.Id);
                current.NameKo = change.Korean;
                current.LogSyncSupported = true;
            }
            if (group.Key == "The Tarkov Shooter")
            {
                // The former night kill task and sniper task share a localized title.
                // Only the latter matches the active Wiki Part 5 objective.
                var five = byTitle["The Tarkov Shooter - Part 5"].First();
                five.Ids!.Remove("5bc4826c86f774106d22d88b");
                foreach (var old in byTitle["The Tarkov Shooter - Part 8"])
                    if (old == byId["5bc4893c86f774626f5ebf3e"].First()) quests.Remove(old);
            }
        }

        foreach (var change in Changes.Except(numbered.SelectMany(g => g)))
        {
            if (byId[change.Id].Count() != 1) continue;
            var source = byId[change.Id].First();
            var matches = byTitle[change.Current].ToList();
            if (source.Name == change.Current) { source.NameKo = change.Korean; continue; }
            if (source.Name != change.Former || matches.Count > 1) continue;
            if (matches.Count == 0)
            {
                source.Name = change.Current;
                source.NameKo = change.Korean;
                source.WikiPageLink = "https://escapefromtarkov.fandom.com/wiki/" +
                    Uri.EscapeDataString(change.Current.Replace(' ', '_'));
                continue;
            }

            var target = matches[0];
            if (target.LogSyncSupported || target.Ids?.FirstOrDefault()?.StartsWith("fandom_") != true ||
                (target.Trader != source.Trader && change.Current != "From Hand to Hand")) continue;
            target.Ids.AddRange(source.Ids!);
            target.NameKo = change.Korean;
            target.LogSyncSupported = true;
            quests.Remove(source);
        }
    }
}
