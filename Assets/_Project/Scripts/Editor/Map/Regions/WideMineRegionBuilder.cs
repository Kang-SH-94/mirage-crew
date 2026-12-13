// =============================================================================
// WideMineRegionBuilder.cs  (에디터 전용)
// 역할: "I 버려진 노천 광산" 지역(약 15분, 300m x 300m)을 만든다. 설계도는 WideMineLayout.cs.
//       계단식 구덩이 땅(50m 조각 36개, 층 벽은 화강암·붉은 지층 띠), 나선 운반로, 수직갱 망루와 광부 야영지,
//       1층→2층 사다리 지름길, 1층 수레 마당(레일·광차·판자로 막은 옛 갱도), 운반로 등불 기둥, 바닥 고인 물,
//       시작 캠프·2층 쉼터·출구 갱도, 보물 21개, 함정 11개, 환각 후보 자리를 놓는다.
// 붙이는 곳: 어디에도 붙이지 않는다. WideThemeSceneBuilder가 부른다.
//
// 심리전 장치 (CLAUDE.md 0번, "누가 무엇을 모르게 되나"):
//   - 높은 자리 = 정보: 위층에 선 사람은 아래층 대원의 행동(보물 줍기, 함정 밟기)을 내려다보지만, 아래에서는 위가 잘 안 보인다.
//   - 사다리 지름길: 한 사람씩만 오르내린다. 위·아래 끝에 가시 발판이 있어, 먼저 내려간 사람이 "괜찮다"고 해도 믿을지 고르게 된다.
//   - 굴러오는 바위(운반로 셋): 밟은 사람이 아니라 3.5m 앞사람을 친다 → "누가 밟았지?"
//   - 벽 창(갈림길 둘): 좁은 길에서 앞장설지 뒤따를지 고르게 한다.
//
// 성능 (CLAUDE.md 1번):
//   - 땅은 50m 조각으로 나눠 화면 밖은 안 그린다. 층 벽은 땅 메시의 일부(따로 만든 벽 메시 없음).
//   - 레일 침목·등불 같은 반복 부품은 같은 메시를 돌려 쓰고, 작은 부품은 그림자를 끈다.
//   - 등불은 발광 머티리얼만 (점 조명 없음). 불빛은 출구 화로와 캠프 모닥불만.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class WideMineRegionBuilder
{
    public const int DefaultSeed = 20261215;
    private const string Label = "[버려진 광산]";
    private const string ThemeFolder = "Assets/_Project/Art/Materials/Map/Mine/Theme";

    private static TestMapMaterials m;
    private static Material rustMetal, sumpWater, benchGravel, spoilGravel, strataRock, lampGlow, oreRock;

    public static WideRegionKit.Result Build(Transform parent, TestMapMaterials materials, int seed)
    {
        WideRegionKit.Begin(materials, WideMineLayout.Height);
        ThemeMeshKit.ResetCache();
        m = materials;
        CreateThemeMaterials();
        MapSeed mapSeed = new MapSeed(seed);
        Transform root = new GameObject("Region_Mine").transform;
        root.SetParent(parent, false);

        WideRegionKit.BuildGround(root, "Mine", new[] { m.grass, m.path, m.cliffRock, benchGravel, spoilGravel, strataRock },
            SurfaceLayers, SteepKind);
        Physics.SyncTransforms();

        // ---- 자리 정하기 ----
        Vector2[] lootSpots = LootSpots();
        Vector2[] chestSpots =
        {
            WideMineLayout.RestCamp + new Vector2(4f, -4.5f),                  // 0 작은 궤짝: 2층 쉼터
            WideMineLayout.HeadframeCampEnd + new Vector2(-3f, 3.5f),          // 1 큰 보물상자: 광부 야영지 끝 (막다른 길)
            WideMineLayout.CartYardEnd + new Vector2(-2.5f, -3f),              // 2 보통 상자: 수레 마당 끝, 막힌 갱도 앞
            WideMineLayout.PitPoint(170f, 0.25f),                              // 3 보통 상자: 구덩이 바닥 서쪽
        };
        Vector2[] relicSpots = { new Vector2(-3f, 10f) }; // 바닥 고인 물가 (먼저 온 탐험가가 쓰러진 자리)

        List<NatureDecorator.ClearSpot> clear = new List<NatureDecorator.ClearSpot>
        {
            new NatureDecorator.ClearSpot(WideMineLayout.StartCamp, WideMineLayout.CampClearRadius + 2f),
            new NatureDecorator.ClearSpot(WideMineLayout.RestCamp, WideMineLayout.LandingRadius),
            new NatureDecorator.ClearSpot(WideMineLayout.ExitMouth, 10f),
            new NatureDecorator.ClearSpot(WideMineLayout.HeadframeCampEnd, 9f),
            new NatureDecorator.ClearSpot(WideMineLayout.Headframe, 9f),
            new NatureDecorator.ClearSpot(WideMineLayout.CartYardEnd, 8f),
            new NatureDecorator.ClearSpot(WideMineLayout.LadderTop, 5f),
            new NatureDecorator.ClearSpot(WideMineLayout.LadderFoot, 5f),
            new NatureDecorator.ClearSpot(new Vector2(WideMineLayout.SumpPool.x, WideMineLayout.SumpPool.y), WideMineLayout.SumpPool.z + 2f),
        };
        AddClearSpots(clear, lootSpots, 2.2f);
        AddClearSpots(clear, chestSpots, 2.6f);
        AddClearSpots(clear, relicSpots, 2.2f);

        // ---- 장소 ----
        Transform places = new GameObject("Places").transform;
        places.SetParent(root, false);
        WideRegionKit.BuildStartCamp(places, WideMineLayout.StartCamp + new Vector2(-4.5f, -1.5f));
        WideRegionKit.BuildRestCamp(places, WideMineLayout.RestCamp);
        WideRegionKit.BuildExit(places, WideMineLayout.ExitMouth, WideMineLayout.PitFloor, m.cliffRock, WideMineLayout.ExitTunnelDepth, 251);
        WideRegionKit.BuildSignposts(places, WideMineLayout.MainPath, WideMineLayout.AllPaths, new[] { 3, 10, 14, 30 });
        BuildHeadframe(places);
        BuildMinerShacks(places);
        BuildLadder(places);
        BuildCartYard(places);
        BuildHaulRoadLamps(places);
        BuildBenchDebris(places, mapSeed.Stream("mine/debris"), clear);
        BuildSump(root);

        // ---- 자연물 ----
        Transform nature = new GameObject("Nature").transform;
        nature.SetParent(root, false);
        BuildMineNature(nature, clear, mapSeed);
        // 가장자리 능선 발치의 무너진 돌무더기 (BorderRidgeShape 시안: 곧은 벽 대신 자연 능선)
        BorderRidgeShape.BuildFootScree(nature, WideMineLayout.Height, WideMineLayout.BorderStart, WideRegionKit.HalfSize - 2f, m.boulder, mapSeed.Stream("mine/borderScree"),
            (x, z) => WideRegionKit.NearExitTunnel(x, z, WideMineLayout.ExitMouth, WideMineLayout.ExitTunnelDepth));

        // ---- 보물·함정·환각 자리 ----
        RegionBuildResult region = new RegionBuildResult
        {
            style = RegionStyle.Mine,
            root = root,
            entrance = WideRegionKit.Ground(WideMineLayout.StartCamp + new Vector2(0f, 3f)),
            exit = WideRegionKit.Ground(WideMineLayout.ExitMouth),
            groundHeight = WideMineLayout.Height,
            look = RegionLightingSetup.CreateLook(RegionStyle.Mine, materials),
        };
        Vector3[] treasurePositions = new Vector3[lootSpots.Length];
        for (int i = 0; i < lootSpots.Length; i++)
        {
            treasurePositions[i] = WideRegionKit.Ground(lootSpots[i]);
        }
        // 광산에는 원석 결정과 광부가 흘린 동전·주머니가 많다
        // 땅에 놓이는 보물은 여행 중 떨어뜨렸을 법한 것(동전, 주머니, 원석)만 둔다. 우상 조각은 유적 신전에서만 (2026-12-13 테스트 지적).
        LootKind[] kindCycle = { LootKind.RoughGem, LootKind.OldCoins, LootKind.RoughGem, LootKind.ExplorerPouch, LootKind.RoughGem };
        region.treasureKinds = new LootKind[treasurePositions.Length];
        for (int i = 0; i < region.treasureKinds.Length; i++)
        {
            region.treasureKinds[i] = kindCycle[i % kindCycle.Length];
        }
        region.treasures = RegionContentBuilder.BuildTreasures(root, materials, treasurePositions, region.treasureKinds);

        region.traps = BuildTraps(root, lootSpots, chestSpots);
        Vector2[][] p = WideMineLayout.AllPaths;
        region.fakeTrapSpots = RegionContentBuilder.CreateSpots(root, "FakeTrapSpot", new[]
        {
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[0], 1, 0.5f, 0f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[0], 12, 0.5f, 0f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[0], 19, 0.5f, 0f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[1], 3, 0.5f, 0f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[2], 2, 0.5f, 0f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[3], 2, 0.5f, 0f)),
        });
        // 가짜 보물: 내려다보이는 아래층·막다른 층 끝 (위에서 보고 "저기 있다"며 돌아 내려가게 만드는 자리)
        region.fakeTreasureSpots = RegionContentBuilder.CreateSpots(root, "FakeTreasureSpot", new[]
        {
            WideRegionKit.Ground(WideMineLayout.PitPoint(200f, 0.64f)),
            WideRegionKit.Ground(WideMineLayout.PitPoint(250f, 0.84f)),
            WideRegionKit.Ground(WideMineLayout.PitPoint(80f, 0.47f)),
            WideRegionKit.Ground(WideMineLayout.PitPoint(10f, 0.22f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[3], 2, 0.5f, 6f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[1], 1, 0.5f, -5f)),
        });

        WideRegionKit.BuildBounds(root);
        WideRegionKit.AddDistanceCulling(root, Label, "Nature/Trees", "Nature/Rocks", "Places/BenchDebris", "Places/HaulRoadLamps");

        float[] chestYaws = new float[chestSpots.Length];
        for (int i = 0; i < chestSpots.Length; i++)
        {
            chestYaws[i] = WideRegionKit.YawTowardPath(WideMineLayout.AllPaths, chestSpots[i]);
        }
        return new WideRegionKit.Result
        {
            region = region,
            chestPositions = chestSpots,
            chestYaws = chestYaws,
            relicPositions = relicSpots,
            relicDeliveryCenter = WideRegionKit.Ground(WideMineLayout.RestCamp),
            campRadius = WideMineLayout.CampClearRadius,
            routes = Routes(),
            mainPath = WideMineLayout.MainPath,
            label = Label,
        };
    }

    // ------------------------------------------------------------------ 머티리얼

    private static void CreateThemeMaterials()
    {
        // 녹슨 쇠 (레일, 광차, 도르래 바퀴, 함석 지붕): Poly Haven metal_plate_02 (CC0)
        rustMetal = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Mine_Rust", "rusty-metal", TestMapMaterials.HexColor("#9A7A68"), 0.3f, 1f, 0.8f);
        // 바닥 고인 물: 광물이 녹아 탁한 청록 회색 (채도 낮게, 반투명 = 얕은 물가 바닥이 비친다)
        sumpWater = WideRegionKit.TransparentWaterMaterial(ThemeFolder, "M_Mine_SumpWater", new Color(0.36f, 0.46f, 0.44f, 0.82f), 0.92f);
        // 층 바닥: 다져진 잔자갈 (길보다 조금 어둡고 거칠다)
        benchGravel = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Mine_BenchGravel", "gravel-path", TestMapMaterials.HexColor("#B4A89A"), 0.08f, 1f, 1f);
        // 버력 더미: 굵은 돌 부스러기
        spoilGravel = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Mine_Spoil", "damp-rocky-ground", TestMapMaterials.HexColor("#A89A8C"), 0.05f, 1f, 1f);
        // 붉은 지층: 층 벽 둘(1층→2층, 3층→바닥)에 붉은 사암 결 (구덩이 벽이 한 가지 회색으로 보이지 않게, 화강암 벽과 번갈아)
        strataRock = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Mine_Strata", "red-sandstone-cliff", TestMapMaterials.HexColor("#A08A80"), 0.1f, 0.6f, 1f);
        // 등불 유리: 아주 은은한 주황 (깜빡임 없음, 눈 피로 규칙)
        lampGlow = RegionMeshKit.GlowMaterial("M_Mine_LampGlow", "#FFB070", 0.9f);
        // 광차에 실린 광석: 푸른빛이 도는 어두운 돌 (흙빛 바닥과 구분되게)
        oreRock = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Mine_Ore", "granite", TestMapMaterials.HexColor("#7C8288"), 0.15f, 1f, 1f);
    }

    // 0 = 자연 흙, 1 = 길, 2 = 가파른 바위(화강암), 3 = 층 바닥 자갈, 4 = 버력 더미, 5 = 붉은 지층 벽(가파른 곳).
    // 가파른 곳(2, 5)은 세모 면 기울기로 먼저 고르고(SteepKind), 나머지는 경계 함수 층으로 구불구불하게 자른다. 앞의 층이 먼저 이긴다.
    private static readonly GroundSurfaceClip.Layer[] SurfaceLayers =
    {
        new GroundSurfaceClip.Layer(1, (x, z) => WideRegionKit.PathField(WideMineLayout.DistanceFromPaths(x, z), x, z)),
        new GroundSurfaceClip.Layer(4, SpoilHeapField),
        new GroundSurfaceClip.Layer(3, PitFloorField),
    };

    private static int SteepKind(float x, float z, Vector3 faceNormal)
    {
        if (faceNormal.y >= 0.72f)
        {
            return -1;
        }
        return IsStrataWall(x, z) ? 5 : 2;
    }

    // 버력 더미: 더미 반지름 안이면서 높이 1.2m 위 (더미 둘레 흙은 자연 흙). 둘 중 작은 값 = 두 조건을 다 만족해야 양수.
    private static float SpoilHeapField(float x, float z)
    {
        float aboveBase = (WideMineLayout.Height(x, z) - 1.2f) * 4f;
        float best = float.MinValue;
        for (int i = 0; i < WideMineLayout.SpoilHeaps.Length; i++)
        {
            Vector4 heap = WideMineLayout.SpoilHeaps[i];
            best = Mathf.Max(best, heap.z - new Vector2(x - heap.x, z - heap.y).magnitude);
        }
        return Mathf.Min(best, aboveBase) + GroundSurfaceClip.EdgeNoise(x, z, 19.4f) * 0.6f;
    }

    // 층 바닥 자갈: 구덩이 맨 바깥 벽(WallRatios[0]) 안쪽. 비율 거리를 미터쯤으로 바꿔(동서 반지름 곱) 잡음과 섞는다.
    private static float PitFloorField(float x, float z)
    {
        float ratio = WideMineLayout.PitRatio(x, z, out _);
        return (WideMineLayout.WallRatios[0] - ratio) * WideMineLayout.PitRadiusX + GroundSurfaceClip.EdgeNoise(x, z, 27.2f) * 0.8f;
    }

    // 붉은 지층 벽: 1층→2층 벽과 3층→바닥 벽 (벽 하나를 통째로 같은 재질로).
    // 높이로 띠를 나누면 벽 땅 삼각형이 세로로 길어(1m 폭에 3m 높이) 경계가 큰 톱니처럼 보였다 → 벽 단위로 나눈다.
    private static bool IsStrataWall(float x, float z)
    {
        float ratio = WideMineLayout.PitRatio(x, z, out _);
        int nearest = 0;
        for (int i = 1; i < WideMineLayout.WallRatios.Length; i++)
        {
            if (Mathf.Abs(ratio - WideMineLayout.WallRatios[i]) < Mathf.Abs(ratio - WideMineLayout.WallRatios[nearest]))
            {
                nearest = i;
            }
        }
        return nearest == 1 || nearest == 3;
    }

    // ------------------------------------------------------------------ 자리

    // 보물 21곳: 층마다 길에서 4~10m 떨어진 평평한 곳. 막다른 길 끝마다 둘~셋. (자리는 파이썬으로 기울기·높이를 확인했다)
    private static Vector2[] LootSpots()
    {
        Vector2[] main = WideMineLayout.MainPath;
        Vector2 headframeEnd = WideMineLayout.HeadframeCampEnd;
        Vector2 cartEnd = WideMineLayout.CartYardEnd;
        return new[]
        {
            WideRegionKit.BesidePath(main, 1, 0.5f, 6f),                                  // 0 시작 들판
            WideRegionKit.BesidePath(main, 2, 0.5f, -6f),                                 // 1
            WideRegionKit.BesidePath(WideMineLayout.HeadframeBranch, 1, 0.5f, -6f),       // 2 가장자리 길
            headframeEnd + new Vector2(3f, -3.5f),                                        // 3 광부 야영지
            headframeEnd + new Vector2(-4f, -2f),                                         // 4
            WideMineLayout.Headframe + new Vector2(4f, -3f),                              // 5 수직갱 망루 발치
            WideMineLayout.PitPoint(-25f, 0.875f),                                        // 6 1층
            WideMineLayout.PitPoint(-12f, 0.875f),                                        // 7 1층 사다리 위 근처
            WideMineLayout.PitPoint(70f, 0.80f),                                          // 8 수레 마당 가는 길
            cartEnd + new Vector2(2f, -3f),                                               // 9 수레 마당 끝
            WideMineLayout.PitPoint(160f, 0.84f),                                         // 10 1층 서쪽 (길 없는 고리)
            WideMineLayout.PitPoint(230f, 0.83f),                                         // 11 1층 남서쪽
            WideMineLayout.PitPoint(100f, 0.69f),                                         // 12 2층 북쪽
            WideMineLayout.RestCamp + new Vector2(5f, -2f),                               // 13 2층 쉼터
            WideMineLayout.PitPoint(300f, 0.64f),                                         // 14 2층 남쪽 (길 없는 고리)
            WideMineLayout.PitPoint(30f, 0.67f),                                          // 15 사다리 밑 2층
            WideMineLayout.PitPoint(185f, 0.44f),                                         // 16 3층 서쪽
            WideMineLayout.PitPoint(320f, 0.47f),                                         // 17 3층 남동쪽
            WideMineLayout.SumpEnd + new Vector2(2f, -2f),                                // 18 바닥 고인 물가
            WideMineLayout.PitPoint(140f, 0.25f),                                         // 19 바닥 서쪽
            WideMineLayout.PitPoint(90f, 0.47f),                                          // 20 출구 갱도 위 북쪽 턱 (돌아서 올라가야 한다)
        };
    }

    private static void AddClearSpots(List<NatureDecorator.ClearSpot> list, Vector2[] spots, float radius)
    {
        for (int i = 0; i < spots.Length; i++)
        {
            list.Add(new NatureDecorator.ClearSpot(spots[i], radius));
        }
    }

    private static bool NearClearSpot(List<NatureDecorator.ClearSpot> clear, Vector2 p, float margin)
    {
        for (int i = 0; i < clear.Count; i++)
        {
            if ((clear[i].center - p).magnitude < clear[i].radius + margin)
            {
                return true;
            }
        }
        return false;
    }

    // 함정 11개 (CLAUDE.md 11번: 사람이 실제로 밟을 자리에만):
    //   굴러오는 바위 3 (운반로 1·2·3층 평지: 층 벽 밑 돌무더기에서 굴러 길을 가로지른다)
    //   벽 창 2 (갈림길의 좁은 길목), 이빨 덫 3 (보물 앞), 가시 발판 3 (사다리 위·아래 끝, 수레 마당 상자 앞)
    private static Trap[] BuildTraps(Transform root, Vector2[] lootSpots, Vector2[] chestSpots)
    {
        Transform traps = new GameObject("Traps").transform;
        traps.SetParent(root, false);
        Transform supports = new GameObject("TrapSupports").transform;
        supports.SetParent(root, false);
        Vector2[][] paths = WideMineLayout.AllPaths;
        Vector2[] main = WideMineLayout.MainPath;

        List<TrapKind> kinds = new List<TrapKind>();
        List<Vector2> spots = new List<Vector2>();
        List<float> yaws = new List<float>();
        void Add(TrapKind kind, Vector2 spot, float yaw)
        {
            kinds.Add(kind);
            spots.Add(spot);
            yaws.Add(yaw);
        }

        // 굴러오는 바위: 둔덕(바위가 얹힌 곳)은 함정의 왼쪽(-X)에 생긴다 → 왼쪽이 층 벽(바깥), 오른쪽이 구덩이 안쪽이 되게 방향을 고른다
        int[] boulderSegments = { 8, 15, 22 };
        for (int i = 0; i < boulderSegments.Length; i++)
        {
            int s = boulderSegments[i];
            Vector2 at = Vector2.Lerp(main[s], main[s + 1], 0.45f);
            Add(TrapKind.RollingBoulder, at, YawWithRightSideInward(main[s], main[s + 1], at));
        }
        // 벽 창: 수레 마당 길, 광부 야영지 가는 길 (길 방향으로)
        Add(TrapKind.SpearWall, Vector2.Lerp(paths[1][2], paths[1][3], 0.5f), WideRegionKit.PathYaw(paths[1], 2));
        Add(TrapKind.SpearWall, Vector2.Lerp(paths[3][2], paths[3][3], 0.5f), WideRegionKit.PathYaw(paths[3], 2));
        // 이빨 덫: 보물 앞
        Add(TrapKind.JawTrap, WideRegionKit.InFrontToward(paths, lootSpots[7], 1.4f), 20f);
        Add(TrapKind.JawTrap, WideRegionKit.InFrontToward(paths, lootSpots[12], 1.4f), 75f);
        Add(TrapKind.JawTrap, WideRegionKit.InFrontToward(paths, lootSpots[16], 1.4f), 130f);
        // 가시 발판: 사다리 위 끝(1층, 사다리에서 1.6m 안쪽 땅) · 아래 끝(2층) · 수레 마당 상자 앞
        Add(TrapKind.SpikePlate, WideMineLayout.LadderTop + new Vector2(1.8f, 0f), 90f);
        Add(TrapKind.SpikePlate, WideMineLayout.LadderFoot + new Vector2(-1.6f, 0f), 90f);
        Add(TrapKind.SpikePlate, WideRegionKit.InFrontToward(paths, chestSpots[2], 2f), 30f);

        Trap[] result = new Trap[spots.Count];
        for (int i = 0; i < spots.Count; i++)
        {
            result[i] = TrapPlacer.Place(kinds[i], "Trap_" + (i + 1) + "_" + kinds[i], traps, supports, m,
                WideRegionKit.Ground(spots[i]), yaws[i], pathDistance: (x, z) => WideRegionKit.DistanceFromPaths(paths, x, z, out _));
        }
        return result;
    }

    // 길 a→b 방향(또는 반대)으로 서서 오른쪽(+X)이 구덩이 가운데 쪽이 되는 방향 (도)
    private static float YawWithRightSideInward(Vector2 a, Vector2 b, Vector2 at)
    {
        Vector2 forward = (b - a).normalized;
        float yaw = Mathf.Atan2(forward.x, forward.y) * Mathf.Rad2Deg;
        Vector2 right = new Vector2(Mathf.Cos(yaw * Mathf.Deg2Rad), -Mathf.Sin(yaw * Mathf.Deg2Rad));
        Vector2 inward = WideMineLayout.PitCenter - at;
        return Vector2.Dot(right, inward) >= 0f ? yaw : yaw + 180f;
    }

    private static List<ProtectedZoneCheck.Route> Routes()
    {
        List<Vector2> main = new List<Vector2>(WideMineLayout.MainPath);
        main.Add(WideMineLayout.ExitMouth + Vector2.up * (WideMineLayout.ExitTunnelDepth - 1.5f));
        // 굴 안(곧은 굴 끝 → 꺾인 굴 끝)까지 사람 몸으로 걸어 보고, 그 안의 장식을 치운다 (2026-12-13 테스트: 굴 깊숙이 돌덩이)
        WideRegionKit.AddExitTunnelRoute(main, WideMineLayout.ExitMouth, WideMineLayout.ExitTunnelDepth);
        float width = WideRegionKit.PathHalfWidth + 0.2f;
        return new List<ProtectedZoneCheck.Route>
        {
            new ProtectedZoneCheck.Route { name = "광산 본길(운반로)", points = main.ToArray(), halfWidth = width },
            new ProtectedZoneCheck.Route { name = "수레 마당 갈림길", points = WideMineLayout.CartYardBranch, halfWidth = width },
            new ProtectedZoneCheck.Route { name = "사다리 밑 2층 길", points = WideMineLayout.LadderFootPath, halfWidth = width },
            new ProtectedZoneCheck.Route { name = "광부 야영지 갈림길", points = WideMineLayout.HeadframeBranch, halfWidth = width },
            new ProtectedZoneCheck.Route { name = "고인 물 갈림길", points = WideMineLayout.SumpBranch, halfWidth = width },
        };
    }

    // ------------------------------------------------------------------ 수직갱 망루

    // 수직갱 망루(헤드프레임): 구덩이를 파기 전 쓰던 수직 갱 위의 나무 탑. 높이 12m, 꼭대기 도르래 바퀴에서
    // 쇠줄이 갱 입구와 뒤쪽 권양기(드럼)로 이어진다. 갱 입구는 널빤지로 덮였다 (빠지지 않는다).
    // 구덩이 안 어디서든 서쪽 하늘에 보이는 길잡이 (CLAUDE.md 11번: 랜드마크).
    private const float TowerHeight = 12f;

    private static void BuildHeadframe(Transform places)
    {
        Vector2 spot = WideMineLayout.Headframe;
        Transform tower = new GameObject("Headframe").transform;
        tower.SetParent(places, false);
        float ground = LowestGround(spot, 2.2f);
        tower.SetPositionAndRotation(new Vector3(spot.x, ground, spot.y), Quaternion.Euler(0f, 90f, 0f)); // 앞(+z) = 동쪽(구덩이 쪽)

        // 갱 입구 테두리: 굵은 각재 네모 틀 + 위를 덮은 널빤지 (가운데 둘은 썩어 비뚤다)
        Mesh collarBeam = RegionMeshKit.Box(new Vector3(3.4f, 0.35f, 0.35f));
        for (int k = 0; k < 4; k++)
        {
            float angle = k * 90f;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0.12f, 1.52f);
            NatureDecorator.CreateMeshObject("CollarBeam", tower, collarBeam, m.plankDark, offset, Quaternion.Euler(0f, angle, 0f), Vector3.one, local: true);
        }
        Mesh coverPlank = RegionMeshKit.Box(new Vector3(0.32f, 0.06f, 3.1f));
        for (int k = 0; k < 9; k++)
        {
            float tilt = (k == 4 || k == 5) ? 4f - k : 0f;
            NatureDecorator.CreateMeshObject("ShaftCover", tower, coverPlank, k % 3 == 1 ? m.plankLight : m.plankDark,
                new Vector3(-1.36f + k * 0.34f, 0.3f, 0f), Quaternion.Euler(0f, tilt * 2f, tilt), Vector3.one, local: true);
        }
        AddBox(tower.gameObject, new Vector3(0f, 0.17f, 0f), new Vector3(3.6f, 0.34f, 3.6f));

        // 다리 넷: 밑 3.4m 사각에서 꼭대기 1.6m 사각으로 좁아진다. 땅에 0.4m 박힌다.
        float baseHalf = 1.7f, topHalf = 0.8f;
        Vector3[] legBottoms = new Vector3[4];
        Vector3[] legTops = new Vector3[4];
        for (int k = 0; k < 4; k++)
        {
            float sx = k % 2 == 0 ? -1f : 1f;
            float sz = k < 2 ? -1f : 1f;
            legBottoms[k] = new Vector3(sx * baseHalf, -0.4f, sz * baseHalf);
            legTops[k] = new Vector3(sx * topHalf, TowerHeight, sz * topHalf);
            Beam(tower, "TowerLeg", legBottoms[k], legTops[k], 0.3f, m.bark);
            // 다리 충돌체: 기운 다리를 세로 상자 셋으로 덮는다 (오르지 못하게, 뒤로 지나갈 수 없게)
            for (int part = 0; part < 3; part++)
            {
                Vector3 center = Vector3.Lerp(legBottoms[k], legTops[k], (part + 0.5f) / 3f);
                AddBox(tower.gameObject, center, new Vector3(0.36f, (TowerHeight + 0.4f) / 3f, 0.36f));
            }
        }
        // 가로대(높이 셋) + X 버팀대 (아래 두 칸)
        float[] levels = { 3.2f, 6.6f, 10f };
        for (int level = 0; level < levels.Length; level++)
        {
            float t = (levels[level] + 0.4f) / (TowerHeight + 0.4f);
            for (int k = 0; k < 4; k++)
            {
                int next = k == 0 ? 1 : k == 1 ? 3 : k == 3 ? 2 : 0; // 네 다리를 둘레 순서로 잇는다
                Beam(tower, "TowerGirt", Vector3.Lerp(legBottoms[k], legTops[k], t), Vector3.Lerp(legBottoms[next], legTops[next], t), 0.2f, m.plankDark);
                if (level < 2)
                {
                    float t2 = (levels[level + 1] + 0.4f) / (TowerHeight + 0.4f);
                    float t0 = level == 0 ? 0.04f : (levels[level - 1] + 0.4f) / (TowerHeight + 0.4f);
                    Beam(tower, "TowerBrace", Vector3.Lerp(legBottoms[k], legTops[k], t0), Vector3.Lerp(legBottoms[next], legTops[next], t2 * 0.98f), 0.12f, m.plankDark);
                }
            }
        }
        // 뒤쪽 버팀 다리 둘: 꼭대기에서 권양기 쪽(뒤, -z)으로 비스듬히 내려 땅에 박힌다 (쇠줄이 당기는 힘을 받친다)
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 top = new Vector3(side * topHalf, TowerHeight - 0.8f, -topHalf);
            Vector3 bottomLocal = new Vector3(side * 1.2f, 0f, -7.5f);
            Vector3 bottomWorld = tower.TransformPoint(bottomLocal);
            bottomLocal.y = WideMineLayout.Height(bottomWorld.x, bottomWorld.z) - ground - 0.4f;
            Beam(tower, "BackStrut", top, bottomLocal, 0.26f, m.bark);
        }
        // 꼭대기 받침과 도르래 바퀴 (녹슨 쇠, 바퀴살 6개)
        Mesh head = RegionMeshKit.Box(new Vector3(2.1f, 0.3f, 2.1f));
        NatureDecorator.CreateMeshObject("TowerHead", tower, head, m.plankDark, new Vector3(0f, TowerHeight + 0.15f, 0f), Quaternion.identity, Vector3.one, local: true);
        Transform wheel = new GameObject("SheaveWheel").transform;
        wheel.SetParent(tower, false);
        wheel.localPosition = new Vector3(0f, TowerHeight + 1.35f, 0f);
        wheel.localRotation = Quaternion.Euler(0f, 0f, 90f); // 바퀴 축 = x (바퀴 면이 앞뒤를 향한다)
        Mesh rim = RegionMeshKit.Cylinder(1.1f, 1.1f, 0.16f, 20);
        NatureDecorator.CreateMeshObject("WheelRim", wheel, rim, rustMetal, new Vector3(0f, -0.08f, 0f), Quaternion.identity, Vector3.one, local: true);
        Mesh hub = RegionMeshKit.Cylinder(0.2f, 0.2f, 0.4f, 10);
        NatureDecorator.CreateMeshObject("WheelHub", wheel, hub, rustMetal, new Vector3(0f, -0.2f, 0f), Quaternion.identity, Vector3.one, local: true);
        // 바퀴 받침 기둥 둘
        for (int side = -1; side <= 1; side += 2)
        {
            Beam(tower, "WheelPost", new Vector3(side * 0.35f, TowerHeight + 0.3f, -0.4f), new Vector3(side * 0.35f, TowerHeight + 1.45f, 0f), 0.14f, m.plankDark);
            Beam(tower, "WheelPost", new Vector3(side * 0.35f, TowerHeight + 0.3f, 0.4f), new Vector3(side * 0.35f, TowerHeight + 1.45f, 0f), 0.14f, m.plankDark);
        }
        // 쇠줄: 바퀴 앞에서 갱 입구 덮개까지 곧게(무게에 당겨져), 바퀴 뒤에서 권양기 드럼까지
        Beam(tower, "HoistCable", new Vector3(0f, TowerHeight + 1.35f, 1.05f), new Vector3(0f, 0.36f, 0.2f), 0.035f, rustMetal);
        Beam(tower, "HoistCable", new Vector3(0f, TowerHeight + 1.35f, -1.05f), new Vector3(0f, 1.47f, -5.5f), 0.035f, rustMetal);
        // 권양기: 뒤 버팀 다리 사이 땅에 선 나무 틀 + 쇠줄을 감은 드럼 + 손잡이 (드럼 축은 x, 쇠줄과 직각)
        for (int side = -1; side <= 1; side += 2)
        {
            Beam(tower, "WinchFrame", new Vector3(side * 0.95f, -0.3f, -6.1f), new Vector3(side * 0.95f, 1.35f, -5.5f), 0.16f, m.plankDark);
            Beam(tower, "WinchFrame", new Vector3(side * 0.95f, -0.3f, -4.9f), new Vector3(side * 0.95f, 1.35f, -5.5f), 0.16f, m.plankDark);
        }
        Mesh drum = RegionMeshKit.Cylinder(0.32f, 0.32f, 1.6f, 14);
        NatureDecorator.CreateMeshObject("WinchDrum", tower, drum, rustMetal, new Vector3(-0.8f, 1.15f, -5.5f), Quaternion.Euler(0f, 0f, -90f), Vector3.one, local: true);
        Beam(tower, "WinchCrank", new Vector3(1.05f, 1.15f, -5.5f), new Vector3(1.05f, 0.75f, -5.25f), 0.06f, rustMetal);
        AddBox(tower.gameObject, new Vector3(0f, 0.6f, -5.5f), new Vector3(2.1f, 1.4f, 1.4f));
        NatureDecorator.MarkStatic(tower.gameObject);
    }

    // 광부 야영지: 공구 창고(수직갱 망루 뒤) + 숙소 오두막 둘(하나는 열려 있고, 하나는 판자로 막혔다) + 모닥불 자리
    private static void BuildMinerShacks(Transform places)
    {
        // 공구 창고: 망루 뒤(서쪽) 10.5m, 문이 망루 쪽(동쪽)을 본다. 안에 침상 대신 같은 살림(들여다봐도 비어 있지 않게)
        BuildShack(places, "ToolShed", WideMineLayout.Headframe + new Vector2(-10.5f, 0f), -90f, 2.3f, 2.2f, 2.8f, true);

        // 숙소 둘: 갈림길 끝을 둘러싼다
        Vector2 end = WideMineLayout.HeadframeCampEnd;
        BuildShack(places, "MinerBunkhouse", end + new Vector2(-9f, 4f), -80f, 2.1f, 2.6f, 2.7f, true);   // 문이 동쪽(모닥불)을 본다
        BuildShack(places, "MinerStorehouse", end + new Vector2(8f, -1f), 95f, 1.8f, 2.2f, 2.6f, false);   // 문이 서쪽(모닥불)을 본다

        Transform camp = WideRegionKit.CreatePlace(places, "MinerCampFire", end + new Vector2(1f, -6f));
        WideRegionKit.BuildFirePit(camp, 0.9f, false);
        WideRegionKit.BuildSeatLogs(camp, 2, 2.1f, 61);
        RegionMeshKit.Barrel(camp, camp.position + WideRegionKit.LocalGround(camp, new Vector2(3.1f, 1.2f)), 0.36f, m.crateWood, rustMetal, 0, 20f);
        RegionMeshKit.Barrel(camp, camp.position + WideRegionKit.LocalGround(camp, new Vector2(3.6f, 0.4f)), 0.34f, m.crateWood, rustMetal, 1, 70f);
        CampPropBuilder.BuildCrate(camp, camp.position + WideRegionKit.LocalGround(camp, new Vector2(-3f, 1.8f)), 0.6f, 15f, m);
        // 짧은 레일과 광차 하나: 수직갱에서 캐 올린 돌을 나르던 길 (망루 → 야영지 쪽)
        // 2026-12-13 테스트 지적: "광차는 광산과 이어지는 것도 있어야 할 것 같아". 예전엔 레일이 망루에서 2.6m 떨어진 허공 같은 땅에서
        // 시작해 아무 데서나 끝났다. 이제 레일은 수직갱 입구(망루 아래 덮개)에서 시작하고, 반대 끝은 나무 차단목(차막이)으로 끝난다.
        // 광차는 레일 위(가운데 55% 지점)에 올라 있고, 방향도 레일에서 계산한다 (손으로 적은 각도가 어긋나 레일을 벗어나지 않게).
        Vector2 railFrom = WideMineLayout.Headframe + new Vector2(0f, 1.2f);   // 수직갱 입구 덮개 바로 앞
        Vector2 railTo = WideMineLayout.Headframe + new Vector2(10f, -16f);
        BuildRails(places, "CampRails", railFrom, railTo, 0f);
        BuildRailBufferStop(places, railTo, (railTo - railFrom).normalized);
        Vector2 cartAlong = (railTo - railFrom).normalized;
        BuildOreCart(places, "CampOreCart", Vector2.Lerp(railFrom, railTo, 0.55f),
            Mathf.Atan2(cartAlong.x, cartAlong.y) * Mathf.Rad2Deg, false, true);
        NatureDecorator.MarkStatic(camp.gameObject);
    }

    // 나무 오두막 하나: 널빤지 벽, 녹슨 함석 박공지붕, 앞(-z)에 문. open = 문이 열려 안(침상·깔개·등)이 보인다, 아니면 판자로 막힌 문.
    // halfWidth(x)·halfDepth(z)·wallHeight. 바닥은 땅에서 0.15m 띄운 마루. 충돌체는 모두 오두막 루트에.
    private static Transform BuildShack(Transform places, string name, Vector2 spot, float yaw, float halfWidth, float halfDepth, float wallHeight, bool open)
    {
        Transform shack = new GameObject(name).transform;
        shack.SetParent(places, false);
        float floorY = HighestGround(spot, Mathf.Max(halfWidth, halfDepth) + 0.2f) + 0.15f;
        shack.SetPositionAndRotation(new Vector3(spot.x, floorY, spot.y), Quaternion.Euler(0f, yaw, 0f));

        // 마루 + 밑 받침돌(땅과 마루 사이가 비어 보이지 않게, 네 모서리와 가운데)
        Mesh floor = RegionMeshKit.Box(new Vector3(halfWidth * 2f, 0.1f, halfDepth * 2f));
        NatureDecorator.CreateMeshObject("Floor", shack, floor, m.plankLight, new Vector3(0f, -0.05f, 0f), Quaternion.identity, Vector3.one, local: true);
        AddBox(shack.gameObject, new Vector3(0f, -0.05f, 0f), new Vector3(halfWidth * 2f, 0.1f, halfDepth * 2f));
        Mesh pier = RegionMeshKit.Box(new Vector3(0.4f, 1f, 0.4f));
        for (int sx = -1; sx <= 1; sx++)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 local = new Vector3(sx * (halfWidth - 0.2f), 0f, sz * (halfDepth - 0.2f));
                Vector3 world = shack.TransformPoint(local);
                float bottom = WideMineLayout.Height(world.x, world.z) - 0.3f;
                float height = floorY - 0.1f - bottom;
                NatureDecorator.CreateMeshObject("Pier", shack, pier, m.boulder, new Vector3(local.x, -0.1f - height * 0.5f, local.z), Quaternion.identity,
                    new Vector3(1f, height, 1f), local: true);
            }
        }

        // 벽: 옆·뒤 통판, 앞은 문(1.3 x 2.45m) 양옆 + 문 위
        const float doorHalf = 0.65f, doorTop = 2.45f;
        AddPlankWall(shack, new Vector3(-halfWidth, wallHeight * 0.5f, 0f), new Vector3(0.12f, wallHeight, halfDepth * 2f));
        AddPlankWall(shack, new Vector3(halfWidth, wallHeight * 0.5f, 0f), new Vector3(0.12f, wallHeight, halfDepth * 2f));
        AddPlankWall(shack, new Vector3(0f, wallHeight * 0.5f, halfDepth), new Vector3(halfWidth * 2f + 0.12f, wallHeight, 0.12f));
        float sideWidth = halfWidth - doorHalf;
        AddPlankWall(shack, new Vector3(-(doorHalf + sideWidth * 0.5f), wallHeight * 0.5f, -halfDepth), new Vector3(sideWidth, wallHeight, 0.12f));
        AddPlankWall(shack, new Vector3(doorHalf + sideWidth * 0.5f, wallHeight * 0.5f, -halfDepth), new Vector3(sideWidth, wallHeight, 0.12f));
        AddPlankWall(shack, new Vector3(0f, (doorTop + wallHeight) * 0.5f, -halfDepth), new Vector3(doorHalf * 2f, wallHeight - doorTop, 0.12f));
        Mesh corner = RegionMeshKit.Box(new Vector3(0.18f, wallHeight + 0.1f, 0.18f));
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                NatureDecorator.CreateMeshObject("CornerPost", shack, corner, m.bark, new Vector3(sx * halfWidth, (wallHeight + 0.1f) * 0.5f, sz * halfDepth),
                    Quaternion.identity, Vector3.one, local: true);
            }
        }
        if (open)
        {
            // 열린 문짝: 경첩(왼쪽)에서 밖으로 70도 열려 있다
            Mesh door = RegionMeshKit.Box(new Vector3(doorHalf * 2f - 0.06f, doorTop - 0.05f, 0.06f));
            NatureDecorator.CreateMeshObject("Door", shack, door, m.plankDark,
                new Vector3(-doorHalf + Mathf.Cos(70f * Mathf.Deg2Rad) * (doorHalf - 0.03f), doorTop * 0.5f, -halfDepth - 0.06f - Mathf.Sin(70f * Mathf.Deg2Rad) * (doorHalf - 0.03f)),
                Quaternion.Euler(0f, 70f, 0f), Vector3.one, local: true);
            // 안: 침상(깔개·담요) + 상자 + 벽에 건 등(꺼짐) → 들여다봤을 때 빈 방이 아니게 (CLAUDE.md 11번)
            Mesh bunk = RegionMeshKit.Box(new Vector3(0.95f, 0.45f, 1.9f));
            Vector3 bunkAt = new Vector3(halfWidth - 0.6f, 0.225f, halfDepth - 1.1f);
            NatureDecorator.CreateMeshObject("Bunk", shack, bunk, m.plankDark, bunkAt, Quaternion.identity, Vector3.one, local: true);
            AddBox(shack.gameObject, bunkAt, new Vector3(0.95f, 0.45f, 1.9f));
            CampPropBuilder.BuildClothSheet(shack, "Blanket", bunkAt + new Vector3(0f, 0.25f, -0.1f), Quaternion.identity, 0.85f, 1.3f, 0.06f, m.tentCanvas, 261);
            CampPropBuilder.BuildCrate(shack, shack.TransformPoint(new Vector3(-halfWidth + 0.5f, 0f, halfDepth - 0.5f)), 0.55f, yaw + 10f, m);
            Mesh lamp = RegionMeshKit.Box(new Vector3(0.16f, 0.24f, 0.16f));
            NatureDecorator.CreateMeshObject("DeadLamp", shack, lamp, rustMetal, new Vector3(-halfWidth + 0.15f, 1.7f, 0f), Quaternion.identity, Vector3.one, local: true)
                .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        else
        {
            // 닫힌 문 + 엇갈려 박은 판자 둘 (들어갈 수 없는 창고. 길이 아니라 막혀 있어도 된다)
            Mesh door = RegionMeshKit.Box(new Vector3(doorHalf * 2f, doorTop, 0.06f));
            NatureDecorator.CreateMeshObject("Door", shack, door, m.plankDark, new Vector3(0f, doorTop * 0.5f, -halfDepth), Quaternion.identity, Vector3.one, local: true);
            AddBox(shack.gameObject, new Vector3(0f, doorTop * 0.5f, -halfDepth), new Vector3(doorHalf * 2f, doorTop, 0.12f));
            Mesh board = RegionMeshKit.Box(new Vector3(1.7f, 0.18f, 0.05f));
            NatureDecorator.CreateMeshObject("NailedBoard", shack, board, m.plankLight, new Vector3(0f, 1.5f, -halfDepth - 0.07f), Quaternion.Euler(0f, 0f, 28f), Vector3.one, local: true);
            NatureDecorator.CreateMeshObject("NailedBoard", shack, board, m.plankLight, new Vector3(0f, 0.9f, -halfDepth - 0.07f), Quaternion.Euler(0f, 0f, -22f), Vector3.one, local: true);
        }

        // 박공지붕: 삼각 속 + 녹슨 함석판 두 장.
        // 2026-12-13 테스트 지적 "집의 지붕이 떨어져 있어": 예전엔 함석판이 벽 윗면에서 처마 0.35m 밖으로 내밀려 있어서
        // 떠 있는 물체 점검(FloatingObjectCheck)이 "받침 없이 공중에 뜬 소품"으로 보고 땅까지 3m 내려 앉혀 버렸다 (지붕이 집 앞에 떨어짐).
        // 이제 함석판의 가장 낮은 끝이 벽 윗면 모서리에 닿는다 (처마 5cm만 내민다): 실제 집처럼 벽이 지붕을 받친다.
        const float roofRise = 1.2f;
        Mesh gable = ThemeMeshKit.GablePrism(halfWidth * 2f + 0.12f, roofRise, halfDepth * 2f + 0.12f);
        NatureDecorator.CreateMeshObject("Gable", shack, gable, m.plankDark, new Vector3(0f, wallHeight, 0f), Quaternion.identity, Vector3.one, local: true);
        float eaveX = halfWidth + 0.05f;               // 함석판 아랫면의 낮은 끝 (벽 바깥면 5cm 밖, 높이 = 벽 윗면)
        float ridgeRise = roofRise + 0.03f;            // 용마루에서 함석판 아랫면 높이 (박공 속보다 3cm 위)
        float slopeLength = Mathf.Sqrt(eaveX * eaveX + ridgeRise * ridgeRise);
        float slopeAngle = Mathf.Atan2(ridgeRise, eaveX) * Mathf.Rad2Deg;
        const float sheetThickness = 0.05f;
        Mesh sheet = RegionMeshKit.Box(new Vector3(slopeLength + 0.05f, sheetThickness, halfDepth * 2f + 0.7f));
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 eave = new Vector3(side * eaveX, wallHeight, 0f);
            Vector3 ridge = new Vector3(0f, wallHeight + ridgeRise, 0f);
            // 지붕 면에서 바깥·위로 향하는 수직 방향: 함석판 두께의 절반만큼 띄워 아랫면이 위 선에 닿게 한다
            Vector3 normal = new Vector3(side * ridgeRise, eaveX, 0f) / slopeLength;
            Vector3 center = (eave + ridge) * 0.5f + normal * (sheetThickness * 0.5f);
            NatureDecorator.CreateMeshObject("TinRoof", shack, sheet, rustMetal, center, Quaternion.Euler(0f, 0f, -side * slopeAngle), Vector3.one, local: true);
        }
        // 용마루 덮개: 두 함석판이 만나는 틈을 덮는다
        Mesh ridgeCap = RegionMeshKit.Box(new Vector3(0.22f, 0.06f, halfDepth * 2f + 0.72f));
        NatureDecorator.CreateMeshObject("RoofRidgeCap", shack, ridgeCap, rustMetal,
            new Vector3(0f, wallHeight + ridgeRise + sheetThickness + 0.01f, 0f), Quaternion.identity, Vector3.one, local: true);
        NatureDecorator.MarkStatic(shack.gameObject);
        return shack;
    }

    // 널빤지 벽 한 판: 겉모습은 세로 널빤지 여러 장, 충돌체는 오두막 루트에 상자 하나
    private static void AddPlankWall(Transform shack, Vector3 center, Vector3 size)
    {
        bool alongX = size.x > size.z;
        float span = alongX ? size.x : size.z;
        int boards = Mathf.Max(1, Mathf.RoundToInt(span / 0.3f));
        float width = span / boards;
        Mesh board = RegionMeshKit.Box(alongX ? new Vector3(width - 0.02f, size.y, size.z) : new Vector3(size.x, size.y, width - 0.02f));
        for (int k = 0; k < boards; k++)
        {
            float offset = -span * 0.5f + width * (k + 0.5f);
            Vector3 local = center + (alongX ? new Vector3(offset, 0f, 0f) : new Vector3(0f, 0f, offset));
            NatureDecorator.CreateMeshObject("WallBoard", shack, board, k % 3 == 1 ? m.plankLight : m.plankDark, local, Quaternion.identity, Vector3.one, local: true);
        }
        AddBox(shack.gameObject, center, size);
    }

    // ------------------------------------------------------------------ 사다리 지름길

    // 1층 → 2층 벽(7m)에 기댄 긴 나무 사다리. 벽은 이 자리만 곧게 깎여 있다 (WideMineLayout.LadderMask).
    // 사다리 아래·위 끝은 땅 높이를 재서 정하고, 사다리 막대가 벽 속으로 들어가지 않을 때까지 밑을 바깥으로 민다.
    private static void BuildLadder(Transform places)
    {
        float z = WideMineLayout.LadderTop.y;
        // 벽 밑(2층 바닥이 끝나는 곳)과 벽 위 가장자리(1층 바닥이 시작하는 곳)를 찾는다
        float wallFootX = WideMineLayout.LadderFoot.x, lipX = WideMineLayout.LadderTop.x;
        for (float x = WideMineLayout.LadderFoot.x - 2f; x < WideMineLayout.LadderTop.x + 3f; x += 0.05f)
        {
            if (WideMineLayout.Height(x, z) > WideMineLayout.Bench2 + 0.1f)
            {
                wallFootX = x;
                break;
            }
        }
        for (float x = wallFootX; x < WideMineLayout.LadderTop.x + 4f; x += 0.05f)
        {
            if (WideMineLayout.Height(x, z) > WideMineLayout.Bench1 - 0.15f)
            {
                lipX = x;
                break;
            }
        }
        Vector3 top = new Vector3(lipX - 0.05f, WideMineLayout.Bench1 + 0.9f, z);
        Vector3 bottom = new Vector3(wallFootX - 0.5f, WideMineLayout.Bench2 - 0.1f, z);
        // 사다리 앞면 막대가 벽 땅보다 0.12m 앞에 있어야 한다: 모자라면 밑을 0.1m씩 바깥으로
        for (int attempt = 0; attempt < 20 && LadderTouchesWall(bottom, top); attempt++)
        {
            bottom.x -= 0.1f;
        }

        Transform ladder = new GameObject("ShortcutLadder").transform;
        ladder.SetParent(places, false);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 offset = new Vector3(0f, 0f, side * 0.28f);
            Beam(ladder, "LadderRail", bottom + offset, top + offset, 0.07f, m.plankDark);
        }
        float length = Vector3.Distance(bottom, top);
        Vector3 up = (top - bottom).normalized;
        Mesh rung = RegionMeshKit.Cylinder(0.025f, 0.025f, 0.56f, 6);
        for (float d = 0.3f; d < length - 0.5f; d += 0.32f)
        {
            Vector3 center = bottom + up * d;
            NatureDecorator.CreateMeshObject("Rung", ladder, rung, m.plankLight, center + new Vector3(0f, 0f, -0.28f), Quaternion.Euler(90f, 0f, 0f), Vector3.one)
                .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        // 위 끝을 묶은 밧줄과 말뚝 (사다리가 미끄러지지 않게): 1층 바닥 말뚝 둘
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 stake = new Vector3(lipX + 1.2f, WideMineLayout.Bench1, z + side * 0.6f);
            Beam(ladder, "LadderStake", stake + Vector3.down * 0.3f, stake + Vector3.up * 0.45f, 0.07f, m.bark);
            Beam(ladder, "LadderTieRope", top + new Vector3(0f, -0.2f, side * 0.28f), stake + Vector3.up * 0.35f, 0.025f, m.rope);
        }
        // 아래 끝 받침돌 (사다리 발이 미끄러지지 않게 괸 돌)
        Mesh chock = NatureMeshLibrary.GetLumpySphere("Lumpy_LadderChock", 1, 0.1f, 271);
        NatureDecorator.CreateMeshObject("LadderChockStone", ladder, chock, m.boulder, new Vector3(bottom.x - 0.35f, WideMineLayout.Bench2 + 0.05f, z + 0.1f),
            Quaternion.identity, new Vector3(0.28f, 0.16f, 0.24f));

        // 오르내리는 구역: 사다리 앞(바깥쪽) 폭 1m, 2층 바닥부터 1층 위 1.1m까지. 1층 위로 나오면 구역이 끝나 걸어서 넘어간다.
        GameObject zone = new GameObject("LadderZone");
        zone.transform.SetParent(ladder, false);
        float zoneMinX = bottom.x - 0.8f, zoneMaxX = lipX + 0.3f;
        float zoneHeight = WideMineLayout.Bench1 + 1.1f - WideMineLayout.Bench2;
        // 구역의 z축 = 사다리 앞뒤(여기서는 월드 x)로 맞춘다. LadderZone이 z축으로 "사다리에서 뒤로 빠지지 않게" 붙잡기 때문이다.
        zone.transform.SetPositionAndRotation(new Vector3((zoneMinX + zoneMaxX) * 0.5f, WideMineLayout.Bench2 + zoneHeight * 0.5f, z),
            Quaternion.Euler(0f, 90f, 0f));
        BoxCollider box = zone.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(1.0f, zoneHeight, zoneMaxX - zoneMinX);
        zone.AddComponent<LadderZone>();
        NatureDecorator.MarkStatic(ladder.gameObject);
    }

    // 사다리 막대(앞면 기준 0.12m 여유)가 벽 땅 속으로 들어가는가
    private static bool LadderTouchesWall(Vector3 bottom, Vector3 top)
    {
        for (int i = 1; i < 20; i++)
        {
            Vector3 p = Vector3.Lerp(bottom, top, i / 20f);
            if (WideMineLayout.Height(p.x + 0.12f, p.z) > p.y)
            {
                return true;
            }
        }
        return false;
    }

    // ------------------------------------------------------------------ 수레 마당

    // 1층 북서쪽 끝: 레일 두 줄이 판자로 막은 옛 갱도 입구로 들어간다. 광차 둘(하나는 레일 위, 하나는 넘어져 광석이 쏟아졌다).
    private static void BuildCartYard(Transform places)
    {
        Vector2[] branch = WideMineLayout.CartYardBranch;
        Vector2 end = WideMineLayout.CartYardEnd;
        // 막힌 갱도 입구 자리: 길 끝에서 바깥(층 벽) 쪽으로 벽 밑까지
        Vector2 outward = (end - WideMineLayout.PitCenter);
        outward = new Vector2(outward.x / (WideMineLayout.PitRadiusX * WideMineLayout.PitRadiusX), outward.y / (WideMineLayout.PitRadiusZ * WideMineLayout.PitRadiusZ)).normalized;
        Vector2 portal = end;
        for (int step = 0; step < 60; step++)
        {
            Vector2 next = portal + outward * 0.2f;
            if (WideMineLayout.Height(next.x, next.y) > WideMineLayout.Bench1 + 0.35f)
            {
                break;
            }
            portal = next;
        }
        BuildBoardedAdit(places, portal, Mathf.Atan2(-outward.x, -outward.y) * Mathf.Rad2Deg);

        // 레일: 갈림길 3번 점에서 입구 앞 1.5m까지 (길 위, 침목이 땅에 반쯤 묻혀 턱이 거의 없다)
        BuildRails(places, "YardRails", branch[3], branch[4], 0f);
        // 레일은 갱도 문턱(입구 앞 0.5m)까지 이어진다: 광차가 광산에서 나온 길로 읽힌다 (예전엔 1.5m 앞에서 끊겼다)
        BuildRails(places, "YardRails", branch[4], portal - outward * 0.5f, 0f);
        Vector2 cartAt = Vector2.Lerp(branch[4], portal, 0.55f);
        Vector2 along = (portal - branch[4]).normalized;
        BuildOreCart(places, "YardOreCart", cartAt, Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg, false, true);
        // 넘어진 광차: 길 안쪽 가장자리, 광석이 쏟아져 있다
        Vector2 side = new Vector2(along.y, -along.x);
        Vector2 tipped = Vector2.Lerp(branch[3], branch[4], 0.5f) - side * 3.6f;
        if (WideMineLayout.Height(tipped.x, tipped.y) < WideMineLayout.Bench1 - 0.3f)
        {
            tipped = Vector2.Lerp(branch[3], branch[4], 0.5f) + side * 3.6f; // 안쪽이 층 가장자리면 바깥쪽에
        }
        BuildOreCart(places, "TippedOreCart", tipped, Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg + 20f, true, false);
    }

    // 앞(+z)이 열린 빈 상자의 안쪽 면만 (뒷벽, 양옆 벽, 천장, 바닥). 안에서 보이도록 면이 가운데를 본다.
    // 기준점 = 앞 열린 면의 바닥 가운데, 속은 -z로 depth만큼 들어간다.
    private static Mesh AditHollowMesh(float halfWidth, float height, float depth)
    {
        var vertices = new System.Collections.Generic.List<Vector3>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        var triangles = new System.Collections.Generic.List<int>();
        float w = halfWidth, h = height, d = -depth;
        Vector3 center = new Vector3(0f, h * 0.5f, d * 0.5f);
        // 면 다섯 개: 점 네 개와 "가운데를 보는" 방향
        PassageMouthBuilder.AddQuadFacing(vertices, uvs, triangles, new Vector3(-w, 0f, d), new Vector3(w, 0f, d), new Vector3(w, h, d), new Vector3(-w, h, d), center - new Vector3(0f, h * 0.5f, d)); // 뒷벽
        PassageMouthBuilder.AddQuadFacing(vertices, uvs, triangles, new Vector3(-w, 0f, 0f), new Vector3(-w, 0f, d), new Vector3(-w, h, d), new Vector3(-w, h, 0f), Vector3.right); // 왼쪽 벽
        PassageMouthBuilder.AddQuadFacing(vertices, uvs, triangles, new Vector3(w, 0f, 0f), new Vector3(w, 0f, d), new Vector3(w, h, d), new Vector3(w, h, 0f), Vector3.left); // 오른쪽 벽
        PassageMouthBuilder.AddQuadFacing(vertices, uvs, triangles, new Vector3(-w, h, 0f), new Vector3(w, h, 0f), new Vector3(w, h, d), new Vector3(-w, h, d), Vector3.down); // 천장
        PassageMouthBuilder.AddQuadFacing(vertices, uvs, triangles, new Vector3(-w, 0f, 0f), new Vector3(w, 0f, 0f), new Vector3(w, 0f, d), new Vector3(-w, 0f, d), Vector3.up); // 바닥
        Mesh mesh = new Mesh { name = "Mine_AditHollow" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return EditorAssetUtility.SaveOrLoadMesh(ProceduralMeshLibrary.MeshFolder, mesh);
    }

    // 판자로 막은 옛 갱도 입구: 벽 밑에 선 각재 틀(기둥 둘 + 인방), 안쪽은 어둠, 앞에 판자 다섯 장을 엇갈려 박았다.
    // 발치에 무너진 돌 (막힌 이유가 보이게). 길이 아니라 막다른 길 끝 = 열 방법이 없어도 된다.
    private static void BuildBoardedAdit(Transform places, Vector2 at, float yaw)
    {
        Transform adit = new GameObject("BoardedAdit").transform;
        adit.SetParent(places, false);
        adit.SetPositionAndRotation(WideRegionKit.Ground(at), Quaternion.Euler(0f, yaw, 0f)); // 앞(+z) = 구덩이 안쪽
        const float halfWidth = 1.3f, height = 2.9f;
        for (int side = -1; side <= 1; side += 2)
        {
            Beam(adit, "AditPost", new Vector3(side * halfWidth, -0.4f, 0f), new Vector3(side * halfWidth, height, 0f), 0.3f, m.bark);
        }
        Beam(adit, "AditLintel", new Vector3(-halfWidth - 0.35f, height, 0f), new Vector3(halfWidth + 0.35f, height, 0f), 0.34f, m.bark);
        // 갱도 속: 틀 뒤로 2.4m 파고 들어간 빈 굴 (안쪽 벽·천장·바닥만 있는 상자, 앞이 열림). 바위 재질 그대로이고,
        // 하늘이 안 보이는 속이라 주변광을 조금만 받아 어둡다. 예전에는 틀 뒤를 거의 검은 덩어리로 막았다
        // (CLAUDE.md 11번: 어둠은 판·칠이 아니라 빛으로).
        GameObject hollow = NatureDecorator.CreateMeshObject("AditHollow", adit, AditHollowMesh(halfWidth, height, 2.4f), m.boulder,
            new Vector3(0f, -0.2f, -0.1f), Quaternion.identity, Vector3.one, local: true);
        hollow.AddComponent<AmbientShade>().SetFraction(0.12f);
        Mesh board = RegionMeshKit.Box(new Vector3(halfWidth * 2f + 0.4f, 0.22f, 0.05f));
        float[] boardHeights = { 0.5f, 1.0f, 1.5f, 2.0f, 2.45f };
        for (int k = 0; k < boardHeights.Length; k++)
        {
            NatureDecorator.CreateMeshObject("AditBoard", adit, board, k % 2 == 0 ? m.plankLight : m.plankDark,
                new Vector3(0f, boardHeights[k], 0.2f), Quaternion.Euler(0f, 0f, (k % 2 == 0 ? 1f : -1f) * (4f + k)), Vector3.one, local: true);
        }
        AddBox(adit.gameObject, new Vector3(0f, height * 0.5f, -0.2f), new Vector3(halfWidth * 2f + 0.6f, height + 0.4f, 1f));
        // 발치 무너진 돌 셋 (틀 양옆, 길을 막지 않게)
        Mesh rubble = NatureMeshLibrary.GetLumpySphere("Lumpy_AditRubble", 1, 0.14f, 281);
        for (int k = 0; k < 3; k++)
        {
            float x = (k == 0 ? -1f : 1f) * (halfWidth + 0.9f + k * 0.4f);
            Vector3 world = adit.TransformPoint(new Vector3(x, 0f, 0.5f + k * 0.3f));
            NatureDecorator.CreateMeshObject("AditRubbleStone", adit, rubble, m.boulder,
                new Vector3(world.x, WideMineLayout.Height(world.x, world.z) + 0.1f, world.z), Quaternion.Euler(0f, k * 70f, 0f), new Vector3(0.6f, 0.4f, 0.5f) * (1f - k * 0.15f));
        }
        NatureDecorator.MarkStatic(adit.gameObject);
    }

    // 레일 한 구간: 1m마다 침목(땅에 반쯤 묻힘), 그 위 녹슨 레일 두 줄(침목 위 높이를 따라 꺾인다). 충돌체 없음 (밟고 지나간다).
    // 레일 끝 차단목: 땅에 박힌 말뚝 둘 + 레일 끝을 가로지르는 각목 (광차가 레일 밖으로 굴러 나가지 않게 한 막이).
    // along = 레일이 나아가는 방향. 가로 각목은 두 말뚝에 얹혀 있다 (말뚝은 땅에 박혀 있어 떠 있지 않다).
    private static void BuildRailBufferStop(Transform places, Vector2 at, Vector2 along)
    {
        Transform stop = new GameObject("RailBufferStop").transform;
        stop.SetParent(places, false);
        Vector2 side = new Vector2(along.y, -along.x);
        float yaw = Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg;
        for (int k = -1; k <= 1; k += 2)
        {
            Vector2 p = at + along * 0.35f + side * (0.75f * k);
            float ground = WideMineLayout.Height(p.x, p.y);
            Beam(stop, "StopPost", new Vector3(p.x, ground - 0.3f, p.y), new Vector3(p.x, ground + 0.7f, p.y), 0.16f, m.bark);
        }
        Vector2 center = at + along * 0.35f;
        float centerGround = WideMineLayout.Height(center.x, center.y);
        Mesh bar = RegionMeshKit.Box(new Vector3(1.9f, 0.2f, 0.2f));
        NatureDecorator.CreateMeshObject("StopBar", stop, bar, m.plankDark, new Vector3(center.x, centerGround + 0.5f, center.y),
            Quaternion.Euler(0f, yaw, 0f), Vector3.one);
        NatureDecorator.MarkStatic(stop.gameObject);
    }

    private static void BuildRails(Transform places, string name, Vector2 from, Vector2 to, float sideOffset)
    {
        Transform rails = new GameObject(name).transform;
        rails.SetParent(places, false);
        Vector2 along = (to - from).normalized;
        Vector2 side = new Vector2(along.y, -along.x);
        float yaw = Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg;
        float length = (to - from).magnitude;
        int count = Mathf.Max(2, Mathf.RoundToInt(length / 1f) + 1);
        Mesh tie = RegionMeshKit.Box(new Vector3(1.5f, 0.1f, 0.2f));
        Vector3[] left = new Vector3[count];
        Vector3[] right = new Vector3[count];
        for (int k = 0; k < count; k++)
        {
            Vector2 p = Vector2.Lerp(from, to, k / (float)(count - 1)) + side * sideOffset;
            float ground = WideMineLayout.Height(p.x, p.y);
            GameObject tieObject = NatureDecorator.CreateMeshObject("RailTie", rails, tie, k % 4 == 1 ? m.plankLight : m.plankDark,
                new Vector3(p.x, ground + 0.02f, p.y), Quaternion.Euler(0f, yaw + (k * 37 % 7 - 3), 0f), Vector3.one);
            tieObject.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            left[k] = new Vector3(p.x - side.x * 0.5f, ground + 0.11f, p.y - side.y * 0.5f);
            right[k] = new Vector3(p.x + side.x * 0.5f, ground + 0.11f, p.y + side.y * 0.5f);
        }
        for (int k = 0; k < count - 1; k++)
        {
            Beam(rails, "Rail", left[k], left[k + 1], 0.06f, rustMetal, false);
            Beam(rails, "Rail", right[k], right[k + 1], 0.06f, rustMetal, false);
        }
        NatureDecorator.MarkStatic(rails.gameObject);
    }

    // 광차: 녹슨 쇠 통(위가 넓은 사다리꼴, 속에 광석) + 바퀴 넷. tipped = 옆으로 넘어져 광석이 땅에 쏟아졌다.
    private static void BuildOreCart(Transform places, string name, Vector2 at, float yaw, bool tipped, bool loaded)
    {
        Transform cart = new GameObject(name).transform;
        cart.SetParent(places, false);
        float ground = WideMineLayout.Height(at.x, at.y);
        cart.SetPositionAndRotation(new Vector3(at.x, ground + (tipped ? 0.62f : 0.11f), at.y), Quaternion.Euler(0f, yaw, tipped ? 88f : 0f));
        // 통: 바닥판 + 옆판 넷(바깥으로 12도 벌어짐) + 테두리 쇠띠. 모두 녹슨 쇠, 두께 6cm (닫힌 상자들)
        Mesh bottomPlate = RegionMeshKit.Box(new Vector3(0.9f, 0.06f, 1.3f));
        NatureDecorator.CreateMeshObject("CartFloor", cart, bottomPlate, rustMetal, new Vector3(0f, 0.38f, 0f), Quaternion.identity, Vector3.one, local: true);
        Mesh sidePlate = RegionMeshKit.Box(new Vector3(0.06f, 0.7f, 1.45f));
        Mesh endPlate = RegionMeshKit.Box(new Vector3(1.05f, 0.7f, 0.06f));
        for (int s = -1; s <= 1; s += 2)
        {
            NatureDecorator.CreateMeshObject("CartSide", cart, sidePlate, rustMetal, new Vector3(s * 0.52f, 0.73f, 0f), Quaternion.Euler(0f, 0f, -s * 12f), Vector3.one, local: true);
            NatureDecorator.CreateMeshObject("CartEnd", cart, endPlate, rustMetal, new Vector3(0f, 0.73f, s * 0.7f), Quaternion.Euler(s * 12f, 0f, 0f), Vector3.one, local: true);
        }
        // 바퀴 넷 + 굴대 둘
        Mesh wheel = RegionMeshKit.Cylinder(0.2f, 0.2f, 0.08f, 12);
        Mesh axle = RegionMeshKit.Cylinder(0.04f, 0.04f, 1.1f, 6);
        for (int az = -1; az <= 1; az += 2)
        {
            NatureDecorator.CreateMeshObject("CartAxle", cart, axle, rustMetal, new Vector3(-0.55f, 0.2f, az * 0.42f), Quaternion.Euler(0f, 0f, -90f), Vector3.one, local: true);
            for (int ax = -1; ax <= 1; ax += 2)
            {
                NatureDecorator.CreateMeshObject("CartWheel", cart, wheel, rustMetal, new Vector3(ax * 0.5f + (ax > 0 ? 0f : -0.08f), 0.2f, az * 0.42f),
                    Quaternion.Euler(0f, 0f, -90f), Vector3.one, local: true);
            }
        }
        if (loaded)
        {
            // 실린 광석: 통 위로 조금 솟은 돌 무더기 (속이 비어 보이지 않게)
            Mesh ore = NatureMeshLibrary.GetLumpySphere("Lumpy_Ore", 1, 0.18f, 291);
            for (int k = 0; k < 5; k++)
            {
                NatureDecorator.CreateMeshObject("OreLump", cart, ore, oreRock, new Vector3(-0.22f + (k % 3) * 0.22f, 0.82f + (k / 3) * 0.12f, -0.35f + k * 0.17f),
                    Quaternion.Euler(k * 30f, k * 50f, 0f), new Vector3(0.28f, 0.22f, 0.26f), local: true)
                    .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Mesh fill = RegionMeshKit.Box(new Vector3(0.95f, 0.4f, 1.3f));
            NatureDecorator.CreateMeshObject("OreFill", cart, fill, oreRock, new Vector3(0f, 0.6f, 0f), Quaternion.identity, Vector3.one, local: true);
        }
        else
        {
            // 쏟아진 광석: 넘어진 통 입구 앞 땅에 흩어진 돌 (땅 장식, 광차와 따로)
            Mesh ore = NatureMeshLibrary.GetLumpySphere("Lumpy_Ore", 1, 0.18f, 291);
            Vector2 forward = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
            Vector2 mouthSide = new Vector2(-forward.y, forward.x); // 통이 +x로 쓰러졌으니 입구는 -x 쪽 땅
            for (int k = 0; k < 7; k++)
            {
                Vector2 p = at + mouthSide * (0.9f + (k % 3) * 0.45f) + forward * (-0.6f + k * 0.2f);
                float size = 0.16f + (k % 3) * 0.05f;
                NatureDecorator.CreateMeshObject("SpilledOre", places, ore, oreRock, new Vector3(p.x, WideMineLayout.Height(p.x, p.y) + size * 0.3f, p.y),
                    Quaternion.Euler(k * 40f, k * 60f, 0f), new Vector3(size, size * 0.7f, size * 0.9f));
            }
        }
        // 충돌체: 통 전체 상자 하나 (루트에)
        AddBox(cart.gameObject, new Vector3(0f, 0.6f, 0f), new Vector3(1.2f, 1.0f, 1.5f));
        NatureDecorator.MarkStatic(cart.gameObject);
    }

    // ------------------------------------------------------------------ 운반로 등불

    // 운반로 바깥쪽(벽 쪽) 가장자리에 약 35m마다 나무 등불 기둥: 기둥 + 팔 + 매단 등(은은한 빛, 점 조명 없음).
    // 확실한 안내 (CLAUDE.md 11번): 깊은 구덩이 그늘에서 "이 길로 내려간다"를 보여 준다. 갈림길에는 두지 않는다.
    private static void BuildHaulRoadLamps(Transform places)
    {
        Transform group = new GameObject("HaulRoadLamps").transform;
        group.SetParent(places, false);
        Mesh post = RegionMeshKit.Cylinder(0.11f, 0.09f, 3.1f, 8);
        Mesh arm = RegionMeshKit.Box(new Vector3(0.08f, 0.08f, 0.8f));
        Mesh cage = RegionMeshKit.Box(new Vector3(0.2f, 0.3f, 0.2f));
        Mesh glass = RegionMeshKit.Box(new Vector3(0.14f, 0.22f, 0.14f));
        Vector2[] main = WideMineLayout.MainPath;
        float sinceLamp = 0f; // 마지막 등불에서 지금 구간 시작까지 걸어온 거리 (구간이 바뀌어도 35m 간격을 이어 간다)
        for (int i = 4; i < main.Length - 1; i++)
        {
            float length = (main[i + 1] - main[i]).magnitude;
            float d = 35f - sinceLamp;
            for (; d < length; d += 35f)
            {
                Vector2 at = Vector2.Lerp(main[i], main[i + 1], d / length);
                Vector2 along = (main[i + 1] - main[i]).normalized;
                Vector2 side = new Vector2(along.y, -along.x);
                if (Vector2.Dot(side, at - WideMineLayout.PitCenter) < 0f)
                {
                    side = -side; // 바깥(벽) 쪽
                }
                Vector2 spot = at + side * (WideRegionKit.PathHalfWidth + 0.9f);
                if (WideMineLayout.Height(spot.x, spot.y) > WideMineLayout.Height(at.x, at.y) + 0.6f)
                {
                    spot = at + side * (WideRegionKit.PathHalfWidth + 0.5f); // 바로 벽이면 길가에 붙인다
                }
                Transform lamp = new GameObject("HaulLamp").transform;
                lamp.SetParent(group, false);
                float ground = WideMineLayout.Height(spot.x, spot.y);
                lamp.SetPositionAndRotation(new Vector3(spot.x, ground - 0.4f, spot.y), Quaternion.Euler(0f, Mathf.Atan2(-side.x, -side.y) * Mathf.Rad2Deg, 0f));
                NatureDecorator.CreateMeshObject("LampPost", lamp, post, m.bark, Vector3.zero, Quaternion.identity, Vector3.one, local: true);
                NatureDecorator.CreateMeshObject("LampArm", lamp, arm, m.plankDark, new Vector3(0f, 3.05f, 0.35f), Quaternion.identity, Vector3.one, local: true); // 기둥 꼭대기(3.1m) 바로 밑에 박힌 팔
                NatureDecorator.CreateMeshObject("LampCage", lamp, cage, rustMetal, new Vector3(0f, 2.86f, 0.65f), Quaternion.identity, Vector3.one, local: true)
                    .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                NatureDecorator.CreateMeshObject("LampGlass", lamp, glass, lampGlow, new Vector3(0f, 2.86f, 0.65f), Quaternion.identity, Vector3.one, local: true)
                    .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                CapsuleCollider body = lamp.gameObject.AddComponent<CapsuleCollider>();
                body.radius = 0.14f;
                body.height = 3.5f;
                body.center = new Vector3(0f, 1.75f, 0f);
            }
            sinceLamp = length - (d - 35f);
        }
        NatureDecorator.MarkStatic(group.gameObject);
    }

    // ------------------------------------------------------------------ 층마다 버려진 장비

    // 층 바닥 곳곳 버려진 장비 묶음(통 + 궤짝 + 부러진 레일 토막). 길에서 4.5m 넘게, 벽 밑 평평한 곳에만.
    private static void BuildBenchDebris(Transform places, System.Random random, List<NatureDecorator.ClearSpot> clear)
    {
        Transform group = new GameObject("BenchDebris").transform;
        group.SetParent(places, false);
        float[] ratios = { 0.80f, 0.62f, 0.45f };
        int placed = 0;
        for (int attempt = 0; attempt < 120 && placed < 12; attempt++)
        {
            float angle = WideRegionKit.Range(random, 0f, 360f);
            Vector2 at = WideMineLayout.PitPoint(angle, ratios[attempt % ratios.Length]);
            if (WideMineLayout.DistanceFromPaths(at.x, at.y) < 4.5f || NearClearSpot(clear, at, 1.5f) || WideRegionKit.Slope(at) > 0.12f)
            {
                continue;
            }
            Transform pile = WideRegionKit.CreatePlace(group, "DebrisPile", at);
            RegionMeshKit.Barrel(pile, pile.position + WideRegionKit.LocalGround(pile, new Vector2(0f, 0f)), 0.35f, m.crateWood, rustMetal, placed % 3, angle);
            if (placed % 2 == 0)
            {
                CampPropBuilder.BuildCrate(pile, pile.position + WideRegionKit.LocalGround(pile, new Vector2(1.1f, 0.4f)), 0.5f, angle + 25f, m);
            }
            // 부러진 레일 토막 (땅에 비스듬히 놓인 녹슨 쇠막대)
            Vector3 railFrom = WideRegionKit.LocalGround(pile, new Vector2(-0.9f, 0.8f)) + Vector3.up * 0.05f;
            Vector3 railTo = WideRegionKit.LocalGround(pile, new Vector2(-2.3f, 1.6f)) + Vector3.up * 0.05f;
            Beam(pile, "BrokenRail", railFrom, railTo, 0.07f, rustMetal, false);
            clear.Add(new NatureDecorator.ClearSpot(at, 2.6f));
            placed++;
        }
        NatureDecorator.MarkStatic(group.gameObject);
    }

    // ------------------------------------------------------------------ 고인 물

    private static void BuildSump(Transform root)
    {
        Transform water = new GameObject("Water").transform;
        water.SetParent(root, false);
        Vector4 pool = WideMineLayout.SumpPool;
        // 물 판 가장자리가 땅 속으로 들어가게: 땅이 물 높이와 만나는 곳보다 조금 크게
        Mesh disc = WideRegionKit.WaterDisc("Mine_Sump", pool.z * 0.95f, 701);
        GameObject plane = RegionMeshKit.Place("SumpWater", water, disc, sumpWater,
            new Vector3(pool.x, WideMineLayout.SumpWaterLevel, pool.y), Quaternion.identity, RegionMeshKit.ColliderKind.None, false);
        plane.GetComponent<MeshRenderer>().receiveShadows = true;
        WideRegionKit.AddWaterSlowZone(water, "SumpSlowZone", new Vector3(pool.x, 0f, pool.y), new Vector2(pool.z * 2.2f, pool.z * 2.2f), WideMineLayout.SumpWaterLevel, 0.65f);
    }

    // ------------------------------------------------------------------ 자연물

    // 구덩이 밖: 마른 나무 무리(가장자리에서 떨어진 곳), 바위 무리, 쓰러진 통나무.
    // 구덩이 안: 나무·풀 없음 (CLAUDE.md 11번: 깊고 가파른 곳). 층 벽 밑마다 굴러 떨어진 돌 무더기.
    private static void BuildMineNature(Transform nature, List<NatureDecorator.ClearSpot> clear, MapSeed mapSeed)
    {
        NatureDecorator.Site site = new NatureDecorator.Site
        {
            halfSize = WideRegionKit.HalfSize,
            height = WideMineLayout.Height,
            distanceFromPath = WideMineLayout.DistanceFromPaths,
            pathHalfWidth = WideRegionKit.PathHalfWidth,
            blocked = (p, margin) =>
                (new Vector2(p.x, p.y) - WideMineLayout.LadderTop).magnitude < 5f + margin
                || Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) > WideMineLayout.BorderStart - 2f,
            lowestGrassHeight = -1.5f, // 구덩이 안(층 바닥)에는 풀이 없다
            maxRockSlope = 0.35f,
        };
        site.paths.AddRange(WideMineLayout.AllPaths);

        // 마른 나무 무리: 구덩이 가장자리에서 10m 넘게 떨어진 자연 땅
        System.Random random = mapSeed.Stream("mine/groves");
        List<Vector2> groves = new List<Vector2>();
        for (int attempt = 0; attempt < 400 && groves.Count < 16; attempt++)
        {
            Vector2 p = new Vector2(WideRegionKit.Range(random, -122f, 122f), WideRegionKit.Range(random, -122f, 122f));
            if (WideMineLayout.PitRatio(p.x, p.y, out _) > 1.14f && !site.blocked(p, 3f) && WideMineLayout.DistanceFromPaths(p.x, p.y) > 7f
                && !NearClearSpot(clear, p, 3f) && !OnSpoilHeap(p))
            {
                groves.Add(p);
            }
        }

        // 바위 무리: 층 벽 밑(아래층 바닥이 벽과 만나는 곳)마다 + 가장자리 밖 몇 곳 + 버력 더미 발치
        System.Random rockRandom = mapSeed.Stream("mine/rocks");
        List<Vector2> rocks = new List<Vector2>();
        for (int wall = 0; wall < WideMineLayout.WallRatios.Length; wall++)
        {
            int wanted = wall == 3 ? 5 : 9;
            for (int attempt = 0; attempt < 80 && wanted > 0; attempt++)
            {
                float angle = WideRegionKit.Range(rockRandom, 0f, 360f);
                Vector2 p = WideMineLayout.PitPoint(angle, WideMineLayout.WallRatios[wall] - 0.045f);
                if (WideMineLayout.DistanceFromPaths(p.x, p.y) > 5f && !NearClearSpot(clear, p, 2f) && WideRegionKit.Slope(p) < 0.3f
                    && (p - WideMineLayout.ExitMouth).magnitude > 14f)
                {
                    rocks.Add(p);
                    wanted--;
                }
            }
        }
        for (int attempt = 0; attempt < 120 && rocks.Count < 46; attempt++)
        {
            Vector2 p = new Vector2(WideRegionKit.Range(rockRandom, -120f, 120f), WideRegionKit.Range(rockRandom, -120f, 120f));
            if (WideMineLayout.PitRatio(p.x, p.y, out _) > 1.08f && !site.blocked(p, 2f) && WideMineLayout.DistanceFromPaths(p.x, p.y) > 4f)
            {
                rocks.Add(p);
            }
        }

        System.Random logRandom = mapSeed.Stream("mine/logs");
        List<Vector2> logs = new List<Vector2>();
        for (int attempt = 0; attempt < 200 && logs.Count < 6; attempt++)
        {
            Vector2 p = new Vector2(WideRegionKit.Range(logRandom, -120f, 120f), WideRegionKit.Range(logRandom, -120f, 120f));
            if (WideMineLayout.PitRatio(p.x, p.y, out _) > 1.1f && !site.blocked(p, 3f) && WideMineLayout.DistanceFromPaths(p.x, p.y) > 5f)
            {
                logs.Add(p);
            }
        }
        NatureDecorator decorator = new NatureDecorator(m, clear, site, mapSeed.StreamSeed("mine/nature"));
        // 마른 땅 나무: 2~3그루씩, 셋에 하나는 소나무
        decorator.BuildCustom(nature, groves.ToArray(), 5f, new Vector2Int(2, 3), 0.35f, rocks.ToArray(), logs.ToArray());
    }

    private static bool OnSpoilHeap(Vector2 p)
    {
        for (int i = 0; i < WideMineLayout.SpoilHeaps.Length; i++)
        {
            Vector4 heap = WideMineLayout.SpoilHeaps[i];
            if (new Vector2(p.x - heap.x, p.y - heap.y).magnitude < heap.z + 4f)
            {
                return true;
            }
        }
        return false;
    }

    // ------------------------------------------------------------------ 도움 함수

    // 두 점(parent 기준 로컬 좌표)을 잇는 각재(네모 막대). 충돌체 없음. shadows = false면 그림자를 끈다 (작은 부품).
    // parent가 원점에 있는 묶음(Places 아래 사다리·레일)이면 로컬 = 월드 좌표다.
    private static void Beam(Transform parent, string name, Vector3 from, Vector3 to, float thickness, Material material, bool shadows = true)
    {
        Vector3 delta = to - from;
        float length = delta.magnitude;
        if (length < 0.01f)
        {
            return;
        }
        Mesh box = RegionMeshKit.Box(new Vector3(thickness, thickness, length));
        GameObject beam = new GameObject(name);
        beam.transform.SetParent(parent, false);
        // from/to는 parent의 로컬 좌표로 받는다 (parent가 places처럼 원점에 있으면 월드와 같다)
        beam.transform.localPosition = (from + to) * 0.5f;
        beam.transform.localRotation = Quaternion.LookRotation(delta.normalized, Mathf.Abs(delta.normalized.y) > 0.99f ? Vector3.forward : Vector3.up);
        beam.AddComponent<MeshFilter>().sharedMesh = box;
        MeshRenderer renderer = beam.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        if (!shadows)
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private static void AddBox(GameObject target, Vector3 center, Vector3 size)
    {
        BoxCollider box = target.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
    }

    // 반지름 radius 둘레 땅 중 가장 낮은 높이 (구조물 밑이 뜨지 않게 그 높이에 세우고 기둥을 박는다)
    private static float LowestGround(Vector2 center, float radius)
    {
        float lowest = WideMineLayout.Height(center.x, center.y);
        for (int k = 0; k < 8; k++)
        {
            float a = k * Mathf.PI * 0.25f;
            lowest = Mathf.Min(lowest, WideMineLayout.Height(center.x + Mathf.Cos(a) * radius, center.y + Mathf.Sin(a) * radius));
        }
        return lowest;
    }

    // 반지름 radius 둘레 땅 중 가장 높은 높이 (마루가 땅에 묻히지 않게)
    private static float HighestGround(Vector2 center, float radius)
    {
        float highest = WideMineLayout.Height(center.x, center.y);
        for (int k = 0; k < 8; k++)
        {
            float a = k * Mathf.PI * 0.25f;
            highest = Mathf.Max(highest, WideMineLayout.Height(center.x + Mathf.Cos(a) * radius, center.y + Mathf.Sin(a) * radius));
        }
        return highest;
    }
}
