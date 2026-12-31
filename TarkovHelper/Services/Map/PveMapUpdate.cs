using TarkovHelper.Models;
using static TarkovHelper.Models.MarkerType;

namespace TarkovHelper.Services.Map;

// Reviewed English Wiki extractions/transits + PvE trigger centres (X, height, Z).
// Replace only named entries in memory: the DB and personal pins stay intact.
internal static class PveMapUpdate
{
    private const string Coop = "PMC와 스캐브가 함께 탈출";
    private const string Flare = "신호 구역 안에서 녹색 신호탄을 하늘로 발사";
    private const string Bunker = "레이드 시작 1분 후 · The Guiding Hand - In Beast's Skin으로 해금";
    private const string Ship = "Boreas로 해금 · 시작 1분 후 · 인당 Sudak-Tudak 선박 수리 키트 1개 · 최대 3명";
    private sealed record Point(string Name, MarkerType Type, double X, double Y, double Z,
        string Info, string? Old = null, bool Review = false, string Floor = "main");

    private static readonly Dictionary<string, (string Page, long Revision, Point[] Points)> Maps =
        new(StringComparer.OrdinalIgnoreCase)
    {
        ["EndOfTheLine"] = ("End_of_the_Line", 374934,
        [
            new("Flooded Basement", PmcExtraction, -124.57, -30.7, 54.69,
                "기차역 관제실에서 배수 후 배낭을 벗으세요. 트럭 물류 구역 옆 터널 계단 아래.", Floor: "하층"),
            new("Povodyr's Path", PmcExtraction, 7.13, 26.49, 18.31,
                "Povodyr's map 필요 · 중앙 계단 꼭대기 사다리", Floor: "최상층"),
            new("Transit to Woods", Transit, 9.92, 26.44, 38.27, "시설 최상층 · 시작 1분 후", Floor: "최상층")
        ]),
        ["Icebreaker"] = ("Icebreaker", 372700,
        [
            new("Helicopter", PmcExtraction, 0.28, 22.56, -66.03,
                Flare + " · 1인당 2,400유로 · 헬기 도착까지 대기", Floor: "선미 헬기장")
        ]),
        ["Woods"] = ("Woods", 374834,
        [
            new("Transit to End of the Line · 벙커", Transit, -268.23, 7.99, -411.44, Bunker + " · 산속 벙커"),
            new("Transit to End of the Line · 산", Transit, -156.91, 52.81, -271.65, Bunker + " · 산 위"),
            new("Transit to Reserve", Transit, 254.29, -8.71, 362.62, "시작 1분 후"),
            new("Transit to Lighthouse", Transit, 496.04, -16.73, 348.29, "시작 1분 후"),
            new("Friendship Bridge (Co-Op)", SharedExtraction, 93.17, 16.57, -843.98, Coop),
            new("RUAF Roadblock", ScavExtraction, -142.25, 0.97, 422.4, "PMC용 RUAF Gate와 구분"),
            new("UN Roadblock North", PmcExtraction, -557.32, 9.32, -67.05, "게이트 너머 저격수 주의", "Northern UN Roadblock"),
            new("UN Roadblock South", SharedExtraction, -536.12, 1.68, 286.77, "컨테이너 너머 저격수 주의", "UN Roadblock"),
            new("Power Line Passage (Flare)", PmcExtraction, 573.99, -1.75, -85.26, Flare, "Power Line Passage"),
            new("Outskirts", SharedExtraction, 349.04, -9.15, 358.58, ""),
            new("Scav Bunker", ScavExtraction, 220.43, 20.54, -705.8, ""),
            new("Railway Bridge to Tarkov", SharedExtraction, -730.43, 8.7, 129.32, "비밀 탈출구 · 레이드 내 조건 확인", "Railway Bridge to Tarkov (Secret)")
        ]),
        ["Customs"] = ("Customs", 374828,
        [
            new("UN Checkpoint / Crossroads", SharedExtraction, -336.33, 2.19, -86.39, "PMC: UN Checkpoint · SCAV: Crossroads", "Crossroads"),
            new("RUAF Roadblock", ScavExtraction, -9.44, 1.65, -138.74, "PVE 스캐브 데이터에만 존재 · 위키 목록에는 없음", "RUAF Roadblock (PVE · 확인 필요)", true)
        ]),
        ["Lighthouse"] = ("Lighthouse", 374831,
        [
            new("UN Checkpoint North", PmcExtraction, 114.67, 11.86, -989.46, "", "Northern Checkpoint"),
            new("Road to Reserve V-Ex", PmcExtraction, -328.95, 16.73, -784.36, "차량 1회 · 최대 4명 · 기본 5,000루블, 스캐브 평판에 따라 변동", "Road to Military Base V-Ex"),
            new("Transit to Icebreaker", Transit, 147.37, 0.3, -182.55, Ship + " · 해안가 주택 옆 부두")
        ]),
        ["Shoreline"] = ("Shoreline", 374832,
        [
            new("UN Checkpoint / Road to Customs", SharedExtraction, -859.05, -42.07, 0.49, "PMC: UN Checkpoint · SCAV: Road to Customs", "Road to Customs"),
            new("Transit to Icebreaker", Transit, -315.7, -63.66, 525.71, Ship + " · 부두"),
            new("Transit to Terminal", Transit, -965.56, -57.48, 373.79, "PMC · 21:00~06:00 · 시작 1분 후 · 항구 인터폰에서 스토리 경로별 출입 아이템 제시"),
            new("Transit to Lighthouse", Transit, 416.78, -56.06, -214.15, "시작 1분 후"),
            new("Path to Lighthouse", PmcExtraction, 448.9, -44.7, -254.6, "지상"),
            new("Smugglers' Path (Co-op)", SharedExtraction, -729.4, -26, -255.1, Coop)
        ]),
        ["Interchange"] = ("Interchange", 374830,
        [
            new("UN Checkpoint / Emercom Checkpoint", SharedExtraction, -321.56, 22.45, 266.74, "PMC: UN Checkpoint · SCAV: Emercom Checkpoint", "Emercom Checkpoint"),
            new("Scav Camp (Co-Op)", SharedExtraction, -97.48, 18.12, -73.09, Coop, "Scav Camp Exfil (Co-Op)"),
            new("Path to River (Flare)", PmcExtraction, 613.9, 27.9, 71.3, Flare),
            new("Railway Exfil", SharedExtraction, 474.82, 20.92, -433.99, ""),
            new("Power Station V-Ex", PmcExtraction, -302.89, 21.65, -367.73, "차량 탈출 · 이용료 확인", "Power Station V-EX (Paid)"),
            new("Saferoom Exfil", PmcExtraction, -47.73, 22.97, 44.06, "전력 공급 및 #11SR 키카드 필요"),
            new("Transit to Streets of Tarkov", Transit, 271.85, 24.1, -453.65, "시작 1분 후"),
            new("Transit to Customs", Transit, 280.26, 23.28, 435.08, "시작 1분 후")
        ]),
        ["StreetsOfTarkov"] = ("Streets_of_Tarkov", 374833,
        [
            new("UN Expo Checkpoint", PmcExtraction, 213.12, -0.74, -104.96, "", "Expo Checkpoint"),
            new("Klimov Street (Flare)", PmcExtraction, -263.41, 6.5, 43.19, Flare, "Klimov Street"),
            new("Cardinal Parking", ScavExtraction, 104.84, 0.13, -161.17, "", "Cardinal Apartment Complex Parking"),
            new("Klimov Shopping Mall Exfil", ScavExtraction, -163.82, 1.59, -5.66, "쇼핑몰 동쪽 계단 1층"),
            new("Sewer River", PmcExtraction, -267.04, -1.53, 219.48, ""),
            new("Pinewood Basement (Co-Op)", SharedExtraction, -114.28, -2.05, 64.88, Coop + " · 호텔 북동쪽 계단")
        ]),
        ["GroundZero"] = ("Ground_Zero", 374829,
        [
            new("Scav Checkpoint (Co-op)", SharedExtraction, 25.22, 24.51, -79.54, Coop),
            new("Mira Ave (Flare)", PmcExtraction, 218.23, 17.99, -38.51, Flare, "Mira Ave")
        ]),
        ["Reserve"] = ("Reserve", 374827,
        [
            new("Armored Train", SharedExtraction, 140.83, -3.92, -146.25, "출발 시 열차 안에 탑승"),
            new("Bunker Hermetic Door", SharedExtraction, 61.92, -5.26, -190.54, "레버 작동 후 사이렌이 울리는 동안 탈출", Floor: "bunker")
        ])
    };

    internal static IEnumerable<MapMarker> ForMap(string key, IEnumerable<MapMarker> original, ProfileType profile)
    {
        if (profile != ProfileType.Pve || !Maps.TryGetValue(key, out var map)) return original;
        bool Keep(MapMarker marker) =>
            (!marker.IsExtraction && marker.Type != Transit) ||
            !(map.Points.Any(p => p.Name == marker.Name || p.Old == marker.Name) ||
              (map.Page == "Interchange" && marker.Name == "Smugglers' Tunnel"));
        return original.Where(Keep).Concat(map.Points.Select(p => new MapMarker
        {
            Id = $"pve:{map.Page}:{p.Name}", MapKey = key, Name = p.Name, Type = p.Type,
            X = p.X, Y = p.Y, Z = p.Z, FloorId = p.Floor,
            ExtractionDetails = new ExtractionCatalogEntry
            {
                Map = key, Name = p.Name, Type = p.Type.ToString(), Floor = p.Floor, Requirements = p.Info,
                Notes = $"PVE · X {p.X:0.#} / 높이 {p.Y:0.#} / Z {p.Z:0.#}",
                GameModes = "pve", Status = p.Review ? "review_required" : "verified",
                VerifiedAt = "2026-12-31", WikiRevision = map.Revision,
                SourceUrl = $"https://escapefromtarkov.fandom.com/wiki/{map.Page}"
            }
        }));
    }

    internal static IEnumerable<MapMarker> All(IEnumerable<MapMarker> original, ProfileType profile)
    {
        if (profile != ProfileType.Pve) return original;
        var lookup = original.ToLookup(m => m.MapKey, StringComparer.OrdinalIgnoreCase);
        return lookup.Where(g => !Maps.ContainsKey(g.Key)).SelectMany(g => g)
            .Concat(Maps.Keys.SelectMany(key => ForMap(key, lookup[key], profile)));
    }
}
