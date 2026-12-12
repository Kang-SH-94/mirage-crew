// =============================================================================
// NatureDecorator.cs  (에디터 전용)
// 역할: 테스트 맵에 나무, 바위, 쓰러진 통나무, 풀을 배치한다.
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder가 불러 쓴다.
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
    private readonly System.Random random = new System.Random(Seed);

    // 나무와 바위가 놓인 자리. 풀 무더기를 그 주변에 만든다.
    private readonly List<Vector2> treePositions = new List<Vector2>();
    private readonly List<Vector2> rockPositions = new List<Vector2>();

    // 미리 만들어 두고 돌려 쓰는 메시 (모양 몇 가지를 섞어 써서 똑같아 보이지 않게)
    private Mesh[] canopyMeshes;
    private Mesh[] rockMeshes;
    private Mesh trunkMesh;
    private Mesh pineConeMesh;

    public NatureDecorator(TestMapMaterials materials, List<ClearSpot> clearSpots)
    {
        this.materials = materials;
        this.clearSpots = clearSpots;
    }

    public void Build(Transform parent)
    {
        canopyMeshes = new[]
        {
            NatureMeshLibrary.GetLumpySphere("Lumpy_Canopy_A", 1, 0.12f, 11),
            NatureMeshLibrary.GetLumpySphere("Lumpy_Canopy_B", 1, 0.12f, 12),
            NatureMeshLibrary.GetLumpySphere("Lumpy_Canopy_C", 1, 0.12f, 13),
        };
        rockMeshes = new[]
        {
            NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_A", 1, 0.16f, 21),
            NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22),
            NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_C", 1, 0.16f, 23),
        };
        trunkMesh = NatureMeshLibrary.GetTaperedCylinder("Trunk_Tree", 0.26f, 0.15f, 1f, 7);
        pineConeMesh = ProceduralMeshLibrary.GetCone("Cone_PineLayer", 1f, 1f, 8);

        Transform trees = CreateGroup("Trees", parent);
        Transform rocks = CreateGroup("Rocks", parent);
        Transform grass = CreateGroup("Grass", parent);

        BuildForest(trees);
        BuildBorderTrees(trees);
        BuildRockClusters(rocks);
        BuildFallenLog(trees, new Vector2(7f, 19f), 25f);
        BuildFallenLog(trees, new Vector2(-17f, -19f), -60f);
        BuildGrass(grass);
    }

    // ================================================================ 바위 계단 (점프 연습)

    /// <summary>
    /// 꼭대기가 땅에서 topHeight만큼 높은 바위 하나. 꼭대기 위치를 돌려준다 (보물을 올려 둘 때 쓴다).
    /// </summary>
    public Vector3 CreateStepBoulder(Transform parent, string name, Vector2 position, float topHeight)
    {
        float ground = TestMapLayout.GetSurfaceHeight(position.x, position.y);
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
                if (!CanPlaceTree(position))
                {
                    continue;
                }
                CreateTree(parent, position, random.NextDouble() < 0.3);
                treeCount--;
            }
        }
    }

    // 맵 가장자리 언덕 위의 나무: 맵 끝을 자연스럽게 가려 준다.
    private void BuildBorderTrees(Transform parent)
    {
        float half = TestMapLayout.MapHalfSize;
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
            if (!CanPlaceTree(position, allowSlope: true))
            {
                continue;
            }
            CreateTree(parent, position, random.NextDouble() < 0.45);
        }
    }

    private bool CanPlaceTree(Vector2 position, bool allowSlope = false)
    {
        if (TestMapLayout.DistanceFromPath(position.x, position.y) < TestMapLayout.PathHalfWidth + 1.8f) return false;
        if (TestMapLayout.DistanceFromChasm(position.x, position.y) < TestMapLayout.ChasmTopHalfWidthAt(position.x) + 0.9f + 1.5f) return false;
        if ((position - TestMapLayout.CampCenter).magnitude < TestMapLayout.CampRadius + 1f) return false;
        if (IsInClearSpot(position, 1.5f)) return false;
        if (!allowSlope && GetSlope(position) > 0.45f) return false;

        // 나무끼리 너무 붙지 않게 (줄기 사이 최소 2.2m)
        for (int i = 0; i < treePositions.Count; i++)
        {
            if ((treePositions[i] - position).sqrMagnitude < 2.2f * 2.2f) return false;
        }
        return true;
    }

    private void CreateTree(Transform parent, Vector2 position, bool isPine)
    {
        float ground = TestMapLayout.GetSurfaceHeight(position.x, position.y);
        float trunkHeight = NextRange(2.4f, 3.4f);
        float trunkScale = NextRange(0.9f, 1.25f);

        // 줄기를 땅속 0.3m까지 묻는다. 비탈에서도 뿌리 쪽이 떠 보이지 않게.
        GameObject tree = new GameObject(isPine ? "PineTree" : "RoundTree");
        tree.transform.SetParent(parent, false);
        tree.transform.position = new Vector3(position.x, ground - 0.3f, position.y);
        tree.transform.rotation = Quaternion.Euler(NextRange(-2f, 2f), NextRange(0f, 360f), NextRange(-2f, 2f));

        CreateMeshObject("Trunk", tree.transform, trunkMesh, materials.bark,
            Vector3.zero, Quaternion.identity, new Vector3(trunkScale, trunkHeight + 0.3f, trunkScale), local: true);

        if (isPine)
        {
            // 원뿔 3층을 아래부터 점점 작게 쌓는다
            Material needles = materials.pineNeedles;
            float layerBase = trunkHeight * 0.45f;
            for (int layer = 0; layer < 3; layer++)
            {
                float radius = (1.6f - layer * 0.4f) * trunkScale;
                float height = 1.7f - layer * 0.25f;
                // 원뿔 메시는 높이의 절반이 기준점이라 그만큼 올린다
                Vector3 local = new Vector3(0f, layerBase + layer * 1.05f + height * 0.5f, 0f);
                CreateMeshObject("Needles_" + layer, tree.transform, pineConeMesh, needles,
                    local, Quaternion.Euler(0f, layer * 25f, 0f), new Vector3(radius, height, radius), local: true);
            }
        }
        else
        {
            // 잎 덩어리 3개를 줄기 끝 주변에 겹쳐 둥근 나무 모양을 만든다
            Material[] leafMaterials = { materials.leavesSage, materials.leavesTeal, materials.leavesOlive };
            Material leaves = leafMaterials[random.Next(leafMaterials.Length)];
            float top = trunkHeight + 0.3f;
            for (int i = 0; i < 3; i++)
            {
                float size = NextRange(1.2f, 1.7f) * trunkScale;
                Vector2 spread = RandomInsideCircle(0.7f);
                Vector3 local = new Vector3(spread.x, top + NextRange(-0.2f, 0.5f), spread.y);
                CreateMeshObject("Leaves_" + i, tree.transform, canopyMeshes[random.Next(canopyMeshes.Length)], leaves,
                    local, Quaternion.Euler(0f, NextRange(0f, 360f), 0f), new Vector3(size, size * 0.85f, size), local: true);
            }
        }

        // 줄기에만 부딪힌다 (잎은 지나갈 수 없을 만큼 낮지 않으므로 충돌체 없음)
        CapsuleCollider collider = tree.AddComponent<CapsuleCollider>();
        collider.radius = 0.3f * trunkScale;
        collider.height = trunkHeight + 0.3f;
        collider.center = new Vector3(0f, (trunkHeight + 0.3f) * 0.5f, 0f);

        MarkStatic(tree);
        treePositions.Add(position);
    }

    private void BuildFallenLog(Transform parent, Vector2 position, float yawDegrees)
    {
        float ground = TestMapLayout.GetSurfaceHeight(position.x, position.y);
        const float length = 3.6f;
        const float radius = 0.32f;

        // 통나무 반지름의 절반쯤 땅에 묻혀야 "쓰러져서 오래된" 느낌이 난다
        GameObject log = new GameObject("FallenLog");
        log.transform.SetParent(parent, false);
        log.transform.position = new Vector3(position.x, ground + radius * 0.45f, position.y);
        log.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

        // 줄기 메시(세로)를 눕힌다: Z축으로 90도 돌리면 +Y가 -X 방향이 된다. 길이의 절반만큼 옮겨 가운데를 맞춘다.
        CreateMeshObject("Log", log.transform, trunkMesh, materials.bark,
            new Vector3(length * 0.5f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f),
            new Vector3(radius / 0.26f, length, radius / 0.26f), local: true);

        // 통나무 위 이끼 (납작한 초록 덩어리)
        CreateMeshObject("Moss", log.transform, canopyMeshes[0], materials.boulderMoss,
            new Vector3(0.3f, radius * 0.75f, 0f), Quaternion.identity, new Vector3(0.9f, 0.12f, 0.28f), local: true);

        CapsuleCollider collider = log.AddComponent<CapsuleCollider>();
        collider.direction = 0; // X축 방향으로 누운 캡슐
        collider.radius = radius;
        collider.height = length;

        MarkStatic(log);
        treePositions.Add(position);
    }

    // ================================================================ 바위

    private void BuildRockClusters(Transform parent)
    {
        // 바위 무더기 중심: 절벽 근처, 숲 가장자리, 언덕 비탈 (탐험 지형 느낌)
        Vector2[] clusterCenters =
        {
            new Vector2(-9f, -1f), new Vector2(11f, 0f), new Vector2(-20f, 3f), new Vector2(22f, 9f),
            new Vector2(6f, 13f), new Vector2(-8f, 14f), new Vector2(15f, -12f), new Vector2(-5f, -18f),
            new Vector2(8f, -30f), new Vector2(-30f, -5f), new Vector2(31f, 26f), new Vector2(-2f, 30f),
        };

        for (int c = 0; c < clusterCenters.Length; c++)
        {
            // 큰 바위 1개 + 작은 바위 2~4개
            Vector2 center = clusterCenters[c];
            if (CanPlaceRock(center, 1.6f))
            {
                CreateRock(parent, center, NextRange(1.2f, 1.8f), true);
            }
            int smallCount = random.Next(2, 5);
            for (int i = 0; i < smallCount; i++)
            {
                Vector2 position = center + RandomInsideCircle(2.6f);
                if (CanPlaceRock(position, 0.6f))
                {
                    CreateRock(parent, position, NextRange(0.35f, 0.7f), false);
                }
            }
        }
    }

    private bool CanPlaceRock(Vector2 position, float radius)
    {
        if (TestMapLayout.DistanceFromPath(position.x, position.y) < TestMapLayout.PathHalfWidth + radius) return false;
        if (TestMapLayout.DistanceFromChasm(position.x, position.y) < TestMapLayout.ChasmTopHalfWidthAt(position.x) + 0.9f + radius * 0.5f) return false;
        if ((position - TestMapLayout.CampCenter).magnitude < TestMapLayout.CampRadius) return false;
        if (IsInClearSpot(position, radius)) return false;
        return true;
    }

    private void CreateRock(Transform parent, Vector2 position, float size, bool withMoss)
    {
        float ground = TestMapLayout.GetSurfaceHeight(position.x, position.y);
        Vector3 scale = new Vector3(size * NextRange(0.9f, 1.3f), size * NextRange(0.55f, 0.8f), size * NextRange(0.9f, 1.2f));
        Mesh mesh = rockMeshes[random.Next(rockMeshes.Length)];

        // 바위 높이(지름 = 반지름 x 2)의 30%를 땅에 묻는다: 땅 위에 "얹힌" 것이 아니라 "박힌" 것처럼 보이게.
        // 가운데 높이 = 땅 - 0.6 x 반지름 + 반지름 = 땅 + 0.4 x 반지름
        Vector3 center = new Vector3(position.x, ground + scale.y * 0.4f, position.y);
        GameObject rock = CreateMeshObject("Rock", parent, mesh, materials.boulder,
            center, Quaternion.Euler(NextRange(-8f, 8f), NextRange(0f, 360f), NextRange(-8f, 8f)), scale);

        if (withMoss)
        {
            // 이끼는 해가 덜 드는 윗면에 얇게 덮인다. 바위 안에 반쯤 묻혀 경계가 자연스럽다.
            CreateMeshObject("Moss", rock.transform, mesh, materials.boulderMoss,
                new Vector3(0f, 0.62f, 0f), Quaternion.identity, new Vector3(0.82f, 0.45f, 0.82f), local: true);
        }

        // 작은 자갈은 발에 걸리지 않게 충돌체를 빼고, 큰 바위만 부딪히게 한다.
        if (scale.y > 0.4f)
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
        Vector2[] path = TestMapLayout.PathPoints;
        for (int i = 0; i < path.Length - 1; i++)
        {
            Vector2 direction = (path[i + 1] - path[i]).normalized;
            Vector2 sideways = new Vector2(-direction.y, direction.x);
            float length = (path[i + 1] - path[i]).magnitude;
            for (float d = 0f; d < length; d += NextRange(2.5f, 5f))
            {
                float sideSign = random.NextDouble() < 0.5 ? -1f : 1f;
                Vector2 edge = path[i] + direction * d + sideways * sideSign * (TestMapLayout.PathHalfWidth + NextRange(0.6f, 1.5f));
                AddGrassPatch(positions, scales, edge, NextRange(0.5f, 1.0f), random.Next(6, 16));
            }
        }

        // 3) 넓은 풀밭에 듬성듬성 (빈 땅이 너무 밋밋하지 않게, 하지만 지저분하지 않을 만큼만)
        for (int i = 0; i < 350; i++)
        {
            Vector2 position = new Vector2(NextRange(-34f, 34f), NextRange(-34f, 34f));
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
            float ground = TestMapLayout.GetSurfaceHeight(position.x, position.y);
            positions.Add(new Vector3(position.x, ground - 0.03f, position.y));
            scales.Add(NextRange(0.7f, 1.3f));
        }
    }

    private bool CanPlaceGrass(Vector2 position)
    {
        float edge = TestMapLayout.MapHalfSize - 0.5f;
        if (Mathf.Abs(position.x) > edge || Mathf.Abs(position.y) > edge) return false;
        if (TestMapLayout.DistanceFromPath(position.x, position.y) < TestMapLayout.PathHalfWidth + 0.15f) return false;
        // 절벽 끝 1m 안과 협곡 안에는 풀이 없다 (흙이 무너져 내린 자리)
        if (TestMapLayout.DistanceFromChasm(position.x, position.y) < TestMapLayout.ChasmTopHalfWidthAt(position.x) + 0.9f + 1f) return false;
        if (TestMapLayout.GetSurfaceHeight(position.x, position.y) < -2.5f) return false;
        if (GetSlope(position) > 0.6f) return false;   // 가파른 비탈
        if (IsInClearSpot(position, 0f)) return false;
        return true;
    }

    private List<InstancedGrassRenderer.GrassChunk> MakeChunks(List<Vector3> positions, List<float> scales)
    {
        int cellsPerSide = Mathf.CeilToInt(TestMapLayout.MapHalfSize * 2f / GrassChunkSize);
        List<Matrix4x4>[] cells = new List<Matrix4x4>[cellsPerSide * cellsPerSide];
        for (int i = 0; i < positions.Count; i++)
        {
            Vector3 p = positions[i];
            int cx = Mathf.Clamp((int)((p.x + TestMapLayout.MapHalfSize) / GrassChunkSize), 0, cellsPerSide - 1);
            int cz = Mathf.Clamp((int)((p.z + TestMapLayout.MapHalfSize) / GrassChunkSize), 0, cellsPerSide - 1);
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
    private static float GetSlope(Vector2 position)
    {
        const float step = 0.5f;
        float dx = TestMapLayout.GetSurfaceHeight(position.x + step, position.y) - TestMapLayout.GetSurfaceHeight(position.x - step, position.y);
        float dz = TestMapLayout.GetSurfaceHeight(position.x, position.y + step) - TestMapLayout.GetSurfaceHeight(position.x, position.y - step);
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
        // 볼록(Convex) 충돌체: 모양을 감싸는 볼록한 껍질로 계산해서 오목한 메시보다 훨씬 싸다.
        MeshCollider collider = target.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        collider.convex = true;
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
