// =============================================================================
// PropMeshKit.cs  (에디터 전용)
// 역할: 사람이 만든 소품(오크통, 나무 상자, 무너진 석조 덩어리)의 메시를 코드로 만든다.
//       단순 원기둥·정육면체 대신, 멀리서도 "통"·"상자"로 읽히는 형태 디테일을 넣는다.
//   - Barrel: 가운데가 볼록한 통 몸통 + 나무판(통널) 사이 얕은 홈 + 위 테두리와 안으로 들어간 뚜껑 + 닫힌 바닥.
//   - BarrelHoops: 통 몸통 곡선을 따라 감기는 쇠테 (위·아래 끝 가까이).
//   - Crate: 속 상자 + 바깥 널빤지(틈 있음) + 모서리 각목 + 윗면 널빤지.
//   - MasonryRubble: 무너진 벽돌·돌덩이 여러 개가 엉겨 쌓인 덩어리 (각진 조각들, 바닥은 묻힌다).
// 붙이는 곳: 어디에도 붙이지 않는다. RegionMeshKit의 Barrel/Crate, DungeonRegionBuilder가 부른다.
//
// 모든 메시는 닫힌 모양이다 (어느 쪽에서 봐도 속이 비어 보이지 않게, CLAUDE.md 1번).
// UV는 실제 미터 기준 (사진 질감이 늘어나지 않게). 같은 크기는 한 번만 만들어 저장하고 다시 쓴다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class PropMeshKit
{
    private const string MeshFolder = "Assets/_Project/Art/Meshes/Generated/Regions";
    private const float UvPerMeter = 1f; // 소품 나무결은 1m에 한 번 (작은 물건이라 무늬를 촘촘하게)

    /// <summary>오크통 높이 (모든 통이 같은 높이, 굵기만 다르다)</summary>
    public const float BarrelHeight = 0.92f;

    private static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

    public static void ResetCache()
    {
        cache.Clear();
    }

    // ------------------------------------------------------------------ 오크통

    // 통 몸통 반지름: 위·아래 끝은 가운데보다 14% 가늘다 (볼록한 배)
    public static float BarrelRadiusAt(float bellyRadius, float y)
    {
        float t = Mathf.Clamp01(y / BarrelHeight);
        return bellyRadius * (0.86f + 0.14f * Mathf.Sin(t * Mathf.PI));
    }

    /// <summary>통 몸통. 기준점은 바닥 가운데. bellyRadius = 가장 굵은 곳 반지름.</summary>
    public static Mesh Barrel(float bellyRadius)
    {
        string name = "Barrel_" + Mathf.RoundToInt(bellyRadius * 100f);
        if (cache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }
        const int staves = 14;        // 통널 수
        const int columns = staves * 3; // 통널마다 점 3줄: 왼쪽 홈, 가운데, 오른쪽 홈
        const int rings = 12;
        const float rimDepth = 0.035f; // 뚜껑이 테두리보다 들어간 깊이
        const float rimWidth = 0.025f; // 통널 두께 (테두리 폭)
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> t = new List<int>();

        // 1) 옆면: 통널 경계는 1.2% 안으로 들어가 홈이 된다
        for (int r = 0; r <= rings; r++)
        {
            float y = r / (float)rings * BarrelHeight;
            float radius = BarrelRadiusAt(bellyRadius, y);
            for (int c = 0; c <= columns; c++)
            {
                float a = c / (float)columns * Mathf.PI * 2f;
                bool groove = c % 3 == 0;
                float rr = radius * (groove ? 0.985f : 1f);
                v.Add(new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr));
                uv.Add(new Vector2(c / (float)columns * bellyRadius * Mathf.PI * 2f * UvPerMeter, y * UvPerMeter));
            }
        }
        for (int r = 0; r < rings; r++)
        {
            for (int c = 0; c < columns; c++)
            {
                int a = r * (columns + 1) + c, b = a + 1, cc = a + columns + 1, d = cc + 1;
                // 감는 순서: 앞면(바깥)이 통 바깥을 봐야 한다. 각도가 커지는 쪽이 x→z(위에서 보면 반시계)라서 (a, cc, b)가 바깥이다.
                t.Add(a); t.Add(cc); t.Add(b);
                t.Add(b); t.Add(cc); t.Add(d);
            }
        }

        // 2) 위 테두리 → 안쪽 벽 → 들어간 뚜껑 (점을 따로 둬서 모서리가 각지게)
        float top = BarrelHeight;
        float topRadius = BarrelRadiusAt(bellyRadius, top);
        float inner = topRadius - rimWidth;
        float[] radii = { topRadius, inner, inner };
        float[] heights = { top, top, top - rimDepth };
        for (int band = 0; band < 2; band++)
        {
            int start = v.Count;
            for (int c = 0; c <= columns; c++)
            {
                float a = c / (float)columns * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(dir * radii[band] + Vector3.up * heights[band]);
                v.Add(dir * radii[band + 1] + Vector3.up * heights[band + 1]);
                uv.Add(new Vector2(c / (float)columns * 2f, 0f));
                uv.Add(new Vector2(c / (float)columns * 2f, 0.03f));
            }
            for (int c = 0; c < columns; c++)
            {
                int o0 = start + c * 2, i0 = o0 + 1, o1 = o0 + 2, i1 = o0 + 3;
                // 테두리 윗면은 위를, 안쪽 벽은 통 가운데를 본다
                t.Add(o0); t.Add(i0); t.Add(o1);
                t.Add(o1); t.Add(i0); t.Add(i1);
            }
        }
        AddDisc(v, uv, t, inner, top - rimDepth, true, columns);
        // 3) 바닥: 닫는다 (눕힌 통을 봐도 속이 비지 않게)
        AddDisc(v, uv, t, BarrelRadiusAt(bellyRadius, 0f), 0f, false, columns);
        return Finish(name, v, uv, t);
    }

    /// <summary>통 몸통에 감기는 쇠테들. 기준점은 통과 같다 (통과 같은 자리·방향에 놓는다).</summary>
    public static Mesh BarrelHoops(float bellyRadius)
    {
        string name = "BarrelHoops_" + Mathf.RoundToInt(bellyRadius * 100f);
        if (cache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }
        // 테 세 줄: 아래 끝 가까이, 위 끝 가까이, 그 바로 안쪽 (위쪽에 두 줄이 있는 흔한 통 모양)
        float[] hoopY = { 0.07f, BarrelHeight - 0.24f, BarrelHeight - 0.08f };
        const float width = 0.045f;
        const float thickness = 0.01f;
        const int sides = 32;
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> t = new List<int>();
        for (int h = 0; h < hoopY.Length; h++)
        {
            // 띠 단면: 아래 안쪽 → 아래 바깥 → 위 바깥 → 위 안쪽 (안쪽은 통 속에 묻힌다)
            float y0 = hoopY[h] - width * 0.5f, y1 = hoopY[h] + width * 0.5f;
            float r0 = BarrelRadiusAt(bellyRadius, y0), r1 = BarrelRadiusAt(bellyRadius, y1);
            Vector2[] section =
            {
                new Vector2(r0 - 0.004f, y0), new Vector2(r0 + thickness, y0),
                new Vector2(r1 + thickness, y1), new Vector2(r1 - 0.004f, y1),
            };
            for (int e = 0; e < 3; e++) // 면 세 개: 아랫면, 바깥면, 윗면
            {
                int start = v.Count;
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    v.Add(dir * section[e].x + Vector3.up * section[e].y);
                    v.Add(dir * section[e + 1].x + Vector3.up * section[e + 1].y);
                    uv.Add(new Vector2(s / (float)sides * 3f, 0f));
                    uv.Add(new Vector2(s / (float)sides * 3f, 0.05f));
                }
                for (int s = 0; s < sides; s++)
                {
                    int p0 = start + s * 2, q0 = p0 + 1, p1 = p0 + 2, q1 = p0 + 3;
                    t.Add(p0); t.Add(q0); t.Add(p1);
                    t.Add(p1); t.Add(q0); t.Add(q1);
                }
            }
        }
        return Finish(name, v, uv, t);
    }

    // 원판 (뚜껑·바닥). up = true면 위를 본다.
    private static void AddDisc(List<Vector3> v, List<Vector2> uv, List<int> t, float radius, float y, bool up, int sides)
    {
        int center = v.Count;
        v.Add(new Vector3(0f, y, 0f));
        uv.Add(Vector2.zero);
        for (int s = 0; s <= sides; s++)
        {
            float a = s / (float)sides * Mathf.PI * 2f;
            Vector3 p = new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
            v.Add(p);
            // 뚜껑 널빤지 결이 한 방향으로 지나가게 x, z를 그대로 UV로
            uv.Add(new Vector2(p.x, p.z) * UvPerMeter);
        }
        for (int s = 0; s < sides; s++)
        {
            int a = center + 1 + s, b = a + 1;
            // 위에서 보면 각도가 커지는 쪽이 반시계라서, 윗면은 (center, b, a)가 위를 본다
            if (up)
            {
                t.Add(center); t.Add(b); t.Add(a);
            }
            else
            {
                t.Add(center); t.Add(a); t.Add(b);
            }
        }
    }

    // ------------------------------------------------------------------ 나무 상자

    /// <summary>
    /// 나무 상자. size = 한 변 길이. 기준점은 바닥 가운데.
    /// 속 상자(조금 작게) 바깥에 가로 널빤지 3장씩(사이 틈 1.2cm), 네 모서리 세로 각목, 윗면 널빤지 + 가로대 2개.
    /// 틈으로는 어두운 속 상자가 보여 널빤지가 따로 보인다.
    /// </summary>
    public static Mesh Crate(float size)
    {
        string name = "Crate_" + Mathf.RoundToInt(size * 100f);
        if (cache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> t = new List<int>();
        float h = size * 0.5f;
        const float plank = 0.022f; // 널빤지 두께
        const float gap = 0.012f;
        float core = h - plank;
        AddBox(v, uv, t, new Vector3(0f, h, 0f), new Vector3(core * 2f, size - 0.01f, core * 2f), Quaternion.identity);

        // 옆면 네 개: 가로 널빤지 3장
        float plankHeight = (size - gap * 2f) / 3f;
        for (int side = 0; side < 4; side++)
        {
            Quaternion rotation = Quaternion.Euler(0f, side * 90f, 0f);
            for (int k = 0; k < 3; k++)
            {
                float y = plankHeight * 0.5f + k * (plankHeight + gap);
                Vector3 center = rotation * new Vector3(0f, 0f, h - plank * 0.5f) + Vector3.up * y;
                AddBox(v, uv, t, center, rotation * new Vector3(size - 0.1f, plankHeight, plank), Quaternion.identity, true);
            }
            // 모서리 각목 (네 모서리, 널빤지보다 1cm 튀어나온다)
            Vector3 corner = rotation * new Vector3(h - 0.03f, 0f, h - 0.03f) + Vector3.up * h;
            AddBox(v, uv, t, corner, new Vector3(0.07f, size, 0.07f), Quaternion.identity);
        }
        // 윗면: 널빤지 4장 + 가로대 2개
        float topPlank = (size - 0.06f - gap * 3f) / 4f;
        for (int k = 0; k < 4; k++)
        {
            float x = -h + 0.03f + topPlank * 0.5f + k * (topPlank + gap);
            AddBox(v, uv, t, new Vector3(x, size - plank * 0.5f + 0.004f, 0f), new Vector3(topPlank, plank, size - 0.04f), Quaternion.identity);
        }
        for (int k = -1; k <= 1; k += 2)
        {
            AddBox(v, uv, t, new Vector3(0f, size + 0.012f, k * (h - 0.12f)), new Vector3(size - 0.08f, 0.025f, 0.08f), Quaternion.identity);
        }
        return Finish(name, v, uv, t);
    }

    // ------------------------------------------------------------------ 무너진 석조

    /// <summary>
    /// 무너진 석조 덩어리: 깨진 마름돌 6~9개가 엉겨 쌓인 모양. 기준점은 바닥 가운데, 지름 약 1.4m, 높이 약 0.8m.
    /// 조각마다 크기·기울기가 다르고, 아래 조각은 바닥 속으로 반쯤 묻힌다 (떠 보이지 않게).
    /// 사진 질감(돌 바닥)을 실제 미터로 붙여서 "다듬은 돌이 깨진 것"으로 읽힌다.
    /// </summary>
    public static Mesh MasonryRubble(int seed)
    {
        string name = "MasonryRubble_" + seed;
        if (cache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }
        System.Random random = new System.Random(seed * 977 + 13);
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> t = new List<int>();
        int count = 6 + random.Next(4);
        for (int i = 0; i < count; i++)
        {
            // 먼저 놓은 조각일수록 아래·가운데에 큰 것 (쌓인 더미 모양)
            float layer = i / (float)count;
            float spread = 0.65f * (1f - layer * 0.6f);
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = (float)random.NextDouble() * spread;
            Vector3 size = new Vector3(
                0.35f + (float)random.NextDouble() * 0.3f,
                0.18f + (float)random.NextDouble() * 0.16f,
                0.25f + (float)random.NextDouble() * 0.2f) * (1.15f - layer * 0.5f);
            float y = layer * 0.55f + size.y * 0.15f - 0.06f;
            Vector3 center = new Vector3(Mathf.Cos(angle) * distance, y, Mathf.Sin(angle) * distance);
            Quaternion tilt = Quaternion.Euler(
                ((float)random.NextDouble() - 0.5f) * 40f,
                (float)random.NextDouble() * 180f,
                ((float)random.NextDouble() - 0.5f) * 40f);
            AddBox(v, uv, t, center, size, tilt);
        }
        return Finish(name, v, uv, t);
    }

    // ------------------------------------------------------------------ 공통

    // 상자 하나를 목록에 더한다 (면마다 점을 따로 둬서 모서리가 각지다). sizeIsRotated = 크기가 이미 회전된 축 기준이면 true.
    private static void AddBox(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 center, Vector3 size, Quaternion rotation, bool sizeIsRotated = false)
    {
        if (sizeIsRotated)
        {
            size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        }
        Vector3 h = size * 0.5f;
        // 면 6개의 방향·점 순서는 RegionMeshKit.Box와 같은 표(BoxFaceLayout)에서 가져온다.
        // 예전엔 여기에 따로 적어서 윗면·아랫면이 거꾸로였다 (나무 상자 위가 뚫려 보임). 표를 한 곳에만 둬야 테스트가 지킨다.
        foreach (BoxFaceLayout.Face face in BoxFaceLayout.Faces)
        {
            Vector3 normal = new Vector3(face.normalX, face.normalY, face.normalZ);
            Vector3 axisU = new Vector3(face.uX, face.uY, face.uZ);
            Vector3 axisV = new Vector3(face.vX, face.vY, face.vZ);
            float eu = Mathf.Abs(Vector3.Dot(axisU, h));
            float ev = Mathf.Abs(Vector3.Dot(axisV, h));
            Vector3 faceCenter = Vector3.Scale(normal, h);
            int start = v.Count;
            for (int i = 0; i < 4; i++)
            {
                float su = (i == 0 || i == 3) ? -1f : 1f;
                float sv = (i < 2) ? -1f : 1f;
                Vector3 local = faceCenter + axisU * (su * eu) + axisV * (sv * ev);
                v.Add(center + rotation * local);
                uv.Add(new Vector2(su * eu, sv * ev) * UvPerMeter);
            }
            t.Add(start); t.Add(start + 2); t.Add(start + 1);
            t.Add(start); t.Add(start + 3); t.Add(start + 2);
        }
    }

    private static Mesh Finish(string name, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
    {
        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        mesh = EditorAssetUtility.SaveOrLoadMesh(MeshFolder, mesh);
        cache[name] = mesh;
        return mesh;
    }
}
