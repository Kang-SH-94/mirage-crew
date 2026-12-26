// =============================================================================
// WideRuinsRegionBuilder.cs  (에디터 전용)
// 역할: "넓은 숲속 유적" 지역(약 15분 플레이, 280m x 280m)을 만든다. 설계도는 WideRuinsLayout.cs.
//       북쪽 끝에 지금 유적(F) 신전 구역을 그대로 놓고(RuinsRegionBuilder: 돌계단, 기둥, 발판 돌문, 가면 다이얼 사당),
//       그 앞에 넓은 숲과 옛 유적 터를 펼친다: 무너진 아치 문, 기둥 길, 돌 고리(막다른 길), 수로 기둥 줄과 망루(돌아오는 길),
//       언덕 사당과 오벨리스크(막다른 길), 쓰러진 기둥 사이 숨은 공터(막다른 길), 시작 캠프·쉼터.
//       보물 22개(신전 구역 4개 포함), 함정 14개(신전 구역 2개 포함), 상자 4개, 유물 1개.
// 붙이는 곳: 어디에도 붙이지 않는다. WideInteriorSceneBuilder(메뉴 U)가 부른다.
//
// 무작위 배치(나무·바위·통나무 자리)는 맵 씨앗(MapSeed)에서 단계 이름별 난수로 뽑는다 (CLAUDE.md 11번).
// 신전 구역은 능선으로 둘러싸여 남쪽 "문 골짜기"로만 들어간다. 신전 구역 안의 보이지 않는 벽은 이 능선 속에 묻힌다.
//
// 성능 (CLAUDE.md 1번): 땅은 40m 조각 49개(카메라 밖 조각은 그리지 않는다), 나무·바위는 LODGroup으로 멀면 숨긴다.
//   유적 돌 조각은 같은 메시를 여러 번 쓴다 (RegionMeshKit 메시 기억).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class WideRuinsRegionBuilder
{
    /// <summary>기본 씨앗. 바꾸면 나무·바위 배치가 달라진다 (길·유적·보물 자리는 그대로).</summary>
    public const int DefaultSeed = 20261213;

    private static TestMapMaterials m;
    private static Material trailMaterial;

    public class Result
    {
        public RegionBuildResult region;
        public Vector2[] chestPositions;
        public float[] chestYaws;
        public Vector2[] relicPositions;
        public Vector3 relicDeliveryCenter; // 유물을 가져다 놓는 곳 = 쉼터
        public List<ProtectedZoneCheck.Route> routes;
    }

    public static Result Build(Transform parent, TestMapMaterials materials, int seed)
    {
        m = materials;
        MapSeed mapSeed = new MapSeed(seed);
        Transform root = new GameObject("Region_WideRuins").transform;
        root.SetParent(parent, false);

        // 1) 신전 구역 (지금 유적 F 그대로). 안에서 메시 기억을 비우므로 가장 먼저 만든다.
        // 단지 모드(기본)면 확대 유적 단지만 짓는다. 끄면 예전 작은 신전 구역 (WideRuinsLayout.UseCompound)
        RegionBuildResult precinct = WideRuinsLayout.UseCompound
            ? RuinsRegionBuilder.BuildCompoundPrecinct(root, WideRuinsLayout.PrecinctOrigin, materials)
            : RuinsRegionBuilder.Build(root, WideRuinsLayout.PrecinctOrigin, materials);
        // 흙길 재질은 신전 구역 흙길과 같은 것을 쓴다 (같은 이름이면 이미 만든 머티리얼을 불러온다)
        trailMaterial = EditorAssetUtility.CreateOrLoadPhotoMaterial("Assets/_Project/Art/Materials/Map/Ruins", "M_Ruins_Trail",
            "gravel-path", TestMapMaterials.HexColor("#D8CCBA"), 0.08f, 1.4f, 1f);

        BuildGround(root);
        Physics.SyncTransforms(); // 방금 만든 땅 충돌체를 광선 검사가 바로 쓰게

        // 2) 자리 정하기 (보물·상자·함정을 먼저 정해야 장식이 그 자리를 비운다)
        Vector2[] lootSpots = LootSpots();
        Vector2 circle = WideRuinsLayout.StoneCircleCenter;
        Vector2[] chestSpots =
        {
            circle + new Vector2(5.2f, 3.4f),                                   // 0 보통 상자: 돌 고리 안 (선돌 안쪽)
            WideRuinsLayout.RestCamp + new Vector2(4.2f, -4.4f),                // 1 작은 궤짝: 쉼터 (길 반대쪽)
            WideRuinsLayout.HillShrineCenter + new Vector2(0f, 0.6f),           // 2 큰 보물상자: 언덕 사당 안
            WideRuinsLayout.NookEnd + new Vector2(1.5f, 4.5f),                  // 3 보통 상자: 숨은 공터 (쓰러진 기둥과 2m 넘게)
        };
        Vector2[] relicSpots = { circle + new Vector2(-3.2f, -2.6f) };          // 돌 고리 안 무너진 제단 곁

        List<NatureDecorator.ClearSpot> clear = new List<NatureDecorator.ClearSpot>
        {
            new NatureDecorator.ClearSpot(WideRuinsLayout.StartCamp, WideRuinsLayout.CampClearRadius),
            new NatureDecorator.ClearSpot(WideRuinsLayout.RestCamp, WideRuinsLayout.CampClearRadius),
            new NatureDecorator.ClearSpot(circle, WideRuinsLayout.StoneCircleRadius + 3f),
            new NatureDecorator.ClearSpot(WideRuinsLayout.HillShrineCenter, 8f),
            new NatureDecorator.ClearSpot(WideRuinsLayout.ObeliskSpot, 6f),
            new NatureDecorator.ClearSpot(WideRuinsLayout.TowerSpot, 6f),
            new NatureDecorator.ClearSpot(WideRuinsLayout.NookEnd, 8f),
            new NatureDecorator.ClearSpot(WideRuinsLayout.ArchCenter, 7f),
            new NatureDecorator.ClearSpot(WideRuinsLayout.PrecinctGate + new Vector2(0f, -6f), 9f),
        };
        // 기둥 길·수로 기둥 줄: 나무 수관이 기둥·들보를 뚫지 않게 줄을 따라 비운다 (CLAUDE.md 11번: 식생도 관통 금지)
        for (float t = 0f; t <= 1.001f; t += 0.125f)
        {
            clear.Add(new NatureDecorator.ClearSpot(WideRuinsLayout.BesidePath(WideRuinsLayout.MainPath, 7, t, 0f), 7f));
            clear.Add(new NatureDecorator.ClearSpot(WideRuinsLayout.BesidePath(WideRuinsLayout.AqueductLoopBranch, 1, t, -7f), 5f));
        }
        AddClearSpots(clear, lootSpots, 2.2f);
        AddClearSpots(clear, chestSpots, 2.6f);
        AddClearSpots(clear, relicSpots, 2.2f);
        // 함정 자리도 장식보다 먼저: 벽 창 돌벽 자리에 나무·바위가 서지 않게
        List<WideTrapMix.Plan> trapPlans = PlanTraps(lootSpots, chestSpots);
        WideTrapMix.AddClearSpots(clear, trapPlans);

        // 3) 유적 터와 장소
        Transform places = new GameObject("Places").transform;
        places.SetParent(root, false);
        BuildStartCamp(places);
        BuildRestCamp(places);
        BuildStoneCircle(places);
        BuildArchGate(places);
        BuildColumnAvenue(places);
        BuildAqueduct(places);
        Vector3 towerTop = LookoutTowerBuilder.Build(places, m, WideRuinsLayout.TowerSpot,
            WideRuinsLayout.Height(WideRuinsLayout.TowerSpot.x, WideRuinsLayout.TowerSpot.y), 90f); // 사다리가 서쪽(길 쪽)을 본다
        BuildHillShrine(places);
        BuildObelisk(places);
        BuildHiddenNook(places);
        if (!WideRuinsLayout.UseCompound) // 단지는 자기 정문과 둘레 담이 있다
        {
            BuildPrecinctGate(places);
            BuildPrecinctBoundaryWall(places);
        }
        BuildSignposts(places);

        // 4) 자연물 (나무·바위·통나무·풀)
        Transform nature = new GameObject("Nature").transform;
        nature.SetParent(root, false);
        BuildNature(nature, clear, mapSeed);
        // 가장자리 능선 발치의 무너진 돌무더기 (BorderRidgeShape 시안: 곧은 벽 대신 자연 능선)
        BorderRidgeShape.BuildFootScree(nature, WideRuinsLayout.Height, WideRuinsLayout.BorderStart, WideRuinsLayout.HalfSize - 3f, m.boulderMoss, mapSeed.Stream("ruins/borderScree"));

        // 5) 보물·함정·환각 자리 (바깥 것 + 신전 구역 것을 합친다)
        List<Vector3> treasurePositions = new List<Vector3>();
        for (int i = 0; i < lootSpots.Length; i++)
        {
            treasurePositions.Add(Ground(lootSpots[i]));
        }
        treasurePositions.Add(towerTop); // 망루 꼭대기 (사다리를 올라야 한다)
        // 땅에 놓이는 보물은 여행 중 떨어뜨렸을 법한 것(동전, 주머니, 원석)만 둔다. 우상 조각은 유적 신전에서만 (2026-12-13 테스트 지적).
        LootKind[] kindCycle = { LootKind.OldCoins, LootKind.RoughGem, LootKind.ExplorerPouch, LootKind.RoughGem, LootKind.OldCoins };
        LootKind[] outerKinds = new LootKind[treasurePositions.Count];
        for (int i = 0; i < outerKinds.Length; i++)
        {
            outerKinds[i] = kindCycle[i % kindCycle.Length];
        }
        TreasurePickup[] outerTreasures = RegionContentBuilder.BuildTreasures(root, materials, treasurePositions.ToArray(), outerKinds);
        Trap[] outerTraps = WideTrapMix.Build(root, m, trapPlans, false, WideRuinsLayout.DistanceFromPaths);

        Transform[] outerFakeTraps = RegionContentBuilder.CreateSpots(root, "FakeTrapSpot", new[]
        {
            Ground(WideRuinsLayout.BesidePath(WideRuinsLayout.MainPath, 2, 0.5f, 0f)),
            Ground(WideRuinsLayout.BesidePath(WideRuinsLayout.MainPath, 7, 0.3f, 0f)),
            Ground(WideRuinsLayout.BesidePath(WideRuinsLayout.AqueductLoopBranch, 2, 0.5f, 0f)),
            Ground(WideRuinsLayout.BesidePath(WideRuinsLayout.MainPath, 12, 0.5f, 0f)),
            Ground(WideRuinsLayout.BesidePath(WideRuinsLayout.HiddenNookBranch, 1, 0.5f, 0f)),
            Ground(WideRuinsLayout.BesidePath(WideRuinsLayout.StoneCircleBranch, 1, 0.5f, 0f)),
        });
        Transform[] outerFakeTreasures = RegionContentBuilder.CreateSpots(root, "FakeTreasureSpot", new[]
        {
            Ground(WideRuinsLayout.BesidePath(WideRuinsLayout.MainPath, 1, 0.5f, 5f)),
            Ground(WideRuinsLayout.BesidePath(WideRuinsLayout.MainPath, 4, 0.5f, -6f)),
            Ground(WideRuinsLayout.BesidePath(WideRuinsLayout.MainPath, 9, 0.5f, 6f)),
            Ground(WideRuinsLayout.BesidePath(WideRuinsLayout.AqueductLoopBranch, 3, 0.5f, -5f)),
            Ground(WideRuinsLayout.BesidePath(WideRuinsLayout.HillShrineBranch, 0, 0.6f, 5f)),
            Ground(WideRuinsLayout.BesidePath(WideRuinsLayout.HiddenNookBranch, 2, 0.5f, -5f)),
        });

        RegionBuildResult region = new RegionBuildResult
        {
            style = RegionStyle.Ruins,
            root = root,
            entrance = Ground(WideRuinsLayout.StartCamp + new Vector2(0f, 3f)),
            exit = precinct.exit,               // 신전 뒷벽 문 너머 뒤뜰
            groundHeight = WideRuinsLayout.Height,
            look = precinct.look,
            traps = Concat(outerTraps, precinct.traps),
            fakeTrapSpots = Concat(outerFakeTraps, precinct.fakeTrapSpots),
            fakeTreasureSpots = Concat(outerFakeTreasures, precinct.fakeTreasureSpots),
            treasures = Concat(outerTreasures, precinct.treasures),
            treasureKinds = Concat(outerKinds, precinct.treasureKinds),
        };

        BuildBounds(root);
        AddDistanceCulling(root);

        float[] chestYaws = new float[chestSpots.Length];
        for (int i = 0; i < chestSpots.Length; i++)
        {
            chestYaws[i] = WideRuinsLayout.YawTowardPath(chestSpots[i]);
        }
        chestYaws[2] = 180f; // 언덕 사당 상자: 뚜껑 앞이 남쪽(올라오는 길 쪽)을 본다
        return new Result
        {
            region = region,
            chestPositions = chestSpots,
            chestYaws = chestYaws,
            relicPositions = relicSpots,
            relicDeliveryCenter = Ground(WideRuinsLayout.RestCamp),
            routes = Routes(),
        };
    }

    // 두 배열을 이어 붙인다 (T = 어떤 종류든 받는 "형식 자리". 함정·보물·자리 배열 모두에 쓴다)
    private static T[] Concat<T>(T[] first, T[] second)
    {
        T[] result = new T[first.Length + second.Length];
        first.CopyTo(result, 0);
        second.CopyTo(result, first.Length);
        return result;
    }

    // ------------------------------------------------------------------ 땅

    // 땅 위 점. 공식 높이를 실제 땅 메시에서 광선으로 다시 잰다 (소품·보물이 몇 cm 뜨거나 묻히지 않게).
    // 이 맵 땅 조각("Ground" 아래) 또는 신전 구역 땅("Ground")에 맞은 것만 쓴다.
    private static Vector3 Ground(Vector2 p)
    {
        Vector3 formula = new Vector3(p.x, WideRuinsLayout.Height(p.x, p.y), p.y);
        if (Physics.Raycast(formula + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 1.6f, ~0, QueryTriggerInteraction.Ignore))
        {
            Transform t = hit.collider.transform;
            if (t.name == "Ground" || (t.parent != null && t.parent.name == "Ground"))
            {
                return hit.point;
            }
        }
        return formula;
    }

    // 땅을 40m 조각으로 만든다. 신전 구역 사각형 안 칸은 비운다 (신전 구역 땅이 따로 있다).
    // 가장자리 점은 두 땅이 같은 높이 공식(RuinsRegionBuilder.LocalHeight)을 써서 틈 없이 맞물린다.
    private static void BuildGround(Transform root)
    {
        Transform ground = new GameObject("Ground").transform;
        ground.SetParent(root, false);
        float half = WideRuinsLayout.HalfSize;
        float size = WideRuinsLayout.ChunkSize;
        float step = WideRuinsLayout.GridStep;
        int chunks = Mathf.RoundToInt(half * 2f / size);
        int cells = Mathf.RoundToInt(size / step);
        // 가파른 바깥 땅(가장자리 능선)은 자연 이끼 바위. cliffRock은 이 지역에서 유적 돌벽 질감이라 능선이 쌓은 벽처럼 보였다 (테스트 지적)
        Material[] materials = { m.grass, trailMaterial, m.boulderMoss };

        for (int cz = 0; cz < chunks; cz++)
        {
            for (int cx = 0; cx < chunks; cx++)
            {
                float startX = -half + cx * size, startZ = -half + cz * size;
                // 재질 경계는 칸 모양이 아니라 구불구불한 선으로 자른다 (GroundSurfaceClip, 테스트 지적: "너무 직사각형 형태의 마감").
                // 신전 구역 땅이 덮는 칸은 비운다. UV는 4m에 한 번 (월드 기준이라 신전 구역 땅 무늬와도 이어진다)
                Mesh mesh = GroundSurfaceClip.BuildChunk("WideRuins_Ground_" + cx + "_" + cz, startX, startZ, cells, step, 3,
                    WideRuinsLayout.Height, NormalAt, SurfaceLayers, 0.25f, WideRuinsLayout.InsidePrecinct);
                if (mesh == null)
                {
                    continue; // 통째로 신전 구역 안인 조각 (지금 배치에서는 없다)
                }
                mesh = RegionMeshKit.SaveMesh(mesh);

                GameObject chunk = RegionMeshKit.Place("Chunk_" + cx + "_" + cz, ground, mesh, m.grass,
                    new Vector3(startX, 0f, startZ), Quaternion.identity, RegionMeshKit.ColliderKind.Mesh);
                chunk.GetComponent<MeshRenderer>().sharedMaterials = materials;
                NatureDecorator.MarkStatic(chunk);
            }
        }
    }

    // 0 = 풀밭, 1 = 흙길, 2 = 가파른 바위 (능선, 가장자리). 앞의 층이 먼저 이긴다.
    // 값이 0보다 크면 그 재질이고, 잡음으로 경계선이 구불거린다 (칸 모양 계단 경계를 없앤다)
    private static readonly GroundSurfaceClip.Layer[] SurfaceLayers =
    {
        new GroundSurfaceClip.Layer(2, RockField),
        new GroundSurfaceClip.Layer(1, TrailField),
    };

    // 약 44도(법선 y 0.72)보다 가파르면 바위
    private static float RockField(float x, float z)
    {
        return (0.72f - NormalAt(x, z).y) * 8f + GroundSurfaceClip.EdgeNoise(x, z, 23.1f) * 0.35f;
    }

    private static float TrailField(float x, float z)
    {
        return WideRuinsLayout.PathHalfWidth - WideRuinsLayout.DistanceFromPaths(x, z) + GroundSurfaceClip.EdgeNoise(x, z, 5.3f) * 0.6f;
    }

    private static Vector3 NormalAt(float x, float z)
    {
        const float d = 0.5f;
        float dx = WideRuinsLayout.Height(x + d, z) - WideRuinsLayout.Height(x - d, z);
        float dz = WideRuinsLayout.Height(x, z + d) - WideRuinsLayout.Height(x, z - d);
        return new Vector3(-dx, 2f * d, -dz).normalized;
    }

    // 가장자리: 능선이 막지만, 능선 꼭대기를 넘지 못하게 보이지 않는 벽도 둔다
    private static void BuildBounds(Transform root)
    {
        float edge = WideRuinsLayout.HalfSize - 1f;
        float length = WideRuinsLayout.HalfSize * 2f;
        RegionMeshKit.InvisibleWall(root, new Vector3(0f, 20f, edge), new Vector3(length, 80f, 1f));
        RegionMeshKit.InvisibleWall(root, new Vector3(0f, 20f, -edge), new Vector3(length, 80f, 1f));
        RegionMeshKit.InvisibleWall(root, new Vector3(edge, 20f, 0f), new Vector3(1f, 80f, length));
        RegionMeshKit.InvisibleWall(root, new Vector3(-edge, 20f, 0f), new Vector3(1f, 80f, length));
    }

    // ------------------------------------------------------------------ 자리

    // 보물 17곳 (+ 망루 꼭대기 1곳 = 18, 신전 구역 4곳은 따로). 막다른 길 끝, 기둥 그늘, 수로 밑, 언덕 사당.
    private static Vector2[] LootSpots()
    {
        Vector2 circle = WideRuinsLayout.StoneCircleCenter;
        return new[]
        {
            WideRuinsLayout.BesidePath(WideRuinsLayout.MainPath, 1, 0.6f, 7f),
            WideRuinsLayout.BesidePath(WideRuinsLayout.MainPath, 3, 0.5f, -8f),
            WideRuinsLayout.ArchCenter + new Vector2(5.5f, -3f),                          // 아치 문 기둥 그늘
            WideRuinsLayout.BesidePath(WideRuinsLayout.MainPath, 7, 0.75f, 6.5f),          // 기둥 길 바깥 줄 뒤
            WideRuinsLayout.BesidePath(WideRuinsLayout.MainPath, 9, 0.5f, -7f),
            // 단지 모드: 본길 끝이 단지 정문 앞(z 42)이라 길 북쪽 7m는 단지 안이 된다. 남쪽(길 바깥)으로 둔다.
            WideRuinsLayout.UseCompound ? new Vector2(24f, 30f) : WideRuinsLayout.BesidePath(WideRuinsLayout.MainPath, 12, 0.5f, 7f),
            circle + new Vector2(-1.5f, 4.2f),                                             // 돌 고리 안
            circle + new Vector2(4.5f, -3.5f),
            WideRuinsLayout.BesidePath(WideRuinsLayout.StoneCircleBranch, 1, 0.5f, 5f),
            WideRuinsLayout.NookEnd + new Vector2(-3.8f, 1.5f),                            // 숨은 공터
            WideRuinsLayout.NookEnd + new Vector2(4.2f, -2f),
            WideRuinsLayout.BesidePath(WideRuinsLayout.HiddenNookBranch, 2, 0.6f, -5f),
            WideRuinsLayout.HillShrineCenter + new Vector2(-4.5f, -3.5f),                  // 언덕 사당 밖 돌무더기 곁
            WideRuinsLayout.ObeliskSpot + new Vector2(-3.2f, -0.5f),                       // 오벨리스크 밑 (언덕 꼭대기 쪽)
            WideRuinsLayout.BesidePath(WideRuinsLayout.AqueductLoopBranch, 1, 0.5f, 4.5f), // 수로 기둥 밑
            WideRuinsLayout.BesidePath(WideRuinsLayout.AqueductLoopBranch, 4, 0.4f, -8f),
            WideRuinsLayout.BesidePath(WideRuinsLayout.HillShrineBranch, 1, 0.5f, -6f),
        };
    }

    private static void AddClearSpots(List<NatureDecorator.ClearSpot> list, Vector2[] spots, float radius)
    {
        for (int i = 0; i < spots.Length; i++)
        {
            list.Add(new NatureDecorator.ClearSpot(spots[i], radius));
        }
    }

    // 바깥 함정 13개: 보물·상자 바로 앞(길 쪽으로 1.5m), 좁은 자리(아치 문 밑, 신전 문 골짜기) (CLAUDE.md 11번: 밟을 자리에만)
    // 종류를 섞는다 (전부 가시 발판이면 "덮개만 보면 된다"로 외운다):
    //   - 이빨 덫: 보물 둘 + 숨은 공터 상자 앞. 걸린 사람이 묶인 사이 다른 사람이 보물을 챙길 수 있다.
    //   - 벽 창: 본길 곧은 구간 하나의 무너진 옛 돌벽 (유적 맵이라 돌벽이 어울린다). 발판을 밟은 사람이 아니라
    //     3.2m 앞서 걷던 사람이 창에 찔린다 → "뒤에서 일부러 밟았나?" 의심이 생긴다.
    private static List<WideTrapMix.Plan> PlanTraps(Vector2[] lootSpots, Vector2[] chestSpots)
    {
        List<WideTrapMix.Plan> plans = new List<WideTrapMix.Plan>();
        int[] guardedLoot = { 1, 2, 3, 6, 10, 13, 15 };
        for (int i = 0; i < guardedLoot.Length; i++)
        {
            int loot = guardedLoot[i];
            TrapKind kind = loot == 2 || loot == 10 ? TrapKind.JawTrap : TrapKind.SpikePlate;
            AddPlan(plans, kind, InFrontToward(lootSpots[loot], 1.5f));
        }
        AddPlan(plans, TrapKind.SpikePlate, InFrontToward(chestSpots[0], 1.9f));
        AddPlan(plans, TrapKind.JawTrap, InFrontToward(chestSpots[3], 1.9f));
        AddPlan(plans, TrapKind.SpikePlate, WideRuinsLayout.ArchCenter);                                               // 아치 문 밑 길목
        AddPlan(plans, TrapKind.SpikePlate, WideRuinsLayout.BesidePath(WideRuinsLayout.MainPath, 13, 0.55f, 0f));      // 신전 문 골짜기
        AddPlan(plans, TrapKind.SpikePlate, WideRuinsLayout.BesidePath(WideRuinsLayout.HillShrineBranch, 2, 0.3f, 0f)); // 언덕 사당 오르막 끝

        // 돌벽을 두면 안 되는 곳: 신전 구역과 그 둘레, 기둥 길·수로 기둥 줄 (기둥·들보와 겹친다)
        List<NatureDecorator.ClearSpot> structures = new List<NatureDecorator.ClearSpot>();
        for (float t = 0f; t <= 1.001f; t += 0.125f)
        {
            structures.Add(new NatureDecorator.ClearSpot(WideRuinsLayout.BesidePath(WideRuinsLayout.MainPath, 7, t, 0f), 9f));
            structures.Add(new NatureDecorator.ClearSpot(WideRuinsLayout.BesidePath(WideRuinsLayout.AqueductLoopBranch, 1, t, -7f), 7f));
        }
        WideTrapMix.SiteRules rules = new WideTrapMix.SiteRules
        {
            mapName = "넓은 유적",
            height = WideRuinsLayout.Height,
            distanceFromPaths = WideRuinsLayout.DistanceFromPaths,
            blocked = p => WideRuinsLayout.DistanceOutsidePrecinct(p.x, p.y) < 10f || InsideAny(structures, p),
            pathHalfWidth = WideRuinsLayout.PathHalfWidth,
        };
        rules.places.AddRange(new[]
        {
            WideRuinsLayout.StartCamp, WideRuinsLayout.RestCamp, WideRuinsLayout.StoneCircleCenter, WideRuinsLayout.HillShrineCenter,
            WideRuinsLayout.ObeliskSpot, WideRuinsLayout.TowerSpot, WideRuinsLayout.NookEnd, WideRuinsLayout.ArchCenter,
            WideRuinsLayout.PrecinctGate,
        });
        rules.pickups.AddRange(lootSpots);
        rules.pickups.AddRange(chestSpots);
        // 본길 곧은 구간 (아치 문 5·6, 기둥 길 7, 신전 문 골짜기 13은 뺀다)
        if (WideTrapMix.TryAddSpearWall(plans, WideRuinsLayout.MainPath, new[] { 3, 2, 4, 9, 8, 10, 1, 11, 12 }, rules))
        {
            WideTrapMix.Plan last = plans[plans.Count - 1];
            last.position = Ground(new Vector2(last.position.x, last.position.z));
            plans[plans.Count - 1] = last;
        }
        return plans;
    }

    // 함정 판 자리: 땅 조각 위 (공식이 아닌 실제 땅 메시 높이). 가시 발판은 예전처럼 제각각 돌린다.
    private static void AddPlan(List<WideTrapMix.Plan> plans, TrapKind kind, Vector2 spot)
    {
        plans.Add(new WideTrapMix.Plan(kind, Ground(spot), plans.Count * 41f));
    }

    private static bool InsideAny(List<NatureDecorator.ClearSpot> spots, Vector2 p)
    {
        for (int i = 0; i < spots.Count; i++)
        {
            if (Vector2.Distance(spots[i].center, p) < spots[i].radius)
            {
                return true;
            }
        }
        return false;
    }

    // 보물에서 가장 가까운 길 쪽으로 distance만큼 간 자리 (길에서 보물로 걸어가면 밟는 자리)
    private static Vector2 InFrontToward(Vector2 spot, float distance)
    {
        WideRuinsLayout.DistanceFromPaths(spot.x, spot.y, out Vector2 nearest);
        Vector2 toward = nearest - spot;
        return toward.sqrMagnitude < 0.01f ? spot : spot + toward.normalized * distance;
    }

    // 보호 구역 검사용 길 목록 (ProtectedZoneCheck). 본길은 신전 구역 안 계단 밑까지,
    // 오솔길은 구덩이 사당 문 앞까지 (사당 앞 약 5m가 보호 구역이 된다). 발판 돌문 너머는 퍼즐이라 걷지 않는다.
    private static List<ProtectedZoneCheck.Route> Routes()
    {
        Vector3 o = WideRuinsLayout.PrecinctOrigin;
        List<Vector2> main = new List<Vector2>(WideRuinsLayout.MainPath);
        if (WideRuinsLayout.UseCompound)
        {
            return CompoundRoutes(main);
        }
        main.Add(new Vector2(o.x + 0.5f, o.z - 6f));
        main.Add(new Vector2(o.x, o.z + 3.2f)); // 계단 바로 앞
        Vector2[] shrinePath =
        {
            new Vector2(o.x + 0.2f, o.z - 4f), new Vector2(o.x - 7f, o.z + 2f), new Vector2(o.x - 13f, o.z + 9f),
            new Vector2(o.x - 16.5f, o.z + 14.5f),
        };
        float width = WideRuinsLayout.PathHalfWidth + 0.2f;
        return new List<ProtectedZoneCheck.Route>
        {
            new ProtectedZoneCheck.Route { name = "넓은 유적 본길", points = main.ToArray(), halfWidth = width },
            new ProtectedZoneCheck.Route { name = "신전 구역 사당 오솔길", points = shrinePath, halfWidth = width },
            new ProtectedZoneCheck.Route { name = "돌 고리 갈림길", points = WideRuinsLayout.StoneCircleBranch, halfWidth = width },
            new ProtectedZoneCheck.Route { name = "수로 망루 돌아오는 길", points = WideRuinsLayout.AqueductLoopBranch, halfWidth = width },
            new ProtectedZoneCheck.Route { name = "언덕 사당 갈림길", points = WideRuinsLayout.HillShrineBranch, halfWidth = width },
            new ProtectedZoneCheck.Route { name = "숨은 공터 갈림길", points = WideRuinsLayout.HiddenNookBranch, halfWidth = width },
        };
    }

    // 단지 모드의 보호 구역 길: 본길(정문 앞까지)에 이어 정문 → 앞마당 → 전실 → 돌판 문 앞까지.
    // 돌판 문 너머는 퍼즐이라 걷지 않는다. 지하 사당·서고는 퍼즐을 풀어야 가는 곳이라 넣지 않는다.
    private static List<ProtectedZoneCheck.Route> CompoundRoutes(List<Vector2> main)
    {
        Vector3 o = WideRuinsLayout.PrecinctOrigin;
        main.Add(new Vector2(o.x, o.z + 8f));   // 정문 안 앞마당
        main.Add(new Vector2(o.x, o.z + 17f));  // 전실 문 앞
        main.Add(new Vector2(o.x, o.z + 30f));  // 전실 안, 돌판 문(z 40) 앞
        float width = WideRuinsLayout.PathHalfWidth + 0.2f;
        return new List<ProtectedZoneCheck.Route>
        {
            new ProtectedZoneCheck.Route { name = "넓은 유적 본길", points = main.ToArray(), halfWidth = width },
            new ProtectedZoneCheck.Route { name = "돌 고리 갈림길", points = WideRuinsLayout.StoneCircleBranch, halfWidth = width },
            new ProtectedZoneCheck.Route { name = "수로 망루 돌아오는 길", points = WideRuinsLayout.AqueductLoopBranch, halfWidth = width },
            new ProtectedZoneCheck.Route { name = "언덕 사당 갈림길", points = WideRuinsLayout.HillShrineBranch, halfWidth = width },
            new ProtectedZoneCheck.Route { name = "숨은 공터 갈림길", points = WideRuinsLayout.HiddenNookBranch, halfWidth = width },
        };
    }

    // ------------------------------------------------------------------ 자연

    private static void BuildNature(Transform nature, List<NatureDecorator.ClearSpot> clear, MapSeed mapSeed)
    {
        NatureDecorator.Site site = new NatureDecorator.Site
        {
            halfSize = WideRuinsLayout.HalfSize,
            height = WideRuinsLayout.Height,
            distanceFromPath = WideRuinsLayout.DistanceFromPaths,
            pathHalfWidth = WideRuinsLayout.PathHalfWidth,
            // 신전 구역과 그 둘레 능선(신전 구역 안 나무는 RuinsRegionBuilder가 심는다), 가장자리 능선에는 놓지 않는다
            blocked = (p, margin) =>
                WideRuinsLayout.DistanceOutsidePrecinct(p.x, p.y) < 18f + margin
                || Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) > WideRuinsLayout.BorderStart - 2f,
            lowestGrassHeight = -100f,
            maxRockSlope = 0.35f, // 약 19도 넘는 비탈에는 바위·통나무를 두지 않는다
        };
        site.paths.AddRange(WideRuinsLayout.AllPaths);

        // 숲 덩어리: 숲속 유적이라 협곡보다 빽빽하다. 언덕 둘레에 많이, 나머지는 여기저기
        System.Random random = mapSeed.Stream("ruins/groves");
        List<Vector2> groves = new List<Vector2>();
        for (int i = 0; i < WideRuinsLayout.Hills.Length; i++)
        {
            Vector4 hill = WideRuinsLayout.Hills[i];
            for (int k = 0; k < 3; k++)
            {
                float angle = Range(random, 0f, Mathf.PI * 2f);
                float distance = Range(random, 0f, hill.z * 0.8f);
                groves.Add(new Vector2(hill.x + Mathf.Cos(angle) * distance, hill.y + Mathf.Sin(angle) * distance));
            }
        }
        // 맵이 넓어진 만큼(단지 모드 360m) 숲 덩어리도 더 뿌린다. 단지 터는 blocked가 막아 준다.
        float groveRange = WideRuinsLayout.BorderStart - 6f;
        int groveCount = WideRuinsLayout.UseCompound ? 70 : 44;
        for (int i = 0; i < groveCount; i++)
        {
            groves.Add(new Vector2(Range(random, -groveRange, groveRange), Range(random, -groveRange, groveRange)));
        }

        // 바위 무더기: 신전 구역 능선 발치(무너져 내린 바위)와 흩어서
        random = mapSeed.Stream("ruins/rocks");
        List<Vector2> rockClusters = new List<Vector2>();
        Rect precinct = WideRuinsLayout.PrecinctRect;
        for (int i = 0; i < 16; i++)
        {
            // 능선 바깥 발치 (사각형에서 19~23m)
            float t = Range(random, 0f, 1f);
            Vector2 edge = i % 3 == 0 ? new Vector2(precinct.xMin - Range(random, 19f, 23f), Mathf.Lerp(precinct.yMin, precinct.yMax, t))
                         : i % 3 == 1 ? new Vector2(precinct.xMax + Range(random, 19f, 23f), Mathf.Lerp(precinct.yMin, precinct.yMax, t))
                         : new Vector2(Mathf.Lerp(precinct.xMin - 20f, precinct.xMax + 20f, t), precinct.yMin - Range(random, 19f, 23f));
            rockClusters.Add(edge);
        }
        for (int i = 0; i < 46; i++)
        {
            rockClusters.Add(new Vector2(Range(random, -118f, 118f), Range(random, -118f, 118f)));
        }

        random = mapSeed.Stream("ruins/logs");
        List<Vector2> logs = new List<Vector2>();
        for (int i = 0; i < 18; i++)
        {
            logs.Add(new Vector2(Range(random, -116f, 116f), Range(random, -116f, 116f)));
        }

        NatureDecorator decorator = new NatureDecorator(m, clear, site, mapSeed.StreamSeed("ruins/nature"));
        decorator.BuildCustom(nature, groves.ToArray(), 8f, new Vector2Int(6, 11), 0.5f, rockClusters.ToArray(), logs.ToArray());
    }

    private static float Range(System.Random random, float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }

    // 나무·바위마다 LODGroup: 화면에서 아주 작아지면 그리지 않는다 (먼 숲은 안개에 묻혀 어차피 잘 안 보인다)
    private static void AddDistanceCulling(Transform root)
    {
        Transform nature = root.Find("Nature");
        int count = 0;
        foreach (string groupName in new[] { "Trees", "Rocks" })
        {
            Transform group = nature.Find(groupName);
            if (group == null)
            {
                continue;
            }
            for (int i = 0; i < group.childCount; i++)
            {
                Transform item = group.GetChild(i);
                Renderer[] renderers = item.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0)
                {
                    continue;
                }
                LODGroup lod = item.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(groupName == "Trees" ? 0.012f : 0.02f, renderers) });
                lod.RecalculateBounds();
                count++;
            }
        }
        Debug.Log("[넓은 유적] 거리 숨김(LODGroup) " + count + "개");
    }

    // ------------------------------------------------------------------ 유적 조각 (돌 기둥, 받침, 들보)

    // 서 있는 기둥 하나: 홈 파인 가는 기둥(밑동은 모래에 묻힘) + 온전하면 머리 방석과 네모 판.
    // 부러진 기둥(broken)은 윗면이 비스듬히 깨져 있고, 곁에 홈 파인 토막 둘이 눕혀진다. 돌아오는 값 = 기둥 맨 위 높이(월드 y).
    // 왜 바꿨나: 테스트 지적(2026-12-13) "기둥이 밋밋한 원통에 네모 받침·네모 머리라 너무 사각형". 승인받은 시안 2안(홈 기둥, 깨진 윗면, 모래 둔덕)을 따른다.
    // 이름을 "RuinPart"로 시작해서 겹침 검사가 일부러 맞닿게 쌓은 돌로 본다 (OverlapCheck.IsStackPart).
    private static float BuildColumn(Transform parent, Vector2 at, float height, bool broken, int seed)
    {
        const float BottomRadius = 0.58f;
        const float TopRadius = 0.46f;
        const float CushionHeight = 0.28f;
        const float AbacusThickness = 0.2f;
        Transform column = new GameObject("RuinColumn").transform;
        column.SetParent(parent, false);
        float groundY = LowestGround(at, 0.75f);
        // 밑동이 모래에 묻히는 깊이: 부러진 기둥은 더 깊이 가라앉아 오래된 느낌 (0.3~0.6m)
        float buried = broken ? 0.3f + (seed % 3) * 0.15f : 0.3f;
        float top = groundY + 0.36f + height;   // 예전과 같은 "기둥 맨 위" 기준 (아래 구조물 높이가 그대로 맞는다)
        float bottomY = groundY - buried;
        float yaw = seed * 37f;
        string meshName = "Ruin_ColShaft_" + (broken ? "b" : "s") + seed + "_" + Mathf.RoundToInt(height * 100f);
        Mesh shaft = broken
            ? RuinPillarMeshes.FlutedColumn(meshName, BottomRadius, TopRadius, top - bottomY, 0.02f, seed, 0.55f + (seed % 3) * 0.2f, seed * 1.3f)
            : RuinPillarMeshes.FlutedColumn(meshName, BottomRadius, TopRadius, top - bottomY, 0.02f, seed);
        RegionMeshKit.Place("RuinPart_Shaft", column, shaft, m.cliffRock, new Vector3(at.x, bottomY, at.y),
            Quaternion.Euler(0f, yaw, 0f), RegionMeshKit.ColliderKind.Box);
        // 밑동 둘레 모래 둔덕 (접지 표시)
        Mesh mound = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.12f, 40 + seed);
        GameObject sand = RegionMeshKit.Place("RuinPart_ColumnSand", column, mound, m.boulderMoss, new Vector3(at.x, groundY - 0.05f, at.y),
            Quaternion.Euler(0f, yaw, 0f), RegionMeshKit.ColliderKind.None, false);
        sand.transform.localScale = new Vector3(1.25f, 0.26f, 1.25f);
        if (!broken)
        {
            Mesh cushion = RuinPillarMeshes.Capital("Ruin_ColCushion", TopRadius, TopRadius * 1.55f, CushionHeight, 0.02f, 3);
            Mesh abacus = RuinPillarMeshes.ChippedBlock("Ruin_ColAbacus", new Vector3(TopRadius * 3.2f, AbacusThickness, TopRadius * 3.2f), 0.012f, 0f, 0f, 4);
            RegionMeshKit.Place("RuinPart_Cushion", column, cushion, m.boulder, new Vector3(at.x, top - 0.04f, at.y),
                Quaternion.Euler(0f, yaw, 0f), RegionMeshKit.ColliderKind.Box);
            float capTop = top - 0.04f + CushionHeight - 0.02f + AbacusThickness;
            RegionMeshKit.Place("RuinPart_Cap", column, abacus, m.boulder, new Vector3(at.x, capTop - AbacusThickness * 0.5f, at.y),
                Quaternion.Euler(0f, yaw + 20f, 0f), RegionMeshKit.ColliderKind.Box);
            return capTop;
        }
        // 떨어진 토막: 기둥 곁 땅에 눕는다 (반지름만큼 올려 바닥에 닿게, 기준점이 밑면이라 가운데로 옮긴다)
        Mesh drum = RuinPillarMeshes.FlutedColumn("Ruin_ColDrum", 0.46f, 0.45f, 0.75f, 0.02f, 9);
        System.Random random = new System.Random(seed * 131 + 7);
        for (int d = 0; d < 2; d++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            Vector2 p = at + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (1.5f + d * 0.95f);
            if (WideRuinsLayout.DistanceFromPaths(p.x, p.y) < WideRuinsLayout.PathHalfWidth + 0.8f)
            {
                p = at + (at - p).normalized * (1.5f + d * 0.95f); // 길 쪽으로 떨어졌으면 반대쪽으로
            }
            Quaternion lying = Quaternion.Euler(0f, (float)random.NextDouble() * 180f, 90f);
            Vector3 axis = lying * Vector3.up;
            Vector3 center = Ground(p) + Vector3.up * 0.34f; // 반쯤 모래에 묻혀 앉는다
            RegionMeshKit.Place("RuinPart_FallenDrum", column, drum, m.cliffRock, center - axis * 0.375f, lying, RegionMeshKit.ColliderKind.Box);
        }
        return top;
    }

    // 둥근 자리(반지름 radius) 둘레에서 가장 낮은 땅 높이: 받침·벽을 여기서부터 세우면 비탈 아래쪽이 뜨지 않는다
    private static float LowestGround(Vector2 at, float radius)
    {
        float lowest = WideRuinsLayout.Height(at.x, at.y);
        for (int k = 0; k < 8; k++)
        {
            float angle = k * Mathf.PI * 0.25f;
            lowest = Mathf.Min(lowest, WideRuinsLayout.Height(at.x + Mathf.Cos(angle) * radius, at.y + Mathf.Sin(angle) * radius));
        }
        return lowest;
    }

    // 둥근 자리 둘레에서 가장 높은 땅 높이
    private static float HighestGround(Vector2 at, float radius)
    {
        float highest = WideRuinsLayout.Height(at.x, at.y);
        for (int k = 0; k < 8; k++)
        {
            float angle = k * Mathf.PI * 0.25f;
            highest = Mathf.Max(highest, WideRuinsLayout.Height(at.x + Mathf.Cos(angle) * radius, at.y + Mathf.Sin(angle) * radius));
        }
        return highest;
    }

    // 두 점 사이를 잇는 돌 들보 (기울어진 방향 그대로). 아치·수로 위에 얹는다.
    private static void BuildBeam(Transform parent, Vector3 from, Vector3 to, float width, float thickness)
    {
        Vector3 span = to - from;
        Vector3 flat = new Vector3(span.x, 0f, span.z);
        // 깨진 모서리·닳은 표면의 돌 들보 (네모 상자는 너무 각져 보인다는 지적). 이름에 크기를 넣어 같은 크기는 같은 파일을 쓴다.
        float length = flat.magnitude + 1.2f;
        Mesh beam = RuinPillarMeshes.ChippedBlock("Ruin_Beam_" + Mathf.RoundToInt(width * 100f) + "_" + Mathf.RoundToInt(thickness * 100f) + "_" + Mathf.RoundToInt(length * 100f),
            new Vector3(width, thickness, length), 0.015f, 0f, 0f, 8);
        RegionMeshKit.Place("RuinPart_Beam", parent, beam, m.boulder, (from + to) * 0.5f + Vector3.up * thickness * 0.5f,
            Quaternion.LookRotation(flat.normalized, Vector3.up), RegionMeshKit.ColliderKind.Box);
    }

    // 무너진 돌덩이 무더기 (깎은 돌 조각). 길에서 1m 넘게 떨어진 자리만.
    private static void BuildMasonryPile(Transform parent, Vector2 at, int count, int seed)
    {
        System.Random random = new System.Random(seed);
        for (int i = 0; i < count; i++)
        {
            Vector2 p = at + new Vector2(Range(random, -1.4f, 1.4f), Range(random, -1.4f, 1.4f));
            if (WideRuinsLayout.DistanceFromPaths(p.x, p.y) < WideRuinsLayout.PathHalfWidth + 1f)
            {
                continue;
            }
            GameObject piece = RegionMeshKit.Place("RuinPart_Masonry", parent, PropMeshKit.MasonryRubble(seed % 4 + i % 3), m.cliffRock,
                Ground(p) - Vector3.up * 0.08f, Quaternion.Euler(Range(random, -8f, 8f), Range(random, 0f, 360f), Range(random, -8f, 8f)),
                RegionMeshKit.ColliderKind.Box);
            piece.transform.localScale = Vector3.one * Range(random, 0.8f, 1.3f);
        }
    }

    // ------------------------------------------------------------------ 장소

    // 무너진 아치 문: 본길을 가로지르는 옛 성문. 홈 파인 가는 기둥 둘이 같은 높이로 서고, 들보가 두 기둥 머리 위에 걸쳐 놓였다.
    // 왜 이렇게: 테스트 지적(2026-12-13) "네모 조약돌 기둥 + 납작한 들보가 너무 사각형이다", 그리고 시안 1안은
    //   "들보가 한쪽 기둥에만 걸쳐 물리적으로 버틸 수 없다"는 지적을 받았다. 그래서 들보는 반드시 두 기둥 머리 위에 걸친다.
    //   깨진 모습은 들보 한쪽 윗모서리가 떨어져 나간 것과, 바닥에 반쯤 묻힌 떨어진 들보 조각·돌덩이로 보인다.
    // 치수: 기둥 몸통 5.3m(밑 0.78 → 위 0.58m 반지름, 밑동 0.35m는 모래에 묻힘). 기둥 사이 안쪽 폭 약 4.6m, 들보 밑은 땅에서 5.4m.
    private static void BuildArchGate(Transform places)
    {
        const float PillarHeight = 5.3f;        // 몸통 높이 (m)
        const float BottomRadius = 0.78f;
        const float TopRadius = 0.58f;
        const float BuriedDepth = 0.35f;        // 밑동이 모래에 묻히는 깊이
        const float CushionHeight = 0.28f;      // 머리 방석 높이
        const float AbacusThickness = 0.2f;     // 머리 위 네모 판 두께
        const float LintelWidth = 1.3f;         // 들보 폭 (기둥 머리 판 안에 들어온다)
        const float LintelThickness = 0.8f;
        const float PillarOffset = 3.1f;        // 길 가운데에서 기둥까지 옆 거리

        Vector2 center = WideRuinsLayout.ArchCenter;
        Vector2 a = WideRuinsLayout.MainPath[5], b = WideRuinsLayout.MainPath[6];
        Vector2 direction = (b - a).normalized;
        Vector2 across = new Vector2(direction.y, -direction.x);
        Transform gate = new GameObject("ArchGate").transform;
        gate.SetParent(places, false);

        // 두 기둥의 머리 높이를 같게 맞춘다: 비탈 때문에 땅이 더 높은 쪽 기둥 기준으로, 낮은 쪽 몸통을 그만큼 더 길게 만든다.
        // (들보가 양쪽 머리 판에 평평하게 얹히려면 두 머리 높이가 같아야 한다)
        Vector2[] feet = { center - across * PillarOffset, center + across * PillarOffset };
        float[] groundY = { LowestGround(feet[0], 1f), LowestGround(feet[1], 1f) };
        float columnTop = Mathf.Max(groundY[0], groundY[1]) + PillarHeight - BuriedDepth;
        Mesh cushion = RuinPillarMeshes.Capital("Ruin_GateCushion", TopRadius * 1.0f, TopRadius * 1.55f, CushionHeight, 0.02f, 3);
        Mesh abacus = RuinPillarMeshes.ChippedBlock("Ruin_GateAbacus", new Vector3(TopRadius * 3.2f, AbacusThickness, TopRadius * 3.2f), 0.012f, 0f, 0f, 4);
        for (int side = 0; side < 2; side++)
        {
            float bottomY = groundY[side] - BuriedDepth;
            float height = columnTop - bottomY;
            Mesh shaft = RuinPillarMeshes.FlutedColumn("Ruin_GateShaft_" + side, BottomRadius, TopRadius, height, 0.025f, 10 + side);
            Vector3 foot = new Vector3(feet[side].x, bottomY, feet[side].y);
            float yaw = side * 40f; // 두 기둥 홈의 방향이 똑같아 보이지 않게
            RegionMeshKit.Place("RuinPart_GateShaft", gate, shaft, m.cliffRock, foot, Quaternion.Euler(0f, yaw, 0f), RegionMeshKit.ColliderKind.Box);
            RegionMeshKit.Place("RuinPart_GateCushion", gate, cushion, m.boulder, new Vector3(foot.x, columnTop - 0.04f, foot.z),
                Quaternion.Euler(0f, yaw, 0f), RegionMeshKit.ColliderKind.Box);
            // 머리 위 네모 판: 길 방향과 나란히 (들보가 가로로 얹힌다)
            RegionMeshKit.Place("RuinPart_GateAbacus", gate, abacus, m.boulder,
                new Vector3(foot.x, columnTop - 0.04f + CushionHeight - 0.02f + AbacusThickness * 0.5f, foot.z),
                Quaternion.Euler(0f, Mathf.Atan2(across.x, across.y) * Mathf.Rad2Deg, 0f), RegionMeshKit.ColliderKind.Box);
            // 밑동 둘레에 모래가 쌓인 둔덕 (땅에 박힌 느낌, 접지 표시)
            Mesh mound = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.12f, 31 + side);
            GameObject sand = RegionMeshKit.Place("RuinPart_GateSand", gate, mound, m.boulderMoss,
                new Vector3(foot.x, groundY[side] - 0.05f, foot.z), Quaternion.Euler(0f, yaw, 0f), RegionMeshKit.ColliderKind.None, false);
            sand.transform.localScale = new Vector3(1.5f, 0.28f, 1.5f);
        }

        // 들보: 두 머리 판에 걸쳐 놓인다. 길이 = 기둥 사이 + 양쪽 1.6m씩. 한쪽(+across) 끝 윗모서리가 깨져 나갔다.
        float lintelLength = PillarOffset * 2f + 3.2f;
        float lintelBottom = columnTop - 0.04f + CushionHeight - 0.02f + AbacusThickness;
        Mesh lintel = RuinPillarMeshes.ChippedBlock("Ruin_GateLintel", new Vector3(LintelWidth, LintelThickness, lintelLength), 0.02f, 0.9f, 0.4f, 5);
        Vector2 middle = center;
        RegionMeshKit.Place("RuinPart_GateLintel", gate, lintel, m.cliffRock,
            new Vector3(middle.x, lintelBottom + LintelThickness * 0.5f, middle.y),
            Quaternion.LookRotation(new Vector3(across.x, 0f, across.y), Vector3.up), RegionMeshKit.ColliderKind.Box);

        // 예전에 떨어진 들보 조각: 길 밖 땅에 납작하게 누웠고 아래 절반은 모래에 묻혔다 (공중에 얹히지 않는다)
        Mesh fallen = RuinPillarMeshes.ChippedBlock("Ruin_GateFallenLintel", new Vector3(LintelWidth, LintelThickness, 2.6f), 0.02f, 0.5f, 0.3f, 6);
        Vector2 fallenSpot = center + across * (PillarOffset + 3.2f) + direction * 1.6f;
        Vector3 fallenAt = Ground(fallenSpot);
        float lowest = LowestGround(fallenSpot, 1.2f);
        RegionMeshKit.Place("RuinPart_GateFallenLintel", gate, fallen, m.cliffRock, new Vector3(fallenAt.x, lowest + LintelThickness * 0.5f - 0.3f, fallenAt.z),
            Quaternion.Euler(0f, 30f, 0f), RegionMeshKit.ColliderKind.Box);
        Mesh fallenSmall = RuinPillarMeshes.ChippedBlock("Ruin_GateFallenChunk", new Vector3(1.0f, 0.55f, 1.4f), 0.02f, 0f, 0f, 7);
        Vector2 chunkSpot = center - across * (PillarOffset + 3.0f) - direction * 1.2f;
        float chunkGround = LowestGround(chunkSpot, 0.9f);
        RegionMeshKit.Place("RuinPart_GateFallenChunk", gate, fallenSmall, m.cliffRock, new Vector3(chunkSpot.x, chunkGround + 0.275f - 0.15f, chunkSpot.y),
            Quaternion.Euler(0f, -50f, 0f), RegionMeshKit.ColliderKind.Box);
        BuildMasonryPile(gate, center + across * (PillarOffset + 1.8f) - direction * 2.2f, 4, 61);
        NatureDecorator.MarkStatic(gate.gameObject);
    }

    // 기둥 길: 본길 (-4,-14) → (28,-4) 양옆에 6m 간격으로 선 기둥 두 줄 (절반은 부러졌다)
    private static void BuildColumnAvenue(Transform places)
    {
        Transform avenue = new GameObject("ColumnAvenue").transform;
        avenue.SetParent(places, false);
        Vector2 a = WideRuinsLayout.MainPath[7], b = WideRuinsLayout.MainPath[8];
        float length = Vector2.Distance(a, b);
        int k = 0;
        for (float along = 4f; along < length - 3f; along += 6f)
        {
            float t = along / length;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 at = WideRuinsLayout.BesidePath(WideRuinsLayout.MainPath, 7, t, side * 3.8f);
                bool broken = (k * 7 + side) % 3 != 0;
                float height = broken ? 1.4f + (k % 3) * 0.9f : 5f;
                BuildColumn(avenue, at, height, broken, k * 2 + (side > 0 ? 1 : 0));
                k++;
            }
        }
        NatureDecorator.MarkStatic(avenue.gameObject);
    }

    // 수로 기둥 줄: 돌아오는 길 (62,-20) → (92,-8) 북쪽 7m에 기둥 일곱, 몇 쌍 위에 들보(옛 물길)가 남았다
    private static void BuildAqueduct(Transform places)
    {
        Transform aqueduct = new GameObject("Aqueduct").transform;
        aqueduct.SetParent(places, false);
        float[] tops = new float[7];
        Vector2[] feet = new Vector2[7];
        bool[] broken = { false, false, true, false, false, true, false };
        for (int i = 0; i < 7; i++)
        {
            feet[i] = WideRuinsLayout.BesidePath(WideRuinsLayout.AqueductLoopBranch, 1, 0.08f + i * 0.14f, -7f);
            tops[i] = BuildColumn(aqueduct, feet[i], broken[i] ? 2.2f : 5.6f, broken[i], 20 + i);
        }
        // 들보: 온전한 이웃 기둥 사이에만 (부러진 기둥 위에는 없다 = 무너진 구간)
        for (int i = 0; i < 6; i++)
        {
            if (!broken[i] && !broken[i + 1])
            {
                float y = Mathf.Max(tops[i], tops[i + 1]);
                BuildBeam(aqueduct, new Vector3(feet[i].x, y, feet[i].y), new Vector3(feet[i + 1].x, y, feet[i + 1].y), 1.1f, 0.7f);
            }
        }
        BuildMasonryPile(aqueduct, (feet[2] + feet[3]) * 0.5f + new Vector2(0f, 1.2f), 5, 71);
        BuildMasonryPile(aqueduct, (feet[5] + feet[6]) * 0.5f + new Vector2(0f, 1.2f), 4, 72);
        NatureDecorator.MarkStatic(aqueduct.gameObject);
    }

    // 돌 고리: 키 2~3.4m 선돌 열 개가 둥글게 선 옛 제단 (서쪽 막다른 길 끝). 둘은 쓰러졌다. 가운데에 무너진 제단 돌.
    private static void BuildStoneCircle(Transform places)
    {
        Vector2 center = WideRuinsLayout.StoneCircleCenter;
        Transform ring = new GameObject("StoneCircle").transform;
        ring.SetParent(places, false);
        Mesh menhir = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_A", 1, 0.16f, 21);
        System.Random random = new System.Random(81);
        Vector2 toPath = (WideRuinsLayout.StoneCircleBranch[WideRuinsLayout.StoneCircleBranch.Length - 1] - center).normalized;
        for (int i = 0; i < 10; i++)
        {
            float angle = i / 10f * Mathf.PI * 2f + 0.15f;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            if (Vector2.Dot(dir, toPath) > 0.92f)
            {
                continue; // 들어오는 길 쪽은 비운다 (고리의 입구)
            }
            Vector2 at = center + dir * WideRuinsLayout.StoneCircleRadius;
            float tall = Range(random, 1.0f, 1.7f);  // 메시 반지름 1 기준 반높이
            bool fallen = i == 3 || i == 7;
            GameObject stone;
            if (fallen)
            {
                // 쓰러진 선돌: 고리 바깥쪽으로 누워 반쯤 땅에 묻혔다
                Vector3 p = Ground(at + dir * 1.3f) + Vector3.up * 0.25f;
                stone = RegionMeshKit.Place("RuinPart_Menhir", ring, menhir, m.boulderMoss, p,
                    Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y)) * Quaternion.Euler(90f, 0f, 0f), RegionMeshKit.ColliderKind.None);
                stone.transform.localScale = new Vector3(0.55f, tall, 0.4f);
            }
            else
            {
                // 선돌: 밑 0.5m는 땅에 묻힌다. 고리 가운데 쪽으로 조금 기운다
                float groundY = LowestGround(at, 0.6f);
                stone = RegionMeshKit.Place("RuinPart_Menhir", ring, menhir, m.boulderMoss, new Vector3(at.x, groundY + tall - 0.5f, at.y),
                    Quaternion.LookRotation(new Vector3(-dir.x, 0f, -dir.y)) * Quaternion.Euler(Range(random, -4f, 6f), 0f, Range(random, -3f, 3f)),
                    RegionMeshKit.ColliderKind.None);
                stone.transform.localScale = new Vector3(0.6f, tall, 0.42f);
            }
            NatureDecorator.AddSolidCollider(stone);
        }
        // 가운데 제단: 두 동강 난 넓적한 돌판 (한쪽이 내려앉았다)
        float altarY = LowestGround(center, 1.4f);
        RegionMeshKit.Place("RuinPart_Altar", ring, RuinPillarMeshes.ChippedBlock("Ruin_AltarA", new Vector3(1.4f, 0.75f, 1.3f), 0.02f, 0.5f, 0.25f, 61), m.boulder,
            new Vector3(center.x - 0.72f, altarY + 0.2f, center.y), Quaternion.Euler(0f, 12f, 0f), RegionMeshKit.ColliderKind.Box);
        RegionMeshKit.Place("RuinPart_Altar", ring, RuinPillarMeshes.ChippedBlock("Ruin_AltarB", new Vector3(1.3f, 0.75f, 1.3f), 0.02f, 0.4f, 0.2f, 62), m.boulder,
            new Vector3(center.x + 0.78f, altarY + 0.05f, center.y + 0.1f), Quaternion.Euler(0f, 18f, -9f), RegionMeshKit.ColliderKind.Box);
        NatureDecorator.MarkStatic(ring.gameObject);
    }

    // 언덕 사당: 언덕 꼭대기 돌바닥 위 네 귀퉁이 기둥 + 두 변에만 남은 들보. 사방이 열려 있어 안이 잘 보인다.
    // 큰 보물상자가 가운데 놓인다 (기둥 사이 폭 4.6m, 들보 밑 3.6m: 대원이 서서 상자를 연다).
    private static void BuildHillShrine(Transform places)
    {
        Vector2 center = WideRuinsLayout.HillShrineCenter;
        Transform shrine = new GameObject("HillShrine").transform;
        shrine.SetParent(places, false);
        // 돌바닥 윗면 = 땅 높이 + 3cm (상자는 땅 높이 공식으로 놓이므로 바닥을 높이면 상자가 묻힌다). 땅은 평평한 자리라 턱이 거의 없다
        float floorTop = WideRuinsLayout.Height(center.x, center.y) + 0.03f;
        float floorBottom = LowestGround(center, 4.5f) - 0.5f;
        RegionMeshKit.Block("RuinPart_ShrineFloor", shrine, new Vector3(center.x - 3.6f, floorBottom, center.y - 3.6f),
            new Vector3(center.x + 3.6f, floorTop, center.y + 3.6f), m.path);
        Vector2[] corners = { new Vector2(-2.9f, -2.9f), new Vector2(2.9f, -2.9f), new Vector2(2.9f, 2.9f), new Vector2(-2.9f, 2.9f) };
        float[] tops = new float[4];
        for (int i = 0; i < 4; i++)
        {
            Vector2 at = center + corners[i];
            bool broken = i == 1; // 남동쪽 기둥은 부러졌다
            Mesh shaft = RegionMeshKit.Cylinder(0.38f, 0.34f, broken ? 1.8f : 3.6f, 16);
            RegionMeshKit.Place("RuinPart_ShrineColumn", shrine, shaft, m.cliffRock, new Vector3(at.x, floorTop - 0.02f, at.y),
                Quaternion.Euler(0f, i * 40f, 0f), RegionMeshKit.ColliderKind.Box);
            tops[i] = floorTop + (broken ? 1.8f : 3.6f);
        }
        // 들보: 북쪽 변(3-2)과 서쪽 변(0-3)만 남았다
        BuildBeam(shrine, new Vector3(center.x + corners[3].x, tops[3], center.y + corners[3].y),
            new Vector3(center.x + corners[2].x, tops[2], center.y + corners[2].y), 0.9f, 0.6f);
        BuildBeam(shrine, new Vector3(center.x + corners[0].x, tops[0], center.y + corners[0].y),
            new Vector3(center.x + corners[3].x, tops[3], center.y + corners[3].y), 0.9f, 0.6f);
        // 무너진 동쪽 들보 조각은 사당 밖 땅에
        BuildMasonryPile(shrine, center + new Vector2(5.4f, -2.4f), 4, 91);
        NatureDecorator.MarkStatic(shrine.gameObject);
    }

    // 오벨리스크: 높이 약 11m의 네모 뿔 돌기둥. 맵 여러 곳에서 숲 위로 보이는 길잡이 (CLAUDE.md 11번: 랜드마크)
    private static void BuildObelisk(Transform places)
    {
        Vector2 spot = WideRuinsLayout.ObeliskSpot;
        Transform obelisk = new GameObject("Obelisk").transform;
        obelisk.SetParent(places, false);
        // 언덕 비탈에 서 있어서, 받침 윗면은 가장 높은 땅보다 0.4m 위, 밑은 가장 낮은 땅보다 0.6m 아래 (위쪽이 묻히지 않고 아래쪽이 뜨지 않게)
        float groundY = HighestGround(spot, 2.1f) + 0.4f - 0.9f;
        // 받침: 깨진 모서리의 돌덩이 (네모 상자 대신)
        float plinthBottom = LowestGround(spot, 2.1f) - 0.6f, plinthTop = groundY + 0.9f;
        RegionMeshKit.Place("RuinPart_ObeliskPlinth", obelisk,
            RuinPillarMeshes.ChippedBlock("Ruin_ObeliskPlinth", new Vector3(3f, plinthTop - plinthBottom, 3f), 0.025f, 0.6f, 0.3f, 63), m.boulder,
            new Vector3(spot.x, (plinthBottom + plinthTop) * 0.5f, spot.y), Quaternion.identity, RegionMeshKit.ColliderKind.Box);
        // 네모 뿔 = 변이 4개인 원기둥. 45도 돌려 모서리가 아니라 면이 앞을 보게
        Mesh shaft = RegionMeshKit.Cylinder(1.25f, 0.75f, 9.5f, 4);
        RegionMeshKit.Place("RuinPart_ObeliskShaft", obelisk, shaft, m.cliffRock, new Vector3(spot.x, groundY + 0.88f, spot.y),
            Quaternion.Euler(0f, 45f, 0f), RegionMeshKit.ColliderKind.Box);
        Mesh tip = RegionMeshKit.Cylinder(0.75f, 0.03f, 1.3f, 4);
        RegionMeshKit.Place("RuinPart_ObeliskTip", obelisk, tip, m.boulder, new Vector3(spot.x, groundY + 0.88f + 9.48f, spot.y),
            Quaternion.Euler(0f, 45f, 0f), RegionMeshKit.ColliderKind.None);
        NatureDecorator.MarkStatic(obelisk.gameObject);
    }

    // 숨은 공터: 쓰러진 큰 기둥 셋과 무너진 벽 토막 사이 (북서쪽 막다른 길 끝). 숲에 가려 길에서 안 보인다.
    private static void BuildHiddenNook(Transform places)
    {
        Vector2 end = WideRuinsLayout.NookEnd;
        Transform nook = new GameObject("HiddenNook").transform;
        nook.SetParent(places, false);
        Vector2[] fallen = { new Vector2(-5.5f, 4.5f), new Vector2(6f, 1f), new Vector2(-1f, 7.5f) };
        float[] yaws = { 30f, 105f, 80f };
        for (int i = 0; i < fallen.Length; i++)
        {
            // 누운 기둥: 길이 5m, 반지름 0.45m. 반쯤 땅에 묻힌다 (가운데 높이 = 땅 + 0.28m)
            Vector2 at = end + fallen[i];
            Quaternion lying = Quaternion.Euler(0f, yaws[i], 90f);
            Vector3 axis = lying * Vector3.up;
            Mesh shaft = RegionMeshKit.Cylinder(0.46f, 0.42f, 5f, 18);
            RegionMeshKit.Place("RuinPart_FallenColumn", nook, shaft, m.cliffRock, Ground(at) + Vector3.up * 0.28f - axis * 2.5f, lying,
                RegionMeshKit.ColliderKind.Box);
        }
        // 무너진 벽 토막: 공터 북쪽에 L자로 (높이가 들쭉날쭉)
        float baseY = LowestGround(end + new Vector2(0f, 9.5f), 4f) - 0.4f;
        float[] heights = { 2.6f, 3.1f, 2.2f, 1.4f, 0.8f };
        for (int i = 0; i < heights.Length; i++)
        {
            float x0 = end.x - 4f + i * 1.6f;
            float top = WideRuinsLayout.Height(x0 + 0.8f, end.y + 9.5f) + heights[i];
            RegionMeshKit.Block("RuinPart_Wall", nook, new Vector3(x0, baseY, end.y + 9f), new Vector3(x0 + 1.6f, top, end.y + 10.1f), m.cliffRock);
        }
        BuildMasonryPile(nook, end + new Vector2(4.5f, 7.5f), 5, 101);
        NatureDecorator.MarkStatic(nook.gameObject);
    }

    // 신전 구역 입구: 문 골짜기 끝 양옆의 홈 파인 돌 문기둥과 꼭대기 화로 (멀리서도 "여기가 신전으로 들어가는 곳"으로 보이게)
    // 왜 바꿨나: 테스트 지적(2026-12-13) "유적 구조물이 너무 사각형". 네모 돌기둥과 네모 머리를 관문·기둥 길과 같은 홈 기둥으로 맞췄다.
    //   화로는 기둥 머리 판 위에 얹힌다 (공중에 뜨지 않게 판 윗면 높이에서 시작).
    private static void BuildPrecinctGate(Transform places)
    {
        const float BottomRadius = 0.72f;
        const float TopRadius = 0.56f;
        const float BuriedDepth = 0.4f;
        const float ShaftTopAboveGround = 3.6f;
        const float CushionHeight = 0.28f;
        const float AbacusThickness = 0.2f;
        Transform gate = new GameObject("PrecinctGate").transform;
        gate.SetParent(places, false);
        Vector2 gateCenter = WideRuinsLayout.PrecinctGate + new Vector2(0f, -5.5f);
        Mesh cushion = RuinPillarMeshes.Capital("Ruin_PrecinctCushion", TopRadius, TopRadius * 1.55f, CushionHeight, 0.02f, 13);
        Mesh abacus = RuinPillarMeshes.ChippedBlock("Ruin_PrecinctAbacus", new Vector3(TopRadius * 2.9f, AbacusThickness, TopRadius * 2.9f), 0.012f, 0f, 0f, 14);
        Mesh mound = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.12f, 51);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 at = gateCenter + new Vector2(side * 4.4f, 0f);
            float groundY = LowestGround(at, 0.9f);
            float bottomY = groundY - BuriedDepth;
            float shaftTop = groundY + ShaftTopAboveGround;
            float yaw = side * 25f;
            Mesh shaft = RuinPillarMeshes.FlutedColumn("Ruin_PrecinctShaft_" + (side < 0 ? "L" : "R"), BottomRadius, TopRadius,
                shaftTop - bottomY, 0.02f, 21 + side);
            RegionMeshKit.Place("RuinPart_GatePost", gate, shaft, m.cliffRock, new Vector3(at.x, bottomY, at.y),
                Quaternion.Euler(0f, yaw, 0f), RegionMeshKit.ColliderKind.Box);
            RegionMeshKit.Place("RuinPart_GatePostCushion", gate, cushion, m.boulder, new Vector3(at.x, shaftTop - 0.04f, at.y),
                Quaternion.Euler(0f, yaw, 0f), RegionMeshKit.ColliderKind.Box);
            float capTop = shaftTop - 0.04f + CushionHeight - 0.02f + AbacusThickness;
            RegionMeshKit.Place("RuinPart_GatePostCap", gate, abacus, m.boulder, new Vector3(at.x, capTop - AbacusThickness * 0.5f, at.y),
                Quaternion.Euler(0f, yaw + 15f, 0f), RegionMeshKit.ColliderKind.Box);
            GameObject sand = RegionMeshKit.Place("RuinPart_GatePostSand", gate, mound, m.boulderMoss, new Vector3(at.x, groundY - 0.05f, at.y),
                Quaternion.Euler(0f, yaw, 0f), RegionMeshKit.ColliderKind.None, false);
            sand.transform.localScale = new Vector3(1.5f, 0.28f, 1.5f);
            FireBuilder.BuildBrazier(gate, new Vector3(at.x, capTop, at.y) - gate.position, m, 1.3f, 7f);
        }
        NatureDecorator.MarkStatic(gate.gameObject);
    }

    // 신전 구역 남쪽 둘레의 무너진 담: 문 골짜기 양옆에서 능선 발치를 따라 동서로 이어진다.
    // 왜: 능선은 신전 구역 가장자리 1m 바깥부터 솟아서, 그 사이에 신전 구역 안 보이지 않는 벽(남쪽)과 나란한 좁은 띠가 생긴다.
    //   담이 그 띠를 막아 "보이지 않는 벽에 부딪히는" 자리가 없어진다 (CLAUDE.md 11번: 막는 것은 눈에 보여야 한다).
    //   높이 2.2~3.2m라 점프(1.2m)로 넘지 못하고, 윗부분이 들쭉날쭉 무너져 옛 담으로 읽힌다.
    private static void BuildPrecinctBoundaryWall(Transform places)
    {
        Transform wall = new GameObject("PrecinctBoundaryWall").transform;
        wall.SetParent(places, false);
        Rect precinct = WideRuinsLayout.PrecinctRect;
        float z0 = precinct.yMin - 1.1f, z1 = precinct.yMin + 0.1f;
        System.Random random = new System.Random(131);
        for (int side = -1; side <= 1; side += 2)
        {
            for (float x = WideRuinsLayout.GateHalfWidth + 0.3f; x < WideRuinsLayout.PrecinctHalfWidth + 1.5f; x += 1.8f)
            {
                float xa = WideRuinsLayout.PrecinctOrigin.x + side * x;
                float xb = WideRuinsLayout.PrecinctOrigin.x + side * (x + 1.8f);
                Vector2 middle = new Vector2((xa + xb) * 0.5f, (z0 + z1) * 0.5f);
                float groundLow = LowestGround(middle, 1.2f);
                float top = HighestGround(middle, 1.2f) + 2.2f + (float)random.NextDouble() * 1f;
                RegionMeshKit.Block("RuinPart_BoundaryWall", wall, new Vector3(Mathf.Min(xa, xb), groundLow - 0.5f, z0),
                    new Vector3(Mathf.Max(xa, xb), top, z1), m.cliffRock);
            }
        }
        NatureDecorator.MarkStatic(wall.gameObject);
    }

    // 본길 갈림목마다 화살표 표지판 (본길 다음 방향을 가리킨다. 갈림길은 표시하지 않는다 = 탐험)
    private static void BuildSignposts(Transform places)
    {
        int[] junctions = { 4, 6, 8, 11 };
        for (int i = 0; i < junctions.Length; i++)
        {
            Vector2 at = WideRuinsLayout.MainPath[junctions[i]];
            Vector2 next = WideRuinsLayout.MainPath[junctions[i] + 1];
            Vector2 direction = (next - at).normalized;
            Vector2 right = new Vector2(direction.y, -direction.x);
            Vector2 postRight = at + direction * 2.5f + right * 2.8f;
            Vector2 postLeft = at + direction * 2.5f - right * 2.8f;
            Vector2 post = WideRuinsLayout.DistanceFromPaths(postRight.x, postRight.y) >= WideRuinsLayout.DistanceFromPaths(postLeft.x, postLeft.y)
                ? postRight : postLeft;
            SignpostBuilder.Build(places, "MainRouteSign_" + (i + 1), Ground(post), Ground(next), m);
        }
    }

    // 시작 캠프: 모닥불, 통나무 의자 셋, 짐 상자, 깃발. 길 남쪽 끝.
    private static void BuildStartCamp(Transform places)
    {
        Transform camp = CreatePlace(places, "StartCamp", WideRuinsLayout.StartCamp + new Vector2(-4.5f, -2f));
        BuildFirePit(camp, 1.1f);
        BuildSeatLogs(camp, 3, 2.3f, 0);
        CampPropBuilder.BuildCrate(camp, camp.position + LocalGround(camp, new Vector2(3.2f, -2f)), 0.7f, 20f, m);
        CampPropBuilder.BuildCrate(camp, camp.position + LocalGround(camp, new Vector2(3.9f, -1.1f)), 0.55f, -15f, m);
        BuildFlagPole(camp, new Vector2(-3.2f, 2.4f), 3.4f, 71);
    }

    // 쉼터: 불 피운 모닥불, 통나무 의자, 깔개, 깃발 두 개 (멀리서도 "쉬는 곳"으로 보이게). 유물을 가져다 놓는 곳.
    private static void BuildRestCamp(Transform places)
    {
        Transform camp = CreatePlace(places, "RestCamp", WideRuinsLayout.RestCamp);
        BuildFirePit(camp, 1.2f);
        BuildSeatLogs(camp, 4, 2.6f, 10);
        CampPropBuilder.BuildClothSheet(camp, "Bedroll", LocalGround(camp, new Vector2(-4.8f, -2.4f)) + Vector3.up * 0.03f,
            Quaternion.Euler(0f, 25f, 0f), 0.9f, 2f, 0f, m.tentCanvas, 81);
        CampPropBuilder.BuildCrate(camp, camp.position + LocalGround(camp, new Vector2(3.4f, 2.4f)), 0.65f, 35f, m);
        BuildFlagPole(camp, new Vector2(4.2f, 2.8f), 4f, 83);
        BuildFlagPole(camp, new Vector2(-3.6f, 3.4f), 3.6f, 84);
    }

    // ------------------------------------------------------------------ 작은 도움 함수 (넓은 협곡과 같은 방식)

    private static Transform CreatePlace(Transform parent, string name, Vector2 center)
    {
        Transform place = new GameObject(name).transform;
        place.SetParent(parent, false);
        place.position = Ground(center);
        return place;
    }

    // place 기준 (x, z) 땅 위 점 (로컬 좌표)
    private static Vector3 LocalGround(Transform place, Vector2 local)
    {
        Vector3 world = place.position + new Vector3(local.x, 0f, local.y);
        return Ground(new Vector2(world.x, world.z)) - place.position;
    }

    private static void BuildFirePit(Transform camp, float size)
    {
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        for (int k = 0; k < 9; k++)
        {
            float angle = k / 9f * Mathf.PI * 2f;
            Vector2 at = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.75f * size;
            NatureDecorator.CreateMeshObject("RingStone", camp, stone, m.boulder, LocalGround(camp, at) + Vector3.up * 0.05f,
                Quaternion.Euler(0f, k * 40f, 0f), new Vector3(0.17f, 0.12f, 0.15f) * size, local: true);
        }
        FireBuilder.BuildFire(camp, LocalGround(camp, Vector2.zero), size, m, 1.8f, 7f, withSound: true);
    }

    private static void BuildSeatLogs(Transform camp, int count, float distance, int seed)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = (i / (float)count) * Mathf.PI * 2f + 0.4f;
            Vector2 center = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            Vector2 along = new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle)) * 0.8f;
            Vector3 from = LocalGround(camp, center - along) + Vector3.up * 0.17f;
            Vector3 to = LocalGround(camp, center + along) + Vector3.up * 0.17f;
            GameObject log = LogBuilder.Build(camp, "SeatLog_" + (i + 1), from, to, 0.19f, m, seed + i);
            LogBuilder.AddSolidCapsule(log, (to - from).magnitude, 0.19f);
        }
    }

    private static void BuildFlagPole(Transform camp, Vector2 at, float height, int seed)
    {
        Vector3 foot = LocalGround(camp, at) - Vector3.up * 0.4f; // 땅에 0.4m 박는다
        Mesh poleMesh = RegionMeshKit.Cylinder(0.06f, 0.045f, height + 0.4f, 8);
        GameObject pole = NatureDecorator.CreateMeshObject("FlagPole", camp, poleMesh, m.plankDark, foot, Quaternion.identity, Vector3.one, local: true);
        CapsuleCollider collider = pole.AddComponent<CapsuleCollider>();
        collider.radius = 0.08f;
        collider.height = height + 0.4f;
        collider.center = new Vector3(0f, (height + 0.4f) * 0.5f, 0f);
        CampPropBuilder.BuildBanner(pole.transform, "Cloth", new Vector3(0.05f, height + 0.3f, 0f), 0.95f, 0.6f, m.flagCloth, seed);
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_C", 1, 0.16f, 23);
        NatureDecorator.CreateMeshObject("PoleStone", camp, stone, m.boulder, foot + new Vector3(0.18f, 0.45f, 0.05f), Quaternion.identity,
            new Vector3(0.16f, 0.1f, 0.14f), local: true);
        NatureDecorator.CreateMeshObject("PoleStone", camp, stone, m.boulder, foot + new Vector3(-0.14f, 0.44f, -0.12f), Quaternion.Euler(0f, 70f, 0f),
            new Vector3(0.13f, 0.09f, 0.12f), local: true);
    }
}
