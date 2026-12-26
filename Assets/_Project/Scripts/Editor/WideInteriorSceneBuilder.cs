// =============================================================================
// WideInteriorSceneBuilder.cs  (에디터 전용)
// 역할: 넓은(지역당 약 15분) 동굴·던전·유적 테스트 씬을 만드는 메뉴.
//       유니티 위쪽 메뉴 "Mirage Crew → Region Test Maps → X/Y/Z ... 15min".
//       지금 테스트 맵(Expedition, 지역 테스트 맵 A~F, W 넓은 협곡)은 그대로 두고, 이 씬들은 따로 만들어진다.
// 붙이는 곳: 어디에도 붙이지 않는다. 메뉴를 누르면 Assets/_Project/Scenes/Regions/Region_Wide*.unity 가 생기고 열린다.
//
// 지켜야 할 것 (CLAUDE.md 4번):
//   - 만든 씬은 결과물이라 git에 올리지 않는다 (.gitignore: Scenes/Regions/*.unity).
//   - 씬 GUID는 아래 고정 값. "저장할까요?" 창을 띄우지 않는다. 빌드 설정에는 넣지 않는다.
// 만든 뒤 Console(콘솔)에서 확인할 것: "남은 겹침 0곳", "길 막힘 0곳", "구멍 있는 메시 0종",
//   "[지역 점검] ... 떠 있는 물체 0곳, 뚫린 곳 0곳", "남은 실내 야외 재질 0곳"(동굴·던전).
// =============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class WideInteriorSceneBuilder
{
    private const string SceneFolder = "Assets/_Project/Scenes/Regions";

    /// <summary>넓은 지역 빌더가 돌려주는 것 (넓은 협곡과 같은 모양).</summary>
    public class WideRegion
    {
        public RegionBuildResult region;
        public Vector2[] chestPositions = new Vector2[0];
        public float[] chestYaws = new float[0];
        public Vector2[] relicPositions = new Vector2[0];
        public Vector3 relicDeliveryCenter;     // 유물을 가져다 놓는 곳. 유물이 없으면 입구
        public List<ProtectedZoneCheck.Route> routes = new List<ProtectedZoneCheck.Route>();
        public Vector2[] heatRoute;             // 긴박감 장치 "신기루 열기"가 밀려오는 길 (본길)
        public bool indoor;                     // 실내(랜턴, 실내 재질 검사)인지
    }

    // ------------------------------------------------------------------ 메뉴

    [MenuItem("Mirage Crew/Region Test Maps/Y Wide Dungeon 15min (넓은 던전)", priority = 142)]
    private static void BuildDungeonMenu()
    {
        if (EditorPlayModeGuard.RefuseWhilePlaying()) return; // Play 중이면 만들지 않고 안내만 (NewScene 오류 방지)
        BuildDungeon(WideDungeonRegionBuilder.DefaultSeed);
    }

    /// <summary>씨앗으로 넓은 던전 씬을 만든다. 같은 씨앗이면 같은 던전이 나온다.</summary>
    public static void BuildDungeon(int seed)
    {
        BuildScene("Region_WideDungeon", "8f3b1d6e2a4c4e0b9d7f5a1c3e6b2d40", RegionStyle.Dungeon, seed, (world, materials) =>
        {
            WideDungeonRegionBuilder.Result built = WideDungeonRegionBuilder.Build(world, Vector3.zero, materials, seed);
            WideRegion wide = new WideRegion
            {
                region = built.region,
                chestPositions = built.chestPositions,
                chestYaws = built.chestYaws,
                relicDeliveryCenter = built.region.entrance,
                routes = built.routes,
                heatRoute = built.routes[0].points,
                indoor = true,
            };
            return wide;
        });
    }

    [MenuItem("Mirage Crew/Region Test Maps/U Wide Ruins 15min (넓은 유적)", priority = 141)]
    private static void BuildRuinsMenu()
    {
        if (EditorPlayModeGuard.RefuseWhilePlaying()) return; // Play 중이면 만들지 않고 안내만 (NewScene 오류 방지)
        BuildRuins(WideRuinsRegionBuilder.DefaultSeed);
    }

    /// <summary>씨앗으로 넓은 숲속 유적 씬을 만든다. 신전 구역(퍼즐)은 씨앗과 상관없이 늘 같다.</summary>
    public static void BuildRuins(int seed)
    {
        BuildScene("Region_WideRuins", "3c7e9a1f5b2d4f6a8e0c2b4d6f8a1c3e", RegionStyle.Ruins, seed, (world, materials) =>
        {
            WideRuinsRegionBuilder.Result built = WideRuinsRegionBuilder.Build(world, materials, seed);
            return new WideRegion
            {
                region = built.region,
                chestPositions = built.chestPositions,
                chestYaws = built.chestYaws,
                relicPositions = built.relicPositions,
                relicDeliveryCenter = built.relicDeliveryCenter,
                routes = built.routes,
                heatRoute = WideRuinsLayout.MainPath,
                indoor = false,
            };
        });
    }

    [MenuItem("Mirage Crew/Region Test Maps/V Wide Cave 15min (넓은 동굴)", priority = 143)]
    private static void BuildCaveMenu()
    {
        if (EditorPlayModeGuard.RefuseWhilePlaying()) return; // Play 중이면 만들지 않고 안내만 (NewScene 오류 방지)
        BuildCave(WideCaveRegionBuilder.DefaultSeed);
    }

    /// <summary>씨앗으로 넓은 동굴 씬을 만든다. 씨앗은 장식 배치만 바꾼다 (굴 모양·보물 자리는 늘 같다).</summary>
    public static void BuildCave(int seed)
    {
        BuildScene("Region_WideCave", "5d1a7c3e9b2f4a6c8e0d1f3a5c7e9b2d", RegionStyle.Cave, seed, (world, materials) =>
        {
            WideCaveRegionBuilder.Result built = WideCaveRegionBuilder.Build(world, materials, seed);
            return new WideRegion
            {
                region = built.region,
                chestPositions = built.chestPositions,
                chestYaws = built.chestYaws,
                relicPositions = built.relicPositions,
                relicDeliveryCenter = built.relicDeliveryCenter,
                routes = built.routes,
                heatRoute = WideCaveRegionBuilder.HeatRoute(built.routes),
                indoor = true,
            };
        });
    }

    // ------------------------------------------------------------------ 씬 껍데기 (세 지역 공통)

    // System.Func<A, B, C> = "A와 B를 받아 C를 돌려주는 함수"를 담는 칸. 지역마다 다른 빌더를 넘겨받아 쓴다.
    private static void BuildScene(string sceneName, string sceneGuid, RegionStyle style, int seed,
        System.Func<Transform, TestMapMaterials, WideRegion> buildRegion)
    {
        string scenePath = SceneFolder + "/" + sceneName + ".unity";
        if (!TestMapBuilder.IsOnlyGeneratedSceneOpen(scenePath) && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        EditorAssetUtility.EnsureFolder(SceneFolder);
        RegionMeshKit.ResetCache();
        OrganicMeshKit.ResetCache();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Transform world = new GameObject("World").transform;

        // 1) 지역
        TestMapMaterials materials = TestMapMaterials.CreateOrLoad(style);
        WideRegion wide = buildRegion(world, materials);
        RegionBuildResult region = wide.region;
        TrapEffectsSetup.Build();
        new GameObject("TrapDebugLabels").AddComponent<TrapDebugLabels>(); // F10: 함정 이름표 (개발용)

        // 2) 환각 시스템 + 퍼즐 연결 (유적 가면 다이얼이 누가 환각인지 물어본다)
        TestMapBuilder.BuildHallucinationSystem(materials, region.traps, region.fakeTrapSpots, region.fakeTreasureSpots);
        HallucinationAuthority authority = Object.FindFirstObjectByType<HallucinationAuthority>();
        foreach (MaskDialPuzzle puzzle in Object.FindObjectsByType<MaskDialPuzzle>(FindObjectsSortMode.None))
        {
            EditorAssetUtility.SetReference(puzzle, "hallucination", authority);
        }

        // 3) 플레이어: 입구에서 본길 다음 점 쪽을 보고 선다
        Transform spawnPoint = TestMapBuilder.CreateSpawnPoint(region.entrance + Vector3.up * 1.1f);
        GameObject player = TestMapBuilder.CreatePlayer(spawnPoint);
        if (wide.heatRoute != null && wide.heatRoute.Length > 1)
        {
            Vector2 first = wide.heatRoute[1] - wide.heatRoute[0];
            if (first.sqrMagnitude > 0.01f)
            {
                player.transform.rotation = Quaternion.LookRotation(new Vector3(first.x, 0f, first.y).normalized, Vector3.up);
            }
        }
        TestMapBuilder.SetupCamera(player.transform);
        RegionTestSceneBuilder.AddLantern(player.transform); // 랜턴이 켜질지는 지역 분위기(needsLantern)가 정한다
        player.AddComponent<PlayerWeightPusher>(); // 유적 퍼즐의 미는 돌 (몸으로 밀기)

        // 4) 분위기: 이 지역 한 벌
        RegionLightingSetup.CreateSwitcher(Camera.main, TestMapBuilder.FindSun(), new[] { region.look }, 0,
            Object.FindFirstObjectByType<InstancedGrassRenderer>());

        // 5) HUD, 맞았을 때 효과, 매달림 자세
        Transform hud = TestMapBuilder.CreateHud(player);
        DamageFeedbackBuilder.Build(player, Camera.main, hud);
        player.transform.Find("Visual").gameObject.AddComponent<CharacterHangPose>();

        // 6) 보상: 보물 줍기, 상자, 유물, 결과 화면(F11)
        RewardSystemBuilder.RewardSiteLayout sites = new RewardSystemBuilder.RewardSiteLayout
        {
            campCenter = wide.relicDeliveryCenter,
            chestPositions = wide.chestPositions,
            chestYaws = wide.chestYaws,
            relicPositions = wide.relicPositions,
            buildRelicMat = wide.relicPositions.Length > 0,
            groundHeight = region.groundHeight,
        };
        RewardSystemBuilder.Build(materials, world, player, hud, region.treasures, region.treasureKinds, sites);

        // 6-1) 가방(Tab 창)·랜턴 들기·던지는 돌: 모든 맵 공통 시스템 (SharedPlayerKitBuilder)
        SharedPlayerKitBuilder.BuildForMapWithoutMonsters(materials, world, player, hud, region.entrance);

        // 7) 멀티플레이 기본 틀, Esc 옵션 메뉴, 긴박감 장치, 글꼴
        NetworkSetupBuilder.Build(hud);
        OptionsMenuBuilder.Build(hud);
        if (wide.heatRoute != null && wide.heatRoute.Length > 1)
        {
            // 실내는 천장이 있어 광선 대신 바닥 공식으로 벽 높이를 정하고, 벽 폭도 굴 폭(14m)으로 좁힌다
            if (wide.indoor)
            {
                MirageHeatBuilder.Build(wide.heatRoute, player, hud, null, region.groundHeight, 14f);
            }
            else
            {
                MirageHeatBuilder.Build(wide.heatRoute, player, hud, null);
            }
        }
        WideSceneSetup.AddMainMenuGate(); // 맵을 직접 열어 Play해도 메인화면부터 시작
        WideSceneSetup.AddSoloRestart(player); // 혼자 하기에서 유령이 되면 처음부터 다시 시작
        HudStyle.ApplyFontToAll(hud);

        // 8) 자동 검사 (넓은 협곡과 같은 순서): 겹침 → 보호 구역·길 걷기 → 메시 구멍 → 보물 자리 → 지역 점검
        // 오크통·나무 상자 같은 소품 묶음을 물리로 한 번 떨어뜨려 바닥·이웃에 기대 멈추게 한 뒤 고정한다 (PropPhysicsSettle).
        // 겹침 검사보다 먼저 돌아야, 겹쳐 놓인 통이 지워지지 않고 서로 밀려나 자리를 잡는다.
        PropPhysicsSettle.Run(world, "WideInteriorSceneBuilder");
        OverlapCheck.Run(world);
        ProtectedZoneCheck.Run(world, wide.routes);
        MeshHoleCheck.Run(world);
        FaceDirectionCheck.Run(world); // 앞면이 안쪽을 보는(투명해 보이는) 메시 찾기 (CLAUDE.md 11번)
        FloatingObjectCheck.Run(world); // 공중에 뜬 물체 0곳 확인 + 떠 있는 소품 내려 앉히기 (CLAUDE.md 11번)
        FakeDarknessCheck.Run(world); // 어둠을 검은 판·칠로 흉내 낸 곳 0곳 확인 (CLAUDE.md 11번: 어둠은 빛으로)
        HeadroomCheck.Run(world); // 걷는 바닥 위 덮개(천·지붕)가 대원 키(CrewBody)보다 낮은 곳 0곳 확인
        List<Transform> lootSpots = new List<Transform>();
        foreach (TreasurePickup treasure in region.treasures)
        {
            lootSpots.Add(treasure.transform);
        }
        lootSpots.AddRange(region.fakeTreasureSpots);
        PlacementCheck.SettleAll(lootSpots);
        RegionSanityCheck.Run(region, sceneName);
        CaveTunnelKit.Current = null; // 넓은 동굴 점검이 끝났다 (다음에 만드는 지역 점검이 옛 굴을 세지 않게)
        if (wide.indoor)
        {
            RegionMaterialCheck.Run(region.root);
            ApplyIndoorPerformance(region);
        }

        AssetDatabase.SaveAssets();
        TestMapBuilder.EnsureSceneMetaWithFixedGuid(scenePath, sceneGuid);
        EditorSceneManager.SaveScene(scene, scenePath);
        WideSceneSetup.RegisterInBuildSettings(scenePath);
        Debug.Log("[넓은 지역] 씬을 만들었습니다 (씨앗 " + seed + "): " + scenePath + "  Play 버튼을 눌러 보세요.");
    }

    // ------------------------------------------------------------------ 실내 성능 (CLAUDE.md 1번)

    // 움직이지 않는 실내 장식 묶음 이름의 앞부분. 이 묶음 아래만 정적 배칭(Static)으로 표시한다.
    // 함정·상자·보물·사다리 구역·무너지는 돌처럼 움직이거나 켜졌다 꺼지는 것은 넣지 않는다
    // (정적 배칭된 물체는 Play 중에 옮길 수 없기 때문).
    private static readonly string[] StaticGroupPrefixes =
    {
        "CaveTube_", "EndRockfall_", "HoleRim", "ShaftMoss", "Stalactites_",
        "WallBaseRocks", "GlowMushrooms", "WayMarkers", "HidingBoulders", // 넓은 동굴
        "Structure", "Props",                                              // 넓은 던전
    };

    /// <summary>
    /// 동굴·던전처럼 천장이 있는 넓은 지역의 그리기 비용을 줄인다.
    /// 1) 카메라 그리는 거리를 줄인다. 굴 300m를 다 그릴 필요가 없다 (벽 뒤 굴도 카메라 앞이면 그려지기 때문).
    ///    던전: 안개가 다 덮는 거리 + 40m. 던전 하늘은 안개와 거의 같은 검은색이라 잘린 너머가 티 나지 않는다.
    ///    동굴: 하늘 지평선 색이 밝아서, 곧게 뻗은 굴 끝이 잘리면 밝은 하늘이 비친다. 그래서 120m로 넉넉히 둔다
    ///    (굴이 15m마다 굽어 120m 넘게 곧게 보이는 곳이 없다).
    ///    옵션의 "보는 거리"는 GraphicsSettingsApplier가 이 값에 배율을 곱해 그대로 쓴다.
    /// 2) 장식 묶음을 정적 배칭으로 표시: 같은 재질의 작은 돌·종유석·버섯을 묶어 한 번에 그린다 (드로우콜 감소).
    /// </summary>
    internal static void ApplyIndoorPerformance(RegionBuildResult region, bool setCameraFarClip = true)
    {
        // setCameraFarClip = false: 여러 지역을 한 씬에 잇는 넓은 원정 맵은 카메라가 하나라 지역마다 따로 줄일 수 없다 (LATER.md)
        Camera camera = Camera.main;
        if (setCameraFarClip && camera != null && region.look != null)
        {
            camera.farClipPlane = region.style == RegionStyle.Cave ? 120f : region.look.fogEnd + 40f;
        }

        int marked = 0;
        Transform[] all = region.root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].parent != region.root && all[i].parent != null && all[i].parent.parent != region.root)
            {
                continue; // 지역 루트 바로 아래(또는 한 단계 아래) 묶음만 본다
            }
            string name = all[i].name;
            for (int k = 0; k < StaticGroupPrefixes.Length; k++)
            {
                if (name.StartsWith(StaticGroupPrefixes[k]))
                {
                    NatureDecorator.MarkStatic(all[i].gameObject);
                    marked++;
                    break;
                }
            }
        }
        Debug.Log("[넓은 지역 성능] 그리는 거리 " + (camera != null ? camera.farClipPlane.ToString("0") : "-") + "m, 정적 배칭 묶음 " + marked + "개");
    }
}
