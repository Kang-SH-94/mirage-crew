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
    /// </summary>
    public static Mesh Revolve(string name, List<Vector2> profile, int sides, System.Func<int, float, Vector2> shape)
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
                vertices.Add(new Vector3(Mathf.Cos(angle) * radius, profile[r].y + extra.y, Mathf.Sin(angle) * radius));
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
