// =============================================================================
// WideSaltFlatsRegionBuilder.cs  (에디터 전용)
// 역할: "G 소금 사막 — 신기루 호수" 지역(약 15분, 300m x 300m)을 만든다. 설계도는 WideSaltFlatsLayout.cs.
//       소금 바닥(50m 조각 36개), 바위섬, 소금 기둥 숲, 진짜 짠물 웅덩이와 신기루 물, 좌초된 배, 소금 돌탑(길 안내),
//       버려진 소금 광부 야영지, 시작 캠프·쉼터·출구 굴, 보물 18개, 함정 13개, 환각 후보 자리를 놓는다.
// 붙이는 곳: 어디에도 붙이지 않는다. WideThemeSceneBuilder가 부른다.
//
// 심리전 장치 (CLAUDE.md 0번, "누가 무엇을 모르게 되나"):
//   - 신기루 물과 진짜 짠물 웅덩이는 멀리서 똑같다. 진짜 웅덩이 옆에만 보물이 있다 → 먼저 다녀온 사람만 어느 쪽이 진짜인지 안다.
//   - 소금 기둥 숲은 시야가 끊겨, 누가 함정을 밟았는지·누가 보물을 먼저 챙겼는지 다른 사람이 보지 못한다.
//   - 소금 돌탑(길 안내)은 확실한 안내다 (CLAUDE.md 11번 (1)). 속임수는 물과 시야에만 둔다.
//
// 성능 (CLAUDE.md 1번):
//   - 땅은 50m 조각, 바위·나무·소금 기둥은 LODGroup으로 멀면 그리지 않는다.
//   - 소금 기둥은 모양 6가지 메시를 돌려 쓴다 (같은 메시 + 같은 머티리얼 = 정적 배칭으로 한 번에 그려진다).
//   - 신기루 물은 반투명이라 비싼 편이다: 판 8장뿐이고, 가까이 가면 아예 끈다 (MirageWaterField).
//   - 풀·나무는 바위섬 둘레에만 (소금 바닥에는 자라지 않는다 = 지형 논리, 그리는 양도 준다).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class WideSaltFlatsRegionBuilder
{
    public const int DefaultSeed = 20261213;
    private const string Label = "[소금 사막]";
    private const string ThemeFolder = "Assets/_Project/Art/Materials/Map/SaltFlats/Theme";

    private static TestMapMaterials m;
    private static Material saltPillar, wetSalt, islandGravel, brineWater, bargeFill;

    public static WideRegionKit.Result Build(Transform parent, TestMapMaterials materials, int seed)
    {
        WideRegionKit.Begin(materials, WideSaltFlatsLayout.Height);
        ThemeMeshKit.ResetCache();
        m = materials;
        CreateThemeMaterials();
        MapSeed mapSeed = new MapSeed(seed);
        Transform root = new GameObject("Region_SaltFlats").transform;
        root.SetParent(parent, false);

        WideRegionKit.BuildGround(root, "SaltFlats", new[] { m.grass, m.path, m.cliffRock, wetSalt, islandGravel },
            SurfaceLayers, WideRegionKit.SteepRock);
        Physics.SyncTransforms(); // 방금 만든 땅 충돌체를 광선 검사가 바로 쓰게

        // ---- 자리 정하기 (보물·상자·함정을 먼저 정해야 장식이 그 자리를 비운다) ----
        Vector2[] lootSpots = LootSpots();
        Vector2[] chestSpots =
        {
            WideSaltFlatsLayout.MinerCamp + new Vector2(-4.6f, -3.6f),   // 0 보통 상자: 광부 야영지
            WideSaltFlatsLayout.RestCamp + new Vector2(4f, -4.5f),       // 1 작은 궤짝: 쉼터 (길 반대쪽)
            WideSaltFlatsLayout.PillarEnd + new Vector2(2.5f, 4f),       // 2 큰 보물상자: 소금 기둥 숲 끝
            WideSaltFlatsLayout.BrineEnd + new Vector2(-4f, -3f),        // 3 보통 상자: 짠물 웅덩이 지대 끝
        };
        Vector2[] relicSpots = { WideSaltFlatsLayout.BargeSpot + new Vector2(-5.5f, -5f) }; // 좌초된 배 그늘

        List<NatureDecorator.ClearSpot> clear = new List<NatureDecorator.ClearSpot>
        {
            new NatureDecorator.ClearSpot(WideSaltFlatsLayout.StartCamp, WideSaltFlatsLayout.CampClearRadius + 2f),
            new NatureDecorator.ClearSpot(WideSaltFlatsLayout.RestCamp, WideSaltFlatsLayout.CampClearRadius),
            new NatureDecorator.ClearSpot(WideSaltFlatsLayout.ExitMouth, 10f),
            new NatureDecorator.ClearSpot(WideSaltFlatsLayout.MinerCamp, 9f),
            new NatureDecorator.ClearSpot(WideSaltFlatsLayout.BargeSpot, 10f),
            new NatureDecorator.ClearSpot(WideSaltFlatsLayout.PillarEnd, 7f),
            new NatureDecorator.ClearSpot(WideSaltFlatsLayout.BrineEnd, 7f),
        };
        AddClearSpots(clear, lootSpots, 2.2f);
        AddClearSpots(clear, chestSpots, 2.6f);
        AddClearSpots(clear, relicSpots, 2f);

        // ---- 랜드마크와 장소 ----
        Transform places = new GameObject("Places").transform;
        places.SetParent(root, false);
        WideRegionKit.BuildStartCamp(places, WideSaltFlatsLayout.StartCamp + new Vector2(-4.5f, -2f));
        Transform restCamp = WideRegionKit.BuildRestCamp(places, WideSaltFlatsLayout.RestCamp);
        BuildSaltWindbreak(restCamp);
        BuildMinerCamp(places);
        BuildBarge(places);
        BuildSaltCairns(places);
        WideRegionKit.BuildExit(places, WideSaltFlatsLayout.ExitMouth, WideSaltFlatsLayout.ExitFloorHeight(), m.cliffRock,
            WideSaltFlatsLayout.ExitTunnelDepth, 141);
        WideRegionKit.BuildSignposts(places, WideSaltFlatsLayout.MainPath, WideSaltFlatsLayout.AllPaths, new[] { 4, 6, 7, 8 });

        // ---- 물: 진짜 짠물 웅덩이 + 신기루 ----
        BuildWater(root);

        // ---- 자연물: 바위섬 둘레의 바위·덤불·풀, 소금 기둥, 바랜 유목 ----
        Transform nature = new GameObject("Nature").transform;
        nature.SetParent(root, false);
        BuildIslandNature(nature, clear, mapSeed);
        // 가장자리 능선 발치의 무너진 돌무더기 (BorderRidgeShape 시안: 곧은 벽 대신 자연 능선)
        BorderRidgeShape.BuildFootScree(nature, WideSaltFlatsLayout.Height, WideSaltFlatsLayout.BorderStart, WideRegionKit.HalfSize - 2f, m.boulder, mapSeed.Stream("salt/borderScree"),
            (x, z) => WideRegionKit.NearExitTunnel(x, z, WideSaltFlatsLayout.ExitMouth, WideSaltFlatsLayout.ExitTunnelDepth));
        BuildSaltPillars(nature, clear, mapSeed.Stream("salt/pillars"));
        BuildDriftwood(nature, clear, mapSeed.Stream("salt/driftwood"));

        // ---- 보물·함정·환각 자리 ----
        RegionBuildResult region = new RegionBuildResult
        {
            style = RegionStyle.SaltFlats,
            root = root,
            entrance = WideRegionKit.Ground(WideSaltFlatsLayout.StartCamp + new Vector2(0f, 3f)),
            exit = WideRegionKit.Ground(WideSaltFlatsLayout.ExitMouth),
            groundHeight = WideSaltFlatsLayout.Height,
            look = RegionLightingSetup.CreateLook(RegionStyle.SaltFlats, materials),
        };
        Vector3[] treasurePositions = new Vector3[lootSpots.Length];
        for (int i = 0; i < lootSpots.Length; i++)
        {
            treasurePositions[i] = WideRegionKit.Ground(lootSpots[i]);
        }
        // 소금 사막은 원석(소금 결정 사이에서 나온 보석)과 옛 동전(배에 실렸던 짐)이 많다
        // 땅에 놓이는 보물은 여행 중 떨어뜨렸을 법한 것(동전, 주머니, 원석)만 둔다. 우상 조각은 유적 신전에서만 (2026-12-13 테스트 지적).
        LootKind[] kindCycle = { LootKind.RoughGem, LootKind.OldCoins, LootKind.ExplorerPouch, LootKind.RoughGem, LootKind.RoughGem };
        region.treasureKinds = new LootKind[treasurePositions.Length];
        for (int i = 0; i < region.treasureKinds.Length; i++)
        {
            region.treasureKinds[i] = kindCycle[i % kindCycle.Length];
        }
        region.treasures = RegionContentBuilder.BuildTreasures(root, materials, treasurePositions, region.treasureKinds);

        region.traps = BuildTraps(root, lootSpots, chestSpots);
        Vector2[][] p = { WideSaltFlatsLayout.MainPath, WideSaltFlatsLayout.BrineBranch, WideSaltFlatsLayout.MinerBranch,
                          WideSaltFlatsLayout.BargeLoop, WideSaltFlatsLayout.PillarBranch };
        region.fakeTrapSpots = RegionContentBuilder.CreateSpots(root, "FakeTrapSpot", new[]
        {
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[0], 2, 0.5f, 0f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[0], 6, 0.5f, 0f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[1], 2, 0.4f, 0f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[3], 2, 0.5f, 0f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[4], 1, 0.5f, 0f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[0], 10, 0.5f, 0f)),
        });
        // 가짜 보물은 신기루 물가에도 둔다: 환각 중인 사람에게는 "신기루 옆 보물"이 보여, 신기루가 진짜 물처럼 믿기게 된다
        region.fakeTreasureSpots = RegionContentBuilder.CreateSpots(root, "FakeTreasureSpot", new[]
        {
            WideRegionKit.Ground(MirageShore(0, 0.8f)),
            WideRegionKit.Ground(MirageShore(1, 2.4f)),
            WideRegionKit.Ground(MirageShore(6, 4f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[0], 9, 0.5f, -6f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[2], 1, 0.5f, 5f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[4], 2, 0.5f, -5f)),
        });

        WideRegionKit.BuildBounds(root);
        WideRegionKit.AddDistanceCulling(root, Label, "Nature/Trees", "Nature/Rocks", "Nature/SaltPillars", "Nature/Driftwood");

        float[] chestYaws = new float[chestSpots.Length];
        for (int i = 0; i < chestSpots.Length; i++)
        {
            chestYaws[i] = WideRegionKit.YawTowardPath(WideSaltFlatsLayout.AllPaths, chestSpots[i]);
        }
        return new WideRegionKit.Result
        {
            region = region,
            chestPositions = chestSpots,
            chestYaws = chestYaws,
            relicPositions = relicSpots,
            relicDeliveryCenter = WideRegionKit.Ground(WideSaltFlatsLayout.RestCamp),
            campRadius = WideSaltFlatsLayout.CampClearRadius,
            routes = Routes(),
            mainPath = WideSaltFlatsLayout.MainPath,
            label = Label,
        };
    }

    // ------------------------------------------------------------------ 머티리얼

    private static void CreateThemeMaterials()
    {
        // 소금 기둥: 바닥보다 조금 밝고 결이 크다 (세로로 선 면이라 tiling을 줄여 무늬가 잘게 반복되지 않게)
        saltPillar = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Salt_Pillar", "salt-crust", TestMapMaterials.HexColor("#ECE4DA"), 0.15f, 0.5f, 1.4f);
        // 웅덩이 물가: 물에 젖어 어두운 소금
        wetSalt = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Salt_WetCrust", "salt-crust", TestMapMaterials.HexColor("#B4AAA0"), 0.4f, 1f, 0.8f);
        // 바위섬 발치: 소금이 아닌 자갈 흙 (풀과 덤불은 여기에만 자란다)
        islandGravel = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Salt_IslandGravel", "dry-dirt-rocks", TestMapMaterials.HexColor("#B0A498"), 0.08f, 1.2f, 1f);
        // 배 안에 쌓인 소금 모래
        bargeFill = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Salt_BargeFill", "salt-crust", TestMapMaterials.HexColor("#D2C8BC"), 0.1f, 0.6f, 1f);
        // 물: 하늘을 비추는 옅은 청회색. 진짜 웅덩이와 신기루가 같은 머티리얼을 쓴다 (멀리서 구분되지 않게)
        Color water = TestMapMaterials.HexColor("#A2B4C2");
        water.a = 0.85f;
        brineWater = WideRegionKit.TransparentWaterMaterial(ThemeFolder, "M_Salt_Water", water, 0.95f);
    }

    // 0 = 소금 바닥, 1 = 다져진 길, 2 = 가파른 바위(세모 면 기울기, WideRegionKit.SteepRock), 3 = 젖은 물가, 4 = 바위섬 발치 자갈.
    // 앞의 층이 먼저 이긴다. 값이 0보다 크면 그 재질이고, 잡음(EdgeNoise)으로 경계가 칸 모양 대신 구불구불한 선이 된다.
    private static readonly GroundSurfaceClip.Layer[] SurfaceLayers =
    {
        new GroundSurfaceClip.Layer(1, (x, z) => WideRegionKit.PathField(WideSaltFlatsLayout.DistanceFromPaths(x, z), x, z)),
        new GroundSurfaceClip.Layer(3, BrineShoreField),
        new GroundSurfaceClip.Layer(4, (x, z) => 9f - IslandRing(x, z) + GroundSurfaceClip.EdgeNoise(x, z, 23.7f) * 1.2f),
    };

    // 젖은 물가: 가장 가까운 웅덩이 둘레 1.2m 안 (물이 스민 자국이라 굽이를 조금 크게)
    private static float BrineShoreField(float x, float z)
    {
        float best = float.MinValue;
        for (int i = 0; i < WideSaltFlatsLayout.BrinePools.Length; i++)
        {
            Vector3 pool = WideSaltFlatsLayout.BrinePools[i];
            best = Mathf.Max(best, pool.z + 1.2f - new Vector2(x - pool.x, z - pool.y).magnitude);
        }
        return best + GroundSurfaceClip.EdgeNoise(x, z, 15.1f) * 0.5f;
    }

    // 가장 가까운 바위섬 가장자리(반지름)에서 바깥쪽 거리 (섬 안이면 음수)
    private static float IslandRing(float x, float z)
    {
        float best = float.MaxValue;
        for (int i = 0; i < WideSaltFlatsLayout.Islands.Length; i++)
        {
            Vector4 s = WideSaltFlatsLayout.Islands[i];
            best = Mathf.Min(best, new Vector2(x - s.x, z - s.y).magnitude - s.z);
        }
        return best;
    }

    // ------------------------------------------------------------------ 자리

    // 보물 18곳: 길에서 조금 벗어난 곳, 막다른 길 끝마다 둘~셋, 진짜 웅덩이 물가, 배·바위섬 그늘
    private static Vector2[] LootSpots()
    {
        Vector2[] main = WideSaltFlatsLayout.MainPath;
        return new[]
        {
            WideRegionKit.BesidePath(main, 1, 0.5f, 7f),
            WideRegionKit.BesidePath(main, 3, 0.5f, -8f),
            WideRegionKit.BesidePath(main, 5, 0.6f, 9f),
            WideRegionKit.BesidePath(main, 8, 0.5f, -7f),
            WideRegionKit.BesidePath(main, 10, 0.5f, 8f),
            WideRegionKit.BesidePath(main, 12, 0.4f, -6f),
            BrineShore(0, 0.5f),                                               // 진짜 웅덩이 물가 (신기루 물가에는 없다)
            BrineShore(1, 3.6f),
            BrineShore(4, 1.2f),
            WideSaltFlatsLayout.BrineEnd + new Vector2(3.5f, 2f),
            WideSaltFlatsLayout.MinerCamp + new Vector2(-2f, 4.5f),            // 광부 야영지
            WideSaltFlatsLayout.MinerCamp + new Vector2(3.5f, -4f),
            WideSaltFlatsLayout.PillarEnd + new Vector2(-3.5f, 2f),            // 소금 기둥 숲
            WideSaltFlatsLayout.PillarEnd + new Vector2(4.5f, -2f),
            WideRegionKit.BesidePath(WideSaltFlatsLayout.PillarBranch, 1, 0.6f, -5f),
            WideSaltFlatsLayout.BargeSpot + new Vector2(6f, -5f),             // 좌초된 배 옆
            new Vector2(6f, 48f),                                              // 모루 바위 발치
            WideRegionKit.BesidePath(WideSaltFlatsLayout.BargeLoop, 3, 0.5f, -6f),
        };
    }

    // 진짜 웅덩이 i번의 물가(물 밖 마른 땅) 한 점. angle = 라디안.
    private static Vector2 BrineShore(int index, float angle)
    {
        Vector3 pool = WideSaltFlatsLayout.BrinePools[index];
        return new Vector2(pool.x, pool.y) + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (pool.z + 1.6f);
    }

    private static Vector2 MirageShore(int index, float angle)
    {
        Vector3 pool = WideSaltFlatsLayout.MiragePools[index];
        return new Vector2(pool.x, pool.y) + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (pool.z - 2f);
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

    // 함정 13개: 보물·상자 바로 앞(길에서 걸어가면 밟는 자리), 소금 기둥 숲 좁은 길목 (CLAUDE.md 11번: 밟을 자리에만).
    // 이빨 덫은 소금 껍질 아래 숨긴다 (덮개 = 소금색 낙엽 칸). 가시 발판은 바닥 소금과 같은 재질 덮개.
    private static Trap[] BuildTraps(Transform root, Vector2[] lootSpots, Vector2[] chestSpots)
    {
        Transform traps = new GameObject("Traps").transform;
        traps.SetParent(root, false);
        Transform supports = new GameObject("TrapSupports").transform;
        supports.SetParent(root, false);
        Vector2[][] paths = WideSaltFlatsLayout.AllPaths;

        List<TrapKind> kinds = new List<TrapKind>();
        List<Vector2> spots = new List<Vector2>();
        int[] guardedLoot = { 1, 3, 6, 8, 9, 11, 13, 15, 17 };
        for (int i = 0; i < guardedLoot.Length; i++)
        {
            spots.Add(WideRegionKit.InFrontToward(paths, lootSpots[guardedLoot[i]], 1.5f));
            kinds.Add(i % 3 == 1 ? TrapKind.JawTrap : TrapKind.SpikePlate);
        }
        spots.Add(WideRegionKit.InFrontToward(paths, chestSpots[0], 1.9f));
        kinds.Add(TrapKind.JawTrap);
        spots.Add(WideRegionKit.InFrontToward(paths, chestSpots[2], 2.3f));
        kinds.Add(TrapKind.SpikePlate);
        // 소금 기둥 숲 길목 둘 (시야가 끊기는 곳)
        spots.Add(WideRegionKit.BesidePath(WideSaltFlatsLayout.PillarBranch, 1, 0.75f, 0f));
        kinds.Add(TrapKind.SpikePlate);
        spots.Add(WideRegionKit.BesidePath(WideSaltFlatsLayout.PillarBranch, 2, 0.5f, 0f));
        kinds.Add(TrapKind.JawTrap);

        Trap[] result = new Trap[spots.Count];
        for (int i = 0; i < spots.Count; i++)
        {
            float yaw = WideRegionKit.YawTowardPath(paths, spots[i]) + i * 37f;
            result[i] = TrapPlacer.Place(kinds[i], "Trap_" + (i + 1) + "_" + kinds[i], traps, supports, m,
                WideRegionKit.Ground(spots[i]), yaw, pathDistance: (x, z) => WideRegionKit.DistanceFromPaths(paths, x, z, out _));
        }
        return result;
    }

    // 보호 구역 검사용 길 목록 (ProtectedZoneCheck): 본길은 출구 굴 안쪽까지
    private static List<ProtectedZoneCheck.Route> Routes()
    {
        List<Vector2> main = new List<Vector2>(WideSaltFlatsLayout.MainPath);
        main.Add(WideSaltFlatsLayout.ExitMouth + Vector2.up * (WideSaltFlatsLayout.ExitTunnelDepth - 1.5f));
        // 굴 안(곧은 굴 끝 → 꺾인 굴 끝)까지 사람 몸으로 걸어 보고, 그 안의 장식을 치운다 (2026-12-13 테스트: 굴 깊숙이 돌덩이)
        WideRegionKit.AddExitTunnelRoute(main, WideSaltFlatsLayout.ExitMouth, WideSaltFlatsLayout.ExitTunnelDepth);
        float width = WideRegionKit.PathHalfWidth + 0.2f;
        return new List<ProtectedZoneCheck.Route>
        {
            new ProtectedZoneCheck.Route { name = "소금 사막 본길", points = main.ToArray(), halfWidth = width },
            new ProtectedZoneCheck.Route { name = "짠물 웅덩이 갈림길", points = WideSaltFlatsLayout.BrineBranch, halfWidth = width },
            new ProtectedZoneCheck.Route { name = "광부 야영지 갈림길", points = WideSaltFlatsLayout.MinerBranch, halfWidth = width },
            new ProtectedZoneCheck.Route { name = "좌초된 배 돌아오는 길", points = WideSaltFlatsLayout.BargeLoop, halfWidth = width },
            new ProtectedZoneCheck.Route { name = "소금 기둥 숲 갈림길", points = WideSaltFlatsLayout.PillarBranch, halfWidth = width },
        };
    }

    // ------------------------------------------------------------------ 물

    private static void BuildWater(Transform root)
    {
        Transform water = new GameObject("Water").transform;
        water.SetParent(root, false);

        // 진짜 짠물 웅덩이: 파인 땅 위 물 판 + 물속이면 느려지는 구역. 물 판은 가장자리가 땅 속으로 들어가게 조금 크게.
        for (int i = 0; i < WideSaltFlatsLayout.BrinePools.Length; i++)
        {
            Vector3 pool = WideSaltFlatsLayout.BrinePools[i];
            float surface = WideSaltFlatsLayout.BrineSurface(i);
            Mesh disc = WideRegionKit.WaterDisc("SaltWater_Brine_" + i, pool.z * 0.85f, 300 + i);
            GameObject plane = RegionMeshKit.Place("BrineWater_" + (i + 1), water, disc, brineWater,
                new Vector3(pool.x, surface, pool.y), Quaternion.identity, RegionMeshKit.ColliderKind.None, false);
            plane.GetComponent<MeshRenderer>().receiveShadows = true;
            WideRegionKit.AddWaterSlowZone(water, "BrineSlowZone_" + (i + 1), new Vector3(pool.x, 0f, pool.y),
                new Vector2(pool.z * 2f, pool.z * 2f), surface, 0.7f);
        }

        // 신기루 물: 평평하게 고른 소금 위 2.5cm에 같은 물 판. 다가가면 MirageWaterField가 투명하게 지운다.
        Transform mirage = new GameObject("MirageWater").transform;
        mirage.SetParent(water, false);
        Renderer[] renderers = new Renderer[WideSaltFlatsLayout.MiragePools.Length];
        float[] radii = new float[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            Vector3 pool = WideSaltFlatsLayout.MiragePools[i];
            // 물 판 가장자리(울퉁불퉁 최대 +18%)가 평평하게 고른 땅(반지름 + 0.5m) 밖으로 나가 뜨지 않게 0.82배
            Mesh disc = WideRegionKit.WaterDisc("SaltWater_Mirage_" + i, pool.z * 0.82f, 400 + i);
            GameObject plane = NatureDecorator.CreateMeshObject("MiragePatch_" + (i + 1), mirage, disc, brineWater,
                new Vector3(pool.x, WideSaltFlatsLayout.FlatHeight(pool.x, pool.y) + 0.025f, pool.y), Quaternion.identity, Vector3.one);
            MeshRenderer renderer = plane.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderers[i] = renderer;
            radii[i] = pool.z;
        }
        mirage.gameObject.AddComponent<MirageWaterField>().Configure(renderers, radii, 0.85f);
    }

    // ------------------------------------------------------------------ 장소

    // 쉼터 바람막이: 잘라 쌓은 소금 벽돌 반원 담 (무릎~허리 높이). 소금 사막 쉼터임을 한눈에 알게.
    private static void BuildSaltWindbreak(Transform camp)
    {
        Transform wall = new GameObject("SaltBlockCairn_Windbreak").transform;
        wall.SetParent(camp, false);
        Mesh block = RegionMeshKit.Box(new Vector3(0.7f, 0.32f, 0.42f));
        for (int k = 0; k < 9; k++)
        {
            float angle = Mathf.Lerp(150f, 290f, k / 8f) * Mathf.Deg2Rad;
            Vector2 at = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 5.6f;
            int rows = k % 3 == 0 ? 2 : 3;
            Vector3 ground = WideRegionKit.LocalGround(camp, at);
            for (int r = 0; r < rows; r++)
            {
                GameObject piece = NatureDecorator.CreateMeshObject("Cairn_SaltBlock", wall, block, saltPillar,
                    ground + Vector3.up * (0.14f + r * 0.32f), Quaternion.Euler(0f, -angle * Mathf.Rad2Deg + 90f + (r % 2) * 6f, 0f),
                    Vector3.one, local: true);
                piece.AddComponent<BoxCollider>();
            }
        }
        NatureDecorator.MarkStatic(wall.gameObject);
    }

    // 버려진 소금 광부 야영지: 꺼진 모닥불, 잘라 쌓은 소금 벽돌 더미(천을 덮음), 썰매, 상자, 쓰러진 깃대.
    // 왜 버려졌나 보이게: 불 꺼진 재, 반쯤 무너진 벽돌 더미, 넘어진 상자.
    private static void BuildMinerCamp(Transform places)
    {
        Transform camp = WideRegionKit.CreatePlace(places, "SaltMinerCamp", WideSaltFlatsLayout.MinerCamp + new Vector2(1.5f, 0f));
        WideRegionKit.BuildFirePit(camp, 1f, false);
        WideRegionKit.BuildSeatLogs(camp, 2, 2.2f, 40);
        Mesh block = RegionMeshKit.Box(new Vector3(0.7f, 0.32f, 0.42f));

        // 소금 벽돌 더미 둘: 하나는 반듯, 하나는 무너져 몇 개가 바닥에 흩어졌다
        for (int stack = 0; stack < 2; stack++)
        {
            Transform pile = new GameObject("SaltBlockCairn_" + (stack + 1)).transform;
            pile.SetParent(camp, false);
            Vector2 at = stack == 0 ? new Vector2(4.2f, 2.6f) : new Vector2(-3.8f, 3.4f);
            pile.localPosition = WideRegionKit.LocalGround(camp, at);
            pile.localRotation = Quaternion.Euler(0f, stack * 35f + 10f, 0f);
            int layers = stack == 0 ? 3 : 2;
            for (int layer = 0; layer < layers; layer++)
            {
                for (int row = 0; row < 2; row++)
                {
                    for (int col = 0; col < 2; col++)
                    {
                        // 층마다 90도 돌려 쌓는다 (실제로 벽돌을 이렇게 엇갈려 쌓아야 무너지지 않는다)
                        bool turned = layer % 2 == 1;
                        Vector3 local = turned
                            ? new Vector3(-0.22f + row * 0.44f, 0.16f + layer * 0.32f, -0.36f + col * 0.72f)
                            : new Vector3(-0.36f + col * 0.72f, 0.16f + layer * 0.32f, -0.22f + row * 0.44f);
                        GameObject piece = NatureDecorator.CreateMeshObject("Cairn_SaltBlock", pile, block, saltPillar, local,
                            Quaternion.Euler(0f, turned ? 90f : 0f, 0f), Vector3.one, local: true);
                        piece.AddComponent<BoxCollider>();
                    }
                }
            }
            if (stack == 0)
            {
                // 반듯한 더미에는 바람에 날리지 않게 덮은 천 (가장자리가 처진다)
                CampPropBuilder.BuildClothSheet(pile, "Tarp", new Vector3(0f, 0.98f, 0f), Quaternion.identity, 1.7f, 1.3f, 0.25f, m.tentCanvas, 151);
            }
        }
        // 무너진 더미에서 굴러 나온 벽돌 셋 (땅에 비스듬히)
        for (int k = 0; k < 3; k++)
        {
            Vector2 at = new Vector2(-3.8f, 3.4f) + new Vector2(Mathf.Cos(k * 2.1f + 0.5f), Mathf.Sin(k * 2.1f + 0.5f)) * 1.5f;
            GameObject fallen = NatureDecorator.CreateMeshObject("SaltBlockStone", camp, block, saltPillar,
                WideRegionKit.LocalGround(camp, at) + Vector3.up * 0.13f, Quaternion.Euler(k * 9f - 6f, k * 70f, 8f - k * 5f), Vector3.one, local: true);
            fallen.AddComponent<BoxCollider>();
        }
        BuildSledge(camp, new Vector2(1.2f, -3.6f), 25f);
        CampPropBuilder.BuildCrate(camp, camp.position + WideRegionKit.LocalGround(camp, new Vector2(-2.6f, -2.2f)), 0.6f, 50f, m);
        CampPropBuilder.BuildCrate(camp, camp.position + WideRegionKit.LocalGround(camp, new Vector2(2.9f, 4.6f)), 0.45f, -30f, m);
        WideRegionKit.BuildFlagPole(camp, new Vector2(-5.2f, -0.6f), 3.2f, 152);
        NatureDecorator.MarkStatic(camp.gameObject);
    }

    // 소금 벽돌을 끌던 나무 썰매: 앞이 들린 활주대 둘 + 가로 널빤지 다섯. 충돌체는 썰매 전체 상자 하나.
    private static void BuildSledge(Transform camp, Vector2 at, float yaw)
    {
        Transform sledge = new GameObject("SaltSledge").transform;
        sledge.SetParent(camp, false);
        sledge.localPosition = WideRegionKit.LocalGround(camp, at);
        sledge.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Mesh runner = RegionMeshKit.Box(new Vector3(0.09f, 0.12f, 2.1f));
        Mesh tip = RegionMeshKit.Box(new Vector3(0.09f, 0.12f, 0.45f));
        Mesh slat = RegionMeshKit.Box(new Vector3(0.95f, 0.05f, 0.22f));
        for (int side = -1; side <= 1; side += 2)
        {
            NatureDecorator.CreateMeshObject("Runner", sledge, runner, m.plankDark, new Vector3(side * 0.42f, 0.06f, 0f), Quaternion.identity, Vector3.one, local: true);
            // 앞이 들린 끝: 활주대 앞에서 30도 위로
            NatureDecorator.CreateMeshObject("RunnerTip", sledge, tip, m.plankDark, new Vector3(side * 0.42f, 0.15f, 1.22f), Quaternion.Euler(-30f, 0f, 0f), Vector3.one, local: true);
        }
        for (int k = 0; k < 5; k++)
        {
            NatureDecorator.CreateMeshObject("Slat", sledge, slat, m.plankLight, new Vector3(0f, 0.145f, -0.8f + k * 0.4f), Quaternion.Euler(0f, k * 1.5f - 3f, 0f), Vector3.one, local: true);
        }
        // 끄는 밧줄: 앞 끝에서 땅으로 늘어진다
        Mesh rope = RegionMeshKit.Cylinder(0.02f, 0.02f, 1.3f, 6);
        NatureDecorator.CreateMeshObject("PullRope", sledge, rope, m.rope, new Vector3(0f, 0.2f, 1.35f), Quaternion.Euler(80f, 0f, 0f), Vector3.one, local: true);
        BoxCollider box = sledge.gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.1f, 0.1f);
        box.size = new Vector3(1f, 0.2f, 2.4f);
    }

    // 좌초된 배: 호수가 마를 때 남겨진 소금 운반선. 반쯤 묻혀 기울었고, 안에는 소금 모래가 쌓였다.
    // 부러진 돛대, 가로대, 떨어져 나온 키. 멀리서도 보이는 큰 표지 (CLAUDE.md 11번: 랜드마크).
    private static void BuildBarge(Transform places)
    {
        Vector2 spot = WideSaltFlatsLayout.BargeSpot;
        Transform barge = new GameObject("StrandedBarge").transform;
        barge.SetParent(places, false);
        float ground = WideSaltFlatsLayout.Height(spot.x, spot.y);
        const float length = 13f, beam = 4.2f, depth = 1.9f;
        // 0.6m 묻히고 옆으로 14도 (갑판 안이 보이게), 앞으로 3도 기울었다
        barge.SetPositionAndRotation(new Vector3(spot.x, ground - 0.6f, spot.y), Quaternion.Euler(-3f, WideSaltFlatsLayout.BargeYaw, 14f));

        Mesh hull = ThemeMeshKit.Hull("Hull_Barge", length, beam, depth, 0.95f);
        GameObject body = NatureDecorator.CreateMeshObject("Hull", barge, hull, m.plankDark, Vector3.zero, Quaternion.identity, Vector3.one, local: true);
        body.GetComponent<MeshRenderer>().sharedMaterials = new[] { m.plankDark, bargeFill };

        // 가로대(앉는 판) 셋: 뱃전 사이에 걸친다
        Mesh thwart = RegionMeshKit.Box(new Vector3(beam - 0.5f, 0.08f, 0.3f));
        for (int k = 0; k < 3; k++)
        {
            float z = -3f + k * 3f;
            NatureDecorator.CreateMeshObject("Thwart", barge, thwart, m.plankLight, new Vector3(0f, depth - 0.25f, z), Quaternion.identity, Vector3.one, local: true);
        }
        // 부러진 돛대: 가운데에 서서 3.4m에서 꺾여 끝이 쪼개졌다 + 꺾인 윗부분이 배 옆 소금 위에 누워 있다
        Mesh mast = RegionMeshKit.Cylinder(0.16f, 0.12f, 3.4f + depth, 8);
        NatureDecorator.CreateMeshObject("Mast", barge, mast, m.plankDark, new Vector3(0f, 0.3f, 1.2f), Quaternion.identity, Vector3.one, local: true);
        Mesh splinter = RegionMeshKit.Cylinder(0.12f, 0.02f, 0.5f, 6);
        NatureDecorator.CreateMeshObject("MastSplinter", barge, splinter, m.plankDark, new Vector3(0.03f, 0.3f + 3.4f + depth, 1.2f), Quaternion.Euler(0f, 0f, 12f), Vector3.one, local: true);
        Vector3 brokenFrom = barge.InverseTransformPoint(WideRegionKit.Ground(spot + Rotate(new Vector2(3.2f, 1f), WideSaltFlatsLayout.BargeYaw)) + Vector3.up * 0.12f);
        Vector3 brokenTo = barge.InverseTransformPoint(WideRegionKit.Ground(spot + Rotate(new Vector2(6.8f, 3.4f), WideSaltFlatsLayout.BargeYaw)) + Vector3.up * 0.12f);
        GameObject brokenTop = LogBuilder.Build(barge, "FallenLog_MastTop", brokenFrom, brokenTo, 0.12f, m, 161);
        LogBuilder.AddSolidCapsule(brokenTop, (brokenTo - brokenFrom).magnitude, 0.12f);
        // 떨어져 나온 키: 고물 뒤 땅에 비스듬히 박혀 있다
        Mesh rudder = RegionMeshKit.Box(new Vector3(0.1f, 1.4f, 0.7f));
        Vector3 rudderAt = barge.InverseTransformPoint(WideRegionKit.Ground(spot + Rotate(new Vector2(-1.4f, -7.8f), WideSaltFlatsLayout.BargeYaw)) + Vector3.up * 0.45f);
        GameObject rudderPart = NatureDecorator.CreateMeshObject("Rudder", barge, rudder, m.plankLight, rudderAt, Quaternion.Euler(18f, 0f, -10f), Vector3.one, local: true);
        rudderPart.AddComponent<BoxCollider>();

        // 충돌체: 배 몸통을 상자 둘로 감싼다 (앞뒤로 좁아지니 가운데 큰 상자 + 앞뒤 작은 상자 하나에 묶는다).
        // 같은 오브젝트(배 루트)에 달아서 겹침 검사가 "한 물체"로 본다.
        AddBox(barge.gameObject, new Vector3(0f, depth * 0.5f, 0f), new Vector3(beam * 0.9f, depth, length * 0.55f));
        AddBox(barge.gameObject, new Vector3(0f, depth * 0.5f, 0f), new Vector3(beam * 0.5f, depth, length * 0.9f));
        AddBox(barge.gameObject, new Vector3(0f, depth + 1.7f, 1.2f), new Vector3(0.35f, 3.4f, 0.35f)); // 돛대
        NatureDecorator.MarkStatic(barge.gameObject);
    }

    private static void AddBox(GameObject target, Vector3 center, Vector3 size)
    {
        BoxCollider box = target.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
    }

    private static Vector2 Rotate(Vector2 local, float yawDegrees)
    {
        // 위에서 본 회전 (유니티 y축 회전과 같은 방향: +z가 앞, 시계 방향이 +)
        float r = yawDegrees * Mathf.Deg2Rad;
        return new Vector2(local.x * Mathf.Cos(r) + local.y * Mathf.Sin(r), -local.x * Mathf.Sin(r) + local.y * Mathf.Cos(r));
    }

    // 소금 돌탑: 본길 옆 약 40m마다 소금 벽돌 넷을 줄어들게 쌓은 표지 (확실한 안내, CLAUDE.md 11번).
    // 평평해서 길이 잘 안 보이는 소금 바닥에서 "이쪽이 본길"을 알려 준다. 갈림길에는 두지 않는다 (탐험).
    private static void BuildSaltCairns(Transform places)
    {
        Transform group = new GameObject("RouteCairns").transform;
        group.SetParent(places, false);
        Vector2[] main = WideSaltFlatsLayout.MainPath;
        float walked = 0f, nextAt = 30f;
        int count = 0;
        for (int i = 0; i < main.Length - 2; i++)
        {
            float length = (main[i + 1] - main[i]).magnitude;
            while (nextAt < walked + length)
            {
                float t = (nextAt - walked) / length;
                float side = count % 2 == 0 ? 3.2f : -3.2f;
                Vector2 spot = WideRegionKit.BesidePath(main, i, t, side);
                if (WideSaltFlatsLayout.DistanceFromPaths(spot.x, spot.y) > WideRegionKit.PathHalfWidth + 1.2f
                    && WideSaltFlatsLayout.NearestPoolDistance(spot.x, spot.y) > 2f)
                {
                    BuildCairn(group, spot, count);
                    count++;
                }
                nextAt += 40f;
            }
            walked += length;
        }
        NatureDecorator.MarkStatic(group.gameObject);
    }

    private static void BuildCairn(Transform group, Vector2 spot, int index)
    {
        Transform cairn = new GameObject("SaltCairn_" + (index + 1)).transform;
        cairn.SetParent(group, false);
        cairn.position = WideRegionKit.Ground(spot);
        float y = -0.08f; // 맨 아래 벽돌은 땅에 8cm 묻는다
        for (int k = 0; k < 4; k++)
        {
            float shrink = 1f - k * 0.17f;
            Vector3 size = new Vector3(0.62f * shrink, 0.34f, 0.5f * shrink);
            Mesh block = RegionMeshKit.Box(size);
            GameObject piece = NatureDecorator.CreateMeshObject("Cairn_Block", cairn, block, saltPillar,
                new Vector3(0.03f * Mathf.Sin(k * 2f), y + size.y * 0.5f, 0.03f * Mathf.Cos(k * 3f)), Quaternion.Euler(0f, k * 23f + index * 40f, 0f), Vector3.one, local: true);
            piece.AddComponent<BoxCollider>();
            y += size.y;
        }
    }

    // ------------------------------------------------------------------ 자연

    // 바위섬 둘레(발치 자갈 띠)에만 바위 무더기·마른 덤불·풀. 소금 바닥 한가운데는 비워 둔다 (지형 논리).
    private static void BuildIslandNature(Transform nature, List<NatureDecorator.ClearSpot> clear, MapSeed mapSeed)
    {
        NatureDecorator.Site site = new NatureDecorator.Site
        {
            halfSize = WideRegionKit.HalfSize,
            height = WideSaltFlatsLayout.Height,
            distanceFromPath = WideSaltFlatsLayout.DistanceFromPaths,
            pathHalfWidth = WideRegionKit.PathHalfWidth,
            // 바위섬 발치 띠(섬 가장자리에서 2~13m) 밖, 물가, 가장자리 능선에는 두지 않는다
            blocked = (p, margin) =>
            {
                float ring = IslandRing(p.x, p.y);
                return ring < 2f + margin || ring > 13f - margin
                    || WideSaltFlatsLayout.NearestPoolDistance(p.x, p.y) < 2f + margin
                    || Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) > WideSaltFlatsLayout.BorderStart - 2f;
            },
            lowestGrassHeight = -100f,
            maxRockSlope = 0.35f,
        };
        site.paths.AddRange(WideSaltFlatsLayout.AllPaths);

        System.Random random = mapSeed.Stream("salt/groves");
        List<Vector2> groves = new List<Vector2>();
        List<Vector2> rocks = new List<Vector2>();
        System.Random rockRandom = mapSeed.Stream("salt/rocks");
        for (int i = 0; i < WideSaltFlatsLayout.Islands.Length; i++)
        {
            Vector4 s = WideSaltFlatsLayout.Islands[i];
            for (int k = 0; k < 3; k++)
            {
                float angle = WideRegionKit.Range(random, 0f, Mathf.PI * 2f);
                float distance = s.z + WideRegionKit.Range(random, 5f, 9f);
                groves.Add(new Vector2(s.x + Mathf.Cos(angle) * distance, s.y + Mathf.Sin(angle) * distance));
            }
            for (int k = 0; k < 7; k++)
            {
                float angle = WideRegionKit.Range(rockRandom, 0f, Mathf.PI * 2f);
                float distance = s.z + WideRegionKit.Range(rockRandom, 3f, 10f);
                rocks.Add(new Vector2(s.x + Mathf.Cos(angle) * distance, s.y + Mathf.Sin(angle) * distance));
            }
        }
        NatureDecorator decorator = new NatureDecorator(m, clear, site, mapSeed.StreamSeed("salt/nature"));
        // 덤불 같은 작은 나무 2~3그루씩, 소나무 없음 (마른 땅)
        decorator.BuildCustom(nature, groves.ToArray(), 4f, new Vector2Int(2, 3), 0f, rocks.ToArray(), new Vector2[0]);
    }

    // 소금 기둥: 북서쪽 숲에 빽빽하게 (시야를 끊는 미로), 나머지 바닥에는 작은 결정 무리가 드문드문.
    // 기둥 사이 간격은 2.4m 이상 (사람이 지나갈 틈), 길·보물 자리·물은 비운다.
    private static void BuildSaltPillars(Transform nature, List<NatureDecorator.ClearSpot> clear, System.Random random)
    {
        Transform group = new GameObject("SaltPillars").transform;
        group.SetParent(nature, false);
        Mesh[] shapes = new Mesh[6];
        for (int i = 0; i < shapes.Length; i++)
        {
            shapes[i] = ThemeMeshKit.SaltPillar(500 + i);
        }
        List<Vector3> placed = new List<Vector3>(); // (x, z, 반지름)
        int field = 0, scattered = 0;
        for (int attempt = 0; attempt < 900 && field < 110; attempt++)
        {
            Vector2 offset = Random2(random, WideSaltFlatsLayout.PillarFieldRadius);
            Vector2 p = WideSaltFlatsLayout.PillarFieldCenter + offset;
            // 숲 가장자리로 갈수록 낮고 듬성듬성
            float edge = offset.magnitude / WideSaltFlatsLayout.PillarFieldRadius;
            if (random.NextDouble() < edge * 0.6f)
            {
                continue;
            }
            float height = Mathf.Lerp(5.5f, 1.6f, edge) * WideRegionKit.Range(random, 0.7f, 1.15f);
            float radius = Mathf.Lerp(0.55f, 1.4f, height / 6f) * WideRegionKit.Range(random, 0.85f, 1.15f);
            if (TryPlacePillar(group, shapes, clear, placed, random, p, radius, height))
            {
                field++;
            }
        }
        // 흩어진 결정: 가늘고 낮은 기둥을 하나씩 두면 멀리서 그루터기·말뚝처럼 보인다.
        // 그래서 낮고 펑퍼짐한 소금 둔덕(높이 ≤ 지름)을 3~5개씩 무리로 둔다.
        for (int cluster = 0; cluster < 40 && scattered < 45; cluster++)
        {
            Vector2 center = new Vector2(WideRegionKit.Range(random, -118f, 118f), WideRegionKit.Range(random, -118f, 118f));
            int count = 3 + random.Next(3);
            for (int k = 0; k < count; k++)
            {
                Vector2 p = center + Random2(random, 6f);
                float radius = WideRegionKit.Range(random, 0.55f, 1.1f);
                float height = radius * WideRegionKit.Range(random, 0.6f, 1.2f);
                if (TryPlacePillar(group, shapes, clear, placed, random, p, radius, height))
                {
                    scattered++;
                }
            }
        }
        NatureDecorator.MarkStatic(group.gameObject);
        Debug.Log(Label + " 소금 기둥 숲 " + field + "개, 흩어진 결정 " + scattered + "개");
    }

    private static bool TryPlacePillar(Transform group, Mesh[] shapes, List<NatureDecorator.ClearSpot> clear, List<Vector3> placed,
        System.Random random, Vector2 p, float radius, float height)
    {
        if (WideSaltFlatsLayout.DistanceFromPaths(p.x, p.y) < WideRegionKit.PathHalfWidth + radius + 1.2f
            || NearClearSpot(clear, p, radius + 0.5f)
            || WideSaltFlatsLayout.NearestPoolDistance(p.x, p.y) < radius + 1.5f
            || WideSaltFlatsLayout.IsOnIsland(p.x, p.y, radius)
            || Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) > WideSaltFlatsLayout.BorderStart - 3f
            || WideRegionKit.Slope(p) > 0.25f)
        {
            return false;
        }
        for (int i = 0; i < placed.Count; i++)
        {
            // 기둥과 기둥 사이 2.4m 틈 (대원 몸 폭 1m + 여유): 숲 속을 실제로 걸어 다닐 수 있게
            if (new Vector2(placed[i].x - p.x, placed[i].y - p.y).magnitude < placed[i].z + radius + 2.4f)
            {
                return false;
            }
        }
        placed.Add(new Vector3(p.x, p.y, radius));
        // 밑동은 0.25m 묻는다 (비탈이 거의 없어 이 정도로 뜨지 않는다)
        Vector3 foot = WideRegionKit.Ground(p) - Vector3.up * 0.25f;
        GameObject pillar = NatureDecorator.CreateMeshObject("SaltPillarRock", group, shapes[random.Next(shapes.Length)], saltPillar,
            foot, Quaternion.Euler(0f, WideRegionKit.Range(random, 0f, 360f), 0f), new Vector3(radius, height + 0.25f, radius));
        if (height < 1f)
        {
            pillar.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 작은 결정은 그림자 끔
        }
        NatureDecorator.AddSolidCollider(pillar);
        return true;
    }

    private static Vector2 Random2(System.Random random, float radius)
    {
        float angle = WideRegionKit.Range(random, 0f, Mathf.PI * 2f);
        float distance = radius * Mathf.Sqrt((float)random.NextDouble());
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
    }

    // 하얗게 바랜 유목: 호수가 있던 시절 떠밀려 온 나무. 소금 바닥에 듬성듬성 누워 있다 (물가 근처에 조금 더).
    private static void BuildDriftwood(Transform nature, List<NatureDecorator.ClearSpot> clear, System.Random random)
    {
        Transform group = new GameObject("Driftwood").transform;
        group.SetParent(nature, false);
        int count = 0;
        for (int attempt = 0; attempt < 300 && count < 26; attempt++)
        {
            Vector2 p = new Vector2(WideRegionKit.Range(random, -120f, 120f), WideRegionKit.Range(random, -120f, 120f));
            if (WideSaltFlatsLayout.DistanceFromPaths(p.x, p.y) < WideRegionKit.PathHalfWidth + 3f || NearClearSpot(clear, p, 2.5f)
                || WideSaltFlatsLayout.NearestPoolDistance(p.x, p.y) < 1.5f || WideSaltFlatsLayout.IsOnIsland(p.x, p.y, 2f)
                || WideRegionKit.Slope(p) > 0.2f)
            {
                continue;
            }
            float yaw = WideRegionKit.Range(random, 0f, Mathf.PI * 2f);
            float length = WideRegionKit.Range(random, 1.6f, 3.6f);
            float radius = WideRegionKit.Range(random, 0.08f, 0.17f);
            Vector2 along = new Vector2(Mathf.Cos(yaw), Mathf.Sin(yaw)) * length * 0.5f;
            Vector3 from = WideRegionKit.Ground(p - along) + Vector3.up * radius * 0.6f;
            Vector3 to = WideRegionKit.Ground(p + along) + Vector3.up * radius * 0.6f;
            GameObject log = LogBuilder.Build(group, "FallenLog_Drift_" + (count + 1), from, to, radius, m, 700 + count);
            if (radius > 0.12f)
            {
                LogBuilder.AddSolidCapsule(log, (to - from).magnitude, radius);
            }
            count++;
        }
        NatureDecorator.MarkStatic(group.gameObject);
    }
}
