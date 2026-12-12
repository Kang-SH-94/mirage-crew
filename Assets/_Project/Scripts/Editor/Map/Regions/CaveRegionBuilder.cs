// =============================================================================
// CaveRegionBuilder.cs  (에디터 전용)
// 역할: D 어두운 동굴 지역을 만든다. 구불구불 내려가는 굴(입구 방 → 좁은 굴 → 큰 방 → 좁은 굴 → 출구 방).
//       큰 방에서 동쪽으로 막다른 곁굴이 갈라진다 (끝에 보물). 갈림길 벽에는 출구 쪽을 가리키는 분필 화살표와 돌무더기.
//       입구와 출구 천장에는 틈이 뚫려 저녁빛이 내려오고, 출구 틈에는 사다리가 걸쳐 있다.
//       종유석(천장)·석순(벽 밑), 굴러 떨어진 바위, 희미하게 빛나는 버섯, 가시 발판 함정, 보물, 환각 후보 자리.
// 붙이는 곳: 어디에도 붙이지 않는다. RegionContentBuilder.Build(RegionStyle.Cave, ...)가 부른다.
// 시안: 프로젝트 파일 art-mock/region-cave-*.png
//
// 굴 만드는 법 (튜브):
//   중심선(PathPoints)을 부드러운 곡선으로 0.6m마다 나누고, 점마다 가로로 넓적한 타원 고리를 세운다.
//   고리 아래쪽(바닥보다 낮은 부분)은 바닥 높이로 눌러서 평평한 길이 된다. 벽·천장은 노이즈로 울퉁불퉁하게.
//   고리들을 이어 붙이면 안쪽을 보는 굴 하나가 된다. 바닥은 걷기 쉽게 노이즈를 넣지 않는다.
//
// 성능: 굴은 여러 토막(메시)으로 나눠서, 카메라에 안 보이는 토막은 그리지 않게 한다 (화면 밖 잘라내기).
//       조명은 그림자 없는 점 조명만 쓴다. 대원 랜턴이 주된 빛이다.
// 그래픽 규칙 (CLAUDE.md 11번): 풀은 천장 틈 빛이 닿는 곳에만, 바위·석순은 벽 밑에 덩어리로, 길 가운데는 비운다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class CaveRegionBuilder
{
    // 굴 중심선 (기준점 기준, 미터). y = 그 자리 바닥 높이.
    // 평지만 걷지 않게 오르내림을 넣었다: 입구에서 가파르게 내려갔다(-3m) → 큰 방으로 다시 올라가고(+1.5m)
    // → 출구 쪽으로 길게 내려간다(-5m). 가장 가파른 곳은 약 20도 (CharacterController가 오를 수 있는 기울기 안).
    // 곁굴은 큰 방에서 위로 3m 올라가며, 중간에 바위 턱(점프 0.9m)이 있다.
    private static readonly Vector3[] PathPoints =
    {
        new Vector3(0f, 0f, -4f),
        new Vector3(0f, 0f, 2f),       // 입구 방 (천장 틈 아래로 내려왔다)
        new Vector3(0.5f, -3f, 11f),   // 내리막 굴
        new Vector3(6f, -1.5f, 20f),   // 큰 방 (오르막 끝, 빛 버섯, 바위)
        new Vector3(6f, -3.5f, 31f),   // 다시 내리막
        new Vector3(0.5f, -6.5f, 40f), // 출구 방 (사다리)
        new Vector3(0f, -6.5f, 46f),
    };

    // 중심선 점마다 굴 크기 (반지름, 미터). 바닥 폭은 대략 반지름 × 2.
    private static readonly float[] PathRadii = { 3.2f, 3.4f, 2.6f, 4.6f, 2.7f, 3.6f, 3.4f };

    // 곁굴(막다른 길): 큰 방 동쪽 벽에서 갈라져 조금 올라갔다 끝난다. 끝에 보물.
    private static readonly Vector3[] BranchPoints =
    {
        new Vector3(5f, -1.5f, 21f),
        new Vector3(9f, -1.0f, 22f),
        new Vector3(14f, 0.5f, 25f),   // 오르막
        new Vector3(18f, 1.5f, 24f),   // 막다른 끝은 큰 방보다 3m 높다
        new Vector3(20f, 1.5f, 23f),
    };
    private static readonly float[] BranchRadii = { 2.4f, 2.3f, 2.1f, 2.6f, 2.4f };

    private const int RingSides = 32;          // 고리 하나의 점 수. 많을수록 매끈하지만 무겁다
    private const float RingSpacing = 0.6f;    // 고리 사이 거리 (미터)
    private const int RingsPerChunk = 24;      // 토막 하나에 든 고리 수 (약 14m)
    private const float WidthScale = 1.25f;    // 굴을 가로로 넓적하게 (사람이 지나다니는 굴)
    private const float NoiseStrength = 1.1f;  // 벽·천장 울퉁불퉁함 (미터)

    // 천장 틈: 입구 쪽 거리, 출구 쪽 거리 (중심선을 따라 잰 미터), 틈 반지름
    private const float EntranceHoleDistance = 6f;
    private const float ExitHoleDistance = 45f;
    private const float HoleRadius = 1.3f;

    /// <summary>굴 하나 (본굴 또는 곁굴): 중심선을 고르게 나눈 점들과 그 자리의 크기.</summary>
    private class Tunnel
    {
        public string name;
        public readonly List<Vector3> centers = new List<Vector3>();   // 바닥 가운데 점
        public readonly List<Vector3> sides = new List<Vector3>();     // 오른쪽 방향 (수평)
        public readonly List<float> radii = new List<float>();
        public readonly List<float> distances = new List<float>();     // 시작점부터 중심선을 따라 잰 거리
        public Vector3[,] ring;                                          // 고리 점 [고리, 둘레]
    }

    private static Tunnel main;
    private static Tunnel branch;

    public static RegionBuildResult Build(Transform parent, Vector3 origin, TestMapMaterials materials)
    {
        RegionMeshKit.ResetCache();
        Transform root = new GameObject("Region_Cave").transform;
        root.SetParent(parent, false);
        root.position = origin;

        main = SamplePath("Main", PathPoints, PathRadii, origin);
        branch = SamplePath("Branch", BranchPoints, BranchRadii, origin);
        Vector3 entranceHole = PointAt(main, EntranceHoleDistance, 0f);
        Vector3 exitHole = PointAt(main, ExitHoleDistance - 4f, 0f);
        Vector3[] holes = { entranceHole, exitHole };

        // 1) 굴 (벽·천장·바닥). 본굴과 곁굴이 만나는 곳은 서로의 벽을 뚫어 이어 준다.
        main.ring = BuildRingPoints(main);
        branch.ring = BuildRingPoints(branch);
        BuildTubeMeshes(root, main, branch, holes, materials);
        BuildTubeMeshes(root, branch, main, holes, materials);
        BuildEndPlugs(root, main, true, true, materials);
        BuildEndPlugs(root, branch, false, true, materials); // 곁굴은 끝만 막는다 (시작은 큰 방과 이어짐)

        // 2) 빛: 천장 틈 두 곳, 빛 버섯
        float entranceCeiling = CeilingHeightAt(main, EntranceHoleDistance);
        float exitCeiling = CeilingHeightAt(main, ExitHoleDistance - 4f);
        RegionMeshKit.LightShaft(root, entranceHole, entranceCeiling - entranceHole.y + 1.5f, 1.4f);
        RegionMeshKit.LightShaft(root, exitHole, exitCeiling - exitHole.y + 1.5f, 1.4f);
        AddShaftMoss(root, entranceHole, materials, 11);
        AddShaftMoss(root, exitHole, materials, 12);
        BuildHoleLadder(root, "ExitLadder", ExitHoleDistance - 4f, exitHole, exitCeiling, materials, true);
        // 들어온 구멍에도 사다리: 도착한 뒤 돌아보면(올려다보면) "저 구멍으로 내려왔다"가 보인다 (CLAUDE.md 11번)
        BuildHoleLadder(root, "EntranceLadder", EntranceHoleDistance, entranceHole, entranceCeiling, materials, false);

        // 3) 바위 장식: 종유석, 석순, 굴러 떨어진 바위 (벽 밑에 덩어리로)
        BuildStalactites(root, main, holes, materials, 5, 70);
        BuildStalactites(root, branch, holes, materials, 6, 20);
        BuildWallBaseRocks(root, materials);
        BuildGlowMushrooms(root);

        // 3-1) 길잡이 표지와 숨을 곳
        BuildWayMarkers(root, materials);
        BuildHidingBoulders(root, materials);
        BuildBranchLedge(root, materials);

        // 4) 놀이 요소
        RegionBuildResult result = new RegionBuildResult
        {
            style = RegionStyle.Cave,
            root = root,
            entrance = PointAt(main, EntranceHoleDistance + 1.5f, 0f),
            // 출구 = 나가는 구멍 바로 아래, 천장 근처. 사다리를 다 올라가야 통로 상자(바닥이 이 높이)에 닿는다.
            exit = new Vector3(exitHole.x, exitCeiling - 0.3f, exitHole.z),
            groundHeight = GroundHeight,
            look = RegionLightingSetup.CreateLook(RegionStyle.Cave, materials),
        };
        result.traps = RegionContentBuilder.BuildSpikeTraps(root, materials,
            new[] { PointAt(main, 13f, 0.3f), PointAt(main, 29f, -0.6f), PointAt(branch, 13.8f, 0.2f) }, // 곁굴 함정은 막다른 끝 보물(15.5) 바로 앞 (욕심 테스트)
            new[] { 10f, 75f, 40f }, true); // 실내: 동굴 바닥 돌 덮개
        // 막다른 곁굴 끝 보물이 가장 비싸다 (우상 조각). 길 위 보물은 싸게.
        result.treasureKinds = new[] { LootKind.OldCoins, LootKind.RoughGem, LootKind.ExplorerPouch, LootKind.IdolFragment };
        result.treasures = RegionContentBuilder.BuildTreasures(root, materials,
            new[] { PointAt(main, 10f, -1.5f), PointAt(main, 26f, -3.0f), PointAt(main, 37f, 1.6f), PointAt(branch, 15.5f, 0.4f) },
            result.treasureKinds);
        result.fakeTrapSpots = RegionContentBuilder.CreateSpots(root, "FakeTrapSpot",
            new[] { PointAt(main, 9f, 0.5f), PointAt(main, 18f, -0.8f), PointAt(main, 33f, 0.4f), PointAt(branch, 5f, -0.4f) });
        result.fakeTreasureSpots = RegionContentBuilder.CreateSpots(root, "FakeTreasureSpot",
            new[] { PointAt(main, 16f, 1.6f), PointAt(main, 23f, -2.6f), PointAt(main, 35f, -1.4f) });
        return result;
    }

    // ------------------------------------------------------------------ 중심선

    // 중심선을 RingSpacing 간격으로 나눈다. 곡선은 Catmull-Rom(점들을 지나가는 부드러운 곡선).
    private static Tunnel SamplePath(string name, Vector3[] points, float[] pointRadii, Vector3 origin)
    {
        Tunnel tunnel = new Tunnel { name = name };
        List<Vector3> centers = tunnel.centers;
        float travelled = 0f;
        for (int s = 0; s < points.Length - 1; s++)
        {
            Vector3 p0 = points[Mathf.Max(0, s - 1)];
            Vector3 p1 = points[s];
            Vector3 p2 = points[s + 1];
            Vector3 p3 = points[Mathf.Min(points.Length - 1, s + 2)];
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(p1, p2) / RingSpacing));
            bool last = s == points.Length - 2;
            for (int k = 0; k < steps + (last ? 1 : 0); k++)
            {
                float t = k / (float)steps;
                Vector3 point = origin + CatmullRom(p0, p1, p2, p3, t);
                if (centers.Count > 0)
                {
                    travelled += Vector3.Distance(point, centers[centers.Count - 1]);
                }
                centers.Add(point);
                tunnel.distances.Add(travelled);
                // 반지름은 부드럽게 (SmoothStep: 끝에서 천천히 바뀐다)
                tunnel.radii.Add(Mathf.Lerp(pointRadii[s], pointRadii[s + 1], Mathf.SmoothStep(0f, 1f, t)));
            }
        }
        // 굴이 향하는 방향의 오른쪽 (수평). 앞뒤 점으로 방향을 잰다.
        for (int i = 0; i < centers.Count; i++)
        {
            Vector3 ahead = centers[Mathf.Min(centers.Count - 1, i + 1)] - centers[Mathf.Max(0, i - 1)];
            ahead.y = 0f;
            tunnel.sides.Add(Vector3.Cross(Vector3.up, ahead.normalized).normalized);
        }
        return tunnel;
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
    }

    // 중심선을 따라 distance미터 간 곳에서 오른쪽으로 lateral미터 떨어진 바닥 위 점.
    private static Vector3 PointAt(Tunnel tunnel, float distance, float lateral)
    {
        int i = IndexAt(tunnel, distance);
        Vector3 p = tunnel.centers[i] + tunnel.sides[i] * lateral;
        p.y = tunnel.centers[i].y;
        return p;
    }

    private static int IndexAt(Tunnel tunnel, float distance)
    {
        for (int i = 0; i < tunnel.distances.Count; i++)
        {
            if (tunnel.distances[i] >= distance)
            {
                return i;
            }
        }
        return tunnel.distances.Count - 1;
    }

    // 가장 가까운 중심선 점 번호 (수평 거리)
    private static int NearestIndex(Tunnel tunnel, float x, float z, out float squaredDistance)
    {
        squaredDistance = float.MaxValue;
        int best = 0;
        for (int i = 0; i < tunnel.centers.Count; i++)
        {
            float dx = tunnel.centers[i].x - x, dz = tunnel.centers[i].z - z;
            float d = dx * dx + dz * dz;
            if (d < squaredDistance)
            {
                squaredDistance = d;
                best = i;
            }
        }
        return best;
    }

    // 월드 (x, z)의 바닥 높이: 본굴·곁굴 중 더 가까운 중심선 점의 바닥 높이 (굴 바닥은 가로로 평평하다)
    private static float GroundHeight(float x, float z)
    {
        int a = NearestIndex(main, x, z, out float da);
        int b = NearestIndex(branch, x, z, out float db);
        return da <= db ? main.centers[a].y : branch.centers[b].y;
    }

    // 점이 다른 굴 속(벽 안쪽)에 있는지. 두 굴이 만나는 곳에서 서로의 벽을 뚫을 때 쓴다.
    // 벽 노이즈만큼 여유(0.8배)를 두어, 이음매에 틈이 덜 생기게 한다.
    private static bool IsInsideTunnel(Tunnel tunnel, Vector3 p)
    {
        int i = NearestIndex(tunnel, p.x, p.z, out float squared);
        float rx = tunnel.radii[i] * WidthScale * 0.8f;
        float ry = tunnel.radii[i] * 0.8f;
        Vector3 axis = tunnel.centers[i] + Vector3.up * (tunnel.radii[i] * 0.6f);
        float lateral = Mathf.Sqrt(squared);
        float up = p.y - axis.y;
        // 끝점 바깥쪽은 굴 속이 아니다 (곁굴 시작점 뒤쪽 벽은 남긴다)
        if (i == 0 || i == tunnel.centers.Count - 1)
        {
            return false;
        }
        return (lateral / rx) * (lateral / rx) + (up / ry) * (up / ry) < 1f;
    }

    // ------------------------------------------------------------------ 굴 메시

    // 고리 점들 [고리 번호, 둘레 번호]. 둘레 마지막 점(RingSides)은 첫 점과 같은 자리 (텍스처 이음매용).
    private static Vector3[,] BuildRingPoints(Tunnel tunnel)
    {
        List<Vector3> centers = tunnel.centers;
        List<Vector3> sides = tunnel.sides;
        List<float> radii = tunnel.radii;
        Vector3[,] points = new Vector3[centers.Count, RingSides + 1];
        for (int i = 0; i < centers.Count; i++)
        {
            float rx = radii[i] * WidthScale;
            float ry = radii[i];
            Vector3 floor = centers[i];
            Vector3 axis = floor + Vector3.up * (ry * 0.6f); // 타원 가운데는 바닥보다 위 (아래쪽은 바닥으로 눌린다)
            for (int j = 0; j <= RingSides; j++)
            {
                float a = (j % RingSides) / (float)RingSides * Mathf.PI * 2f; // 0 = 오른쪽 벽, 위로 돌아간다
                Vector3 p = axis + sides[i] * (Mathf.Cos(a) * rx) + Vector3.up * (Mathf.Sin(a) * ry);
                if (p.y <= floor.y)
                {
                    p.y = floor.y; // 바닥: 평평하게 (노이즈 없음 = 걷기 편함)
                }
                else
                {
                    // 벽·천장: 바닥 가까이는 노이즈를 줄여 바닥과 벽이 자연스럽게 만난다
                    float weight = Mathf.Clamp01((p.y - floor.y) / 0.9f);
                    float n = (Mathf.PerlinNoise(p.x * 0.3f + p.y * 0.17f, p.z * 0.3f) - 0.5f) * 2f
                              + (Mathf.PerlinNoise(p.x * 1.1f + 7f, p.z * 1.1f + p.y * 0.9f) - 0.5f) * 0.4f;
                    p += (p - axis).normalized * (n * NoiseStrength * weight);
                    p.y = Mathf.Max(p.y, floor.y);
                }
                points[i, j] = p;
            }
        }
        return points;
    }

    private static void BuildTubeMeshes(Transform root, Tunnel tunnel, Tunnel other, Vector3[] holes, TestMapMaterials materials)
    {
        Vector3[,] ring = tunnel.ring;
        int rings = ring.GetLength(0);
        int cols = RingSides + 1;

        // 1) 점 노멀을 굴 전체에서 한 번에 계산한다. 토막마다 따로 계산하면 토막 경계에 빛 이음매가 보인다.
        Vector3[,] normals = new Vector3[rings, cols];
        for (int i = 0; i < rings - 1; i++)
        {
            for (int j = 0; j < RingSides; j++)
            {
                Vector3 n = Vector3.Cross(ring[i + 1, j] - ring[i, j], ring[i, j + 1] - ring[i, j]);
                normals[i, j] += n; normals[i + 1, j] += n; normals[i, j + 1] += n; normals[i + 1, j + 1] += n;
            }
        }
        for (int i = 0; i < rings; i++)
        {
            // 둘레의 첫 점과 마지막 점은 같은 자리 → 노멀을 합쳐 이음매가 안 보이게
            Vector3 seam = normals[i, 0] + normals[i, RingSides];
            normals[i, 0] = seam; normals[i, RingSides] = seam;
            for (int j = 0; j < cols; j++)
            {
                normals[i, j] = normals[i, j].normalized;
            }
        }

        // 2) 토막마다 메시 하나 (바닥 / 벽 두 칸)
        Transform tube = new GameObject("CaveTube_" + tunnel.name).transform;
        tube.SetParent(root, false);
        int chunk = 0;
        for (int start = 0; start < rings - 1; start += RingsPerChunk)
        {
            int end = Mathf.Min(rings - 1, start + RingsPerChunk);
            Mesh mesh = BuildChunk(tunnel, other, normals, start, end, holes, "CaveTube_" + tunnel.name + "_" + chunk);
            Material[] mats = { materials.path, materials.cliffRock };
            GameObject piece = RegionMeshKit.Place("Chunk_" + chunk, tube, mesh, mats[0], Vector3.zero, Quaternion.identity, RegionMeshKit.ColliderKind.Mesh);
            piece.GetComponent<MeshRenderer>().sharedMaterials = mats;
            chunk++;
        }
    }

    private static Mesh BuildChunk(Tunnel tunnel, Tunnel other, Vector3[,] normals, int start, int end, Vector3[] holes, string name)
    {
        Vector3[,] ring = tunnel.ring;
        List<Vector3> centers = tunnel.centers;
        int cols = RingSides + 1;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> vertexNormals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> floorTriangles = new List<int>();
        List<int> wallTriangles = new List<int>();

        for (int i = start; i <= end; i++)
        {
            float perimeter = Mathf.PI * 2f * tunnel.radii[i] * Mathf.Sqrt((WidthScale * WidthScale + 1f) * 0.5f);
            for (int j = 0; j < cols; j++)
            {
                vertices.Add(ring[i, j]);
                vertexNormals.Add(normals[i, j]);
                // UV: 둘레 방향 / 굴 방향 모두 미터 × 0.25 (4m에 한 번)
                uvs.Add(new Vector2(j / (float)RingSides * perimeter * 0.25f, tunnel.distances[i] * 0.25f));
            }
        }

        for (int i = start; i < end; i++)
        {
            for (int j = 0; j < RingSides; j++)
            {
                Vector3 quadCenter = (ring[i, j] + ring[i + 1, j + 1]) * 0.5f;
                if (IsInHole(quadCenter, centers[i].y, holes))
                {
                    continue; // 천장 틈: 이 칸은 비워 둔다 (위로 하늘이 보인다)
                }
                if (IsInsideTunnel(other, quadCenter))
                {
                    continue; // 다른 굴과 만나는 곳: 벽을 뚫어 이어 준다
                }
                int v00 = (i - start) * cols + j;
                int v01 = v00 + 1;
                int v10 = v00 + cols;
                int v11 = v10 + 1;
                // 안쪽(굴 속)에서 봤을 때 시계 방향 = 앞면. 그래서 굴 안에서 벽이 보인다.
                bool isFloor = Mathf.Abs(ring[i, j].y - centers[i].y) < 0.01f && Mathf.Abs(ring[i, j + 1].y - centers[i].y) < 0.01f;
                List<int> target = isFloor ? floorTriangles : wallTriangles;
                target.Add(v00); target.Add(v10); target.Add(v01);
                target.Add(v01); target.Add(v10); target.Add(v11);
            }
        }

        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetNormals(vertexNormals);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(floorTriangles, 0);
        mesh.SetTriangles(wallTriangles, 1);
        mesh.RecalculateTangents(); // 사진 질감의 노멀맵(울퉁불퉁함)에 필요
        mesh.RecalculateBounds();
        return RegionMeshKit.SaveMesh(mesh);
    }

    private static bool IsInHole(Vector3 point, float floorY, Vector3[] holes)
    {
        if (point.y < floorY + 2.5f)
        {
            return false; // 천장만 뚫는다
        }
        for (int h = 0; h < holes.Length; h++)
        {
            float dx = point.x - holes[h].x, dz = point.z - holes[h].z;
            if (dx * dx + dz * dz < HoleRadius * HoleRadius)
            {
                return true;
            }
        }
        return false;
    }

    // 중심선 distance 자리의 천장 높이 (고리 맨 위 점)
    private static float CeilingHeightAt(Tunnel tunnel, float distance)
    {
        return tunnel.ring[IndexAt(tunnel, distance), RingSides / 4].y;
    }

    // 굴 양 끝: 무너진 큰 바위로 막고, 보이지 않는 벽을 세운다.
    private static void BuildEndPlugs(Transform root, Tunnel tunnel, bool plugStart, bool plugEnd, TestMapMaterials materials)
    {
        Transform plugs = new GameObject("EndRockfalls_" + tunnel.name).transform;
        plugs.SetParent(root, false);
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_Big", 2, 0.18f, 61);
        List<Vector3> centers = tunnel.centers;
        List<Vector3> sides = tunnel.sides;
        int[] ends = { 1, centers.Count - 2 };
        for (int e = 0; e < ends.Length; e++)
        {
            if ((e == 0 && !plugStart) || (e == 1 && !plugEnd))
            {
                continue;
            }
            int i = ends[e];
            float r = tunnel.radii[i];
            Vector3 ahead = e == 0 ? -(centers[2] - centers[0]).normalized : (centers[centers.Count - 1] - centers[centers.Count - 3]).normalized;
            for (int k = -1; k <= 1; k++)
            {
                Vector3 p = centers[i] + sides[i] * (k * r * 0.9f) + ahead * 0.6f + Vector3.up * (r * 0.5f);
                GameObject boulder = RegionMeshKit.Place("PlugRock", plugs, rock, materials.boulder, p,
                    Quaternion.Euler(0f, k * 47f + e * 90f, 0f), RegionMeshKit.ColliderKind.None);
                boulder.transform.localScale = new Vector3(r * 1.1f, r * 1.2f, r * 0.9f);
            }
            RegionMeshKit.InvisibleWall(plugs, centers[i] + Vector3.up * r, new Vector3(r * 4f, r * 3f, 1f),
                Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg);
        }
    }

    // ------------------------------------------------------------------ 장식

    // 천장 틈 빛이 닿는 바닥에만 낮은 이끼가 낀다 (지형 규칙: 빛 없는 동굴 바닥엔 식물이 없다).
    // 예전엔 야외 풀 포기를 써서 "동굴인데 여기만 풀밭"으로 보였다 (테스트 지적).
    // 지금은 바닥에 납작하게 붙은 이끼 방석 + 위에서 떨어진 돌 부스러기. 풀잎처럼 서 있는 것은 없다.
    private static void AddShaftMoss(Transform root, Vector3 floorPoint, TestMapMaterials materials, int seed)
    {
        Transform moss = new GameObject("ShaftMoss").transform;
        moss.SetParent(root, false);
        moss.position = floorPoint;
        Mesh cushion = NatureMeshLibrary.GetLumpySphere("Lumpy_CaveMoss", 1, 0.25f, 47);
        Mesh pebble = NatureMeshLibrary.GetLumpySphere("Lumpy_CavePebble", 1, 0.2f, 53);
        Material green = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Region_CaveMoss",
            TestMapMaterials.HexColor("#4E5A3C"), 0.05f, null); // 젖은 바위 위 어두운 이끼색 (빛 받으면 조금 밝아진다)
        System.Random random = new System.Random(seed);
        for (int i = 0; i < 7; i++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = Mathf.Sqrt((float)random.NextDouble()) * 1.1f; // 빛 동그라미 안에만
            Vector3 p = floorPoint + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            // 이끼 방석: 넓고 아주 낮게 (높이 3~5cm). 반은 바닥 속에 묻어 가장자리가 바닥에 스며든다.
            float width = 0.25f + (float)random.NextDouble() * 0.3f;
            GameObject part = RegionMeshKit.Place("Moss", moss, cushion, green, p - Vector3.up * 0.015f,
                Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None, false);
            part.transform.localScale = new Vector3(width, 0.04f + (float)random.NextDouble() * 0.02f, width * 0.8f);
        }
        for (int i = 0; i < 6; i++)
        {
            // 천장 틈에서 떨어진 작은 돌 부스러기 (반쯤 묻힘, 밟고 지나갈 수 있는 크기)
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = 0.3f + (float)random.NextDouble() * 1.0f;
            Vector3 p = floorPoint + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            float size = 0.06f + (float)random.NextDouble() * 0.08f;
            GameObject part = RegionMeshKit.Place("Pebble", moss, pebble, materials.boulder, p - Vector3.up * size * 0.3f,
                Quaternion.Euler((float)random.NextDouble() * 360f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None, false);
            part.transform.localScale = new Vector3(size, size * 0.6f, size * 0.85f);
        }
    }

    // 출구: 틈 가장자리에 걸친 나무 사다리. 아래 끝은 바닥에 닿고 위 끝은 틈 가장자리 바위에 걸친다.
    private static void BuildHoleLadder(Transform root, string name, float holeDistance, Vector3 holeFloor, float ceilingY, TestMapMaterials materials, bool climbable)
    {
        Transform ladder = new GameObject(name).transform;
        ladder.SetParent(root, false);
        List<Vector3> sides = main.sides;
        int i = IndexAt(main, holeDistance);
        Vector3 forward = Vector3.Cross(sides[i], Vector3.up).normalized; // 굴이 향하는 쪽 (오른쪽 × 위 = 앞... 방향만 쓰므로 부호는 상관없다)
        Vector3 bottom = holeFloor - forward * 1.2f;
        Vector3 top = new Vector3(holeFloor.x, ceilingY + 0.4f, holeFloor.z) + forward * (HoleRadius - 0.1f);
        Vector3 up = (top - bottom).normalized;
        float length = Vector3.Distance(bottom, top);
        Quaternion along = Quaternion.FromToRotation(Vector3.up, up);
        Quaternion across = Quaternion.FromToRotation(Vector3.up, sides[i]);
        Mesh rung = RegionMeshKit.Cylinder(0.03f, 0.03f, 0.5f, 6);
        // 들어온 구멍의 사다리는 오를 수 없다 (지나온 지역으로 돌아가지 않는다). 예전엔 멀쩡한 사다리인데 안 올라가져서
        // "버그"처럼 보였다 (테스트 지적). 이제 아래 절반이 부러져 바닥에 쓰러져 있어 "못 올라가는 이유"가 보인다
        // (CLAUDE.md 11번: 되돌아가기를 막을 때는 보이는 이유를 둔다).
        float startD = climbable ? 0f : length * 0.55f;
        Mesh rail = RegionMeshKit.Cylinder(0.045f, 0.04f, length - startD, 8);
        for (int s = -1; s <= 1; s += 2)
        {
            RegionMeshKit.Place("Rail", ladder, rail, materials.plankDark, bottom + up * startD + sides[i] * (s * 0.24f) - Vector3.up * 0.05f, along, RegionMeshKit.ColliderKind.None);
        }
        for (float d = 0.35f; d < length - 0.2f; d += 0.35f)
        {
            if (d < startD + 0.1f)
            {
                continue;
            }
            RegionMeshKit.Place("Rung", ladder, rung, materials.plankLight, bottom + up * d - sides[i] * 0.25f, across, RegionMeshKit.ColliderKind.None, false);
        }
        if (!climbable)
        {
            BuildFallenLadderPiece(ladder, bottom, forward, sides[i], startD - 0.15f, materials, rung);
            return;
        }
        // 오르내리는 구역: 사다리 밑에서 구멍 위 0.6m까지. 들어오면 W/S로 오르내린다 (LadderZone, 망루와 같은 방식).
        GameObject zone = new GameObject("LadderZone");
        zone.transform.SetParent(ladder, false);
        Vector3 middle = (bottom + top) * 0.5f;
        float height = top.y - bottom.y + 0.6f;
        zone.transform.SetPositionAndRotation(new Vector3(middle.x, bottom.y + height * 0.5f, middle.z), Quaternion.LookRotation(forward, Vector3.up));
        BoxCollider box = zone.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(1.0f, height, Mathf.Abs(Vector3.Dot(top - bottom, forward)) + 0.8f);
        zone.AddComponent<LadderZone>();
    }

    // 부러져 쓰러진 사다리 아래 토막: 바닥에 비스듬히 눕고, 가로대 두어 개는 빠져 옆에 떨어져 있다.
    private static void BuildFallenLadderPiece(Transform ladder, Vector3 bottom, Vector3 forward, Vector3 side, float pieceLength,
        TestMapMaterials materials, Mesh rung)
    {
        // 사다리 밑동 옆에서 굴 앞쪽으로 쓰러졌다. 바닥에서 레일 반지름만큼 띄운다 (바닥에 얹힘, 뚫지 않음).
        Vector3 lieDirection = (forward * 0.95f + side * 0.2f).normalized; // 굴 길이 방향(구멍 밑 빈 바닥)으로 눕혀 벽을 뚫지 않게
        Vector3 start = bottom + side * 0.35f + Vector3.up * 0.045f;
        Vector3 across = Vector3.Cross(Vector3.up, lieDirection).normalized; // 누운 사다리의 가로 방향 (바닥과 평행)
        Quaternion along = Quaternion.FromToRotation(Vector3.up, lieDirection);
        Mesh rail = RegionMeshKit.Cylinder(0.045f, 0.04f, pieceLength, 8);
        for (int s = -1; s <= 1; s += 2)
        {
            RegionMeshKit.Place("FallenRail", ladder, rail, materials.plankDark, start + across * (s * 0.24f), along, RegionMeshKit.ColliderKind.None);
        }
        Quaternion rungRotation = Quaternion.FromToRotation(Vector3.up, across);
        int index = 0;
        for (float d = 0.35f; d < pieceLength - 0.1f; d += 0.35f, index++)
        {
            if (index == 2)
            {
                continue; // 하나는 빠져서 옆에 굴러가 있다
            }
            RegionMeshKit.Place("FallenRung", ladder, rung, materials.plankLight, start + lieDirection * d - across * 0.25f, rungRotation,
                RegionMeshKit.ColliderKind.None, false);
        }
        Vector3 loose = start + lieDirection * 0.9f + across * 0.7f;
        RegionMeshKit.Place("LooseRung", ladder, rung, materials.plankLight, loose - Vector3.up * 0.015f,
            Quaternion.FromToRotation(Vector3.up, (lieDirection + across * 0.6f).normalized), RegionMeshKit.ColliderKind.None, false);
    }

    // 천장의 종유석: 천장 점에서 아래로. 틈 근처와 양 끝은 비운다. 머리에 닿지 않게 끝은 바닥 위 2.4m보다 높게.
    private static void BuildStalactites(Transform root, Tunnel tunnel, Vector3[] holes, TestMapMaterials materials, int seed, int count)
    {
        Transform group = new GameObject("Stalactites_" + tunnel.name).transform;
        group.SetParent(root, false);
        System.Random random = new System.Random(seed);
        Vector3[,] ring = tunnel.ring;
        List<Vector3> centers = tunnel.centers;
        int top = RingSides / 4;
        for (int k = 0; k < count; k++)
        {
            int i = 4 + random.Next(centers.Count - 8);
            int j = top + random.Next(-4, 5);
            Vector3 p = ring[i, j];
            if (IsInHole(p, centers[i].y, holes) || IsNearHole(p, holes, HoleRadius + 1.2f))
            {
                continue;
            }
            float room = p.y - (centers[i].y + 2.4f);
            if (room < 0.4f)
            {
                continue;
            }
            float length = Mathf.Min(room, 0.4f + (float)random.NextDouble() * 1.8f);
            float radius = 0.1f + (float)random.NextDouble() * 0.22f;
            // 원기둥은 바닥이 기준점이라, 뒤집으면(X축 180도) 기준점에서 아래로 뻗는다. 위쪽 0.3m는 천장에 박힌다.
            RegionMeshKit.Place("Stalactite", group, RegionMeshKit.Cylinder(radius, 0.01f, length + 0.3f, 7), materials.boulderMoss,
                p + Vector3.up * 0.3f, Quaternion.Euler(180f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None, false);
        }
    }

    private static bool IsNearHole(Vector3 p, Vector3[] holes, float radius)
    {
        for (int h = 0; h < holes.Length; h++)
        {
            float dx = p.x - holes[h].x, dz = p.z - holes[h].z;
            if (dx * dx + dz * dz < radius * radius)
            {
                return true;
            }
        }
        return false;
    }

    // 벽 밑: 석순과 굴러 떨어진 바위를 덩어리로 모은다. 길 가운데(바닥 폭의 가운데 60%)는 비운다.
    private static void BuildWallBaseRocks(Transform root, TestMapMaterials materials)
    {
        Transform group = new GameObject("WallBaseRocks").transform;
        group.SetParent(root, false);
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        System.Random random = new System.Random(9);
        List<Vector3> centers = main.centers;
        List<Vector3> sides = main.sides;
        List<float> radii = main.radii;
        // 큰 방 동쪽(오른쪽, 곁굴 입구)은 비운다: 19~22m 덩어리는 서쪽(왼쪽)에 둔다
        float[] clusterDistances = { 9f, 14f, 19f, 22f, 27f, 34f, 38f };
        float[] clusterSides = { 1f, -1f, -1f, -1f, 1f, -1f, 1f };
        for (int c = 0; c < clusterDistances.Length; c++)
        {
            int i = IndexAt(main, clusterDistances[c]);
            Vector3 anchor = centers[i] + sides[i] * (clusterSides[c] * radii[i] * 0.85f);
            for (int k = 0; k < 4; k++)
            {
                Vector3 p = anchor + new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 1.6f;
                p.y = centers[i].y;
                if (k < 2)
                {
                    // 석순: 아래가 굵고 위가 뾰족. 바닥에 10cm 박힌다. 부딪히게 둥근 기둥 충돌체를 단다.
                    float height = 0.5f + (float)random.NextDouble() * 1.3f;
                    float radius = 0.16f + (float)random.NextDouble() * 0.18f;
                    GameObject spike = RegionMeshKit.Place("Stalagmite", group, RegionMeshKit.Cylinder(radius, 0.03f, height, 7), materials.boulderMoss,
                        p - Vector3.up * 0.1f, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None);
                    CapsuleCollider capsule = spike.AddComponent<CapsuleCollider>();
                    capsule.radius = radius * 0.7f;
                    capsule.height = height;
                    capsule.center = new Vector3(0f, height * 0.5f, 0f);
                }
                else
                {
                    // 굴러 떨어진 바위: 반쯤 묻힌다 (뜨지 않게)
                    float size = 0.35f + (float)random.NextDouble() * 0.5f;
                    GameObject boulder = RegionMeshKit.Place("FallenRock", group, rock, materials.boulder, p + Vector3.up * (size * 0.3f),
                        Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None);
                    boulder.transform.localScale = new Vector3(size, size * 0.75f, size * 0.9f);
                    boulder.AddComponent<SphereCollider>().radius = 0.8f;
                }
            }
        }
    }

    // 큰 방 벽 밑의 희미한 빛 버섯: 채도 낮은 청록, 아주 약한 빛 (어둠 속 길잡이). 깜빡이지 않는다.
    private static void BuildGlowMushrooms(Transform root)
    {
        Transform group = new GameObject("GlowMushrooms").transform;
        group.SetParent(root, false);
        Material cap = RegionMeshKit.GlowMaterial("M_Region_GlowMushroom", "#8CC4BA", 0.9f);
        Material stem = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Region_MushroomStem",
            TestMapMaterials.HexColor("#A8A496"), 0.1f, null);
        Mesh capMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_Leaf", 0, 0.1f, 71);
        System.Random random = new System.Random(17);
        List<Vector3> centers = main.centers;
        List<Vector3> sides = main.sides;
        List<float> radii = main.radii;
        float[] clusterDistances = { 17f, 21.5f, 25f };
        for (int c = 0; c < clusterDistances.Length; c++)
        {
            int i = IndexAt(main, clusterDistances[c]);
            float side = c == 1 ? 1f : -1f; // 가운데 덩어리는 곁굴 입구 옆에 (어둠 속 갈림길 길잡이)
            Vector3 anchor = centers[i] + sides[i] * (side * radii[i] * 0.9f);
            for (int k = 0; k < 7; k++)
            {
                Vector3 p = anchor + new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 0.8f;
                p.y = centers[i].y;
                float h = 0.05f + (float)random.NextDouble() * 0.1f;
                RegionMeshKit.Place("Stem", group, RegionMeshKit.Cylinder(0.012f, 0.01f, h, 6), stem, p, Quaternion.identity, RegionMeshKit.ColliderKind.None, false);
                GameObject top = RegionMeshKit.Place("Cap", group, capMesh, cap, p + Vector3.up * h, Quaternion.identity, RegionMeshKit.ColliderKind.None, false);
                top.transform.localScale = new Vector3(0.05f, 0.022f, 0.05f);
            }
            GameObject glow = new GameObject("MushroomGlow");
            glow.transform.SetParent(group, false);
            glow.transform.position = anchor + Vector3.up * 0.3f;
            Light light = glow.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = TestMapMaterials.HexColor("#8CC4BA");
            light.intensity = 0.8f;
            light.range = 3.5f;
            light.shadows = LightShadows.None;
        }
    }

    // ------------------------------------------------------------------ 길잡이 표지와 숨을 곳

    // 앞선 탐험가가 남긴 표지: 벽의 분필 화살표(출구 쪽), 막다른 곁굴 입구의 분필 X, 갈림길 바닥의 돌무더기.
    // 어두워서 랜턴을 가까이 대야 보인다 (길 찾기 재미). 색은 밝은 회백색이지만 빛나지 않는다.
    private static void BuildWayMarkers(Transform root, TestMapMaterials materials)
    {
        Transform group = new GameObject("WayMarkers").transform;
        group.SetParent(root, false);
        Material chalk = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Region_Chalk",
            TestMapMaterials.HexColor("#D6D0C2"), 0f, null);

        ChalkMark(group, main, 9f, false, chalk, false);   // 입구 방을 나서며: 왼쪽 벽 → 앞으로
        ChalkMark(group, main, 18.5f, false, chalk, false); // 큰 방 갈림길: 왼쪽 벽 → 앞(출구)으로
        ChalkMark(group, main, 31f, true, chalk, false);    // 출구 가는 좁은 굴: 오른쪽 벽 → 앞으로
        ChalkMark(group, branch, 4f, false, chalk, true);   // 곁굴 입구: 분필 X (막다른 길이라는 표시)

        // 갈림길 바닥 돌무더기 (출구 쪽 길 가장자리)
        Cairn(group, PointAt(main, 23.5f, -2.6f), materials, 3);
        Cairn(group, PointAt(main, 36f, 2.2f), materials, 4);
    }

    // 굴 벽에 분필 표시 하나. rightWall = 오른쪽 벽, cross = X 표시 (아니면 굴 앞쪽을 가리키는 화살표).
    private static void ChalkMark(Transform parent, Tunnel tunnel, float distance, bool rightWall, Material chalk, bool cross)
    {
        int i = IndexAt(tunnel, distance);
        int j = rightWall ? 1 : RingSides / 2 - 1; // 바닥에서 1.3~2m 높이의 벽 점 (눈높이 근처)
        Vector3 wall = tunnel.ring[i, j];
        Vector3 axis = tunnel.centers[i] + Vector3.up * wall.y - Vector3.up * tunnel.centers[i].y;
        Vector3 inward = axis - wall;
        inward.y = 0f;
        inward.Normalize();
        // 표시 판의 앞쪽(z)을 굴 안쪽으로. 그러면 표시의 오른쪽(x)은 벽을 따라 수평이다.
        Quaternion facing = Quaternion.LookRotation(inward, Vector3.up);
        Transform mark = new GameObject(cross ? "ChalkCross" : "ChalkArrow").transform;
        mark.SetParent(parent, false);
        mark.SetPositionAndRotation(wall + inward * 0.12f, facing);

        if (cross)
        {
            AddChalkStroke(mark, chalk, Vector3.zero, 45f, 0.4f);
            AddChalkStroke(mark, chalk, Vector3.zero, -45f, 0.4f);
            return;
        }
        // 화살표가 굴 앞쪽(출구)을 가리키게: 표시의 오른쪽이 앞쪽과 반대면 뒤집는다
        Vector3 forward = Vector3.Cross(tunnel.sides[i], Vector3.up);
        float d = Vector3.Dot(mark.right, forward) >= 0f ? 1f : -1f;
        AddChalkStroke(mark, chalk, Vector3.zero, 0f, 0.5f);                              // 몸통
        AddChalkStroke(mark, chalk, new Vector3(d * 0.17f, 0.055f, 0f), -d * 35f, 0.22f); // 위 날개
        AddChalkStroke(mark, chalk, new Vector3(d * 0.17f, -0.055f, 0f), d * 35f, 0.22f); // 아래 날개
    }

    private static void AddChalkStroke(Transform mark, Material chalk, Vector3 localPosition, float angle, float length)
    {
        Quaternion rotation = mark.rotation * Quaternion.Euler(0f, 0f, angle);
        RegionMeshKit.Place("Stroke", mark, RegionMeshKit.Box(new Vector3(length, 0.045f, 0.015f)), chalk,
            mark.TransformPoint(localPosition), rotation, RegionMeshKit.ColliderKind.None, false);
    }

    // 돌무더기: 큰 돌부터 작은 돌까지 쌓는다. 맨 아래 돌은 바닥에 조금 묻는다.
    private static void Cairn(Transform parent, Vector3 floorPoint, TestMapMaterials materials, int seed)
    {
        Transform cairn = new GameObject("Cairn").transform;
        cairn.SetParent(parent, false);
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        float[] sizes = { 0.34f, 0.26f, 0.2f, 0.13f };
        float y = floorPoint.y - 0.04f;
        System.Random random = new System.Random(seed);
        for (int k = 0; k < sizes.Length; k++)
        {
            float flat = sizes[k] * 0.55f; // 납작한 돌이라 쌓인다
            y += flat;
            Vector3 jitter = new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 0.05f;
            GameObject piece = RegionMeshKit.Place("CairnStone", cairn, stone, materials.boulder, new Vector3(floorPoint.x, y, floorPoint.z) + jitter,
                Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None, k == 0);
            piece.transform.localScale = new Vector3(sizes[k], flat, sizes[k] * 0.9f);
            y += flat * 0.8f; // 다음 돌은 이 돌 위에 살짝 파묻혀 얹힌다
        }
    }

    // 시야가 가려지는 큰 바위: 몰래 함정을 놓거나 남의 배낭을 뒤질 수 있는 구석 (CLAUDE.md 11번: 맵에 숨을 여유).
    private static void BuildHidingBoulders(Transform root, TestMapMaterials materials)
    {
        Transform group = new GameObject("HidingBoulders").transform;
        group.SetParent(root, false);
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_Big", 2, 0.18f, 61);
        Vector3[] spots = { PointAt(main, 20.5f, -3.6f), PointAt(main, 25f, 3.6f), PointAt(branch, 12f, -1.2f) };
        float[] sizes = { 1.7f, 1.5f, 1.3f };
        for (int k = 0; k < spots.Length; k++)
        {
            // 높이 1.9m 안팎: 2m 캐릭터가 뒤에 숨으면 머리만 살짝 보인다. 아래 30%는 바닥에 묻힌다.
            GameObject boulder = RegionMeshKit.Place("HidingBoulder", group, rock, materials.boulder,
                spots[k] + Vector3.up * (sizes[k] * 0.7f), Quaternion.Euler(0f, k * 70f, 0f), RegionMeshKit.ColliderKind.None);
            boulder.transform.localScale = new Vector3(sizes[k] * 1.2f, sizes[k], sizes[k]);
            boulder.AddComponent<SphereCollider>().radius = 0.9f;
        }
    }

    // 곁굴 오르막 중간의 바위 턱: 평평한 윗면 바위 두 개를 계단처럼 (0.45m, 0.9m). 점프로 오른다 (점프 높이 1.2m 안).
    // 굴 바닥 자체는 비탈이라 걸어서도 오를 수 있지만, 턱이 있으면 "기어오르는" 느낌이 난다.
    private static void BuildBranchLedge(Transform root, TestMapMaterials materials)
    {
        Transform group = new GameObject("BranchLedge").transform;
        group.SetParent(root, false);
        float[] distances = { 7.5f, 8.6f };
        float[] heights = { 0.45f, 0.9f };
        for (int k = 0; k < distances.Length; k++)
        {
            Vector3 p = PointAt(branch, distances[k], 0f);
            int i = IndexAt(branch, distances[k]);
            Quaternion facing = Quaternion.LookRotation(Vector3.Cross(branch.sides[i], Vector3.up), Vector3.up);
            // 바닥 아래 0.3m부터 올라온다 (뜨지 않게). 폭은 굴 바닥을 거의 다 막는다.
            Vector3 size = new Vector3(branch.radii[i] * 1.6f, heights[k] + 0.3f, 1.1f);
            RegionMeshKit.Place("LedgeRock", group, RegionMeshKit.Box(size), materials.boulder,
                p + Vector3.up * (size.y * 0.5f - 0.3f), facing, RegionMeshKit.ColliderKind.Box);
        }
    }
}
