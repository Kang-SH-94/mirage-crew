// =============================================================================
// ExpeditionMapBuilder.cs  (에디터 전용)
// 역할: 처음부터 끝까지 약 15분 동안 실제로 놀 수 있는 "원정 맵" 씬을 만드는 메뉴.
//       유니티 위쪽 메뉴 "Mirage Crew → Build Expedition Map (15분 원정 맵)"을 누르면
//       Assets/_Project/Scenes/Expedition.unity 가 생기고 열린다.
//
// 한 판의 길 (기획: 15분 플레이 맵 레벨 계획 문서):
//   시작 캠프 ─(지역 1: 황혼 협곡)→ 바위 틈 → 중간 캠프 1 ─ 동굴 입구 →
//   (지역 2: 어두운 동굴 → 사다리 → 지하 던전) → 계단 → 중간 캠프 2 ─ 숲길 →
//   (지역 3: 숲속 유적, 발판 문 퍼즐·가면 퍼즐) → 탈출구 → 결과 화면
//   - 캠프마다 모두 모이면 10초 뒤 출발 (문이 열린다). 판정은 혼자 하기·방장 PC 코드(RunDirector)가 한다.
//   - 지역에 들어갈 때마다 환각을 새로 정한다 (지역마다 걸리는 사람이 바뀐다).
//   - 지역과 캠프는 한 씬 안에서 멀리 떨어져 있고, 동굴 입구·사다리·계단 같은 "통로"에서 짧은 암전으로 건너간다.
//     지나간 지역은 꺼서(SetActive) 그리는 비용을 없앤다. (지역을 따로 불러오는 방식은 LATER.md)
//
// 지켜야 할 것 (CLAUDE.md 4번):
//   - 만든 씬은 결과물이라 git에 올리지 않는다 (.gitignore: Scenes/Expedition.unity).
//   - 씬 GUID는 아래 고정 값을 쓴다. "저장할까요?" 창을 띄우지 않는다.
//   - 빌드 설정(Build Settings) 맨 뒤에 넣는다. 멀티플레이(Netcode)는 빌드 설정에 있는 씬만 쓸 수 있다.
//     빌드 설정 파일(ProjectSettings/EditorBuildSettings.asset)은 PC마다 이 메뉴가 채우므로 git에 올리지 않는다 (.gitignore).
// =============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class ExpeditionMapBuilder
{
    private const string ScenePath = "Assets/_Project/Scenes/Expedition.unity";
    private const string SceneGuid = "50bb749db686456588ef559bbde519ab"; // 바꾸지 않는다

    // ---- 지역·캠프 기준점 (월드). 서로 200m 넘게 떨어뜨려 안개 너머로 보이지 않게 한다 ----
    private static readonly Vector3 Camp1Origin = new Vector3(0f, 0f, 240f);
    private static readonly Vector3 CaveOrigin = new Vector3(260f, 0f, 0f);
    private static readonly Vector3 DungeonOrigin = new Vector3(260f, 0f, 200f);
    private static readonly Vector3 Camp2Origin = new Vector3(520f, 0f, 240f);
    private static readonly Vector3 RuinsOrigin = new Vector3(520f, 0f, 0f);

    // ---- 지역 1(협곡) 안에 더 놓는 것 ----
    private static readonly Vector2 TowerPosition = new Vector2(-25f, -3f);   // 망루: 협곡 절벽 가까이, 서쪽 들판
    private static readonly Vector2 CanyonExitPosition = new Vector2(-9f, 31f); // 길 끝 (북서쪽 숲 너머 바위 틈)

    // 울타리 기믹 자리 (협곡). CLAUDE.md 11번: 막는 물체는 여는 법이 보여야 하고, 협동 기믹은 혼자 하기에선 생기지 않는다.
    //   무거운 울타리: 밧줄 다리 남쪽 머리 바로 앞. 양옆이 협곡이라 돌아갈 수 없다. 둘이 같이 들어야 열린다 (혼자면 쓰러져 있음)
    //   썩은 울타리: 길에서 조금 떨어진 낡은 울타리 두 개. 부수면 나무 조각(모닥불 땔감)을 얻는다. 길을 막지 않는다
    //   환각 울타리 자리: 길 위. 환각에 걸린 사람에게만 매듭 울타리가 보인다 (몸이 닿으면 사라진다)
    private static readonly Vector2 HeavyFencePosition = new Vector2(0f, 0.9f);
    private static readonly Vector2[] BreakableFencePositions = { new Vector2(6f, -12f), new Vector2(-7.5f, 16.5f) };
    private static readonly float[] BreakableFenceYaws = { 90f, 20f };
    private static readonly Vector2[] PhantomFencePositions = { new Vector2(-0.8f, -8.6f), new Vector2(-2.5f, 19.5f) };
    private static readonly float[] PhantomFenceYaws = { 188f, 151f }; // 길 방향 + 180 (다가오는 쪽을 본다)
    private const int PhantomFencePoolSize = 2;

    // 협동 석상 (둘이 양쪽 막대 끝을 잡아야 들리는 값비싼 석상. 혼자 하기에서는 CoopCarryDirector가 꺼 버린다).
    //   석상: 북쪽 길 옆 (썩은 울타리 곁, 정리된 자리). 내려놓는 자리: 시작 캠프 옆 빈터. 다리를 건너 날라야 한다.
    //   (땅 모양은 Unity에서 직접 확인이 필요하다: 석상 자리와 내려놓는 자리가 평평한지)
    private static readonly Vector2 CoopStatuePosition = new Vector2(-12.5f, 19f);
    private const float CoopStatueYaw = 70f;
    private static readonly Vector2 CoopDeliveryPosition = TestMapLayout.CampCenter + new Vector2(-8f, 5f);
    private const float CoopDeliveryRadius = 3.5f;

    // 분위기 번호 (looks 배열 순서)
    private const int LookCanyon = 0;
    private const int LookCave = 1;
    private const int LookDungeon = 2;
    private const int LookRuins = 3;

    [MenuItem("Mirage Crew/Build Expedition Map (15분 원정 맵)", priority = 2)]
    public static void Build()
    {
        if (EditorPlayModeGuard.RefuseWhilePlaying()) return; // Play 중이면 만들지 않고 안내만 (NewScene 오류 방지)
        // 길 끝 굴 밑 땅을 판다 (테스트 맵에는 없는 굴이라 원정 맵을 만드는 동안만 켠다)
        TestMapLayout.CarveCanyonExitTunnel = true;
        if (!TestMapBuilder.IsOnlyGeneratedSceneOpen(ScenePath) && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        RegionMeshKit.ResetCache();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Transform world = new GameObject("World").transform;

        // ------------------------------------------------ 1) 지역 1: 황혼 협곡 (테스트 맵 땅 + 망루 + 길 끝 통로)
        TestMapMaterials canyonMaterials = TestMapMaterials.CreateOrLoad(RegionStyle.Canyon);
        Transform canyonRoot = CreateGroup(world, "Region1_Canyon");
        List<NatureDecorator.ClearSpot> extraClear = new List<NatureDecorator.ClearSpot>
        {
            new NatureDecorator.ClearSpot(TowerPosition, 3.5f),
            new NatureDecorator.ClearSpot(CanyonExitPosition, 9f),
            new NatureDecorator.ClearSpot(HeavyFencePosition, 3f),
            new NatureDecorator.ClearSpot(BreakableFencePositions[0], 2.2f),
            new NatureDecorator.ClearSpot(BreakableFencePositions[1], 2.2f),
            new NatureDecorator.ClearSpot(PhantomFencePositions[0], 2f),
            new NatureDecorator.ClearSpot(PhantomFencePositions[1], 2f),
            new NatureDecorator.ClearSpot(CoopStatuePosition, 3.5f),
            new NatureDecorator.ClearSpot(CoopDeliveryPosition, CoopDeliveryRadius + 1.5f),
        };
        TestMapBuilder.OutdoorRegionParts canyon = TestMapBuilder.BuildOutdoorRegion(canyonRoot, canyonMaterials, extraClear);
        Vector3 towerTop = LookoutTowerBuilder.Build(canyonRoot, canyonMaterials, TowerPosition,
            TestMapLayout.GetSurfaceHeight(TowerPosition.x, TowerPosition.y), 0f);
        TreasurePickup towerTreasure = CreateTreasure(canyonRoot, canyonMaterials, LootKind.IdolFragment, "Treasure_Tower", towerTop);
        Transform canyonExitTrigger = BuildCanyonExit(canyonRoot, canyonMaterials);
        List<FenceGimmick> fences = new List<FenceGimmick>();
        BuildCanyonFences(canyonRoot, canyonMaterials, fences);
        Transform[] canyonFenceSpots = CreateFenceSpots(canyonRoot);
        Transform coopGroup = CreateGroup(canyonRoot, "CoopCarry");
        CoopStatue coopStatue = CoopStatueBuilder.BuildStatue(coopGroup, "CoopStatue", Ground(CoopStatuePosition), CoopStatueYaw, canyonMaterials);
        Transform coopDelivery = CoopStatueBuilder.BuildDeliverySpot(coopGroup, "CoopDeliverySpot", CoopDeliveryPosition, CoopDeliveryRadius, canyonMaterials);

        // ------------------------------------------------ 2) 중간 캠프 1 (협곡 분위기, 북쪽 길 끝 = 동굴 입구)
        ExpeditionCampSiteBuilder camp1 = new ExpeditionCampSiteBuilder(canyonMaterials, Camp1Origin, 101);
        camp1.Build(world, "Camp1");

        // ------------------------------------------------ 3) 지역 2: 지하 (동굴 + 던전, 환각은 한 번)
        Transform undergroundRoot = CreateGroup(world, "Region2_Underground");
        RegionBuildResult cave = RegionContentBuilder.Build(RegionStyle.Cave, undergroundRoot, CaveOrigin);
        RegionBuildResult dungeon = RegionContentBuilder.Build(RegionStyle.Dungeon, undergroundRoot, DungeonOrigin);

        // ------------------------------------------------ 4) 중간 캠프 2 (숲 분위기) + 지역 3: 숲속 유적
        TestMapMaterials ruinsMaterials = TestMapMaterials.CreateOrLoad(RegionStyle.Ruins);
        ExpeditionCampSiteBuilder camp2 = new ExpeditionCampSiteBuilder(ruinsMaterials, Camp2Origin, 202);
        camp2.Build(world, "Camp2");
        fences.Add(camp1.ForwardFence);
        fences.Add(camp2.ForwardFence);
        Transform ruinsRoot = CreateGroup(world, "Region3_Ruins");
        RegionBuildResult ruins = RegionContentBuilder.Build(RegionStyle.Ruins, ruinsRoot, RuinsOrigin);
        if (cave == null || dungeon == null || ruins == null)
        {
            return; // 지역 빌더가 오류를 이미 알렸다
        }

        TrapEffectsSetup.Build(); // 함정이 터질 때의 흙먼지·파편·소리 (씬에 하나)
        new GameObject("TrapDebugLabels").AddComponent<TrapDebugLabels>(); // F10: 함정 이름표 (개발용)

        // ------------------------------------------------ 5) 환각: 모든 진짜 함정 + 지역마다의 후보 자리
        List<Trap> traps = new List<Trap>();
        List<int> trapRegions = new List<int>();
        AddTraps(traps, trapRegions, canyon.traps, 0);
        AddTraps(traps, trapRegions, cave.traps, 1);
        AddTraps(traps, trapRegions, dungeon.traps, 1);
        AddTraps(traps, trapRegions, ruins.traps, 2);
        TestMapBuilder.BuildHallucinationSystem(canyonMaterials, traps.ToArray(), canyon.fakeTrapSpots, canyon.fakeTreasureSpots);
        HallucinationAuthority hallucination = Object.FindFirstObjectByType<HallucinationAuthority>();
        SetRegionHallucinationData(hallucination, trapRegions,
            new[] { canyon.fakeTrapSpots, Concat(cave.fakeTrapSpots, dungeon.fakeTrapSpots), ruins.fakeTrapSpots },
            new[] { canyon.fakeTreasureSpots, Concat(cave.fakeTreasureSpots, dungeon.fakeTreasureSpots), ruins.fakeTreasureSpots },
            new[] { canyonFenceSpots, new Transform[0], new Transform[0] }); // 환각 울타리는 지금 협곡에만 (지하·유적은 길이 좁아 LATER)
        BuildPhantomFencePool(canyonMaterials);
        ConnectRuinsPuzzles(hallucination);

        // ------------------------------------------------ 6) 플레이어 (1인칭), 랜턴, 분위기 네 벌
        Vector2 spawn = TestMapLayout.CampCenter + new Vector2(1.5f, -1f);
        Transform spawnPoint = TestMapBuilder.CreateSpawnPoint(new Vector3(spawn.x, TestMapLayout.GetSurfaceHeight(spawn.x, spawn.y) + 1.1f, spawn.y));
        GameObject player = TestMapBuilder.CreatePlayer(spawnPoint);
        TestMapBuilder.SetupCamera(player.transform);
        RegionTestSceneBuilder.AddLantern(player.transform);
        player.AddComponent<PlayerWeightPusher>(); // 유적 퍼즐의 미는 돌 (몸으로 밀기)

        RegionLookSwitcher.RegionLook[] looks =
        {
            RegionLightingSetup.CreateLook(RegionStyle.Canyon, canyonMaterials),
            cave.look,
            dungeon.look,
            ruins.look,
        };
        RegionLookSwitcher lookSwitcher = RegionLightingSetup.CreateSwitcher(Camera.main, TestMapBuilder.FindSun(), looks, LookCanyon,
            Object.FindFirstObjectByType<InstancedGrassRenderer>());

        // ------------------------------------------------ 7) HUD, 맞았을 때 효과, 매달림 자세, 화면 암전 장막
        Transform hud = TestMapBuilder.CreateHud(player);
        DamageFeedbackBuilder.Build(player, Camera.main, hud);
        player.transform.Find("Visual").gameObject.AddComponent<CharacterHangPose>();
        ScreenFader fader = CreateScreenFader(hud);

        // ------------------------------------------------ 8) 보상: 네 곳의 보물 전부 + 협곡의 상자·유물
        List<TreasurePickup> treasures = new List<TreasurePickup>();
        List<LootKind> kinds = new List<LootKind>();
        AddTreasures(treasures, kinds, canyon.treasures, canyon.treasureKinds);
        treasures.Add(towerTreasure);
        kinds.Add(LootKind.IdolFragment);
        AddTreasures(treasures, kinds, cave.treasures, cave.treasureKinds);
        AddTreasures(treasures, kinds, dungeon.treasures, dungeon.treasureKinds);
        AddTreasures(treasures, kinds, ruins.treasures, ruins.treasureKinds);
        RewardSystemBuilder.RewardSiteLayout sites = RewardSystemBuilder.TestMapLayoutSites();
        sites.buildRelicMat = false; // 유물은 시작 캠프가 아니라 다음 캠프로 나른다 (RunDirector가 캠프를 바꾼다)
        RewardSystemBuilder.Build(canyonMaterials, world, player, hud, treasures.ToArray(), kinds.ToArray(), sites);

        // ------------------------------------------------ 8-2) 가방과 야영지 활동 (모닥불 쉬기, 지도 탁자, 보급 상자, 기록 돌)
        CampActivityBuilder.Build(world, new[] { camp1, camp2 }, new[] { "Camp1", "Camp2" }, new[] { canyonMaterials, ruinsMaterials },
            player, hud, Object.FindFirstObjectByType<RewardAuthority>());

        // 8-3) 몬스터: 협곡 = 여우·산양, 지하 = 빛먹이 무리, 유적 = 수호 석상·흉내 상자. 랜턴 들기·돌 던지기 도구도 같이 붙는다
        MonsterSystemBuilder.BuildForExpedition(canyonMaterials, world, player, hud,
            new[] { canyonRoot, undergroundRoot, ruinsRoot }, CaveOrigin, RuinsOrigin);

        // 8-3-1) 추방 투표: 캠프마다 있는 투표 돌판에 연결한다 (중간 야영지에서만 열린다). 상호작용 후보는 아래 이야기 소품이 다시 모은다
        ExileVoteBuilder.AttachVoteStones(world);

        // 8-4) 이야기: 앞서 온 탐험가의 기록·떨어진 가면·얼굴 없는 탐험가 (StoryPropBuilder). 겹침 검사 전에 놓아야 함께 검사된다
        StoryPropBuilder.Build(world, hud, player, BuildStorySpots(camp1, cave, dungeon, ruins));
        // 첫 판에만 나오는 글 없는 첫 장면: 금 간 가면을 들여다보다 얼굴에 쓴다 (OpeningMaskSequence)
        StoryPropBuilder.BuildOpening(hud, player);
        // 해 보며 배우는 첫 구간: 조작법을 미리 늘어놓지 않고, 처음 생긴 일에만 한 줄 안내 (FirstTimeHints)
        StoryPropBuilder.BuildFirstTimeHints(hud, player, traps.ToArray());

        // 모든 배치가 끝났으니 단단한 물체끼리 겹친 곳을 찾아 장식(바위·나무·통나무)을 치운다 (OverlapCheck).
        // 보물 자리 검사(PlacementCheck)보다 먼저 해야, 치운 바위 자리를 보물이 다시 쓸 수 있다.
        // 오크통·나무 상자 같은 소품 묶음을 물리로 한 번 떨어뜨려 바닥·이웃에 기대 멈추게 한 뒤 고정한다 (PropPhysicsSettle).
        // 겹침 검사보다 먼저 돌아야, 겹쳐 놓인 통이 지워지지 않고 서로 밀려나 자리를 잡는다.
        PropPhysicsSettle.Run(world, "ExpeditionMapBuilder");
        OverlapCheck.Run(world);
        // 길·지역 입구·사다리·기믹 앞은 보호 구역이다. 그 안의 장식(바위·나무)을 치우고,
        // 시작점부터 다음 지역 굴 안까지 사람 몸이 지나가는지 걸어 보며 검사한다 (ProtectedZoneCheck).
        // Console에 "길 막힘 0곳"이 나와야 테스트로 넘긴다.
        // 캠프 두 곳의 남북 굴 길(도착 굴 → 빈터, 매듭 문 뒤 → 떠나는 굴 안 통로)도 같이 걷는다 (지역 이동 길은 막히면 안 된다)
        List<ProtectedZoneCheck.Route> protectedRoutes = BuildProtectedRoutes();
        protectedRoutes.AddRange(camp1.ProtectedRoutes("캠프 1"));
        protectedRoutes.AddRange(camp2.ProtectedRoutes("캠프 2"));
        ProtectedZoneCheck.Run(world, protectedRoutes);
        // 실내 지역(동굴·던전)에 야외 풀·낙엽 재질이 남았는지 확인하고 장식이면 치운다 (RegionMaterialCheck)
        RegionMaterialCheck.Run(undergroundRoot);
        // 메시 자체에 뚫린 구멍(닫히지 않은 끝, 빠진 면)이 있는지 센다 (MeshHoleCheck). Console에 "구멍 있는 메시 0종"이 나와야 한다
        MeshHoleCheck.Run(world);
        FaceDirectionCheck.Run(world); // 앞면이 안쪽을 보는(투명해 보이는) 메시 찾기 (CLAUDE.md 11번)
        FloatingObjectCheck.Run(world); // 공중에 뜬 물체 0곳 확인 + 떠 있는 소품 내려 앉히기 (CLAUDE.md 11번)
        FakeDarknessCheck.Run(world); // 어둠을 검은 판·칠로 흉내 낸 곳 0곳 확인 (CLAUDE.md 11번: 어둠은 빛으로)
        HeadroomCheck.Run(world); // 걷는 바닥 위 덮개(천·지붕)가 대원 키(CrewBody)보다 낮은 곳 0곳 확인
        // 기믹을 알려 주는 모양(매듭 울타리의 큰 매듭)이 땅·암벽 속에 묻혔는지 검사한다. "묻힌 매듭 0곳"이 나와야 한다
        GimmickVisibilityCheck.Run(world);

        // 줍는 보물과 환각 보물 자리가 바위·상자·구조물 속에 묻혀 있으면 가까운 빈 땅으로 옮긴다 (PlacementCheck).
        List<Transform> lootSpots = new List<Transform>();
        foreach (TreasurePickup treasure in treasures)
        {
            lootSpots.Add(treasure.transform);
        }
        lootSpots.AddRange(canyon.fakeTreasureSpots);
        lootSpots.AddRange(cave.fakeTreasureSpots);
        lootSpots.AddRange(dungeon.fakeTreasureSpots);
        lootSpots.AddRange(ruins.fakeTreasureSpots);
        PlacementCheck.SettleAll(lootSpots);

        // ------------------------------------------------ 9) 통로 (암전 + 순간이동 + 분위기 바꾸기)
        Transform caveArrival = CreateArrival(world, "CaveArrival", cave.entrance, cave.exit);
        Transform dungeonArrival = CreateArrival(world, "DungeonArrival", dungeon.entrance, dungeon.exit);
        // 유적 도착: 캠프 2 북쪽 굴과 같은 모양의 굴에서 걸어 나온다 (돌아보면 무너진 굴 = 지나온 길)
        Vector3 ruinsInward = ruins.exit - ruins.entrance;
        float ruinsYaw = Mathf.Atan2(ruinsInward.x, ruinsInward.z) * Mathf.Rad2Deg + 180f; // 굴 안쪽 = 유적 반대쪽
        Vector3 ruinsMouthPosition = ruins.entrance - new Vector3(ruinsInward.x, 0f, ruinsInward.z).normalized * 1.5f;
        Transform ruinsArrival = PassageMouthBuilder.Build(ruinsRoot, "RuinsArrivalMouth", MouthRole.Arrival,
            ruinsMouthPosition, ruinsYaw, ruinsMaterials, ruinsMaterials.cliffRock, 4.6f, 6.5f, 6f, 31).arrivalPoint;
        ConnectPassage(canyonExitTrigger, camp1.ArrivalPoint, LookCanyon, lookSwitcher, fader);
        ConnectPassage(camp1.PassageTrigger, caveArrival, LookCave, lookSwitcher, fader);
        // 동굴 → 캠프 1 되돌아가기: 들어온 구멍의 사다리를 다시 오르면 캠프 1 북쪽 굴로 돌아간다 (2026-12-13 테스트).
        // 캠프 1은 어느 지역 묶음에도 속하지 않아(world 바로 아래) 출발 뒤에도 꺼지지 않는다.
        if (cave.hasReturn)
        {
            ConnectPassage(CreateExitTrigger(cave.root, "CaveReturnPassage", cave.returnExit), camp1.ReturnPoint, LookCanyon, lookSwitcher, fader);
        }
        ConnectPassage(CreateExitTrigger(cave.root, "CaveExitPassage", cave.exit), dungeonArrival, LookDungeon, lookSwitcher, fader);
        // 던전 → 동굴 되돌아가기: 도착 구멍의 사다리를 끝까지 내려가면 동굴 나가는 구멍 아래로 돌아간다 (2026-12-13 테스트: 이유 없이 길이 막히면 안 된다).
        if (dungeon.hasReturn && cave.hasArrivalFromNext)
        {
            Transform caveReturnArrival = CreateArrival(world, "CaveReturnArrival", cave.arrivalFromNext, cave.exit);
            ConnectPassage(CreateExitTrigger(dungeon.root, "DungeonReturnPassage", dungeon.returnExit, 1.4f, 1.2f), caveReturnArrival, LookCave, lookSwitcher, fader);
        }
        // 던전 출구: 햇빛이 드는 짧은 통로 안쪽까지 걸어 들어가야 넘어간다. 상자 깊이 1m (z 58.8~59.8).
        // (예전엔 2.4m 상자라 계단 꼭대기(z 57.5)에 발을 올리자마자 넘어갔다)
        ConnectPassage(CreateExitTrigger(dungeon.root, "DungeonExitPassage", dungeon.exit + new Vector3(0f, 0f, 0.7f), 1f), camp2.ArrivalPoint, LookRuins, lookSwitcher, fader);
        ConnectPassage(camp2.PassageTrigger, ruinsArrival, LookRuins, lookSwitcher, fader);

        // ------------------------------------------------ 10) 모이는 곳 네 개와 판 진행
        Vector2 startFire = CampBuilder.FireCenter(TestMapLayout.CampCenter);
        RunWaypoint[] waypoints =
        {
            CreateWaypoint(world, "Waypoint0_StartCamp",
                new Vector3(startFire.x, TestMapLayout.GetSurfaceHeight(startFire.x, startFire.y), startFire.y), null, spawnPoint, "run.place.start"),
            CreateWaypoint(world, "Waypoint1_Camp1", camp1.GatherCenter, null, caveArrival, "run.place.camp1"),
            CreateWaypoint(world, "Waypoint2_Camp2", camp2.GatherCenter, null, ruinsArrival, "run.place.camp2"),
            CreateWaypoint(world, "Waypoint3_Exit", ruins.exit, null, ruinsArrival, "run.place.exit"),
        };
        BuildExitBeacon(ruinsRoot, ruinsMaterials, ruins.exit);

        GameObject directorObject = new GameObject("RunDirector");
        RunDirector director = directorObject.AddComponent<RunDirector>();
        EditorAssetUtility.SetReferenceArray(director, "waypoints", waypoints);
        EditorAssetUtility.SetReferenceArray(director, "regionRoots",
            new[] { canyonRoot.gameObject, undergroundRoot.gameObject, ruinsRoot.gameObject });
        SetIntArray(director, "regionLookIndices", new[] { LookCanyon, LookCave, LookRuins });
        EditorAssetUtility.SetReference(director, "localPlayer", player.GetComponent<PlayerMovement>());
        EditorAssetUtility.SetReference(director, "localHealth", player.GetComponent<PlayerHealth>());
        EditorAssetUtility.SetReference(director, "hallucination", hallucination);
        EditorAssetUtility.SetReference(director, "rewards", Object.FindFirstObjectByType<RewardAuthority>());
        EditorAssetUtility.SetReference(director, "lookSwitcher", lookSwitcher);
        BuildRouteGuide(hud, director, Object.FindFirstObjectByType<RewardAuthority>());

        // 캠프 출구 매듭 울타리는 그 캠프에서 출발해야 풀 수 있다
        EditorAssetUtility.SetReference(camp1.ForwardFence, "lockedByWaypoint", waypoints[1]);
        EditorAssetUtility.SetReference(camp2.ForwardFence, "lockedByWaypoint", waypoints[2]);
        // 캠프 깃발에서 E로 출발 준비 (여럿일 때). 시작 캠프 + 중간 캠프 둘. 탈출구는 모이면 끝이라 없다.
        AddDepartReadySpots(world, waypoints, director, player);
        FenceDirector fenceDirector = new GameObject("FenceDirector").AddComponent<FenceDirector>();
        EditorAssetUtility.SetReferenceArray(fenceDirector, "fences", fences.ToArray());
        EditorAssetUtility.SetReference(fenceDirector, "run", director);

        // 협동 석상 관리자: 방 인원이 2명 이상일 때만 석상이 생기고, 도착 보상을 서버 장부에 더한다
        CoopCarryDirector coopDirector = new GameObject("CoopCarryDirector").AddComponent<CoopCarryDirector>();
        EditorAssetUtility.SetReferenceArray(coopDirector, "statues", new[] { coopStatue });
        EditorAssetUtility.SetReference(coopDirector, "run", director);
        EditorAssetUtility.SetReference(coopDirector, "rewards", Object.FindFirstObjectByType<RewardAuthority>());
        EditorAssetUtility.SetReference(coopDirector, "deliveryCenter", coopDelivery);

        BuildRunStatusHud(hud, director);

        // ------------------------------------------------ 11) 멀티플레이 틀, Esc 옵션 메뉴, 글꼴
        NetworkSetupBuilder.Build(hud);
        OptionsMenuBuilder.Build(hud);
        WideSceneSetup.AddMainMenuGate(); // 맵을 직접 열어 Play해도 메인화면부터 시작
        HudStyle.ApplyFontToAll(hud);

        AssetDatabase.SaveAssets();
        TestMapBuilder.EnsureSceneMetaWithFixedGuid(ScenePath, SceneGuid);
        EditorSceneManager.SaveScene(scene, ScenePath);
        WideSceneSetup.RegisterInBuildSettings(ScenePath); // 메인화면에서 불러오려면 빌드 설정에 있어야 한다
        TestMapBuilder.AppendSceneToBuildSettings(ScenePath);
        Debug.Log("[ExpeditionMapBuilder] 15분 원정 맵을 만들었습니다: " + ScenePath + "  Play 버튼을 눌러 보세요.");
    }

    // 판 진행 글자(HUD 위 가운데) 한 벌. 넓은 원정 맵도 같이 쓴다.
    internal static void BuildRunStatusHud(Transform hud, RunDirector director)
    {
        // 화면 위 가운데 첫 줄 (y 12~44): "목표: 중간 캠프 1", "모두 모이면 출발 (2/3)", "출발까지 7" ...
        // 둘째 줄(y 48~76)은 네트워크 상태 글자, 그 아래(y 80부터)는 개발용 상자라서 서로 겹치지 않는다.
        // 왼쪽 체력 막대(x 30~450)와 오른쪽 골드를 피해 가운데 860 폭 안에만 쓰고, 길면 칸에 맞춰 줄인다.
        // 글자 뒤에 둥근 판과 깃발 그림을 깐다 (판이 먼저 만들어져야 글자 뒤에 깔린다)
        RectTransform statusPanel = HudStyle.MakePanel("RunStatusPanel", hud);
        statusPanel.anchorMin = new Vector2(0.5f, 1f);
        statusPanel.anchorMax = new Vector2(0.5f, 1f);
        statusPanel.pivot = new Vector2(0.5f, 1f);
        statusPanel.anchoredPosition = new Vector2(0f, -8f);
        statusPanel.sizeDelta = new Vector2(760f, 40f);
        HudStyle.MakeIcon("FlagIcon", statusPanel, HudSprites.Flag, new Vector2(10f, -4f), 32f);

        Text statusText = TestMapBuilder.CreateHudText("RunStatusText", hud, Vector2.zero);
        RectTransform statusRect = statusText.rectTransform;
        statusRect.anchorMin = new Vector2(0.5f, 1f);
        statusRect.anchorMax = new Vector2(0.5f, 1f);
        statusRect.pivot = new Vector2(0.5f, 1f);
        statusRect.anchoredPosition = new Vector2(20f, -12f);
        statusRect.sizeDelta = new Vector2(680f, 32f);
        statusText.alignment = TextAnchor.MiddleCenter;
        statusText.fontSize = 28;
        statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
        statusText.verticalOverflow = VerticalWrapMode.Truncate;
        statusText.resizeTextForBestFit = true;
        statusText.resizeTextMinSize = 16;
        statusText.resizeTextMaxSize = 28;
        RunStatusView statusView = hud.gameObject.AddComponent<RunStatusView>();
        EditorAssetUtility.SetReference(statusView, "director", director);
        EditorAssetUtility.SetReference(statusView, "statusText", statusText);
    }

    // ---------------------------------------------------------------- 이야기 자리

    // 탐험가 기록 여섯 곳. 순서대로 읽으면 이야기가 이어진다:
    //   하란(동생을 찾아 들어옴) → 하란의 마지막 장 + 얼굴 없는 탐험가 → 오윤(지도가 사람마다 다르다, 넷 중 하나?)
    //   → 오윤(벽화: 태양의 가면과 조각) → 도굴꾼(몫을 숨겨라) → 마지막 쪽지(제단, 믿을까 말까)
    // 떨어진 가면의 금은 깊이 들어갈수록 늘어난다 (0 → 3).
    private static List<StoryPropBuilder.StorySpot> BuildStorySpots(ExpeditionCampSiteBuilder camp1, RegionBuildResult cave,
        RegionBuildResult dungeon, RegionBuildResult ruins)
    {
        List<StoryPropBuilder.StorySpot> spots = new List<StoryPropBuilder.StorySpot>();
        // 시작 캠프 동쪽 가장자리: 첫 기록. 협곡(북쪽)을 바라보는 자리
        Vector2 start = TestMapLayout.CampCenter + new Vector2(7f, 3f);
        spots.Add(CanyonSpot("haran1", start, 7f, false, 0));
        // 다리 동쪽 협곡 가장자리: 협곡을 내려다보며 굳어 버린 하란
        spots.Add(CanyonSpot("haran2", new Vector2(9f, -0.5f), 6f, true, 1));
        // 중간 캠프 1: 모닥불 곁 바위 밑
        spots.Add(IndoorSpot("oyun1", camp1.GatherCenter + new Vector3(6f, 0f, 4f), 8f, false, 1));
        // 동굴 중간, 던전 가운데, 유적 출구 앞 (실제 바닥 위 보물 자리를 기준점으로 삼아 위층·벽 속을 피한다)
        StoryPropBuilder.StorySpot mural = IndoorSpot("oyun2", NearestTreasure(cave, 0.4f), 8f, false, 2);
        mural.withMural = true; // 기록에 "벽화 앞에서"라고 쓰여 있다: 등 뒤에 태양의 가면 벽화
        spots.Add(mural);
        spots.Add(IndoorSpot("looter1", NearestTreasure(dungeon, 0.5f), 8f, false, 2));
        spots.Add(IndoorSpot("last1", NearestTreasure(ruins, 0.85f), 9f, true, 3));
        return spots;
    }

    private static StoryPropBuilder.StorySpot CanyonSpot(string id, Vector2 anchor, float radius, bool withFigure, int crackLevel)
    {
        StoryPropBuilder.StorySpot spot = new StoryPropBuilder.StorySpot();
        spot.journalId = id;
        spot.anchor = new Vector3(anchor.x, TestMapLayout.GetSurfaceHeight(anchor.x, anchor.y), anchor.y);
        spot.searchRadius = radius;
        spot.outdoorCanyon = true;
        spot.hasLookTarget = true;
        spot.lookTarget = new Vector3(anchor.x, 0f, TestMapLayout.ChasmCenterZ(anchor.x)); // 협곡 한가운데 쪽
        spot.withFigure = withFigure;
        spot.crackLevel = crackLevel;
        return spot;
    }

    private static StoryPropBuilder.StorySpot IndoorSpot(string id, Vector3 anchor, float radius, bool withFigure, int crackLevel)
    {
        StoryPropBuilder.StorySpot spot = new StoryPropBuilder.StorySpot();
        spot.journalId = id;
        spot.anchor = anchor;
        spot.searchRadius = radius;
        spot.withFigure = withFigure;
        spot.crackLevel = crackLevel;
        return spot;
    }

    // 입구→출구 사이 비율 t 자리에서 가장 가까운 보물 (보물은 늘 걸어갈 수 있는 바닥 위에 있다)
    private static Vector3 NearestTreasure(RegionBuildResult region, float t)
    {
        Vector3 wanted = Vector3.Lerp(region.entrance, region.exit, t);
        Vector3 best = wanted;
        float bestDistance = float.MaxValue;
        foreach (TreasurePickup treasure in region.treasures)
        {
            if (treasure == null)
            {
                continue;
            }
            float distance = (treasure.transform.position - wanted).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = treasure.transform.position;
            }
        }
        return best;
    }

    // ---------------------------------------------------------------- 협곡 끝 통로

    // 길 끝: 돌무더기(케언) 두 개와 나무 표지판이 "여기서 다음 캠프로 간다"를 알린다. 그 사이가 통로다.
    // 협곡 길 끝: 길이 바위 언덕 속 굴로 들어간다 (PassageMouthBuilder). 굴 앞 양옆에 등불 기둥과 깃발,
    // 길가에 돌탑(케언)과 표지판. 굴 안으로 걸어 들어가다 어두워지며 캠프 1 남쪽 굴(같은 모양)에서 걸어 나온다.
    // 보호할 길 목록: 협곡 흙길 + 길 끝에서 다음 지역 굴 안쪽까지.
    // 굴 입구 앞뒤를 꼭 넣어야 굴 입구 바위가 길을 막는 일을 잡을 수 있다 (테스트 지적: 굴 입구가 큰 바위로 막힘).
    private static List<ProtectedZoneCheck.Route> BuildProtectedRoutes()
    {
        Vector2[] path = TestMapLayout.PathPoints;
        Vector2 direction = (path[path.Length - 1] - path[path.Length - 2]).normalized;
        List<Vector2> canyonRoute = new List<Vector2>(path);
        canyonRoute.Add(CanyonExitPosition);
        // 굴 안쪽 끝(통로 트리거)보다 조금 앞까지만 걷는다
        canyonRoute.Add(CanyonExitPosition + direction * (TestMapLayout.CanyonExitTunnelDepth - 1.5f));

        return new List<ProtectedZoneCheck.Route>
        {
            new ProtectedZoneCheck.Route
            {
                name = "협곡 길",
                points = canyonRoute.ToArray(),
                halfWidth = TestMapLayout.PathHalfWidth + 0.2f,
            },
        };
    }

    private static Transform BuildCanyonExit(Transform parent, TestMapMaterials materials)
    {
        // 길이 들어오는 방향 (마지막 두 길 점)
        Vector2[] path = TestMapLayout.PathPoints;
        Vector2 direction = (path[path.Length - 1] - path[path.Length - 2]).normalized;
        float yaw = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
        Vector2 right = new Vector2(direction.y, -direction.x);

        // 굴 바닥 높이: 굴이 덮는 땅 중 가장 높은 곳에 맞춘다 (땅이 굴 바닥을 뚫고 올라오지 않게)
        float floorY = float.MinValue;
        for (float along = 0f; along <= 7f; along += 1f)
        {
            for (float side = -1.8f; side <= 1.8f; side += 0.9f)
            {
                Vector2 p = CanyonExitPosition + direction * along + right * side;
                floorY = Mathf.Max(floorY, TestMapLayout.GetSurfaceHeight(p.x, p.y));
            }
        }
        Vector3 mouthPosition = new Vector3(CanyonExitPosition.x, floorY + 0.02f, CanyonExitPosition.y);
        PassageMouthBuilder.Result mouth = PassageMouthBuilder.Build(parent, "CanyonExit", MouthRole.Departure,
            mouthPosition, yaw, materials, materials.cliffRock, TestMapLayout.CanyonExitHalfWidth, TestMapLayout.CanyonExitHeight,
            TestMapLayout.CanyonExitTunnelDepth, 21, TestMapLayout.CanyonExitBendTurn);
        Transform exit = mouth.root;

        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        for (int side = -1; side <= 1; side += 2)
        {
            // 케언: 아래가 큰 돌 세 개를 쌓는다 (높이 약 1.1m). 굴 앞 4m, 길 양옆.
            Vector2 at = CanyonExitPosition - direction * 4f + right * (side * 2.6f);
            float ground = TestMapLayout.GetSurfaceHeight(at.x, at.y);
            float y = 0f;
            for (int i = 0; i < 3; i++)
            {
                float size = 0.42f - i * 0.1f;
                y += size * (i == 0 ? 0.3f : 0.85f);
                GameObject cairnStone = NatureDecorator.CreateMeshObject("CairnStone", exit, stone, i == 1 ? materials.boulderMoss : materials.boulder,
                    new Vector3(at.x, ground + y, at.y), Quaternion.Euler(0f, i * 50f + side * 20f, 0f), new Vector3(size * 1.2f, size * 0.8f, size));
                if (i == 0)
                {
                    NatureDecorator.AddSolidCollider(cairnStone); // 맨 아래 큰 돌만: 돌탑 전체를 막기에 충분하다
                }
                y += size * 0.4f;
            }
        }
        // 표지판: 뾰족한 화살표 판자가 굴을 가리키고, 판자에 텐트 그림(= 다음 야영지)을 새겼다 (SignpostBuilder).
        // (예전엔 빈 네모 판이라 뜻을 알 수 없었다 → 테스트 지적. 꼭 전달할 안내는 한눈에 뜻이 보이게)
        Vector2 signAt = CanyonExitPosition - direction * 5f - right * 3.4f;
        SignpostBuilder.Build(exit, "CampSign", Ground(signAt), Ground(CanyonExitPosition), materials);

        NatureDecorator.MarkStatic(exit.gameObject);
        return mouth.passageTrigger;
    }

    // ---------------------------------------------------------------- 울타리 기믹 (협곡)

    private static void BuildCanyonFences(Transform parent, TestMapMaterials materials, List<FenceGimmick> fences)
    {
        Transform group = CreateGroup(parent, "Fences");
        // 무거운 울타리: 사람이 남쪽에서 다가오므로 앞(+Z)이 남쪽을 보게 180도. 폭 5m로 다리 머리 양옆 절벽 끝까지 막는다
        fences.Add(FenceBuilder.BuildHeavy(group, "Fence_HeavyBridge", Ground(HeavyFencePosition), 180f, 5f, materials, 511));
        for (int i = 0; i < BreakableFencePositions.Length; i++)
        {
            fences.Add(FenceBuilder.BuildBreakable(group, "Fence_Rotten_" + (i + 1), Ground(BreakableFencePositions[i]),
                BreakableFenceYaws[i], 2.4f, materials, 521 + i));
        }
    }

    // 환각 울타리 후보 자리 (위치·방향만 있는 빈 오브젝트). 진짜 울타리와 똑같은 모양이 환각자 눈에만 선다.
    private static Transform[] CreateFenceSpots(Transform parent)
    {
        Transform group = CreateGroup(parent, "FakeFenceSpots");
        Transform[] spots = new Transform[PhantomFencePositions.Length];
        for (int i = 0; i < spots.Length; i++)
        {
            spots[i] = new GameObject("FenceSpot_" + (i + 1)).transform;
            spots[i].SetParent(group, false);
            spots[i].SetPositionAndRotation(Ground(PhantomFencePositions[i]), Quaternion.Euler(0f, PhantomFenceYaws[i], 0f));
        }
        return spots;
    }

    // 환각 울타리 풀: 이 PC의 환각 화면(LocalHallucinationView) 아래에 꺼 둔 울타리 모양 두 개.
    private static void BuildPhantomFencePool(TestMapMaterials materials)
    {
        HallucinationView view = Object.FindFirstObjectByType<HallucinationView>();
        PhantomObject[] pool = new PhantomObject[PhantomFencePoolSize];
        for (int i = 0; i < pool.Length; i++)
        {
            // 이름에 "Phantom"을 넣지 않는다 (멀티에서 이름이 힌트가 되지 않게)
            GameObject shape = FenceBuilder.BuildPhantomShape(view.transform, "FenceShape_" + (i + 1), 3.2f, materials, 531 + i);
            pool[i] = TestMapBuilder.CreatePhantom(shape);
        }
        EditorAssetUtility.SetReferenceArray(view, "fencePool", pool);
    }

    private static Vector3 Ground(Vector2 p)
    {
        return new Vector3(p.x, TestMapLayout.GetSurfaceHeight(p.x, p.y), p.y);
    }

    // ---------------------------------------------------------------- 탈출구 표시

    // 탈출구: 연기 신호용 높은 장대와 깃발 (멀리서도 "저기가 끝"으로 보이게). 장대는 땅에 박고 돌로 괸다.
    // 유물 길잡이 (화면 오른쪽 가운데): 야영지에 유물을 바치면 이 지역의 목표를 가리키는 화살표와 거리가 보인다.
    // 오른쪽 가운데는 체력(왼쪽 위), 골드(오른쪽 위), E 안내(아래 가운데), 가방 요약(왼쪽 아래)과 겹치지 않는 빈 자리다.
    internal static void BuildRouteGuide(Transform hud, RunDirector director, RewardAuthority rewards)
    {
        GameObject root = new GameObject("RouteGuide", typeof(RectTransform));
        root.transform.SetParent(hud, false);
        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(1f, 0.5f);
        rootRect.anchorMax = new Vector2(1f, 0.5f);
        rootRect.pivot = new Vector2(1f, 0.5f);
        rootRect.anchoredPosition = new Vector2(-40f, 0f);
        rootRect.sizeDelta = new Vector2(180f, 150f);

        GameObject arrowObject = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
        arrowObject.transform.SetParent(root.transform, false);
        RectTransform arrowRect = arrowObject.GetComponent<RectTransform>();
        arrowRect.anchorMin = new Vector2(0.5f, 1f);
        arrowRect.anchorMax = new Vector2(0.5f, 1f);
        arrowRect.pivot = new Vector2(0.5f, 1f);
        arrowRect.anchoredPosition = new Vector2(0f, -4f);
        arrowRect.sizeDelta = new Vector2(84f, 84f);
        Image arrow = arrowObject.GetComponent<Image>();
        arrow.color = new Color(0.93f, 0.82f, 0.52f, 0.85f); // 은은한 금빛, 깜빡임 없음
        arrow.raycastTarget = false;

        Text distance = TestMapBuilder.CreateHudText("GuideDistance", root.transform, Vector2.zero);
        RectTransform distanceRect = distance.rectTransform;
        distanceRect.anchorMin = new Vector2(0.5f, 0f);
        distanceRect.anchorMax = new Vector2(0.5f, 0f);
        distanceRect.pivot = new Vector2(0.5f, 0f);
        distanceRect.anchoredPosition = new Vector2(0f, 6f);
        distanceRect.sizeDelta = new Vector2(180f, 44f);
        distance.alignment = TextAnchor.MiddleCenter;
        distance.fontSize = 28;
        distance.resizeTextForBestFit = true;
        distance.resizeTextMinSize = 16;
        distance.resizeTextMaxSize = 28;

        RouteGuideView view = root.AddComponent<RouteGuideView>();
        EditorAssetUtility.SetReference(view, "rewards", rewards);
        EditorAssetUtility.SetReference(view, "director", director);
        EditorAssetUtility.SetReference(view, "arrowImage", arrow);
        EditorAssetUtility.SetReference(view, "distanceText", distance);
    }

    internal static void BuildExitBeacon(Transform parent, TestMapMaterials materials, Vector3 exitPoint)
    {
        Transform beacon = new GameObject("ExitBeacon").transform;
        beacon.SetParent(parent, false);
        beacon.position = exitPoint + new Vector3(2.4f, 0f, 1.2f); // 뒤뜰(z 27~33) 안쪽. 예전 +2.5는 뒤뜰 끝선(z 33)에 걸쳐 받침돌이 허공에 떴다

        GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pole.name = "BeaconPole";
        pole.transform.SetParent(beacon, false);
        pole.transform.localPosition = new Vector3(0f, 2.3f, 0f);
        pole.transform.localScale = new Vector3(0.14f, 2.6f, 0.14f);
        pole.GetComponent<MeshRenderer>().sharedMaterial = materials.bark;

        // 탈출구 깃발: 장대 꼭대기에 묶인 큰 천 (처지고 해진 모양, 양면). 예전엔 납작한 상자였다.
        CampPropBuilder.BuildBanner(beacon, "BeaconFlag", new Vector3(0.07f, 4.8f, 0f), 1.2f, 0.8f, materials.flagCloth, 71);

        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        for (int i = 0; i < 3; i++)
        {
            float angle = i * 120f * Mathf.Deg2Rad;
            NatureDecorator.CreateMeshObject("BeaconStone", beacon, stone, materials.boulder,
                new Vector3(Mathf.Cos(angle) * 0.3f, 0.06f, Mathf.Sin(angle) * 0.3f), Quaternion.Euler(0f, i * 70f, 0f), new Vector3(0.32f, 0.22f, 0.28f), local: true);
        }
        NatureDecorator.MarkStatic(beacon.gameObject);
    }

    // ---------------------------------------------------------------- 연결 도움 함수

    internal static Transform CreateGroup(Transform parent, string name)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        return group;
    }

    private static TreasurePickup CreateTreasure(Transform parent, TestMapMaterials materials, LootKind kind, string name, Vector3 position)
    {
        GameObject treasure = LootShapeBuilder.Create(kind, name, parent, materials);
        treasure.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 35f, 0f));
        return treasure.GetComponent<TreasurePickup>();
    }

    // 지역 입구에 도착하는 자리: 바닥에서 1.1m 위 (CharacterController 중심), 출구 쪽을 본다.
    internal static Transform CreateArrival(Transform parent, string name, Vector3 entrance, Vector3 exit)
    {
        Transform point = new GameObject(name).transform;
        point.SetParent(parent, false);
        Vector3 inward = exit - entrance;
        inward.y = 0f;
        Quaternion facing = inward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(inward.normalized, Vector3.up) : Quaternion.identity;
        point.SetPositionAndRotation(entrance + Vector3.up * 1.1f, facing);
        return point;
    }

    // 지역 출구(동굴 사다리 밑, 던전 위 계단)에 세우는 통로 상자. 지역 아래에 두어 지역과 같이 꺼진다.
    internal static Transform CreateExitTrigger(Transform regionRoot, string name, Vector3 exitPoint, float depth = 2.4f, float height = 2.4f)
    {
        GameObject trigger = new GameObject(name);
        trigger.transform.SetParent(regionRoot, false);
        trigger.transform.position = exitPoint + Vector3.up * (height * 0.5f);
        BoxCollider box = trigger.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(2.4f, height, depth);
        return trigger.transform;
    }

    internal static void ConnectPassage(Transform trigger, Transform destination, int lookIndex, RegionLookSwitcher lookSwitcher, ScreenFader fader)
    {
        RegionPassage passage = trigger.gameObject.AddComponent<RegionPassage>();
        EditorAssetUtility.SetReference(passage, "destination", destination);
        EditorAssetUtility.SetReference(passage, "lookSwitcher", lookSwitcher);
        EditorAssetUtility.SetReference(passage, "fader", fader);
        SerializedObject serialized = new SerializedObject(passage);
        serialized.FindProperty("lookIndexOnArrival").intValue = lookIndex;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // 캠프마다 원정대 깃발(CampBuilder가 만든 "CrewFlag")을 찾아 출발 준비 자리를 붙인다.
    // 깃발은 모닥불(모이는 곳 중심)에서 4m 안쪽이라 모이는 범위(6m) 안에서 누를 수 있다.
    // 빌드할 때 한 번만 도는 코드라 Find·GetComponentsInChildren을 써도 된다.
    internal static void AddDepartReadySpots(Transform world, RunWaypoint[] waypoints, RunDirector director, GameObject player)
    {
        Transform[] all = world.GetComponentsInChildren<Transform>(true);
        for (int w = 0; w < waypoints.Length - 1; w++) // 마지막(탈출구)은 뺀다
        {
            Transform flag = null;
            float bestSqr = float.MaxValue;
            Vector3 center = waypoints[w].transform.position;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name != "CrewFlag")
                {
                    continue;
                }
                Vector3 offset = all[i].position - center;
                offset.y = 0f;
                if (offset.sqrMagnitude < bestSqr)
                {
                    bestSqr = offset.sqrMagnitude;
                    flag = all[i];
                }
            }
            float allowed = waypoints[w].GatherRadius - 1f; // 깃발 앞에 서도 모이는 범위 안이어야 누를 수 있다
            if (flag == null || bestSqr > allowed * allowed)
            {
                Debug.LogError("[원정 맵] 출발 준비 깃발을 찾지 못했습니다: " + waypoints[w].name);
                continue;
            }
            GameObject gripObject = new GameObject("ReadyGrip");
            gripObject.transform.SetParent(flag, false);
            gripObject.transform.localPosition = new Vector3(0f, 1.3f, 0f); // 깃대 가슴 높이를 한 손으로 잡는다
            DepartReadySpot spot = flag.gameObject.AddComponent<DepartReadySpot>();
            EditorAssetUtility.SetReference(spot, "waypoint", waypoints[w]);
            EditorAssetUtility.SetReference(spot, "director", director);
            EditorAssetUtility.SetReference(spot, "grip", gripObject.transform);
        }

        // 상호작용 후보를 다시 모은다 (앞 단계들이 먼저 모았기 때문에 깃발이 빠져 있다)
        PlayerInteractor interactor = player.GetComponent<PlayerInteractor>();
        if (interactor != null)
        {
            Interactable[] interactables = Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            EditorAssetUtility.SetReferenceArray(interactor, "candidates", interactables);
        }
    }

    internal static RunWaypoint CreateWaypoint(Transform parent, string name, Vector3 center, GameObject forwardGate, Transform respawn, string nameKey)
    {
        GameObject waypointObject = new GameObject(name);
        waypointObject.transform.SetParent(parent, false);
        waypointObject.transform.position = center;
        RunWaypoint waypoint = waypointObject.AddComponent<RunWaypoint>();
        EditorAssetUtility.SetReference(waypoint, "forwardGate", forwardGate);
        EditorAssetUtility.SetReference(waypoint, "respawnPoint", respawn);
        SerializedObject serialized = new SerializedObject(waypoint);
        serialized.FindProperty("displayNameKey").stringValue = nameKey;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return waypoint;
    }

    // 화면 전체를 덮는 검은 판 (처음엔 투명). HUD 맨 위(마지막 자식)에 둬서 다른 글자까지 덮는다.
    internal static ScreenFader CreateScreenFader(Transform hud)
    {
        GameObject faderObject = new GameObject("ScreenFader", typeof(RectTransform));
        faderObject.transform.SetParent(hud, false);
        RectTransform rect = faderObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Image image = faderObject.AddComponent<Image>();
        image.color = new Color(0.02f, 0.02f, 0.025f, 0f);
        image.raycastTarget = false;
        return faderObject.AddComponent<ScreenFader>();
    }

    internal static void AddTraps(List<Trap> traps, List<int> regions, Trap[] add, int regionIndex)
    {
        for (int i = 0; i < add.Length; i++)
        {
            traps.Add(add[i]);
            regions.Add(regionIndex);
        }
    }

    internal static void AddTreasures(List<TreasurePickup> treasures, List<LootKind> kinds, TreasurePickup[] add, LootKind[] addKinds)
    {
        for (int i = 0; i < add.Length; i++)
        {
            treasures.Add(add[i]);
            kinds.Add(addKinds[i]);
        }
    }

    internal static Transform[] Concat(Transform[] a, Transform[] b)
    {
        Transform[] result = new Transform[a.Length + b.Length];
        a.CopyTo(result, 0);
        b.CopyTo(result, a.Length);
        return result;
    }

    // 환각 서버 역할에 "함정마다 어느 지역인지"와 "지역마다의 가짜 후보 자리"를 넣는다.
    internal static void SetRegionHallucinationData(HallucinationAuthority authority, List<int> trapRegions,
        Transform[][] fakeTrapSpots, Transform[][] fakeTreasureSpots, Transform[][] fakeFenceSpots)
    {
        SetIntArray(authority, "trapRegionIndices", trapRegions.ToArray());
        SerializedObject serialized = new SerializedObject(authority);
        SerializedProperty regionSpots = serialized.FindProperty("regionSpots");
        regionSpots.arraySize = fakeTrapSpots.Length;
        for (int r = 0; r < fakeTrapSpots.Length; r++)
        {
            SerializedProperty element = regionSpots.GetArrayElementAtIndex(r);
            FillReferences(element.FindPropertyRelative("fakeTrapSpots"), fakeTrapSpots[r]);
            FillReferences(element.FindPropertyRelative("fakeTreasureSpots"), fakeTreasureSpots[r]);
            FillReferences(element.FindPropertyRelative("fakeFenceSpots"), fakeFenceSpots[r]);
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void FillReferences(SerializedProperty array, Transform[] values)
    {
        array.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    internal static void SetIntArray(Object component, string fieldName, int[] values)
    {
        SerializedObject serialized = new SerializedObject(component);
        SerializedProperty property = serialized.FindProperty(fieldName);
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).intValue = values[i];
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // 유적의 가면 퍼즐은 환각에 걸린 사람에게 다른 힌트를 보여 준다. 그래서 환각 서버 역할을 알아야 한다.
    internal static void ConnectRuinsPuzzles(HallucinationAuthority authority)
    {
        MaskDialPuzzle[] puzzles = Object.FindObjectsByType<MaskDialPuzzle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < puzzles.Length; i++)
        {
            EditorAssetUtility.SetReference(puzzles[i], "hallucination", authority);
        }
    }
}
