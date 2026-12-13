// =============================================================================
// WideExpeditionBuilder.cs  (에디터 전용)
// 역할: 넓은(지역당 약 15분) 지역 네 개를 한 판의 원정으로 잇는 씬을 만드는 메뉴.
//       유니티 위쪽 메뉴 "Mirage Crew → Build Wide Expedition (넓은 원정 맵 4지역)".
//       Assets/_Project/Scenes/Regions/Expedition_Wide.unity 가 생기고 열린다.
//
// 한 판의 길 (기획서에 지역 순서가 따로 없어 기존 원정 설계 순서를 따랐다):
//   시작 캠프(협곡 안) → 넓은 협곡 → 캠프 1 → 넓은 동굴 → 캠프 2 → 넓은 던전 → 캠프 3 → 넓은 유적 → 탈출구
//   - 모이는 곳 5개(시작, 캠프 1~3, 탈출구)와 지역 4개. 판 진행(RunDirector)은 기존 원정 맵 것을 그대로 쓴다.
//   - 지역 사이는 기존 원정 맵과 같은 통로(어두운 굴 안 암전). 캠프는 기존 원정 맵의 목적지 캠프를 쓴다.
//
// 어떻게 한 씬에 넣나 (2026-12-13 사용자 결정: 한 씬에 모아 두고 켜고 끄기, 나중에 씬 분리):
//   넓은 지역 빌더 네 개는 모두 "세계 원점 근처"에서 만들도록 짜여 있다. 그래서 지역을 하나씩 원점에서 만들고,
//   (지역 점검을 마친 뒤) 지역 묶음 전체를 1000m씩 떨어진 자리로 통째로 옮긴다. 다음 지역은 비워진 원점에서 만든다.
//   옮길 때 풀(InstancedGrassRenderer)은 세계 좌표 행렬이라 따로 옮겨 준다 (TranslateAll).
//   지역 묶음은 RunDirector가 SetActive로 켜고 끈다: 지금 지역(과 건너가기 직전의 다음 지역)만 켠다.
//
// 멀티플레이: 지역을 사람마다 따로 넘나드는 규칙(한 지역 앞까지만 자유, 문 앞 3분 뒤 자동 풀림)은 RunDirector의 개인 이동 스위치로 켠다.
//   스위치를 끄면 예전처럼 "캠프에 모두 모이면 같이 출발"하는 방식으로 돌아간다.
//
// 지켜야 할 것 (CLAUDE.md 4번): 결과물 씬은 git에 올리지 않는다 (Scenes/Regions/*.unity는 이미 .gitignore).
//   씬 GUID는 고정 값. "저장할까요?" 창을 띄우지 않는다. Play 중에는 만들지 않는다.
// 만든 뒤 Console(콘솔)에서 확인할 것: "남은 겹침 0곳", "길 막힘 0곳", "구멍 있는 메시 0종",
//   "[지역 점검] ... 0곳", "남은 떠 있는 물체 0곳", "[면 방향 검사] ... 0종".
// =============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class WideExpeditionBuilder
{
    private const string SceneFolder = "Assets/_Project/Scenes/Regions";
    private const string ScenePath = SceneFolder + "/Expedition_Wide.unity";
    private const string SceneGuid = "7b2c9e4d1a8f4c6e9d3b5a7c1e8f2a46"; // 바꾸지 않는다

    // 지역 i는 x = 1000 * (i + 1), 캠프 k(= 지역 k 뒤)는 x = 1000 * (k + 1), z = -700. 서로 700m 넘게 떨어져 안개 너머로도 보이지 않는다.
    private const float Spacing = 1000f;
    private const float CampZ = -700f;

    // 분위기 번호 (looks 배열 순서) = 지역 번호
    private const int LookCanyon = 0;
    private const int LookCave = 1;
    private const int LookDungeon = 2;
    private const int LookRuins = 3;

    // 지역 하나를 만든 뒤 기억해 둘 것
    private class PlacedRegion
    {
        public Transform holder;                                // 지역 묶음 (RunDirector가 켜고 끈다)
        public WideInteriorSceneBuilder.WideRegion wide;        // 옮긴 뒤의 세계 좌표로 고쳐진 결과
        public TestMapMaterials materials;
        public Vector3 offset;
    }

    [MenuItem("Mirage Crew/Build Wide Expedition (넓은 원정 맵 4지역)", priority = 3)]
    public static void Build()
    {
        if (EditorPlayModeGuard.RefuseWhilePlaying()) return; // Play 중이면 만들지 않고 안내만 (NewScene 오류 방지)
        if (!TestMapBuilder.IsOnlyGeneratedSceneOpen(ScenePath) && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        EditorAssetUtility.EnsureFolder(SceneFolder);
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Transform world = new GameObject("World").transform;

        TestMapMaterials canyonMaterials = TestMapMaterials.CreateOrLoad(RegionStyle.Canyon);
        TestMapMaterials caveMaterials = TestMapMaterials.CreateOrLoad(RegionStyle.Cave);
        TestMapMaterials dungeonMaterials = TestMapMaterials.CreateOrLoad(RegionStyle.Dungeon);
        TestMapMaterials ruinsMaterials = TestMapMaterials.CreateOrLoad(RegionStyle.Ruins);

        // ------------------------------------------------ 1) 지역 네 개: 원점에서 만들고 점검한 뒤 제자리로 옮긴다
        TrapEffectsSetup.Build(); // 함정이 터질 때의 흙먼지·파편·소리 (씬에 하나)
        new GameObject("TrapDebugLabels").AddComponent<TrapDebugLabels>(); // F10: 함정 이름표 (개발용)

        PlacedRegion canyon = BuildRegion(world, "Region1_WideCanyon", 0, canyonMaterials, false, holder =>
        {
            WideCanyonRegionBuilder.Result built = WideCanyonRegionBuilder.Build(holder, canyonMaterials, WideCanyonRegionBuilder.DefaultSeed);
            return new WideInteriorSceneBuilder.WideRegion
            {
                region = built.region,
                chestPositions = built.chestPositions,
                chestYaws = built.chestYaws,
                relicPositions = built.relicPositions,
                relicDeliveryCenter = built.relicDeliveryCenter,
                routes = built.routes,
                heatRoute = WideCanyonLayout.MainPath,
                indoor = false,
            };
        });
        // 출구 굴 통로 상자는 협곡 빌더가 만든 뒤 지역과 같이 옮겨진다 (옮겨도 Transform은 그대로다)
        Transform canyonExitTrigger = WideCanyonRegionBuilder.LastExitPassageTrigger;

        PlacedRegion cave = BuildRegion(world, "Region2_WideCave", 1, caveMaterials, true, holder =>
        {
            WideCaveRegionBuilder.Result built = WideCaveRegionBuilder.Build(holder, caveMaterials, WideCaveRegionBuilder.DefaultSeed);
            return new WideInteriorSceneBuilder.WideRegion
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

        PlacedRegion dungeon = BuildRegion(world, "Region3_WideDungeon", 2, dungeonMaterials, true, holder =>
        {
            WideDungeonRegionBuilder.Result built = WideDungeonRegionBuilder.Build(holder, Vector3.zero, dungeonMaterials, WideDungeonRegionBuilder.DefaultSeed);
            return new WideInteriorSceneBuilder.WideRegion
            {
                region = built.region,
                chestPositions = built.chestPositions,
                chestYaws = built.chestYaws,
                relicDeliveryCenter = built.region.entrance,
                routes = built.routes,
                heatRoute = built.routes[0].points,
                indoor = true,
            };
        });

        PlacedRegion ruins = BuildRegion(world, "Region4_WideRuins", 3, ruinsMaterials, false, holder =>
        {
            WideRuinsRegionBuilder.Result built = WideRuinsRegionBuilder.Build(holder, ruinsMaterials, WideRuinsRegionBuilder.DefaultSeed);
            return new WideInteriorSceneBuilder.WideRegion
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
        PlacedRegion[] regions = { canyon, cave, dungeon, ruins };

        // ------------------------------------------------ 2) 캠프 세 곳 (지역 뒤마다). 항상 켜 둔다 (지역 묶음 밖)
        ExpeditionCampSiteBuilder camp1 = new ExpeditionCampSiteBuilder(canyonMaterials, CampOrigin(0), 101);
        camp1.Build(world, "Camp1");
        ExpeditionCampSiteBuilder camp2 = new ExpeditionCampSiteBuilder(canyonMaterials, CampOrigin(1), 202);
        camp2.Build(world, "Camp2");
        ExpeditionCampSiteBuilder camp3 = new ExpeditionCampSiteBuilder(ruinsMaterials, CampOrigin(2), 303);
        camp3.Build(world, "Camp3");
        ExpeditionCampSiteBuilder[] camps = { camp1, camp2, camp3 };

        // ------------------------------------------------ 3) 환각: 모든 진짜 함정 + 지역마다의 후보 자리
        List<Trap> traps = new List<Trap>();
        List<int> trapRegions = new List<int>();
        for (int i = 0; i < regions.Length; i++)
        {
            ExpeditionMapBuilder.AddTraps(traps, trapRegions, regions[i].wide.region.traps, i);
        }
        TestMapBuilder.BuildHallucinationSystem(canyonMaterials, traps.ToArray(), canyon.wide.region.fakeTrapSpots, canyon.wide.region.fakeTreasureSpots);
        HallucinationAuthority hallucination = Object.FindFirstObjectByType<HallucinationAuthority>();
        Transform[][] fakeTrapSpots = new Transform[regions.Length][];
        Transform[][] fakeTreasureSpots = new Transform[regions.Length][];
        Transform[][] fakeFenceSpots = new Transform[regions.Length][];
        for (int i = 0; i < regions.Length; i++)
        {
            fakeTrapSpots[i] = regions[i].wide.region.fakeTrapSpots;
            fakeTreasureSpots[i] = regions[i].wide.region.fakeTreasureSpots;
            fakeFenceSpots[i] = new Transform[0]; // 환각 울타리는 넓은 지역에 아직 없다
        }
        ExpeditionMapBuilder.SetRegionHallucinationData(hallucination, trapRegions, fakeTrapSpots, fakeTreasureSpots, fakeFenceSpots);
        ExpeditionMapBuilder.ConnectRuinsPuzzles(hallucination);

        // ------------------------------------------------ 4) 플레이어 (1인칭): 시작 캠프에서 본길(북쪽)을 보고 선다
        Vector3 startCampPoint = canyon.wide.region.entrance;
        Transform spawnPoint = TestMapBuilder.CreateSpawnPoint(startCampPoint + Vector3.up * 1.1f);
        GameObject player = TestMapBuilder.CreatePlayer(spawnPoint);
        Vector2 firstLeg = WideCanyonLayout.MainPath[1] - WideCanyonLayout.MainPath[0];
        player.transform.rotation = Quaternion.LookRotation(new Vector3(firstLeg.x, 0f, firstLeg.y).normalized, Vector3.up);
        TestMapBuilder.SetupCamera(player.transform);
        RegionTestSceneBuilder.AddLantern(player.transform);
        player.AddComponent<PlayerWeightPusher>(); // 유적 퍼즐의 미는 돌 (몸으로 밀기)

        RegionLookSwitcher.RegionLook[] looks =
        {
            canyon.wide.region.look,
            cave.wide.region.look,
            dungeon.wide.region.look,
            ruins.wide.region.look,
        };
        InstancedGrassRenderer canyonGrass = canyon.holder.GetComponentInChildren<InstancedGrassRenderer>(true);
        RegionLookSwitcher lookSwitcher = RegionLightingSetup.CreateSwitcher(Camera.main, TestMapBuilder.FindSun(), looks, LookCanyon, canyonGrass);

        // ------------------------------------------------ 5) HUD, 맞았을 때 효과, 매달림 자세, 화면 암전 장막
        Transform hud = TestMapBuilder.CreateHud(player);
        DamageFeedbackBuilder.Build(player, Camera.main, hud);
        player.transform.Find("Visual").gameObject.AddComponent<CharacterHangPose>();
        ScreenFader fader = ExpeditionMapBuilder.CreateScreenFader(hud);

        // ------------------------------------------------ 6) 보상: 네 지역의 보물·상자·유물을 한 번에 (서버 역할은 씬에 하나)
        List<TreasurePickup> treasures = new List<TreasurePickup>();
        List<LootKind> kinds = new List<LootKind>();
        List<Vector2> chestPositions = new List<Vector2>();
        List<float> chestYaws = new List<float>();
        List<Vector2> relicPositions = new List<Vector2>();
        for (int i = 0; i < regions.Length; i++)
        {
            RegionBuildResult region = regions[i].wide.region;
            ExpeditionMapBuilder.AddTreasures(treasures, kinds, region.treasures, region.treasureKinds);
            chestPositions.AddRange(regions[i].wide.chestPositions);
            chestYaws.AddRange(regions[i].wide.chestYaws);
            relicPositions.AddRange(regions[i].wide.relicPositions);
        }
        RewardSystemBuilder.RewardSiteLayout sites = new RewardSystemBuilder.RewardSiteLayout
        {
            campCenter = camp1.GatherCenter,
            chestPositions = chestPositions.ToArray(),
            chestYaws = chestYaws.ToArray(),
            relicPositions = relicPositions.ToArray(),
            buildRelicMat = false, // 유물은 시작 캠프가 아니라 다음 캠프로 나른다 (RunDirector가 캠프를 바꾼다)
            groundHeight = (x, z) => HeightAt(regions, x, z),
        };
        RewardSystemBuilder.Build(canyonMaterials, world, player, hud, treasures.ToArray(), kinds.ToArray(), sites);
        RewardAuthority rewards = Object.FindFirstObjectByType<RewardAuthority>();

        // 가방(Tab 창)·랜턴 들기·던지는 돌 (모든 맵 공통 시스템). 넓은 지역에는 아직 몬스터가 없다 (LATER.md)
        SharedPlayerKitBuilder.BuildForMapWithoutMonsters(canyonMaterials, world, player, hud, startCampPoint);

        // 캠프 활동 (모닥불 쉬기, 지도 탁자, 보급 상자, 기록 돌) + 추방 투표 돌판
        CampActivityBuilder.Build(world, camps, new[] { "Camp1", "Camp2", "Camp3" },
            new[] { canyonMaterials, canyonMaterials, ruinsMaterials }, player, hud, rewards);
        ExileVoteBuilder.AttachVoteStones(world);

        // 시작 캠프의 깃대를 "원정대 깃발"로 쓴다: 여럿이 할 때 여기서 E로 출발 준비를 한다 (AddDepartReadySpots가 이름으로 찾는다)
        RenameStartCampFlag(canyon.holder);

        // ------------------------------------------------ 7) 자동 검사 (원정 맵과 같은 순서): 지역은 옮기기 전에 따로 점검했다
        PropPhysicsSettle.Run(world, "WideExpeditionBuilder");
        OverlapCheck.Run(world);
        List<ProtectedZoneCheck.Route> protectedRoutes = new List<ProtectedZoneCheck.Route>();
        for (int i = 0; i < regions.Length; i++)
        {
            protectedRoutes.AddRange(regions[i].wide.routes);
        }
        protectedRoutes.AddRange(camp1.ProtectedRoutes("캠프 1"));
        protectedRoutes.AddRange(camp2.ProtectedRoutes("캠프 2"));
        protectedRoutes.AddRange(camp3.ProtectedRoutes("캠프 3"));
        ProtectedZoneCheck.Run(world, protectedRoutes);
        MeshHoleCheck.Run(world);
        FaceDirectionCheck.Run(world);   // 앞면이 안쪽을 보는(투명해 보이는) 메시 찾기
        FloatingObjectCheck.Run(world);  // 공중에 뜬 물체 0곳 확인
        HeadroomCheck.Run(world);        // 걷는 바닥 위 덮개가 대원 키보다 낮은 곳 0곳 확인
        TrapPlacementCheck.Run(world);   // 함정이 열린 땅에 덩그러니 있지 않은지
        List<Transform> lootSpots = new List<Transform>();
        foreach (TreasurePickup treasure in treasures)
        {
            lootSpots.Add(treasure.transform);
        }
        for (int i = 0; i < regions.Length; i++)
        {
            lootSpots.AddRange(regions[i].wide.region.fakeTreasureSpots);
        }
        PlacementCheck.SettleAll(lootSpots);

        // ------------------------------------------------ 8) 통로 (암전 + 순간이동 + 분위기 바꾸기)
        // 협곡 출구 굴 → 캠프 1 → (캠프 북쪽 굴) → 동굴 사다리 아래 → 동굴 출구 사다리 위 → 캠프 2 → 던전 시작 방
        // → 던전 출구 → 캠프 3 → 유적 시작 캠프. 도착 자리는 각 지역의 "입구"에서 본길 방향을 본다.
        Transform caveArrival = CreateRegionArrival(world, "CaveArrival", cave);
        Transform dungeonArrival = CreateRegionArrival(world, "DungeonArrival", dungeon);
        Transform ruinsArrival = CreateRegionArrival(world, "RuinsArrival", ruins);
        Transform caveExitTrigger = ExpeditionMapBuilder.CreateExitTrigger(cave.holder, "CaveExitPassage", cave.wide.region.exit);
        Transform dungeonExitTrigger = ExpeditionMapBuilder.CreateExitTrigger(dungeon.holder, "DungeonExitPassage", dungeon.wide.region.exit, 1f);

        if (canyonExitTrigger == null)
        {
            Debug.LogError("[넓은 원정 맵] 협곡 출구 굴의 통로 상자를 찾지 못했습니다. 협곡에서 캠프 1로 건너가지 못합니다.");
        }
        else
        {
            ExpeditionMapBuilder.ConnectPassage(canyonExitTrigger, camp1.ArrivalPoint, LookCanyon, lookSwitcher, fader);
        }
        ExpeditionMapBuilder.ConnectPassage(camp1.PassageTrigger, caveArrival, LookCave, lookSwitcher, fader);
        // 지역으로 들어가는 통로는 도착하면 "지역 N에 들어갔다"고 알린다 (사람마다 따로 넘나드는 규칙의 문 판정용)
        SetRegionIndexOnArrival(camp1.PassageTrigger, 1);
        ExpeditionMapBuilder.ConnectPassage(caveExitTrigger, camp2.ArrivalPoint, LookCanyon, lookSwitcher, fader);
        ExpeditionMapBuilder.ConnectPassage(camp2.PassageTrigger, dungeonArrival, LookDungeon, lookSwitcher, fader);
        SetRegionIndexOnArrival(camp2.PassageTrigger, 2);
        ExpeditionMapBuilder.ConnectPassage(dungeonExitTrigger, camp3.ArrivalPoint, LookRuins, lookSwitcher, fader);
        ExpeditionMapBuilder.ConnectPassage(camp3.PassageTrigger, ruinsArrival, LookRuins, lookSwitcher, fader);
        SetRegionIndexOnArrival(camp3.PassageTrigger, 3);

        // ------------------------------------------------ 9) 모이는 곳 다섯 개와 판 진행
        Vector2 startCampCenter = WideCanyonLayout.StartCamp + new Vector2(-5f, 0f); // 깃발·모닥불 가운데쯤 (6m 안에 둘 다 들어온다)
        Vector3 startGather = new Vector3(startCampCenter.x + canyon.offset.x, canyon.wide.region.groundHeight(startCampCenter.x + canyon.offset.x, startCampCenter.y), startCampCenter.y);
        RunWaypoint[] waypoints =
        {
            ExpeditionMapBuilder.CreateWaypoint(world, "Waypoint0_StartCamp", startGather, null, spawnPoint, "run.place.start"),
            ExpeditionMapBuilder.CreateWaypoint(world, "Waypoint1_Camp1", camp1.GatherCenter, null, caveArrival, "run.place.camp1"),
            ExpeditionMapBuilder.CreateWaypoint(world, "Waypoint2_Camp2", camp2.GatherCenter, null, dungeonArrival, "run.place.camp2"),
            ExpeditionMapBuilder.CreateWaypoint(world, "Waypoint3_Camp3", camp3.GatherCenter, null, ruinsArrival, "run.place.camp3"),
            ExpeditionMapBuilder.CreateWaypoint(world, "Waypoint4_Exit", ruins.wide.region.exit, null, ruinsArrival, "run.place.exit"),
        };
        ExpeditionMapBuilder.BuildExitBeacon(ruins.holder, ruinsMaterials, ruins.wide.region.exit);

        GameObject directorObject = new GameObject("RunDirector");
        RunDirector director = directorObject.AddComponent<RunDirector>();
        EditorAssetUtility.SetReferenceArray(director, "waypoints", waypoints);
        EditorAssetUtility.SetReferenceArray(director, "regionRoots",
            new[] { canyon.holder.gameObject, cave.holder.gameObject, dungeon.holder.gameObject, ruins.holder.gameObject });
        ExpeditionMapBuilder.SetIntArray(director, "regionLookIndices", new[] { LookCanyon, LookCave, LookDungeon, LookRuins });
        EditorAssetUtility.SetReference(director, "localPlayer", player.GetComponent<PlayerMovement>());
        EditorAssetUtility.SetReference(director, "localHealth", player.GetComponent<PlayerHealth>());
        EditorAssetUtility.SetReference(director, "hallucination", hallucination);
        EditorAssetUtility.SetReference(director, "rewards", rewards);
        EditorAssetUtility.SetReference(director, "lookSwitcher", lookSwitcher);
        // 사람마다 따로 지역을 넘나든다 (한 지역 앞까지만 자유, 문 앞 3분 뒤 자동 풀림). 문제가 생기면 이 스위치만 끄면 예전 방식이다.
        SerializedObject directorSerialized = new SerializedObject(director);
        directorSerialized.FindProperty("individualRegionMovement").boolValue = true;
        directorSerialized.ApplyModifiedPropertiesWithoutUndo();
        ExpeditionMapBuilder.BuildRouteGuide(hud, director, rewards);

        // 캠프 출구 매듭 울타리는 그 캠프에서 출발해야 풀 수 있다
        List<FenceGimmick> fences = new List<FenceGimmick> { camp1.ForwardFence, camp2.ForwardFence, camp3.ForwardFence };
        EditorAssetUtility.SetReference(camp1.ForwardFence, "lockedByWaypoint", waypoints[1]);
        EditorAssetUtility.SetReference(camp2.ForwardFence, "lockedByWaypoint", waypoints[2]);
        EditorAssetUtility.SetReference(camp3.ForwardFence, "lockedByWaypoint", waypoints[3]);
        ExpeditionMapBuilder.AddDepartReadySpots(world, waypoints, director, player);
        FenceDirector fenceDirector = new GameObject("FenceDirector").AddComponent<FenceDirector>();
        EditorAssetUtility.SetReferenceArray(fenceDirector, "fences", fences.ToArray());
        EditorAssetUtility.SetReference(fenceDirector, "run", director);

        ExpeditionMapBuilder.BuildRunStatusHud(hud, director);

        // ------------------------------------------------ 10) 멀티플레이 틀, Esc 옵션 메뉴, 글꼴
        NetworkSetupBuilder.Build(hud);
        OptionsMenuBuilder.Build(hud);
        WideSceneSetup.AddMainMenuGate(); // 맵을 직접 열어 Play해도 메인화면부터 시작
        HudStyle.ApplyFontToAll(hud);

        AssetDatabase.SaveAssets();
        TestMapBuilder.EnsureSceneMetaWithFixedGuid(ScenePath, SceneGuid);
        EditorSceneManager.SaveScene(scene, ScenePath);
        WideSceneSetup.RegisterInBuildSettings(ScenePath);
        Debug.Log("[넓은 원정 맵] 4지역 원정 씬을 만들었습니다: " + ScenePath + "  Play 버튼을 눌러 보세요.");
    }

    // ---------------------------------------------------------------- 지역 하나 만들기

    private static Vector3 CampOrigin(int campNumber)
    {
        return new Vector3(Spacing * (campNumber + 1), 0f, CampZ);
    }

    // 통로 상자의 RegionPassage에 "도착하면 알릴 지역 번호"를 적는다 (사람마다 따로 넘나드는 규칙이 듣는다)
    private static void SetRegionIndexOnArrival(Transform trigger, int regionIndex)
    {
        RegionPassage passage = trigger.GetComponent<RegionPassage>();
        SerializedObject serialized = new SerializedObject(passage);
        serialized.FindProperty("regionIndexOnArrival").intValue = regionIndex;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // 지역 하나를 원점에서 만들고, 지역 점검을 한 뒤, 제자리로 옮긴다.
    private static PlacedRegion BuildRegion(Transform world, string label, int index, TestMapMaterials materials, bool indoor,
        System.Func<Transform, WideInteriorSceneBuilder.WideRegion> make)
    {
        RegionMeshKit.ResetCache();
        OrganicMeshKit.ResetCache();
        Transform holder = ExpeditionMapBuilder.CreateGroup(world, label);
        WideInteriorSceneBuilder.WideRegion wide = make(holder);
        Physics.SyncTransforms();

        // 옮기기 전에 지역 하나씩 점검한다 (이 점검들은 지역 안 좌표를 쓰고, 동굴 점검은 방금 만든 굴 정보(CaveTunnelKit.Current)가 필요하다)
        RegionSanityCheck.Run(wide.region, label);
        CaveTunnelKit.Current = null; // 다음 지역 점검이 옛 굴을 세지 않게
        if (indoor)
        {
            RegionMaterialCheck.Run(wide.region.root);
            // 카메라 하나를 여러 지역이 같이 써서 그리는 거리는 줄이지 않는다 (정적 배칭 표시만 한다)
            WideInteriorSceneBuilder.ApplyIndoorPerformance(wide.region, false);
        }

        PlacedRegion placed = new PlacedRegion
        {
            holder = holder,
            wide = wide,
            materials = materials,
            offset = new Vector3(Spacing * (index + 1), 0f, 0f),
        };
        MoveRegion(placed);
        return placed;
    }

    // 지역 묶음을 통째로 옮기고, 옮겨도 따라오지 않는 값(풀 행렬, 입구·출구 좌표, 상자·유물 자리, 길 검사 길)을 같이 고친다.
    private static void MoveRegion(PlacedRegion placed)
    {
        Vector3 offset = placed.offset;
        Vector2 offset2 = new Vector2(offset.x, offset.z);
        WideInteriorSceneBuilder.WideRegion wide = placed.wide;
        RegionBuildResult region = wide.region;

        placed.holder.position += offset;
        InstancedGrassRenderer[] grasses = placed.holder.GetComponentsInChildren<InstancedGrassRenderer>(true);
        for (int i = 0; i < grasses.Length; i++)
        {
            grasses[i].TranslateAll(offset);
        }

        region.entrance += offset;
        region.exit += offset;
        region.returnExit += offset;
        wide.relicDeliveryCenter += offset;
        if (region.groundHeight != null)
        {
            // 지역 안 좌표를 쓰는 땅 높이 공식을 옮긴 자리의 좌표로도 쓸 수 있게 감싼다.
            System.Func<float, float, float> original = region.groundHeight;
            region.groundHeight = (x, z) => original(x - offset.x, z - offset.z) + offset.y;
        }
        for (int i = 0; i < wide.chestPositions.Length; i++)
        {
            wide.chestPositions[i] += offset2;
        }
        for (int i = 0; i < wide.relicPositions.Length; i++)
        {
            wide.relicPositions[i] += offset2;
        }
        for (int r = 0; r < wide.routes.Count; r++)
        {
            ProtectedZoneCheck.Route route = wide.routes[r];
            Vector2[] shifted = new Vector2[route.points.Length];
            for (int k = 0; k < shifted.Length; k++)
            {
                shifted[k] = route.points[k] + offset2;
            }
            route.points = shifted;
            wide.routes[r] = route;
        }
        Physics.SyncTransforms(); // 옮긴 충돌체를 다음 광선 검사가 바로 쓰게
    }

    // 이 (x, z)가 속한 지역의 땅 높이. 지역은 x로 구분한다 (지역 i는 x = 1000 * (i + 1) 근처).
    private static float HeightAt(PlacedRegion[] regions, float x, float z)
    {
        int index = Mathf.Clamp(Mathf.RoundToInt(x / Spacing) - 1, 0, regions.Length - 1);
        System.Func<float, float, float> height = regions[index].wide.region.groundHeight;
        return height != null ? height(x, z) : 0f;
    }

    // 지역에 건너와 서는 자리: 지역 입구에서 본길 쪽을 본다.
    private static Transform CreateRegionArrival(Transform world, string name, PlacedRegion region)
    {
        Vector2[] route = region.wide.heatRoute;
        Vector3 inward = Vector3.forward;
        if (route != null && route.Length > 1)
        {
            Vector2 d = route[1] - route[0];
            if (d.sqrMagnitude > 0.01f)
            {
                inward = new Vector3(d.x, 0f, d.y);
            }
        }
        Vector3 entrance = region.wide.region.entrance;
        return ExpeditionMapBuilder.CreateArrival(world, name, entrance, entrance + inward.normalized * 10f);
    }

    // 시작 캠프의 깃대(FlagPole)를 "CrewFlag"로 바꿔 부른다 (출발 준비 자리가 이 이름으로 깃발을 찾는다).
    private static void RenameStartCampFlag(Transform canyonHolder)
    {
        Transform[] all = canyonHolder.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].name == "FlagPole" && all[i].parent != null && all[i].parent.name == "StartCamp")
            {
                all[i].name = "CrewFlag";
                return;
            }
        }
        Debug.LogWarning("[넓은 원정 맵] 시작 캠프 깃대를 찾지 못했습니다. 여럿이 할 때 시작 캠프에서 출발 준비를 할 수 없습니다.");
    }
}
