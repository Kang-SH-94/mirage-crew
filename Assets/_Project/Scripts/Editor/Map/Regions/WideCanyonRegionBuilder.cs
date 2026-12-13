// =============================================================================
// WideCanyonRegionBuilder.cs  (에디터 전용)
// 역할: "넓은 협곡" 지역(약 15분 플레이, 300m x 300m)을 만든다. 설계도는 WideCanyonLayout.cs.
//       땅(50m 조각 36개), 길, 메사·마른 개울, 나무·바위·풀, 랜드마크(바위 아치, 바위 첨탑, 망루, 버려진 야영지),
//       시작 캠프·중간 쉼터·출구 굴, 보물 18개, 함정 13개, 환각 후보 자리를 놓는다.
//       상자·유물은 RegionBuildResult에 자리만 넘기고, 씬 빌더가 RewardSystemBuilder로 만든다.
// 붙이는 곳: 어디에도 붙이지 않는다. WideCanyonSceneBuilder가 부른다.
//
// 무작위 배치(나무·바위·통나무 자리)는 맵 씨앗(MapSeed)에서 단계 이름별 난수로 뽑는다 (CLAUDE.md 11번).
// 같은 씨앗이면 같은 맵이 나온다. 길·캠프·보물 앞은 보호 구역이라 장식이 들어가지 않는다.
//
// 성능 (CLAUDE.md 1번):
//   - 땅은 50m 조각으로 나눠, 카메라 밖 조각은 통째로 그리지 않는다 (유니티가 조각 단위로 건너뛴다).
//   - 나무·바위는 LODGroup으로 화면에서 아주 작아지면 그리지 않는다 (멀리 있는 것은 안개에 묻혀 안 보인다).
//   - 풀은 GPU 인스턴싱(InstancedGrassRenderer)으로 16m 구역마다 한 번에 그리고, 먼 구역은 건너뛴다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class WideCanyonRegionBuilder
{
    /// <summary>기본 씨앗. 바꾸면 나무·바위 배치가 달라진다 (길·보물 자리는 그대로).</summary>
    public const int DefaultSeed = 20261212;

    private static TestMapMaterials m;

    /// <summary>
    /// 지역 결과 + 상자·유물 자리 (씬 빌더가 보상 시스템을 만들 때 쓴다).
    /// </summary>
    public class Result
    {
        public RegionBuildResult region;
        public Vector2[] chestPositions;
        public float[] chestYaws;
        public Vector2[] relicPositions;
        public Vector3 relicDeliveryCenter; // 유물을 가져다 놓는 곳 = 중간 쉼터
        public List<ProtectedZoneCheck.Route> routes;
    }

    public static Result Build(Transform parent, TestMapMaterials materials, int seed)
    {
        RegionMeshKit.ResetCache();
        m = materials;
        MapSeed mapSeed = new MapSeed(seed);
        Transform root = new GameObject("Region_WideCanyon").transform;
        root.SetParent(parent, false);

        BuildGround(root);
        Physics.SyncTransforms(); // 방금 만든 땅 충돌체를 광선 검사(함정 눕히기 등)가 바로 쓰게

        // ---- 자리 정하기 (보물·상자·함정을 먼저 정해야 장식이 그 자리를 비운다) ----
        Vector2[] lootSpots = LootSpots();
        Vector2[] chestSpots =
        {
            WideCanyonLayout.WestCampEnd + new Vector2(4.6f, 3.6f),       // 0 보통 상자: 버려진 야영지 (통나무 의자와 1m 넘게 떨어지게)
            WideCanyonLayout.RestCamp + new Vector2(4f, -4.5f),          // 1 작은 궤짝: 쉼터 (길 반대쪽)
            WideCanyonLayout.NookEnd + new Vector2(2.5f, 4f),            // 2 큰 보물상자: 숨은 공터 (가장 깊은 막다른 길)
            WideCanyonLayout.TowerSpot + new Vector2(4.5f, -3.5f),        // 3 보통 상자: 망루 밑 (사다리 반대쪽)
        };
        Vector2[] relicSpots = { WideCanyonLayout.WestCampEnd + new Vector2(-3.5f, 3f) };

        List<NatureDecorator.ClearSpot> clear = new List<NatureDecorator.ClearSpot>
        {
            new NatureDecorator.ClearSpot(WideCanyonLayout.StartCamp, WideCanyonLayout.CampClearRadius),
            new NatureDecorator.ClearSpot(WideCanyonLayout.RestCamp, WideCanyonLayout.CampClearRadius),
            new NatureDecorator.ClearSpot(WideCanyonLayout.ExitMouth, 10f),
            new NatureDecorator.ClearSpot(WideCanyonLayout.TowerSpot, 6f),
            new NatureDecorator.ClearSpot(WideCanyonLayout.SpireSpot, 8f),
            new NatureDecorator.ClearSpot(WideCanyonLayout.ArchCenter, 9f),
            new NatureDecorator.ClearSpot(WideCanyonLayout.WestCampEnd, 9f),
            new NatureDecorator.ClearSpot(WideCanyonLayout.NookEnd, 8f),
        };
        AddClearSpots(clear, lootSpots, 2.2f);
        AddClearSpots(clear, chestSpots, 2.6f);
        AddClearSpots(clear, relicSpots, 2f);
        // 함정 자리도 장식보다 먼저: 굴러오는 바위가 굴러갈 띠에 나무가 서 있으면 안 된다
        List<WideTrapMix.Plan> trapPlans = PlanTraps(lootSpots, chestSpots);
        WideTrapMix.AddClearSpots(clear, trapPlans);

        // ---- 랜드마크와 장소 ----
        Transform places = new GameObject("Places").transform;
        places.SetParent(root, false);
        BuildStartCamp(places);
        BuildRestCamp(places);
        BuildAbandonedCamp(places);
        BuildRockArch(places);
        BuildRockSpire(places);
        Vector3 towerTop = LookoutTowerBuilder.Build(places, m, WideCanyonLayout.TowerSpot,
            WideCanyonLayout.Height(WideCanyonLayout.TowerSpot.x, WideCanyonLayout.TowerSpot.y), 45f); // 사다리가 남서쪽(길 쪽)을 본다
        BuildExit(places);
        BuildSignposts(places);

        // ---- 자연물 (나무·바위·통나무·풀) ----
        Transform nature = new GameObject("Nature").transform;
        nature.SetParent(root, false);
        BuildNature(nature, clear, mapSeed);
        BuildWashPebbles(nature, mapSeed.Stream("canyon/wash"), clear);

        // ---- 보물·함정·환각 자리 ----
        RegionBuildResult region = new RegionBuildResult
        {
            style = RegionStyle.Canyon,
            root = root,
            entrance = Ground(WideCanyonLayout.StartCamp + new Vector2(0f, 3f)),
            exit = Ground(WideCanyonLayout.ExitMouth),
            groundHeight = WideCanyonLayout.Height,
            look = RegionLightingSetup.CreateLook(RegionStyle.Canyon, materials),
        };
        // 보물 자리 18곳 중 "떨어진 돈"은 5곳만 남긴다 (예전 11곳). 2026-12-13 테스트 지적: "맵에 뜬금없이 돈이 떨어져 있는 건 이상해".
        // 돈은 "신기루 협곡을 탐험하러 왔다가 죽은 모험가의 유품"이다. 그래서 죽을 만한 곳에만 둔다 (MoneyRemainsSpots 표).
        // 돈 자리가 아닌 나머지 자리는 예전처럼 원석·우상 조각을 번갈아 둔다. 빠진 돈 자리는 비운다 (돈은 상자에서도 얻는다).
        List<Vector3> treasurePositions = new List<Vector3>();
        List<LootKind> treasureKindList = new List<LootKind>();
        List<int> remainsTreasureNumbers = new List<int>(); // treasures 목록에서 유품 자리인 보물 번호
        List<int> gemTreasureNumbers = new List<int>();     // 곁에 바위를 둘 원석 번호
        for (int i = 0; i < lootSpots.Length; i++)
        {
            LootKind kind = LootKindAt(i);
            if (LootKindInfo.PaysGoldImmediately(kind) && !IsRemainsSpot(i))
            {
                continue; // 유품 자리가 아닌 돈 자리는 없앤다
            }
            if (LootKindInfo.PaysGoldImmediately(kind))
            {
                remainsTreasureNumbers.Add(treasurePositions.Count);
            }
            else
            {
                gemTreasureNumbers.Add(treasurePositions.Count);
            }
            treasurePositions.Add(Ground(lootSpots[i]));
            treasureKindList.Add(kind);
        }
        treasurePositions.Add(towerTop); // 망루 꼭대기 (사다리를 올라야 한다)
        treasureKindList.Add(LootKind.RoughGem);
        region.treasureKinds = treasureKindList.ToArray();
        region.treasures = RegionContentBuilder.BuildTreasures(root, materials, treasurePositions.ToArray(), region.treasureKinds);
        BuildRemainsSites(root, region.treasures, remainsTreasureNumbers, gemTreasureNumbers);

        region.traps = WideTrapMix.Build(root, m, trapPlans, false, WideCanyonLayout.DistanceFromPaths);
        region.fakeTrapSpots = RegionContentBuilder.CreateSpots(root, "FakeTrapSpot", new[]
        {
            Ground(WideCanyonLayout.BesidePath(WideCanyonLayout.MainPath, 2, 0.5f, 0f)),
            Ground(WideCanyonLayout.BesidePath(WideCanyonLayout.MainPath, 7, 0.4f, 0f)),
            Ground(WideCanyonLayout.BesidePath(WideCanyonLayout.EastLoopBranch, 2, 0.5f, 0f)),
            Ground(WideCanyonLayout.BesidePath(WideCanyonLayout.MainPath, 11, 0.6f, 0f)),
            Ground(WideCanyonLayout.BesidePath(WideCanyonLayout.HiddenNookBranch, 1, 0.5f, 0f)),
            Ground(WideCanyonLayout.BesidePath(WideCanyonLayout.WestCampBranch, 1, 0.5f, 0f)),
        });
        region.fakeTreasureSpots = RegionContentBuilder.CreateSpots(root, "FakeTreasureSpot", new[]
        {
            Ground(WideCanyonLayout.BesidePath(WideCanyonLayout.MainPath, 1, 0.5f, 5f)),
            Ground(WideCanyonLayout.BesidePath(WideCanyonLayout.MainPath, 5, 0.5f, -6f)),
            Ground(WideCanyonLayout.BesidePath(WideCanyonLayout.MainPath, 9, 0.5f, 6f)),
            Ground(WideCanyonLayout.BesidePath(WideCanyonLayout.EastLoopBranch, 3, 0.5f, -5f)),
            Ground(WideCanyonLayout.BesidePath(WideCanyonLayout.SpireBranch, 0, 0.6f, 5f)),
            Ground(WideCanyonLayout.BesidePath(WideCanyonLayout.HiddenNookBranch, 2, 0.5f, -5f)),
        });

        BuildBounds(root);
        AddDistanceCulling(root);

        float[] chestYaws = new float[chestSpots.Length];
        for (int i = 0; i < chestSpots.Length; i++)
        {
            chestYaws[i] = WideCanyonLayout.YawTowardPath(chestSpots[i]);
        }
        return new Result
        {
            region = region,
            chestPositions = chestSpots,
            chestYaws = chestYaws,
            relicPositions = relicSpots,
            relicDeliveryCenter = Ground(WideCanyonLayout.RestCamp),
            routes = Routes(),
        };
    }

    // ------------------------------------------------------------------ 땅

    // 땅 위 점. 설계도 공식 높이를 땅 메시(1m 격자, 점 사이는 직선)에서 다시 잰다:
    // 공식과 메시가 점 사이에서 몇 cm 어긋나 소품·보물이 뜨거나 묻히지 않게 (CLAUDE.md 1번: 실제 메시 면에 광선으로 붙인다).
    // 땅 조각("Ground" 아래)에 맞은 것만 쓴다. 바위·나무에 맞으면 공식 높이를 그대로 쓴다.
    private static Vector3 Ground(Vector2 p)
    {
        Vector3 formula = new Vector3(p.x, WideCanyonLayout.Height(p.x, p.y), p.y);
        if (Physics.Raycast(formula + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 1.6f, ~0, QueryTriggerInteraction.Ignore)
            && hit.collider.transform.parent != null && hit.collider.transform.parent.name == "Ground")
        {
            return hit.point;
        }
        return formula;
    }

    // 땅을 50m 조각으로 만든다. 조각마다 풀밭 / 흙길·개울 바닥 / 가파른 바위 세 재질.
    // 법선(빛 받는 방향)은 높이 공식에서 바로 계산해서 조각 경계에 이음매가 생기지 않는다.
    private static void BuildGround(Transform root)
    {
        Transform ground = new GameObject("Ground").transform;
        ground.SetParent(root, false);
        float half = WideCanyonLayout.HalfSize;
        float size = WideCanyonLayout.ChunkSize;
        float step = WideCanyonLayout.GridStep;
        int chunks = Mathf.RoundToInt(half * 2f / size);
        int cells = Mathf.RoundToInt(size / step);
        Material[] materials = { m.grass, m.path, m.cliffRock };

        for (int cz = 0; cz < chunks; cz++)
        {
            for (int cx = 0; cx < chunks; cx++)
            {
                float startX = -half + cx * size, startZ = -half + cz * size;
                List<Vector3> vertices = new List<Vector3>();
                List<Vector3> normals = new List<Vector3>();
                List<Vector2> uvs = new List<Vector2>();
                for (int iz = 0; iz <= cells; iz++)
                {
                    for (int ix = 0; ix <= cells; ix++)
                    {
                        float x = startX + ix * step, z = startZ + iz * step;
                        vertices.Add(new Vector3(x - startX, WideCanyonLayout.Height(x, z), z - startZ));
                        normals.Add(NormalAt(x, z));
                        uvs.Add(new Vector2(x, z) * 0.25f); // 4m에 한 번 (월드 기준이라 조각끼리 무늬가 이어진다)
                    }
                }
                List<int>[] triangles = { new List<int>(), new List<int>(), new List<int>() };
                for (int iz = 0; iz < cells; iz++)
                {
                    for (int ix = 0; ix < cells; ix++)
                    {
                        int i00 = iz * (cells + 1) + ix, i10 = i00 + 1, i01 = i00 + cells + 1, i11 = i01 + 1;
                        float x = startX + (ix + 0.5f) * step, z = startZ + (iz + 0.5f) * step;
                        List<int> target = triangles[SurfaceKind(x, z)];
                        // 위에서 봤을 때 시계 방향 = 앞면이 위를 본다
                        target.Add(i00); target.Add(i11); target.Add(i10);
                        target.Add(i00); target.Add(i01); target.Add(i11);
                    }
                }
                Mesh mesh = new Mesh { name = "WideCanyon_Ground_" + cx + "_" + cz };
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; // 2601개 점이라 기본(16비트)으로도 되지만 안전하게
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.subMeshCount = 3;
                for (int s = 0; s < 3; s++)
                {
                    mesh.SetTriangles(triangles[s], s);
                }
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                mesh = RegionMeshKit.SaveMesh(mesh);

                GameObject chunk = RegionMeshKit.Place("Chunk_" + cx + "_" + cz, ground, mesh, m.grass,
                    new Vector3(startX, 0f, startZ), Quaternion.identity, RegionMeshKit.ColliderKind.Mesh);
                chunk.GetComponent<MeshRenderer>().sharedMaterials = materials;
                NatureDecorator.MarkStatic(chunk);
            }
        }
    }

    // 0 = 풀밭, 1 = 흙길·마른 개울 바닥, 2 = 가파른 바위 (메사 옆면, 가장자리 능선)
    private static int SurfaceKind(float x, float z)
    {
        Vector3 normal = NormalAt(x, z);
        if (normal.y < 0.72f) // 약 44도보다 가파르면 바위
        {
            return 2;
        }
        bool onPath = WideCanyonLayout.DistanceFromPaths(x, z) < WideCanyonLayout.PathHalfWidth;
        bool washFloor = Mathf.Abs(z - WideCanyonLayout.WashCenterZ(x)) < WideCanyonLayout.WashFloorHalfWidth + 1f;
        return onPath || washFloor ? 1 : 0;
    }

    private static Vector3 NormalAt(float x, float z)
    {
        const float d = 0.5f;
        float dx = WideCanyonLayout.Height(x + d, z) - WideCanyonLayout.Height(x - d, z);
        float dz = WideCanyonLayout.Height(x, z + d) - WideCanyonLayout.Height(x, z - d);
        return new Vector3(-dx, 2f * d, -dz).normalized;
    }

    private static float Slope(Vector2 p)
    {
        Vector3 n = NormalAt(p.x, p.y);
        return Mathf.Sqrt(1f - n.y * n.y) / Mathf.Max(n.y, 0.01f); // 기울기 (1 = 45도)
    }

    // 가장자리: 능선이 막지만, 능선 꼭대기를 넘어가지 못하게 보이지 않는 벽도 둔다
    private static void BuildBounds(Transform root)
    {
        float edge = WideCanyonLayout.HalfSize - 1f;
        float length = WideCanyonLayout.HalfSize * 2f;
        RegionMeshKit.InvisibleWall(root, new Vector3(0f, 20f, edge), new Vector3(length, 80f, 1f));
        RegionMeshKit.InvisibleWall(root, new Vector3(0f, 20f, -edge), new Vector3(length, 80f, 1f));
        RegionMeshKit.InvisibleWall(root, new Vector3(edge, 20f, 0f), new Vector3(1f, 80f, length));
        RegionMeshKit.InvisibleWall(root, new Vector3(-edge, 20f, 0f), new Vector3(1f, 80f, length));
    }

    // ------------------------------------------------------------------ 자리

    // 보물 17곳 (+ 망루 꼭대기 1곳 = 18). 막다른 길 끝마다 셋, 길에서 조금 벗어난 바위·나무 옆, 개울 바닥, 아치 밑.
    private static Vector2[] LootSpots()
    {
        return new[]
        {
            WideCanyonLayout.BesidePath(WideCanyonLayout.MainPath, 1, 0.6f, 7f),
            WideCanyonLayout.BesidePath(WideCanyonLayout.MainPath, 3, 0.5f, -8f),
            WideCanyonLayout.BesidePath(WideCanyonLayout.MainPath, 5, 0.4f, 9f),
            WideCanyonLayout.BesidePath(WideCanyonLayout.MainPath, 6, 0.7f, -6f),
            WideCanyonLayout.BesidePath(WideCanyonLayout.MainPath, 9, 0.75f, -4f),   // 마른 개울 바닥
            WideCanyonLayout.BesidePath(WideCanyonLayout.MainPath, 11, 0.5f, 8f),
            WideCanyonLayout.ArchCenter + new Vector2(5.5f, -3.5f),                  // 아치 기둥 그늘
            WideCanyonLayout.BesidePath(WideCanyonLayout.MainPath, 14, 0.4f, -7f),
            WideCanyonLayout.WestCampEnd + new Vector2(-2f, -4f),                    // 버려진 야영지
            WideCanyonLayout.WestCampEnd + new Vector2(5f, -2f),
            WideCanyonLayout.BesidePath(WideCanyonLayout.WestCampBranch, 1, 0.5f, 5f),
            WideCanyonLayout.NookEnd + new Vector2(-3.5f, 2f),                       // 숨은 공터
            WideCanyonLayout.NookEnd + new Vector2(4.5f, -1.5f),
            WideCanyonLayout.BesidePath(WideCanyonLayout.HiddenNookBranch, 2, 0.6f, -5f),
            WideCanyonLayout.SpireSpot + new Vector2(-6.5f, -4f),                    // 첨탑 밑
            WideCanyonLayout.BesidePath(WideCanyonLayout.EastLoopBranch, 1, 0.5f, 6f),
            WideCanyonLayout.BesidePath(WideCanyonLayout.EastLoopBranch, 4, 0.4f, 10f), // 개울 바닥 (돌아오는 길, 둑 아래)
        };
    }

    // 돈 자리 중 유품으로 남길 5곳 (LootSpots 번호): 죽을 만한 곳. 번호는 LootSpots() 주석 순서.
    //   3  = 이빨 덫 앞 (함정에 당한 모험가: 함정 미끼를 겸한다)    6  = 아치 기둥 그늘 (바람 피하던 자리)
    //   8  = 버려진 야영지 (야영하다 쓰러짐)                        13 = 숨은 공터로 가는 길 (막다른 길)
    //   16 = 마른 개울 바닥 (돌아오는 길 둑 아래: 물이 쓸고 간 자리)
    private static readonly int[] MoneyRemainsSpots = { 3, 6, 8, 13, 16 };

    private static bool IsRemainsSpot(int lootIndex)
    {
        return System.Array.IndexOf(MoneyRemainsSpots, lootIndex) >= 0;
    }

    // 보물 번호별 종류. 돈 자리(유품)는 주머니(흩어진 소지품)와 동전(찢긴 배낭)을 번갈아, 나머지는 원석 둘에 우상 하나 비율로.
    private static LootKind LootKindAt(int lootIndex)
    {
        int remainsNumber = System.Array.IndexOf(MoneyRemainsSpots, lootIndex);
        if (remainsNumber >= 0)
        {
            return remainsNumber % 2 == 0 ? LootKind.ExplorerPouch : LootKind.OldCoins;
        }
        // 예전 돈 자리(없앤 자리)도 번호를 그대로 써서, 나머지 자리 배치는 예전과 같다 (예전 순환: 5칸).
        // 2026-12-13 테스트 지적: 길 한가운데 똑바로 선 금빛 우상 조각이 뜬금없다. 여행 중 떨어뜨렸을 법한 것만
        // 땅에 둔다 (동전, 주머니, 원석). 우상 조각처럼 큰 조각상은 상자·유적에서만 나온다 → 우상 자리는 원석으로.
        LootKind[] oldCycle = { LootKind.OldCoins, LootKind.ExplorerPouch, LootKind.RoughGem, LootKind.OldCoins, LootKind.RoughGem };
        return oldCycle[lootIndex % oldCycle.Length];
    }

    // 유품 자리마다 보물을 길 쪽으로 돌리고, 뒤쪽에 바위를 기대어 놓는다 (FallenExplorerRemainsBuilder).
    private static void BuildRemainsSites(Transform root, TreasurePickup[] treasures, List<int> remainsTreasureNumbers, List<int> gemTreasureNumbers)
    {
        Transform sites = new GameObject("RemainsSites").transform;
        sites.SetParent(root, false);
        for (int i = 0; i < remainsTreasureNumbers.Count; i++)
        {
            Transform treasure = treasures[remainsTreasureNumbers[i]].transform;
            Vector3 position = treasure.position;
            float yaw = WideCanyonLayout.YawTowardPath(new Vector2(position.x, position.z));
            treasure.rotation = Quaternion.Euler(0f, yaw, 0f);
            FallenExplorerRemainsBuilder.BuildShelter(sites, position, yaw, p => Ground(p).y, m);
        }
        // 원석도 길 한가운데 홀로 두지 않고 바위 곁에 둔다
        for (int i = 0; i < gemTreasureNumbers.Count; i++)
        {
            Vector3 position = treasures[gemTreasureNumbers[i]].transform.position;
            float yaw = WideCanyonLayout.YawTowardPath(new Vector2(position.x, position.z));
            FallenExplorerRemainsBuilder.BuildRockBeside(sites, position, yaw, p => Ground(p).y, m);
        }
    }

    private static void AddClearSpots(List<NatureDecorator.ClearSpot> list, Vector2[] spots, float radius)
    {
        for (int i = 0; i < spots.Length; i++)
        {
            list.Add(new NatureDecorator.ClearSpot(spots[i], radius));
        }
    }

    // 함정 14개: 보물·상자 바로 앞(길 쪽으로 1.5m), 좁은 자리(아치 밑, 개울 건너는 둑) (CLAUDE.md 11번: 밟을 자리에만)
    // 종류를 섞는다 (전부 가시 발판이면 "덮개만 보면 된다"로 외운다):
    //   - 이빨 덫: 보물 셋 + 숨은 공터 큰 상자 앞. 걸린 사람이 묶인 사이 다른 사람이 보물을 챙길 수 있다.
    //   - 굴러오는 바위: 본길 곧은 구간 하나 (자리는 숫자로 검사해 고른다). 줄을 밟은 사람이 아니라
    //     3.5m 앞서 걷던 사람이 맞는다 → "뒤에서 일부러 밟았나?" 의심이 생긴다.
    private static List<WideTrapMix.Plan> PlanTraps(Vector2[] lootSpots, Vector2[] chestSpots)
    {
        List<WideTrapMix.Plan> plans = new List<WideTrapMix.Plan>();
        int[] guardedLoot = { 1, 3, 4, 6, 9, 12, 14, 16 };
        for (int i = 0; i < guardedLoot.Length; i++)
        {
            int loot = guardedLoot[i];
            TrapKind kind = loot == 3 || loot == 9 || loot == 14 ? TrapKind.JawTrap : TrapKind.SpikePlate;
            AddPlan(plans, kind, InFrontToward(lootSpots[loot], 1.5f));
        }
        AddPlan(plans, TrapKind.SpikePlate, InFrontToward(chestSpots[0], 1.9f));
        AddPlan(plans, TrapKind.JawTrap, InFrontToward(chestSpots[2], 2.3f));
        AddPlan(plans, TrapKind.SpikePlate, WideCanyonLayout.ArchCenter);                                         // 아치 밑 길목
        AddPlan(plans, TrapKind.SpikePlate, WideCanyonLayout.BesidePath(WideCanyonLayout.MainPath, 9, 0.85f, 0f)); // 개울로 내려가는 둑
        AddPlan(plans, TrapKind.SpikePlate, WideCanyonLayout.BesidePath(WideCanyonLayout.SpireBranch, 1, 0.8f, 0f)); // 첨탑 가는 길 끝

        WideTrapMix.SiteRules rules = new WideTrapMix.SiteRules
        {
            mapName = "넓은 협곡",
            height = WideCanyonLayout.Height,
            distanceFromPaths = WideCanyonLayout.DistanceFromPaths,
            blocked = p => WideCanyonLayout.IsOnMesa(p.x, p.y, 2f)
                || Mathf.Abs(p.y - WideCanyonLayout.WashCenterZ(p.x)) < WideCanyonLayout.WashTopHalfWidth,
            pathHalfWidth = WideCanyonLayout.PathHalfWidth,
        };
        rules.places.AddRange(new[]
        {
            WideCanyonLayout.StartCamp, WideCanyonLayout.RestCamp, WideCanyonLayout.ExitMouth, WideCanyonLayout.TowerSpot,
            WideCanyonLayout.SpireSpot, WideCanyonLayout.ArchCenter, WideCanyonLayout.WestCampEnd, WideCanyonLayout.NookEnd,
        });
        rules.pickups.AddRange(lootSpots);
        rules.pickups.AddRange(chestSpots);
        // 본길 가운데 구간부터 (시작 캠프 바로 앞·출구 바로 앞은 피한다)
        if (WideTrapMix.TryAddRollingBoulder(plans, WideCanyonLayout.MainPath, new[] { 5, 6, 4, 8, 11, 3, 2, 1 }, rules))
        {
            GroundLastPlan(plans);
        }
        return plans;
    }

    // 함정 판 자리: 땅 조각 위 (공식이 아닌 실제 땅 메시 높이). 가시 발판은 예전처럼 제각각 돌린다.
    private static void AddPlan(List<WideTrapMix.Plan> plans, TrapKind kind, Vector2 spot)
    {
        plans.Add(new WideTrapMix.Plan(kind, Ground(spot), plans.Count * 41f));
    }

    private static void GroundLastPlan(List<WideTrapMix.Plan> plans)
    {
        WideTrapMix.Plan last = plans[plans.Count - 1];
        last.position = Ground(new Vector2(last.position.x, last.position.z));
        plans[plans.Count - 1] = last;
    }

    // 보물에서 가장 가까운 길 쪽으로 distance만큼 간 자리 (길에서 보물로 걸어가면 밟는 자리)
    private static Vector2 InFrontToward(Vector2 spot, float distance)
    {
        WideCanyonLayout.DistanceFromPaths(spot.x, spot.y, out Vector2 nearest);
        Vector2 toward = nearest - spot;
        return toward.sqrMagnitude < 0.01f ? spot : spot + toward.normalized * distance;
    }

    // 보호 구역 검사용 길 목록 (ProtectedZoneCheck): 본길은 출구 굴 안쪽까지
    private static List<ProtectedZoneCheck.Route> Routes()
    {
        List<Vector2> main = new List<Vector2>(WideCanyonLayout.MainPath);
        main.Add(WideCanyonLayout.ExitMouth + Vector2.up * (WideCanyonLayout.ExitTunnelDepth - 1.5f));
        List<ProtectedZoneCheck.Route> routes = new List<ProtectedZoneCheck.Route>
        {
            new ProtectedZoneCheck.Route { name = "넓은 협곡 본길", points = main.ToArray(), halfWidth = WideCanyonLayout.PathHalfWidth + 0.2f },
            new ProtectedZoneCheck.Route { name = "서쪽 야영지 갈림길", points = WideCanyonLayout.WestCampBranch, halfWidth = WideCanyonLayout.PathHalfWidth + 0.2f },
            new ProtectedZoneCheck.Route { name = "동쪽 망루 돌아오는 길", points = WideCanyonLayout.EastLoopBranch, halfWidth = WideCanyonLayout.PathHalfWidth + 0.2f },
            new ProtectedZoneCheck.Route { name = "첨탑 갈림길", points = WideCanyonLayout.SpireBranch, halfWidth = WideCanyonLayout.PathHalfWidth + 0.2f },
            new ProtectedZoneCheck.Route { name = "숨은 공터 갈림길", points = WideCanyonLayout.HiddenNookBranch, halfWidth = WideCanyonLayout.PathHalfWidth + 0.2f },
        };
        return routes;
    }

    // ------------------------------------------------------------------ 자연

    private static void BuildNature(Transform nature, List<NatureDecorator.ClearSpot> clear, MapSeed mapSeed)
    {
        NatureDecorator.Site site = new NatureDecorator.Site
        {
            halfSize = WideCanyonLayout.HalfSize,
            height = WideCanyonLayout.Height,
            distanceFromPath = WideCanyonLayout.DistanceFromPaths,
            pathHalfWidth = WideCanyonLayout.PathHalfWidth,
            // 메사 위·옆면, 가장자리 능선, 개울 바닥에는 놓지 않는다 (가파르거나 물길)
            blocked = (p, margin) =>
                WideCanyonLayout.IsOnMesa(p.x, p.y, margin)
                || Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) > WideCanyonLayout.BorderStart - 2f
                || Mathf.Abs(p.y - WideCanyonLayout.WashCenterZ(p.x)) < WideCanyonLayout.WashFloorHalfWidth + margin,
            lowestGrassHeight = -100f,
            maxRockSlope = 0.35f, // 약 19도 넘는 비탈에는 바위·통나무를 두지 않는다
        };
        site.paths.AddRange(WideCanyonLayout.AllPaths);

        // 숲 덩어리: 절반은 마른 개울 둑(물기가 남은 곳), 절반은 언덕 여기저기. 메사 위·길은 자동으로 피한다
        System.Random random = mapSeed.Stream("canyon/groves");
        List<Vector2> groves = new List<Vector2>();
        for (int i = 0; i < 22; i++)
        {
            float x = Range(random, -120f, 120f);
            float side = random.NextDouble() < 0.5 ? -1f : 1f;
            groves.Add(new Vector2(x, WideCanyonLayout.WashCenterZ(x) + side * Range(random, 15f, 24f)));
        }
        for (int i = 0; i < 26; i++)
        {
            groves.Add(new Vector2(Range(random, -122f, 122f), Range(random, -122f, 122f)));
        }

        // 바위 무더기: 메사 발치에 많이(무너져 내린 바위), 나머지는 흩어서
        random = mapSeed.Stream("canyon/rocks");
        List<Vector2> rockClusters = new List<Vector2>();
        for (int i = 0; i < WideCanyonLayout.Mesas.Length; i++)
        {
            Vector4 mesa = WideCanyonLayout.Mesas[i];
            for (int k = 0; k < 6; k++)
            {
                float angle = Range(random, 0f, Mathf.PI * 2f);
                float distance = mesa.z + Range(random, 9f, 13f);
                rockClusters.Add(new Vector2(mesa.x + Mathf.Cos(angle) * distance, mesa.y + Mathf.Sin(angle) * distance));
            }
        }
        for (int i = 0; i < 50; i++)
        {
            rockClusters.Add(new Vector2(Range(random, -124f, 124f), Range(random, -124f, 124f)));
        }

        random = mapSeed.Stream("canyon/logs");
        List<Vector2> logs = new List<Vector2>();
        for (int i = 0; i < 14; i++)
        {
            logs.Add(new Vector2(Range(random, -120f, 120f), Range(random, -120f, 120f)));
        }

        NatureDecorator decorator = new NatureDecorator(m, clear, site, mapSeed.StreamSeed("canyon/nature"));
        decorator.BuildCustom(nature, groves.ToArray(), 7f, new Vector2Int(5, 9), 0.35f, rockClusters.ToArray(), logs.ToArray());
    }

    // 마른 개울 바닥의 둥근 자갈 (발에 걸리지 않게 충돌체 없음). 물이 흐르던 곳이라 바닥 가운데에 모인다
    private static void BuildWashPebbles(Transform nature, System.Random random, List<NatureDecorator.ClearSpot> clear)
    {
        Transform group = new GameObject("WashPebbles").transform;
        group.SetParent(nature, false);
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_C", 1, 0.16f, 23);
        for (int i = 0; i < 420; i++)
        {
            float x = Range(random, -128f, 128f);
            float z = WideCanyonLayout.WashCenterZ(x) + Range(random, -1f, 1f) * Range(random, 0f, WideCanyonLayout.WashFloorHalfWidth);
            if (WideCanyonLayout.DistanceFromPaths(x, z) < WideCanyonLayout.PathHalfWidth + 0.3f || NearClearSpot(clear, new Vector2(x, z), 1.5f))
            {
                continue; // 길, 보물·상자 자리와 그 앞 함정 덮개 위에는 자갈을 두지 않는다 (덮개를 뚫고 보이지 않게)
            }
            float size = Range(random, 0.08f, 0.22f);
            GameObject pebble = NatureDecorator.CreateMeshObject("Pebble", group, stone, m.boulder,
                Ground(new Vector2(x, z)) + Vector3.up * size * 0.15f, Quaternion.Euler(0f, Range(random, 0f, 360f), 0f),
                new Vector3(size, size * 0.6f, size * Range(random, 0.8f, 1.1f)));
            pebble.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 작은 돌은 그림자 끔
        }
        NatureDecorator.MarkStatic(group.gameObject);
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

    private static float Range(System.Random random, float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }

    // 나무·바위마다 LODGroup: 화면 높이의 1.5%보다 작아지면 그리지 않는다.
    // 300m 맵에서 먼 숲까지 다 그리면 느려진다. 그만큼 먼 것은 안개에 묻혀 어차피 잘 안 보인다.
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
        Debug.Log("[넓은 협곡] 거리 숨김(LODGroup) " + count + "개");
    }

    // ------------------------------------------------------------------ 장소

    // 시작 캠프: 모닥불, 통나무 의자 셋, 짐 상자, 깃발. 길 남쪽 끝.
    private static void BuildStartCamp(Transform places)
    {
        Transform camp = CreatePlace(places, "StartCamp", WideCanyonLayout.StartCamp + new Vector2(-4.5f, -2f));
        BuildFirePit(camp, 1.1f);
        BuildSeatLogs(camp, 3, 2.3f, 0);
        CampPropBuilder.BuildCrate(camp, camp.position + LocalGround(camp, new Vector2(3.2f, -2f)), 0.7f, 20f, m);
        CampPropBuilder.BuildCrate(camp, camp.position + LocalGround(camp, new Vector2(3.9f, -1.1f)), 0.55f, -15f, m);
        BuildFlagPole(camp, new Vector2(-3.2f, 2.4f), 3.4f, 71);
    }

    // 중간 쉼터: 불 피운 모닥불, 통나무 의자, 천막 대신 깔개와 침낭, 깃발 두 개 (멀리서도 "쉬는 곳"으로 보이게)
    private static void BuildRestCamp(Transform places)
    {
        Transform camp = CreatePlace(places, "RestCamp", WideCanyonLayout.RestCamp);
        BuildFirePit(camp, 1.2f);
        BuildSeatLogs(camp, 4, 2.6f, 10);
        CampPropBuilder.BuildClothSheet(camp, "Bedroll", LocalGround(camp, new Vector2(-4.8f, -2.4f)) + Vector3.up * 0.03f,
            Quaternion.Euler(0f, 25f, 0f), 0.9f, 2f, 0f, m.tentCanvas, 81); // 통나무 의자(반지름 2.6m) 바깥
        CampPropBuilder.BuildCrate(camp, camp.position + LocalGround(camp, new Vector2(3.4f, 2.4f)), 0.65f, 35f, m);
        BuildFlagPole(camp, new Vector2(4.2f, -2.8f), 4f, 83);
        BuildFlagPole(camp, new Vector2(4.6f, 2.8f), 3.6f, 84);
    }

    // 버려진 야영지 (서쪽 막다른 길 끝): 꺼진 모닥불 재, 쓰러진 깃대, 흩어진 상자, 불 꺼진 랜턴
    private static void BuildAbandonedCamp(Transform places)
    {
        Transform camp = CreatePlace(places, "AbandonedCamp", WideCanyonLayout.WestCampEnd + new Vector2(0f, 1.5f));
        Mesh ash = RegionMeshKit.Cylinder(0.75f, 0.6f, 0.06f, 12);
        NatureDecorator.CreateMeshObject("Ashes", camp, ash, m.trapHole, LocalGround(camp, Vector2.zero) - Vector3.up * 0.02f,
            Quaternion.identity, Vector3.one, local: true);
        BuildSeatLogs(camp, 2, 2.2f, 30);
        CampPropBuilder.BuildCrate(camp, camp.position + LocalGround(camp, new Vector2(-2.8f, -2.4f)), 0.6f, 50f, m);
        CampPropBuilder.BuildCrate(camp, camp.position + LocalGround(camp, new Vector2(2.6f, 3.1f)), 0.5f, -30f, m);
        // 쓰러진 깃대: 땅에 누운 막대 + 찢어진 천 (바람에 쓰러진 채 버려졌다)
        Vector3 poleFrom = LocalGround(camp, new Vector2(-1.5f, 3.4f)) + Vector3.up * 0.06f;
        Vector3 poleTo = LocalGround(camp, new Vector2(1.6f, 4.6f)) + Vector3.up * 0.06f;
        GameObject pole = LogBuilder.Build(camp, "FallenPole", poleFrom, poleTo, 0.05f, m, 3);
        CampPropBuilder.BuildClothSheet(camp, "TornFlag", Vector3.Lerp(poleFrom, poleTo, 0.75f) + new Vector3(0.1f, 0.02f, -0.35f),
            Quaternion.Euler(0f, 20f, 0f), 0.7f, 0.6f, 0f, m.flagCloth, 91);
        NatureDecorator.MarkStatic(pole);
        // 넘어진 작은 상자 (CampPropBuilder.BuildCrate는 월드 좌표를 받는다)
        CampPropBuilder.BuildCrate(camp, camp.position + LocalGround(camp, new Vector2(1.2f, -1.9f)), 0.42f, 75f, m);
    }

    // 바위 아치: 본길을 덮는 붉은 사암 다리. 길 양옆 기둥 + 위 들보. 사람 머리(2.4m)보다 훨씬 높다.
    private static void BuildRockArch(Transform places)
    {
        Vector2 center = WideCanyonLayout.ArchCenter;
        Vector2 a = WideCanyonLayout.MainPath[13], b = WideCanyonLayout.MainPath[14];
        Vector2 direction = (b - a).normalized;
        Vector2 across = new Vector2(direction.y, -direction.x);
        Transform arch = new GameObject("RockArch").transform;
        arch.SetParent(places, false);
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_A", 1, 0.16f, 21);
        float groundY = WideCanyonLayout.Height(center.x, center.y);
        Vector3[] tops = new Vector3[2];
        for (int side = 0; side < 2; side++)
        {
            Vector2 foot = center + across * (side == 0 ? -5.2f : 5.2f);
            float footY = WideCanyonLayout.Height(foot.x, foot.y);
            // 기둥: 아래가 넓은 바위 덩어리 넷을 쌓는다 (맨 아래는 땅에 묻힌다)
            float y = footY - 0.6f;
            for (int k = 0; k < 4; k++)
            {
                float radius = 2.1f - k * 0.25f;
                float tall = 1.3f;
                GameObject piece = NatureDecorator.CreateMeshObject("ArchPillar", arch, rock, m.cliffRock,
                    new Vector3(foot.x, y + tall, foot.y), Quaternion.Euler(0f, k * 53f + side * 20f, 0f), new Vector3(radius, tall, radius * 0.9f));
                NatureDecorator.AddSolidCollider(piece);
                y += tall * 1.6f;
            }
            tops[side] = new Vector3(foot.x, Mathf.Max(y, groundY + 7.2f), foot.y);
        }
        // 들보: 두 기둥 꼭대기를 잇는 길쭉한 바위 (아랫면이 땅에서 약 6m)
        Vector3 middle = (tops[0] + tops[1]) * 0.5f;
        Vector3 span = tops[1] - tops[0];
        GameObject beam = NatureDecorator.CreateMeshObject("ArchBeam", arch, rock, m.cliffRock, middle,
            Quaternion.LookRotation(span.normalized, Vector3.up), new Vector3(1.7f, 1.2f, span.magnitude * 0.5f + 1.2f));
        NatureDecorator.AddSolidCollider(beam);
        NatureDecorator.MarkStatic(arch.gameObject);
    }

    // 바위 첨탑: 약 20m 높이로 쌓인 사암 기둥. 맵 어디서든 보이는 길잡이 (CLAUDE.md 11번: 랜드마크)
    private static void BuildRockSpire(Transform places)
    {
        Vector2 spot = WideCanyonLayout.SpireSpot;
        Transform spire = new GameObject("RockSpire").transform;
        spire.SetParent(places, false);
        Mesh rockA = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_A", 1, 0.16f, 21);
        Mesh rockB = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        float y = WideCanyonLayout.Height(spot.x, spot.y) - 1f;
        for (int k = 0; k < 8; k++)
        {
            float radius = 4.2f - k * 0.38f;
            float tall = 1.9f - k * 0.08f;
            // 층마다 조금씩 엇갈려 쌓인 지층처럼
            Vector2 shift = new Vector2(Mathf.Sin(k * 1.7f), Mathf.Cos(k * 2.3f)) * 0.35f;
            GameObject layer = NatureDecorator.CreateMeshObject("SpireLayer", spire, k % 2 == 0 ? rockA : rockB, m.cliffRock,
                new Vector3(spot.x + shift.x, y + tall, spot.y + shift.y), Quaternion.Euler(0f, k * 47f, 0f), new Vector3(radius, tall, radius * 0.92f));
            NatureDecorator.AddSolidCollider(layer);
            y += tall * 1.55f;
        }
        // 발치에 무너져 내린 바위 몇 개
        for (int k = 0; k < 5; k++)
        {
            float angle = k * 1.3f + 0.4f;
            Vector2 p = spot + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 5.6f;
            GameObject fallen = NatureDecorator.CreateMeshObject("SpireRubble", spire, rockB, m.boulder,
                Ground(p) + Vector3.up * 0.25f, Quaternion.Euler(10f, k * 70f, 0f), new Vector3(0.9f, 0.6f, 0.8f) * (1f + (k % 3) * 0.25f));
            NatureDecorator.AddSolidCollider(fallen);
        }
        NatureDecorator.MarkStatic(spire.gameObject);
    }

    // 출구 굴: 본길 끝(북쪽 능선)으로 내려가는 굴. 멀리서 보이게 양옆에 화로와 높은 깃발 (CLAUDE.md 11번)
    private static void BuildExit(Transform places)
    {
        Vector2 mouth = WideCanyonLayout.ExitMouth;
        Vector3 floor = new Vector3(mouth.x, WideCanyonLayout.ExitFloorHeight() + 0.02f, mouth.y);
        PassageMouthBuilder.Build(places, "ExitMouth", MouthRole.Departure, floor, 0f, m, m.cliffRock, 5.6f, 6.8f,
            WideCanyonLayout.ExitTunnelDepth, 41);
        Transform marker = CreatePlace(places, "ExitMarker", mouth + new Vector2(0f, -6f));
        FireBuilder.BuildBrazier(marker, LocalGround(marker, new Vector2(-4.2f, 0f)), m, 1.4f, 7f);
        FireBuilder.BuildBrazier(marker, LocalGround(marker, new Vector2(4.2f, 0f)), m, 1.4f, 7f);
        BuildFlagPole(marker, new Vector2(-5.6f, 1.2f), 5f, 95);
        BuildFlagPole(marker, new Vector2(5.6f, 1.2f), 5f, 96);
    }

    // 본길 갈림목마다 화살표 표지판: 본길 다음 방향을 가리킨다 (갈림길은 표시하지 않는다 = 탐험)
    private static void BuildSignposts(Transform places)
    {
        int[] junctions = { 4, 7, 10, 12 }; // 갈림길이 갈라지는 본길 점
        for (int i = 0; i < junctions.Length; i++)
        {
            Vector2 at = WideCanyonLayout.MainPath[junctions[i]];
            Vector2 next = WideCanyonLayout.MainPath[junctions[i] + 1];
            Vector2 direction = (next - at).normalized;
            Vector2 right = new Vector2(direction.y, -direction.x);
            // 표지판이 갈림길 위에 서지 않게, 양쪽 중 길에서 더 먼 쪽에 세운다
            Vector2 postRight = at + direction * 2.5f + right * 2.8f;
            Vector2 postLeft = at + direction * 2.5f - right * 2.8f;
            Vector2 post = WideCanyonLayout.DistanceFromPaths(postRight.x, postRight.y) >= WideCanyonLayout.DistanceFromPaths(postLeft.x, postLeft.y)
                ? postRight : postLeft;
            SignpostBuilder.Build(places, "MainRouteSign_" + (i + 1), Ground(post), Ground(next), m);
        }
    }

    // ------------------------------------------------------------------ 작은 도움 함수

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
        // 불 둘레 돌: 모닥불 자리 표시 (불은 FireBuilder가 장작·불꽃·빛까지 만든다)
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
        // 밑동을 괴는 돌 두 개 (땅에 박힌 느낌)
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_C", 1, 0.16f, 23);
        NatureDecorator.CreateMeshObject("PoleStone", camp, stone, m.boulder, foot + new Vector3(0.18f, 0.45f, 0.05f), Quaternion.identity,
            new Vector3(0.16f, 0.1f, 0.14f), local: true);
        NatureDecorator.CreateMeshObject("PoleStone", camp, stone, m.boulder, foot + new Vector3(-0.14f, 0.44f, -0.12f), Quaternion.Euler(0f, 70f, 0f),
            new Vector3(0.13f, 0.09f, 0.12f), local: true);
    }
}
