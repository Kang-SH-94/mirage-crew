// =============================================================================
// WideRegionKit.cs  (에디터 전용)
// 역할: 새 테마 넓은 지역(G 소금 사막, H 포자 버섯 늪, I 버려진 광산 — 각각 300m x 300m, 약 15분 플레이)이
//       함께 쓰는 도움 함수 모음. 땅 조각 메시, 땅 위 점 찾기, 길 거리 재기, 맵 가장자리 벽, 거리 숨김(LOD),
//       캠프 소품(모닥불, 통나무 의자, 깃대), 얕은 물(물 판 + 느려지는 구역)을 만든다.
// 붙이는 곳: 어디에도 붙이지 않는다. Wide*RegionBuilder들이 부른다.
//
// 넓은 협곡(WideCanyonRegionBuilder)의 같은 이름 함수들을 땅 높이 함수만 바꿔 쓸 수 있게 옮겨 온 것이다.
// 협곡 파일은 다른 작업이 고치고 있어서 건드리지 않고, 새 테마는 이 파일만 쓴다.
//
// 사용 순서: Begin(머티리얼, 높이 함수) → BuildGround → 나머지. 지역 하나를 다 만든 뒤 다른 지역을 만들 때 다시 Begin.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class WideRegionKit
{
    public const float HalfSize = 150f;    // 맵은 300m x 300m (넓은 협곡과 같다)
    public const float ChunkSize = 50f;    // 땅 메시 한 조각. 카메라 밖 조각은 통째로 그리지 않는다
    public const float GridStep = 1f;      // 땅 점 간격 (미터)
    public const float PathHalfWidth = 1.5f;

    /// <summary>
    /// 길 재질(자갈)을 칠할 반폭. 길 가장자리를 ±0.5m 굽이치게 한다.
    /// 땅 점이 1m 간격이라 폭이 일정하면 길 가장자리가 규칙적인 계단·톱니로 보였다 (시안 렌더로 확인).
    /// 들쭉날쭉한 닳은 가장자리로 바꾸면 계단 모양이 눈에 덜 띈다. 걷는 판정(길 보호 구역)은 그대로 PathHalfWidth.
    /// </summary>
    public static float PathPaintHalfWidth(float x, float z)
    {
        return PathHalfWidth + 0.5f * (Mathf.PerlinNoise(x * 0.33f + 3.1f, z * 0.33f + 7.7f) - 0.5f) * 2f;
    }

    // 지금 만드는 지역의 머티리얼과 땅 높이 함수 (Begin에서 정한다)
    private static TestMapMaterials m;
    private static System.Func<float, float, float> heightAt;

    /// <summary>
    /// 지역 하나를 다 만든 뒤 씬 빌더에 넘기는 결과 (넓은 협곡의 Result와 같은 내용 + 씬 빌더가 쓸 값).
    /// </summary>
    public class Result
    {
        public RegionBuildResult region;
        public Vector2[] chestPositions;
        public float[] chestYaws;
        public Vector2[] relicPositions;
        public Vector3 relicDeliveryCenter;     // 유물을 가져다 놓는 곳 = 중간 쉼터
        public float campRadius = 7f;
        public List<ProtectedZoneCheck.Route> routes;
        public Vector2[] mainPath;              // 신기루 열기(긴박감)가 따라오는 길, 시작 방향
        public string label;                    // 콘솔 글 앞에 붙는 지역 이름 (예: "[소금 사막]")
    }

    public static void Begin(TestMapMaterials materials, System.Func<float, float, float> height)
    {
        RegionMeshKit.ResetCache();
        m = materials;
        heightAt = height;
    }

    public static float Range(System.Random random, float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }

    // ------------------------------------------------------------------ 길

    /// <summary>
    /// 꺾인 선을 부드러운 곡선으로 다듬은 점들 (Catmull-Rom 곡선: 원래 점을 모두 지나고 모서리만 둥글어진다).
    /// 구간마다 perSegment개로 쪼갠다. 길이 각진 다각형처럼 보이지 않게 하려고 쓴다.
    /// </summary>
    public static Vector2[] SmoothLine(Vector2[] points, int perSegment)
    {
        List<Vector2> result = new List<Vector2>();
        for (int i = 0; i < points.Length - 1; i++)
        {
            // 양 끝 구간은 바깥 이웃이 없으니 끝점을 되풀이해서 쓴다
            Vector2 p0 = points[Mathf.Max(i - 1, 0)], p1 = points[i], p2 = points[i + 1], p3 = points[Mathf.Min(i + 2, points.Length - 1)];
            for (int k = 0; k < perSegment; k++)
            {
                float t = k / (float)perSegment;
                result.Add(0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t));
            }
        }
        result.Add(points[points.Length - 1]);
        return result.ToArray();
    }

    /// <summary>가장 가까운 길까지 거리와 그 점 (out = 함수가 값을 하나 더 돌려주는 칸)</summary>
    public static float DistanceFromPaths(Vector2[][] paths, float x, float z, out Vector2 nearest)
    {
        Vector2 p = new Vector2(x, z);
        float best = float.MaxValue;
        nearest = p;
        for (int k = 0; k < paths.Length; k++)
        {
            Vector2[] line = paths[k];
            for (int i = 0; i < line.Length - 1; i++)
            {
                Vector2 a = line[i], b = line[i + 1];
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                Vector2 c = a + ab * t;
                float d = (p - c).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    nearest = c;
                }
            }
        }
        return Mathf.Sqrt(best);
    }

    /// <summary>
    /// 길 위 점: line의 segment번째 구간에서 t(0~1)만큼 간 자리에서, 진행 방향 오른쪽으로 side미터 옆 (왼쪽은 음수).
    /// </summary>
    public static Vector2 BesidePath(Vector2[] line, int segment, float t, float side)
    {
        Vector2 a = line[segment], b = line[segment + 1];
        Vector2 direction = (b - a).normalized;
        Vector2 right = new Vector2(direction.y, -direction.x);
        return Vector2.Lerp(a, b, t) + right * side;
    }

    /// <summary>점에서 가장 가까운 길 쪽을 보는 방향 (도). 상자가 길을 보게 돌릴 때 쓴다.</summary>
    public static float YawTowardPath(Vector2[][] paths, Vector2 position)
    {
        DistanceFromPaths(paths, position.x, position.y, out Vector2 nearest);
        Vector2 toward = nearest - position;
        return toward.sqrMagnitude < 0.0001f ? 0f : Mathf.Atan2(toward.x, toward.y) * Mathf.Rad2Deg;
    }

    /// <summary>보물에서 가장 가까운 길 쪽으로 distance만큼 간 자리 (길에서 보물로 걸어가면 밟는 자리 = 함정 자리)</summary>
    public static Vector2 InFrontToward(Vector2[][] paths, Vector2 spot, float distance)
    {
        DistanceFromPaths(paths, spot.x, spot.y, out Vector2 nearest);
        Vector2 toward = nearest - spot;
        return toward.sqrMagnitude < 0.01f ? spot : spot + toward.normalized * distance;
    }

    /// <summary>길 구간 진행 방향 (도). 함정이 길을 따라 놓이게 할 때 쓴다.</summary>
    public static float PathYaw(Vector2[] line, int segment)
    {
        Vector2 d = line[segment + 1] - line[segment];
        return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
    }

    // ------------------------------------------------------------------ 땅

    /// <summary>
    /// (x, z) 땅 위 점. 공식 높이를 땅 메시(1m 격자, 점 사이는 직선)에서 다시 잰다 (CLAUDE.md 1번: 실제 메시 면에 붙인다).
    /// 땅 조각("Ground" 아래)에 맞은 것만 쓴다. 바위·나무·판자 길에 맞으면 공식 높이를 그대로 쓴다.
    /// </summary>
    public static Vector3 Ground(Vector2 p)
    {
        Vector3 formula = new Vector3(p.x, heightAt(p.x, p.y), p.y);
        if (Physics.Raycast(formula + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 1.6f, ~0, QueryTriggerInteraction.Ignore)
            && hit.collider.transform.parent != null && hit.collider.transform.parent.name == "Ground")
        {
            return hit.point;
        }
        return formula;
    }

    public static Vector3 NormalAt(float x, float z)
    {
        const float d = 0.5f;
        float dx = heightAt(x + d, z) - heightAt(x - d, z);
        float dz = heightAt(x, z + d) - heightAt(x, z - d);
        return new Vector3(-dx, 2f * d, -dz).normalized;
    }

    /// <summary>세모 면의 위쪽 법선 (점 순서와 상관없이 y가 양수가 되게 뒤집는다).</summary>
    static Vector3 FaceNormal(Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 n = Vector3.Cross(b - a, c - a).normalized;
        return n.y < 0f ? -n : n;
    }

    /// <summary>기울기 (1 = 45도). 바위·소품을 비탈 한가운데 두지 않으려고 잰다.</summary>
    public static float Slope(Vector2 p)
    {
        Vector3 n = NormalAt(p.x, p.y);
        return Mathf.Sqrt(1f - n.y * n.y) / Mathf.Max(n.y, 0.01f);
    }

    /// <summary>
    /// 땅을 50m 조각 36개로 만든다. surfaceKind(x, z, 법선)가 칸마다 재질 번호(materials 순서)를 고른다.
    /// 법선은 높이 공식에서 바로 계산해서 조각 경계에 이음매가 생기지 않는다.
    /// </summary>
    public static void BuildGround(Transform root, string meshPrefix, Material[] materials,
        System.Func<float, float, Vector3, int> surfaceKind)
    {
        Transform ground = new GameObject("Ground").transform;
        ground.SetParent(root, false);
        int chunks = Mathf.RoundToInt(HalfSize * 2f / ChunkSize);
        int cells = Mathf.RoundToInt(ChunkSize / GridStep);

        for (int cz = 0; cz < chunks; cz++)
        {
            for (int cx = 0; cx < chunks; cx++)
            {
                float startX = -HalfSize + cx * ChunkSize, startZ = -HalfSize + cz * ChunkSize;
                List<Vector3> vertices = new List<Vector3>();
                List<Vector3> normals = new List<Vector3>();
                List<Vector2> uvs = new List<Vector2>();
                for (int iz = 0; iz <= cells; iz++)
                {
                    for (int ix = 0; ix <= cells; ix++)
                    {
                        float x = startX + ix * GridStep, z = startZ + iz * GridStep;
                        vertices.Add(new Vector3(x - startX, heightAt(x, z), z - startZ));
                        normals.Add(NormalAt(x, z));
                        uvs.Add(new Vector2(x, z) * 0.25f); // 4m에 한 번 (월드 기준이라 조각끼리 무늬가 이어진다)
                    }
                }
                List<int>[] triangles = new List<int>[materials.Length];
                for (int s = 0; s < materials.Length; s++)
                {
                    triangles[s] = new List<int>();
                }
                for (int iz = 0; iz < cells; iz++)
                {
                    for (int ix = 0; ix < cells; ix++)
                    {
                        int i00 = iz * (cells + 1) + ix, i10 = i00 + 1, i01 = i00 + cells + 1, i11 = i01 + 1;
                        float x = startX + ix * GridStep, z = startZ + iz * GridStep;
                        // 칸을 세모 둘로 나눌 대각선은 두 끝 높이 차가 작은 쪽으로 고른다.
                        // 가파른 벽(광산 계단 벽, 절벽) 가장자리가 1m 격자를 비스듬히 지날 때
                        // 한쪽 대각선만 쓰면 가장자리가 톱니처럼 들쭉날쭉해 보인다 (시안 렌더로 확인).
                        bool splitOtherWay = Mathf.Abs(vertices[i10].y - vertices[i01].y)
                                           < Mathf.Abs(vertices[i00].y - vertices[i11].y);
                        // 재질은 칸(사각형)이 아니라 세모마다 정한다: 길 가장자리가 1m 계단 모양 대신
                        // 대각선이 섞인 모양이 되어 덜 각져 보인다. 판정점 = 세모의 무게중심.
                        float ax, az, bx, bz;
                        if (splitOtherWay)
                        {
                            ax = x + GridStep * 0.333f; az = z + GridStep * 0.333f;
                            bx = x + GridStep * 0.667f; bz = z + GridStep * 0.667f;
                        }
                        else
                        {
                            ax = x + GridStep * 0.667f; az = z + GridStep * 0.333f;
                            bx = x + GridStep * 0.333f; bz = z + GridStep * 0.667f;
                        }
                        // 위에서 봤을 때 시계 방향 = 앞면이 위를 본다
                        int f0 = i00, f1 = splitOtherWay ? i01 : i11, f2 = i10;
                        int s0 = splitOtherWay ? i10 : i00, s1 = i01, s2 = i11;
                        // 가파름은 세모 면 자체의 법선으로 잰다. 높이 공식의 법선(0.5m 차분)은 벽 위 가장자리에서
                        // 평평하게 읽혀, 벽 면 세모에 길 자갈 재질이 톱니처럼 박혀 보였다.
                        Vector3 firstNormal = FaceNormal(vertices[f0], vertices[f1], vertices[f2]);
                        Vector3 secondNormal = FaceNormal(vertices[s0], vertices[s1], vertices[s2]);
                        List<int> first = triangles[Mathf.Clamp(surfaceKind(ax, az, firstNormal), 0, materials.Length - 1)];
                        List<int> second = triangles[Mathf.Clamp(surfaceKind(bx, bz, secondNormal), 0, materials.Length - 1)];
                        first.Add(f0); first.Add(f1); first.Add(f2);
                        second.Add(s0); second.Add(s1); second.Add(s2);
                    }
                }
                Mesh mesh = new Mesh { name = meshPrefix + "_Ground_" + cx + "_" + cz };
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.subMeshCount = materials.Length;
                for (int s = 0; s < materials.Length; s++)
                {
                    mesh.SetTriangles(triangles[s], s);
                }
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                mesh = RegionMeshKit.SaveMesh(mesh);

                GameObject chunk = RegionMeshKit.Place("Chunk_" + cx + "_" + cz, ground, mesh, materials[0],
                    new Vector3(startX, 0f, startZ), Quaternion.identity, RegionMeshKit.ColliderKind.Mesh);
                chunk.GetComponent<MeshRenderer>().sharedMaterials = materials;
                NatureDecorator.MarkStatic(chunk);
            }
        }
    }

    /// <summary>가장자리: 능선이 막지만, 능선 꼭대기를 넘어가지 못하게 보이지 않는 벽도 둔다</summary>
    public static void BuildBounds(Transform root)
    {
        float edge = HalfSize - 1f;
        float length = HalfSize * 2f;
        RegionMeshKit.InvisibleWall(root, new Vector3(0f, 20f, edge), new Vector3(length, 90f, 1f));
        RegionMeshKit.InvisibleWall(root, new Vector3(0f, 20f, -edge), new Vector3(length, 90f, 1f));
        RegionMeshKit.InvisibleWall(root, new Vector3(edge, 20f, 0f), new Vector3(1f, 90f, length));
        RegionMeshKit.InvisibleWall(root, new Vector3(-edge, 20f, 0f), new Vector3(1f, 90f, length));
    }

    /// <summary>
    /// 묶음(groupNames) 아래 물체마다 LODGroup: 화면에서 아주 작아지면 그리지 않는다.
    /// 300m 맵에서 먼 숲·바위까지 다 그리면 느려진다. 그만큼 먼 것은 안개에 묻혀 어차피 잘 안 보인다.
    /// </summary>
    public static void AddDistanceCulling(Transform root, string label, params string[] groupPaths)
    {
        int count = 0;
        foreach (string groupPath in groupPaths)
        {
            Transform group = root.Find(groupPath);
            if (group == null)
            {
                continue;
            }
            for (int i = 0; i < group.childCount; i++)
            {
                Transform item = group.GetChild(i);
                Renderer[] renderers = item.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0 || item.GetComponent<LODGroup>() != null)
                {
                    continue;
                }
                LODGroup lod = item.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(groupPath.EndsWith("Trees") ? 0.012f : 0.02f, renderers) });
                lod.RecalculateBounds();
                count++;
            }
        }
        Debug.Log(label + " 거리 숨김(LODGroup) " + count + "개");
    }

    // ------------------------------------------------------------------ 장소와 캠프 소품

    public static Transform CreatePlace(Transform parent, string name, Vector2 center)
    {
        Transform place = new GameObject(name).transform;
        place.SetParent(parent, false);
        place.position = Ground(center);
        return place;
    }

    /// <summary>place 기준 (x, z) 땅 위 점 (로컬 좌표)</summary>
    public static Vector3 LocalGround(Transform place, Vector2 local)
    {
        Vector3 world = place.position + new Vector3(local.x, 0f, local.y);
        return Ground(new Vector2(world.x, world.z)) - place.position;
    }

    /// <summary>모닥불 자리: 둘레 돌 + (lit이면) 장작·불꽃·빛, (아니면) 꺼진 재</summary>
    public static void BuildFirePit(Transform camp, float size, bool lit)
    {
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        for (int k = 0; k < 9; k++)
        {
            float angle = k / 9f * Mathf.PI * 2f;
            Vector2 at = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.75f * size;
            NatureDecorator.CreateMeshObject("RingStone", camp, stone, m.boulder, LocalGround(camp, at) + Vector3.up * 0.05f,
                Quaternion.Euler(0f, k * 40f, 0f), new Vector3(0.17f, 0.12f, 0.15f) * size, local: true);
        }
        if (lit)
        {
            FireBuilder.BuildFire(camp, LocalGround(camp, Vector2.zero), size, m, 1.8f, 7f, withSound: true);
        }
        else
        {
            // 꺼진 재: 얇은 원판 (가장자리가 땅에 묻힌다)
            Mesh ash = RegionMeshKit.Cylinder(0.6f * size, 0.5f * size, 0.06f, 12);
            NatureDecorator.CreateMeshObject("Ashes", camp, ash, m.trapHole, LocalGround(camp, Vector2.zero) - Vector3.up * 0.02f,
                Quaternion.identity, Vector3.one, local: true);
        }
    }

    public static void BuildSeatLogs(Transform camp, int count, float distance, int seed)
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

    /// <summary>
    /// 깃발 (2026-12-13 새 디자인): 땅에 0.4m 박힌 가는 장대 + 끝 장식 + 길쭉한 제비꼬리 깃발(바람에 물결) + 밑동 돌무더기.
    /// 예전 네모 천 깃발은 멀리서 "빨래"처럼 보였다. 제비꼬리는 실루엣만으로 깃발로 읽힌다.
    /// 깃발은 의미 있는 자리(시작 캠프, 쉼터, 출구)에만 둔다 (여기저기 많으면 뜻이 흐려진다).
    /// </summary>
    public static void BuildFlagPole(Transform camp, Vector2 at, float height, int seed)
    {
        Vector3 foot = LocalGround(camp, at) - Vector3.up * 0.4f;
        float poleLength = height + 0.4f;
        Mesh poleMesh = RegionMeshKit.Cylinder(0.055f, 0.035f, poleLength, 8);
        GameObject pole = NatureDecorator.CreateMeshObject("FlagPole", camp, poleMesh, m.plankDark, foot, Quaternion.identity, Vector3.one, local: true);
        CapsuleCollider collider = pole.AddComponent<CapsuleCollider>();
        collider.radius = 0.08f;
        collider.height = poleLength;
        collider.center = new Vector3(0f, poleLength * 0.5f, 0f);
        // 장대 끝 장식: 작은 둥근 매듭 (장대와 한 몸으로 붙는다)
        Mesh finial = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_C", 1, 0.07f, 23);
        NatureDecorator.CreateMeshObject("FlagFinial", pole.transform, finial, m.plankDark, new Vector3(0f, poleLength, 0f), Quaternion.identity,
            new Vector3(1f, 1.3f, 1f), local: true);
        // 깃발: 장대 윗부분에 달린다. 장대에서 +X 방향으로 길게 늘어진다 (메시 기준점 = 장대에 닿는 가운데)
        Mesh pennant = ThemeMeshKit.Pennant("Pennant_" + seed, 1.9f, 0.72f, seed);
        GameObject cloth = NatureDecorator.CreateMeshObject("FlagCloth", pole.transform, pennant, m.flagCloth,
            new Vector3(0.05f, poleLength - 0.65f, 0f), Quaternion.identity, Vector3.one, local: true);
        cloth.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 천 그림자는 얇은 줄이라 끈다
        // 밑동 돌무더기: 바람에 쓰러지지 않게 괴어 놓은 돌 (땅에 닿는 곳 접지 표시)
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_C", 1, 0.16f, 23);
        for (int k = 0; k < 6; k++)
        {
            float angle = k / 6f * Mathf.PI * 2f + seed;
            float distance = 0.26f + 0.06f * (k % 2);
            float size = 0.11f + 0.04f * ((k * 7 + seed) % 3);
            NatureDecorator.CreateMeshObject("PoleStone", camp, stone, m.boulder,
                foot + new Vector3(Mathf.Cos(angle) * distance, 0.43f, Mathf.Sin(angle) * distance), Quaternion.Euler(0f, k * 50f, 0f),
                new Vector3(size * 1.2f, size * 0.8f, size), local: true);
        }
    }

    /// <summary>시작 캠프: 불 피운 모닥불, 통나무 의자 셋, 짐 상자 둘, 깃발.</summary>
    public static void BuildStartCamp(Transform places, Vector2 center)
    {
        Transform camp = CreatePlace(places, "StartCamp", center);
        BuildFirePit(camp, 1.1f, true);
        BuildSeatLogs(camp, 3, 2.3f, 0);
        CampPropBuilder.BuildCrate(camp, camp.position + LocalGround(camp, new Vector2(3.2f, -2f)), 0.7f, 20f, m);
        CampPropBuilder.BuildCrate(camp, camp.position + LocalGround(camp, new Vector2(3.9f, -1.1f)), 0.55f, -15f, m);
        BuildFlagPole(camp, new Vector2(-3.2f, 2.4f), 3.4f, 71);
    }

    /// <summary>중간 쉼터: 모닥불, 의자 넷, 깔개, 상자, 깃발 둘 (멀리서도 "쉬는 곳"으로 보이게). 유물을 가져다 놓는 곳.</summary>
    public static Transform BuildRestCamp(Transform places, Vector2 center, int flagCount = 2)
    {
        Transform camp = CreatePlace(places, "RestCamp", center);
        BuildFirePit(camp, 1.2f, true);
        BuildSeatLogs(camp, 4, 2.6f, 10);
        CampPropBuilder.BuildClothSheet(camp, "Bedroll", LocalGround(camp, new Vector2(-4.8f, -2.4f)) + Vector3.up * 0.03f,
            Quaternion.Euler(0f, 25f, 0f), 0.9f, 2f, 0f, m.tentCanvas, 81);
        CampPropBuilder.BuildCrate(camp, camp.position + LocalGround(camp, new Vector2(3.4f, 2.4f)), 0.65f, 35f, m);
        BuildFlagPole(camp, new Vector2(4.2f, -2.8f), 4f, 83);
        if (flagCount > 1)
        {
            BuildFlagPole(camp, new Vector2(4.6f, 2.8f), 3.6f, 84);
        }
        return camp;
    }

    /// <summary>
    /// 다음 지역으로 가는 굴: 북쪽(+z)으로 뚫린 굴 + 양옆 화로·높은 깃발 (CLAUDE.md 11번: 멀리서도 다음 지역 길로 보이게).
    /// floorY: 굴 입구 바닥 높이. 지형 쪽은 같은 값으로 굴 밑을 판다 (CarveExitTunnel).
    /// </summary>
    public static void BuildExit(Transform places, Vector2 mouth, float floorY, Material rock, float tunnelDepth, int seed)
    {
        Vector3 floor = new Vector3(mouth.x, floorY + 0.02f, mouth.y);
        PassageMouthBuilder.Build(places, "ExitMouth", MouthRole.Departure, floor, 0f, m, rock, 5.6f, 6.8f, tunnelDepth, seed);
        Transform marker = CreatePlace(places, "ExitMarker", mouth + new Vector2(0f, -6f));
        FireBuilder.BuildBrazier(marker, LocalGround(marker, new Vector2(-4.2f, 0f)), m, 1.4f, 7f);
        FireBuilder.BuildBrazier(marker, LocalGround(marker, new Vector2(4.2f, 0f)), m, 1.4f, 7f);
        BuildFlagPole(marker, new Vector2(-5.6f, 1.2f), 5f, seed + 1);
        BuildFlagPole(marker, new Vector2(5.6f, 1.2f), 5f, seed + 2);
    }

    /// <summary>
    /// 출구 굴 밑 땅 파기 (넓은 협곡과 같은 규칙): 굴 바닥이 내려가는 만큼 땅도 그 아래로 판다.
    /// 지역 높이 공식의 마지막에 부른다.
    /// </summary>
    public static float CarveExitTunnel(float x, float z, float height, Vector2 mouth, float mouthFloorY, float tunnelDepth)
    {
        float along = z - mouth.y; // 굴은 정북(+z)으로 뚫린다
        // 굴 바위 몸통 위: 땅(가장자리 능선 등)이 바위 꼭대기를 넘어 바위를 덮지 않게 누른다 (PassageMouthBuilder.HillAroundMouth와 짝)
        if (PassageMouthBuilder.TryGetOuterTop(Mathf.Abs(x - mouth.x), along, 5.6f, 6.8f, tunnelDepth, true, out float rockTop))
        {
            height = Mathf.Min(height, mouthFloorY + rockTop - 0.5f);
        }
        // 굴 끝에서 왼쪽으로 꺾여 더 내려가는 굴(PassageMouthDeepBend) 밑도 판다 (뒤 산 비탈이 꺾인 굴 안을 가로지르지 않게)
        if (PassageMouthDeepBend.TryGetFloor(x - mouth.x, along, tunnelDepth, -1f, out float bendFloor))
        {
            height = Mathf.Min(height, mouthFloorY + bendFloor);
        }
        if (along < -1f || along > tunnelDepth + 1.5f || Mathf.Abs(x - mouth.x) > PassageMouthBuilder.CutHalfWidth + 1f)
        {
            return height;
        }
        float ratio = Mathf.Clamp01(along / tunnelDepth);
        float floor = mouthFloorY - PassageMouthBuilder.FloorDrop(ratio) - 0.15f;
        return along < 0f ? Mathf.Min(height, mouthFloorY) : Mathf.Min(height, floor);
    }

    /// <summary>
    /// 길 갈림목마다 본길 다음 방향을 가리키는 화살표 표지판 (갈림길은 표시하지 않는다 = 탐험).
    /// junctions: 갈림길이 갈라지는 본길 점 번호.
    /// </summary>
    public static void BuildSignposts(Transform places, Vector2[] mainPath, Vector2[][] allPaths, int[] junctions)
    {
        for (int i = 0; i < junctions.Length; i++)
        {
            Vector2 at = mainPath[junctions[i]];
            Vector2 next = mainPath[junctions[i] + 1];
            Vector2 direction = (next - at).normalized;
            Vector2 right = new Vector2(direction.y, -direction.x);
            Vector2 postRight = at + direction * 2.5f + right * 2.8f;
            Vector2 postLeft = at + direction * 2.5f - right * 2.8f;
            Vector2 post = DistanceFromPaths(allPaths, postRight.x, postRight.y, out _) >= DistanceFromPaths(allPaths, postLeft.x, postLeft.y, out _)
                ? postRight : postLeft;
            SignpostBuilder.Build(places, "MainRouteSign_" + (i + 1), Ground(post), Ground(next), m);
        }
    }

    // ------------------------------------------------------------------ 얕은 물

    /// <summary>
    /// 둥근 물 판 (위만 보는 원판). 땅이 물 밑을 막고 있어 아래에서 볼 일이 없다.
    /// 가장자리를 조금 울퉁불퉁하게 해 동그란 도장처럼 보이지 않게 한다.
    /// </summary>
    public static Mesh WaterDisc(string name, float radius, int seed)
    {
        const int sides = 28;
        System.Random random = new System.Random(seed);
        List<Vector3> vertices = new List<Vector3> { Vector3.zero };
        List<Vector3> normals = new List<Vector3> { Vector3.up };
        List<Vector2> uvs = new List<Vector2> { new Vector2(0.5f, 0.5f) };
        List<int> triangles = new List<int>();
        float phase = (float)random.NextDouble() * 6f;
        for (int i = 0; i < sides; i++)
        {
            float a = i / (float)sides * Mathf.PI * 2f;
            float r = radius * (1f + 0.12f * Mathf.Sin(a * 3f + phase) + 0.06f * Mathf.Sin(a * 7f + phase * 2f));
            vertices.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
            normals.Add(Vector3.up);
            uvs.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.5f + new Vector2(0.5f, 0.5f));
        }
        for (int i = 0; i < sides; i++)
        {
            // 위에서 봤을 때 시계 방향 = 위가 앞면
            triangles.Add(0);
            triangles.Add(1 + (i + 1) % sides);
            triangles.Add(1 + i);
        }
        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return RegionMeshKit.SaveMesh(mesh);
    }

    /// <summary>
    /// 길쭉한 호수 물 판 (위만 보는 판). radiusX = 긴 반지름, radiusZ = 짧은 반지름, yawDegrees = 누운 방향.
    /// 가장자리는 큰 굽이와 작은 굽이로 울퉁불퉁하다. 둘레 점이 많아(48) 타원이 각져 보이지 않는다.
    /// </summary>
    public static Mesh WaterEllipse(string name, float radiusX, float radiusZ, float yawDegrees, int seed)
    {
        const int sides = 48;
        System.Random random = new System.Random(seed);
        float phase = (float)random.NextDouble() * 6f;
        float yaw = yawDegrees * Mathf.Deg2Rad;
        List<Vector3> vertices = new List<Vector3> { Vector3.zero };
        List<Vector3> normals = new List<Vector3> { Vector3.up };
        List<Vector2> uvs = new List<Vector2> { new Vector2(0.5f, 0.5f) };
        List<int> triangles = new List<int>();
        for (int i = 0; i < sides; i++)
        {
            float a = i / (float)sides * Mathf.PI * 2f;
            float wobble = 1f + 0.10f * Mathf.Sin(a * 3f + phase) + 0.06f * Mathf.Sin(a * 5f + phase * 2f) + 0.03f * Mathf.Sin(a * 9f + phase * 3f);
            float px = Mathf.Cos(a) * radiusX * wobble, pz = Mathf.Sin(a) * radiusZ * wobble;
            vertices.Add(new Vector3(px * Mathf.Cos(yaw) - pz * Mathf.Sin(yaw), 0f, px * Mathf.Sin(yaw) + pz * Mathf.Cos(yaw)));
            normals.Add(Vector3.up);
            uvs.Add(new Vector2(px / radiusX, pz / radiusZ) * 0.5f + new Vector2(0.5f, 0.5f));
        }
        for (int i = 0; i < sides; i++)
        {
            // 위에서 봤을 때 시계 방향 = 위가 앞면
            triangles.Add(0);
            triangles.Add(1 + (i + 1) % sides);
            triangles.Add(1 + i);
        }
        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return RegionMeshKit.SaveMesh(mesh);
    }

    /// <summary>
    /// 물 위에 "물속이면 느려지는" 보이지 않는 구역을 세운다 (ShallowWaterZone). size = 가로, 세로(미터).
    /// </summary>
    public static void AddWaterSlowZone(Transform parent, string name, Vector3 center, Vector2 size, float surfaceY, float slow)
    {
        GameObject zone = new GameObject(name);
        zone.transform.SetParent(parent, false);
        zone.transform.position = new Vector3(center.x, surfaceY, center.z);
        zone.layer = 2; // Ignore Raycast: 카메라·땅 찾기 광선에 걸리지 않게
        BoxCollider box = zone.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(size.x, 2.4f, size.y); // 물 위아래로 넉넉히 (발 높이는 스크립트가 따로 잰다)
        zone.AddComponent<ShallowWaterZone>().Configure(surfaceY, slow);
    }

    /// <summary>
    /// 반투명 물 머티리얼 (URP Lit, Transparent). 매끈해서 하늘이 비친다.
    /// 반투명은 "땅 위에 깔린 물 판"에만 쓴다 (CLAUDE.md 1번: 빛줄기·안개 같은 공중 판은 반투명으로 만들지 않는다).
    /// </summary>
    public static Material TransparentWaterMaterial(string folder, string name, Color color, float smoothness)
    {
        Material material = EditorAssetUtility.CreateOrLoadLitMaterial(folder, name, color, smoothness, null);
        material.SetFloat("_Surface", 1f);         // 0 = 불투명, 1 = 반투명
        material.SetFloat("_Blend", 0f);           // 알파 섞기
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        material.SetShaderPassEnabled("ShadowCaster", false); // 물은 그림자를 만들지 않는다
        UnityEditor.EditorUtility.SetDirty(material);
        return material;
    }
}
