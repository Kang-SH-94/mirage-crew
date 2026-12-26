// =============================================================================
// WideCanyonSceneBuilder.cs  (에디터 전용)
// 역할: "넓은 협곡" 테스트 씬(지역 하나 약 15분 플레이, 300m x 300m)을 만드는 메뉴.
//       유니티 위쪽 메뉴 "Mirage Crew → Region Test Maps → W Wide Canyon 15min (넓은 협곡)".
//       지금 테스트 맵(Expedition, 지역 테스트 맵 A~F)은 그대로 두고, 이 씬은 따로 만들어진다.
// 붙이는 곳: 어디에도 붙이지 않는다. 메뉴를 누르면 Assets/_Project/Scenes/Regions/Region_WideCanyon.unity 가 생기고 열린다.
//
// 지켜야 할 것 (CLAUDE.md 4번):
//   - 만든 씬은 결과물이라 git에 올리지 않는다 (.gitignore: Scenes/Regions/*.unity).
//   - 씬 GUID는 아래 고정 값. "저장할까요?" 창을 띄우지 않는다. 빌드 설정에는 넣지 않는다.
// 만든 뒤 Console(콘솔)에서 확인할 것: "남은 겹침 0곳", "길 막힘 0곳", "구멍 있는 메시 0종".
// =============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class WideCanyonSceneBuilder
{
    private const string ScenePath = "Assets/_Project/Scenes/Regions/Region_WideCanyon.unity";
    private const string SceneGuid = "51a26a2e588a4c7bb08ac7224328f36f"; // 바꾸지 않는다

    [MenuItem("Mirage Crew/Region Test Maps/W Wide Canyon 15min (넓은 협곡)", priority = 140)]
    private static void BuildMenu()
    {
        if (EditorPlayModeGuard.RefuseWhilePlaying()) return; // Play 중이면 만들지 않고 안내만 (NewScene 오류 방지)
        Build(WideCanyonRegionBuilder.DefaultSeed);
    }

    /// <summary>씨앗(seed)으로 넓은 협곡 씬을 새로 만들고 연다. 같은 씨앗이면 같은 맵이 나온다.</summary>
    public static void Build(int seed)
    {
        if (!TestMapBuilder.IsOnlyGeneratedSceneOpen(ScenePath) && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        EditorAssetUtility.EnsureFolder("Assets/_Project/Scenes/Regions");
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Transform world = new GameObject("World").transform;

        // 1) 지역: 땅, 길, 장식, 랜드마크, 보물, 함정
        TestMapMaterials materials = TestMapMaterials.CreateOrLoad(RegionStyle.Canyon);
        WideCanyonRegionBuilder.Result wide = WideCanyonRegionBuilder.Build(world, materials, seed);
        RegionBuildResult region = wide.region;
        TrapEffectsSetup.Build();
        new GameObject("TrapDebugLabels").AddComponent<TrapDebugLabels>(); // F10: 함정 이름표 (개발용)

        // 2) 환각 시스템
        TestMapBuilder.BuildHallucinationSystem(materials, region.traps, region.fakeTrapSpots, region.fakeTreasureSpots);

        // 3) 플레이어: 시작 캠프에서 본길(북쪽)을 보고 선다
        Transform spawnPoint = TestMapBuilder.CreateSpawnPoint(region.entrance + Vector3.up * 1.1f);
        GameObject player = TestMapBuilder.CreatePlayer(spawnPoint);
        Vector2 firstLeg = WideCanyonLayout.MainPath[1] - WideCanyonLayout.MainPath[0];
        player.transform.rotation = Quaternion.LookRotation(new Vector3(firstLeg.x, 0f, firstLeg.y).normalized, Vector3.up);
        TestMapBuilder.SetupCamera(player.transform);
        RegionTestSceneBuilder.AddLantern(player.transform);

        // 4) 분위기: 황혼 협곡 한 벌
        RegionLightingSetup.CreateSwitcher(Camera.main, TestMapBuilder.FindSun(), new[] { region.look }, 0,
            Object.FindFirstObjectByType<InstancedGrassRenderer>());

        // 5) HUD, 맞았을 때 효과, 매달림 자세
        Transform hud = TestMapBuilder.CreateHud(player);
        DamageFeedbackBuilder.Build(player, Camera.main, hud);
        player.transform.Find("Visual").gameObject.AddComponent<CharacterHangPose>();

        // 6) 보상: 보물 줍기, 상자 4개(종류별 크기), 유물 1개 → 중간 쉼터로 옮기기, 결과 화면(F11)
        RewardSystemBuilder.RewardSiteLayout sites = new RewardSystemBuilder.RewardSiteLayout
        {
            campCenter = wide.relicDeliveryCenter,
            campRadius = WideCanyonLayout.CampClearRadius,
            chestPositions = wide.chestPositions,
            chestYaws = wide.chestYaws,
            relicPositions = wide.relicPositions,
            buildRelicMat = true,
            groundHeight = WideCanyonLayout.Height,
        };
        RewardSystemBuilder.Build(materials, world, player, hud, region.treasures, region.treasureKinds, sites);

        // 6-1) 가방(Tab 창)·랜턴 들기·던지는 돌: 모든 맵 공통 시스템 (SharedPlayerKitBuilder)
        SharedPlayerKitBuilder.BuildForMapWithoutMonsters(materials, world, player, hud, region.entrance);

        // 7) 멀티플레이 기본 틀, Esc 옵션 메뉴, 글꼴
        NetworkSetupBuilder.Build(hud);
        OptionsMenuBuilder.Build(hud);

        // 긴박감 장치 시제품 "신기루 열기": 7분 뒤 시작 캠프 쪽에서 열기가 본길을 따라 밀려온다 (MirageHeat 오브젝트에서 끄고 켬)
        MirageHeatBuilder.Build(WideCanyonLayout.MainPath, player, hud, null);
        WideSceneSetup.AddMainMenuGate(); // 맵을 직접 열어 Play해도 메인화면부터 시작
        WideSceneSetup.AddSoloRestart(player); // 혼자 하기에서 유령이 되면 처음부터 다시 시작
        HudStyle.ApplyFontToAll(hud);

        // 8) 자동 검사 (Expedition 맵과 같은 순서): 겹침 → 보호 구역·길 걷기 → 메시 구멍 → 보물 자리
        // 오크통·나무 상자 같은 소품 묶음을 물리로 한 번 떨어뜨려 바닥·이웃에 기대 멈추게 한 뒤 고정한다 (PropPhysicsSettle).
        // 겹침 검사보다 먼저 돌아야, 겹쳐 놓인 통이 지워지지 않고 서로 밀려나 자리를 잡는다.
        PropPhysicsSettle.Run(world, "WideCanyonSceneBuilder");
        OverlapCheck.Run(world);
        ProtectedZoneCheck.Run(world, wide.routes);
        MeshHoleCheck.Run(world);
        FaceDirectionCheck.Run(world); // 앞면이 안쪽을 보는(투명해 보이는) 메시 찾기 (CLAUDE.md 11번)
        FloatingObjectCheck.Run(world); // 공중에 뜬 물체 0곳 확인 + 떠 있는 소품 내려 앉히기 (CLAUDE.md 11번)
        FakeDarknessCheck.Run(world); // 어둠을 검은 판·칠로 흉내 낸 곳 0곳 확인 (CLAUDE.md 11번: 어둠은 빛으로)
        HeadroomCheck.Run(world); // 걷는 바닥 위 덮개(천·지붕)가 대원 키(CrewBody)보다 낮은 곳 0곳 확인
        TrapPlacementCheck.Run(world); // 함정이 열린 땅에 덩그러니 있지 않은지 (CLAUDE.md 11번 "함정 배치")
        List<Transform> lootSpots = new List<Transform>();
        foreach (TreasurePickup treasure in region.treasures)
        {
            lootSpots.Add(treasure.transform);
        }
        lootSpots.AddRange(region.fakeTreasureSpots);
        PlacementCheck.SettleAll(lootSpots);

        AssetDatabase.SaveAssets();
        TestMapBuilder.EnsureSceneMetaWithFixedGuid(ScenePath, SceneGuid);
        EditorSceneManager.SaveScene(scene, ScenePath);
        WideSceneSetup.RegisterInBuildSettings(ScenePath);
        Debug.Log("[넓은 협곡] 씬을 만들었습니다 (씨앗 " + seed + "): " + ScenePath + "  Play 버튼을 눌러 보세요.");
    }
}
