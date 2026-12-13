// =============================================================================
// CaveTunnelKit.cs  (에디터 전용)
// 역할: 굴 여러 개(본굴 하나 + 곁굴 여러 개)로 된 동굴을 만드는 도구 상자. 넓은 동굴(WideCaveRegionBuilder)이 쓴다.
//       굴 만드는 법은 지금 동굴(CaveRegionBuilder)과 같다 (튜브: 중심선 → 타원 고리 → 이어 붙인 안쪽 면).
//       다른 점: CaveRegionBuilder는 본굴·곁굴 두 개만 다루고, 이 도구는 곁굴을 몇 개든 붙일 수 있다.
//       곁굴은 본굴에서만 갈라진다 (곁굴끼리는 만나지 않게 설계도를 짠다). 곁굴 두 끝이 모두 본굴 안이면 "돌아오는 길"이다.
// 붙이는 곳: 어디에도 붙이지 않는다. new CaveTunnelKit(...)로 만들어 쓴다.
//
// 왜 CaveRegionBuilder를 고치지 않고 따로 만들었나: 지금 동굴 테스트 맵은 여러 번 점검을 거쳐 구멍·틈이 없는 상태다.
//   같은 코드를 크게 바꾸면 그 맵이 다시 깨질 수 있어서, 넓은 동굴만 이 도구를 쓴다. 나중에 지금 동굴도 이 도구로 옮긴다 (LATER.md).
//
// 성능: 굴은 고리 24개(약 14m)마다 메시 하나로 나눠 화면 밖 토막은 그리지 않는다. 점 조명은 그림자 없이.
//   "가장 가까운 중심선 점" 찾기는 점 수만큼 도는 단순한 방법이라 만들 때 몇 초 걸린다 (게임 중에는 돌지 않는다).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class CaveTunnelKit
{
    public const int RingSides = 32;          // 고리 하나의 점 수
    public const float RingSpacing = 0.6f;    // 고리 사이 거리 (미터)
    private const int RingsPerChunk = 24;      // 토막 하나에 든 고리 수 (약 14m)
    public const float WidthScale = 1.25f;    // 굴을 가로로 넓적하게
    private const float NoiseStrength = 1.1f;  // 벽·천장 울퉁불퉁함 (미터)
    public const float HoleRadius = 1.3f;     // 천장 틈 반지름
    public const float ChimneyRadius = HoleRadius + 0.5f;
    private const float JunctionOverlap = 0.45f; // 이음매에서 양쪽 벽이 조금 겹치게 (CaveRegionBuilder와 같은 이유)

    /// <summary>마지막으로 만든 넓은 동굴 (지역 점검이 뚫린 곳을 셀 때 쓴다). 씬을 다 만들면 null로 비운다.</summary>
    public static CaveTunnelKit Current;

    /// <summary>굴 하나: 중심선을 고르게 나눈 점들과 그 자리의 크기.</summary>
    public class Tunnel
    {
        public string name;
        public readonly List<Vector3> centers = new List<Vector3>();   // 바닥 가운데 점
        public readonly List<Vector3> sides = new List<Vector3>();     // 오른쪽 방향 (수평)
        public readonly List<float> radii = new List<float>();
        public readonly List<float> distances = new List<float>();     // 시작점부터 잰 거리
        public Vector3[,] ring;
        public float Length => distances[distances.Count - 1];
    }

    public readonly List<Tunnel> tunnels = new List<Tunnel>();
    public Tunnel Main => tunnels[0];
    public readonly List<Vector3> holes = new List<Vector3>(); // 일부러 뚫은 천장 구멍 (바닥 점)
    private readonly TestMapMaterials m;

    public CaveTunnelKit(TestMapMaterials materials)
    {
        m = materials;
    }

    // ------------------------------------------------------------------ 중심선

    /// <summary>굴 하나를 더한다. 처음 더한 굴이 본굴이다. points = 바닥 가운데 점(월드), radii = 점마다 굴 크기.</summary>
    public Tunnel AddTunnel(string name, Vector3[] points, float[] pointRadii)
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
                Vector3 point = CatmullRom(p0, p1, p2, p3, t);
                if (centers.Count > 0)
                {
                    travelled += Vector3.Distance(point, centers[centers.Count - 1]);
                }
                centers.Add(point);
                tunnel.distances.Add(travelled);
                tunnel.radii.Add(Mathf.Lerp(pointRadii[s], pointRadii[s + 1], Mathf.SmoothStep(0f, 1f, t)));
            }
        }
        for (int i = 0; i < centers.Count; i++)
        {
            Vector3 ahead = centers[Mathf.Min(centers.Count - 1, i + 1)] - centers[Mathf.Max(0, i - 1)];
            ahead.y = 0f;
            tunnel.sides.Add(Vector3.Cross(Vector3.up, ahead.normalized).normalized);
        }
        tunnels.Add(tunnel);
        return tunnel;
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
    }

    /// <summary>중심선을 따라 distance미터 간 곳에서 오른쪽으로 lateral미터 떨어진 바닥 위 점.</summary>
    public Vector3 PointAt(Tunnel tunnel, float distance, float lateral)
    {
        int i = IndexAt(tunnel, distance);
        Vector3 p = tunnel.centers[i] + tunnel.sides[i] * lateral;
        p.y = tunnel.centers[i].y;
        return p;
    }

    public static int IndexAt(Tunnel tunnel, float distance)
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

    /// <summary>월드 (x, z)의 바닥 높이: 가장 가까운 굴 중심선 점의 바닥 높이 (굴 바닥은 가로로 평평하다).</summary>
    public float GroundHeight(float x, float z)
    {
        float best = float.MaxValue;
        float height = 0f;
        for (int t = 0; t < tunnels.Count; t++)
        {
            int i = NearestIndex(tunnels[t], x, z, out float d);
            if (d < best)
            {
                best = d;
                height = tunnels[t].centers[i].y;
            }
        }
        return height;
    }

    // 이 굴과 만나는 굴들: 본굴은 모든 곁굴과, 곁굴은 본굴과만 만난다
    private List<Tunnel> Others(Tunnel tunnel)
    {
        List<Tunnel> list = new List<Tunnel>();
        if (tunnel == Main)
        {
            for (int t = 1; t < tunnels.Count; t++)
            {
                list.Add(tunnels[t]);
            }
        }
        else
        {
            list.Add(Main);
        }
        return list;
    }

    // 다른 굴 가까이는 울퉁불퉁함을 없앤다 (서로 잘라 낸 벽이 정확히 맞물리게)
    private static float JunctionNoiseFade(List<Tunnel> others, Vector3 p)
    {
        float fade = 1f;
        for (int t = 0; t < others.Count; t++)
        {
            Tunnel other = others[t];
            int i = NearestIndex(other, p.x, p.z, out float squared);
            float reach = other.radii[i] * WidthScale;
            fade = Mathf.Min(fade, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(reach * 1.0f, reach * 1.8f, Mathf.Sqrt(squared))));
        }
        return fade;
    }

    // 점이 다른 굴 속(벽 안쪽)에 있는지. 끝점 바깥쪽은 굴 속이 아니다 (막힌 끝 뒤 벽은 남긴다).
    private static bool IsInsideTunnel(Tunnel tunnel, Vector3 p)
    {
        int i = NearestIndex(tunnel, p.x, p.z, out float squared);
        if (i == 0 || i == tunnel.centers.Count - 1)
        {
            return false;
        }
        float rx = tunnel.radii[i] * WidthScale - JunctionOverlap;
        float ry = tunnel.radii[i] - JunctionOverlap;
        Vector3 axis = tunnel.centers[i] + Vector3.up * (tunnel.radii[i] * 0.6f);
        float lateral = Mathf.Sqrt(squared);
        float up = p.y - axis.y;
        return (lateral / rx) * (lateral / rx) + (up / ry) * (up / ry) < 1f;
    }

    private static bool IsInsideAny(List<Tunnel> others, Vector3 p)
    {
        for (int t = 0; t < others.Count; t++)
        {
            if (IsInsideTunnel(others[t], p))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>다른 굴과 만나는 곳 근처인지 (벽을 잘라 이은 곳이라 장식·표시를 두지 않는다)</summary>
    public bool IsNearJunction(Tunnel tunnel, Vector3 p)
    {
        List<Tunnel> others = Others(tunnel);
        for (int t = 0; t < others.Count; t++)
        {
            int i = NearestIndex(others[t], p.x, p.z, out float squared);
            float reach = others[t].radii[i] * WidthScale + 1.0f;
            if (squared < reach * reach)
            {
                return true;
            }
        }
        return false;
    }

    // ------------------------------------------------------------------ 굴 메시

    /// <summary>모든 굴의 벽·천장·바닥 메시를 만든다. 굴을 다 더하고 천장 구멍(holes)을 정한 뒤 부른다.</summary>
    public void BuildTubes(Transform root)
    {
        for (int t = 0; t < tunnels.Count; t++)
        {
            tunnels[t].ring = BuildRingPoints(tunnels[t], Others(tunnels[t]));
        }
        for (int t = 0; t < tunnels.Count; t++)
        {
            BuildTubeMeshes(root, tunnels[t], Others(tunnels[t]));
        }
    }

    private static Vector3[,] BuildRingPoints(Tunnel tunnel, List<Tunnel> others)
    {
        Vector3[,] points = new Vector3[tunnel.centers.Count, RingSides + 1];
        for (int i = 0; i < tunnel.centers.Count; i++)
        {
            float rx = tunnel.radii[i] * WidthScale;
            float ry = tunnel.radii[i];
            Vector3 floor = tunnel.centers[i];
            Vector3 axis = floor + Vector3.up * (ry * 0.6f);
            for (int j = 0; j <= RingSides; j++)
            {
                float a = (j % RingSides) / (float)RingSides * Mathf.PI * 2f;
                Vector3 p = axis + tunnel.sides[i] * (Mathf.Cos(a) * rx) + Vector3.up * (Mathf.Sin(a) * ry);
                if (p.y <= floor.y)
                {
                    p.y = floor.y; // 바닥: 평평하게 (걷기 편함)
                }
                else
                {
                    float weight = Mathf.Clamp01((p.y - floor.y) / 0.9f) * JunctionNoiseFade(others, p);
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

    private void BuildTubeMeshes(Transform root, Tunnel tunnel, List<Tunnel> others)
    {
        Vector3[,] ring = tunnel.ring;
        int rings = ring.GetLength(0);
        int cols = RingSides + 1;
        // 점 노멀은 굴 전체에서 한 번에 (토막 경계에 빛 이음매가 안 보이게)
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
            Vector3 seam = normals[i, 0] + normals[i, RingSides];
            normals[i, 0] = seam; normals[i, RingSides] = seam;
            for (int j = 0; j < cols; j++)
            {
                normals[i, j] = normals[i, j].normalized;
            }
        }
        Transform tube = new GameObject("CaveTube_" + tunnel.name).transform;
        tube.SetParent(root, false);
        int chunk = 0;
        Material[] mats = { m.path, m.cliffRock };
        for (int start = 0; start < rings - 1; start += RingsPerChunk)
        {
            int end = Mathf.Min(rings - 1, start + RingsPerChunk);
            Mesh mesh = BuildChunk(tunnel, others, normals, start, end, "WideCaveTube_" + tunnel.name + "_" + chunk);
            GameObject piece = RegionMeshKit.Place("Chunk_" + chunk, tube, mesh, mats[0], Vector3.zero, Quaternion.identity, RegionMeshKit.ColliderKind.Mesh);
            piece.GetComponent<MeshRenderer>().sharedMaterials = mats;
            chunk++;
        }
    }

    private Mesh BuildChunk(Tunnel tunnel, List<Tunnel> others, Vector3[,] normals, int start, int end, string name)
    {
        Vector3[,] ring = tunnel.ring;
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
                uvs.Add(new Vector2(j / (float)RingSides * perimeter * 0.25f, tunnel.distances[i] * 0.25f));
            }
        }
        for (int i = start; i < end; i++)
        {
            for (int j = 0; j < RingSides; j++)
            {
                Vector3 quadCenter = (ring[i, j] + ring[i + 1, j + 1]) * 0.5f;
                if (IsInHole(quadCenter, tunnel.centers[i].y))
                {
                    continue; // 천장 틈
                }
                bool isFloor = Mathf.Abs(ring[i, j].y - tunnel.centers[i].y) < 0.01f && Mathf.Abs(ring[i, j + 1].y - tunnel.centers[i].y) < 0.01f;
                if (isFloor ? IsCoveredByMainFloor(tunnel, quadCenter) : IsInsideAny(others, quadCenter))
                {
                    continue; // 다른 굴과 만나는 곳: 벽을 뚫어 잇는다
                }
                int v00 = (i - start) * cols + j;
                int v01 = v00 + 1;
                int v10 = v00 + cols;
                int v11 = v10 + 1;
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
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return RegionMeshKit.SaveMesh(mesh);
    }

    // 본굴 바닥은 지우지 않는다. 곁굴 바닥은 본굴 바닥이 이미 깔린 자리(폭 안, 높이 비슷)만 지운다 (겹쳐 깜빡이지 않게).
    private bool IsCoveredByMainFloor(Tunnel tunnel, Vector3 p)
    {
        if (tunnel == Main)
        {
            return false;
        }
        int i = NearestIndex(Main, p.x, p.z, out float squared);
        float floorHalfWidth = Main.radii[i] * WidthScale * 0.8f - 0.1f;
        return squared < floorHalfWidth * floorHalfWidth && Mathf.Abs(p.y - Main.centers[i].y) < 0.4f;
    }

    private bool IsInHole(Vector3 point, float floorY)
    {
        if (point.y < floorY + 2.5f)
        {
            return false; // 천장만 뚫는다
        }
        return IsNearHole(point, HoleRadius);
    }

    public bool IsNearHole(Vector3 p, float radius)
    {
        for (int h = 0; h < holes.Count; h++)
        {
            float dx = p.x - holes[h].x, dz = p.z - holes[h].z;
            if (dx * dx + dz * dz < radius * radius)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>중심선 distance 자리의 천장 높이 (고리 맨 위 점)</summary>
    public static float CeilingHeightAt(Tunnel tunnel, float distance)
    {
        return tunnel.ring[IndexAt(tunnel, distance), RingSides / 4].y;
    }

    /// <summary>굴 끝을 무너진 큰 바위로 막고 보이지 않는 벽을 세운다. 본굴은 양 끝, 막다른 곁굴은 끝만.</summary>
    public void BuildEndPlug(Transform root, Tunnel tunnel, bool atStart)
    {
        Transform plugs = new GameObject("EndRockfall_" + tunnel.name + (atStart ? "_Start" : "_End")).transform;
        plugs.SetParent(root, false);
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_Big", 2, 0.18f, 61);
        List<Vector3> centers = tunnel.centers;
        int i = atStart ? 1 : centers.Count - 2;
        float r = tunnel.radii[i];
        Vector3 ahead = atStart ? -(centers[2] - centers[0]).normalized : (centers[centers.Count - 1] - centers[centers.Count - 3]).normalized;
        for (int k = -1; k <= 1; k++)
        {
            // 이름에 "Collapsed"가 있으면 겹침 검사가 장식으로 빼지 않는다 (굴 끝을 막는 바위는 빠지면 안 된다)
            Vector3 p = centers[i] + tunnel.sides[i] * (k * r * 0.9f) + ahead * 0.6f + Vector3.up * (r * 0.5f);
            GameObject boulder = RegionMeshKit.Place("PlugCollapsed", plugs, rock, m.boulder, p,
                Quaternion.Euler(0f, k * 47f + (atStart ? 0f : 90f), 0f), RegionMeshKit.ColliderKind.None);
            boulder.transform.localScale = new Vector3(r * 1.1f, r * 1.2f, r * 0.9f);
        }
        RegionMeshKit.InvisibleWall(plugs, centers[i] + Vector3.up * r, new Vector3(r * 4f, r * 3f, 1f),
            Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg);
    }

    // ------------------------------------------------------------------ 천장 구멍과 사다리

    /// <summary>천장 구멍 테두리: 위로 이어지는 바위 굴뚝 + 천장에 반쯤 박힌 바위 고리 (잘린 천장 면이 보이지 않게).</summary>
    public void BuildHoleRim(Transform root, Vector3 holeFloor, float ceilingY, int seed, float chimneyHeight = 3.6f)
    {
        Transform rim = new GameObject("HoleRim").transform;
        rim.SetParent(root, false);
        System.Random random = new System.Random(seed);
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_Big", 2, 0.18f, 61);
        const int rocks = 10;
        for (int k = 0; k < rocks; k++)
        {
            float angle = (k + (float)random.NextDouble() * 0.4f) / rocks * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 below = holeFloor + dir * (ChimneyRadius - 0.1f) + Vector3.up * 1.2f;
            float y = RegionMeshKit.CastToSurface(below, Vector3.up, 8f, out RaycastHit hit) ? hit.point.y : ceilingY;
            float size = 0.55f + (float)random.NextDouble() * 0.3f;
            GameObject piece = RegionMeshKit.Place("RimRock", rim, rock, m.cliffRock, new Vector3(below.x, y + 0.08f, below.z),
                Quaternion.Euler((float)random.NextDouble() * 30f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None, false);
            piece.transform.localScale = new Vector3(size * 1.3f, size * 0.7f, size);
        }
        RegionMeshKit.Place("HoleChimney", rim, OrganicMeshKit.Chimney(seed, ChimneyRadius, chimneyHeight), m.cliffRock,
            new Vector3(holeFloor.x, ceilingY - 0.5f, holeFloor.z), Quaternion.identity, RegionMeshKit.ColliderKind.Mesh);
    }

    /// <summary>
    /// 천장 구멍 사다리. climbable = true면 LadderZone으로 오른다 (나가는 구멍).
    /// false면 아래 절반이 부러져 바닥에 쓰러져 있다 (들어온 구멍: 돌아가지 못하는 이유가 보인다, CLAUDE.md 11번).
    /// </summary>
    public void BuildHoleLadder(Transform root, string name, Tunnel tunnel, float holeDistance, Vector3 holeFloor, float ceilingY, bool climbable, float topHeightAboveCeiling = 0.7f)
    {
        Transform ladder = new GameObject(name).transform;
        ladder.SetParent(root, false);
        int i = IndexAt(tunnel, holeDistance);
        Vector3 side = tunnel.sides[i];
        Vector3 forward = Vector3.Cross(side, Vector3.up).normalized;
        Vector3 bottom = RegionMeshKit.SnapToFloor(holeFloor - forward * 1.2f);
        Vector3 top = new Vector3(holeFloor.x, ceilingY + topHeightAboveCeiling, holeFloor.z) + forward * (ChimneyRadius - 0.3f);
        if (RegionMeshKit.CastToSurface(new Vector3(holeFloor.x, top.y, holeFloor.z), forward, ChimneyRadius + 1f, out RaycastHit wall))
        {
            top = wall.point - forward * 0.08f;
        }
        Vector3 up = (top - bottom).normalized;
        float length = Vector3.Distance(bottom, top) + 0.15f;
        Quaternion along = Quaternion.FromToRotation(Vector3.up, up);
        Quaternion across = Quaternion.FromToRotation(Vector3.up, side);
        Mesh rung = RegionMeshKit.Cylinder(0.03f, 0.03f, 0.5f, 6);
        float startD = climbable ? 0f : length * 0.55f;
        Mesh rail = RegionMeshKit.Cylinder(0.045f, 0.04f, length - startD, 8);
        Mesh peg = RegionMeshKit.Cylinder(0.05f, 0.03f, 0.4f, 6);
        Mesh lash = RegionMeshKit.Cylinder(0.06f, 0.06f, 0.1f, 8);
        Material rope = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Region_Rope",
            TestMapMaterials.HexColor("#8A7656"), 0.05f, null);
        for (int s = -1; s <= 1; s += 2)
        {
            RegionMeshKit.Place("Rail", ladder, rail, m.plankDark, bottom + up * startD + side * (s * 0.24f) - Vector3.up * 0.05f, along, RegionMeshKit.ColliderKind.None);
            Vector3 railTop = top + side * (s * 0.24f);
            RegionMeshKit.Place("WallPeg", ladder, peg, m.plankDark, railTop + forward * 0.25f + Vector3.up * 0.05f,
                Quaternion.FromToRotation(Vector3.up, -forward), RegionMeshKit.ColliderKind.None, false);
            RegionMeshKit.Place("RopeLash", ladder, lash, rope, railTop - up * 0.05f, along, RegionMeshKit.ColliderKind.None, false);
        }
        if (climbable)
        {
            Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject chock = RegionMeshKit.Place("LadderChock", ladder, stone, m.boulder, bottom + side * (s * 0.34f) - forward * 0.12f,
                    Quaternion.Euler(0f, s * 50f, 0f), RegionMeshKit.ColliderKind.None, false);
                chock.transform.localScale = new Vector3(0.16f, 0.1f, 0.14f);
            }
        }
        for (float d = 0.35f; d < length - 0.3f; d += 0.35f)
        {
            if (d < startD + 0.1f)
            {
                continue;
            }
            RegionMeshKit.Place("Rung", ladder, rung, m.plankLight, bottom + up * d - side * 0.25f, across, RegionMeshKit.ColliderKind.None, false);
        }
        if (!climbable)
        {
            BuildFallenLadderPiece(ladder, bottom, forward, side, startD - 0.15f, rung);
            return;
        }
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

    private void BuildFallenLadderPiece(Transform ladder, Vector3 bottom, Vector3 forward, Vector3 side, float pieceLength, Mesh rung)
    {
        Vector3 lieDirection = (forward * 0.95f + side * 0.2f).normalized;
        Vector3 start = bottom + side * 0.35f + Vector3.up * 0.045f;
        Vector3 across = Vector3.Cross(Vector3.up, lieDirection).normalized;
        Quaternion along = Quaternion.FromToRotation(Vector3.up, lieDirection);
        Mesh rail = RegionMeshKit.Cylinder(0.045f, 0.04f, pieceLength, 8);
        for (int s = -1; s <= 1; s += 2)
        {
            RegionMeshKit.Place("FallenRail", ladder, rail, m.plankDark, start + across * (s * 0.24f), along, RegionMeshKit.ColliderKind.None);
        }
        Quaternion rungRotation = Quaternion.FromToRotation(Vector3.up, across);
        int index = 0;
        for (float d = 0.35f; d < pieceLength - 0.1f; d += 0.35f, index++)
        {
            if (index == 2)
            {
                continue; // 하나는 빠져서 옆에 굴러가 있다
            }
            RegionMeshKit.Place("FallenRung", ladder, rung, m.plankLight, start + lieDirection * d - across * 0.25f, rungRotation,
                RegionMeshKit.ColliderKind.None, false);
        }
        Vector3 loose = start + lieDirection * 0.9f + across * 0.7f;
        RegionMeshKit.Place("LooseRung", ladder, rung, m.plankLight, loose - Vector3.up * 0.015f,
            Quaternion.FromToRotation(Vector3.up, (lieDirection + across * 0.6f).normalized), RegionMeshKit.ColliderKind.None, false);
    }

    /// <summary>천장 틈 빛이 닿는 바닥의 납작한 이끼 방석과 떨어진 돌 부스러기 (풀잎처럼 서 있는 것은 없다).</summary>
    public void AddShaftMoss(Transform root, Vector3 floorPoint, int seed)
    {
        Transform moss = new GameObject("ShaftMoss").transform;
        moss.SetParent(root, false);
        moss.position = floorPoint;
        Mesh cushion = NatureMeshLibrary.GetLumpySphere("Lumpy_CaveMoss", 1, 0.25f, 47);
        Mesh pebble = NatureMeshLibrary.GetLumpySphere("Lumpy_CavePebble", 1, 0.2f, 53);
        Material green = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Region_CaveMoss",
            TestMapMaterials.HexColor("#4E5A3C"), 0.05f, null);
        System.Random random = new System.Random(seed);
        for (int i = 0; i < 9; i++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = Mathf.Sqrt((float)random.NextDouble()) * 1.1f;
            Vector3 p = floorPoint + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            float width = 0.25f + (float)random.NextDouble() * 0.3f;
            GameObject part = RegionMeshKit.Place("Moss", moss, cushion, green, p - Vector3.up * 0.015f,
                Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None, false);
            part.transform.localScale = new Vector3(width, 0.04f + (float)random.NextDouble() * 0.02f, width * 0.8f);
        }
        for (int i = 0; i < 7; i++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = 0.3f + (float)random.NextDouble() * 1.0f;
            Vector3 p = floorPoint + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            float size = 0.06f + (float)random.NextDouble() * 0.08f;
            GameObject part = RegionMeshKit.Place("Pebble", moss, pebble, m.boulder, p - Vector3.up * size * 0.3f,
                Quaternion.Euler((float)random.NextDouble() * 360f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None, false);
            part.transform.localScale = new Vector3(size, size * 0.6f, size * 0.85f);
        }
    }

    // ------------------------------------------------------------------ 바위 장식

    /// <summary>천장 종유석 무리. 틈·이음매·굴 양 끝은 비우고, 끝은 바닥 위 2.4m보다 높게 (머리에 닿지 않게).</summary>
    public void BuildStalactites(Transform root, Tunnel tunnel, int seed, int clusterCount)
    {
        Transform group = new GameObject("Stalactites_" + tunnel.name).transform;
        group.SetParent(root, false);
        System.Random random = new System.Random(seed);
        List<Vector3> centers = tunnel.centers;
        for (int c = 0; c < clusterCount; c++)
        {
            int i = 4 + random.Next(centers.Count - 8);
            Vector3 floor = centers[i];
            float lateral = ((float)random.NextDouble() - 0.5f) * tunnel.radii[i] * WidthScale * 0.9f;
            Vector3 clusterBase = floor + tunnel.sides[i] * lateral;
            int pieces = 2 + random.Next(4);
            for (int k = 0; k < pieces; k++)
            {
                Vector3 offset = k == 0 ? Vector3.zero : new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 1.4f;
                Vector3 start = clusterBase + offset + Vector3.up * 1.2f;
                if (IsNearHole(start, HoleRadius + 1.4f) || IsNearJunction(tunnel, start)
                    || !RegionMeshKit.CastToSurface(start, Vector3.up, 14f, out RaycastHit ceiling))
                {
                    continue;
                }
                float room = ceiling.point.y - (floor.y + 2.4f);
                if (room < 0.3f)
                {
                    continue;
                }
                float length = Mathf.Min(room, k == 0 ? 0.8f + (float)random.NextDouble() * 1.8f : 0.25f + (float)random.NextDouble() * 0.7f);
                float thickness = length * (0.13f + (float)random.NextDouble() * 0.07f) + 0.04f;
                GameObject drip = RegionMeshKit.Place("Stalactite", group, OrganicMeshKit.Dripstone(random.Next(8), true), DripstoneMaterial(),
                    ceiling.point + Vector3.up * 0.12f, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None, k == 0);
                drip.transform.localScale = new Vector3(thickness, length + 0.12f, thickness);
                if (k == 0 && length > 1.2f)
                {
                    AddDripMark(group, floor + tunnel.sides[i] * lateral + offset, random);
                }
            }
        }
    }

    public static Material DripstoneMaterial()
    {
        return EditorAssetUtility.CreateOrLoadPhotoMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Cave_Dripstone",
            "cave-rock-wall", TestMapMaterials.HexColor("#B8B2A6"), 0.42f, 1f, 1.4f);
    }

    private static void AddDripMark(Transform parent, Vector3 approximateFloor, System.Random random)
    {
        if (!RegionMeshKit.CastToSurface(approximateFloor + Vector3.up * 1.0f, Vector3.down, 3f, out RaycastHit floor))
        {
            return;
        }
        Material wet = EditorAssetUtility.CreateOrLoadPhotoMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Cave_WetPatch",
            "dark-wet-rock", TestMapMaterials.HexColor("#5E5A56"), 0.75f, 1f, 1f);
        float radius = 0.18f + (float)random.NextDouble() * 0.15f;
        GameObject patch = RegionMeshKit.Place("DripMark", parent, OrganicMeshKit.FlatBlob(random.Next(4)), wet,
            floor.point + floor.normal * 0.005f, Quaternion.FromToRotation(Vector3.up, floor.normal), RegionMeshKit.ColliderKind.None, false);
        patch.transform.localScale = new Vector3(radius, 1f, radius * 0.85f);
    }

    /// <summary>
    /// 벽 밑 덩어리 하나: 석순 둘 + 굴러 떨어진 바위 둘. side = +1 오른쪽 벽, -1 왼쪽 벽. 길 가운데는 비운다.
    /// 이음매·구멍 근처면 놓지 않는다.
    /// </summary>
    public void BuildWallBaseCluster(Transform group, Tunnel tunnel, float distance, float side, System.Random random)
    {
        int i = IndexAt(tunnel, distance);
        Vector3 anchor = tunnel.centers[i] + tunnel.sides[i] * (side * tunnel.radii[i] * 0.85f);
        if (IsNearJunction(tunnel, anchor) || IsNearHole(anchor, ChimneyRadius + 1f))
        {
            return;
        }
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        for (int k = 0; k < 4; k++)
        {
            Vector3 p = anchor + new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 1.6f;
            p.y = tunnel.centers[i].y;
            if (!RegionMeshKit.CastToSurface(p + Vector3.up * 1.0f, Vector3.down, 3f, out RaycastHit floorHit))
            {
                continue;
            }
            if (k < 2)
            {
                float height = 0.5f + (float)random.NextDouble() * 1.3f;
                float thickness = height * 0.18f + 0.08f;
                GameObject spike = RegionMeshKit.Place("Stalagmite", group, OrganicMeshKit.Dripstone(random.Next(8), false), DripstoneMaterial(),
                    StalagmiteBase(floorHit.point, thickness), Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None);
                spike.transform.localScale = new Vector3(thickness, height + 0.1f, thickness);
                CapsuleCollider capsule = spike.AddComponent<CapsuleCollider>();
                capsule.radius = 0.7f;
                capsule.height = 1f;
                capsule.center = new Vector3(0f, 0.5f, 0f);
            }
            else
            {
                float size = 0.35f + (float)random.NextDouble() * 0.5f;
                GameObject boulder = RegionMeshKit.Place("FallenRock", group, rock, m.boulder, LowestBase(floorHit.point, size * 0.7f) + Vector3.up * (size * 0.3f),
                    Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None);
                boulder.transform.localScale = new Vector3(size, size * 0.75f, size * 0.9f);
                boulder.AddComponent<SphereCollider>().radius = 0.8f;
            }
        }
    }

    /// <summary>벽 밑 희미한 빛 버섯 무리 (채도 낮은 청록, 아주 약한 빛, 깜빡이지 않음). 어둠 속 길잡이.</summary>
    public void BuildGlowMushroomCluster(Transform group, Tunnel tunnel, float distance, float side, System.Random random)
    {
        int i = IndexAt(tunnel, distance);
        Vector3 anchor = tunnel.centers[i] + tunnel.sides[i] * (side * tunnel.radii[i] * 0.9f);
        Material cap = RegionMeshKit.GlowMaterial("M_Region_GlowMushroom", "#8CC4BA", 0.9f);
        Material stem = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Region_MushroomStem",
            TestMapMaterials.HexColor("#A8A496"), 0.1f, null);
        Mesh capMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_Leaf", 0, 0.1f, 71);
        Mesh stemMesh = RegionMeshKit.Cylinder(0.012f, 0.01f, 1f, 6); // 높이 1m 메시 하나를 배율로 늘려 함께 쓴다
        for (int k = 0; k < 8; k++)
        {
            Vector3 p = anchor + new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 0.9f;
            if (RegionMeshKit.CastToSurface(p + Vector3.up * 1f, Vector3.down, 3f, out RaycastHit floor))
            {
                p = floor.point;
            }
            float h = 0.05f + (float)random.NextDouble() * 0.1f;
            GameObject stalk = RegionMeshKit.Place("Stem", group, stemMesh, stem, p - Vector3.up * 0.01f, Quaternion.identity, RegionMeshKit.ColliderKind.None, false);
            stalk.transform.localScale = new Vector3(1f, h + 0.01f, 1f);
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

    // ------------------------------------------------------------------ 길잡이

    /// <summary>
    /// 벽에 분필 표시 하나. cross = X(앞선 탐험가가 "막다른 길"이라고 남긴 표시), 아니면 굴 앞쪽(출구)을 가리키는 화살표.
    /// 눈높이에서 옆으로 광선을 쏘아 실제 벽을 찾고, 획을 짧게 나눠 조각마다 벽에 붙인다.
    /// </summary>
    public void ChalkMark(Transform parent, Tunnel tunnel, float distance, bool rightWall, bool cross)
    {
        Material chalk = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Region_Chalk",
            TestMapMaterials.HexColor("#D6D0C2"), 0f, null);
        for (int attempt = 0; attempt < 8; attempt++, distance += 0.6f)
        {
            int i = IndexAt(tunnel, distance);
            Vector3 side = tunnel.sides[i] * (rightWall ? 1f : -1f);
            Vector3 eye = tunnel.centers[i] + Vector3.up * 1.5f;
            if (!RegionMeshKit.CastToSurface(eye, side, tunnel.radii[i] * WidthScale * 2f + 1f, out RaycastHit hit)
                || IsNearJunction(tunnel, hit.point) || Mathf.Abs(hit.normal.y) > 0.5f)
            {
                continue;
            }
            Transform mark = new GameObject(cross ? "ChalkCross" : "ChalkArrow").transform;
            mark.SetParent(parent, false);
            Vector3 normal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
            mark.SetPositionAndRotation(hit.point, Quaternion.LookRotation(normal, Vector3.up));
            if (cross)
            {
                AddChalkStroke(mark, chalk, Vector3.zero, 45f, 0.45f);
                AddChalkStroke(mark, chalk, Vector3.zero, -45f, 0.45f);
                return;
            }
            Vector3 forward = Vector3.Cross(tunnel.sides[i], Vector3.up);
            float d = Vector3.Dot(mark.right, forward) >= 0f ? 1f : -1f;
            AddChalkStroke(mark, chalk, Vector3.zero, 0f, 0.7f);
            AddChalkStroke(mark, chalk, new Vector3(d * 0.25f, 0.075f, 0f), -d * 35f, 0.3f);
            AddChalkStroke(mark, chalk, new Vector3(d * 0.25f, -0.075f, 0f), d * 35f, 0.3f);
            return;
        }
        Debug.LogWarning("[CaveTunnelKit] 분필 표시를 붙일 벽을 찾지 못했습니다: " + tunnel.name + " " + distance + "m");
    }

    private static void AddChalkStroke(Transform mark, Material chalk, Vector3 localPosition, float angle, float length)
    {
        Quaternion rotation = mark.rotation * Quaternion.Euler(0f, 0f, angle);
        Vector3 along = rotation * Vector3.right;
        Vector3 center = mark.TransformPoint(localPosition);
        int pieces = Mathf.Max(2, Mathf.CeilToInt(length / 0.1f));
        float pieceLength = length / pieces;
        Mesh piece = RegionMeshKit.Box(new Vector3(pieceLength + 0.012f, 0.05f, 0.04f));
        for (int k = 0; k < pieces; k++)
        {
            Vector3 p = center + along * ((k + 0.5f) * pieceLength - length * 0.5f);
            if (!RegionMeshKit.CastToSurface(p + mark.forward * 0.3f, -mark.forward, 0.8f, out RaycastHit hit))
            {
                continue;
            }
            RegionMeshKit.Place("Stroke", mark, piece, chalk, hit.point, rotation, RegionMeshKit.ColliderKind.None, false);
        }
    }

    /// <summary>바닥 돌무더기 (갈림길 길잡이). 큰 돌부터 작은 돌까지 쌓고, 맨 아래 돌은 바닥에 조금 묻는다.</summary>
    public void Cairn(Transform parent, Vector3 floorPoint, int seed)
    {
        Transform cairn = new GameObject("Cairn").transform;
        cairn.SetParent(parent, false);
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        float[] sizes = { 0.34f, 0.26f, 0.2f, 0.13f };
        float y = floorPoint.y - 0.04f;
        System.Random random = new System.Random(seed);
        for (int k = 0; k < sizes.Length; k++)
        {
            float flat = sizes[k] * 0.55f;
            y += flat;
            Vector3 jitter = new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 0.05f;
            GameObject piece = RegionMeshKit.Place("CairnStone", cairn, stone, m.boulder, new Vector3(floorPoint.x, y, floorPoint.z) + jitter,
                Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None, k == 0);
            piece.transform.localScale = new Vector3(sizes[k], flat, sizes[k] * 0.9f);
            y += flat * 0.8f;
        }
    }

    /// <summary>시야를 가리는 큰 바위 (키 약 1.9m, 아래 30%는 바닥에 묻힌다). 몰래 무언가 할 수 있는 구석.</summary>
    public void HidingBoulder(Transform group, Vector3 floorPoint, float size, float yaw)
    {
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_Big", 2, 0.18f, 61);
        GameObject boulder = RegionMeshKit.Place("HidingBoulder", group, rock, m.boulder,
            floorPoint + Vector3.up * (size * 0.7f), Quaternion.Euler(0f, yaw, 0f), RegionMeshKit.ColliderKind.None);
        boulder.transform.localScale = new Vector3(size * 1.2f, size, size);
        boulder.AddComponent<SphereCollider>().radius = 0.9f;
    }

    // ------------------------------------------------------------------ 점검

    /// <summary>
    /// 굴 안 1.5m마다 단면 방향 광선 16개 + 아래 1개를 쏜다. 닫힌 관이라 모두 40m 안에서 맞아야 한다.
    /// 맞지 않은 광선 = 뚫린 곳. 일부러 뚫은 천장 구멍 근처의 위쪽 광선은 뺀다. 돌려주는 값 = 뚫린 곳 수.
    /// </summary>
    public int CountOpenings()
    {
        int openings = 0;
        for (int t = 0; t < tunnels.Count; t++)
        {
            Tunnel tunnel = tunnels[t];
            float lastChecked = -10f;
            for (int i = 2; i < tunnel.centers.Count - 2; i++)
            {
                if (tunnel.distances[i] - lastChecked < 1.5f)
                {
                    continue;
                }
                lastChecked = tunnel.distances[i];
                Vector3 origin = tunnel.centers[i] + Vector3.up * 1.2f;
                bool nearHole = IsNearHole(origin, ChimneyRadius + 1.5f);
                for (int k = 0; k <= 16; k++)
                {
                    Vector3 dir = k == 16 ? Vector3.down
                        : tunnel.sides[i] * Mathf.Cos(k / 16f * Mathf.PI * 2f) + Vector3.up * Mathf.Sin(k / 16f * Mathf.PI * 2f);
                    if (nearHole && dir.y > 0.2f)
                    {
                        continue;
                    }
                    if (!RegionMeshKit.CastToSurface(origin, dir, 40f, out RaycastHit _))
                    {
                        openings++;
                        Debug.LogWarning("  뚫린 곳: " + tunnel.name + " " + tunnel.distances[i].ToString("F1") + "m, 방향 " + dir.ToString("F1"));
                    }
                }
            }
        }
        return openings;
    }

    // 석순 밑동 자리: 밑면 둘레에서 가장 낮은 바닥보다 0.1m 아래 (비탈에서도 밑동이 뜨지 않게, RegionMeshKit.LowestFloorUnder)
    private static Vector3 StalagmiteBase(Vector3 floorPoint, float thickness)
    {
        return LowestBase(floorPoint, thickness) - Vector3.up * 0.1f;
    }

    // floorPoint 둘레 radius 안에서 가장 낮은 바닥 높이로 내린 자리
    private static Vector3 LowestBase(Vector3 floorPoint, float radius)
    {
        if (RegionMeshKit.LowestFloorUnder(floorPoint, radius, out float lowest))
        {
            floorPoint.y = Mathf.Min(floorPoint.y, lowest);
        }
        return floorPoint;
    }
}
