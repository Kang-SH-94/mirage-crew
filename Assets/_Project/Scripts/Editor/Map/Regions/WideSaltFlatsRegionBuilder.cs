// =============================================================================
// WideSaltFlatsRegionBuilder.cs  (에디터 전용)
// 역할: "G 소금 사막 — 신기루 호수" 지역(약 15분, 300m x 300m)을 만든다. 설계도는 WideSaltFlatsLayout.cs.
//       소금 바닥(50m 조각 36개), 바위섬, 소금 첨탑 숲, 진짜 짠물 웅덩이(오아시스)와 크고 길쭉한 신기루 호수 넷,
//       호수 둘레 볼거리(선착장 말뚝, 짐승 뼈, 소금 결정), 좌초된 배, 버려진 소금 광부 야영지,
//       시작 캠프·쉼터·출구 굴, 보물 18개, 함정 13개, 환각 후보 자리를 놓는다.
//       2026-12-13 재디자인: 불규칙한 소금 껍질 질감, 자연스러운 첨탑, 사각 블록 구조물 삭제, 깃발은 네 곳만.
// 붙이는 곳: 어디에도 붙이지 않는다. WideThemeSceneBuilder가 부른다.
//
// 심리전 장치 (CLAUDE.md 0번, "누가 무엇을 모르게 되나"):
//   - 신기루 물과 진짜 짠물 웅덩이는 멀리서 똑같다. 진짜 웅덩이 옆에만 보물이 있다 → 먼저 다녀온 사람만 어느 쪽이 진짜인지 안다.
//   - 소금 기둥 숲은 시야가 끊겨, 누가 함정을 밟았는지·누가 보물을 먼저 챙겼는지 다른 사람이 보지 못한다.
//   - 길 안내는 표지판(확실한 안내)이 맡는다. 속임수는 물과 시야에만 둔다.
//
// 성능 (CLAUDE.md 1번):
//   - 땅은 50m 조각, 바위·나무·소금 첨탑은 LODGroup으로 멀면 그리지 않는다.
//   - 소금 첨탑은 모양 9가지 메시를 돌려 쓴다 (같은 메시 + 같은 머티리얼 = 정적 배칭으로 한 번에 그려진다).
//   - 신기루 물은 반투명이라 비싼 편이다: 판 4장뿐이고, 가까이 가면 아예 끈다 (MirageWaterField).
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
    private static Material saltPillar, wetSalt, islandGravel, brineWater, bargeFill, saltRim, pathEdge, boneMaterial, crystalMaterial, reedMaterial;

    public static WideRegionKit.Result Build(Transform parent, TestMapMaterials materials, int seed)
    {
        WideRegionKit.Begin(materials, WideSaltFlatsLayout.Height);
        ThemeMeshKit.ResetCache();
        m = materials;
        CreateThemeMaterials();
        MapSeed mapSeed = new MapSeed(seed);
        Transform root = new GameObject("Region_SaltFlats").transform;
        root.SetParent(parent, false);

        WideRegionKit.BuildGround(root, "SaltFlats", new[] { m.grass, m.path, m.cliffRock, wetSalt, islandGravel, pathEdge },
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
        Transform restCamp = WideRegionKit.BuildRestCamp(places, WideSaltFlatsLayout.RestCamp, 1); // 깃발 1개 (여기저기 많으면 뜻이 흐려진다)
        BuildSaltMoundWindbreak(restCamp);
        BuildMinerCamp(places);
        BuildBarge(places);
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
        BuildLakeShores(nature, mapSeed.Stream("salt/lakeshore"));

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
            WideRegionKit.Ground(MirageShore(0, 250f)),
            WideRegionKit.Ground(MirageShore(1, 150f)),
            WideRegionKit.Ground(MirageShore(3, 20f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[0], 9, 0.5f, -6f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[2], 1, 0.5f, 5f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[4], 2, 0.5f, -5f)),
        });

        WideRegionKit.BuildBounds(root);
        WideRegionKit.AddDistanceCulling(root, Label, "Nature/Trees", "Nature/Rocks", "Nature/SaltPillars", "Nature/Driftwood", "Nature/LakeShore");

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
        // 소금 첨탑·덩이: 땅 질감(다각형 금)을 세로 기둥에 감으면 금이 휘어 붙어 어색했다. 알갱이진 결정 소금 질감(salt-rock)을 따로 쓴다.
        // (머티리얼 이름에 버전을 붙였다: 이미 만들어진 옛 머티리얼은 CreateOrLoad가 그대로 돌려주기 때문)
        saltPillar = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Salt_Rock_v2", "salt-rock", TestMapMaterials.HexColor("#E6DED2"), 0.15f, 0.35f, 1.2f);
        // 웅덩이 물가: 물에 젖어 어두운 소금
        wetSalt = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Salt_WetCrust", "salt-crust", TestMapMaterials.HexColor("#B4AAA0"), 0.4f, 1f, 0.8f);
        // 길 가장자리 띠: 길 색과 바닥 색의 중간 (1m 칸 계단이 눈에 덜 띄게 단계를 하나 더 둔다)
        saltRim = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Salt_LakeRim", "salt-crust", TestMapMaterials.HexColor("#F4F0EA"), 0.1f, 0.5f, 1f);
        pathEdge = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Salt_PathEdge", "salt-crust", TestMapMaterials.HexColor("#E6DED2"), 0.1f, 1f, 1f);
        // 바위섬 발치: 소금이 아닌 자갈 흙 (풀과 덤불은 여기에만 자란다)
        islandGravel = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Salt_IslandGravel", "dry-dirt-rocks", TestMapMaterials.HexColor("#B0A498"), 0.08f, 1.2f, 1f);
        // 배 안 바닥: 소금 모래 대신 갑판 널판 (모래 질감이 비쳐 "바닥이 모래"로 보였다)
        bargeFill = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Salt_BargeDeck", "weathered-wood", TestMapMaterials.HexColor("#B4A494"), 0.1f, 0.6f, 1f);
        boneMaterial = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Salt_Bone", "salt-rock", TestMapMaterials.HexColor("#E4DAC8"), 0.15f, 0.8f, 1f);
        crystalMaterial = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Salt_Crystal", "salt-rock", TestMapMaterials.HexColor("#F4F0E8"), 0.45f, 1.2f, 0.8f);
        reedMaterial = EditorAssetUtility.CreateOrLoadLitMaterial(ThemeFolder, "M_Salt_Reed", TestMapMaterials.HexColor("#A8A27C"), 0.1f, null);
        // 물: 하늘빛이 번져 나오는 은빛 청색. 땅보다 밝아서 멀리서도 "호수"로 읽힌다 (예전 어두운 청회색 원판은 호수로 안 보였다).
        // 진짜 웅덩이와 신기루 호수가 같은 머티리얼을 쓴다 (겉모습으로 구분되면 속이는 재미가 없다).
        Color water = TestMapMaterials.HexColor("#B4CCE0");
        water.a = 0.93f;
        brineWater = WideRegionKit.TransparentWaterMaterial(ThemeFolder, "M_Salt_WaterSilver", water, 0.95f);
        brineWater.SetColor("_EmissionColor", TestMapMaterials.HexColor("#7C93A6"));
        brineWater.EnableKeyword("_EMISSION");
        UnityEditor.EditorUtility.SetDirty(brineWater);
    }

    // 0 = 소금 바닥, 1 = 다져진 길, 2 = 가파른 바위(세모 면 기울기, WideRegionKit.SteepRock), 3 = 젖은 물가, 4 = 바위섬 발치 자갈, 5 = 길 가장자리 띠.
    // 앞의 층이 먼저 이긴다. 값이 0보다 크면 그 재질이고, 잡음(EdgeNoise)으로 경계가 칸 모양 대신 구불구불한 선이 된다.
    private static readonly GroundSurfaceClip.Layer[] SurfaceLayers =
    {
        new GroundSurfaceClip.Layer(1, (x, z) => WideRegionKit.PathField(WideSaltFlatsLayout.DistanceFromPaths(x, z), x, z)),
        // 5 = 길 가장자리 띠: 길 색과 바닥 색의 중간 단계 (길 바로 바깥 0.9m. 길보다 뒤라 길이 먼저 이긴다)
        new GroundSurfaceClip.Layer(5, (x, z) => WideRegionKit.PathField(WideSaltFlatsLayout.DistanceFromPaths(x, z), x, z) + 0.9f),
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

    // 신기루 호수 i번의 물가 안쪽 한 점 (angleDegrees = 호수 타원 각도). 가짜 보물 자리: 호수 안쪽 가장자리.
    private static Vector2 MirageShore(int index, float angleDegrees)
    {
        return WideSaltFlatsLayout.LakeEdgePoint(index, angleDegrees, 0.9f);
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

        // 신기루 호수: 완만한 둔덕 위, 평평하게 고른 소금 위 2.5cm에 같은 물 판 (길쭉한 타원). 다가가면 MirageWaterField가 투명하게 지운다.
        Transform mirage = new GameObject("MirageWater").transform;
        mirage.SetParent(water, false);
        Renderer[] renderers = new Renderer[WideSaltFlatsLayout.MiragePools.Length];
        float[] radii = new float[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            Vector3 pool = WideSaltFlatsLayout.MiragePools[i];
            Vector3 shape = WideSaltFlatsLayout.LakeShapes[i];
            // 물 판 가장자리(울퉁불퉁 최대 +19%)가 평평하게 고른 땅(반지름 + 0.5m) 밖으로 나가 뜨지 않게 긴 반지름을 0.86배
            Mesh ellipse = WideRegionKit.WaterEllipse("SaltWater_Lake_" + i, shape.x * 0.86f, shape.y * 0.86f, shape.z, 400 + i);
            float surface = WideSaltFlatsLayout.FlatHeight(pool.x, pool.y) + WideSaltFlatsLayout.LakeRise(pool.x, pool.y) + 0.025f;
            GameObject plane = NatureDecorator.CreateMeshObject("MirageLake_" + (i + 1), mirage, ellipse, brineWater,
                new Vector3(pool.x, surface, pool.y), Quaternion.identity, Vector3.one);
            MeshRenderer renderer = plane.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderers[i] = renderer;
            radii[i] = Mathf.Sqrt(shape.x * shape.y); // 길쭉한 호수는 긴 쪽·짧은 쪽의 중간으로 "사라지는 거리"를 잰다
            // 물가: 물이 마르며 하얗게 남은 소금 띠 (물보다 조금 큰 같은 모양, 물 판 2.5cm 아래라 물 판이 위를 덮는다)
            Mesh rim = WideRegionKit.WaterEllipse("SaltWater_LakeRim_" + i, shape.x * 0.86f * 1.07f, shape.y * 0.86f * 1.1f, shape.z, 400 + i);
            GameObject rimObject = NatureDecorator.CreateMeshObject("LakeSaltRim_" + (i + 1), mirage, rim, saltRim,
                new Vector3(pool.x, surface - 0.013f, pool.y), Quaternion.identity, Vector3.one);
            rimObject.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        mirage.gameObject.AddComponent<MirageWaterField>().Configure(renderers, radii, 0.93f);
    }

    // ------------------------------------------------------------------ 장소

    // ------------------------------------------------------------------ 호수 둘레 볼거리
    // 호수 둘레가 휑하다는 지적(2026-12-13): 선착장 말뚝, 큰 짐승 뼈, 소금 결정 무리, 진짜 짠물 웅덩이 둘레 갈대.
    // 심리전: 진짜 웅덩이에만 갈대가 있으면 "갈대 = 진짜 물"이 정답표가 된다. 그래서 갈대는 신기루 호수 둘레에도 같은 수로 둔다.
    private static void BuildLakeShores(Transform nature, System.Random random)
    {
        Transform group = new GameObject("LakeShore").transform;
        group.SetParent(nature, false);
        BuildDock(group, 0, 95f, random);
        BuildDock(group, 2, 200f, random);
        BuildSkeleton(group, 1, 190f, 1.2f, 30f, 1.0f);
        BuildSkeleton(group, 3, 160f, 1.3f, -70f, 0.8f);
        for (int lake = 0; lake < WideSaltFlatsLayout.MiragePools.Length; lake++)
        {
            for (int k = 0; k < 3; k++)
            {
                BuildCrystalCluster(group, WideSaltFlatsLayout.LakeEdgePoint(lake, 60f + 120f * k + 25f * lake, 1.12f), random);
            }
            BuildReeds(group, new Vector2(WideSaltFlatsLayout.MiragePools[lake].x, WideSaltFlatsLayout.MiragePools[lake].y),
                Mathf.Sqrt(WideSaltFlatsLayout.LakeShapes[lake].x * WideSaltFlatsLayout.LakeShapes[lake].y) * 0.95f, 7, random);
        }
        for (int i = 0; i < WideSaltFlatsLayout.BrinePools.Length; i++)
        {
            Vector3 pool = WideSaltFlatsLayout.BrinePools[i];
            BuildReeds(group, new Vector2(pool.x, pool.y), pool.z * 1.1f, 7, random);
        }
        NatureDecorator.MarkStatic(group.gameObject);
    }

    // 낡은 선착장: 물가에서 호수 안쪽으로 뻗은 말뚝 두 줄 (키·기울기 제각각, 부러진 것 포함) + 물가에 쓰러진 널빤지.
    private static void BuildDock(Transform group, int lake, float angle, System.Random random)
    {
        Vector2 shore = WideSaltFlatsLayout.LakeEdgePoint(lake, angle, 1f);
        Vector3 pool = WideSaltFlatsLayout.MiragePools[lake];
        Vector2 inward = (new Vector2(pool.x, pool.y) - shore).normalized;
        Vector2 across = new Vector2(-inward.y, inward.x);
        if (WideSaltFlatsLayout.DistanceFromPaths(shore.x, shore.y) < WideRegionKit.PathHalfWidth + 3f)
        {
            Debug.LogWarning(Label + " 선착장 자리가 길과 가까워 건너뜀: 호수 " + lake);
            return;
        }
        Transform dock = new GameObject("OldDock_" + (lake + 1)).transform;
        dock.SetParent(group, false);
        Mesh post = RegionMeshKit.Cylinder(0.1f, 0.075f, 1f, 7); // 높이 1짜리 단위 메시를 늘려 쓴다 (메시 수 절약)
        for (int row = 0; row < 5; row++)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 p = shore + inward * (-0.8f + row * 1.6f) + across * (side * 0.9f) + across * WideRegionKit.Range(random, -0.12f, 0.12f);
                float height = (row == 4 || random.NextDouble() < 0.25) ? WideRegionKit.Range(random, 0.35f, 0.7f) : WideRegionKit.Range(random, 1.0f, 1.5f);
                Vector3 at = WideRegionKit.Ground(p);
                // 땅에 0.3m 박혀 있다 (허공에 뜨지 않게). 키는 박힌 깊이 포함
                GameObject o = NatureDecorator.CreateMeshObject("DockPost", dock, post, boneMaterial, at - Vector3.up * 0.3f,
                    Quaternion.Euler(WideRegionKit.Range(random, -6f, 6f), WideRegionKit.Range(random, 0f, 360f), WideRegionKit.Range(random, -6f, 6f)),
                    new Vector3(1f, height + 0.3f, 1f));
                o.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                NatureDecorator.AddSolidCollider(o);
            }
        }
        // 쓰러진 널빤지 둘: 호수 쪽을 향해 땅에 눕는다 (밑이 땅에 닿게 두께의 절반만큼 올림)
        Mesh plank = RegionMeshKit.Box(new Vector3(0.28f, 0.05f, 2.0f));
        for (int k = 0; k < 2; k++)
        {
            Vector2 p = shore - inward * (1.4f + k * 1.1f) + across * (k == 0 ? 0.5f : -0.7f);
            float yaw = Mathf.Atan2(inward.x, inward.y) * Mathf.Rad2Deg + (k == 0 ? 8f : -14f);
            NatureDecorator.CreateMeshObject("FallenPlank", dock, plank, boneMaterial, WideRegionKit.Ground(p) + Vector3.up * 0.03f,
                Quaternion.Euler(0f, yaw, 0f), Vector3.one).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    // 큰 짐승의 바랜 뼈대: 등뼈 + 갈비뼈 여덟 쌍(돔 모양) + 머리뼈 + 엄니. 모든 뼈는 땅에 닿아 있고 피·살은 없다.
    private static void BuildSkeleton(Transform group, int lake, float angle, float scale, float yaw, float size)
    {
        Vector2 at = WideSaltFlatsLayout.LakeEdgePoint(lake, angle, scale);
        if (WideSaltFlatsLayout.DistanceFromPaths(at.x, at.y) < WideRegionKit.PathHalfWidth + 3f)
        {
            Debug.LogWarning(Label + " 뼈대 자리가 길과 가까워 건너뜀: 호수 " + lake);
            return;
        }
        Transform bones = new GameObject("BigAnimalBones_" + (lake + 1)).transform;
        bones.SetParent(group, false);
        bones.position = WideRegionKit.Ground(at);
        bones.rotation = Quaternion.Euler(0f, yaw, 0f);
        string tag = "SaltBone_" + lake;
        float peak = 0.95f * size;
        // 등뼈: 가운데가 높고 끝은 땅으로 내려앉는다
        const int spineCount = 9;
        Vector3[] spine = new Vector3[spineCount];
        for (int i = 0; i < spineCount; i++)
        {
            float u = (i / (spineCount - 1f) * 2f - 1f) * 1.5f * size;
            spine[i] = new Vector3(0f, 0.12f + (peak - 0.12f) * Mathf.Max(0f, 1f - (u / (1.5f * size)) * (u / (1.5f * size))), u);
        }
        Transform spineObject = NatureDecorator.CreateMeshObject("Spine", bones, ThemeMeshKit.Tube(tag + "_Spine", spine, 0.05f * size, 6), boneMaterial,
            bones.position, bones.rotation, Vector3.one).transform;
        spineObject.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // 갈비뼈: 등뼈에서 시작해 바깥으로 둥글게 내려가 땅에 닿는다
        for (int rib = 0; rib < 8; rib++)
        {
            float u = (rib / 7f * 2f - 1f) * 1.2f * size;
            float top = 0.12f + (peak - 0.12f) * Mathf.Max(0f, 1f - (u / (1.5f * size)) * (u / (1.5f * size)));
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3[] arc = new Vector3[7];
                for (int k = 0; k < arc.Length; k++)
                {
                    float theta = k / (arc.Length - 1f) * 1.35f; // 0 ~ 77도
                    arc[k] = new Vector3(side * Mathf.Sin(theta) * 0.55f * size * (top / peak + 0.3f), 0.04f + (top - 0.04f) * Mathf.Cos(theta), u);
                }
                GameObject o = NatureDecorator.CreateMeshObject("Rib", bones, ThemeMeshKit.Tube(tag + "_Rib_" + rib + "_" + side, arc, 0.035f * size, 5),
                    boneMaterial, bones.position, bones.rotation, Vector3.one);
                o.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        // 머리뼈 (길쭉한 덩어리, 땅에 얹힘) + 엄니 한 쌍
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_C", 1, 1f, 23);
        Vector3 skullAt = bones.position + bones.rotation * new Vector3(0f, 0.2f * size, 1.9f * size);
        NatureDecorator.CreateMeshObject("Skull", bones, lump, boneMaterial, skullAt, bones.rotation, new Vector3(0.28f, 0.2f, 0.42f) * size)
            .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3[] tusk = new Vector3[5];
            for (int k = 0; k < tusk.Length; k++)
            {
                float t = k / 4f;
                tusk[k] = new Vector3(side * (0.18f + 0.25f * Mathf.Sin(t * 1.4f)) * size, 0.08f * size + 0.35f * t * size * (1f - 0.5f * t), (2.15f + 0.6f * t) * size);
            }
            NatureDecorator.CreateMeshObject("Tusk", bones, ThemeMeshKit.Tube(tag + "_Tusk_" + side, tusk, 0.045f * size, 6), boneMaterial,
                bones.position, bones.rotation, Vector3.one).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    // 소금 결정 무리: 여섯 모서리 뾰족 기둥 아홉 개가 제각각 기울어 모여 있다. 키 큰 것만 충돌체.
    private static void BuildCrystalCluster(Transform group, Vector2 at, System.Random random)
    {
        if (WideSaltFlatsLayout.DistanceFromPaths(at.x, at.y) < WideRegionKit.PathHalfWidth + 2.5f || WideSaltFlatsLayout.IsOnIsland(at.x, at.y, 1.5f))
        {
            return;
        }
        Transform cluster = new GameObject("SaltCrystals").transform;
        cluster.SetParent(group, false);
        Mesh crystal = RegionMeshKit.Cylinder(1f, 0.12f, 1f, 6); // 단위 메시 (밑 반지름 1, 높이 1)를 늘려 쓴다
        for (int k = 0; k < 9; k++)
        {
            Vector2 p = at + Random2(random, 0.9f);
            float height = WideRegionKit.Range(random, 0.25f, 1.1f);
            float radius = Mathf.Max(0.07f, height * 0.16f);
            GameObject o = NatureDecorator.CreateMeshObject("Crystal", cluster, crystal, crystalMaterial, WideRegionKit.Ground(p) - Vector3.up * 0.05f,
                Quaternion.Euler(WideRegionKit.Range(random, -22f, 22f), WideRegionKit.Range(random, 0f, 360f), WideRegionKit.Range(random, -22f, 22f)),
                new Vector3(radius, height, radius));
            o.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (height > 0.6f)
            {
                NatureDecorator.AddSolidCollider(o);
            }
        }
    }

    // 갈대 포기: 물가 둘레에 드문드문 (길·섬은 피한다). 같은 메시 세 종류를 돌려 쓴다.
    private static void BuildReeds(Transform group, Vector2 center, float radius, int count, System.Random random)
    {
        Mesh[] tufts = { ThemeMeshKit.ReedTuft(910), ThemeMeshKit.ReedTuft(911), ThemeMeshKit.ReedTuft(912) };
        Transform reeds = new GameObject("Reeds").transform;
        reeds.SetParent(group, false);
        for (int k = 0; k < count; k++)
        {
            float a = (k / (float)count + WideRegionKit.Range(random, -0.04f, 0.04f)) * Mathf.PI * 2f;
            Vector2 p = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * WideRegionKit.Range(random, 1.0f, 1.3f);
            if (WideSaltFlatsLayout.DistanceFromPaths(p.x, p.y) < WideRegionKit.PathHalfWidth + 1.5f || WideSaltFlatsLayout.IsOnIsland(p.x, p.y, 0.5f))
            {
                continue;
            }
            float size = WideRegionKit.Range(random, 0.8f, 1.2f);
            GameObject o = NatureDecorator.CreateMeshObject("ReedTuft", reeds, tufts[k % 3], reedMaterial, WideRegionKit.Ground(p),
                Quaternion.Euler(0f, WideRegionKit.Range(random, 0f, 360f), 0f), new Vector3(size, size, size));
            o.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    // 쉼터 바람막이: 소금 껍질이 부풀어 오른 낮은 둔덕 반원 (무릎~허리 높이). 소금 사막 쉼터임을 알게 한다.
    // 예전 네모 소금 블록 담은 "사각형 덩어리 구조물"이라 없앴다 (2026-12-13 사용자 지적).
    private static void BuildSaltMoundWindbreak(Transform camp)
    {
        Transform wall = new GameObject("SaltMound_Windbreak").transform;
        wall.SetParent(camp, false);
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_C", 1, 1f, 23);
        for (int k = 0; k < 7; k++)
        {
            float angle = Mathf.Lerp(160f, 290f, k / 6f) * Mathf.Deg2Rad;
            Vector2 at = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 5.8f;
            float radius = 1.5f + 0.3f * (k % 2);
            // 낮고 펑퍼짐하게 (높이 0.55m), 땅에 반쯤 묻힌다
            GameObject mound = NatureDecorator.CreateMeshObject("SaltMound", wall, lump, saltPillar,
                WideRegionKit.LocalGround(camp, at) + Vector3.up * 0.08f, Quaternion.Euler(0f, k * 47f, 0f),
                new Vector3(radius, 0.55f, radius * (0.75f + 0.1f * (k % 3))), local: true);
            NatureDecorator.AddSolidCollider(mound);
        }
        NatureDecorator.MarkStatic(wall.gameObject);
    }

    // 버려진 소금 광부 야영지: 꺼진 모닥불, 캐다 만 소금 덩이(천을 덮음), 썰매, 상자.
    // 왜 버려졌나 보이게: 불 꺼진 재, 캐다 만 덩이, 넘어진 상자. (깃발은 없다: 깃발은 시작·쉼터·출구에만)
    private static void BuildMinerCamp(Transform places)
    {
        Transform camp = WideRegionKit.CreatePlace(places, "SaltMinerCamp", WideSaltFlatsLayout.MinerCamp + new Vector2(1.5f, 0f));
        WideRegionKit.BuildFirePit(camp, 1f, false);
        WideRegionKit.BuildSeatLogs(camp, 2, 2.2f, 40);
        Mesh block = RegionMeshKit.Box(new Vector3(0.7f, 0.32f, 0.42f));

        // 소금 덩이 둘: 캐다 만 소금 껍질 더미. 하나에는 바람에 날리지 않게 천을 덮었다 (사각 블록 더미는 없앴다).
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_C", 1, 1f, 23);
        for (int stack = 0; stack < 2; stack++)
        {
            Vector2 at = stack == 0 ? new Vector2(4.2f, 2.6f) : new Vector2(-3.8f, 3.4f);
            float radius = stack == 0 ? 1.1f : 0.85f;
            float height = stack == 0 ? 0.75f : 0.5f;
            Vector3 ground = WideRegionKit.LocalGround(camp, at);
            GameObject mound = NatureDecorator.CreateMeshObject("SaltMound_" + (stack + 1), camp, lump, saltPillar, ground + Vector3.up * (height * 0.2f),
                Quaternion.Euler(0f, stack * 35f + 10f, 0f), new Vector3(radius, height, radius * 0.85f), local: true);
            NatureDecorator.AddSolidCollider(mound);
            if (stack == 0)
            {
                CampPropBuilder.BuildClothSheet(camp, "Tarp", ground + Vector3.up * (height * 1.05f), Quaternion.Euler(0f, 10f, 0f), 1.9f, 1.5f, 0.12f, m.tentCanvas, 151);
            }
        }
        BuildSledge(camp, new Vector2(1.2f, -3.6f), 25f);
        CampPropBuilder.BuildCrate(camp, camp.position + WideRegionKit.LocalGround(camp, new Vector2(-2.6f, -2.2f)), 0.6f, 50f, m);
        CampPropBuilder.BuildCrate(camp, camp.position + WideRegionKit.LocalGround(camp, new Vector2(2.9f, 4.6f)), 0.45f, -30f, m);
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

    // 소금 첨탑: 북서쪽 숲에 빽빽하게 (시야를 끊는 미로), 나머지 바닥에는 낮은 소금 덩이 무리가 드문드문.
    // 첨탑 사이 간격은 2m 이상 (사람이 지나갈 틈), 길·보물 자리·물은 비운다.
    // 2026-12-13: 가로 띠가 반복되는 원통 기둥 → 바람에 깎인 첨탑(세로 홈, 기울기, 부러진 꼭대기). 키 1.4~6.4m를 고르게 섞는다.
    private static void BuildSaltPillars(Transform nature, List<NatureDecorator.ClearSpot> clear, System.Random random)
    {
        Transform group = new GameObject("SaltPillars").transform;
        group.SetParent(nature, false);
        Mesh[] spires = new Mesh[9];
        for (int i = 0; i < spires.Length; i++)
        {
            spires[i] = ThemeMeshKit.SaltSpire(500 + i, i >= 6); // 뒤 셋은 머리가 굵은 모양
        }
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_C", 1, 1f, 23);
        float[] heightChoices = { 1.4f, 2.2f, 3f, 4.2f, 5.6f };
        List<Vector3> placed = new List<Vector3>(); // (x, z, 발치 반지름)
        int field = 0, scattered = 0;
        for (int attempt = 0; attempt < 1200 && field < 75; attempt++)
        {
            Vector2 offset = Random2(random, WideSaltFlatsLayout.PillarFieldRadius);
            Vector2 p = WideSaltFlatsLayout.PillarFieldCenter + offset;
            // 숲 가장자리로 갈수록 낮고 듬성듬성
            float edge = offset.magnitude / WideSaltFlatsLayout.PillarFieldRadius;
            if (random.NextDouble() < edge * 0.55f)
            {
                continue;
            }
            float height = heightChoices[random.Next(heightChoices.Length)] * (1f - 0.5f * edge) + (float)random.NextDouble() * 0.8f;
            float radius = 0.38f + height * 0.13f * WideRegionKit.Range(random, 0.8f, 1.3f); // 밑동 반지름 배율 (실제 발치는 약 1.8배)
            if (TryPlaceSpire(group, spires[random.Next(spires.Length)], clear, placed, random, p, radius, height))
            {
                field++;
            }
        }
        // 바닥의 낮은 소금 덩이: 높이가 지름의 절반도 안 되는 둔덕을 무리로 (가늘고 낮은 기둥은 그루터기·말뚝처럼 보인다)
        for (int cluster = 0; cluster < 60 && scattered < 70; cluster++)
        {
            Vector2 center = new Vector2(WideRegionKit.Range(random, -118f, 118f), WideRegionKit.Range(random, -118f, 118f));
            int count = 3 + random.Next(4);
            for (int k = 0; k < count; k++)
            {
                Vector2 p = center + Random2(random, 5f);
                float radius = WideRegionKit.Range(random, 0.45f, 1.3f);
                float height = radius * WideRegionKit.Range(random, 0.25f, 0.45f);
                if (TryPlaceMound(group, lump, clear, placed, random, p, radius, height))
                {
                    scattered++;
                }
            }
        }
        NatureDecorator.MarkStatic(group.gameObject);
        Debug.Log(Label + " 소금 첨탑 숲 " + field + "개, 낮은 소금 덩이 " + scattered + "개");
    }

    // 첨탑·덩이를 놓아도 되는 자리인지 (길·보물 자리·물·바위섬·가장자리·비탈·다른 것과의 간격). footprint = 발치 반지름.
    private static bool CanPlaceSalt(List<NatureDecorator.ClearSpot> clear, List<Vector3> placed, Vector2 p, float footprint, float gap)
    {
        if (WideSaltFlatsLayout.DistanceFromPaths(p.x, p.y) < WideRegionKit.PathHalfWidth + footprint + 1.2f
            || NearClearSpot(clear, p, footprint + 0.5f)
            || WideSaltFlatsLayout.NearestPoolDistance(p.x, p.y) < footprint + 1.5f
            || WideSaltFlatsLayout.IsOnIsland(p.x, p.y, footprint)
            || Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) > WideSaltFlatsLayout.BorderStart - 3f
            || WideRegionKit.Slope(p) > 0.25f)
        {
            return false;
        }
        for (int i = 0; i < placed.Count; i++)
        {
            if (new Vector2(placed[i].x - p.x, placed[i].y - p.y).magnitude < placed[i].z + footprint + gap)
            {
                return false;
            }
        }
        return true;
    }

    private static bool TryPlaceSpire(Transform group, Mesh shape, List<NatureDecorator.ClearSpot> clear, List<Vector3> placed,
        System.Random random, Vector2 p, float radius, float height)
    {
        float footprint = radius * 1.5f;
        if (!CanPlaceSalt(clear, placed, p, footprint, 2f)) // 첨탑 사이 2m 틈 (대원 몸 폭 1m + 여유): 숲 속을 실제로 걸어 다닐 수 있게
        {
            return false;
        }
        placed.Add(new Vector3(p.x, p.y, footprint));
        // 밑동은 0.3m 묻는다 (비탈이 거의 없어 이 정도로 뜨지 않는다)
        Vector3 foot = WideRegionKit.Ground(p) - Vector3.up * 0.3f;
        GameObject spire = NatureDecorator.CreateMeshObject("SaltSpire", group, shape, saltPillar,
            foot, Quaternion.Euler(0f, WideRegionKit.Range(random, 0f, 360f), 0f), new Vector3(radius, height + 0.3f, radius));
        NatureDecorator.AddSolidCollider(spire);
        return true;
    }

    private static bool TryPlaceMound(Transform group, Mesh lump, List<NatureDecorator.ClearSpot> clear, List<Vector3> placed,
        System.Random random, Vector2 p, float radius, float height)
    {
        if (!CanPlaceSalt(clear, placed, p, radius, 1.2f))
        {
            return false;
        }
        placed.Add(new Vector3(p.x, p.y, radius));
        GameObject mound = NatureDecorator.CreateMeshObject("SaltMound", group, lump, saltPillar,
            WideRegionKit.Ground(p) + Vector3.up * (height * 0.15f), Quaternion.Euler(0f, WideRegionKit.Range(random, 0f, 360f), 0f),
            new Vector3(radius, height, radius * WideRegionKit.Range(random, 0.7f, 1.1f)));
        mound.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 낮은 덩이는 그림자를 끈다
        if (height > 0.3f) // 무릎(0.25m) 넘는 것만 막는다
        {
            NatureDecorator.AddSolidCollider(mound);
        }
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
