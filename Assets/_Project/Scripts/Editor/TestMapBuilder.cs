// =============================================================================
// TestMapBuilder.cs  (에디터 전용)
// 역할: 메뉴 한 번으로 테스트 맵 씬을 자동으로 만든다.
//       노을 파스텔 지형(협곡과 밧줄 다리), 캠프, 나무·바위·풀, 바위 계단, 함정, 보물,
//       가면 원정대 플레이어, 카메라, 하늘·조명, 체력/돈 HUD, 환각 시스템, 피격·쓰러짐 효과, 함정 5종과 발동 효과, 보상(보석 줍기, 상자, 무거운 유물)까지 배치하고 서로 연결한다.
// 사용법: Unity 위쪽 메뉴 Mirage Crew → Build Test Map
//         결과: Assets/_Project/Scenes/TestMap.unity
//
// 왜 씬 파일을 직접 올리지 않고 만드는 도구를 올렸나:
//   씬 파일은 사람이 읽기 어렵고 손으로 쓰면 깨지기 쉽다. 코드로 만들면 무엇이 어디에 놓였는지
//   읽을 수 있고, 맵을 바꾸고 싶으면 숫자만 고쳐서 다시 만들면 된다.
//   맵 모양(높이, 협곡, 길) 숫자는 Map/TestMapLayout.cs 에 모여 있다.
//
// "Editor" 폴더 안의 스크립트는 게임 빌드에 들어가지 않는다 (용량 0).
// =============================================================================
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class TestMapBuilder
{
    private const string ScenePath = "Assets/_Project/Scenes/TestMap.unity";

    // 테스트 맵 씬의 GUID(유니티가 파일을 구분하는 번호). 씬 파일은 git에 올리지 않고 매번 새로 만들기 때문에,
    // 번호를 고정하지 않으면 만들 때마다 바뀌어서 Build Settings(빌드 설정) 파일이 "변경됨"으로 남는다.
    private const string SceneGuid = "86c9abaa9090daf428f390b6a24b15ef";

    // 유니티 기본 레이어 2번 "Ignore Raycast". 카메라 벽 검사에서 플레이어를 빼려고 쓴다.
    private const int IgnoreRaycastLayer = 2;

    // 바위 계단 (점프 연습): 위치와 꼭대기 높이. 한 칸씩 0.9m 높아진다 (점프 높이 1.2m 안).
    private static readonly Vector2[] StepBoulderPositions =
    {
        new Vector2(-12f, -14f), new Vector2(-15.5f, -11f), new Vector2(-19f, -8f),
    };
    private static readonly float[] StepBoulderHeights = { 0.9f, 1.8f, 2.7f };

    // 함정 하나의 자리: 종류, 위치(x, z), 방향(도). 방향은 함정의 앞쪽(+Z)이 향하는 쪽.
    private struct TrapPlacement
    {
        public TrapKind kind;
        public Vector2 position;
        public float yaw;

        public TrapPlacement(TrapKind kind, Vector2 position, float yaw)
        {
            this.kind = kind;
            this.position = position;
            this.yaw = yaw;
        }
    }

    // 가시 발판 1번 자리. 바로 옆에 보물을 둔다 (욕심 테스트).
    private static readonly Vector2 SpikePlatePosition = new Vector2(3.2f, -18f);

    // 함정 자리 (CLAUDE.md 11번: 함정은 사람이 실제로 밟을 자리에만 둔다. 아무 데나 흩어 두지 않는다):
    //   가시 발판 = 보물 바로 옆(욕심 테스트), 첫 상자로 걸어가는 길목
    //   올가미     = 언덕 위 상자 앞 비탈 (어린나무가 자랄 만한 풀밭)
    //   흔들 통나무 = 다리를 건넌 뒤 숲길 위. 줄이 길을 가로지른다
    //   독침 바위   = 캠프와 다리 사이 길 위. 큰 바위가 길 서쪽에 있다
    //   꺼지는 땅   = 다리 건너 북쪽, 길에서 조금 떨어진 풀밭 (보물로 꾄다). 지형도 같이 파인다 (TestMapLayout)
    private static TrapPlacement[] GetTrapPlacements()
    {
        // 길 위 함정은 길 방향에 맞춰 돌린다. (길 점 사이를 비율로 골라 정확히 길 위에 놓는다)
        Vector2[] path = TestMapLayout.PathPoints;
        Vector2 logPosition = Vector2.Lerp(path[3], path[4], 0.35f);
        float logYaw = GetYaw(path[4] - path[3]);                  // 앞쪽 = 북쪽 숲 방향, 통나무는 다리 쪽 위에 숨는다
        Vector2 dartPosition = Vector2.Lerp(path[1], path[2], 0.3f);
        float dartYaw = GetYaw(path[1] - path[2]);                 // 앞쪽 = 남쪽이라 오른쪽(+X, 바위 쪽)이 서쪽이 된다

        return new[]
        {
            new TrapPlacement(TrapKind.SpikePlate, SpikePlatePosition, 0f),
            // 첫 상자(7, -21.5) 바로 앞, 길에서 상자로 걸어가는 자리. 상자 열 때 서는 곳(0.95m 앞)은 비켜 둔다
            new TrapPlacement(TrapKind.SpikePlate, new Vector2(5.0f, -21.3f), 90f),
            // 언덕 위 상자(21.5, -6) 앞 비탈길. 어린나무는 서쪽(-X)으로 뻗어 상자와 겹치지 않는다
            new TrapPlacement(TrapKind.Snare, new Vector2(20.0f, -7.4f), 180f),
            new TrapPlacement(TrapKind.SwingingLog, logPosition, logYaw),
            new TrapPlacement(TrapKind.DartRock, dartPosition, dartYaw),
            // 꺼지는 땅: 구덩이마다 깊이가 다르다 (TestMapLayout.PitfallDepths)
            new TrapPlacement(TrapKind.Pitfall, TestMapLayout.PitfallCenters[0], 15f),
            new TrapPlacement(TrapKind.Pitfall, TestMapLayout.PitfallCenters[1], 70f),
            new TrapPlacement(TrapKind.Pitfall, TestMapLayout.PitfallCenters[2], 200f),
        };
    }

    // 길가 덤불 자리. 일부는 함정(가시 발판·올가미) 바로 옆이라 함정을 가리고, 나머지는 그냥 덤불이다.
    // 그래서 "덤불 옆 = 함정"으로 외울 수 없다. 길 가운데(폭 2.6m)는 비우고 길 가장자리 2.4~3m에 둔다.
    // 협곡 틈 근처(z -4 ~ 16)와 캠프 안은 비운다.
    private static readonly Vector2[] TrailBushPositions =
    {
        new Vector2(2.6f, -24.2f),   // 캠프 앞 길가
        new Vector2(-2.9f, -19.6f),
        new Vector2(2.1f, -16.6f),   // 보물 옆 가시 발판을 반쯤 가린다
        new Vector2(5.4f, -19.9f),   // 첫 상자 앞 가시 발판 옆
        new Vector2(4.2f, -22.9f),
        new Vector2(-3.9f, -11.2f),
        new Vector2(1.9f, -8.6f),
        new Vector2(-2.7f, -5.4f),   // 다리 가기 전 마지막 덤불
        new Vector2(19.0f, -5.6f),   // 언덕 위 상자 옆 (올가미 덤불과 같은 모양)
        new Vector2(14.5f, -9.5f),
        new Vector2(2.7f, 17.8f),    // 다리 건너 숲길
        new Vector2(-5.2f, 20.2f),
        new Vector2(-2.6f, 27.4f),
        new Vector2(-11.6f, 28.6f),
    };

    private static void BuildTrailBushes(Transform world, TestMapMaterials materials)
    {
        Transform parent = new GameObject("TrailBushes").transform;
        parent.SetParent(world, false);
        for (int i = 0; i < TrailBushPositions.Length; i++)
        {
            Vector2 p = TrailBushPositions[i];
            // 땅 높이보다 3cm 아래에 심어 밑동이 떠 보이지 않게
            Vector3 position = new Vector3(p.x, TestMapLayout.GetSurfaceHeight(p.x, p.y) - 0.03f, p.y);
            float size = 0.85f + (i % 3) * 0.15f; // 크기를 조금씩 다르게
            BushBuilder.CreateBush(parent, "TrailBush_" + (i + 1), position, size, materials, 300 + i * 17);
        }
    }

    // 방향 (x, z)을 바라보는 각도 (도). 0도 = +Z(북쪽), 90도 = +X(동쪽).
    private static float GetYaw(Vector2 direction)
    {
        return Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
    }

    // 환각 후보 자리: 환각에 걸린 사람에게만 가짜 함정·보물이 나타날 수 있는 곳.
    // 진짜 함정처럼 길 옆 풀밭에 두고, 그 자리는 풀을 비워 둔다 (진짜 함정 자리와 똑같이 보이게).
    // 환각이 아닌 사람에게는 그냥 풀이 없는 작은 맨땅으로 보인다.
    private static readonly Vector2[] FakeTrapSpotPositions =
    {
        new Vector2(-3f, -21f),
        new Vector2(2.4f, -11f),
        new Vector2(3f, -1.5f),
        new Vector2(-3.2f, 14f),
        new Vector2(-4f, 28.5f),
    };

    private static readonly Vector2[] FakeTreasureSpotPositions =
    {
        new Vector2(-8f, -20f),
        new Vector2(12f, -16f),
        new Vector2(14f, 20f),
        new Vector2(-14f, 16f),
    };

    // 가짜 물체 풀 크기. 지역 시작 때 최대(가짜 2 + 숨은 보물 1)에 "오래 머문 지역"에서 짙어지며 늘어나는 가짜(최대 2~3개)를 더해 넉넉하게.
    // 꺼 둔 물체라 평소 그리기 비용은 없다.
    private const int PhantomPoolSize = 6;

    [MenuItem("Mirage Crew/Build Test Map")]
    public static void Build()
    {
        if (EditorPlayModeGuard.RefuseWhilePlaying()) return; // Play 중이면 만들지 않고 안내만 (NewScene 오류 방지)
        // 기본 테스트 맵: C 노을 산악으로 시작하고 F6으로 세 바깥 지역을 돌려 본다. 게임 시작 씬(빌드 설정 맨 앞).
        Build(RegionLightingSetup.StartRegion, ScenePath, SceneGuid, true);
    }

    /// <summary>
    /// 테스트 맵을 만든다. 바깥 지역(협곡·고원·산악)마다 따로 테스트할 때는 RegionTestSceneBuilder가
    /// 시작 지역과 씬 경로를 바꿔서 부른다. 맵 모양은 같고 머티리얼·하늘·빛이 그 지역 것으로 시작한다.
    /// addToBuildSettings: 게임 시작 씬으로 빌드 설정 맨 앞에 넣을지 (지역별 테스트 씬은 넣지 않는다: 빌드 용량)
    /// </summary>
    public static void Build(RegionStyle startRegion, string scenePath, string sceneGuid, bool addToBuildSettings)
    {
        // 테스트 맵은 이 메뉴가 매번 새로 만드는 결과물이라, 열려 있는 테스트 맵의 변경은 묻지 않고 버린다.
        // (예전에는 "저장할까요?", "덮어쓸까요?" 창이 떠서 테스트할 때마다 눌러야 했다)
        // 다른 씬(손으로 만든 씬)을 열어 둔 경우에만 저장할지 묻는다.
        if (!IsOnlyGeneratedSceneOpen(scenePath) && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        // 기본 카메라와 조명이 들어 있는 새 씬에서 시작한다.
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        TestMapMaterials materials = TestMapMaterials.CreateOrLoad(startRegion);
        Transform world = new GameObject("World").transform;

        // 1~5) 땅, 다리, 캠프, 자연물, 함정, 보물, 환각 후보 자리 (원정 맵도 첫 지역으로 같은 함수를 쓴다)
        OutdoorRegionParts parts = BuildOutdoorRegion(world, materials, null);
        TrapEffectsSetup.Build(); // 함정이 터질 때의 흙먼지·파편·소리 (씬에 하나)
        new GameObject("TrapDebugLabels").AddComponent<TrapDebugLabels>(); // F10: 함정 이름표 (개발용)
        Trap[] traps = parts.traps;
        TreasurePickup[] realTreasures = parts.treasures;

        // 5-1) 환각 시스템 (서버 역할 + 이 컴퓨터 화면 쪽 + 가짜 물체 풀)
        BuildHallucinationSystem(materials, traps, parts.fakeTrapSpots, parts.fakeTreasureSpots);

        // 6) 플레이어, 카메라, 하늘·조명, HUD
        Vector2 spawn = TestMapLayout.CampCenter + new Vector2(1.5f, -1f);
        Transform spawnPoint = CreateSpawnPoint(new Vector3(spawn.x, TestMapLayout.GetSurfaceHeight(spawn.x, spawn.y) + 1.1f, spawn.y));
        GameObject player = CreatePlayer(spawnPoint);
        SetupCamera(player.transform);
        // 지역 분위기 세 벌 (A 협곡, B 고원, C 산악). 맵은 시작 지역 머티리얼로 만들었고, F6으로 나머지로 바꿔 볼 수 있다.
        // (CreateOrLoad는 이미 있는 머티리얼 파일을 불러오므로, 시작 지역 벌은 위의 materials와 같은 파일이다)
        TestMapMaterials[] regionMaterials =
        {
            TestMapMaterials.CreateOrLoad(RegionStyle.Canyon),
            TestMapMaterials.CreateOrLoad(RegionStyle.Highland),
            TestMapMaterials.CreateOrLoad(RegionStyle.Alpine),
        };
        RegionLightingSetup.Apply(Camera.main, FindSun(), regionMaterials, Object.FindFirstObjectByType<InstancedGrassRenderer>(), startRegion);
        Transform hud = CreateHud(player);
        DamageFeedbackBuilder.Build(player, Camera.main, hud); // 맞았을 때·쓰러졌을 때 효과
        // 올가미에 거꾸로 매달린 자세 (함정이 PlayerMovement를 "매달림" 상태로 바꾸면 이 스크립트가 몸을 뒤집는다)
        player.transform.Find("Visual").gameObject.AddComponent<CharacterHangPose>();

        // 7) 보상: 상자, 무거운 유물, E키 상호작용, 판 끝 결과 화면 (환각 시스템과 플레이어가 다 만들어진 뒤에)
        RewardSystemBuilder.Build(materials, world, player, hud, realTreasures, TreasureKinds);

        // 7-0-1) 가방 (모든 맵 공통 시스템: 돌·랜턴보다 먼저 있어야 돌이 가방 칸을 쓴다)
        SharedPlayerKitBuilder.EnsureBag(player, hud);
        SharedPlayerKitBuilder.GiveTestStartOil(player);

        // 7-0) 몬스터 다섯 종 + 랜턴·던지는 돌 (보상·환각 시스템과 연결하므로 그 뒤에)
        MonsterSystemBuilder.BuildForTestMap(materials, world, player, hud);

        // 7-1) 멀티플레이 기본 틀: 네트워크 대원 프리팹, NetworkManager, 상태 글자 (혼자 할 때는 아무 일도 안 한다)
        NetworkSetupBuilder.Build(hud);

        // 7-2) Esc 옵션 메뉴 (HUD 안에 따로 Canvas를 두고, 클릭을 받기 위한 EventSystem도 만든다)
        OptionsMenuBuilder.Build(hud);

        // 8) HUD 글자를 모두 게임 글꼴로 (다른 빌더가 만든 글자까지 한 번에)
        HudStyle.ApplyFontToAll(hud);

        AssetDatabase.SaveAssets();
        EnsureSceneMetaWithFixedGuid(scenePath, sceneGuid);
        EditorSceneManager.SaveScene(scene, scenePath);
        if (addToBuildSettings)
        {
            AddSceneToBuildSettings(scenePath);
        }

        Debug.Log("[TestMapBuilder] 테스트 맵을 만들었습니다: " + scenePath + "  Play 버튼을 눌러 보세요.");
    }

    /// <summary>테스트 맵 바깥 지역(협곡)을 만든 결과: 함정, 보물, 환각 후보 자리.</summary>
    internal class OutdoorRegionParts
    {
        public Trap[] traps;
        public TreasurePickup[] treasures;
        public LootKind[] treasureKinds;
        public Transform[] fakeTrapSpots;
        public Transform[] fakeTreasureSpots;
    }

    /// <summary>
    /// 테스트 맵의 땅과 그 위의 모든 것(다리, 시작 캠프, 자연물, 함정, 보물, 환각 후보 자리)을 parent 아래에 만든다.
    /// 테스트 맵과 15분 원정 맵(첫 지역)이 같이 쓴다. extraClearSpots: 나무·풀을 비워 둘 자리를 더 줄 때 (없으면 null)
    /// </summary>
    internal static OutdoorRegionParts BuildOutdoorRegion(Transform world, TestMapMaterials materials, List<NatureDecorator.ClearSpot> extraClearSpots)
    {

        // 1) 땅과 경계
        TerrainMeshBuilder.Build(world, materials.grass, materials.path, materials.cliffRock);
        DistantLandBuilder.Build(world, materials.grass, materials.cliffRock); // 경계 너머 능선과 먼 산 (배경)
        BuildChasmRubble(world, materials);                                    // 협곡 바닥의 무너진 바위, 벽에 박힌 바위
        BuildBoundaryWalls(world);

        // 2) 사람이 만든 것: 다리와 캠프
        RopeBridgeBuilder bridge = new RopeBridgeBuilder(materials, 0f);
        bridge.Build(world);
        new CampBuilder(materials).Build(world);

        // 3) 놀이 요소 자리를 먼저 정하고, 그 자리는 나무·풀을 비워 둔다
        List<NatureDecorator.ClearSpot> clearSpots = new List<NatureDecorator.ClearSpot>
        {
            new NatureDecorator.ClearSpot(bridge.SouthEnd, 2.5f),
            new NatureDecorator.ClearSpot(bridge.NorthEnd, 2.5f),
        };
        TrapPlacement[] trapPlacements = GetTrapPlacements();
        for (int i = 0; i < trapPlacements.Length; i++)
        {
            clearSpots.Add(GetTrapClearSpot(trapPlacements[i]));
        }
        for (int i = 0; i < StepBoulderPositions.Length; i++)
        {
            clearSpots.Add(new NatureDecorator.ClearSpot(StepBoulderPositions[i], 2.2f));
        }
        for (int i = 0; i < FakeTrapSpotPositions.Length; i++)
        {
            clearSpots.Add(new NatureDecorator.ClearSpot(FakeTrapSpotPositions[i], 1.3f));
        }
        for (int i = 0; i < FakeTreasureSpotPositions.Length; i++)
        {
            clearSpots.Add(new NatureDecorator.ClearSpot(FakeTreasureSpotPositions[i], 1f));
        }
        List<Vector3> treasurePositions = GetTreasurePositions();
        for (int i = 0; i < treasurePositions.Count; i++)
        {
            clearSpots.Add(new NatureDecorator.ClearSpot(new Vector2(treasurePositions[i].x, treasurePositions[i].z), 1f));
        }

        for (int i = 0; i < TrailBushPositions.Length; i++)
        {
            clearSpots.Add(new NatureDecorator.ClearSpot(TrailBushPositions[i], 1.0f)); // 덤불 자리엔 나무를 세우지 않는다
        }
        clearSpots.AddRange(RewardSystemBuilder.GetClearSpots()); // 상자·유물 자리
        clearSpots.AddRange(MonsterSystemBuilder.GetTestMapClearSpots()); // 몬스터·돌무더기·가짜 몬스터 자리
        if (extraClearSpots != null)
        {
            clearSpots.AddRange(extraClearSpots); // 부르는 쪽이 더 놓을 것 (원정 맵의 망루 등)
        }

        // 4) 자연물. 바위 계단을 먼저 놓아야 그 주변에 풀이 자란다.
        NatureDecorator nature = new NatureDecorator(materials, clearSpots);
        Transform jumpRocks = new GameObject("JumpRocks").transform;
        jumpRocks.SetParent(world, false);
        for (int i = 0; i < StepBoulderPositions.Length; i++)
        {
            Vector3 top = nature.CreateStepBoulder(jumpRocks, "StepBoulder_" + (i + 1), StepBoulderPositions[i], StepBoulderHeights[i]);
            if (i > 0)
            {
                treasurePositions.Add(top); // 2, 3번째 바위 위 보물 (점프 연습 보상). 바위 꼭대기에 놓인다
            }
        }
        nature.Build(world);
        BuildTrailBushes(world, materials);

        // 5) 함정, 보물, 환각 후보 자리
        OutdoorRegionParts parts = new OutdoorRegionParts();
        parts.traps = BuildTraps(materials, trapPlacements, world);
        parts.treasures = BuildTreasures(materials, treasurePositions, world);
        parts.treasureKinds = TreasureKinds;
        CreateFakeSpots(world, out parts.fakeTrapSpots, out parts.fakeTreasureSpots);
        return parts;

    }

    // ---------------------------------------------------------------- 협곡 바위

    // 협곡 바닥에 무너져 내린 바위와, 벽 중간에 반쯤 박힌 바위 덩어리를 놓는다.
    // 높이 공식만으로 만든 벽은 회반죽을 바른 것처럼 매끈해 보여서 (art-mock 교훈) 바위 덩어리로 깨 준다.
    // 같은 seed라 매번 같은 자리에 놓인다. 바위끼리 겹치지 않게 x를 3m 넘게 띄운다.
    private static void BuildChasmRubble(Transform world, TestMapMaterials materials)
    {
        Transform parent = new GameObject("ChasmRubble").transform;
        parent.SetParent(world, false);
        System.Random random = new System.Random(9137);
        Mesh rockA = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_A", 1, 0.16f, 21);
        Mesh rockB = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        float limit = TestMapLayout.MapHalfSize - 4f; // 맵 끝(협곡을 메운 곳)은 비운다
        int index = 0;
        for (float x = -limit; x <= limit; x += 3.2f + (float)random.NextDouble() * 2.5f)
        {
            float center = TestMapLayout.ChasmCenterZ(x);
            float floorHalf = TestMapLayout.ChasmFloorHalfWidthAt(x);
            float topHalf = TestMapLayout.ChasmTopHalfWidthAt(x);

            // 바닥 바위: 벽 밑에 몰리게 (가운데보다 벽 가까이에 무너진 돌이 쌓인다)
            float side = random.NextDouble() < 0.5 ? -1f : 1f;
            float floorZ = center + side * floorHalf * (0.35f + 0.5f * (float)random.NextDouble());
            float size = 0.9f + (float)random.NextDouble() * 1.6f;
            PlaceRubble(parent, "FloorRock_" + index, index % 2 == 0 ? rockA : rockB, materials.cliffRock,
                x, floorZ, size, 0.3f, random);

            // 벽에 박힌 바위: 두 칸에 하나씩, 벽 중간 높이. 반 넘게 벽 속에 묻는다.
            if (index % 2 == 0)
            {
                float wallSide = -side;
                float wallZ = center + wallSide * (floorHalf + (topHalf - floorHalf) * 0.55f);
                // 벽 바위는 밟을 수 없게 충돌체를 뺀다: 예전엔 튀어나온 바위를 디딤돌 삼아 절벽을 걸어 내려갈 수 있었다 (테스트 지적).
                // 대신 70% 넘게 벽 속에 묻어 튀어나온 부분을 줄인다 (떨어지는 사람이 스쳐도 거의 티가 안 나게).
                GameObject wallRock = PlaceRubble(parent, "WallRock_" + index, rockB, materials.cliffRock, x + 0.8f, wallZ, 1.2f + (float)random.NextDouble(), 0.7f, random);
                Object.DestroyImmediate(wallRock.GetComponent<Collider>());
            }
            index++;
        }
        GameObjectUtility.SetStaticEditorFlags(parent.gameObject, StaticEditorFlags.BatchingStatic);
    }

    // 바위 하나: 땅 높이에 놓고 크기의 sinkRatio만큼 땅에 묻는다 (떠 보이지 않게).
    private static GameObject PlaceRubble(Transform parent, string name, Mesh mesh, Material material, float x, float z, float size, float sinkRatio, System.Random random)
    {
        float ground = TestMapLayout.GetSurfaceHeight(x, z);
        Vector3 scale = new Vector3(size, size * (0.55f + 0.3f * (float)random.NextDouble()), size * (0.8f + 0.3f * (float)random.NextDouble()));
        GameObject rock = NatureDecorator.CreateMeshObject(name, parent, mesh, material,
            new Vector3(x, ground - scale.y * sinkRatio, z), Quaternion.Euler(0f, (float)random.NextDouble() * 360f, (float)random.NextDouble() * 12f), scale);
        NatureDecorator.AddSolidCollider(rock); // 협곡 바닥·벽의 바위는 단단하다 (떨어진 사람이 바위를 뚫고 서 있지 않게)
        GameObjectUtility.SetStaticEditorFlags(rock, StaticEditorFlags.BatchingStatic);
        return rock;
    }

    // ---------------------------------------------------------------- 경계

    // 가장자리 언덕 중턱(맵 끝에서 3.5m 안쪽, 높이 약 2~3m)에 보이지 않는 벽을 세운다.
    // 예전엔 맵 맨 끝(언덕 꼭대기)에 있어서 언덕을 다 올라가 맵 밖 배경을 내려다볼 수 있었다 (테스트 지적: 너무 쉽게 올라온다).
    // 중턱에서 막히면 "비탈이 너무 가팔라 더 못 오른다"로 느껴진다.
    private static void BuildBoundaryWalls(Transform parent)
    {
        Transform walls = new GameObject("BoundaryWalls").transform;
        walls.SetParent(parent, false);
        float half = TestMapLayout.MapHalfSize - 3.5f;
        const float height = 40f;
        CreateInvisibleWall(walls, new Vector3(0f, 0f, half), new Vector3(half * 2f, height, 1f));
        CreateInvisibleWall(walls, new Vector3(0f, 0f, -half), new Vector3(half * 2f, height, 1f));
        CreateInvisibleWall(walls, new Vector3(half, 0f, 0f), new Vector3(1f, height, half * 2f));
        CreateInvisibleWall(walls, new Vector3(-half, 0f, 0f), new Vector3(1f, height, half * 2f));
    }

    private static void CreateInvisibleWall(Transform parent, Vector3 position, Vector3 size)
    {
        GameObject wall = new GameObject("InvisibleWall");
        wall.transform.SetParent(parent, false);
        wall.transform.localPosition = position;
        // 카메라 벽 검사에서 빼려고 Ignore Raycast 레이어에 둔다 (몸은 그대로 막힌다)
        wall.layer = IgnoreRaycastLayer;
        wall.AddComponent<BoxCollider>().size = size;
    }

    // ---------------------------------------------------------------- 함정과 보물

    private static Trap[] BuildTraps(TestMapMaterials materials, TrapPlacement[] placements, Transform world)
    {
        Transform parent = new GameObject("Traps").transform;
        parent.SetParent(world, false); // 지역을 끌 때 같이 꺼지게
        Transform supports = new GameObject("TrapSupports").transform; // 함정 주변 나무·바위 (환각과 상관없이 늘 보임)
        supports.SetParent(world, false);
        Trap[] traps = new Trap[placements.Length];

        for (int i = 0; i < placements.Length; i++)
        {
            TrapPlacement placement = placements[i];
            Vector2 p = placement.position;
            // 꺼지는 땅은 구덩이 가장자리 높이(파기 전 땅)에 덮개를 놓는다. 나머지는 실제 땅 높이.
            float ground = placement.kind == TrapKind.Pitfall
                ? TestMapLayout.GetHeightBeforePits(p.x, p.y)
                : TestMapLayout.GetSurfaceHeight(p.x, p.y);

            GameObject trap = TrapShapeBuilder.CreateTrapShape(placement.kind, "Trap_" + (i + 1) + "_" + placement.kind, parent, materials);
            trap.transform.SetPositionAndRotation(new Vector3(p.x, ground, p.y), Quaternion.Euler(0f, placement.yaw, 0f));
            if (placement.kind == TrapKind.SpikePlate || placement.kind == TrapKind.Snare)
            {
                // 땅에 깔리는 판은 비탈에 맞춰 눕힌다 (평평하면 한쪽이 튀어나와 보인다)
                TrapShapeBuilder.FitToGround(trap.transform);
            }
            Transform support = TrapShapeBuilder.CreateSupport(placement.kind, trap, supports, materials);
            traps[i] = TrapShapeBuilder.AddRealTrap(trap, placement.kind, materials);
            TrapShapeBuilder.LinkSupport(traps[i], support);
            if (placement.kind == TrapKind.Pitfall)
            {
                // 구덩이가 깊을수록 더 아프다: 1m = 10, 1.8m = 15, 3m = 25 (깊이 × 8, 최소 10)
                float depth = TestMapLayout.PitfallDepths[TestMapLayout.FindPitfallIndex(p)];
                SerializedObject trapData = new SerializedObject(traps[i]);
                trapData.FindProperty("damage").intValue = Mathf.Max(10, Mathf.RoundToInt(depth * 8f));
                trapData.ApplyModifiedPropertiesWithoutUndo();
            }
            // 함정은 움직이는 부품(가시, 통나무 등)이 있어서 Static으로 표시하지 않는다.
        }
        return traps;
    }

    private static NatureDecorator.ClearSpot GetTrapClearSpot(TrapPlacement placement)
    {
        TrapShapeBuilder.GetClearArea(placement.kind, out Vector3 localCenter, out float radius);
        Vector3 offset = Quaternion.Euler(0f, placement.yaw, 0f) * localCenter;
        return new NatureDecorator.ClearSpot(placement.position + new Vector2(offset.x, offset.z), radius);
    }

    // 보물 종류: GetTreasurePositions 순서 7곳 + 바위 계단 위 2곳. 금액은 종류로 정해진다 (RewardRules).
    // 쉽게 갈 수 있는 곳은 싼 것, 위험하거나 먼 곳은 비싼 것.
    // 2026-12-13 테스트 지적 ("돈이 뜬금없이 떨어져 있어"): 떨어진 돈(동전, 주머니)은 9곳 중 5곳 → 2곳으로 줄이고,
    // 남긴 2곳은 "죽은 모험가의 유품 자리"로 만든다 (돈은 상자에서도 얻는다). 나머지는 원석.
    // 우상 조각(똑바로 선 금빛 조각상)은 길 위에 뜬금없다는 지적(2026-12-13)으로 땅에서 뺐다: 유적·상자에서만 나온다.
    private static readonly LootKind[] TreasureKinds =
    {
        LootKind.RoughGem,        // 캠프 근처
        LootKind.RoughGem,        // 언덕 꼭대기
        LootKind.RoughGem,        // 가시 발판 바로 옆
        LootKind.RoughGem,        // 꺼지는 땅 너머
        LootKind.ExplorerPouch,   // 다리 건너편: 다리를 건너다 변을 당한 모험가의 흩어진 짐 (유품)
        LootKind.RoughGem,        // 남서쪽 구석
        LootKind.OldCoins,        // 북서쪽 숲 속: 길 잃고 쓰러진 모험가의 배낭 (유품)
        LootKind.RoughGem,        // 바위 계단 2번째 위
        LootKind.RoughGem,        // 바위 계단 3번째 위
    };

    // 바위 계단 위를 뺀 보물 자리 (바위 위 보물은 바위를 만든 뒤 더한다). 높이는 땅 표면.
    private static List<Vector3> GetTreasurePositions()
    {
        Vector2[] spots =
        {
            TestMapLayout.CampCenter + new Vector2(4.5f, 3.5f), // 시작 지점 근처 (먼저 주워 보라고)
            TestMapLayout.HillCenter,                            // 언덕 꼭대기
            SpikePlatePosition + new Vector2(1.6f, 0.4f),        // 함정 바로 옆 (욕심 테스트)
            new Vector2(3.3f, 24.5f),                            // 구덩이(꺼지는 땅) 바로 너머 (길에서 곧장 가면 빠진다)
            new Vector2(5.5f, 16.5f),                            // 다리 건너편
            new Vector2(-24f, -24f),                             // 남서쪽 구석
            new Vector2(-20f, 30f),                              // 북서쪽 숲 속
        };
        List<Vector3> positions = new List<Vector3>();
        for (int i = 0; i < spots.Length; i++)
        {
            float ground = TestMapLayout.GetSurfaceHeight(spots[i].x, spots[i].y);
            positions.Add(new Vector3(spots[i].x, ground, spots[i].y));
        }
        return positions;
    }

    private static TreasurePickup[] BuildTreasures(TestMapMaterials materials, List<Vector3> positions, Transform world)
    {
        Transform parent = new GameObject("Treasures").transform;
        parent.SetParent(world, false); // 지역을 끌 때 같이 꺼지게 지역 아래에 둔다
        TreasurePickup[] pickups = new TreasurePickup[positions.Count];
        for (int i = 0; i < positions.Count; i++)
        {
            LootKind kind = TreasureKinds[i % TreasureKinds.Length];
            GameObject treasure = CreateTreasureShape("Treasure_" + (i + 1), parent, materials, kind);
            // 놓는 방향을 자리마다 조금씩 돌려서 똑같은 모양이 반복돼 보이지 않게
            treasure.transform.SetPositionAndRotation(positions[i], Quaternion.Euler(0f, i * 73f, 0f));
            if (LootKindInfo.PaysGoldImmediately(kind))
            {
                // 유품 자리: 유품이 캠프(길) 쪽을 보게 돌리고, 뒤쪽에 바위를 기대어 "바람을 피해 쓰러진 자리"로 만든다
                Vector2 toCamp = TestMapLayout.CampCenter - new Vector2(positions[i].x, positions[i].z);
                float yaw = Mathf.Atan2(toCamp.x, toCamp.y) * Mathf.Rad2Deg;
                treasure.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                FallenExplorerRemainsBuilder.BuildShelter(parent, positions[i], yaw,
                    p => TestMapLayout.GetSurfaceHeight(p.x, p.y), materials);
            }
            else if (kind == LootKind.RoughGem && i < 7)
            {
                // 땅 위 원석(바위 계단 위 두 곳은 이미 바위 위라서 뺀다)도 길 한가운데 홀로 두지 않고 바위 곁에 둔다
                Vector2 toCamp = TestMapLayout.CampCenter - new Vector2(positions[i].x, positions[i].z);
                float yaw = Mathf.Atan2(toCamp.x, toCamp.y) * Mathf.Rad2Deg;
                FallenExplorerRemainsBuilder.BuildRockBeside(parent, positions[i], yaw,
                    p => TestMapLayout.GetSurfaceHeight(p.x, p.y), materials);
            }
            pickups[i] = treasure.GetComponent<TreasurePickup>(); // 번호와 서버 연결은 RewardSystemBuilder가 한다
        }
        return pickups;
    }

    /// <summary>
    /// 보물 모양 하나를 만든다: 닿는 범위(Trigger) + 줍는 보물 "Visual" + 주변 "Setting" + E키 줍기.
    /// 진짜 보물과 환각 속 가짜 보물이 이 함수 하나로 만들어진다. (줍기 안내도 똑같이 떠야 구분할 수 없다)
    /// 모양은 Map/LootShapeBuilder.cs 에 있다.
    /// </summary>
    private static GameObject CreateTreasureShape(string name, Transform parent, TestMapMaterials materials, LootKind kind)
    {
        return LootShapeBuilder.Create(kind, name, parent, materials);
    }

    // ---------------------------------------------------------------- 환각 시스템

    // 테스트 맵의 환각 후보 자리(빈 오브젝트)를 만든다.
    private static void CreateFakeSpots(Transform parent, out Transform[] fakeTrapSpots, out Transform[] fakeTreasureSpots)
    {
        // 후보 자리: 위치와 회전만 있는 빈 오브젝트
        Transform spots = new GameObject("HallucinationSpots").transform;
        spots.SetParent(parent, false);
        fakeTrapSpots = new Transform[FakeTrapSpotPositions.Length];
        for (int i = 0; i < FakeTrapSpotPositions.Length; i++)
        {
            Vector2 p = FakeTrapSpotPositions[i];
            fakeTrapSpots[i] = CreateSpot("FakeTrapSpot_" + (i + 1), spots,
                new Vector3(p.x, TestMapLayout.GetSurfaceHeight(p.x, p.y), p.y), i * 61f + 20f);
        }
        fakeTreasureSpots = new Transform[FakeTreasureSpotPositions.Length];
        for (int i = 0; i < FakeTreasureSpotPositions.Length; i++)
        {
            Vector2 p = FakeTreasureSpotPositions[i];
            // 진짜 보물처럼 땅 표면에 놓인다
            fakeTreasureSpots[i] = CreateSpot("FakeTreasureSpot_" + (i + 1), spots,
                new Vector3(p.x, TestMapLayout.GetSurfaceHeight(p.x, p.y), p.y), i * 67f);
        }
    }

    /// <summary>
    /// 환각 시스템 (서버 역할 + 이 컴퓨터 화면 쪽 + 가짜 물체 풀)을 만들고 연결한다.
    /// 지역별 테스트 씬(RegionTestSceneBuilder)도 자기 지역의 함정·후보 자리를 넘겨서 쓴다.
    /// </summary>
    internal static void BuildHallucinationSystem(TestMapMaterials materials, Trap[] traps, Transform[] fakeTrapSpots, Transform[] fakeTreasureSpots)
    {
        // 화면 쪽 + 가짜 물체 풀
        GameObject viewObject = new GameObject("LocalHallucinationView");
        HallucinationWobble wobble = viewObject.AddComponent<HallucinationWobble>();
        HallucinationView view = viewObject.AddComponent<HallucinationView>();
        PhantomObject[] trapPool = new PhantomObject[PhantomPoolSize];
        PhantomObject[] treasurePool = new PhantomObject[PhantomPoolSize];
        for (int i = 0; i < PhantomPoolSize; i++)
        {
            // 이름에 "Phantom"을 넣지 않는다. 멀티에서 이름이 힌트가 되지 않게 (디버그 때는 Hierarchy에서 구분 가능).
            // 가짜 함정은 받침(나무·바위)이 필요 없는 종류만 쓴다: 지금은 가시 발판.
            // 올가미는 숲 나무 한 그루가 받침이라(나무가 갑자기 생기면 이상하다) 가짜로 쓰지 않는다.
            // (예전 가짜 올가미는 어디서나 나타나 비탈에서 떠 보였다 → 테스트 지적)
            TrapKind phantomKind = TrapKind.SpikePlate;
            trapPool[i] = CreatePhantom(TrapShapeBuilder.CreateTrapShape(phantomKind, "TrapShape_" + (i + 1), viewObject.transform, materials));
            SerializedObject phantomData = new SerializedObject(trapPool[i]);
            phantomData.FindProperty("alignToGround").boolValue = true; // 가짜 함정도 나타나는 자리의 비탈에 맞춘다
            phantomData.ApplyModifiedPropertiesWithoutUndo();
            TrapShapeBuilder.AddIndoorPhantomLook(trapPool[i], materials); // 동굴·던전에선 풀 덮개 대신 바닥 돌판으로 보인다
            // 가짜 보물도 네 종류를 돌아가며 쓴다 (진짜와 같은 함수로 만든다)
            treasurePool[i] = CreatePhantom(CreateTreasureShape("TreasureShape_" + (i + 1), viewObject.transform, materials, (LootKind)(i % 4)));
            // 가짜 보석도 E키로 "줍는" 시늉이 되게: 잡는 순간 환각 화면에 "만졌다"고 알린다
            TreasurePickup phantomPickup = treasurePool[i].GetComponent<TreasurePickup>();
            EditorAssetUtility.SetReference(phantomPickup, "phantom", treasurePool[i]);
            EditorAssetUtility.SetReference(phantomPickup, "hallucinationView", view);
        }

        // 서버 역할 + 디버그 도구
        GameObject systemObject = new GameObject("HallucinationSystem");
        HallucinationAuthority authority = systemObject.AddComponent<HallucinationAuthority>();
        HallucinationDebugTools debugTools = systemObject.AddComponent<HallucinationDebugTools>();

        EditorAssetUtility.SetReferenceArray(authority, "realTraps", traps);
        EditorAssetUtility.SetReferenceArray(authority, "fakeTrapSpots", fakeTrapSpots);
        EditorAssetUtility.SetReferenceArray(authority, "fakeTreasureSpots", fakeTreasureSpots);
        EditorAssetUtility.SetReference(authority, "localPlayerView", view);

        EditorAssetUtility.SetReference(view, "authority", authority);
        EditorAssetUtility.SetReference(view, "wobble", wobble);
        EditorAssetUtility.SetReferenceArray(view, "worldTraps", traps);
        EditorAssetUtility.SetReferenceArray(view, "trapPool", trapPool);
        EditorAssetUtility.SetReferenceArray(view, "treasurePool", treasurePool);
        // 가짜 보물이 무너진 자리에 남는 모래 더미 (모래 결 무늬 + 바랜 모래색, 거의 무광)
        Material sandMound = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Effects", "M_FX_PhantomSandMound",
            new Color(0.78f, 0.69f, 0.53f), 0.05f, ProceduralTextureLibrary.GetGrain());
        EditorAssetUtility.SetReference(view, "sandMoundMaterial", sandMound);

        EditorAssetUtility.SetReference(debugTools, "authority", authority);
        EditorAssetUtility.SetReference(debugTools, "view", view);
    }

    private static Transform CreateSpot(string name, Transform parent, Vector3 position, float yaw)
    {
        Transform spot = new GameObject(name).transform;
        spot.SetParent(parent, false);
        spot.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        return spot;
    }

    internal static PhantomObject CreatePhantom(GameObject shape)
    {
        PhantomObject phantom = shape.AddComponent<PhantomObject>();
        EditorAssetUtility.SetReference(phantom, "visual", shape.transform.Find("Visual"));
        shape.SetActive(false); // 풀에 넣어 둔다. 환각 목록을 받으면 켜진다.
        return phantom;
    }

    // ---------------------------------------------------------------- 플레이어

    internal static Transform CreateSpawnPoint(Vector3 position)
    {
        Transform spawnPoint = new GameObject("SpawnPoint").transform;
        spawnPoint.position = position;
        return spawnPoint;
    }

    internal static GameObject CreatePlayer(Transform spawnPoint)
    {
        // 빈 오브젝트에 CharacterController(높이 2.2m)를 붙이고, 겉모습은 자식 "Visual"로 따로 만든다.
        // 이렇게 나누면 겉모습을 바꿔도 이동/충돌 코드는 그대로 둘 수 있다.
        GameObject player = new GameObject("Player");
        player.transform.position = spawnPoint.position;

        CharacterController controller = player.AddComponent<CharacterController>();
        controller.height = 2.2f; // 후드 꼭대기 높이 (2026-12 덩치를 키우며 2m에서 올림)
        // 반지름 0.5m: 통통한 몸통과 큰 배낭을 감싸는 크기.
        // CharacterController끼리는 서로 밀고 들어갈 수 없어서, 캐릭터 몸이 겹치지 않고 좁은 길에서는 서로 길을 막는다.
        controller.radius = 0.5f;
        controller.center = Vector3.zero;

        player.AddComponent<PlayerMovement>();
        PlayerHealth health = player.AddComponent<PlayerHealth>();
        player.AddComponent<FallDamage>(); // 높은 곳에서 떨어져 땅에 닿을 때 피해 (이유 없는 즉사 대신)
        player.AddComponent<PlayerWallet>();
        EditorAssetUtility.SetReference(health, "respawnPoint", spawnPoint);

        player.layer = IgnoreRaycastLayer;

        // 가면 원정대 캐릭터 겉모습 + 팔다리 움직임 스크립트를 붙인다.
        // 컨트롤러 중심이 몸 한가운데(높이 2.2m의 절반)이므로 발바닥은 -1.1m 위치다.
        MaskCrewCharacterBuilder.Build(player.transform, MaskCrewCharacterBuilder.RustCrew(), -1.1f);
        AddFirstPersonBodyHider(player.transform);
        return player;
    }

    // 1인칭: 머리·가면, 팔, 배낭, 목도리는 늘 숨기고(그림자는 남김), 몸통(배·허리띠·어깨끈)은 평소에 보이게 둔다.
    // 왜 몸통은 보이게 하나: 윗몸을 통째로 숨기면 아래를 볼 때 다리만 허공에 떠 보였다 (테스트 지적 2026-12-12).
    // 상자 열기처럼 몸을 숙이는 동작·사다리·매달림·쓰러짐 중에는 몸통이 카메라 앞으로 튀어나오므로
    // FirstPersonBodyHider가 그때만 몸통을 숨긴다. 손은 카메라에 붙은 손(FirstPersonHands)이 대신 보인다.
    // 다른 사람에게 보이는 내 모습은 네트워크 대원 프리팹이라 영향이 없다.
    private static void AddFirstPersonBodyHider(Transform player)
    {
        Transform visual = player.Find("Visual");
        Transform upperBody = visual.Find("UpperBody");
        FirstPersonBodyHider hider = visual.gameObject.AddComponent<FirstPersonBodyHider>();
        EditorAssetUtility.SetReferenceArray(hider, "hiddenParts", new[]
        {
            upperBody.Find("Head"),
            upperBody.Find("LeftArm"),
            upperBody.Find("RightArm"),
            upperBody.Find("Backpack"),
            upperBody.Find("Scarf"),
        });
        EditorAssetUtility.SetReference(hider, "torsoRoot", upperBody);
    }

    internal static void SetupCamera(Transform player)
    {
        Camera camera = Camera.main;
        camera.transform.position = player.position + new Vector3(0f, 0.7f, 0f);
        camera.transform.rotation = player.rotation;

        // 멀리까지 그릴수록 느려진다. 안개는 지역마다 130~190m에서 끝나므로 그보다 조금 멀리까지만 그린다.
        // (맵 밖 먼 산 메시가 안개 속으로 사라져야 하늘과 맞닿는 잘린 선이 안 보인다. 먼 산은 점 3,700개짜리 한 장이라 싸다)
        // 먼 산(DistantLandBuilder, 맵 가운데에서 150m)의 모서리까지 다 그려지게. 220이면 맵 끝에서 볼 때 먼 산이 잘려
        // 하늘에 뜬 띠처럼 보였다 (테스트 지적). 먼 산은 점이 적어서 거리를 늘려도 부담이 작다.
        camera.farClipPlane = 330f;

        // 1인칭 카메라: 눈 높이에 두고, 쓰러짐·매달림 때는 머리 피벗을 따라간다.
        PlayerCameraController cameraController = camera.gameObject.AddComponent<PlayerCameraController>();
        EditorAssetUtility.SetReference(cameraController, "target", player);
        EditorAssetUtility.SetReference(cameraController, "head", player.Find("Visual/UpperBody/Head"));
        // 함정이 가까이서 터지면 화면을 살짝 흔든다 (설정에서 끌 수 있다)
        camera.gameObject.AddComponent<CameraShake>();

        PlayerMovement movement = player.GetComponent<PlayerMovement>();
        EditorAssetUtility.SetReference(movement, "cameraTransform", camera.transform);

        // 1인칭 손: 줍기·상자 열기·사다리·랜턴 들기 때 화면 아래에서 손이 올라온다
        MaskCrewCharacterBuilder.BuildFirstPersonHands(camera.transform, player, MaskCrewCharacterBuilder.RustCrew());
    }

    // ---------------------------------------------------------------- HUD

    internal static Transform CreateHud(GameObject player)
    {
        GameObject canvasObject = new GameObject("HUD");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        // 화면 크기가 달라도 글자 크기 비율이 유지되게 한다 (기준 해상도 1920x1080).
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        // 높이 기준으로 크기를 맞춘다(match = 1). 개발용 글자(OnGUI)들도 "화면 높이 / 1080" 비율로 자리를 잡아서,
        // 가로 기준이면 21:9 같은 넓은 화면에서 HUD만 커져 개발용 글자와 겹친다. 둘의 기준을 같게 맞춘 것.
        scaler.matchWidthOrHeight = 1f;
        // GraphicRaycaster(클릭 감지)는 누를 버튼이 없어서 붙이지 않는다. 그만큼 가볍다.

        // 체력은 숫자가 들어간 체력 막대(DamageFeedbackBuilder)가 왼쪽 위에 보여 준다.
        // 돈(내 골드)은 체력 막대를 가리지 않게 오른쪽 위에 둔다.
        // 둥근 판 + 금화 그림 + 금액 글자 (글자만 덩그러니 있던 것을 판으로 감싼다)
        RectTransform moneyPanel = HudStyle.MakePanel("MoneyPanel", canvasObject.transform);
        moneyPanel.anchorMin = new Vector2(1f, 1f);
        moneyPanel.anchorMax = new Vector2(1f, 1f);
        moneyPanel.pivot = new Vector2(1f, 1f);
        moneyPanel.anchoredPosition = new Vector2(-30f, -26f);
        moneyPanel.sizeDelta = new Vector2(250f, 52f);
        HudStyle.MakeIcon("CoinIcon", moneyPanel, HudSprites.Coin, new Vector2(10f, -8f), 36f);

        Text moneyText = CreateHudText("MoneyText", moneyPanel, Vector2.zero);
        RectTransform moneyRect = moneyText.rectTransform;
        moneyRect.anchorMin = new Vector2(1f, 1f);
        moneyRect.anchorMax = new Vector2(1f, 1f);
        moneyRect.pivot = new Vector2(1f, 1f);
        moneyRect.anchoredPosition = new Vector2(-16f, -4f);
        moneyRect.sizeDelta = new Vector2(180f, 44f);
        moneyText.alignment = TextAnchor.MiddleRight;
        moneyText.fontSize = 30;
        moneyText.resizeTextForBestFit = true; // 큰 금액도 칸을 넘지 않게 줄여 쓴다
        moneyText.resizeTextMinSize = 16;
        moneyText.resizeTextMaxSize = 30;
        moneyText.color = new Color(0.98f, 0.93f, 0.82f);

        PlayerHud hud = canvasObject.AddComponent<PlayerHud>();
        EditorAssetUtility.SetReference(hud, "playerHealth", player.GetComponent<PlayerHealth>());
        EditorAssetUtility.SetReference(hud, "playerWallet", player.GetComponent<PlayerWallet>());
        EditorAssetUtility.SetReference(hud, "moneyText", moneyText);
        return canvasObject.transform;
    }

    internal static Text CreateHudText(string name, Transform parent, Vector2 topLeftOffset)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);

        // 왼쪽 위 모서리를 기준점으로 잡는다.
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = topLeftOffset;
        rect.sizeDelta = new Vector2(500f, 50f);

        Text text = textObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 36;
        text.color = Color.white;
        text.raycastTarget = false; // 클릭을 받을 필요가 없는 글자는 꺼야 UI 검사 비용이 줄어든다.

        // 밝은 바닥 위에서도 읽히도록 검은 그림자.
        Shadow shadow = textObject.AddComponent<Shadow>();
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    // ---------------------------------------------------------------- 도움 함수

    // 새 씬에 기본으로 들어 있는 해(Directional Light)를 찾는다.
    // 모닥불 빛(Point Light)도 있으므로 종류를 확인해서 고른다.
    internal static Light FindSun()
    {
        Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i].type == LightType.Directional)
            {
                return lights[i];
            }
        }
        return null;
    }

    // 열려 있는 씬이 이 도구가 만드는 씬 하나뿐인지 (또는 저장 안 한 새 씬뿐인지).
    // 지역별 테스트 씬도 같은 규칙을 쓴다 (매번 새로 만드는 결과물이라 변경을 묻지 않고 버린다).
    internal static bool IsOnlyGeneratedSceneOpen(string scenePath)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene open = SceneManager.GetSceneAt(i);
            bool isGenerated = open.path == scenePath || open.path == ScenePath
                || open.path.StartsWith("Assets/_Project/Scenes/Regions/") || string.IsNullOrEmpty(open.path);
            if (!isGenerated && open.isDirty)
            {
                return false;
            }
        }
        return true;
    }

    // 테스트 맵 씬의 GUID를 항상 SceneGuid로 맞춘다.
    // 유니티는 씬을 저장하면서 옆에 있는 .meta의 GUID를 그대로 쓴다. 그래서 .meta를 먼저 써 두면 몇 번을 새로 만들어도 번호가 같다.
    // 이미 다른 번호로 만들어진 씬(예전 버전에서 만든 것)이 있으면 지우고 다시 맞춘다.
    // (지금 열린 씬은 저장 안 한 새 씬이라 옛 파일을 지워도 안전하다)
    internal static void EnsureSceneMetaWithFixedGuid(string scenePath, string sceneGuid)
    {
        if (AssetDatabase.AssetPathToGUID(scenePath) == sceneGuid)
        {
            return;
        }
        if (File.Exists(scenePath))
        {
            AssetDatabase.DeleteAsset(scenePath); // 씬과 .meta를 같이 지운다
        }

        // 유니티 에디터의 현재 폴더는 프로젝트 폴더라서 "Assets/..." 경로를 그대로 쓸 수 있다.
        string metaPath = scenePath + ".meta";
        File.WriteAllText(metaPath,
            "fileFormatVersion: 2\n" +
            "guid: " + sceneGuid + "\n" +
            "DefaultImporter:\n" +
            "  externalObjects: {}\n" +
            "  userData: \n" +
            "  assetBundleName: \n" +
            "  assetBundleVariant: \n");
    }

    /// <summary>
    /// 씬을 빌드 설정 맨 뒤에 넣는다 (이미 있으면 그대로). 멀티플레이(Netcode)는 빌드 설정에 있는 씬만 쓸 수 있어서,
    /// 없으면 Play 때 "Add Scene to Scenes in Build" 창이 뜬다. 원정 맵이 쓴다.
    /// </summary>
    internal static void AppendSceneToBuildSettings(string path)
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        for (int i = 0; i < scenes.Length; i++)
        {
            if (scenes[i].path == path)
            {
                return; // 이미 등록됨 (저장소의 ProjectSettings에 미리 넣어 두어서 보통 여기서 끝난다)
            }
        }
        EditorBuildSettingsScene[] updated = new EditorBuildSettingsScene[scenes.Length + 1];
        System.Array.Copy(scenes, updated, scenes.Length);
        updated[scenes.Length] = new EditorBuildSettingsScene(path, true);
        EditorBuildSettings.scenes = updated;
    }

    private static void AddSceneToBuildSettings(string path)
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        for (int i = 0; i < scenes.Length; i++)
        {
            if (scenes[i].path == path)
            {
                return; // 이미 등록됨
            }
        }

        // 테스트 맵을 맨 앞(게임 시작 씬)에 둔다.
        EditorBuildSettingsScene[] updated = new EditorBuildSettingsScene[scenes.Length + 1];
        updated[0] = new EditorBuildSettingsScene(path, true);
        System.Array.Copy(scenes, 0, updated, 1, scenes.Length);
        EditorBuildSettings.scenes = updated;
    }

}
