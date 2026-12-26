// =============================================================================
// ThemeMeshKit.cs  (에디터 전용)
// 역할: 새 테마 지역(소금 사막, 포자 버섯 늪, 버려진 광산)에만 나오는 모양을 코드로 만든다.
//       소금 기둥, 버섯 갓·대, 배 몸통(좌초된 배, 가라앉은 나룻배), 지붕 삼각 기둥.
// 붙이는 곳: 어디에도 붙이지 않는다. Wide*RegionBuilder들이 부른다.
//
// 규칙 (CLAUDE.md 11번):
//   - 모든 메시는 닫힌 모양이다 (아래·안쪽에서 봐도 구멍이 없다). MeshHoleCheck가 "구멍 있는 메시 0종"을 확인한다.
//   - 이음매(UV가 0→1로 넘어가는 줄)에는 점을 두 번 두지만, 그 두 점의 법선(빛 방향)을 평균 내서 줄이 보이지 않게 한다.
//   - 같은 이름의 메시는 한 번만 만들어 저장하고 돌려 쓴다 (모양이 같은 소금 기둥 수십 개 = 메시 하나).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class ThemeMeshKit
{
    private static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

    public static void ResetCache()
    {
        cache.Clear();
    }

    /// <summary>
    /// 돌림 모양(도자기 물레처럼 옆모습 하나를 한 바퀴 돌린 모양). profile = (반지름, 높이) 점들,
    /// 첫 점과 마지막 점은 반지름 0 (아래 꼭지, 위 꼭지)이어야 닫힌 모양이 된다. 아래 꼭지 → 바깥 → 위 꼭지 순서.
    /// shape(고리 번호, 각도) → (반지름 배율, 높이 더하기): 울퉁불퉁함·주름을 넣는다.
    /// shift(고리 번호) → (x, z) 옆으로 밀기: 기울어진 기둥처럼 고리 가운데를 옆으로 옮길 때 쓴다 (없으면 가운데 정렬).
    /// </summary>
    public static Mesh Revolve(string name, List<Vector2> profile, int sides, System.Func<int, float, Vector2> shape,
        System.Func<int, Vector2> shift = null)
    {
        if (cache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        int rings = profile.Count;
        // 옆면 길이로 v를 매긴다 (질감이 위아래로 늘어나지 않게)
        float[] along = new float[rings];
        for (int r = 1; r < rings; r++)
        {
            along[r] = along[r - 1] + Vector2.Distance(profile[r], profile[r - 1]);
        }
        float maxRadius = 0.01f;
        for (int r = 0; r < rings; r++)
        {
            maxRadius = Mathf.Max(maxRadius, profile[r].x);
        }
        float perimeter = Mathf.PI * 2f * maxRadius;

        for (int r = 0; r < rings; r++)
        {
            for (int i = 0; i <= sides; i++)
            {
                float angle = (i % sides) / (float)sides * Mathf.PI * 2f;
                Vector2 extra = shape != null ? shape(r, angle) : new Vector2(1f, 0f);
                float radius = profile[r].x * extra.x;
                Vector2 offset = shift != null ? shift(r) : Vector2.zero;
                vertices.Add(new Vector3(Mathf.Cos(angle) * radius + offset.x, profile[r].y + extra.y, Mathf.Sin(angle) * radius + offset.y));
                uvs.Add(new Vector2(i / (float)sides * perimeter * 0.5f, along[r] * 0.5f));
            }
        }
        int row = sides + 1;
        for (int r = 0; r < rings - 1; r++)
        {
            for (int i = 0; i < sides; i++)
            {
                int a = r * row + i, b = a + 1, c = a + row, d = c + 1;
                // 아래에서 위로 올라가는 고리를 바깥에서 봤을 때 시계 방향 = 바깥이 앞면
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
        }
        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        SmoothSeam(mesh, rings, row);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        mesh = RegionMeshKit.SaveMesh(mesh);
        cache[name] = mesh;
        return mesh;
    }

    // 이음매의 겹친 두 점(고리의 첫 점과 마지막 점)의 법선을 평균 낸다. 꼭지(반지름 0)의 점들도 하나로 모은다.
    private static void SmoothSeam(Mesh mesh, int rings, int row)
    {
        Vector3[] normals = mesh.normals;
        for (int r = 0; r < rings; r++)
        {
            int first = r * row, last = first + row - 1;
            Vector3 average = (normals[first] + normals[last]).normalized;
            normals[first] = average;
            normals[last] = average;
        }
        // 아래·위 꼭지: 고리 전체가 한 점이라 법선을 똑바로 아래·위로
        for (int i = 0; i < row; i++)
        {
            normals[i] = Vector3.down;
            normals[(rings - 1) * row + i] = Vector3.up;
        }
        mesh.normals = normals;
    }

    // ------------------------------------------------------------------ 소금 사막

    /// <summary>
    /// 소금 기둥 하나: 높이 1, 밑동 반지름 1 기준 (배율로 키운다). 물이 마르며 층층이 쌓인 띠(볼록한 테)와
    /// 둥근 머리. 바닥 면까지 닫혀 있어서 기울여 놓아도 구멍이 없다. 기준점 = 밑면 가운데.
    /// 쓸 때: localScale = (굵기, 높이, 굵기). 굵기 0.5~1.6, 높이 1.5~6.
    /// </summary>
    public static Mesh SaltPillar(int seed)
    {
        System.Random random = new System.Random(seed * 131 + 7);
        float phase = (float)random.NextDouble() * 6f;
        float bands = 5f + random.Next(4);
        List<Vector2> profile = new List<Vector2> { new Vector2(0f, 0f) };
        const int body = 14;
        for (int r = 0; r <= body; r++)
        {
            float t = r / (float)body;
            // 위로 갈수록 가늘어지다 머리에서 조금 부푼다 + 층마다 볼록한 띠
            float radius = Mathf.Lerp(1f, 0.42f, t) + 0.1f * Mathf.Sin(t * bands * Mathf.PI * 2f + phase) * (1f - t * 0.5f);
            if (t > 0.82f)
            {
                radius += (t - 0.82f) * 0.9f; // 머리 테가 살짝 넓다 (버섯처럼은 아니게)
            }
            profile.Add(new Vector2(radius, t * 0.94f));
        }
        profile.Add(new Vector2(0.3f, 0.99f));
        profile.Add(new Vector2(0f, 1f));
        float lean = 0.06f + (float)random.NextDouble() * 0.08f;
        float leanAngle = (float)random.NextDouble() * Mathf.PI * 2f;
        int[] lumps = { random.Next(1000), random.Next(1000) };
        return Revolve("SaltPillar_" + seed, profile, 14, (ring, angle) =>
        {
            // 각도마다 조금씩 다른 굵기 (완전한 원기둥이 아니게) + 위로 갈수록 한쪽으로 살짝 기운다
            float bump = 1f + 0.12f * Mathf.Sin(angle * 3f + lumps[0]) + 0.06f * Mathf.Sin(angle * 5f + ring + lumps[1]);
            float height = ring / (float)(body + 2);
            return new Vector2(bump * (1f + lean * height * Mathf.Cos(angle - leanAngle)), 0f);
        });
    }

    /// <summary>
    /// 소금 첨탑 (2026-12-13 새 모양): 발치가 넓게 퍼지고 위로 갈수록 좁아지며, 바람에 깎인 세로 홈과 불규칙한 단면, 기울기, 살짝 부러진 꼭대기.
    /// 예전 소금 기둥은 가로 띠가 반복되는 원통이라 어색했다. knob = true면 목이 가늘고 머리가 굵은 모양 (침식된 소금 버섯 바위).
    /// 높이 1, 밑동 반지름 1 기준. 쓸 때: localScale = (밑동 반지름, 높이, 밑동 반지름). 닫힌 모양. 기준점 = 밑면 가운데.
    /// </summary>
    public static Mesh SaltSpire(int seed, bool knob)
    {
        System.Random random = new System.Random(seed * 151 + 5);
        float[] phase = new float[6];
        for (int i = 0; i < phase.Length; i++)
        {
            phase[i] = (float)random.NextDouble() * 6.28f;
        }
        float lean = 0.15f + (float)random.NextDouble() * 0.55f;          // 꼭대기가 밑동 반지름의 몇 배만큼 옆으로 기우는지
        float leanAngle = (float)random.NextDouble() * Mathf.PI * 2f;
        float topAngle = (float)random.NextDouble() * Mathf.PI * 2f;
        float cut = 0.03f + (float)random.NextDouble() * 0.07f;           // 꼭대기가 부러져 낮아지는 정도 (높이 대비)
        const int rings = 24;
        List<Vector2> profile = new List<Vector2> { new Vector2(0f, 0f) };
        for (int r = 0; r <= rings; r++)
        {
            float t = r / (float)rings;
            float radius = 0.24f + 0.76f * Mathf.Pow(1f - t, 0.9f) + 0.8f * Mathf.Exp(-t * 8f); // 발치 퍼짐 + 위로 좁아짐
            if (knob)
            {
                radius = 0.30f + 0.45f * (1f - t) + 0.8f * Mathf.Exp(-t * 8f) + 0.38f * Mathf.Exp(-Mathf.Pow((t - 0.8f) / 0.12f, 2f));
            }
            if (t > 0.9f)
            {
                radius *= 1f - 0.6f * Mathf.Pow((t - 0.9f) / 0.1f, 2f); // 꼭대기는 둥글게 오므린다
            }
            profile.Add(new Vector2(radius, t));
        }
        profile.Add(new Vector2(0f, 1f));
        string name = "SaltSpire_" + seed + (knob ? "_knob" : "");
        return Revolve(name, profile, 20, (ring, angle) =>
        {
            float t = Mathf.Clamp01((ring - 1) / (float)rings);
            // 세로 홈(바람 깎임) 세 겹 + 층 따라 조금씩 달라지는 단면 + 작은 요철
            float flute = 1f + 0.14f * Mathf.Sin(angle * 5f + phase[0] + t * 2.5f) + 0.09f * Mathf.Sin(angle * 9f + phase[1] - t * 3f)
                + 0.10f * Mathf.Sin(angle * 3f + phase[2] + t * 4f);
            float ledge = 1f + 0.06f * Mathf.Sin(t * 9f + phase[3] + angle * 1.5f);
            float drop = 0f;
            if (t > 0.8f)
            {
                drop = -cut * Mathf.Pow((t - 0.8f) / 0.2f, 1.5f) * (0.5f + 0.5f * Mathf.Cos(angle - topAngle)); // 한쪽이 부러진 꼭대기
            }
            return new Vector2(flute * ledge, drop);
        }, ring =>
        {
            float t = Mathf.Clamp01((ring - 1) / (float)rings);
            float push = lean * Mathf.Pow(t, 1.6f);
            return new Vector2(Mathf.Cos(leanAngle) * push, Mathf.Sin(leanAngle) * push);
        });
    }

    /// <summary>
    /// 제비꼬리 깃발 천 (양면). 기준점 = 장대에 닿는 윗모서리 가운데(위로 폭의 절반까지), +X로 length만큼 늘어진다.
    /// 끝으로 갈수록 폭이 좁아지고 끝은 제비꼬리처럼 파이며, 바람에 물결치고 조금 처진다. 천은 뚫림(충돌체 없음).
    /// 앞면과 뒷면 점을 따로 둔다 (같은 점을 쓰면 법선이 0이 되어 이상하게 빛난다 — CLAUDE.md 11번).
    /// </summary>
    public static Mesh Pennant(string name, float length, float width, int seed)
    {
        if (cache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }
        const int columns = 18;
        const int rows = 4;
        float wavePhase = seed * 1.7f % 6.28f;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        for (int side = 0; side < 2; side++)
        {
            int start = vertices.Count;
            for (int x = 0; x <= columns; x++)
            {
                float u = x / (float)columns;
                for (int y = 0; y <= rows; y++)
                {
                    float v = y / (float)rows - 0.5f;                       // -0.5(아래) ~ 0.5(위)
                    float half = width * (1f - 0.55f * u);                  // 끝으로 갈수록 좁아진다
                    float notch = 0f;
                    if (u > 0.82f)
                    {
                        notch = (u - 0.82f) / 0.18f * 0.28f * length * (1f - Mathf.Abs(v) * 2f); // 제비꼬리 홈: 가운데가 안으로 파인다
                    }
                    float px = u * length - notch;
                    float py = v * half - u * 0.1f;                         // 끝으로 갈수록 조금 처진다
                    float pz = Mathf.Sin(u * 6f + wavePhase) * 0.09f * u;  // 바람 물결 (장대 쪽은 고정)
                    vertices.Add(new Vector3(px, py, pz));
                    uvs.Add(new Vector2(u, v + 0.5f));
                }
            }
            for (int x = 0; x < columns; x++)
            {
                for (int y = 0; y < rows; y++)
                {
                    int a = start + x * (rows + 1) + y, b = a + rows + 1;
                    if (side == 0)
                    {
                        triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
                        triangles.Add(b); triangles.Add(b + 1); triangles.Add(a + 1);
                    }
                    else
                    {
                        triangles.Add(a); triangles.Add(a + 1); triangles.Add(b);
                        triangles.Add(b); triangles.Add(a + 1); triangles.Add(b + 1);
                    }
                }
            }
        }
        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        mesh = RegionMeshKit.SaveMesh(mesh);
        cache[name] = mesh;
        return mesh;
    }

    /// <summary>
    /// 갈대 한 포기: 가늘고 뾰족한 잎 9장이 바깥으로 살짝 기울어 퍼진다. 잎 하나는 밑이 막힌 4면 뿔이라 어느 쪽에서 봐도 구멍이 없다.
    /// 왜 한 메시인가: 포기 수십 개를 같은 메시로 찍어 메시 수와 드로우콜을 아낀다. 기준점은 밑동 가운데.
    /// </summary>
    public static Mesh ReedTuft(int seed)
    {
        string name = "ReedTuft_" + seed;
        if (cache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }
        System.Random random = new System.Random(seed);
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        for (int blade = 0; blade < 9; blade++)
        {
            float angle = (blade / 9f + (float)random.NextDouble() * 0.08f) * Mathf.PI * 2f;
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            float baseRadius = 0.04f + (float)random.NextDouble() * 0.05f;
            float height = 0.9f + (float)random.NextDouble() * 0.7f;
            float lean = 0.18f + (float)random.NextDouble() * 0.25f; // 바깥으로 기우는 정도
            Vector3 root = outward * baseRadius;
            Vector3 side = Vector3.Cross(Vector3.up, outward) * 0.022f;
            Vector3 thick = outward * 0.016f;
            Vector3 tip = root + outward * (height * lean) + Vector3.up * height;
            int start = vertices.Count;
            vertices.Add(root - side - thick - Vector3.up * 0.04f); // 땅에 조금 묻힌다
            vertices.Add(root + side - thick - Vector3.up * 0.04f);
            vertices.Add(root + side + thick - Vector3.up * 0.04f);
            vertices.Add(root - side + thick - Vector3.up * 0.04f);
            vertices.Add(tip);
            for (int v = 0; v < 5; v++)
            {
                uvs.Add(new Vector2(v % 2, v == 4 ? 1f : 0f));
            }
            Vector3 inside = root + Vector3.up * (height * 0.3f);
            for (int k = 0; k < 4; k++)
            {
                AddOutwardTriangle(vertices, triangles, start + k, start + (k + 1) % 4, start + 4, inside);
            }
            AddOutwardTriangle(vertices, triangles, start, start + 1, start + 2, inside);
            AddOutwardTriangle(vertices, triangles, start, start + 2, start + 3, inside);
        }
        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        cache[name] = mesh;
        return mesh;
    }

    // 삼각형의 앞면이 inside(속 점) 반대쪽을 보도록 감는 방향을 맞춘다.
    private static void AddOutwardTriangle(List<Vector3> vertices, List<int> triangles, int a, int b, int c, Vector3 inside)
    {
        Vector3 normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
        Vector3 center = (vertices[a] + vertices[b] + vertices[c]) / 3f;
        if (Vector3.Dot(normal, center - inside) < 0f)
        {
            triangles.Add(a); triangles.Add(c); triangles.Add(b);
        }
        else
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
        }
    }

    /// <summary>
    /// 굽은 뼈 한 줄 (갈비뼈, 척추): 점들을 따라 가는 관. 양 끝은 막혀 있다 (닫힌 모양). 기준점 = 첫 점이 아니라 (0,0,0) 로컬 좌표 그대로.
    /// points는 메시 로컬 좌표다. radius는 굵기 (끝으로 갈수록 20% 가늘어진다).
    /// </summary>
    public static Mesh Tube(string name, Vector3[] points, float radius, int sides)
    {
        if (cache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        int count = points.Length;
        float along = 0f;
        for (int i = 0; i < count; i++)
        {
            Vector3 forward = (points[Mathf.Min(i + 1, count - 1)] - points[Mathf.Max(i - 1, 0)]).normalized;
            Vector3 side = Vector3.Cross(forward, Vector3.up);
            if (side.sqrMagnitude < 0.001f)
            {
                side = Vector3.Cross(forward, Vector3.right);
            }
            side.Normalize();
            Vector3 up = Vector3.Cross(side, forward).normalized;
            float r = radius * Mathf.Lerp(1f, 0.8f, i / (float)(count - 1));
            if (i > 0)
            {
                along += Vector3.Distance(points[i], points[i - 1]);
            }
            for (int k = 0; k <= sides; k++)
            {
                float angle = (k % sides) / (float)sides * Mathf.PI * 2f;
                vertices.Add(points[i] + (side * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * r);
                uvs.Add(new Vector2(k / (float)sides, along * 2f));
            }
        }
        int row = sides + 1;
        for (int i = 0; i < count - 1; i++)
        {
            for (int k = 0; k < sides; k++)
            {
                int a = i * row + k, b = a + 1, c = a + row, d = c + 1;
                // 고리를 따라 도는 방향이 (옆 → 위)라서 바깥이 앞면이 되려면 이 순서여야 한다
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
        }
        // 양 끝 뚜껑 (부채꼴): 속이 비어 보이지 않게
        int startCenter = vertices.Count;
        vertices.Add(points[0]);
        uvs.Add(Vector2.zero);
        int endCenter = vertices.Count;
        vertices.Add(points[count - 1]);
        uvs.Add(Vector2.zero);
        for (int k = 0; k < sides; k++)
        {
            triangles.Add(startCenter); triangles.Add(k); triangles.Add(k + 1);
            int last = (count - 1) * row;
            triangles.Add(endCenter); triangles.Add(last + k + 1); triangles.Add(last + k);
        }
        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        mesh = RegionMeshKit.SaveMesh(mesh);
        cache[name] = mesh;
        return mesh;
    }

    // ------------------------------------------------------------------ 포자 버섯 늪

    /// <summary>
    /// 버섯 대(줄기): 높이 1, 밑동 반지름 1 기준. 땅에 닿는 밑동이 넓게 퍼지고(뿌리처럼), 위로 가늘다가 갓 밑에서 조금 부푼다.
    /// 세로 섬유 주름(각도마다 굵기 조금씩)과 한쪽으로 휜 기울기. 닫힌 모양. 기준점 = 밑면 가운데.
    /// 쓸 때: localScale = (굵기, 높이, 굵기). 갓은 MushroomCap을 따로 얹는다 (재질이 달라서).
    /// </summary>
    public static Mesh MushroomStalk(int seed)
    {
        System.Random random = new System.Random(seed * 197 + 3);
        List<Vector2> profile = new List<Vector2>
        {
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.78f, 0.05f), new Vector2(0.6f, 0.14f), new Vector2(0.52f, 0.3f),
            new Vector2(0.49f, 0.5f), new Vector2(0.5f, 0.7f), new Vector2(0.54f, 0.86f), new Vector2(0.6f, 0.96f), new Vector2(0.42f, 1f),
            new Vector2(0f, 1f),
        };
        float lean = 0.08f + (float)random.NextDouble() * 0.1f;
        float leanAngle = (float)random.NextDouble() * Mathf.PI * 2f;
        int phase = random.Next(1000);
        return Revolve("MushroomStalk_" + seed, profile, 16, (ring, angle) =>
        {
            // 세로 섬유: 16각 둘레에 잔주름 + 위로 갈수록 한쪽으로 휜다 (곧은 기둥처럼 보이지 않게)
            float fibre = 1f + 0.04f * Mathf.Sin(angle * 8f + phase) + 0.05f * Mathf.Sin(angle * 3f + phase * 0.5f);
            float height = ring / 10f;
            return new Vector2(fibre * (1f + lean * height * Mathf.Cos(angle - leanAngle)), 0f);
        });
    }

    /// <summary>
    /// 버섯 갓: 반지름 1, 두께 약 0.4 기준. 아랫면은 대가 붙는 가운데가 조금 들린 오목한 주름살 면, 가장자리는 둥글게 말리고,
    /// 윗면은 낮은 돔. 갓 가장자리는 물결처럼 오르내린다. 닫힌 모양. 기준점 = 아랫면 가운데 (대 꼭대기에 얹는다).
    /// flatness: 0.6 = 넓적한 접시, 1 = 둥근 돔, 1.7 = 종 모양(윗면이 높게 솟음).
    /// </summary>
    public static Mesh MushroomCap(int seed, float flatness)
    {
        System.Random random = new System.Random(seed * 211 + 11);
        float top = 0.42f * flatness;
        List<Vector2> profile = new List<Vector2>
        {
            new Vector2(0f, 0.06f), new Vector2(0.22f, 0.03f), new Vector2(0.55f, 0f), new Vector2(0.86f, 0.02f), new Vector2(0.98f, 0.07f),
            new Vector2(1f, 0.13f), new Vector2(0.94f, top * 0.55f + 0.06f), new Vector2(0.76f, top * 0.8f + 0.04f),
            new Vector2(0.45f, top * 0.96f + 0.02f), new Vector2(0f, top + 0.02f),
        };
        int phase = random.Next(1000);
        float wave = 0.02f + (float)random.NextDouble() * 0.03f;
        return Revolve("MushroomCap_" + seed + "_" + Mathf.RoundToInt(flatness * 100f), profile, 24, (ring, angle) =>
        {
            // 가장자리 물결(링 3~6) + 아랫면 주름살(링 1~3, 아주 얕게)
            float edge = ring >= 3 && ring <= 6 ? 1f : 0f;
            float gills = ring >= 1 && ring <= 3 ? 0.006f * Mathf.Sin(angle * 48f) : 0f;
            float lift = edge * wave * Mathf.Sin(angle * 5f + phase) + gills;
            float radius = 1f + 0.03f * Mathf.Sin(angle * 3f + phase * 0.7f) * edge;
            return new Vector2(radius, lift);
        });
    }

    /// <summary>
    /// 죽은 나무 기둥(고사목): 높이 1, 밑동 반지름 1 기준. 밑동이 퍼지고 위로 가늘어지다 꼭대기가 들쭉날쭉 부러져 있다.
    /// 닫힌 모양 (부러진 끝은 마지막 고리가 한 점으로 모인다). 기준점 = 밑면 가운데.
    /// </summary>
    public static Mesh Snag(int seed)
    {
        System.Random random = new System.Random(seed * 157 + 5);
        List<Vector2> profile = new List<Vector2>
        {
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.72f, 0.04f), new Vector2(0.6f, 0.12f), new Vector2(0.5f, 0.35f),
            new Vector2(0.4f, 0.6f), new Vector2(0.33f, 0.85f), new Vector2(0.3f, 0.95f), new Vector2(0f, 0.9f),
        };
        int phase = random.Next(1000);
        return Revolve("Snag_" + seed, profile, 10, (ring, angle) =>
        {
            float bark = 1f + 0.07f * Mathf.Sin(angle * 5f + phase + ring);
            // 부러진 꼭대기: 마지막 바깥 고리가 각도마다 들쭉날쭉 (쪼개진 나무 결)
            float jag = ring == 7 ? 0.07f * Mathf.Sin(angle * 4f + phase) + 0.04f * Mathf.Sin(angle * 9f) : 0f;
            return new Vector2(bark, jag);
        });
    }

    /// <summary>
    /// 갈대·부들 한 덤불 (메시 하나, 칸 0 = 줄기·잎, 칸 1 = 부들 이삭). 지름 약 1m, 키 1.2~1.9m.
    /// 줄기는 가는 닫힌 기둥 여러 개를 바깥으로 조금씩 기울여 묶었다. 그림자·충돌체 없이 쓴다 (지나갈 수 있는 풀).
    /// 이름에 Grass를 넣어 쓴다 (MeshHoleCheck가 풀로 본다).
    /// </summary>
    public static Mesh ReedClump(int seed)
    {
        string name = "ReedClump_" + seed;
        if (cache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }
        System.Random random = new System.Random(seed * 101 + 9);
        List<CombineInstance> stalks = new List<CombineInstance>();
        List<CombineInstance> heads = new List<CombineInstance>();
        int count = 11 + random.Next(5);
        for (int i = 0; i < count; i++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float spread = (float)random.NextDouble() * 0.4f;
            Vector3 foot = new Vector3(Mathf.Cos(angle) * spread, -0.1f, Mathf.Sin(angle) * spread);
            float height = 1.2f + (float)random.NextDouble() * 0.7f;
            // 바깥쪽으로 5~15도 기운다 (가운데서 퍼지는 덤불 모양)
            Quaternion tilt = Quaternion.AngleAxis(5f + (float)random.NextDouble() * 10f, new Vector3(Mathf.Sin(angle), 0f, -Mathf.Cos(angle)));
            stalks.Add(new CombineInstance
            {
                mesh = RegionMeshKit.Cylinder(0.012f, 0.004f, height, 4),
                transform = Matrix4x4.TRS(foot, tilt, Vector3.one),
            });
            if (i % 3 == 0)
            {
                // 부들 이삭: 줄기 끝 조금 아래에 갈색 원통 (길이 0.18m)
                Vector3 headAt = foot + tilt * new Vector3(0f, height * 0.82f, 0f);
                heads.Add(new CombineInstance
                {
                    mesh = RegionMeshKit.Cylinder(0.03f, 0.028f, 0.18f, 6),
                    transform = Matrix4x4.TRS(headAt, tilt, Vector3.one),
                });
            }
        }
        Mesh stalkMesh = new Mesh();
        stalkMesh.CombineMeshes(stalks.ToArray(), true, true);
        Mesh headMesh = new Mesh();
        headMesh.CombineMeshes(heads.ToArray(), true, true);
        Mesh mesh = new Mesh { name = name };
        mesh.CombineMeshes(new[]
        {
            new CombineInstance { mesh = stalkMesh, transform = Matrix4x4.identity },
            new CombineInstance { mesh = headMesh, transform = Matrix4x4.identity },
        }, false, true); // false = 칸(서브메시)을 합치지 않는다 → 칸 0 줄기, 칸 1 이삭
        mesh.RecalculateBounds();
        mesh = RegionMeshKit.SaveMesh(mesh);
        cache[name] = mesh;
        return mesh;
    }

    // ------------------------------------------------------------------ 배 몸통

    /// <summary>
    /// 배 몸통 하나 (닫힌 모양). 길이 length(앞뒤, z), 폭 beam(x), 깊이 depth(용골에서 뱃전까지).
    /// 뱃전(위 가장자리)에서 안쪽으로 두께 0.12m 벽이 내려가 fillDepth 깊이에서 안쪽 바닥(칸 1)으로 막힌다.
    /// 칸 0 = 나무(바깥·벽), 칸 1 = 안을 채운 것 (갑판 널빤지, 진흙, 소금). 열린 배 안이 비어 보이지 않게 (CLAUDE.md 11번).
    /// 기준점 = 용골 가운데 바닥. 앞(+z)으로 갈수록 뱃전이 조금 높아진다.
    /// </summary>
    public static Mesh Hull(string name, float length, float beam, float depth, float fillDepth)
    {
        if (cache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }
        const int slices = 16;     // 앞뒤로 자른 단면 수
        const int sidePoints = 6;  // 단면 한쪽의 바깥 점 수 (뱃전 → 용골)
        const float wall = 0.12f;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> wood = new List<int>();
        List<int> fill = new List<int>();

        // 단면 하나 = 닫힌 고리: 왼쪽 뱃전 바깥 → 용골 → 오른쪽 뱃전 바깥 → 오른쪽 안쪽 벽 → 안쪽 바닥 → 왼쪽 안쪽 벽
        int ringSize = 0;
        for (int s = 0; s <= slices; s++)
        {
            float t = s / (float)slices;              // 0 = 고물(뒤), 1 = 이물(앞)
            float z = (t - 0.5f) * length;
            // 폭: 가운데가 가장 넓고 양 끝으로 좁아진다 (앞뒤가 뾰족한 배). 끝 단면이 거의 한 줄이라
            // 부채꼴로 막아도 오목한 단면이 겹쳐 보이는 일이 없다.
            float widthShape = Mathf.Sin(t * Mathf.PI);
            float halfWidth = Mathf.Max(0.02f, beam * 0.5f * Mathf.Pow(Mathf.Clamp01(widthShape), 0.7f));
            float sheer = depth + 0.25f * depth * t * t;  // 이물이 들린다
            List<Vector3> ring = new List<Vector3>();
            for (int i = 0; i < sidePoints; i++)          // 왼쪽 바깥: 뱃전 → 용골
            {
                float a = i / (float)(sidePoints - 1);
                float x = -halfWidth * Mathf.Cos(a * Mathf.PI * 0.5f);
                float y = sheer * (1f - Mathf.Sin(a * Mathf.PI * 0.5f));
                ring.Add(new Vector3(x, y, z));
            }
            for (int i = sidePoints - 2; i >= 0; i--)     // 오른쪽 바깥: 용골 → 뱃전
            {
                Vector3 left = ring[i];
                ring.Add(new Vector3(-left.x, left.y, z));
            }
            float innerHalf = Mathf.Max(0.01f, halfWidth - wall);
            float fillY = Mathf.Min(sheer - 0.05f, sheer - fillDepth);
            ring.Add(new Vector3(innerHalf, sheer, z));   // 오른쪽 안쪽 뱃전
            ring.Add(new Vector3(innerHalf * 0.9f, fillY, z));
            ring.Add(new Vector3(-innerHalf * 0.9f, fillY, z));
            ring.Add(new Vector3(-innerHalf, sheer, z));  // 왼쪽 안쪽 뱃전
            ringSize = ring.Count;
            for (int i = 0; i < ring.Count; i++)
            {
                vertices.Add(ring[i]);
                uvs.Add(new Vector2(i * 0.35f, z * 0.5f));
            }
        }
        int fillEdge = sidePoints * 2 - 1 + 1;            // 안쪽 바닥 구간의 시작 점 번호 (오른쪽 안쪽 바닥 아래 점)
        for (int s = 0; s < slices; s++)
        {
            for (int i = 0; i < ringSize; i++)
            {
                int next = (i + 1) % ringSize;
                int a = s * ringSize + i, b = s * ringSize + next, c = a + ringSize, d = b + ringSize;
                List<int> target = i == fillEdge ? fill : wood;
                target.Add(a); target.Add(b); target.Add(c);
                target.Add(b); target.Add(d); target.Add(c);
            }
        }
        // 감는 방향: 단면 고리는 뒤(-z)에서 봤을 때 반시계 방향이라, (a, b, c)·(b, d, c)로 이으면 바깥 면은 바깥을,
        // 안쪽 벽·안쪽 바닥은 배 안쪽(위)을 본다 (법선 = Cross(b - a, c - a)).
        // 양 끝 막기 (끝 단면은 아주 좁아서 부채꼴로 막아도 티가 나지 않는다)
        int lastRing = slices * ringSize;
        int backCenter = vertices.Count;
        vertices.Add(Average(vertices, 0, ringSize));
        uvs.Add(Vector2.zero);
        int frontCenter = vertices.Count;
        vertices.Add(Average(vertices, lastRing, ringSize));
        uvs.Add(Vector2.zero);
        for (int i = 0; i < ringSize; i++)
        {
            int next = (i + 1) % ringSize;
            wood.Add(backCenter); wood.Add(next); wood.Add(i);
            wood.Add(frontCenter); wood.Add(lastRing + i); wood.Add(lastRing + next);
        }

        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(wood, 0);
        mesh.SetTriangles(fill, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        mesh = RegionMeshKit.SaveMesh(mesh);
        cache[name] = mesh;
        return mesh;
    }

    private static Vector3 Average(List<Vector3> points, int start, int count)
    {
        Vector3 sum = Vector3.zero;
        for (int i = 0; i < count; i++)
        {
            sum += points[start + i];
        }
        return sum / count;
    }

    // ------------------------------------------------------------------ 지붕

    /// <summary>
    /// 삼각 기둥(박공지붕 속 채움): 폭 width(x), 높이 height(y), 길이 length(z). 기준점 = 밑면 가운데. 닫힌 모양.
    /// 오두막 지붕 아래 삼각형 벽(박공)과 지붕판 받침에 쓴다.
    /// </summary>
    public static Mesh GablePrism(float width, float height, float length)
    {
        string name = "Gable_" + Mathf.RoundToInt(width * 100f) + "_" + Mathf.RoundToInt(height * 100f) + "_" + Mathf.RoundToInt(length * 100f);
        if (cache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }
        float hw = width * 0.5f, hl = length * 0.5f;
        Vector3 l0 = new Vector3(-hw, 0f, -hl), r0 = new Vector3(hw, 0f, -hl), t0 = new Vector3(0f, height, -hl);
        Vector3 l1 = new Vector3(-hw, 0f, hl), r1 = new Vector3(hw, 0f, hl), t1 = new Vector3(0f, height, hl);
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        // 면마다 점을 따로 둬서 모서리가 각지게 (법선이 면마다 다르다)
        AddFace(vertices, uvs, triangles, new[] { l0, t0, r0 });            // 앞 삼각형
        AddFace(vertices, uvs, triangles, new[] { r1, t1, l1 });            // 뒤 삼각형
        AddFace(vertices, uvs, triangles, new[] { l0, l1, t1, t0 });        // 왼쪽 비탈
        AddFace(vertices, uvs, triangles, new[] { r0, t0, t1, r1 });        // 오른쪽 비탈
        AddFace(vertices, uvs, triangles, new[] { l0, r0, r1, l1 });        // 밑면
        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        mesh = RegionMeshKit.SaveMesh(mesh);
        cache[name] = mesh;
        return mesh;
    }

    // 볼록한 면 하나 (점은 바깥에서 봤을 때 시계 방향). UV는 면 방향에 맞춰 미터 단위로 비춘다 (늘어난 줄무늬 없게).
    private static void AddFace(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles, Vector3[] corners)
    {
        int start = vertices.Count;
        Vector3 normal = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]).normalized;
        Vector3 uAxis = Mathf.Abs(normal.y) > 0.7f ? Vector3.right : Vector3.Cross(Vector3.up, normal).normalized;
        Vector3 vAxis = Vector3.Cross(normal, uAxis);
        for (int i = 0; i < corners.Length; i++)
        {
            vertices.Add(corners[i]);
            uvs.Add(new Vector2(Vector3.Dot(corners[i], uAxis), Vector3.Dot(corners[i], vAxis)) * 0.5f);
        }
        for (int i = 1; i < corners.Length - 1; i++)
        {
            triangles.Add(start);
            triangles.Add(start + i);
            triangles.Add(start + i + 1);
        }
    }
}
