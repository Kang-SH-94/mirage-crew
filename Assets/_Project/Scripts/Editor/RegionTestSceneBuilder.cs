// =============================================================================
// RegionTestSceneBuilder.cs  (에디터 전용)
// 역할: 지역(맵)마다 따로 걸어 볼 수 있는 테스트 씬을 만드는 메뉴.
//       유니티 위쪽 메뉴 "Mirage Crew → Region Test Maps(지역 테스트 맵)" 아래에 지역 여섯 개가 있다.
//         A 황혼 협곡 / B 안개 고원 / C 노을 산악 : 기본 테스트 맵과 같은 모양, 그 지역 분위기로 시작
//         D 어두운 동굴 / E 지하 던전 / F 숲속 유적 : 지역 내용 빌더(Map/Regions)가 만든 지역 하나
// 붙이는 곳: 어디에도 붙이지 않는다. 메뉴를 누르면 Assets/_Project/Scenes/Regions/Region_<이름>.unity 가 생기고 열린다.
//
// 지켜야 할 것 (CLAUDE.md 4번):
//   - 만든 씬은 결과물이라 git에 올리지 않는다 (.gitignore: Scenes/Regions/).
//   - 씬 GUID는 아래 고정 값을 쓴다. 몇 번을 새로 만들어도 번호가 같다.
//   - "저장할까요?" 창을 띄우지 않는다. 지역 씬을 열어 둔 채 다시 눌러도 묻지 않고 새로 만든다.
//   - 빌드 설정(Build Settings)에는 넣지 않는다. 게임 빌드 용량에 들어가지 않는다.
// =============================================================================
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RegionTestSceneBuilder
{
    private const string SceneFolder = "Assets/_Project/Scenes/Regions";

    // 랜턴 불빛 색: 따뜻한 등유 불빛. 횃불(#FFA864)보다 조금 노랗게 해서 내 불빛과 벽 횃불이 구분된다.
    private const string LanternColorHex = "#FFC27A";

    // 씬 고정 GUID (지역마다 하나). 바꾸지 않는다.
    private static string SceneGuidFor(RegionStyle style)
    {
        switch (style)
        {
            case RegionStyle.Canyon: return "51d985d4bd1f4563b6e17d00394d6fe4";
            case RegionStyle.Highland: return "b02261e441ae4e73977097ac2f4a4068";
            case RegionStyle.Alpine: return "2193f0b8b9f84853ad8b51ac16f5525a";
            case RegionStyle.Cave: return "a6b9e97a299e47e1b40fe2c27c2940c6";
            case RegionStyle.Dungeon: return "031d37ea33424da5b969c272c15cefd9";
            default: return "61beab3b0b5e45cda0a4c00a52c16994"; // Ruins
        }
    }

    private static string ScenePathFor(RegionStyle style)
    {
        return SceneFolder + "/Region_" + style + ".unity";
    }

    // ------------------------------------------------------------------ 메뉴

    // 메뉴 이름 앞 글자(A~F)는 지역 이름표와 같다. priority(숫자)는 메뉴 순서.
    [MenuItem("Mirage Crew/Region Test Maps/A Canyon (황혼 협곡)", priority = 100)]
    private static void BuildCanyon() { if (EditorPlayModeGuard.RefuseWhilePlaying()) return; BuildRegionScene(RegionStyle.Canyon); }

    [MenuItem("Mirage Crew/Region Test Maps/B Highland (안개 고원)", priority = 101)]
    private static void BuildHighland() { if (EditorPlayModeGuard.RefuseWhilePlaying()) return; BuildRegionScene(RegionStyle.Highland); }

    [MenuItem("Mirage Crew/Region Test Maps/C Alpine (노을 산악)", priority = 102)]
    private static void BuildAlpine() { if (EditorPlayModeGuard.RefuseWhilePlaying()) return; BuildRegionScene(RegionStyle.Alpine); }

    [MenuItem("Mirage Crew/Region Test Maps/D Cave (어두운 동굴)", priority = 120)]
    private static void BuildCave() { if (EditorPlayModeGuard.RefuseWhilePlaying()) return; BuildRegionScene(RegionStyle.Cave); }

    [MenuItem("Mirage Crew/Region Test Maps/E Dungeon (지하 던전)", priority = 121)]
    private static void BuildDungeon() { if (EditorPlayModeGuard.RefuseWhilePlaying()) return; BuildRegionScene(RegionStyle.Dungeon); }

    [MenuItem("Mirage Crew/Region Test Maps/F Ruins (숲속 유적)", priority = 122)]
    private static void BuildRuins() { if (EditorPlayModeGuard.RefuseWhilePlaying()) return; BuildRegionScene(RegionStyle.Ruins); }

    // 확대 유적 단지 뼈대를 걸어 보는 미리보기 (퍼즐·땅 연결은 다음 단계). F 숲속 유적 씬에 뼈대를 더해 만든다.
    [MenuItem("Mirage Crew/Region Test Maps/F2 Ruins Compound (확대 유적 뼈대)", priority = 123)]
    private static void BuildRuinsCompound()
    {
        if (EditorPlayModeGuard.RefuseWhilePlaying()) return;
        RuinsRegionBuilder.PreviewCompound = true;
        try { BuildRegionScene(RegionStyle.Ruins); }
        finally { RuinsRegionBuilder.PreviewCompound = false; } // 오류가 나도 스위치는 꺼 둔다 (다른 맵에 번지지 않게)
    }

    /// <summary>지역 하나의 테스트 씬을 새로 만들고 연다.</summary>
    public static void BuildRegionScene(RegionStyle style)
    {
        EditorAssetUtility.EnsureFolder(SceneFolder);
        string scenePath = ScenePathFor(style);
        string sceneGuid = SceneGuidFor(style);

        if (RegionContentBuilder.IsOutdoorTestMapRegion(style))
        {
            // 바깥 지역은 기본 테스트 맵과 같은 모양을 그 지역 분위기로 만든다. F6으로 다른 바깥 지역도 볼 수 있다.
            TestMapBuilder.Build(style, scenePath, sceneGuid, false);
            return;
        }
        BuildInteriorScene(style, scenePath, sceneGuid);
    }

    // ------------------------------------------------------------------ 동굴·던전·유적

    private static void BuildInteriorScene(RegionStyle style, string scenePath, string sceneGuid)
    {
        // 열린 씬이 이 도구가 만든 씬(또는 다른 결과물 씬)뿐이면 묻지 않는다. 손으로 만든 씬을 바꿔 둔 경우에만 묻는다.
        if (!TestMapBuilder.IsOnlyGeneratedSceneOpen(scenePath) && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        // 메시 캐시를 비운다 (지난번에 만든 메시 파일을 다시 불러와 쓴다)
        RegionMeshKit.ResetCache();

        // 기본 카메라와 해가 들어 있는 새 씬. 어두운 지역은 해를 끈다 (RegionLightingSetup이 처리).
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Transform world = new GameObject("World").transform;

        // 1) 지역 내용: 지형, 장식, 빛, 함정, 보물, 환각 후보 자리
        RegionBuildResult region = RegionContentBuilder.Build(style, world, Vector3.zero);
        if (region == null)
        {
            return;
        }
        TestMapMaterials materials = TestMapMaterials.CreateOrLoad(style);
        TrapEffectsSetup.Build(); // 함정이 터질 때의 흙먼지·파편·소리
        new GameObject("TrapDebugLabels").AddComponent<TrapDebugLabels>(); // F10: 함정 이름표 (개발용)

        // 2) 환각 시스템 (지역이 정해 준 가짜 자리를 쓴다)
        TestMapBuilder.BuildHallucinationSystem(materials, region.traps, region.fakeTrapSpots, region.fakeTreasureSpots);
        ConnectPuzzlesToHallucination();

        // 3) 플레이어: 입구 바닥에서 1.1m 위 (CharacterController 중심이 몸 가운데라서)
        Transform spawnPoint = TestMapBuilder.CreateSpawnPoint(region.entrance + Vector3.up * 1.1f);
        GameObject player = TestMapBuilder.CreatePlayer(spawnPoint);
        // 입구에서 지역 안쪽(출구 쪽)을 보고 시작한다
        Vector3 inward = region.exit - region.entrance;
        inward.y = 0f;
        if (inward.sqrMagnitude > 0.01f)
        {
            player.transform.rotation = Quaternion.LookRotation(inward.normalized, Vector3.up);
        }
        TestMapBuilder.SetupCamera(player.transform);
        AddLantern(player.transform);
        player.AddComponent<PlayerWeightPusher>(); // 유적 퍼즐의 미는 돌 (몸으로 밀기)

        // 4) 분위기: 이 지역 한 벌만 넣는다 (F6을 눌러도 같은 지역). 랜턴 켜짐은 분위기의 needsLantern이 정한다.
        RegionLightingSetup.CreateSwitcher(Camera.main, TestMapBuilder.FindSun(), new[] { region.look }, 0, null);

        // 5) HUD, 맞았을 때 효과, 매달림 자세
        Transform hud = TestMapBuilder.CreateHud(player);
        DamageFeedbackBuilder.Build(player, Camera.main, hud);
        player.transform.Find("Visual").gameObject.AddComponent<CharacterHangPose>();

        // 6) 보상: 보물 줍기와 결과 화면(F11). 캠프는 아직 없어서 입구를 유물 배달 자리로 둔다 (유물·상자는 없음).
        RewardSystemBuilder.RewardSiteLayout sites = new RewardSystemBuilder.RewardSiteLayout
        {
            campCenter = region.entrance,
            groundHeight = region.groundHeight,
        };
        RewardSystemBuilder.Build(materials, world, player, hud, region.treasures, region.treasureKinds, sites);

        // 6-1) 가방(Tab 창)·랜턴 들기·던지는 돌: 모든 맵 공통 시스템 (SharedPlayerKitBuilder)
        SharedPlayerKitBuilder.BuildForMapWithoutMonsters(materials, world, player, hud, region.entrance);

        // 7) 멀티플레이 기본 틀, Esc 옵션 메뉴, 글꼴 (기본 테스트 맵과 같다)
        NetworkSetupBuilder.Build(hud);
        OptionsMenuBuilder.Build(hud);
        HudStyle.ApplyFontToAll(hud);

        AssetDatabase.SaveAssets();
        TestMapBuilder.EnsureSceneMetaWithFixedGuid(scenePath, sceneGuid);
        EditorSceneManager.SaveScene(scene, scenePath);
        Debug.Log("[RegionTestSceneBuilder] 지역 테스트 맵을 만들었습니다: " + scenePath + "  Play 버튼을 눌러 보세요.");
    }

    // 퍼즐(유적 가면 무늬)이 "누가 환각인지" 물어볼 수 있게 환각 서버 역할을 연결한다.
    // 환각에 걸린 사람에게는 석판 힌트가 다르게 보인다.
    private static void ConnectPuzzlesToHallucination()
    {
        HallucinationAuthority authority = Object.FindFirstObjectByType<HallucinationAuthority>();
        MaskDialPuzzle[] puzzles = Object.FindObjectsByType<MaskDialPuzzle>(FindObjectsSortMode.None);
        for (int i = 0; i < puzzles.Length; i++)
        {
            EditorAssetUtility.SetReference(puzzles[i], "hallucination", authority);
        }
    }

    /// <summary>
    /// 대원 랜턴 불빛. 몸 오른쪽 앞 가슴 높이에 둔다.
    /// (배낭에 달린 랜턴 모양은 1인칭에서 등 뒤라, 불빛까지 등 뒤에 두면 앞이 어둡다. 빛만 앞쪽에 둔다)
    /// </summary>
    internal static void AddLantern(Transform player)
    {
        GameObject lanternObject = new GameObject("Lantern");
        lanternObject.transform.SetParent(player, false);
        lanternObject.transform.localPosition = new Vector3(0.3f, 0.35f, 0.25f);

        Light light = lanternObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = TestMapMaterials.HexColor(LanternColorHex);
        light.range = 14f;                  // 10m는 3~4m 밖에서 급히 사라져 어두웠다 (2026-12-13 테스트)
        light.intensity = 0f;               // CrewLantern이 시작할 때 지역에 맞춰 정한다
        light.shadows = LightShadows.None;  // 점 조명 그림자는 비싸다 (CLAUDE.md 1번)
        light.enabled = false;

        lanternObject.AddComponent<CrewLantern>();
    }
}
