// =============================================================================
// WideSporeBogRegionBuilder.cs  (에디터 전용)
// 역할: "H 포자 버섯 늪" 지역(약 15분, 300m x 300m)을 만든다. 설계도는 WideSporeBogLayout.cs.
//       이끼 땅(50m 조각 36개), 물(물 높이 0의 판), 물풀 덮인 이끼 늪, 판자 길 셋, 호수 위 수상 오두막,
//       가라앉은 배, 거대 버섯, 버섯 숲, 고사목·갈대, 시작 캠프·쉼터·출구 굴, 보물 18개, 함정 13개, 환각 후보 자리를 놓는다.
// 붙이는 곳: 어디에도 붙이지 않는다. WideThemeSceneBuilder가 부른다.
//
// 심리전 장치 (CLAUDE.md 0번, "누가 무엇을 모르게 되나"):
//   - 짙은 안개: 30~40m 밖 대원의 행동(함정 밟기, 보물 줍기)은 실루엣만 보인다.
//   - 이끼 늪: 물풀에 덮인 물이 멀리서는 이끼 땅과 같아 보인다. 늪 건너편에 보물을 둬서 "질러갈까, 돌아갈까"를 고르게 한다.
//     먼저 빠져 본 사람만 어디가 늪인지 안다.
//   - 포자 버섯 함정과 그냥 버섯 무리(가짜)가 섞여 있다 (ExtraTrapShapes.BuildDecoyPuffballs).
//   - 판자 길 입구의 가시 발판: 좁은 길이라 피할 수 없고, 뒤사람은 앞사람이 무엇을 밟았는지 안개 때문에 잘 못 본다.
//
// 성능 (CLAUDE.md 1번):
//   - 물은 땅이 물 높이 아래인 5m 칸에만 깐 불투명 판(반투명보다 싸다, 겹쳐 그리기 없음). 50m 조각으로 나눠 화면 밖은 안 그린다.
//   - 버섯·고사목·갈대는 모양 몇 가지 메시를 돌려 쓰고 LODGroup으로 멀면 끈다. 갈대·작은 버섯은 그림자를 끈다.
//   - 빛나는 작은 버섯은 발광 머티리얼만 (점 조명 없음).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class WideSporeBogRegionBuilder
{
    public const int DefaultSeed = 20261214;
    private const string Label = "[포자 버섯 늪]";
    private const string ThemeFolder = "Assets/_Project/Art/Materials/Map/SporeBog/Theme";

    private static TestMapMaterials m;
    private static Material bogWater, duckweed, mudBank, groveFloor, capLeather, capPale, capOchre, stalkFibre, glowCap, reedStalk, reedHead, thatch;

    // 오두막 바닥 높이 (판자 길 끝보다 5cm 높다)
    private const float HutFloorTop = WideSporeBogLayout.DeckHeight + 0.05f;

    public static WideRegionKit.Result Build(Transform parent, TestMapMaterials materials, int seed)
    {
        WideRegionKit.Begin(materials, WideSporeBogLayout.Height);
        ThemeMeshKit.ResetCache();
        m = materials;
        CreateThemeMaterials();
        MapSeed mapSeed = new MapSeed(seed);
        Transform root = new GameObject("Region_SporeBog").transform;
        root.SetParent(parent, false);

        WideRegionKit.BuildGround(root, "SporeBog", new[] { m.grass, m.path, m.cliffRock, mudBank, groveFloor }, SurfaceKind);
        Physics.SyncTransforms();

        // ---- 판자 길과 오두막을 먼저 만든다: 그 위에 놓을 보물 자리를 알아야 해서 ----
        Transform places = new GameObject("Places").transform;
        places.SetParent(root, false);
        BuildBoardwalks(places);
        Transform hut = BuildStiltHut(places);
        Transform boat = BuildSunkenBoat(places);
        Physics.SyncTransforms();

        // ---- 자리 정하기 ----
        Vector2[] lootSpots = LootSpots();
        // 물 위·물속에 놓인 보물을 가까운 마른 땅으로 옮긴다 (2026-12-13 테스트 지적: "물 위의 아이템은 이상하게 보여")
        for (int i = 0; i < lootSpots.Length; i++)
        {
            lootSpots[i] = NearestDrySpot(lootSpots[i]);
        }
        Vector3[] extraLoot =
        {
            hut.TransformPoint(new Vector3(-1.1f, HutFloorTop - hut.position.y + 0.02f, 1.2f)),   // 오두막 안 (안쪽 왼편 선반 밑)
            hut.TransformPoint(new Vector3(1.2f, HutFloorTop - hut.position.y + 0.02f, 0.9f)),    // 오두막 안 (오른편 침상 옆)
            boat.TransformPoint(new Vector3(0f, BoatThwartTop + 0.02f, BoatThwartZ)),               // 가라앉은 배 가로대 위 (물을 헤치고 가야 한다)
        };
        Vector2[] chestSpots =
        {
            WideSporeBogLayout.RestCamp + new Vector2(4f, -4.5f),                 // 0 작은 궤짝: 쉼터
            WideSporeBogLayout.GroveEnd + new Vector2(-3f, 3.5f),                 // 1 큰 보물상자: 버섯 숲 끝 (아래 함정 참고)
            WideSporeBogLayout.GreatMushroom + new Vector2(9f, -9f),              // 2 보통 상자: 거대 버섯 뿌리 사이
            WideSporeBogLayout.BoatEnd + new Vector2(-7f, 2.5f),                  // 3 보통 상자: 가라앉은 배 가는 길 끝 마른 땅
        };
        Vector2[] relicSpots = { WideSporeBogLayout.GreatMushroom + new Vector2(-3f, 11f) }; // 거대 버섯 북쪽 뿌리 그늘

        List<NatureDecorator.ClearSpot> clear = new List<NatureDecorator.ClearSpot>
        {
            new NatureDecorator.ClearSpot(WideSporeBogLayout.StartCamp, WideSporeBogLayout.CampClearRadius + 2f),
            new NatureDecorator.ClearSpot(WideSporeBogLayout.RestCamp, WideSporeBogLayout.CampClearRadius),
            new NatureDecorator.ClearSpot(WideSporeBogLayout.ExitMouth, 10f),
            new NatureDecorator.ClearSpot(WideSporeBogLayout.GroveEnd, 6f),
            new NatureDecorator.ClearSpot(WideSporeBogLayout.BoatEnd, 6f),
            new NatureDecorator.ClearSpot(new Vector2(hut.position.x, hut.position.z), 7f),
            new NatureDecorator.ClearSpot(WideSporeBogLayout.GreatMushroom, 6f),
            new NatureDecorator.ClearSpot(WideSporeBogLayout.BoatSpot, 8f),
        };
        AddClearSpots(clear, lootSpots, 2.2f);
        AddClearSpots(clear, chestSpots, 2.6f);
        AddClearSpots(clear, relicSpots, 2.2f);

        // ---- 장소 ----
        WideRegionKit.BuildStartCamp(places, WideSporeBogLayout.StartCamp + new Vector2(-4.5f, -1.5f));
        WideRegionKit.BuildRestCamp(places, WideSporeBogLayout.RestCamp);
        BuildGreatMushroom(places);
        WideRegionKit.BuildExit(places, WideSporeBogLayout.ExitMouth, WideSporeBogLayout.ExitFloorHeight(), m.cliffRock,
            WideSporeBogLayout.ExitTunnelDepth, 241);
        WideRegionKit.BuildSignposts(places, WideSporeBogLayout.MainPath, WideSporeBogLayout.AllPaths, new[] { 3, 7, 8, 10 });

        // ---- 물: 물 판 + 이끼 늪 + 느려지는 구역 ----
        BuildWater(root);

        // ---- 자연물 ----
        Transform nature = new GameObject("Nature").transform;
        nature.SetParent(root, false);
        // 버섯을 먼저 놓고 그 자리를 비워 둔 뒤 나무·바위를 놓는다 (갓과 나뭇잎이 서로 뚫고 들어가지 않게)
        List<Vector3> mushrooms = BuildMushrooms(nature, clear, mapSeed.Stream("bog/mushrooms"));
        for (int i = 0; i < mushrooms.Count; i++)
        {
            clear.Add(new NatureDecorator.ClearSpot(new Vector2(mushrooms[i].x, mushrooms[i].y), mushrooms[i].z + 0.8f));
        }
        BuildBogNature(nature, clear, mapSeed);
        BuildSnags(nature, clear, mapSeed.Stream("bog/snags"));
        BuildReeds(nature, clear, mapSeed.Stream("bog/reeds"));

        // ---- 보물·함정·환각 자리 ----
        RegionBuildResult region = new RegionBuildResult
        {
            style = RegionStyle.SporeBog,
            root = root,
            entrance = WideRegionKit.Ground(WideSporeBogLayout.StartCamp + new Vector2(0f, 3f)),
            exit = WideRegionKit.Ground(WideSporeBogLayout.ExitMouth),
            groundHeight = WideSporeBogLayout.Height,
            look = RegionLightingSetup.CreateLook(RegionStyle.SporeBog, materials),
        };
        Vector3[] treasurePositions = new Vector3[lootSpots.Length + extraLoot.Length];
        for (int i = 0; i < lootSpots.Length; i++)
        {
            treasurePositions[i] = WideRegionKit.Ground(lootSpots[i]);
        }
        for (int i = 0; i < extraLoot.Length; i++)
        {
            treasurePositions[lootSpots.Length + i] = extraLoot[i];
        }
        // 늪에는 탐험가가 잃어버린 짐(주머니·동전)과 버섯 사이 원석이 많다
        // 땅에 놓이는 보물은 여행 중 떨어뜨렸을 법한 것(동전, 주머니, 원석)만 둔다. 우상 조각은 유적 신전에서만 (2026-12-13 테스트 지적).
        LootKind[] kindCycle = { LootKind.ExplorerPouch, LootKind.RoughGem, LootKind.OldCoins, LootKind.ExplorerPouch, LootKind.RoughGem };
        region.treasureKinds = new LootKind[treasurePositions.Length];
        for (int i = 0; i < region.treasureKinds.Length; i++)
        {
            region.treasureKinds[i] = kindCycle[i % kindCycle.Length];
        }
        // 가라앉은 배 가로대 위(맨 끝 보물)는 폭 26cm 가로대에 앉을 크기만 둔다: 흩어진 소지품(주머니·동전)은 둘레 1m에
        // 물건이 퍼져서 물 위 허공에 떠 보였다. 원석은 한 다발이라 가로대에 얹힌다 (2026-12-13 "배 안 아이템이 애매하고 떠 있는 것도 있어").
        region.treasureKinds[region.treasureKinds.Length - 1] = LootKind.RoughGem;
        region.treasures = RegionContentBuilder.BuildTreasures(root, materials, treasurePositions, region.treasureKinds);

        region.traps = BuildTraps(root, lootSpots, chestSpots);
        Vector2[][] p = WideSporeBogLayout.AllPaths;
        region.fakeTrapSpots = RegionContentBuilder.CreateSpots(root, "FakeTrapSpot", new[]
        {
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[0], 1, 0.5f, 0f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[0], 5, 0.5f, 0f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[1], 1, 0.5f, 0f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[2], 1, 0.5f, 0f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[3], 3, 0.5f, 0f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[4], 1, 0.5f, 0f)),
        });
        // 가짜 보물은 이끼 늪 건너편에도 둔다: 환각 중인 사람에게는 늪을 건너 줍고 싶은 보물이 하나 더 보인다
        region.fakeTreasureSpots = RegionContentBuilder.CreateSpots(root, "FakeTreasureSpot", new[]
        {
            WideRegionKit.Ground(MireFarSide(2, 1.6f)),
            WideRegionKit.Ground(MireFarSide(5, 1.6f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[0], 8, 0.5f, -6f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[0], 11, 0.5f, 6f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[3], 1, 0.5f, -6f)),
            WideRegionKit.Ground(WideRegionKit.BesidePath(p[4], 2, 0.5f, 5f)),
        });

        WideRegionKit.BuildBounds(root);
        WideRegionKit.AddDistanceCulling(root, Label, "Nature/Trees", "Nature/Rocks", "Nature/Mushrooms", "Nature/Snags", "Nature/Reeds");

        float[] chestYaws = new float[chestSpots.Length];
        for (int i = 0; i < chestSpots.Length; i++)
        {
            chestYaws[i] = WideRegionKit.YawTowardPath(WideSporeBogLayout.AllPaths, chestSpots[i]);
        }
        return new WideRegionKit.Result
        {
            region = region,
            chestPositions = chestSpots,
            chestYaws = chestYaws,
            relicPositions = relicSpots,
            relicDeliveryCenter = WideRegionKit.Ground(WideSporeBogLayout.RestCamp),
            campRadius = WideSporeBogLayout.CampClearRadius,
            routes = Routes(),
            mainPath = WideSporeBogLayout.MainPath,
            label = Label,
        };
    }

    // ------------------------------------------------------------------ 머티리얼

    private static void CreateThemeMaterials()
    {
        // 물: 어두운 갈녹색 불투명 (늪 물은 탁해서 바닥이 안 보인다 = 반투명이 필요 없다, 더 싸다). 매끈해서 하늘·안개가 비친다.
        bogWater = EditorAssetUtility.CreateOrLoadLitMaterial(ThemeFolder, "M_Bog_Water", TestMapMaterials.HexColor("#2C3630"), 0.9f, null);
        // 물풀(개구리밥)이 덮은 늪: 이끼 땅과 같은 질감·비슷한 색. 조금 더 푸르고 윤기가 있다 (가까이 봐야 아는 단서)
        duckweed = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Bog_Duckweed", "moss", TestMapMaterials.HexColor("#A2B08C"), 0.45f, 0.6f, 0.6f);
        // 물가 진흙 (물에 잠기는 낮은 땅)
        // 물가 진흙: 젖은 흙빛. 예전(#8E8478, 밝은 자갈 같은 회색)은 이끼 땅과 대비가 커서 경계가 도드라졌다 → 더 어둡고 이끼색에 가깝게 (새 이름: 옛 재질이 남아 있어도 바뀌게)
        mudBank = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Bog_MudBankWet", "wet-soil", TestMapMaterials.HexColor("#6C675A"), 0.45f, 1f, 1f);
        // 버섯 숲 바닥: 썩은 잎과 포자 가루
        groveFloor = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Bog_GroveFloor", "forest-ground", TestMapMaterials.HexColor("#A49A88"), 0.08f, 1f, 1f);
        // 버섯 갓: 가죽 같은 결 (짙은 녹슨 갈색 / 바랜 회보라) — 파스텔이 아니라 흙빛
        capLeather = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Bog_CapRust", "leather", TestMapMaterials.HexColor("#8A6656"), 0.25f, 0.5f, 0.8f);
        capPale = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Bog_CapPale", "leather", TestMapMaterials.HexColor("#9A8E96"), 0.2f, 0.5f, 0.8f);
        // 세 번째 갓 색: 바랜 황토. 회녹색 안개 속에서 버섯 숲이 한 덩어리 회색으로 뭉개지지 않게 색을 섞는다 (채도는 낮게)
        capOchre = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Bog_CapOchre", "leather", TestMapMaterials.HexColor("#A08A5E"), 0.2f, 0.5f, 0.8f);
        // 버섯 대: 세로 섬유 결 (나무껍질 질감을 옅게)
        stalkFibre = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Bog_Stalk", "pine-bark", TestMapMaterials.HexColor("#CEC6B4"), 0.1f, 0.35f, 0.5f);
        // 작은 빛나는 버섯: 아주 은은하게 (눈 피로 규칙, 깜빡임 없음)
        glowCap = RegionMeshKit.GlowMaterial("M_Bog_GlowCap", "#9CC2AA", 0.55f);
        reedStalk = EditorAssetUtility.CreateOrLoadLitMaterial(ThemeFolder, "M_Bog_Reed", TestMapMaterials.HexColor("#7C7A52"), 0.1f, null);
        reedHead = EditorAssetUtility.CreateOrLoadLitMaterial(ThemeFolder, "M_Bog_ReedHead", TestMapMaterials.HexColor("#5A4232"), 0.05f, null);
        // 오두막 지붕: 마른 갈대 이엉
        thatch = EditorAssetUtility.CreateOrLoadPhotoMaterial(ThemeFolder, "M_Bog_Thatch", "dry-grass", TestMapMaterials.HexColor("#8C8262"), 0.05f, 0.7f, 1f);
    }

    // 0 = 이끼, 1 = 길, 2 = 가파른 바위, 3 = 물가 진흙(물 높이 근처·아래), 4 = 버섯 숲 바닥
    private static int SurfaceKind(float x, float z, Vector3 normal)
    {
        if (normal.y < 0.72f)
        {
            return 2;
        }
        if (WideSporeBogLayout.DistanceFromPaths(x, z) < WideRegionKit.PathPaintHalfWidth(x, z))
        {
            return 1;
        }
        // 물가 진흙 띠의 경계에 잡음을 섞는다: 땅 점이 1m 격자라 경계가 곧은 대각선으로 잘려 "물과 풀 사이가 칼로 벤 듯" 보였다
        // (2026-12-13 테스트 지적: 물과 풀이 이어지는 부분의 마감). 경계 높이를 ±8cm 흔들어 얼룩덜룩 섞이게 한다.
        float shoreJitter = (Mathf.PerlinNoise(x * 0.7f + 11f, z * 0.7f + 4f) - 0.5f) * 0.16f;
        if (WideSporeBogLayout.Height(x, z) < WideSporeBogLayout.WaterLevel + 0.12f + shoreJitter)
        {
            return 3;
        }
        return new Vector2(x - WideSporeBogLayout.GroveCenter.x, z - WideSporeBogLayout.GroveCenter.y).magnitude < WideSporeBogLayout.GroveRadius ? 4 : 0;
    }

    // ------------------------------------------------------------------ 자리

    // 보물 18곳 (+ 오두막 안 2곳은 따로): 마른 땅만. 늪 건너편 미끼 둘, 막다른 길 끝마다 둘~셋.
    private static Vector2[] LootSpots()
    {
        Vector2[] main = WideSporeBogLayout.MainPath;
        return new[]
        {
            WideRegionKit.BesidePath(main, 1, 0.5f, 6f),
            WideRegionKit.BesidePath(main, 3, 0.6f, -7f),
            WideRegionKit.BesidePath(main, 4, 0.5f, 6f),
            WideRegionKit.BesidePath(main, 9, 0.6f, -7f),
            WideRegionKit.BesidePath(main, 11, 0.5f, 6f),
            WideRegionKit.BesidePath(WideSporeBogLayout.HutBranch, 1, 0.5f, -6f),
            WideRegionKit.BesidePath(WideSporeBogLayout.BoatBranch, 1, 0.7f, 6f),
            WideRegionKit.BesidePath(WideSporeBogLayout.MushroomLoop, 4, 0.5f, 6f),
            WideRegionKit.BesidePath(WideSporeBogLayout.MushroomLoop, 1, 0.5f, 6f),
            WideRegionKit.BesidePath(WideSporeBogLayout.MushroomLoop, 3, 0.5f, -6f),
            WideSporeBogLayout.GroveEnd + new Vector2(3f, -3.5f),
            WideSporeBogLayout.GroveEnd + new Vector2(-4.5f, -2f),
            WideRegionKit.BesidePath(WideSporeBogLayout.GroveBranch, 1, 0.5f, -5f),
            WideSporeBogLayout.GreatMushroom + new Vector2(-7f, -8f),              // 거대 버섯 뿌리 사이
            MireFarSide(0, 1.6f),                                                  // 이끼 늪 건너편 미끼 (질러가면 빠진다)
            MireFarSide(4, 1.6f),
            WideSporeBogLayout.RestCamp + new Vector2(-5f, 3f),
            new Vector2(62f, -4f),                                                 // 바위 둔덕 발치 (길에서 떨어진 숨은 자리)
        };
    }

    // 물에 잠긴 자리(물 높이 + 25cm 아래)면 가장 가까운 마른 땅(25cm 넘게 높고 이끼 늪 밖)을 찾아 돌려준다.
    // 1m 간격으로 반지름 1~14m, 둘레 16방향을 훑는다. 마른 땅이면 그 자리를 그대로 돌려준다.
    private static Vector2 NearestDrySpot(Vector2 spot)
    {
        if (IsDry(spot))
        {
            return spot;
        }
        for (int radius = 1; radius <= 14; radius++)
        {
            for (int k = 0; k < 16; k++)
            {
                float angle = k / 16f * Mathf.PI * 2f;
                Vector2 candidate = spot + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                if (IsDry(candidate))
                {
                    return candidate;
                }
            }
        }
        Debug.LogWarning(Label + " 마른 땅을 못 찾은 보물 자리: " + spot);
        return spot;
    }

    // 마른 땅: 주변 1m 안 네 점까지 모두 물 높이 + 25cm 위이고 이끼 늪(물풀 판)이 아니다 (발밑이 물이면 물건이 물 위에 뜬다)
    private static bool IsDry(Vector2 p)
    {
        const float margin = 0.25f;
        if (WideSporeBogLayout.NearestMireDistance(p.x, p.y) < 1.0f)
        {
            return false;
        }
        Vector2[] around = { Vector2.zero, new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f) };
        for (int i = 0; i < around.Length; i++)
        {
            if (WideSporeBogLayout.Height(p.x + around[i].x, p.y + around[i].y) < WideSporeBogLayout.WaterLevel + margin)
            {
                return false;
            }
        }
        return true;
    }

    // 이끼 늪 i번의 "길 반대편" 물가: 길에서 보면 늪 너머에 있다. extra = 늪 가장자리 바깥으로 더 간 거리.
    private static Vector2 MireFarSide(int index, float extra)
    {
        Vector3 mire = WideSporeBogLayout.Mires[index];
        Vector2 center = new Vector2(mire.x, mire.y);
        WideSporeBogLayout.DistanceFromPaths(center.x, center.y, out Vector2 nearest);
        Vector2 away = (center - nearest).normalized;
        return center + away * (mire.z + extra);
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

    // 함정 13개 (CLAUDE.md 11번: 사람이 실제로 밟을 자리에만):
    //   포자 버섯 5 (보물 앞, 좁은 길목) + 그냥 버섯 무리 10 (같은 모양, 안 터진다)
    //   이빨 덫 4 (늪 건너편 미끼 보물 앞 = 돌아서 간 사람도 안심 못 한다, 상자 앞)
    //   가시 발판 4 (판자 길 입구: 좁아서 피할 수 없는 곳)
    private static Trap[] BuildTraps(Transform root, Vector2[] lootSpots, Vector2[] chestSpots)
    {
        Transform traps = new GameObject("Traps").transform;
        traps.SetParent(root, false);
        Transform supports = new GameObject("TrapSupports").transform;
        supports.SetParent(root, false);
        Vector2[][] paths = WideSporeBogLayout.AllPaths;

        List<TrapKind> kinds = new List<TrapKind>();
        List<Vector2> spots = new List<Vector2>();
        List<float> yaws = new List<float>();
        void Add(TrapKind kind, Vector2 spot, float yaw)
        {
            kinds.Add(kind);
            spots.Add(spot);
            yaws.Add(yaw);
        }

        int[] sporeLoot = { 0, 8, 12, 13, 5 };
        for (int i = 0; i < sporeLoot.Length; i++)
        {
            Add(TrapKind.SporePuff, WideRegionKit.InFrontToward(paths, lootSpots[sporeLoot[i]], 1.6f), i * 53f);
        }
        Add(TrapKind.JawTrap, WideRegionKit.InFrontToward(paths, lootSpots[14], 1.4f), 10f);
        Add(TrapKind.JawTrap, WideRegionKit.InFrontToward(paths, lootSpots[15], 1.4f), 70f);
        Add(TrapKind.JawTrap, WideRegionKit.InFrontToward(paths, chestSpots[1], 2.2f), 0f);
        Add(TrapKind.JawTrap, WideRegionKit.InFrontToward(paths, chestSpots[3], 2f), 40f);
        // 판자 길 입구 (둑길 위, 판자 끝에서 1.2m 앞): 길을 따라 놓는다
        for (int i = 0; i < 3; i++)
        {
            WideSporeBogLayout.DeckEnds(i, out Vector2 from, out Vector2 to);
            Vector2 along = (to - from).normalized;
            float yaw = Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg;
            if (i != 1)
            {
                Add(TrapKind.SpikePlate, from - along * 1.2f, yaw);
            }
            if (i != 1)
            {
                Add(TrapKind.SpikePlate, to + along * 1.2f, yaw);
            }
        }

        Trap[] result = new Trap[spots.Count];
        for (int i = 0; i < spots.Count; i++)
        {
            result[i] = TrapPlacer.Place(kinds[i], "Trap_" + (i + 1) + "_" + kinds[i], traps, supports, m,
                WideRegionKit.Ground(spots[i]), yaws[i], pathDistance: (x, z) => WideRegionKit.DistanceFromPaths(paths, x, z, out _));
        }

        // 그냥 버섯 무리 10곳: 포자 함정 근처 셋, 길가 일곱 (버섯 = 함정으로 외울 수 없게)
        Transform decoys = new GameObject("PuffballDecoys").transform;
        decoys.SetParent(root, false);
        Vector2[] decoySpots =
        {
            WideRegionKit.InFrontToward(paths, lootSpots[0], 1.6f) + new Vector2(2.2f, 1.4f),
            WideRegionKit.InFrontToward(paths, lootSpots[8], 1.6f) + new Vector2(-2f, 1.6f),
            WideRegionKit.InFrontToward(paths, lootSpots[12], 1.6f) + new Vector2(1.8f, -2f),
            WideRegionKit.BesidePath(paths[0], 2, 0.4f, 2.6f),
            WideRegionKit.BesidePath(paths[0], 6, 0.5f, -2.6f),
            WideRegionKit.BesidePath(paths[0], 10, 0.6f, 2.6f),
            WideRegionKit.BesidePath(paths[1], 2, 0.5f, 2.6f),
            WideRegionKit.BesidePath(paths[2], 2, 0.5f, -2.6f),
            WideRegionKit.BesidePath(paths[3], 2, 0.5f, 2.6f),
            WideRegionKit.BesidePath(paths[4], 2, 0.4f, -2.6f),
        };
        for (int i = 0; i < decoySpots.Length; i++)
        {
            if (WideSporeBogLayout.IsWet(decoySpots[i].x, decoySpots[i].y, 0.08f))
            {
                continue; // 물속에는 버섯이 자라지 않는다
            }
            ExtraTrapShapes.BuildDecoyPuffballs(decoys, m, WideRegionKit.Ground(decoySpots[i]), i * 71f);
        }
        return result;
    }

    // 보호 구역 검사용 길 목록 (ProtectedZoneCheck): 본길은 출구 굴 안쪽까지. 판자 길 구간도 길 그대로 걸어 본다.
    private static List<ProtectedZoneCheck.Route> Routes()
    {
        List<Vector2> main = new List<Vector2>(WideSporeBogLayout.MainPath);
        main.Add(WideSporeBogLayout.ExitMouth + Vector2.up * (WideSporeBogLayout.ExitTunnelDepth - 1.5f));
        float width = WideRegionKit.PathHalfWidth + 0.2f;
        return new List<ProtectedZoneCheck.Route>
        {
            new ProtectedZoneCheck.Route { name = "포자 늪 본길", points = main.ToArray(), halfWidth = width },
            new ProtectedZoneCheck.Route { name = "수상 오두막 갈림길", points = WideSporeBogLayout.HutBranch, halfWidth = width },
            new ProtectedZoneCheck.Route { name = "가라앉은 배 갈림길", points = WideSporeBogLayout.BoatBranch, halfWidth = width },
            new ProtectedZoneCheck.Route { name = "거대 버섯 돌아오는 길", points = WideSporeBogLayout.MushroomLoop, halfWidth = width },
            new ProtectedZoneCheck.Route { name = "버섯 숲 갈림길", points = WideSporeBogLayout.GroveBranch, halfWidth = width },
        };
    }

    // ------------------------------------------------------------------ 물

    private static void BuildWater(Transform root)
    {
        Transform water = new GameObject("Water").transform;
        water.SetParent(root, false);
        BuildWaterSheets(water);

        // 이끼 늪: 물풀 판 (물 판보다 3cm 위). 늪 자리에는 물 판을 깔지 않았다 (겹쳐 깜빡이지 않게).
        for (int i = 0; i < WideSporeBogLayout.Mires.Length; i++)
        {
            Vector3 mire = WideSporeBogLayout.Mires[i];
            // 늪 땅은 0.77r 안쪽에서 물 아래로 내려가고, 판은 가장 좁은 곳이 0.82r이라 늪을 빈틈없이 덮는다
            Mesh disc = WideRegionKit.WaterDisc("Bog_Mire_" + i, mire.z, 500 + i);
            GameObject plane = NatureDecorator.CreateMeshObject("MireDuckweed_" + (i + 1), water, disc, duckweed,
                new Vector3(mire.x, WideSporeBogLayout.WaterLevel + WideSporeBogLayout.MireSurfaceLift, mire.y), Quaternion.identity, Vector3.one);
            plane.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // 늪은 보통 물보다 깊게 빠지는 느낌: 더 느리다
            WideRegionKit.AddWaterSlowZone(water, "MireSlowZone_" + (i + 1), new Vector3(mire.x, 0f, mire.y),
                new Vector2(mire.z * 1.8f, mire.z * 1.8f), WideSporeBogLayout.WaterLevel, 0.5f);
        }

        // 물 전체: 물 높이 아래로 발이 잠기면 느려진다 (둑길·판자 길 위는 물 위라 상관없다)
        WideRegionKit.AddWaterSlowZone(water, "BogWaterSlowZone", Vector3.zero,
            new Vector2(WideRegionKit.HalfSize * 2f, WideRegionKit.HalfSize * 2f), WideSporeBogLayout.WaterLevel, 0.7f);
        NatureDecorator.MarkStatic(water.gameObject);
    }

    // 50m 조각마다, 땅이 물 높이 아래로 내려가는 5m 칸에만 물 판을 깐다. 판 가장자리는 땅 속에 묻혀 보이지 않는다.
    private static void BuildWaterSheets(Transform water)
    {
        const float cell = 5f;
        int chunks = Mathf.RoundToInt(WideRegionKit.HalfSize * 2f / WideRegionKit.ChunkSize);
        int cellsPerChunk = Mathf.RoundToInt(WideRegionKit.ChunkSize / cell);
        int sheets = 0;
        for (int cz = 0; cz < chunks; cz++)
        {
            for (int cx = 0; cx < chunks; cx++)
            {
                float startX = -WideRegionKit.HalfSize + cx * WideRegionKit.ChunkSize, startZ = -WideRegionKit.HalfSize + cz * WideRegionKit.ChunkSize;
                List<Vector3> vertices = new List<Vector3>();
                List<int> triangles = new List<int>();
                List<Vector2> uvs = new List<Vector2>();
                for (int iz = 0; iz < cellsPerChunk; iz++)
                {
                    for (int ix = 0; ix < cellsPerChunk; ix++)
                    {
                        float x0 = startX + ix * cell, z0 = startZ + iz * cell;
                        if (!CellNeedsWater(x0, z0, cell))
                        {
                            continue;
                        }
                        int start = vertices.Count;
                        float y = WideSporeBogLayout.WaterLevel;
                        vertices.Add(new Vector3(x0 - startX, y, z0 - startZ));
                        vertices.Add(new Vector3(x0 + cell - startX, y, z0 - startZ));
                        vertices.Add(new Vector3(x0 - startX, y, z0 + cell - startZ));
                        vertices.Add(new Vector3(x0 + cell - startX, y, z0 + cell - startZ));
                        uvs.Add(new Vector2(x0, z0) * 0.1f);
                        uvs.Add(new Vector2(x0 + cell, z0) * 0.1f);
                        uvs.Add(new Vector2(x0, z0 + cell) * 0.1f);
                        uvs.Add(new Vector2(x0 + cell, z0 + cell) * 0.1f);
                        // 위에서 봤을 때 시계 방향 = 위가 앞면
                        triangles.Add(start); triangles.Add(start + 3); triangles.Add(start + 1);
                        triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
                    }
                }
                if (triangles.Count == 0)
                {
                    continue;
                }
                Mesh mesh = new Mesh { name = "Bog_WaterSheet_" + cx + "_" + cz };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                mesh = RegionMeshKit.SaveMesh(mesh);
                GameObject sheet = RegionMeshKit.Place("WaterSheet_" + cx + "_" + cz, water, mesh, bogWater,
                    new Vector3(startX, 0f, startZ), Quaternion.identity, RegionMeshKit.ColliderKind.None, false);
                sheet.GetComponent<MeshRenderer>().receiveShadows = true;
                sheets++;
            }
        }
        Debug.Log(Label + " 물 판 조각 " + sheets + "개");
    }

    // 칸 안 9점 중 하나라도 땅이 물 높이 + 2cm 아래면 물이 필요하다. 이끼 늪 자리는 물풀 판이 따로 덮는다.
    private static bool CellNeedsWater(float x0, float z0, float cell)
    {
        Vector2 center = new Vector2(x0 + cell * 0.5f, z0 + cell * 0.5f);
        if (WideSporeBogLayout.NearestMireDistance(center.x, center.y) < 0.6f)
        {
            return false;
        }
        for (int i = 0; i <= 2; i++)
        {
            for (int k = 0; k <= 2; k++)
            {
                if (WideSporeBogLayout.Height(x0 + i * cell * 0.5f, z0 + k * cell * 0.5f) < WideSporeBogLayout.WaterLevel + 0.02f)
                {
                    return true;
                }
            }
        }
        return false;
    }

    // ------------------------------------------------------------------ 판자 길

    // 물길 건널목 셋: 가로로 깐 널빤지 + 밑의 장선 두 줄 + 2.4m마다 물 바닥에 박힌 말뚝 한 쌍.
    // 끝은 둑길 위에 얹힌다 (판자 높이 = 끝자리 땅보다 최소 0.1m 위). 충돌체는 판자 길 루트 하나에 모은다 (겹침 검사가 한 물체로 본다).
    private static void BuildBoardwalks(Transform places)
    {
        Transform group = new GameObject("Boardwalks").transform;
        group.SetParent(places, false);
        Mesh plank = RegionMeshKit.Box(new Vector3(2.2f, 0.07f, 0.24f));
        Mesh post = RegionMeshKit.Cylinder(0.11f, 0.09f, 1f, 7);
        for (int i = 0; i < WideSporeBogLayout.BoardwalkStarts.Length; i++)
        {
            WideSporeBogLayout.DeckEnds(i, out Vector2 from, out Vector2 to);
            float fromTop = Mathf.Max(WideSporeBogLayout.DeckHeight, WideSporeBogLayout.Height(from.x, from.y) + 0.1f);
            // 오두막 쪽 끝(i = 1)은 호수 위라 땅이 낮다: 판자 높이 그대로
            float toTop = Mathf.Max(WideSporeBogLayout.DeckHeight, WideSporeBogLayout.Height(to.x, to.y) + 0.1f);
            Vector3 a = new Vector3(from.x, fromTop, from.y), b = new Vector3(to.x, toTop, to.y);
            Vector3 along = b - a;
            float length = along.magnitude;
            Transform walk = new GameObject("Boardwalk_" + (i + 1)).transform;
            walk.SetParent(group, false);
            walk.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(along.normalized, Vector3.up));

            // 널빤지: 0.24m 폭, 3cm 틈. 몇 장은 조금 비틀리거나 짧다 (낡은 판자 길)
            int planks = Mathf.FloorToInt(length / 0.27f);
            for (int k = 0; k < planks; k++)
            {
                float z = -length * 0.5f + 0.135f + k * 0.27f;
                float twist = (k * 37 % 7 - 3) * 0.6f;
                NatureDecorator.CreateMeshObject("Plank", walk, plank, k % 5 == 2 ? m.plankLight : m.plankDark,
                    new Vector3((k * 13 % 5 - 2) * 0.02f, -0.035f, z), Quaternion.Euler(0f, twist, 0f), Vector3.one, local: true)
                    .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // 장선(널빤지 받치는 긴 나무) 두 줄
            Mesh joist = RegionMeshKit.Box(new Vector3(0.12f, 0.12f, length - 0.1f));
            for (int side = -1; side <= 1; side += 2)
            {
                NatureDecorator.CreateMeshObject("Joist", walk, joist, m.bark, new Vector3(side * 0.8f, -0.13f, 0f), Quaternion.identity, Vector3.one, local: true);
            }
            // 말뚝: 판자 아래에서 물 바닥 0.5m 아래까지. 양 끝 말뚝은 판자 위로 0.3m 솟아 손잡이처럼 보인다.
            int pairs = Mathf.Max(2, Mathf.RoundToInt(length / 2.4f) + 1);
            for (int k = 0; k < pairs; k++)
            {
                float z = Mathf.Lerp(-length * 0.5f + 0.4f, length * 0.5f - 0.4f, k / (float)(pairs - 1));
                bool end = k == 0 || k == pairs - 1;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 local = new Vector3(side * 1.02f, 0f, z);
                    Vector3 world = walk.TransformPoint(local);
                    float bottom = WideSporeBogLayout.Height(world.x, world.z) - 0.5f;
                    float top = end ? 0.3f : -0.05f;
                    float height = (world.y + top) - bottom;
                    GameObject stake = NatureDecorator.CreateMeshObject("Post", walk, post, m.bark,
                        walk.InverseTransformPoint(new Vector3(world.x, bottom, world.z)), Quaternion.Inverse(walk.rotation), new Vector3(1f, height, 1f), local: true);
                    stake.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (end)
                    {
                        // 끝 말뚝은 판자 위로 솟아 실제로 부딪힌다 (뚫고 지나가지 않게)
                        BoxCollider box = walk.gameObject.AddComponent<BoxCollider>();
                        box.center = new Vector3(local.x, 0.15f, z);
                        box.size = new Vector3(0.22f, 0.3f, 0.22f);
                    }
                }
            }
            // 밟는 면: 판자 윗면에 맞춘 상자 하나 (두께 0.12m)
            BoxCollider deck = walk.gameObject.AddComponent<BoxCollider>();
            deck.center = new Vector3(0f, -0.06f, 0f);
            deck.size = new Vector3(2.2f, 0.12f, length);
        }
        NatureDecorator.MarkStatic(group.gameObject);
    }

    // ------------------------------------------------------------------ 수상 오두막

    // 호수 위 말뚝 오두막: 포자를 모으던 사람이 살다 떠난 곳. 판자 길 끝 앞마루에서 들어간다.
    // 안: 짚 침상, 선반의 포자 단지들, 말리려고 매단 버섯 줄, 꺼진 등. 문 높이 2.45m·폭 1.4m (대원 2.2m가 들어간다).
    private static Transform BuildStiltHut(Transform places)
    {
        WideSporeBogLayout.DeckEnds(1, out Vector2 from, out Vector2 to);
        Vector2 direction = (to - from).normalized;
        const float halfWidth = 2.4f, halfDepth = 2.4f, porch = 1.4f, wallHeight = 2.7f;
        // 오두막 가운데 = 판자 끝 + 앞마루 + 반 깊이 (앞마루 앞 가장자리가 판자 끝 바로 앞에 온다)
        Vector2 center = to + direction * (porch + halfDepth + 0.02f); // 판자 끝과 2cm 띄운다 (충돌체끼리 겹치지 않게)
        Transform hut = new GameObject("StiltHut").transform;
        hut.SetParent(places, false);
        float floorY = HutFloorTop;
        hut.SetPositionAndRotation(new Vector3(center.x, floorY, center.y), Quaternion.LookRotation(new Vector3(-direction.x, 0f, -direction.y), Vector3.up));
        // 이제부터 hut의 +z = 오두막 뒤쪽, -z = 문(판자 길) 쪽. 바닥 윗면 = 로컬 y 0.

        Mesh floorBoard = RegionMeshKit.Box(new Vector3(halfWidth * 2f + 0.2f, 0.08f, 0.26f));
        int boards = Mathf.CeilToInt((halfDepth * 2f + porch) / 0.28f);
        for (int k = 0; k < boards; k++)
        {
            float z = -halfDepth - porch + 0.14f + k * 0.28f;
            NatureDecorator.CreateMeshObject("FloorBoard", hut, floorBoard, k % 4 == 1 ? m.plankLight : m.plankDark,
                new Vector3(0f, -0.04f, z), Quaternion.identity, Vector3.one, local: true);
        }
        // 말뚝 3 x 4: 호수 바닥 0.5m 아래까지
        Mesh stilt = RegionMeshKit.Cylinder(0.14f, 0.12f, 1f, 8);
        for (int ix = -1; ix <= 1; ix++)
        {
            for (int iz = 0; iz < 4; iz++)
            {
                Vector3 local = new Vector3(ix * (halfWidth - 0.15f), 0f, Mathf.Lerp(-halfDepth - porch + 0.2f, halfDepth - 0.15f, iz / 3f));
                Vector3 world = hut.TransformPoint(local);
                float bottom = WideSporeBogLayout.Height(world.x, world.z) - 0.5f;
                NatureDecorator.CreateMeshObject("Stilt", hut, stilt, m.bark, new Vector3(local.x, bottom - floorY, local.z), Quaternion.identity,
                    new Vector3(1f, floorY - bottom - 0.08f, 1f), local: true);
            }
        }

        // 벽: 세로 널빤지 판 (옆·뒤는 통판, 앞은 문 양옆 + 문 위 상인방)
        Material wall = m.plankDark;
        AddWall(hut, wall, new Vector3(-halfWidth, wallHeight * 0.5f, 0f), new Vector3(0.12f, wallHeight, halfDepth * 2f));
        AddWall(hut, wall, new Vector3(halfWidth, wallHeight * 0.5f, 0f), new Vector3(0.12f, wallHeight, halfDepth * 2f));
        AddWall(hut, wall, new Vector3(0f, wallHeight * 0.5f, halfDepth), new Vector3(halfWidth * 2f + 0.12f, wallHeight, 0.12f));
        const float doorHalf = 0.7f, doorTop = 2.45f;
        float sideWidth = halfWidth - doorHalf;
        AddWall(hut, wall, new Vector3(-(doorHalf + sideWidth * 0.5f), wallHeight * 0.5f, -halfDepth), new Vector3(sideWidth, wallHeight, 0.12f));
        AddWall(hut, wall, new Vector3(doorHalf + sideWidth * 0.5f, wallHeight * 0.5f, -halfDepth), new Vector3(sideWidth, wallHeight, 0.12f));
        AddWall(hut, wall, new Vector3(0f, (doorTop + wallHeight) * 0.5f, -halfDepth), new Vector3(doorHalf * 2f, wallHeight - doorTop, 0.12f));
        // 모서리 기둥 (벽 판이 맞닿는 곳을 덮는다)
        Mesh corner = RegionMeshKit.Box(new Vector3(0.2f, wallHeight + 0.1f, 0.2f));
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                NatureDecorator.CreateMeshObject("CornerPost", hut, corner, m.bark, new Vector3(sx * halfWidth, (wallHeight + 0.1f) * 0.5f, sz * halfDepth),
                    Quaternion.identity, Vector3.one, local: true);
            }
        }
        // 박공지붕: 삼각 속(박공) + 이엉 두 판. 처마가 앞마루까지 나와 문 위를 덮는다.
        Mesh gable = ThemeMeshKit.GablePrism(halfWidth * 2f + 0.12f, 1.5f, halfDepth * 2f + 0.12f);
        NatureDecorator.CreateMeshObject("Gable", hut, gable, m.plankLight, new Vector3(0f, wallHeight, 0f), Quaternion.identity, Vector3.one, local: true);
        float slope = Mathf.Atan2(1.5f, halfWidth) * Mathf.Rad2Deg;
        float slant = Mathf.Sqrt(1.5f * 1.5f + halfWidth * halfWidth) + 0.5f;
        Mesh roof = RegionMeshKit.Box(new Vector3(slant, 0.18f, halfDepth * 2f + porch + 0.3f));
        for (int side = -1; side <= 1; side += 2)
        {
            NatureDecorator.CreateMeshObject("ThatchRoof", hut, roof, thatch,
                new Vector3(side * halfWidth * 0.5f, wallHeight + 0.75f + 0.12f, -porch * 0.5f - 0.1f), Quaternion.Euler(0f, 0f, -side * slope), Vector3.one, local: true);
        }

        // 안: 짚 침상(오른쪽 뒤), 선반과 포자 단지(왼쪽 벽), 매단 버섯 줄(천장), 꺼진 등(문 옆 기둥)
        Mesh bed = RegionMeshKit.Box(new Vector3(1.1f, 0.22f, 2f));
        NatureDecorator.CreateMeshObject("StrawBed", hut, bed, thatch, new Vector3(1.55f, 0.11f, 1.1f), Quaternion.Euler(0f, 3f, 0f), Vector3.one, local: true);
        CampPropBuilder.BuildClothSheet(hut, "Blanket", new Vector3(1.55f, 0.24f, 0.9f), Quaternion.Euler(0f, 3f, 0f), 1.0f, 1.2f, 0.08f, m.tentCanvas, 251);
        Mesh shelf = RegionMeshKit.Box(new Vector3(0.36f, 0.05f, 1.8f));
        Mesh jar = RegionMeshKit.Cylinder(0.11f, 0.08f, 0.26f, 8);
        for (int level = 0; level < 2; level++)
        {
            float y = 1.0f + level * 0.55f;
            NatureDecorator.CreateMeshObject("Shelf", hut, shelf, m.plankLight, new Vector3(-halfWidth + 0.24f, y, 0.6f), Quaternion.identity, Vector3.one, local: true);
            for (int k = 0; k < 4; k++)
            {
                NatureDecorator.CreateMeshObject("SporeJar", hut, jar, k % 2 == 0 ? capPale : m.crateWood,
                    new Vector3(-halfWidth + 0.24f, y + 0.025f, -0.1f + k * 0.42f + level * 0.12f), Quaternion.identity, Vector3.one, local: true)
                    .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        // 말리는 버섯 줄: 천장 들보에 걸린 줄에 작은 갓 다섯 개
        Mesh line = RegionMeshKit.Cylinder(0.012f, 0.012f, halfWidth * 1.6f, 5);
        NatureDecorator.CreateMeshObject("DryingLine", hut, line, m.rope, new Vector3(-halfWidth * 0.8f, 2.35f, -0.6f), Quaternion.Euler(0f, 0f, -90f), Vector3.one, local: true);
        Mesh driedCap = ThemeMeshKit.MushroomCap(901, 0.8f);
        for (int k = 0; k < 5; k++)
        {
            NatureDecorator.CreateMeshObject("DriedCap", hut, driedCap, capLeather, new Vector3(-halfWidth * 0.6f + k * 0.65f, 2.18f, -0.6f),
                Quaternion.Euler(180f, k * 40f, 0f), new Vector3(0.14f, 0.12f, 0.14f), local: true)
                .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // 충돌체: 바닥(앞마루 포함) + 벽 (AddWall이 붙였다) + 침상. 모두 오두막 루트에 (겹침 검사가 한 물체로 본다)
        BoxCollider floor = hut.gameObject.AddComponent<BoxCollider>();
        floor.center = new Vector3(0f, -0.06f, -porch * 0.5f);
        floor.size = new Vector3(halfWidth * 2f + 0.2f, 0.12f, halfDepth * 2f + porch);
        BoxCollider bedBox = hut.gameObject.AddComponent<BoxCollider>();
        bedBox.center = new Vector3(1.55f, 0.11f, 1.1f);
        bedBox.size = new Vector3(1.1f, 0.22f, 2f);
        NatureDecorator.MarkStatic(hut.gameObject);
        return hut;
    }

    // 널빤지 벽 한 판: 겉모습은 세로 널빤지 여러 장, 충돌체는 오두막 루트에 상자 하나
    private static void AddWall(Transform hut, Material material, Vector3 center, Vector3 size)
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
            NatureDecorator.CreateMeshObject("WallBoard", hut, board, k % 3 == 1 ? m.plankLight : material, local, Quaternion.identity, Vector3.one, local: true);
        }
        BoxCollider box = hut.gameObject.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
    }

    // ------------------------------------------------------------------ 가라앉은 배

    // 웅덩이에 반쯤 가라앉은 나룻배: 뱃전만 물 위로 0.35m쯤 남았다. 안은 탁한 물로 차 있다. 부러진 노 하나가 물가에 걸쳐 있다.
    private const float BoatDepth = 1.5f;                // 용골에서 뱃전까지
    private const float BoatThwartTop = BoatDepth - 0.2f + 0.035f;
    private const float BoatThwartZ = -0.6f;

    private static Transform BuildSunkenBoat(Transform places)
    {
        Vector2 spot = WideSporeBogLayout.BoatSpot;
        Transform boat = new GameObject("SunkenBoat").transform;
        boat.SetParent(places, false);
        const float length = 6.5f, beam = 2.2f, depth = BoatDepth;
        float bed = WideSporeBogLayout.Height(spot.x, spot.y);
        // 용골이 바닥에 0.15m 묻히고, 옆으로 10도 기울었다
        boat.SetPositionAndRotation(new Vector3(spot.x, bed - 0.15f, spot.y), Quaternion.Euler(4f, WideSporeBogLayout.BoatYaw, 10f));
        // 안을 채운 면은 물 높이보다 조금 아래 (그 위를 늪 물 판이 덮어 배 안에 물이 찬 것처럼 보인다)
        Mesh hull = ThemeMeshKit.Hull("Hull_BogBoat", length, beam, depth, 0.45f);
        GameObject body = NatureDecorator.CreateMeshObject("Hull", boat, hull, m.plankDark, Vector3.zero, Quaternion.identity, Vector3.one, local: true);
        body.GetComponent<MeshRenderer>().sharedMaterials = new[] { m.plankDark, bogWater };
        Mesh thwart = RegionMeshKit.Box(new Vector3(beam - 0.4f, 0.07f, 0.26f));
        NatureDecorator.CreateMeshObject("Thwart", boat, thwart, m.plankLight, new Vector3(0f, depth - 0.2f, BoatThwartZ), Quaternion.identity, Vector3.one, local: true);
        NatureDecorator.CreateMeshObject("Thwart", boat, thwart, m.plankLight, new Vector3(0f, depth - 0.2f, 1.4f), Quaternion.identity, Vector3.one, local: true);
        // 부러진 노: 물가 진흙에 비스듬히 기대어 있다
        Vector3 oarFrom = WideRegionKit.Ground(spot + new Vector2(-6.5f, -3.5f)) + Vector3.up * 0.06f;
        Vector3 oarTo = WideRegionKit.Ground(spot + new Vector2(-8.6f, -4.6f)) + Vector3.up * 0.06f;
        LogBuilder.Build(boat, "FallenLog_Oar", oarFrom, oarTo, 0.045f, m, 261);
        // 충돌체: 배 안 바닥(물속) + 양쪽 뱃전 벽 + 가로대. 안으로 걸어 들어가 가로대 위 보물에 손이 닿게 속은 비워 둔다.
        AddBox(boat.gameObject, new Vector3(0f, (depth - 0.45f) * 0.5f, 0f), new Vector3(beam * 0.6f, depth - 0.45f, length * 0.8f));
        for (int side = -1; side <= 1; side += 2)
        {
            AddBox(boat.gameObject, new Vector3(side * (beam * 0.5f - 0.15f), depth * 0.5f, 0f), new Vector3(0.22f, depth, length * 0.7f));
        }
        AddBox(boat.gameObject, new Vector3(0f, depth - 0.2f, BoatThwartZ), new Vector3(beam - 0.4f, 0.07f, 0.26f));
        NatureDecorator.MarkStatic(boat.gameObject);
        return boat;
    }

    private static void AddBox(GameObject target, Vector3 center, Vector3 size)
    {
        BoxCollider box = target.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
    }

    // ------------------------------------------------------------------ 거대 버섯

    // 지역 한가운데 표지: 높이 약 17m, 갓 지름 18m. 안개 속에서도 갓 실루엣이 보여 길잡이가 된다 (CLAUDE.md 11번: 랜드마크).
    // 대 밑동은 뿌리 언덕(설계도의 뿌리 줄기)에 묻힌다. 대 둘레에 작은 버섯과 빛나는 버섯이 모여 난다.
    private static void BuildGreatMushroom(Transform places)
    {
        Vector2 spot = WideSporeBogLayout.GreatMushroom;
        Transform mushroom = new GameObject("GreatMushroom").transform;
        mushroom.SetParent(places, false);
        float ground = LowestGround(spot, 3f);
        mushroom.position = new Vector3(spot.x, ground - 0.6f, spot.y);
        const float stalkHeight = 15.5f, stalkBase = 3.4f, capRadius = 9f;
        NatureDecorator.CreateMeshObject("Stalk", mushroom, ThemeMeshKit.MushroomStalk(77), stalkFibre, Vector3.zero,
            Quaternion.Euler(0f, 20f, 0f), new Vector3(stalkBase, stalkHeight, stalkBase), local: true);
        // 대에 걸린 턱받이(고리 막): 처진 치마 모양 (닫힌 돌림 모양)
        List<Vector2> ring = new List<Vector2>
        {
            new Vector2(0f, 0.55f), new Vector2(1.95f, 0.5f), new Vector2(2.4f, 0.1f), new Vector2(2.5f, 0f), new Vector2(2.2f, 0.12f),
            new Vector2(1.9f, 0.62f), new Vector2(0f, 0.7f),
        };
        Mesh skirt = ThemeMeshKit.Revolve("GreatMushroom_Skirt", ring, 24, (r, a) => new Vector2(1f + 0.06f * Mathf.Sin(a * 7f), r >= 2 && r <= 4 ? 0.08f * Mathf.Sin(a * 5f) : 0f));
        NatureDecorator.CreateMeshObject("RingSkirt", mushroom, skirt, stalkFibre, new Vector3(0f, stalkHeight * 0.72f, 0f), Quaternion.identity, Vector3.one, local: true);
        // 갓: 대 꼭대기(휜 만큼 옆으로 조금 비켜)에 얹는다. 갓 아랫면 가운데가 대 꼭대기를 덮는다.
        NatureDecorator.CreateMeshObject("Cap", mushroom, ThemeMeshKit.MushroomCap(78, 0.75f), capLeather, new Vector3(0.3f, stalkHeight - 0.35f, 0.2f),
            Quaternion.Euler(3f, 0f, -2f), new Vector3(capRadius, capRadius * 0.55f, capRadius), local: true);
        // 충돌체: 대 (캡슐). 갓은 손이 닿지 않는 높이라 충돌체 없음.
        CapsuleCollider body = mushroom.gameObject.AddComponent<CapsuleCollider>();
        body.radius = 1.9f;
        body.height = stalkHeight;
        body.center = new Vector3(0f, stalkHeight * 0.5f, 0f);
        BoxCollider foot = mushroom.gameObject.AddComponent<BoxCollider>();
        foot.center = new Vector3(0f, 0.9f, 0f);
        foot.size = new Vector3(stalkBase * 1.4f, 1.8f, stalkBase * 1.4f);
        NatureDecorator.MarkStatic(mushroom.gameObject);
    }

    // 반지름 radius 둘레 8점과 가운데 중 가장 낮은 땅 (큰 물체 밑이 뜨지 않게)
    private static float LowestGround(Vector2 center, float radius)
    {
        float lowest = WideSporeBogLayout.Height(center.x, center.y);
        for (int i = 0; i < 8; i++)
        {
            float a = i / 8f * Mathf.PI * 2f;
            lowest = Mathf.Min(lowest, WideSporeBogLayout.Height(center.x + Mathf.Cos(a) * radius, center.y + Mathf.Sin(a) * radius));
        }
        return lowest;
    }

    // ------------------------------------------------------------------ 자연

    // 마른 땅의 오리나무 무리·이끼 바위·쓰러진 나무 (NatureDecorator). 물·늪·버섯 숲·경계 능선에는 두지 않는다.
    private static void BuildBogNature(Transform nature, List<NatureDecorator.ClearSpot> clear, MapSeed mapSeed)
    {
        NatureDecorator.Site site = new NatureDecorator.Site
        {
            halfSize = WideRegionKit.HalfSize,
            height = WideSporeBogLayout.Height,
            distanceFromPath = WideSporeBogLayout.DistanceFromPaths,
            pathHalfWidth = WideRegionKit.PathHalfWidth,
            blocked = (p, margin) =>
                WideSporeBogLayout.IsWet(p.x, p.y, 0.15f + margin * 0.05f)
                || WideSporeBogLayout.NearestMireDistance(p.x, p.y) < 1.0f + margin
                || new Vector2(p.x - WideSporeBogLayout.GroveCenter.x, p.y - WideSporeBogLayout.GroveCenter.y).magnitude < WideSporeBogLayout.GroveRadius + margin
                || new Vector2(p.x - WideSporeBogLayout.GreatMushroom.x, p.y - WideSporeBogLayout.GreatMushroom.y).magnitude < 10f + margin
                || Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) > WideSporeBogLayout.BorderStart - 2f,
            lowestGrassHeight = WideSporeBogLayout.WaterLevel + 0.1f, // 물속에는 풀이 없다 (물가는 갈대가 맡는다)
            maxRockSlope = 0.35f,
        };
        site.paths.AddRange(WideSporeBogLayout.AllPaths);

        System.Random random = mapSeed.Stream("bog/groves");
        List<Vector2> groves = new List<Vector2>();
        for (int attempt = 0; attempt < 400 && groves.Count < 26; attempt++)
        {
            Vector2 p = new Vector2(WideRegionKit.Range(random, -122f, 122f), WideRegionKit.Range(random, -122f, 122f));
            if (!site.blocked(p, 3f) && WideSporeBogLayout.DistanceFromPaths(p.x, p.y) > 7f)
            {
                groves.Add(p);
            }
        }
        System.Random rockRandom = mapSeed.Stream("bog/rocks");
        List<Vector2> rocks = new List<Vector2>();
        // 바위 둔덕에 바위 무리 다섯, 나머지는 흩어서
        Vector4 mound = WideSporeBogLayout.Knolls[3];
        for (int k = 0; k < 5; k++)
        {
            float a = WideRegionKit.Range(rockRandom, 0f, Mathf.PI * 2f);
            rocks.Add(new Vector2(mound.x, mound.y) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * WideRegionKit.Range(rockRandom, 2f, 9f));
        }
        for (int attempt = 0; attempt < 200 && rocks.Count < 16; attempt++)
        {
            Vector2 p = new Vector2(WideRegionKit.Range(rockRandom, -120f, 120f), WideRegionKit.Range(rockRandom, -120f, 120f));
            if (!site.blocked(p, 2f))
            {
                rocks.Add(p);
            }
        }
        System.Random logRandom = mapSeed.Stream("bog/logs");
        List<Vector2> logs = new List<Vector2>();
        for (int attempt = 0; attempt < 200 && logs.Count < 14; attempt++)
        {
            Vector2 p = new Vector2(WideRegionKit.Range(logRandom, -120f, 120f), WideRegionKit.Range(logRandom, -120f, 120f));
            if (!site.blocked(p, 3f) && WideSporeBogLayout.DistanceFromPaths(p.x, p.y) > 5f)
            {
                logs.Add(p);
            }
        }
        NatureDecorator decorator = new NatureDecorator(m, clear, site, mapSeed.StreamSeed("bog/nature"));
        // 늪 둘레 오리나무: 2~4그루씩, 소나무 없음
        decorator.BuildCustom(nature, groves.ToArray(), 5f, new Vector2Int(2, 4), 0f, rocks.ToArray(), logs.ToArray());
    }

    // 버섯: 버섯 숲(빽빽, 시야를 끊는다) + 마른 땅의 버섯 무리 + 거대 버섯 둘레. 대에는 충돌체, 작은 버섯(1m 아래)은 지나간다.
    // 돌려주는 값: 놓은 버섯마다 (x, z, 갓 반지름)
    // 버섯 갓 모양 (MushroomCap의 flatness). 숫자가 클수록 갓 윗면이 높게 솟는다
    private static readonly float[] CapShapes = { 0.7f, 1.0f, 1.35f, 1.7f };

    private static List<Vector3> BuildMushrooms(Transform nature, List<NatureDecorator.ClearSpot> clear, System.Random random)
    {
        Transform group = new GameObject("Mushrooms").transform;
        group.SetParent(nature, false);
        Mesh[] stalks = new Mesh[4];
        Mesh[] caps = new Mesh[4];
        for (int i = 0; i < 4; i++)
        {
            stalks[i] = ThemeMeshKit.MushroomStalk(600 + i);
            // 갓 모양 네 가지: 넓적한 접시(0.7) → 둥근 돔(1.0) → 높은 돔(1.35) → 종 모양(1.7). 모두 같은 모양이면 탁자 숲처럼 보인다
            caps[i] = ThemeMeshKit.MushroomCap(610 + i, CapShapes[i]);
        }
        List<Vector3> placed = new List<Vector3>();
        int grove = 0, scattered = 0;
        for (int attempt = 0; attempt < 1200 && grove < 80; attempt++)
        {
            Vector2 offset = Random2(random, WideSporeBogLayout.GroveRadius);
            float edge = offset.magnitude / WideSporeBogLayout.GroveRadius;
            if (random.NextDouble() < edge * 0.5f)
            {
                continue;
            }
            float height = Mathf.Lerp(7f, 2.2f, edge) * WideRegionKit.Range(random, 0.7f, 1.2f);
            if (TryPlaceMushroom(group, stalks, caps, clear, placed, random, WideSporeBogLayout.GroveCenter + offset, height, 2.4f))
            {
                grove++;
            }
        }
        // 거대 버섯 둘레 고리 (뿌리 사이에 작은 것들)
        for (int attempt = 0; attempt < 200 && scattered < 14; attempt++)
        {
            Vector2 p = WideSporeBogLayout.GreatMushroom + Random2(random, 16f);
            if ((p - WideSporeBogLayout.GreatMushroom).magnitude < 6f)
            {
                continue;
            }
            if (TryPlaceMushroom(group, stalks, caps, clear, placed, random, p, WideRegionKit.Range(random, 0.6f, 2.6f), 1.6f))
            {
                scattered++;
            }
        }
        // 마른 땅 곳곳에 3~5개 무리
        for (int cluster = 0; cluster < 40 && scattered < 80; cluster++)
        {
            Vector2 center = new Vector2(WideRegionKit.Range(random, -118f, 118f), WideRegionKit.Range(random, -118f, 118f));
            int count = 3 + random.Next(3);
            for (int k = 0; k < count; k++)
            {
                float height = k == 0 ? WideRegionKit.Range(random, 2.5f, 4.5f) : WideRegionKit.Range(random, 0.5f, 2f);
                if (TryPlaceMushroom(group, stalks, caps, clear, placed, random, center + Random2(random, 4f), height, 1.6f))
                {
                    scattered++;
                }
            }
        }
        BuildSmallMushrooms(group, placed, random);
        NatureDecorator.MarkStatic(group.gameObject);
        Debug.Log(Label + " 버섯 숲 " + grove + "개, 흩어진 버섯 " + scattered + "개");
        return placed;
    }

    // 버섯 하나 (대 + 갓). 높이 height, 사이 간격 gap. 대 굵기는 높이에 따라, 갓 반지름은 대 굵기의 2.6~3.6배.
    private static bool TryPlaceMushroom(Transform group, Mesh[] stalks, Mesh[] caps, List<NatureDecorator.ClearSpot> clear,
        List<Vector3> placed, System.Random random, Vector2 p, float height, float gap)
    {
        float stalkRadius = Mathf.Lerp(0.12f, 0.75f, Mathf.InverseLerp(0.5f, 7f, height));
        float capRadius = stalkRadius * WideRegionKit.Range(random, 2.6f, 3.6f);
        // 몸 크기 = 갓 반지름 (갓끼리 겹치지 않게). 큰 버섯(2.4m 위 갓)은 갓 밑을 지나갈 수 있지만 대 둘레는 비운다.
        float footprint = height > 2.4f ? stalkRadius * 2f : capRadius;
        if (WideSporeBogLayout.DistanceFromPaths(p.x, p.y) < WideRegionKit.PathHalfWidth + footprint + 1f
            || NearClearSpot(clear, p, footprint + 0.5f)
            || WideSporeBogLayout.IsWet(p.x, p.y, 0.12f)
            || WideSporeBogLayout.NearestMireDistance(p.x, p.y) < footprint + 1f
            || Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) > WideSporeBogLayout.BorderStart - 3f
            || WideRegionKit.Slope(p) > 0.3f)
        {
            return false;
        }
        for (int i = 0; i < placed.Count; i++)
        {
            // 갓끼리는 서로 닿지 않게: 거리 > 두 갓 반지름 합 (큰 것 둘 사이에는 사람 지나갈 틈 gap도)
            float need = height > 2.4f && placed[i].z > 0.6f ? placed[i].z + capRadius * 0.6f + gap : placed[i].z + capRadius + 0.2f;
            if (new Vector2(placed[i].x - p.x, placed[i].y - p.y).magnitude < need)
            {
                return false;
            }
        }
        placed.Add(new Vector3(p.x, p.y, capRadius));
        int shape = random.Next(stalks.Length);
        Transform mushroom = new GameObject(height > 1f ? "MushroomTree" : "MushroomSmall").transform;
        mushroom.SetParent(group, false);
        // 곧게 선 기둥 줄처럼 보이지 않게 버섯마다 조금씩 기운다 (작은 것일수록 더). 밑동이 0.2m 묻혀 있어 기울여도 뜨지 않는다
        float maxTilt = height > 2.4f ? 5f : 11f;
        mushroom.SetPositionAndRotation(WideRegionKit.Ground(p) - Vector3.up * 0.2f,
            Quaternion.Euler(WideRegionKit.Range(random, -maxTilt, maxTilt), WideRegionKit.Range(random, 0f, 360f), WideRegionKit.Range(random, -maxTilt, maxTilt)));
        GameObject stalk = NatureDecorator.CreateMeshObject("Stalk", mushroom, stalks[shape], stalkFibre, Vector3.zero, Quaternion.identity,
            new Vector3(stalkRadius * 1.6f, height + 0.2f, stalkRadius * 1.6f), local: true);
        GameObject cap = NatureDecorator.CreateMeshObject("Cap", mushroom, caps[(shape + 1) % caps.Length], PickCapMaterial(random),
            new Vector3(0f, height + 0.2f - capRadius * 0.08f, 0f), Quaternion.Euler(WideRegionKit.Range(random, -6f, 6f), 0f, WideRegionKit.Range(random, -6f, 6f)),
            new Vector3(capRadius, capRadius * 0.7f, capRadius), local: true);
        if (height < 1.2f)
        {
            stalk.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cap.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (height > 1f)
        {
            // 대만 막는다 (갓은 위라 머리 위로 지나간다. 1~2.4m 갓은 머리에 닿지만 부드러운 버섯이라 막지 않는다)
            CapsuleCollider body = mushroom.gameObject.AddComponent<CapsuleCollider>();
            body.radius = Mathf.Max(0.15f, stalkRadius * 0.85f);
            body.height = height;
            body.center = new Vector3(0f, height * 0.5f, 0f);
        }
        return true;
    }

    // 갓 색: 녹슨 갈색 55%, 바랜 황토 25%, 옅은 보라 회색 20%
    private static Material PickCapMaterial(System.Random random)
    {
        double roll = random.NextDouble();
        return roll < 0.55 ? capLeather : roll < 0.8 ? capOchre : capPale;
    }

    // 큰 버섯 밑동마다 손톱만 한 버섯 무리: 셋에 하나는 은은하게 빛난다 (어두운 늪의 작은 길잡이, 점 조명 없음)
    private static void BuildSmallMushrooms(Transform group, List<Vector3> placed, System.Random random)
    {
        Mesh stem = RegionMeshKit.Cylinder(0.02f, 0.015f, 1f, 6);
        Mesh tinyCap = ThemeMeshKit.MushroomCap(620, 0.9f);
        int clusters = 0;
        for (int i = 0; i < placed.Count && clusters < 70; i += 2)
        {
            Vector2 at = new Vector2(placed[i].x, placed[i].y) + Random2(random, 0.6f) + new Vector2(0.5f, 0.4f);
            if (WideSporeBogLayout.IsWet(at.x, at.y, 0.1f) || WideSporeBogLayout.DistanceFromPaths(at.x, at.y) < WideRegionKit.PathHalfWidth + 0.3f)
            {
                continue;
            }
            bool glow = clusters % 3 == 0;
            Transform cluster = new GameObject("GrassMushroomTuft").transform; // Grass: 지나가는 풀 취급 (구멍 검사 제외)
            cluster.SetParent(group, false);
            cluster.position = WideRegionKit.Ground(at);
            for (int k = 0; k < 5; k++)
            {
                Vector2 o = Random2(random, 0.25f);
                float h = WideRegionKit.Range(random, 0.05f, 0.14f);
                float r = WideRegionKit.Range(random, 0.025f, 0.05f);
                NatureDecorator.CreateMeshObject("Stem", cluster, stem, stalkFibre, new Vector3(o.x, -0.02f, o.y), Quaternion.identity, new Vector3(1f, h + 0.02f, 1f), local: true)
                    .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                NatureDecorator.CreateMeshObject("Cap", cluster, tinyCap, glow ? glowCap : capLeather, new Vector3(o.x, h, o.y), Quaternion.identity, new Vector3(r, r * 0.8f, r), local: true)
                    .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            clusters++;
        }
    }

    // 고사목: 물에 잠겨 죽은 나무 기둥. 얕은 물과 물가에 서 있다 (늪이 넓어지며 숲이 잠겼다는 사연).
    private static void BuildSnags(Transform nature, List<NatureDecorator.ClearSpot> clear, System.Random random)
    {
        Transform group = new GameObject("Snags").transform;
        group.SetParent(nature, false);
        Mesh[] shapes = { ThemeMeshKit.Snag(700), ThemeMeshKit.Snag(701), ThemeMeshKit.Snag(702) };
        Mesh branch = RegionMeshKit.Cylinder(0.08f, 0.02f, 1.4f, 6);
        int count = 0;
        for (int attempt = 0; attempt < 600 && count < 22; attempt++)
        {
            Vector2 p = new Vector2(WideRegionKit.Range(random, -122f, 122f), WideRegionKit.Range(random, -122f, 122f));
            float ground = WideSporeBogLayout.Height(p.x, p.y);
            if (ground > 0.05f || ground < -0.9f || WideSporeBogLayout.DistanceFromPaths(p.x, p.y) < WideRegionKit.PathHalfWidth + 3f
                || NearClearSpot(clear, p, 2f) || WideSporeBogLayout.NearestMireDistance(p.x, p.y) < 1f)
            {
                continue;
            }
            float height = WideRegionKit.Range(random, 3.5f, 8f);
            float radius = WideRegionKit.Range(random, 0.28f, 0.45f);
            Transform snag = new GameObject("TreeSnag_" + (count + 1)).transform;
            snag.SetParent(group, false);
            snag.SetPositionAndRotation(new Vector3(p.x, ground - 0.3f, p.y), Quaternion.Euler(WideRegionKit.Range(random, -4f, 4f), WideRegionKit.Range(random, 0f, 360f), 0f));
            NatureDecorator.CreateMeshObject("Trunk", snag, shapes[count % shapes.Length], m.bark, Vector3.zero, Quaternion.identity,
                new Vector3(radius * 2f, height, radius * 2f), local: true);
            // 부러진 가지 둘: 줄기 속에서 시작해 위로 비스듬히
            for (int b = 0; b < 2; b++)
            {
                float y = height * WideRegionKit.Range(random, 0.45f, 0.75f);
                float yaw = b * 160f + WideRegionKit.Range(random, -30f, 30f);
                NatureDecorator.CreateMeshObject("Branch", snag, branch, m.bark, new Vector3(0f, y, 0f), Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(55f, 0f, 0f),
                    new Vector3(1f, WideRegionKit.Range(random, 0.6f, 1.2f), 1f), local: true);
            }
            CapsuleCollider body = snag.gameObject.AddComponent<CapsuleCollider>();
            body.radius = radius * 0.9f;
            body.height = height;
            body.center = new Vector3(0f, height * 0.5f, 0f);
            count++;
        }
        NatureDecorator.MarkStatic(group.gameObject);
    }

    // 갈대·부들: 물가(땅 높이 -0.25 ~ 0.1m)에 덤불로 모여 난다. 지나갈 수 있고 그림자를 만들지 않는다.
    private static void BuildReeds(Transform nature, List<NatureDecorator.ClearSpot> clear, System.Random random)
    {
        Transform group = new GameObject("Reeds").transform;
        group.SetParent(nature, false);
        Mesh[] clumps = { ThemeMeshKit.ReedClump(800), ThemeMeshKit.ReedClump(801), ThemeMeshKit.ReedClump(802) };
        Material[] materials = { reedStalk, reedHead };
        int count = 0;
        for (int attempt = 0; attempt < 4000 && count < 240; attempt++)
        {
            Vector2 p = new Vector2(WideRegionKit.Range(random, -124f, 124f), WideRegionKit.Range(random, -124f, 124f));
            float ground = WideSporeBogLayout.Height(p.x, p.y);
            if (ground > 0.1f || ground < -0.25f || WideSporeBogLayout.DistanceFromPaths(p.x, p.y) < WideRegionKit.PathHalfWidth + 0.8f
                || NearClearSpot(clear, p, 0.5f) || WideSporeBogLayout.NearestMireDistance(p.x, p.y) < 0.5f)
            {
                continue;
            }
            // 한 자리에 2~4덤불을 붙여 심는다 (고르게 뿌리지 않고 무리로)
            int bunch = 2 + random.Next(3);
            for (int k = 0; k < bunch && count < 240; k++)
            {
                Vector2 q = p + Random2(random, 1.4f);
                float h = WideSporeBogLayout.Height(q.x, q.y);
                if (h > 0.12f || h < -0.3f || WideSporeBogLayout.DistanceFromPaths(q.x, q.y) < WideRegionKit.PathHalfWidth + 0.8f)
                {
                    continue;
                }
                GameObject clump = NatureDecorator.CreateMeshObject("ReedGrass", group, clumps[count % clumps.Length], reedStalk,
                    new Vector3(q.x, h, q.y), Quaternion.Euler(0f, WideRegionKit.Range(random, 0f, 360f), 0f), Vector3.one * WideRegionKit.Range(random, 0.8f, 1.15f));
                MeshRenderer renderer = clump.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                count++;
            }
        }
        NatureDecorator.MarkStatic(group.gameObject);
        Debug.Log(Label + " 갈대 덤불 " + count + "개");
    }

    private static Vector2 Random2(System.Random random, float radius)
    {
        float angle = WideRegionKit.Range(random, 0f, Mathf.PI * 2f);
        float distance = radius * Mathf.Sqrt((float)random.NextDouble());
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
    }
}
