// =============================================================================
// NatureDecorator.cs  (에디터 전용)
// 역할: 테스트 맵에 나무, 바위, 쓰러진 통나무, 풀을 배치한다.
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder가 불러 쓴다.
//       넓은 지역 맵(WideCanyonRegionBuilder)도 Site(땅 높이·길·막힌 곳 규칙)를 바꿔 넣어 같은 나무·바위·풀을 쓴다.
//
// 배치 규칙 (CLAUDE.md 11번):
//   - 모여서 자란다: 나무는 숲 덩어리로, 풀은 나무 밑·바위 옆·길가에 무더기로. 길과 공터는 비워 둔다.
//   - 땅에 붙어 있다: 나무 줄기와 바위는 땅속으로 조금 묻는다. 떠 있는 물건이 없게.
//   - 지형 논리: 절벽, 협곡 바닥, 가파른 비탈에는 풀이 나지 않는다.
//   - 같은 seed(씨앗 숫자)면 항상 같은 배치가 나온다. 다시 만들어도 맵이 바뀌지 않는다.
// =============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class NatureDecorator
{
    /// <summary>
    /// 자연물을 놓을 땅의 규칙 묶음. 맵마다 땅 높이, 길, 못 놓는 곳(협곡·캠프 등)이 달라서 함수로 받는다.
    /// System.Func&lt;A, B, R&gt; = "A, B를 받아 R을 돌려주는 함수"를 담는 칸.
    /// </summary>
    public class Site
    {
        public float halfSize;                                   // 맵 한 변의 절반 (미터). 풀 구역 나누기에 쓴다
        public System.Func<float, float, float> height;          // (x, z) → 땅 높이
        public System.Func<float, float, float> distanceFromPath; // (x, z) → 가장 가까운 길 가운데까지 거리
        public float pathHalfWidth;                              // 길 폭의 절반
        public List<Vector2[]> paths = new List<Vector2[]>();    // 길 꺾은선들 (길가 풀 무더기용)
        // (자리, 여유) → 그 자리에 놓으면 안 되는가 (협곡 가장자리, 캠프 등 맵마다 다른 금지 구역)
        public System.Func<Vector2, float, bool> blocked;
        public float lowestGrassHeight = -2.5f;                  // 이보다 낮은 땅(협곡 바닥 등)에는 풀이 없다
        // 바위·통나무를 놓을 수 있는 가장 가파른 기울기 (1 = 45도). 비탈 한가운데 바위는 떠 보인다 (CLAUDE.md 11번)
        public float maxRockSlope = 99f;

        /// <summary>기본 테스트 맵(80m, 협곡 하나, 캠프 하나)의 규칙</summary>
        public static Site TestMap()
        {
            Site site = new Site
            {
                halfSize = TestMapLayout.MapHalfSize,
                height = TestMapLayout.GetSurfaceHeight,
                distanceFromPath = TestMapLayout.DistanceFromPath,
                pathHalfWidth = TestMapLayout.PathHalfWidth,
                blocked = (position, margin) =>
                    TestMapLayout.DistanceFromChasm(position.x, position.y) < TestMapLayout.ChasmTopHalfWidthAt(position.x) + 0.9f + margin
                    || (position - TestMapLayout.CampCenter).magnitude < TestMapLayout.CampRadius + Mathf.Max(0f, margin - 0.5f),
            };
            site.paths.Add(TestMapLayout.PathPoints);
            return site;
        }
    }

    // 비워 둬야 할 자리 (함정, 보물, 다리 끝, 바위 계단 등). 이 원 안에는 나무·풀을 두지 않는다.
    public struct ClearSpot
    {
        public Vector2 center;
        public float radius;

        public ClearSpot(Vector2 center, float radius)
        {
            this.center = center;
            this.radius = radius;
        }
    }

    private const int Seed = 1212;
    private const float GrassChunkSize = 16f;      // 풀 구역 한 변 (미터). 카메라 밖 구역은 통째로 건너뛴다
    private const int MaxTuftsPerChunk = 1000;     // GPU에 한 번에 보내는 풀 수 상한

    private readonly TestMapMaterials materials;
    private readonly List<ClearSpot> clearSpots;
    private readonly System.Random random;
    private readonly Site site;

    // 나무와 바위가 놓인 자리. 풀 무더기를 그 주변에 만든다.
    private readonly List<Vector2> treePositions = new List<Vector2>();
    // 나무마다 잎(수관)이 차지하는 반지름. 두 나무의 수관이 서로 뚫고 들어가지 않게 간격을 잴 때 쓴다.
    private readonly List<float> crownRadii = new List<float>();
    private readonly List<bool> treeIsPine = new List<bool>();   // 같은 무리는 같은 종류로 (섞여 꿰뚫어 보이지 않게)
    private readonly List<float> treeTops = new List<float>();   // 나무 꼭대기 높이 (땅 기준). 큰 나무 밑 작은 나무를 낮춘다
    private readonly List<bool> isFallenLog = new List<bool>();  // 쓰러진 통나무 자리 (수관이 없다)

    // 이웃 나무에 맞춰 바꾼 이번 나무의 모양 (CreateTree가 쓴다)
    private struct CrownFit
    {
        public float scale;     // 수관 크기 배율 (0.55~1). 이웃과 많이 겹치면 작고 좁게
        public Vector2 lean;    // 수관이 치우치는 방향과 정도 (월드 x, z). 이웃의 반대쪽 = 빈 하늘 쪽
        public float heightScale; // 줄기 높이 배율. 큰 이웃 밑이면 낮게 (아래층 나무)
    }
    private readonly List<Vector2> rockPositions = new List<Vector2>();

    // 미리 만들어 두고 돌려 쓰는 메시 (모양 몇 가지를 섞어 써서 똑같아 보이지 않게)
    private Mesh[] canopyMeshes;
    private const int RockVariantCount = 3;
    private Mesh[] rockMeshes;   // [종류 * 변형 수 + 변형]
    private Mesh trunkMesh;
    private Mesh pineConeMesh;

    public NatureDecorator(TestMapMaterials materials, List<ClearSpot> clearSpots)
        : this(materials, clearSpots, Site.TestMap(), Seed)
    {
    }

    /// <summary>다른 맵(넓은 지역 등)용: 땅 규칙(site)과 난수 씨앗(seed, MapSeed.Stream에서 받는다)을 넣는다</summary>
    public NatureDecorator(TestMapMaterials materials, List<ClearSpot> clearSpots, Site site, int seed)
    {
        this.materials = materials;
        this.clearSpots = clearSpots;
        this.site = site;
        random = new System.Random(seed);
    }

    public void Build(Transform parent)
    {
        PrepareMeshes();
        Transform trees = CreateGroup("Trees", parent);
        Transform rocks = CreateGroup("Rocks", parent);
        Transform grass = CreateGroup("Grass", parent);

        // 쓰러진 통나무를 먼저 놓는다: 나무를 심을 때 통나무 자리를 피하게 (통나무를 뚫고 자라는 나무가 없게)
        BuildFallenLog(trees, new Vector2(7f, 19f), 25f);
        BuildFallenLog(trees, new Vector2(-17f, -19f), -60f);
        BuildForest(trees);
        BuildBorderTrees(trees);
        BuildRockClusters(rocks);
        BuildGrass(grass);
    }

    /// <summary>
    /// 넓은 맵용: 숲 덩어리 중심, 바위 무더기 중심, 쓰러진 통나무 자리를 받아 놓는다.
    /// pineChance = 숲 덩어리를 소나무로 시작할 확률. treesPerGrove = 덩어리 하나에 심을 나무 수 (최소, 최대).
    /// 마지막에 큰 바위가 만든 자리 둘레와 나무 밑에 풀을 뿌린다.
    /// </summary>
    public void BuildCustom(Transform parent, Vector2[] groveCenters, float groveRadius, Vector2Int treesPerGrove, float pineChance,
        Vector2[] rockClusterCenters, Vector2[] fallenLogs)
    {
        PrepareMeshes();
        Transform trees = CreateGroup("Trees", parent);
        Transform rocks = CreateGroup("Rocks", parent);
        Transform grass = CreateGroup("Grass", parent);
        for (int i = 0; i < fallenLogs.Length; i++)
        {
            if (CanPlaceRock(fallenLogs[i], 2f))
            {
                BuildFallenLog(trees, fallenLogs[i], NextRange(0f, 180f));
            }
        }
        for (int g = 0; g < groveCenters.Length; g++)
        {
            int treeCount = random.Next(treesPerGrove.x, treesPerGrove.y + 1);
            bool grovePine = random.NextDouble() < pineChance;
            for (int attempt = 0; attempt < treeCount * 6 && treeCount > 0; attempt++)
            {
                Vector2 position = groveCenters[g] + RandomInsideCircle(groveRadius);
                if (!CanPlaceTree(position))
                {
                    continue;
                }
                CreateTree(trees, position, PickSpecies(position, grovePine), NextRange(0.9f, 1.3f));
                treeCount--;
            }
        }
        BuildRockClusters(rocks, rockClusterCenters);
        BuildGrass(grass);
    }

    private void PrepareMeshes()
    {
        canopyMeshes = new[]
        {
            NatureMeshLibrary.GetLumpySphere("Lumpy_Canopy_A", 1, 0.12f, 11),
            NatureMeshLibrary.GetLumpySphere("Lumpy_Canopy_B", 1, 0.12f, 12),
            NatureMeshLibrary.GetLumpySphere("Lumpy_Canopy_C", 1, 0.12f, 13),
        };
        // 바위 종류 4개 x 변형 3개 = 12개 메시를 만들어 재사용한다 (돌마다 새 메시를 만들면 용량과 메모리가 늘어난다).
        rockMeshes = new Mesh[4 * RockVariantCount];
        for (int kind = 0; kind < 4; kind++)
        {
            for (int v = 0; v < RockVariantCount; v++)
            {
                NatureMeshLibrary.RockKind rockKind = (NatureMeshLibrary.RockKind)kind;
                rockMeshes[kind * RockVariantCount + v] =
                    NatureMeshLibrary.GetNaturalRock("Rock_" + rockKind + "_" + v, rockKind, 200 + kind * 17 + v * 5);
            }
        }
        trunkMesh = NatureMeshLibrary.GetTaperedCylinder("Trunk_Tree", 0.26f, 0.15f, 1f, 7);
        pineConeMesh = ProceduralMeshLibrary.GetCone("Cone_PineLayer", 1f, 1f, 8);
    }

    // ================================================================ 바위 계단 (점프 연습)

    /// <summary>
    /// 꼭대기가 땅에서 topHeight만큼 높은 바위 하나. 꼭대기 위치를 돌려준다 (보물을 올려 둘 때 쓴다).
    /// </summary>
    public Vector3 CreateStepBoulder(Transform parent, string name, Vector2 position, float topHeight)
    {
        float ground = site.height(position.x, position.y);
        // 세로 반지름: 낮은 바위도 땅속에 충분히 묻히도록 최소 0.9m
        float radiusY = Mathf.Max(0.9f, topHeight * 0.75f);
        float centerY = ground + topHeight - radiusY;
        Vector3 scale = new Vector3(1.8f, radiusY, 1.7f);

        Mesh mesh = NatureMeshLibrary.GetLumpySphere("Lumpy_StepBoulder", 1, 0.05f, 31);
        GameObject boulder = CreateMeshObject(name, parent, mesh, materials.boulder,
            new Vector3(position.x, centerY, position.y), Quaternion.Euler(0f, NextRange(0f, 360f), 0f), scale);
        AddConvexCollider(boulder, mesh);

        rockPositions.Add(position);
        return new Vector3(position.x, centerY + radiusY, position.y);
    }

    // ================================================================ 나무

    private void BuildForest(Transform parent)
    {
        // 숲 덩어리 중심 (손으로 고른 자리: 길과 공터를 피해서 맵의 테두리를 감싸도록)
        Vector2[] groveCenters =
        {
            new Vector2(-15f, 22f), new Vector2(9f, 27f), new Vector2(21f, 18f), new Vector2(-26f, 12f),
            new Vector2(-23f, -15f), new Vector2(26f, -24f), new Vector2(-15f, -30f), new Vector2(28f, -3f),
            new Vector2(14f, -19f), new Vector2(-28f, 28f),
        };

        for (int g = 0; g < groveCenters.Length; g++)
        {
            int treeCount = random.Next(4, 8);
            for (int attempt = 0; attempt < treeCount * 6 && treeCount > 0; attempt++)
            {
                Vector2 offset = RandomInsideCircle(5f);
                Vector2 position = groveCenters[g] + offset;
                bool isPine = PickSpecies(position, random.NextDouble() < 0.3);
                float trunkScale = NextRange(0.9f, 1.25f);
                if (!CanPlaceTree(position))
                {
                    continue;
                }
                CreateTree(parent, position, isPine, trunkScale);
                treeCount--;
            }
        }
    }

    // 맵 가장자리 언덕 위의 나무: 맵 끝을 자연스럽게 가려 준다.
    private void BuildBorderTrees(Transform parent)
    {
        float half = site.halfSize;
        for (int i = 0; i < 70; i++)
        {
            // 네 변 중 하나를 고르고, 가장자리에서 2~6m 안쪽 자리
            int side = random.Next(4);
            float along = NextRange(-half + 2f, half - 2f);
            float inward = NextRange(2f, 6f);
            Vector2 position;
            switch (side)
            {
                case 0: position = new Vector2(along, half - inward); break;
                case 1: position = new Vector2(along, -half + inward); break;
                case 2: position = new Vector2(half - inward, along); break;
                default: position = new Vector2(-half + inward, along); break;
            }
            bool isPine = PickSpecies(position, random.NextDouble() < 0.45);
            float trunkScale = NextRange(0.9f, 1.25f);
            if (!CanPlaceTree(position, allowSlope: true))
            {
                continue;
            }
            CreateTree(parent, position, isPine, trunkScale);
        }
    }

    // 수관 반지름: 소나무는 맨 아래 원뿔 반지름, 둥근 나무는 잎 덩어리 반지름 + 덩어리가 퍼지는 거리
    private const float RoundCrownSpread = 0.85f;
    private static float CrownRadius(bool isPine, float trunkScale)
    {
        return isPine ? PineBaseRadius * trunkScale : RoundLeafMaxSize * trunkScale + RoundCrownSpread;
    }

    private const float PineBaseRadius = 1.5f;   // 소나무 맨 아래 가지층 반지름 (줄기 굵기 1일 때)
    private const float RoundLeafMaxSize = 1.05f; // 둥근 나무 잎 덩어리 하나의 최대 반지름 (줄기 굵기 1일 때)

    // 가까운(3.5m 안) 나무가 있으면 그 나무와 같은 종류로 자란다. 실제 숲처럼 소나무 무리, 활엽수 무리가 생기고,
    // 뾰족한 소나무가 둥근 잎 덩어리를 꿰뚫는 장면이 줄어든다 (테스트 지적).
    private bool PickSpecies(Vector2 position, bool randomChoice)
    {
        int nearest = -1;
        float nearestDistance = 3.5f * 3.5f;
        for (int i = 0; i < treePositions.Count; i++)
        {
            if (isFallenLog[i]) continue; // 통나무는 종류가 없다
            float d = (treePositions[i] - position).sqrMagnitude;
            if (d < nearestDistance)
            {
                nearestDistance = d;
                nearest = i;
            }
        }
        return nearest >= 0 ? treeIsPine[nearest] : randomChoice;
    }

    // 이웃 나무와 겹치는 만큼 이번 나무의 수관을 줄이고, 이웃 반대쪽(빈 하늘)으로 치우치게 하고,
    // 더 큰 이웃 바로 밑이면 키를 낮춘다. 그래서 나무가 촘촘해도 수관이 서로 비켜 자라 하나의 숲 지붕처럼 보인다.
    // (간격만 벌리면 숲이 듬성해진다 → 사용자 의견. 실제 나무도 빛을 찾아 이렇게 자란다)
    private CrownFit FitCrown(Vector2 position, float fullRadius)
    {
        CrownFit fit = new CrownFit { scale = 1f, lean = Vector2.zero, heightScale = 1f };
        float tallestNeighbor = 0f;
        for (int i = 0; i < treePositions.Count; i++)
        {
            if (isFallenLog[i]) continue; // 누운 통나무는 땅에 있어 수관과 만나지 않는다
            Vector2 away = position - treePositions[i];
            float distance = away.magnitude;
            float overlap = crownRadii[i] + fullRadius - distance;
            if (overlap <= 0f || distance < 0.01f)
            {
                continue;
            }
            fit.lean += away / distance * overlap;
            // 이웃 수관 가장자리의 75%까지만 내 수관이 닿게 크기를 줄인다 (가장자리끼리 살짝 섞이는 정도)
            float allowed = distance - crownRadii[i] * 0.75f;
            fit.scale = Mathf.Min(fit.scale, Mathf.Clamp(allowed / fullRadius, 0.55f, 1f));
            tallestNeighbor = Mathf.Max(tallestNeighbor, treeTops[i]);
        }
        // 치우침은 수관 반지름의 45%까지 (줄기에서 너무 멀면 쓰러질 듯 보인다)
        fit.lean = Vector2.ClampMagnitude(fit.lean * 0.5f, fullRadius * 0.45f);
        if (tallestNeighbor > 0f && fit.scale < 0.85f)
        {
            fit.heightScale = 0.75f; // 큰 나무 곁의 아래층 나무
        }
        return fit;
    }

    private bool CanPlaceTree(Vector2 position, bool allowSlope = false)
    {
        if (site.distanceFromPath(position.x, position.y) < site.pathHalfWidth + 1.8f) return false;
        if (site.blocked(position, 1.5f)) return false;
        if (IsInClearSpot(position, 1.5f)) return false;
        if (!allowSlope && GetSlope(position) > 0.45f) return false;

        // 줄기끼리는 1.8m 넘게 떨어진다 (사람이 줄기 사이를 지나갈 수 있게). 수관 겹침은 FitCrown이 모양으로 푼다.
        for (int i = 0; i < treePositions.Count; i++)
        {
            float minimum = isFallenLog[i] ? crownRadii[i] + 0.6f : 1.8f; // 통나무 둘레는 더 넓게 비운다
            if ((treePositions[i] - position).sqrMagnitude < minimum * minimum) return false;
        }
        return true;
    }

    private void CreateTree(Transform parent, Vector2 position, bool isPine, float trunkScale)
    {
        float ground = site.height(position.x, position.y);
        CrownFit fit = FitCrown(position, CrownRadius(isPine, trunkScale));
        float trunkHeight = NextRange(2.4f, 3.4f) * fit.heightScale;

        // 줄기를 땅속 0.3m까지 묻는다. 비탈에서도 뿌리 쪽이 떠 보이지 않게.
        GameObject tree = new GameObject(isPine ? "PineTree" : "RoundTree");
        tree.transform.SetParent(parent, false);
        tree.transform.position = new Vector3(position.x, ground - 0.3f, position.y);
        tree.transform.rotation = Quaternion.Euler(NextRange(-2f, 2f), NextRange(0f, 360f), NextRange(-2f, 2f));

        // 치우칠 방향을 나무의 로컬 방향으로 바꾼다 (나무가 Y축으로 무작위로 돌아가 있어서)
        Vector3 leanLocal3 = tree.transform.InverseTransformDirection(new Vector3(fit.lean.x, 0f, fit.lean.y));
        Vector3 lean = new Vector3(leanLocal3.x, 0f, leanLocal3.z);
        float crownScale = trunkScale * fit.scale;

        // 줄기: 둥근 나무는 빈 쪽으로 살짝 기울고(빛을 찾아 자란 모양) 제각각 조금 휜 듯 서 있다. 소나무는 곧게.
        // 실루엣이 막대처럼 똑같지 않게 하려는 것 (참고: 덩어리진 잎 + 갈라진 가지의 스타일라이즈드 나무)
        Vector3 trunkDirection = Vector3.up;
        if (!isPine)
        {
            Vector2 wobble = RandomInsideCircle(0.07f);
            trunkDirection = (Vector3.up + lean * 0.12f + new Vector3(wobble.x, 0f, wobble.y)).normalized;
        }
        CreateMeshObject("Trunk", tree.transform, trunkMesh, materials.bark,
            Vector3.zero, Quaternion.FromToRotation(Vector3.up, trunkDirection), new Vector3(trunkScale, trunkHeight + 0.3f, trunkScale), local: true);
        // 줄기 꼭대기가 기운 만큼 수관 전체를 옮긴다 (수관이 줄기 끝에 붙어 있게)
        float trunkLength = trunkHeight + 0.3f;
        Vector3 topShift = new Vector3(trunkDirection.x, 0f, trunkDirection.z) * trunkLength;

        if (isPine)
        {
            // 원뿔 4층을 아래부터 점점 작게, 층마다 조금씩 기울이고 돌려 쌓는다 (매끈한 원뿔 탑처럼 보이지 않게).
            // 맨 아래 층 반지름 = PineBaseRadius (간격 계산과 같은 값)
            Material needles = materials.pineNeedles;
            float layerBase = trunkHeight * 0.4f;
            for (int layer = 0; layer < 4; layer++)
            {
                // 이웃이 가까우면 좁고 조금 길쭉하게 (빽빽한 소나무 숲은 가지가 짧고 위로 자란다)
                float radius = (PineBaseRadius - layer * 0.32f) * crownScale;
                float height = (1.45f - layer * 0.18f) * Mathf.Lerp(1.15f, 1f, fit.scale);
                // 아래층 가지는 빈 쪽으로 조금 더 뻗는다 (윗층은 줄기 가까이)
                Vector3 shift = lean * (0.35f * (1f - layer / 3f));
                // 원뿔 메시는 높이의 절반이 기준점이라 그만큼 올린다
                Vector3 local = shift + new Vector3(NextRange(-0.06f, 0.06f), layerBase + layer * 0.85f + height * 0.5f, NextRange(-0.06f, 0.06f));
                CreateMeshObject("Needles_" + layer, tree.transform, pineConeMesh, needles,
                    local, Quaternion.Euler(NextRange(-4f, 4f), layer * 37f, NextRange(-4f, 4f)), new Vector3(radius, height, radius * NextRange(0.88f, 1f)), local: true);
            }
        }
        else
        {
            // 가지 셋이 줄기 끝에서 바깥 위로 뻗고, 가지 끝마다 잎 덩어리가 달린다. 가운데 위에도 하나.
            // (예전엔 큰 덩어리 셋을 한데 뭉쳐 단순한 다면체 덩어리로 보였다 → 테스트 지적. 지금은 가지와 덩어리 사이 틈이 보인다)
            Material[] leafMaterials = { materials.leavesSage, materials.leavesTeal, materials.leavesOlive };
            Material leaves = leafMaterials[random.Next(leafMaterials.Length)];
            float top = trunkHeight + 0.3f;
            float startAngle = NextRange(0f, 360f);
            for (int i = 0; i < 3; i++)
            {
                float angle = (startAngle + i * 120f + NextRange(-20f, 20f)) * Mathf.Deg2Rad;
                Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                // 빈 쪽(lean 방향) 가지는 길게, 이웃 쪽 가지는 짧고 잎도 작게 → 수관이 이웃을 비켜 자란다
                float toward = lean.sqrMagnitude > 0.0001f ? Vector3.Dot(outward, lean.normalized) : 0f;
                float leanAmount = Mathf.Clamp01(lean.magnitude / 0.8f);
                float reach = RoundCrownSpread * NextRange(0.85f, 1f) * fit.scale * (1f + 0.45f * toward * leanAmount);
                // 가지는 줄기 위쪽 두 곳에서 갈라진다 (한 점에서 모두 나오면 우산처럼 보인다)
                float forkHeight = top - (i == 0 ? 1.1f : 0.7f);
                Vector3 branchStart = trunkDirection * forkHeight;
                float size = NextRange(0.8f, RoundLeafMaxSize) * crownScale * (1f + 0.2f * Mathf.Min(0f, toward) * leanAmount);
                // 잎 덩어리 아랫면이 사람 머리 위(땅에서 2.4m)보다 높게: 나무 밑을 지나도 머리가 잎 속에 들어가지 않는다.
                // 나무 기준점은 땅 0.3m 아래라 2.7. 덩어리 아랫면 = 가운데 - 0.8 × size.
                float leafY = Mathf.Max(top + NextRange(-0.1f, 0.3f) + size * 0.3f, 2.7f + size * 0.8f);
                Vector3 leafCenter = topShift + outward * reach + Vector3.up * leafY;
                Vector3 branchEnd = leafCenter - Vector3.up * (size * 0.3f);
                Vector3 along = branchEnd - branchStart;
                // 가지: 줄기와 같은 나무껍질 원기둥. 메시는 위(+Y)로 1m라서 길이만큼 늘리고 가지 방향으로 돌린다.
                CreateMeshObject("Branch_" + i, tree.transform, trunkMesh, materials.bark,
                    branchStart, Quaternion.FromToRotation(Vector3.up, along.normalized),
                    new Vector3(trunkScale * 0.35f, along.magnitude, trunkScale * 0.35f), local: true);

                CreateMeshObject("Leaves_" + i, tree.transform, canopyMeshes[random.Next(canopyMeshes.Length)], leaves,
                    leafCenter, Quaternion.Euler(NextRange(-10f, 10f), NextRange(0f, 360f), 0f),
                    new Vector3(size, size * 0.8f, size * NextRange(0.85f, 1f)), local: true);
            }
            float crownSize = NextRange(0.85f, RoundLeafMaxSize) * crownScale;
            CreateMeshObject("Leaves_Top", tree.transform, canopyMeshes[random.Next(canopyMeshes.Length)], leaves,
                topShift + lean * 0.4f + new Vector3(0f, Mathf.Max(top + 0.75f * fit.scale, 2.7f + crownSize * 0.85f), 0f), Quaternion.Euler(0f, NextRange(0f, 360f), 0f),
                new Vector3(crownSize, crownSize * 0.85f, crownSize), local: true);
        }

        // 줄기에만 부딪힌다 (잎은 지나갈 수 없을 만큼 낮지 않으므로 충돌체 없음)
        CapsuleCollider collider = tree.AddComponent<CapsuleCollider>();
        collider.radius = 0.3f * trunkScale;
        collider.height = trunkHeight + 0.3f;
        collider.center = new Vector3(0f, (trunkHeight + 0.3f) * 0.5f, 0f);

        MarkStatic(tree);
        treePositions.Add(position);
        crownRadii.Add(CrownRadius(isPine, trunkScale) * fit.scale + fit.lean.magnitude * 0.3f);
        treeIsPine.Add(isPine);
        treeTops.Add(trunkHeight + 2f);
        isFallenLog.Add(false);
    }

    // 통나무 끝(x = endX)에 나이테 단면을 붙인다. outward = +1이면 +X쪽 끝, -1이면 -X쪽 끝.
    // 원판은 끝면보다 6mm 바깥으로 나와 껍질 뚜껑을 덮는다 (같은 자리에 겹쳐 깜빡이지 않게).
    private void AddLogEndGrain(Transform log, float endX, float endRadius, float outward)
    {
        float diskRadius = endRadius * 0.9f; // 9각 통나무의 안쪽 반지름(약 0.94배)보다 작게: 옆면 밖으로 삐져나오지 않는다
        Mesh disk = NatureMeshLibrary.GetTaperedCylinder("Log_EndDisk_" + Mathf.RoundToInt(diskRadius * 1000f), diskRadius, diskRadius, 0.012f, 9);
        // 원판 메시는 +Y로 서 있다. Z축으로 -90도(바깥이 +X) 또는 +90도(바깥이 -X) 돌려 끝면에 붙인다
        Quaternion faceOut = Quaternion.Euler(0f, 0f, outward > 0f ? -90f : 90f);
        CreateMeshObject("EndGrain", log, disk, materials.plankLight,
            new Vector3(endX - outward * 0.006f, 0f, 0f), faceOut, Vector3.one, local: true);
        // 나이테 고리: 원판 표면 바로 위. 고리 메시는 XY 평면에 누워 있어 Y축으로 90도 돌리면 X축을 본다
        float surfaceX = endX + outward * 0.007f;
        for (int ring = 1; ring <= 2; ring++)
        {
            float ringRadius = diskRadius * (ring == 1 ? 0.35f : 0.68f);
            Mesh torus = ProceduralMeshLibrary.GetTorus("Torus_LogRing_" + Mathf.RoundToInt(ringRadius * 1000f), ringRadius, 0.006f, 18, 4);
            CreateMeshObject("GrainRing", log, torus, materials.plankDark,
                new Vector3(surfaceX, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1f, 1f, 0.4f), local: true);
        }
    }

    private void BuildFallenLog(Transform parent, Vector2 position, float yawDegrees)
    {
        float ground = site.height(position.x, position.y);
        const float length = 3.6f;
        const float radius = 0.32f;

        // 통나무 반지름의 절반쯤 땅에 묻혀야 "쓰러져서 오래된" 느낌이 난다
        GameObject log = new GameObject("FallenLog");
        log.transform.SetParent(parent, false);
        log.transform.position = new Vector3(position.x, ground + radius * 0.45f, position.y);
        log.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

        // 통나무 전용 메시를 실제 크기로 만든다. 예전에는 나무 줄기 메시(키 1m)를 3.6배 늘려 써서
        // 껍질 질감이 길게 늘어나고 굵은 쪽 끝이 뚫려 보였다 (테스트 지적). 양 끝이 닫힌 원기둥이다.
        const float tipRadius = radius * 0.82f;
        Mesh logMesh = NatureMeshLibrary.GetTaperedCylinder("Log_Fallen", radius, tipRadius, length, 9);
        // 세로 메시를 눕힌다: Z축으로 90도 돌리면 +Y가 -X 방향이 된다. 굵은 끝이 +X, 가는 끝이 -X.
        CreateMeshObject("Log", log.transform, logMesh, materials.bark,
            new Vector3(length * 0.5f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), Vector3.one, local: true);
        // 양 끝 나이테 단면: 밝은 속나무 원판 + 진한 나이테 고리 두 줄 (잘린 나무 끝으로 읽히게)
        AddLogEndGrain(log.transform, length * 0.5f, radius, 1f);
        AddLogEndGrain(log.transform, -length * 0.5f, tipRadius, -1f);

        // 통나무 위 이끼 (납작한 초록 덩어리)
        CreateMeshObject("Moss", log.transform, canopyMeshes[0], materials.boulderMoss,
            new Vector3(0.3f, radius * 0.75f, 0f), Quaternion.identity, new Vector3(0.9f, 0.12f, 0.28f), local: true);

        CapsuleCollider collider = log.AddComponent<CapsuleCollider>();
        collider.direction = 0; // X축 방향으로 누운 캡슐
        collider.radius = radius;
        collider.height = length;

        MarkStatic(log);
        treePositions.Add(position);
        crownRadii.Add(length * 0.5f); // 누운 통나무가 차지하는 반지름 (나무가 통나무를 뚫고 자라지 않게)
        treeIsPine.Add(false);
        treeTops.Add(0f);
        isFallenLog.Add(true);
    }

    // ================================================================ 바위

    private void BuildRockClusters(Transform parent)
    {
        // 바위 무더기 중심: 절벽 근처, 숲 가장자리, 언덕 비탈 (탐험 지형 느낌)
        BuildRockClusters(parent, new[]
        {
            new Vector2(-9f, -1f), new Vector2(11f, 0f), new Vector2(-20f, 3f), new Vector2(22f, 9f),
            new Vector2(6f, 13f), new Vector2(-8f, 14f), new Vector2(15f, -12f), new Vector2(-5f, -18f),
            new Vector2(8f, -30f), new Vector2(-30f, -5f), new Vector2(31f, 26f), new Vector2(-2f, 30f),
        });
    }

    private void BuildRockClusters(Transform parent, Vector2[] clusterCenters)
    {
        for (int c = 0; c < clusterCenters.Length; c++)
        {
            // 한 무더기: 큰 바위 1개 + (가끔) 중간 바위 + 작은 돌 2~3개 + 잔 자갈 5~9개.
            // 크기 편차를 크게 두고 위치는 가우시안(중심에 몰리고 바깥은 드문드문)으로 흩어 덩어리 느낌을 준다.
            Vector2 center = clusterCenters[c];
            if (CanPlaceRock(center, 1.6f))
            {
                // 큰 바위는 판/덩어리/뾰족 중 하나. 무더기마다 다르게 골라 반복감을 줄인다.
                NatureMeshLibrary.RockKind bigKind = PickKind(c % 2 == 0 ? 0 : 1);
                CreateRock(parent, center, bigKind, NextRange(1.2f, 2.1f), true);
            }
            if (random.NextDouble() < 0.6)
            {
                Vector2 position = center + RandomInsideCircle(2.4f);
                if (CanPlaceRock(position, 0.9f))
                {
                    CreateRock(parent, position, PickKind(2), NextRange(0.6f, 1.1f), false);
                }
            }
            int smallCount = random.Next(2, 4);
            for (int i = 0; i < smallCount; i++)
            {
                Vector2 position = center + RandomInsideCircle(3.2f);
                if (CanPlaceRock(position, 0.6f))
                {
                    CreateRock(parent, position, PickKind(2), NextRange(0.25f, 0.5f), false);
                }
            }
            int pebbleCount = random.Next(5, 10);
            for (int i = 0; i < pebbleCount; i++)
            {
                Vector2 position = center + RandomInsideCircle(4f);
                if (CanPlaceRock(position, 0.25f))
                {
                    CreateRock(parent, position, NatureMeshLibrary.RockKind.Round, NextRange(0.06f, 0.16f), false);
                }
            }
        }
    }

    // group 0: 판/덩어리/뾰족(큰 바위), 1: 덩어리/판, 2: 아무 종류
    private NatureMeshLibrary.RockKind PickKind(int group)
    {
        if (group == 0)
        {
            NatureMeshLibrary.RockKind[] big = { NatureMeshLibrary.RockKind.Slab, NatureMeshLibrary.RockKind.Block, NatureMeshLibrary.RockKind.Spire };
            return big[random.Next(big.Length)];
        }
        if (group == 1)
        {
            return random.NextDouble() < 0.5 ? NatureMeshLibrary.RockKind.Block : NatureMeshLibrary.RockKind.Slab;
        }
        return (NatureMeshLibrary.RockKind)random.Next(4);
    }

    private bool CanPlaceRock(Vector2 position, float radius)
    {
        if (site.distanceFromPath(position.x, position.y) < site.pathHalfWidth + radius) return false;
        if (site.blocked(position, radius * 0.5f)) return false;
        if (GetSlope(position) > site.maxRockSlope) return false;
        if (IsInClearSpot(position, radius)) return false;
        return true;
    }

    private void CreateRock(Transform parent, Vector2 position, NatureMeshLibrary.RockKind kind, float size, bool withMoss)
    {
        float ground = site.height(position.x, position.y);
        // 0.7: 메시 크기(반지름 1~1.5)를 기존 바위와 비슷한 폭으로 맞추는 값
        float s = size * 0.7f;
        Vector3 scale = new Vector3(s * NextRange(0.85f, 1.2f), s * NextRange(0.8f, 1.15f), s * NextRange(0.85f, 1.2f));
        Mesh mesh = rockMeshes[(int)kind * RockVariantCount + random.Next(RockVariantCount)];

        // 높이의 30~50%를 땅에 묻는다: 얹힌 것이 아니라 "박힌" 것처럼 보이게 (CLAUDE.md 11번 접지).
        // 가운데 높이 = 땅 + 절반 높이 x (1 - 2 x 묻는 비율)
        float halfHeight = NatureMeshLibrary.GetRockHalfHeight(kind) * scale.y;
        float buried = NextRange(0.3f, 0.5f);
        Vector3 center = new Vector3(position.x, ground + halfHeight * (1f - 2f * buried), position.y);
        GameObject rock = CreateMeshObject("Rock", parent, mesh, materials.boulder,
            center, Quaternion.Euler(NextRange(-14f, 14f), NextRange(0f, 360f), NextRange(-14f, 14f)), scale);

        if (withMoss)
        {
            // 이끼는 해가 덜 드는 윗면에 얇게 덮인다. 바위 안에 반쯤 묻혀 경계가 자연스럽다.
            CreateMeshObject("Moss", rock.transform, mesh, materials.boulderMoss,
                new Vector3(0f, 0.62f, 0f), Quaternion.identity, new Vector3(0.82f, 0.45f, 0.82f), local: true);
        }

        // 밑동에 눕혀 쌓인 마른 풀 (턱덫 덮개와 같은 방식): 바위와 땅의 경계를 풀어 준다.
        // 메시는 크기 단계(작음/보통/큼) 3종만 만들어 재사용한다.
        if (size > 0.3f)
        {
            int bucket = size < 0.7f ? 0 : (size < 1.4f ? 1 : 2);
            float[] radii = { 0.5f, 0.9f, 1.5f };
            int[] counts = { 40, 90, 160 };
            Mesh stalks = NatureMeshLibrary.GetLyingStalkPatch("Stalks_RockBase" + bucket, counts[bucket], radii[bucket], 999f, 300 + bucket);
            GameObject skirt = CreateMeshObject("BaseStalks", parent, stalks, materials.grassTuft,
                new Vector3(position.x, ground, position.y), Quaternion.Euler(0f, NextRange(0f, 360f), 0f), Vector3.one);
            MarkStatic(skirt);
        }

        // 작은 자갈은 발에 걸리지 않게 충돌체를 빼고, 큰 바위만 부딪히게 한다.
        if (size > 0.4f)
        {
            AddConvexCollider(rock, mesh);
        }
        MarkStatic(rock);
        rockPositions.Add(position);
    }

    // ================================================================ 풀

    private void BuildGrass(Transform grassObject)
    {
        Mesh tuft = NatureMeshLibrary.GetGrassTuft("Grass_Tuft", 7, 0.45f, 0.07f, 41);
        List<Vector3> positions = new List<Vector3>();
        List<float> scales = new List<float>();

        // 1) 나무 밑과 바위 옆에 무더기로
        for (int i = 0; i < treePositions.Count; i++)
        {
            if (random.NextDouble() < 0.7)
            {
                AddGrassPatch(positions, scales, treePositions[i] + RandomInsideCircle(1.5f), NextRange(1.2f, 2.4f), random.Next(25, 60));
            }
        }
        for (int i = 0; i < rockPositions.Count; i++)
        {
            AddGrassPatch(positions, scales, rockPositions[i] + RandomInsideCircle(1.2f), NextRange(0.8f, 1.6f), random.Next(12, 30));
        }

        // 2) 길가를 따라 띄엄띄엄 (길 가장자리에서 0.3~1.5m 바깥)
        foreach (Vector2[] path in site.paths)
        for (int i = 0; i < path.Length - 1; i++)
        {
            Vector2 direction = (path[i + 1] - path[i]).normalized;
            Vector2 sideways = new Vector2(-direction.y, direction.x);
            float length = (path[i + 1] - path[i]).magnitude;
            for (float d = 0f; d < length; d += NextRange(2.5f, 5f))
            {
                float sideSign = random.NextDouble() < 0.5 ? -1f : 1f;
                Vector2 edge = path[i] + direction * d + sideways * sideSign * (site.pathHalfWidth + NextRange(0.6f, 1.5f));
                AddGrassPatch(positions, scales, edge, NextRange(0.5f, 1.0f), random.Next(6, 16));
            }
        }

        // 3) 넓은 풀밭에 듬성듬성 (빈 땅이 너무 밋밋하지 않게, 하지만 지저분하지 않을 만큼만)
        // 맵 넓이에 맞춰 개수를 늘린다 (80m 맵 = 350곳)
        int scatterCount = Mathf.RoundToInt(350f * (site.halfSize * site.halfSize) / (40f * 40f));
        float scatterHalf = site.halfSize - 6f;
        for (int i = 0; i < scatterCount; i++)
        {
            Vector2 position = new Vector2(NextRange(-scatterHalf, scatterHalf), NextRange(-scatterHalf, scatterHalf));
            AddGrassPatch(positions, scales, position, 0.4f, random.Next(1, 4));
        }

        // 4) 구역별로 나눠 담는다
        List<InstancedGrassRenderer.GrassChunk> chunks = MakeChunks(positions, scales);
        InstancedGrassRenderer renderer = grassObject.gameObject.AddComponent<InstancedGrassRenderer>();
        renderer.SetGrass(tuft, materials.grassTuft, chunks);
        Debug.Log("[NatureDecorator] 풀 " + positions.Count + "포기, 구역 " + chunks.Count + "개");
    }

    // center 주변 radius 안에 count포기를 뿌린다. 가운데에 몰리고 가장자리로 갈수록 듬성듬성.
    private void AddGrassPatch(List<Vector3> positions, List<float> scales, Vector2 center, float radius, int count)
    {
        for (int i = 0; i < count; i++)
        {
            // 두 난수를 곱하면 0 근처 값이 많이 나온다 → 가운데가 빽빽한 무더기
            float distance = radius * (float)random.NextDouble() * (float)random.NextDouble() * 1.6f;
            float angle = NextRange(0f, Mathf.PI * 2f);
            Vector2 position = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            if (!CanPlaceGrass(position))
            {
                continue;
            }
            float ground = site.height(position.x, position.y);
            positions.Add(new Vector3(position.x, ground - 0.03f, position.y));
            scales.Add(NextRange(0.7f, 1.3f));
        }
    }

    private bool CanPlaceGrass(Vector2 position)
    {
        float edge = site.halfSize - 0.5f;
        if (Mathf.Abs(position.x) > edge || Mathf.Abs(position.y) > edge) return false;
        if (site.distanceFromPath(position.x, position.y) < site.pathHalfWidth + 0.15f) return false;
        // 절벽 끝 1m 안과 협곡 안에는 풀이 없다 (흙이 무너져 내린 자리)
        if (site.blocked(position, 1f)) return false;
        if (site.height(position.x, position.y) < site.lowestGrassHeight) return false;
        if (GetSlope(position) > 0.6f) return false;   // 가파른 비탈
        if (IsInClearSpot(position, 0f)) return false;
        return true;
    }

    private List<InstancedGrassRenderer.GrassChunk> MakeChunks(List<Vector3> positions, List<float> scales)
    {
        int cellsPerSide = Mathf.CeilToInt(site.halfSize * 2f / GrassChunkSize);
        List<Matrix4x4>[] cells = new List<Matrix4x4>[cellsPerSide * cellsPerSide];
        for (int i = 0; i < positions.Count; i++)
        {
            Vector3 p = positions[i];
            int cx = Mathf.Clamp((int)((p.x + site.halfSize) / GrassChunkSize), 0, cellsPerSide - 1);
            int cz = Mathf.Clamp((int)((p.z + site.halfSize) / GrassChunkSize), 0, cellsPerSide - 1);
            int index = cz * cellsPerSide + cx;
            if (cells[index] == null)
            {
                cells[index] = new List<Matrix4x4>();
            }
            Quaternion rotation = Quaternion.Euler(NextRange(-6f, 6f), NextRange(0f, 360f), NextRange(-6f, 6f));
            float s = scales[i];
            cells[index].Add(Matrix4x4.TRS(p, rotation, new Vector3(s, s * NextRange(0.85f, 1.2f), s)));
        }

        List<InstancedGrassRenderer.GrassChunk> chunks = new List<InstancedGrassRenderer.GrassChunk>();
        for (int i = 0; i < cells.Length; i++)
        {
            List<Matrix4x4> cell = cells[i];
            if (cell == null)
            {
                continue;
            }
            // 한 구역이 너무 많으면 여러 덩어리로 자른다
            for (int start = 0; start < cell.Count; start += MaxTuftsPerChunk)
            {
                int count = Mathf.Min(MaxTuftsPerChunk, cell.Count - start);
                Matrix4x4[] matrices = cell.GetRange(start, count).ToArray();
                Bounds bounds = new Bounds(matrices[0].GetColumn(3), Vector3.one);
                for (int m = 1; m < matrices.Length; m++)
                {
                    bounds.Encapsulate(matrices[m].GetColumn(3));
                }
                bounds.Expand(1.2f); // 풀 높이와 기울기만큼 여유
                chunks.Add(new InstancedGrassRenderer.GrassChunk { bounds = bounds, matrices = matrices });
            }
        }
        return chunks;
    }

    // ================================================================ 도움 함수

    private bool IsInClearSpot(Vector2 position, float margin)
    {
        for (int i = 0; i < clearSpots.Count; i++)
        {
            float r = clearSpots[i].radius + margin;
            if ((clearSpots[i].center - position).sqrMagnitude < r * r)
            {
                return true;
            }
        }
        return false;
    }

    // 기울기: 0.5m 옆 높이 차이 / 거리. 1이면 45도.
    private float GetSlope(Vector2 position)
    {
        const float step = 0.5f;
        float dx = site.height(position.x + step, position.y) - site.height(position.x - step, position.y);
        float dz = site.height(position.x, position.y + step) - site.height(position.x, position.y - step);
        return new Vector2(dx, dz).magnitude / (step * 2f);
    }

    private Vector2 RandomInsideCircle(float radius)
    {
        float angle = NextRange(0f, Mathf.PI * 2f);
        float distance = radius * Mathf.Sqrt((float)random.NextDouble());
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
    }

    private float NextRange(float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }

    private static Transform CreateGroup(string name, Transform parent)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        return group;
    }

    public static GameObject CreateMeshObject(string name, Transform parent, Mesh mesh, Material material,
        Vector3 position, Quaternion rotation, Vector3 scale, bool local = false)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        if (local)
        {
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
        }
        else
        {
            go.transform.SetPositionAndRotation(position, rotation);
        }
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    private static void AddConvexCollider(GameObject target, Mesh mesh)
    {
        if (mesh.name.Contains("Spire"))
        {
            // 첨탑은 면이 많아 볼록 껍질이 한도(256면)를 넘어 Console에 경고가 났다 (2026-12-13 테스트: Rock_Spire_2).
            // 길고 가는 모양이라 세운 캡슐 하나로 대신한다: 껍질 계산이 없어 싸고 경고도 없다.
            // 위로 갈수록 가는 모양이라 반지름은 밑동 폭의 0.4배로 잡아 허공에 부딪히지 않게 한다.
            Bounds bounds = mesh.bounds;
            CapsuleCollider capsule = target.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.center = bounds.center;
            capsule.height = bounds.size.y;
            capsule.radius = Mathf.Min(bounds.size.x, bounds.size.z) * 0.4f;
            return;
        }
        // 볼록(Convex) 충돌체: 모양을 감싸는 볼록한 껍질로 계산해서 오목한 메시보다 훨씬 싸다.
        MeshCollider collider = target.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        collider.convex = true;
    }

    /// <summary>
    /// 단단한 물체(바위, 큰 돌, 통나무 같은 것)로 만든다: 이 물체의 메시를 감싸는 볼록 충돌체를 단다.
    /// 뚫림/안 뚫림 기준 (CLAUDE.md 11번): 무릎 높이(약 0.25m) 이상 돌·바위·나무·구조물은 안 뚫리게,
    /// 풀·낮은 덤불·작은 자갈·천 끝·빛·연기는 뚫리게 둔다.
    /// </summary>
    public static void AddSolidCollider(GameObject target)
    {
        MeshFilter filter = target.GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh != null && target.GetComponent<Collider>() == null)
        {
            AddConvexCollider(target, filter.sharedMesh);
        }
    }

    public static void MarkStatic(GameObject root)
    {
        // 움직이지 않는 물체는 Static으로 표시해 유니티가 묶어서 한 번에 그리게(정적 배칭) 한다.
        Transform[] all = root.GetComponentsInChildren<Transform>();
        for (int i = 0; i < all.Length; i++)
        {
            GameObjectUtility.SetStaticEditorFlags(all[i].gameObject, StaticEditorFlags.BatchingStatic);
        }
    }
}
