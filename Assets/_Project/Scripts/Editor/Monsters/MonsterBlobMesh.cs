// =============================================================================
// MonsterBlobMesh.cs  (에디터 전용)
// 역할: 타원체·캡슐 여러 개를 "녹여 붙인" 매끈한 한 덩어리 메시를 만든다 (몬스터 몸통·다리·머리·꼬리).
// 붙이는 곳: 어디에도 붙이지 않는다. MonsterShapeBuilder가 불러 쓴다.
//
// 왜 필요한가 (테스트 지적: "팔다리가 몸에 부드럽게 이어지지 않는다", "배경에 비해 몬스터 그래픽이 너무 낮다"):
//   예전에는 공·원기둥을 그냥 겹쳐 놓아서, 원기둥이 공 밖으로 툭 튀어나온 이음새와 마디가 그대로 보였다.
//   이 도구는 조각마다 "표면까지의 거리"를 계산하고, 가까운 조각끼리는 거리를 부드럽게 섞어(smooth min)
//   찰흙을 이어 붙인 것처럼 하나의 매끈한 표면을 만든다. 몸통과 다리, 목과 머리가 골 없이 이어진다.
//
// 만드는 방법 (Surface Nets):
//   1) 조각들을 감싸는 상자를 cellSize 간격 격자로 나누고, 격자점마다 거리 값을 잰다 (음수 = 안, 양수 = 밖).
//   2) 안과 밖이 바뀌는 칸마다 점 하나를 놓는다 (칸 모서리에서 0이 되는 자리들의 평균).
//   3) 안·밖이 바뀌는 격자 선마다, 그 선을 둘러싼 네 칸의 점을 이어 사각형(삼각형 둘)을 만든다.
//   4) 점을 표면(거리 0)으로 두 번 끌어당겨 더 매끈하게 하고, 거리의 기울기로 법선(빛 방향)을 정한다.
//   메시는 에디터에서 맵을 만들 때 한 번만 계산해 .asset으로 저장된다 → 게임 중 비용은 보통 메시와 같다.
//
// 색 나누기: 조각마다 재질 번호가 있고, 각 삼각형은 가장 가까운 조각의 재질을 쓴다 (여우의 흰 가슴·검은 양말).
// UV: 한 축(axis)을 감싸는 원통 투영. 이음매를 넘는 삼각형은 점을 복제해 질감이 번지지 않게 한다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class MonsterBlobMesh
{
    private const string MeshFolder = "Assets/_Project/Art/Meshes/Generated";

    // 조각 하나. 타원체는 center/radii/rotation, 캡슐(굵기가 변하는 막대)은 start/end/radiusStart/radiusEnd를 쓴다.
    private struct BlobPart
    {
        public bool isCapsule;
        public bool isBox;
        public Vector3 center;
        public Vector3 radii;
        public Quaternion inverseRotation;
        public Vector3 start;
        public Vector3 end;
        public float radiusStart;
        public float radiusEnd;
        public float rounding;
        public int materialIndex;
    }

    // 깎아 낸 자리 (이 빠진 모서리). 이 구 안쪽은 표면에서 날카롭게 파낸다.
    private struct CarveSphere
    {
        public Vector3 center;
        public float radius;
    }

    // 같은 맵 만들기 안에서 같은 이름의 메시를 다시 계산하지 않게 기억해 둔다 (가짜 몬스터 풀도 같은 몸을 쓴다).
    // 스크립트를 고치면 Unity가 static 값을 지우므로(도메인 리로드) 바뀐 모양은 다음 맵 만들기에서 새로 계산된다.
    private static readonly Dictionary<string, Mesh> builtThisSession = new Dictionary<string, Mesh>();

    private readonly List<BlobPart> parts = new List<BlobPart>();
    private readonly List<CarveSphere> carves = new List<CarveSphere>();

    /// <summary>
    /// true면 면마다 점을 따로 두어 각진 면으로 칠한다 (깎은 돌처럼 날카로운 끌 자국 면). 생물은 false(매끈).
    /// 각진 면의 UV는 면 방향에 맞춰 세 방향 중 하나로 비춘다 (사진 질감이 늘어나지 않게).
    /// </summary>
    public bool flatShaded;
    private readonly float cellSize;
    private readonly float blend;

    /// <param name="cellSize">격자 간격(m). 작을수록 매끈하지만 점이 많아진다 (삼각형 수 ≈ 겉넓이 ÷ 칸² x 2). 몬스터 한 마리 약 3~5만 개를 넘지 않게 잡는다.</param>
    /// <param name="blend">조각끼리 녹아 붙는 폭(m). 클수록 이음새가 둥글게 메워진다.</param>
    public MonsterBlobMesh(float cellSize, float blend)
    {
        this.cellSize = cellSize;
        this.blend = blend;
    }

    /// <summary>타원체 조각. euler = 회전(도), radii = 세 방향 반지름.</summary>
    public void Ellipsoid(Vector3 center, Vector3 radii, Vector3 euler, int materialIndex)
    {
        BlobPart part = new BlobPart();
        part.center = center;
        part.radii = radii;
        part.inverseRotation = Quaternion.Inverse(Quaternion.Euler(euler));
        part.materialIndex = materialIndex;
        parts.Add(part);
    }

    /// <summary>
    /// 상자 조각: 모서리를 rounding(m)만큼 살짝 굴린 직육면체. 깎은 돌·갑옷처럼 날카로운 면이 필요할 때 쓴다.
    /// halfSize = 가운데에서 면까지 거리 (크기의 절반).
    /// </summary>
    public void Box(Vector3 center, Vector3 halfSize, Vector3 euler, float rounding, int materialIndex)
    {
        BlobPart part = new BlobPart();
        part.isBox = true;
        part.center = center;
        part.radii = halfSize;
        part.rounding = rounding;
        part.inverseRotation = Quaternion.Inverse(Quaternion.Euler(euler));
        part.materialIndex = materialIndex;
        parts.Add(part);
    }

    /// <summary>구 모양으로 표면을 파낸다 (이 빠진 모서리, 깨진 귀퉁이). 녹여 붙이지 않고 날카롭게 잘라 낸다.</summary>
    public void Carve(Vector3 center, float radius)
    {
        CarveSphere carve = new CarveSphere();
        carve.center = center;
        carve.radius = radius;
        carves.Add(carve);
    }

    /// <summary>캡슐 조각: start에서 end까지 이어지는 둥근 막대. 반지름은 두 끝 사이에서 고르게 변한다 (다리, 꼬리, 목).</summary>
    public void Capsule(Vector3 start, Vector3 end, float radiusStart, float radiusEnd, int materialIndex)
    {
        BlobPart part = new BlobPart();
        part.isCapsule = true;
        part.start = start;
        part.end = end;
        part.radiusStart = radiusStart;
        part.radiusEnd = radiusEnd;
        part.materialIndex = materialIndex;
        parts.Add(part);
    }

    // ------------------------------------------------------------------ 거리 계산

    private static float PartDistance(BlobPart part, Vector3 p)
    {
        if (part.isBox)
        {
            // 둥근 모서리 상자까지의 거리 (정확한 식)
            Vector3 boxLocal = part.inverseRotation * (p - part.center);
            Vector3 q = new Vector3(Mathf.Abs(boxLocal.x), Mathf.Abs(boxLocal.y), Mathf.Abs(boxLocal.z)) - part.radii + Vector3.one * part.rounding;
            Vector3 outside = Vector3.Max(q, Vector3.zero);
            return outside.magnitude + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0f) - part.rounding;
        }
        if (part.isCapsule)
        {
            Vector3 axis = part.end - part.start;
            float t = Mathf.Clamp01(Vector3.Dot(p - part.start, axis) / Mathf.Max(axis.sqrMagnitude, 1e-8f));
            float radius = Mathf.Lerp(part.radiusStart, part.radiusEnd, t);
            return (p - (part.start + axis * t)).magnitude - radius;
        }
        // 타원체까지의 거리 (근사식): 정확하지 않아도 표면(0) 자리는 정확하고, 섞을 때 충분히 부드럽다
        Vector3 local = part.inverseRotation * (p - part.center);
        Vector3 scaled = new Vector3(local.x / part.radii.x, local.y / part.radii.y, local.z / part.radii.z);
        Vector3 scaled2 = new Vector3(scaled.x / part.radii.x, scaled.y / part.radii.y, scaled.z / part.radii.z);
        float k0 = scaled.magnitude;
        float k1 = scaled2.magnitude;
        if (k1 < 1e-6f)
        {
            return -Mathf.Min(part.radii.x, Mathf.Min(part.radii.y, part.radii.z));
        }
        return k0 * (k0 - 1f) / k1;
    }

    // 부드러운 최솟값: 두 표면이 blend 폭 안에 있으면 골을 메우며 둥글게 이어 붙인다
    private float SmoothMin(float a, float b)
    {
        float h = Mathf.Max(blend - Mathf.Abs(a - b), 0f) / blend;
        return Mathf.Min(a, b) - h * h * blend * 0.25f;
    }

    private float Field(Vector3 p)
    {
        float distance = PartDistance(parts[0], p);
        for (int i = 1; i < parts.Count; i++)
        {
            distance = SmoothMin(distance, PartDistance(parts[i], p));
        }
        for (int i = 0; i < carves.Count; i++)
        {
            // 파낸 자리: "구 바깥"과 겹치는 부분만 남긴다 (max = 교집합). 날카로운 깨진 면이 생긴다.
            distance = Mathf.Max(distance, carves[i].radius - (p - carves[i].center).magnitude);
        }
        return distance;
    }

    private Vector3 Gradient(Vector3 p)
    {
        float e = cellSize * 0.25f;
        return new Vector3(
            Field(p + new Vector3(e, 0f, 0f)) - Field(p - new Vector3(e, 0f, 0f)),
            Field(p + new Vector3(0f, e, 0f)) - Field(p - new Vector3(0f, e, 0f)),
            Field(p + new Vector3(0f, 0f, e)) - Field(p - new Vector3(0f, 0f, e))) / (2f * e);
    }

    private int NearestPartMaterial(Vector3 p)
    {
        int best = 0;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < parts.Count; i++)
        {
            float d = PartDistance(parts[i], p);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = parts[i].materialIndex;
            }
        }
        return best;
    }

    // ------------------------------------------------------------------ 메시 만들기

    /// <summary>
    /// 메시를 만들어 저장한다. materialCount = 재질 칸 수 (조각의 재질 번호 최댓값 + 1).
    /// uvAxis = 원통 투영의 축 (몸통은 앞뒤 Z, 다리는 위아래 Y). uvScale = 1m당 질감 반복 수.
    /// </summary>
    public Mesh Build(string name, int materialCount, Vector3 uvAxis, float uvScale)
    {
        Mesh cached;
        if (builtThisSession.TryGetValue(name, out cached) && cached != null)
        {
            return cached;
        }
        // 1) 격자 범위: 모든 조각을 감싸는 상자 + 여유
        Vector3 min = Vector3.one * float.MaxValue;
        Vector3 max = Vector3.one * float.MinValue;
        foreach (BlobPart part in parts)
        {
            if (part.isBox)
            {
                float r = part.radii.magnitude;
                min = Vector3.Min(min, part.center - Vector3.one * r);
                max = Vector3.Max(max, part.center + Vector3.one * r);
            }
            else if (part.isCapsule)
            {
                float r = Mathf.Max(part.radiusStart, part.radiusEnd);
                min = Vector3.Min(min, Vector3.Min(part.start, part.end) - Vector3.one * r);
                max = Vector3.Max(max, Vector3.Max(part.start, part.end) + Vector3.one * r);
            }
            else
            {
                float r = Mathf.Max(part.radii.x, Mathf.Max(part.radii.y, part.radii.z));
                min = Vector3.Min(min, part.center - Vector3.one * r);
                max = Vector3.Max(max, part.center + Vector3.one * r);
            }
        }
        float margin = blend + cellSize * 2f;
        min -= Vector3.one * margin;
        max += Vector3.one * margin;
        int nx = Mathf.CeilToInt((max.x - min.x) / cellSize) + 1;
        int ny = Mathf.CeilToInt((max.y - min.y) / cellSize) + 1;
        int nz = Mathf.CeilToInt((max.z - min.z) / cellSize) + 1;

        float[] values = new float[nx * ny * nz];
        for (int z = 0; z < nz; z++)
        {
            for (int y = 0; y < ny; y++)
            {
                for (int x = 0; x < nx; x++)
                {
                    values[x + nx * (y + ny * z)] = Field(min + new Vector3(x, y, z) * cellSize);
                }
            }
        }

        // 2) 안·밖이 바뀌는 칸마다 점 하나
        int[] cellVertex = new int[nx * ny * nz];
        for (int i = 0; i < cellVertex.Length; i++)
        {
            cellVertex[i] = -1;
        }
        List<Vector3> vertices = new List<Vector3>();
        int[,] cubeEdges =
        {
            { 0, 1 }, { 2, 3 }, { 4, 5 }, { 6, 7 }, // x 방향 모서리
            { 0, 2 }, { 1, 3 }, { 4, 6 }, { 5, 7 }, // y 방향
            { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 }, // z 방향
        };
        float[] corner = new float[8];
        for (int z = 0; z < nz - 1; z++)
        {
            for (int y = 0; y < ny - 1; y++)
            {
                for (int x = 0; x < nx - 1; x++)
                {
                    int insideCount = 0;
                    for (int c = 0; c < 8; c++)
                    {
                        corner[c] = values[(x + (c & 1)) + nx * ((y + ((c >> 1) & 1)) + ny * (z + ((c >> 2) & 1)))];
                        if (corner[c] < 0f)
                        {
                            insideCount++;
                        }
                    }
                    if (insideCount == 0 || insideCount == 8)
                    {
                        continue;
                    }
                    Vector3 sum = Vector3.zero;
                    int crossings = 0;
                    for (int e = 0; e < 12; e++)
                    {
                        int a = cubeEdges[e, 0];
                        int b = cubeEdges[e, 1];
                        if ((corner[a] < 0f) == (corner[b] < 0f))
                        {
                            continue;
                        }
                        float t = corner[a] / (corner[a] - corner[b]);
                        Vector3 pa = new Vector3(a & 1, (a >> 1) & 1, (a >> 2) & 1);
                        Vector3 pb = new Vector3(b & 1, (b >> 1) & 1, (b >> 2) & 1);
                        sum += Vector3.Lerp(pa, pb, t);
                        crossings++;
                    }
                    cellVertex[x + nx * (y + ny * z)] = vertices.Count;
                    vertices.Add(min + (new Vector3(x, y, z) + sum / crossings) * cellSize);
                }
            }
        }

        // 3) 안·밖이 바뀌는 격자 선마다 둘러싼 네 칸의 점을 사각형으로 잇는다
        List<int> quads = new List<int>();
        for (int z = 1; z < nz - 1; z++)
        {
            for (int y = 1; y < ny - 1; y++)
            {
                for (int x = 1; x < nx - 1; x++)
                {
                    float here = values[x + nx * (y + ny * z)];
                    // x 방향 선: (x,y,z)→(x+1,y,z), 둘러싼 칸은 y-1..y, z-1..z
                    AddQuadIfCrossing(quads, cellVertex, nx, ny, here, values[(x + 1) + nx * (y + ny * z)],
                        Cell(nx, ny, x, y - 1, z - 1), Cell(nx, ny, x, y, z - 1), Cell(nx, ny, x, y, z), Cell(nx, ny, x, y - 1, z));
                    // y 방향 선: 둘러싼 칸은 z-1..z, x-1..x
                    AddQuadIfCrossing(quads, cellVertex, nx, ny, here, values[x + nx * ((y + 1) + ny * z)],
                        Cell(nx, ny, x - 1, y, z - 1), Cell(nx, ny, x - 1, y, z), Cell(nx, ny, x, y, z), Cell(nx, ny, x, y, z - 1));
                    // z 방향 선: 둘러싼 칸은 x-1..x, y-1..y
                    AddQuadIfCrossing(quads, cellVertex, nx, ny, here, values[x + nx * (y + ny * (z + 1))],
                        Cell(nx, ny, x - 1, y - 1, z), Cell(nx, ny, x, y - 1, z), Cell(nx, ny, x, y, z), Cell(nx, ny, x - 1, y, z));
                }
            }
        }

        // 4) 점을 표면으로 끌어당기고(두 번), 법선을 정한다
        List<Vector3> normals = new List<Vector3>(vertices.Count);
        for (int i = 0; i < vertices.Count; i++)
        {
            Vector3 p = vertices[i];
            for (int step = 0; step < 2; step++)
            {
                Vector3 g = Gradient(p);
                float g2 = g.sqrMagnitude;
                if (g2 > 1e-8f)
                {
                    Vector3 move = g * (Field(p) / g2);
                    // 한 칸 넘게 움직이면 모양이 뒤틀리니 한 칸 안으로 제한
                    p -= Vector3.ClampMagnitude(move, cellSize);
                }
            }
            vertices[i] = p;
            Vector3 n = Gradient(p);
            normals.Add(n.sqrMagnitude > 1e-10f ? n.normalized : Vector3.up);
        }

        if (flatShaded)
        {
            return BuildFlat(name, materialCount, vertices, quads, uvScale);
        }

        // 5) 사각형 → 삼각형, 재질별로 나누고, 원통 UV (이음매를 넘는 삼각형은 점을 복제)
        Vector3 axis = uvAxis.normalized;
        Vector3 refA = Mathf.Abs(axis.y) > 0.9f ? Vector3.forward : Vector3.up;
        Vector3 sideA = Vector3.Cross(axis, refA).normalized;
        Vector3 sideB = Vector3.Cross(axis, sideA);
        Vector3 centerOfMass = Vector3.zero;
        foreach (Vector3 v in vertices)
        {
            centerOfMass += v;
        }
        centerOfMass /= Mathf.Max(1, vertices.Count);
        // 원통 둘레 길이(대략)에 맞춰 u를 늘린다 → 질감이 둘레 방향으로 찌그러지지 않는다
        float averageRadius = 0f;
        foreach (Vector3 v in vertices)
        {
            Vector3 d = v - centerOfMass;
            averageRadius += (d - axis * Vector3.Dot(d, axis)).magnitude;
        }
        averageRadius /= Mathf.Max(1, vertices.Count);
        float uPeriod = Mathf.Max(0.05f, 2f * Mathf.PI * averageRadius) * uvScale;

        List<Vector2> uvs = new List<Vector2>(vertices.Count);
        for (int i = 0; i < vertices.Count; i++)
        {
            Vector3 d = vertices[i] - centerOfMass;
            float angle = Mathf.Atan2(Vector3.Dot(d, sideA), Vector3.Dot(d, sideB)); // -π..π, 이음매는 sideB 반대쪽
            uvs.Add(new Vector2((angle / (2f * Mathf.PI) + 0.5f) * uPeriod, Vector3.Dot(vertices[i], axis) * uvScale));
        }

        List<int>[] submeshes = new List<int>[materialCount];
        for (int i = 0; i < materialCount; i++)
        {
            submeshes[i] = new List<int>();
        }
        Dictionary<int, int> wrappedCopy = new Dictionary<int, int>();
        int[] tri = new int[3];
        for (int q = 0; q < quads.Count; q += 4)
        {
            for (int half = 0; half < 2; half++)
            {
                tri[0] = quads[q];
                tri[1] = quads[q + 1 + half];
                tri[2] = quads[q + 2 + half];
                // 이음매 넘는 삼각형: u 차이가 반 바퀴 넘으면 작은 쪽 점을 한 바퀴 더한 복제점으로 바꾼다
                float uMin = Mathf.Min(uvs[tri[0]].x, Mathf.Min(uvs[tri[1]].x, uvs[tri[2]].x));
                float uMax = Mathf.Max(uvs[tri[0]].x, Mathf.Max(uvs[tri[1]].x, uvs[tri[2]].x));
                if (uMax - uMin > uPeriod * 0.5f)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        if (uvs[tri[k]].x < uPeriod * 0.5f)
                        {
                            int copy;
                            if (!wrappedCopy.TryGetValue(tri[k], out copy))
                            {
                                copy = vertices.Count;
                                vertices.Add(vertices[tri[k]]);
                                normals.Add(normals[tri[k]]);
                                uvs.Add(uvs[tri[k]] + new Vector2(uPeriod, 0f));
                                wrappedCopy[tri[k]] = copy;
                            }
                            tri[k] = copy;
                        }
                    }
                }
                Vector3 middle = (vertices[tri[0]] + vertices[tri[1]] + vertices[tri[2]]) / 3f;
                int material = Mathf.Clamp(NearestPartMaterial(middle), 0, materialCount - 1);
                submeshes[material].Add(tri[0]);
                submeshes[material].Add(tri[1]);
                submeshes[material].Add(tri[2]);
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = name;
        if (vertices.Count > 65000)
        {
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        }
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = materialCount;
        for (int i = 0; i < materialCount; i++)
        {
            mesh.SetTriangles(submeshes[i], i);
        }
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        Mesh saved = EditorAssetUtility.SaveOrLoadMesh(MeshFolder, mesh);
        builtThisSession[name] = saved;
        return saved;
    }

    // 각진 면 메시: 삼각형마다 점 세 개를 따로 두고 면 방향을 법선으로 쓴다 (깎은 돌의 끌 자국 면).
    // UV는 면이 보는 방향에 따라 (x,z) / (z,y) / (x,y) 중 하나로 비춘다 (NatureMeshLibrary와 같은 상자 투영).
    private Mesh BuildFlat(string name, int materialCount, List<Vector3> points, List<int> quads, float uvScale)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int>[] submeshes = new List<int>[materialCount];
        for (int i = 0; i < materialCount; i++)
        {
            submeshes[i] = new List<int>();
        }
        for (int q = 0; q < quads.Count; q += 4)
        {
            for (int half = 0; half < 2; half++)
            {
                Vector3 a = points[quads[q]];
                Vector3 b = points[quads[q + 1 + half]];
                Vector3 c = points[quads[q + 2 + half]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-12f)
                {
                    continue; // 넓이가 0인 삼각형은 법선이 0이 되어 번쩍일 수 있으니 뺀다
                }
                n.Normalize();
                int material = Mathf.Clamp(NearestPartMaterial((a + b + c) / 3f), 0, materialCount - 1);
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                int start = vertices.Count;
                Vector3[] corners = { a, b, c };
                for (int k = 0; k < 3; k++)
                {
                    Vector3 p = corners[k];
                    vertices.Add(p);
                    normals.Add(n);
                    if (ay >= ax && ay >= az) uvs.Add(new Vector2(p.x, p.z) * uvScale);
                    else if (ax >= az) uvs.Add(new Vector2(p.z, p.y) * uvScale);
                    else uvs.Add(new Vector2(p.x, p.y) * uvScale);
                    submeshes[material].Add(start + k);
                }
            }
        }
        Mesh mesh = new Mesh();
        mesh.name = name;
        if (vertices.Count > 65000)
        {
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        }
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = materialCount;
        for (int i = 0; i < materialCount; i++)
        {
            mesh.SetTriangles(submeshes[i], i);
        }
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        Mesh saved = EditorAssetUtility.SaveOrLoadMesh(MeshFolder, mesh);
        builtThisSession[name] = saved;
        return saved;
    }

    private static int Cell(int nx, int ny, int x, int y, int z)
    {
        return x + nx * (y + ny * z);
    }

    // 선 양끝의 안·밖이 다르면 네 칸의 점으로 사각형 하나. 안→밖 방향에 따라 감는 순서를 뒤집어 앞면이 바깥을 보게 한다.
    private static void AddQuadIfCrossing(List<int> quads, int[] cellVertex, int nx, int ny, float a, float b, int c0, int c1, int c2, int c3)
    {
        if ((a < 0f) == (b < 0f))
        {
            return;
        }
        int v0 = cellVertex[c0], v1 = cellVertex[c1], v2 = cellVertex[c2], v3 = cellVertex[c3];
        if (v0 < 0 || v1 < 0 || v2 < 0 || v3 < 0)
        {
            return;
        }
        if (a < 0f)
        {
            quads.Add(v0); quads.Add(v1); quads.Add(v2); quads.Add(v3);
        }
        else
        {
            quads.Add(v0); quads.Add(v3); quads.Add(v2); quads.Add(v1);
        }
    }
}
