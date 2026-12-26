// =============================================================================
// OrganicMeshKit.cs  (에디터 전용)
// 역할: 자연물처럼 울퉁불퉁한 메시를 코드로 만든다. 단순 도형(매끈한 원뿔·원기둥)은 사진 질감의 바위 벽 옆에서
//       장난감처럼 튀어 보여서, 자연물은 여기서 만든다.
//   - Dripstone: 종유석(천장에서 아래로)·석순(바닥에서 위로). 뿌리가 넓게 퍼져 천장·바닥에 녹아 붙고,
//                석회가 흘러내려 생긴 마디(굵어졌다 가늘어짐)와 살짝 휜 몸, 둥근 끝.
//   - PineLayer: 소나무 잎 층 하나. 가장자리가 들쭉날쭉하고 가지 끝이 처진다 (매끈한 원뿔 대신).
//   - FlatBlob: 바닥에 붙는 얼룩(젖은 자국, 물건 밑 때·그늘).
//   - Chimney: 천장 구멍 위로 이어지는 바위 굴뚝 (구멍이 종이처럼 얇아 보이지 않게).
// 붙이는 곳: 어디에도 붙이지 않는다. CaveRegionBuilder, RuinsRegionBuilder가 부른다.
//
// UV: 둘레·길이를 실제 미터로 재서 질감이 늘어나지 않게 한다 (사진 질감이 벽과 같은 크기로 보인다).
// 성능: 같은 모양 번호(seed)는 한 번만 만들어 파일로 저장하고 다시 쓴다. 종유석은 모양 8가지를 돌려 쓰고 크기만 바꾼다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class OrganicMeshKit
{
    private const string MeshFolder = "Assets/_Project/Art/Meshes/Generated/Regions";
    private const float UvPerMeter = 0.5f; // 2m에 한 번 반복 (벽 질감과 비슷한 크기)

    private static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

    /// <summary>만들기를 시작할 때 부른다 (RegionMeshKit.ResetCache와 같이).</summary>
    public static void ResetCache()
    {
        cache.Clear();
    }

    /// <summary>
    /// 종유석·석순 하나. 길이 1m, 뿌리 반지름 1(배율로 키운다)을 기준으로 만든다.
    /// 기준점은 뿌리(천장 또는 바닥 면). hanging = true면 아래(-y)로, false면 위(+y)로 자란다.
    /// 쓸 때: localScale = (굵기, 길이, 굵기). 굵기는 보통 0.1~0.35, 길이 0.4~2.4.
    /// </summary>
    public static Mesh Dripstone(int seed, bool hanging)
    {
        string name = (hanging ? "Drip_Hang_" : "Drip_Stand_") + seed;
        if (cache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }

        System.Random random = new System.Random(seed * 7919 + (hanging ? 1 : 2));
        const int sides = 12;
        const int rings = 22;
        float direction = hanging ? -1f : 1f;

        // 마디 2~3개: 석회가 흘러내리며 굵어진 띠. 위치(0~1)와 굵기.
        int nodeCount = 2 + random.Next(2);
        float[] nodeAt = new float[nodeCount];
        float[] nodeSize = new float[nodeCount];
        for (int n = 0; n < nodeCount; n++)
        {
            nodeAt[n] = 0.2f + (float)random.NextDouble() * 0.6f;
            nodeSize[n] = 0.10f + (float)random.NextDouble() * 0.16f;
        }
        // 살짝 휜 몸: 끝으로 갈수록 한쪽으로 조금 밀린다 (뿌리 반지름 기준 최대 0.5)
        float bendAngle = (float)random.NextDouble() * Mathf.PI * 2f;
        float bendAmount = 0.15f + (float)random.NextDouble() * 0.35f;
        Vector3 bendDir = new Vector3(Mathf.Cos(bendAngle), 0f, Mathf.Sin(bendAngle));
        float noiseOffset = (float)random.NextDouble() * 100f;

        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();

        for (int r = 0; r <= rings; r++)
        {
            float t = r / (float)rings; // 0 = 뿌리, 1 = 끝
            float radius = ProfileRadius(t, nodeAt, nodeSize);
            Vector3 center = bendDir * (bendAmount * t * t) + Vector3.up * (direction * t);
            for (int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                // 울퉁불퉁함: 세로로 흘러내린 골(각도 방향 잡음) + 작은 혹. 마지막 점(s = sides)은 첫 점과 같은 자리.
                float angleKey = (s % sides) / (float)sides * 6f;
                float flutes = Mathf.PerlinNoise(angleKey + noiseOffset, t * 2.5f) - 0.5f;
                float bumps = Mathf.PerlinNoise(angleKey * 2f + noiseOffset, t * 9f + 3f) - 0.5f;
                float wobble = 1f + flutes * 0.35f + bumps * 0.18f;
                vertices.Add(center + dir * (radius * wobble));
                // 실제 둘레·길이로 UV (뿌리 반지름 1 기준이라, 배율이 들어가도 비슷한 크기로 보이게 조금 크게 잡는다)
                uvs.Add(new Vector2(s / (float)sides * Mathf.PI * 2f * 0.35f * UvPerMeter * 4f, t * UvPerMeter * 2f));
            }
        }
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < sides; s++)
            {
                int a = r * (sides + 1) + s, b = a + 1, c = a + sides + 1, d = c + 1;
                // 감는 순서 (2026-12-13 종유석이 속이 비어 보인 원인): 둘레 방향이 x→z(위에서 보면 반시계)이므로
                // "다음 고리가 위"(석순)는 (a, c, b), "다음 고리가 아래"(종유석)는 (a, b, c)가 바깥을 본다.
                // 예전엔 둘 다 반대로 적혀 있어서 안쪽 면만 그려졌다.
                if (hanging)
                {
                    triangles.Add(a); triangles.Add(b); triangles.Add(c);
                    triangles.Add(b); triangles.Add(d); triangles.Add(c);
                }
                else
                {
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(b); triangles.Add(c); triangles.Add(d);
                }
            }
        }
        // 끝을 둥글게 닫는 점 하나
        int tip = vertices.Count;
        Vector3 tipPos = bendDir * bendAmount + Vector3.up * (direction * 1.03f);
        vertices.Add(tipPos);
        uvs.Add(new Vector2(0f, UvPerMeter * 2f));
        int last = rings * (sides + 1);
        for (int s = 0; s < sides; s++)
        {
            if (hanging)
            {
                triangles.Add(last + s); triangles.Add(last + s + 1); triangles.Add(tip);
            }
            else
            {
                triangles.Add(last + s); triangles.Add(tip); triangles.Add(last + s + 1);
            }
        }
        return Finish(name, vertices, uvs, triangles);
    }

    // 종유석 굵기 모양 (뿌리 반지름 1 기준).
    //   - 뿌리(t < 0.12): 천장·바닥으로 넓게 퍼져 녹아 붙는다 (최대 1.9배)
    //   - 몸: 끝으로 갈수록 가늘어진다 (위가 굵고 끝은 손가락 굵기)
    //   - 마디: 석회 띠가 굵어진 곳
    private static float ProfileRadius(float t, float[] nodeAt, float[] nodeSize)
    {
        float body = Mathf.Lerp(1f, 0.06f, Mathf.Pow(t, 0.75f));
        float flare = t < 0.12f ? 1f + 0.9f * Mathf.Pow(1f - t / 0.12f, 2f) : 1f;
        float nodes = 0f;
        for (int n = 0; n < nodeAt.Length; n++)
        {
            float d = (t - nodeAt[n]) / 0.07f;
            nodes += nodeSize[n] * Mathf.Exp(-d * d);
        }
        return body * flare * (1f + nodes);
    }

    /// <summary>
    /// 소나무 잎 층 하나. 반지름 1, 높이 1 기준 (배율로 키운다). 기준점은 층 밑면 가운데.
    /// 가장자리는 가지 끝 9~11개가 들쭉날쭉 튀어나오고 끝이 아래로 처진다.
    /// </summary>
    public static Mesh PineLayer(int seed)
    {
        string name = "PineLayer_" + seed;
        if (cache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }
        System.Random random = new System.Random(seed * 104729 + 5);
        int tips = 9 + random.Next(3);
        int sides = tips * 2; // 가지 끝과 그 사이 골을 번갈아
        float twist = (float)random.NextDouble() * Mathf.PI;

        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();

        // 꼭대기 점
        vertices.Add(new Vector3(0f, 1f, 0f));
        uvs.Add(new Vector2(0.5f, 1f));
        // 가운데 줄 (층 높이의 45%, 반지름 55%) → 바깥 줄(가지 끝·골). 두 줄이라 옆에서 보면 위가 볼록하다.
        for (int ringIndex = 0; ringIndex < 2; ringIndex++)
        {
            for (int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f + twist;
                bool isTip = s % 2 == 0;
                float jitter = (float)random.NextDouble();
                float radius, height;
                if (ringIndex == 0)
                {
                    radius = 0.55f + jitter * 0.06f;
                    height = 0.45f + jitter * 0.05f;
                }
                else
                {
                    radius = isTip ? 1f + jitter * 0.18f : 0.72f + jitter * 0.08f;
                    height = isTip ? -0.08f - jitter * 0.1f : 0.08f; // 가지 끝은 처진다
                }
                if (s == sides)
                {
                    // 마지막 점은 첫 점과 같은 자리 (틈이 생기지 않게)
                    int first = 1 + ringIndex * (sides + 1);
                    vertices.Add(vertices[first]);
                }
                else
                {
                    vertices.Add(new Vector3(Mathf.Cos(a) * radius, height, Mathf.Sin(a) * radius));
                }
                uvs.Add(new Vector2(s / (float)sides * 3f, ringIndex == 0 ? 0.55f : 0f));
            }
        }
        int ring0 = 1, ring1 = 1 + sides + 1;
        for (int s = 0; s < sides; s++)
        {
            triangles.Add(0); triangles.Add(ring0 + s + 1); triangles.Add(ring0 + s);
            int a = ring0 + s, b = ring0 + s + 1, c = ring1 + s, d = ring1 + s + 1;
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(b); triangles.Add(d); triangles.Add(c);
        }
        // 밑면: 가지 아래 그늘진 면 (밑에서 올려다볼 때 속이 비어 보이지 않게)
        int bottom = vertices.Count;
        vertices.Add(new Vector3(0f, 0.15f, 0f));
        uvs.Add(new Vector2(0.5f, 0.5f));
        for (int s = 0; s < sides; s++)
        {
            triangles.Add(bottom); triangles.Add(ring1 + s); triangles.Add(ring1 + s + 1);
        }
        return Finish(name, vertices, uvs, triangles);
    }

    /// <summary>
    /// 땅에 붙이는 얼룩(젖은 자국, 물건 밑 그늘·때). 반지름 1, 가장자리가 들쭉날쭉한 납작한 원판.
    /// 기준점은 가운데, 윗면이 +y를 본다. 쓸 때 localScale = (반지름, 1, 반지름)으로 키운다.
    /// 가장자리는 가운데보다 2mm 낮게 해서 바닥 속으로 스며들게 한다 (판 모서리가 떠 보이지 않게).
    /// </summary>
    public static Mesh FlatBlob(int seed)
    {
        string name = "Blob_" + seed;
        if (cache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }
        const int sides = 16;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        vertices.Add(Vector3.zero);
        uvs.Add(new Vector2(0.5f, 0.5f));
        for (int s = 0; s <= sides; s++)
        {
            int k = s % sides; // 마지막 점은 첫 점과 같은 모양 (이음매 없이)
            float a = k / (float)sides * Mathf.PI * 2f;
            float r = 0.75f + 0.25f * Mathf.PerlinNoise(seed * 3.1f + k * 0.9f, 0.5f);
            if (s == 0 || s == sides)
            {
                r = 0.75f + 0.25f * Mathf.PerlinNoise(seed * 3.1f, 0.5f);
            }
            vertices.Add(new Vector3(Mathf.Cos(a) * r, -0.002f, Mathf.Sin(a) * r));
            uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * r * 0.5f, 0.5f + Mathf.Sin(a) * r * 0.5f));
        }
        for (int s = 0; s < sides; s++)
        {
            // 각도가 커지는 쪽이 x→z라서 위에서 보면 반시계다. (0, s+2, s+1)이 위를 본다 (예전엔 반대로 적어 위에서 안 보였다)
            triangles.Add(0); triangles.Add(s + 2); triangles.Add(s + 1);
        }
        return Finish(name, vertices, uvs, triangles);
    }

    /// <summary>
    /// 천장 구멍 위로 이어지는 굴뚝 바위 관. 아래 반지름 bottomRadius에서 위로 height만큼, 위로 갈수록 조금 넓어진다
    /// (빛이 들어오는 깔때기). 벽은 울퉁불퉁하고, 안쪽 면과 바깥쪽 면을 모두 만들어 어느 쪽에서 봐도 속이 비어 보이지 않는다.
    /// 기준점은 아래 고리의 가운데.
    /// </summary>
    public static Mesh Chimney(int seed, float bottomRadius, float height)
    {
        string name = "Chimney_" + seed + "_" + Mathf.RoundToInt(bottomRadius * 100f) + "_" + Mathf.RoundToInt(height * 100f);
        if (cache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }
        const int sides = 18;
        const int rings = 8;
        const float wall = 0.5f; // 바위 두께
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        float offset = seed * 13.7f;
        // 안쪽 면(0)과 바깥 면(1)을 따로 만든다 (점을 같이 쓰면 법선이 0이 되어 번쩍인다)
        for (int layer = 0; layer < 2; layer++)
        {
            int start = vertices.Count;
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                for (int s = 0; s <= sides; s++)
                {
                    int k = s % sides;
                    float a = k / (float)sides * Mathf.PI * 2f;
                    float bump = (Mathf.PerlinNoise(offset + k * 0.7f, r * 0.6f) - 0.5f) * 0.45f;
                    float radius = bottomRadius * (1f + 0.35f * t * t) + bump + (layer == 1 ? wall : 0f);
                    vertices.Add(new Vector3(Mathf.Cos(a) * radius, t * height, Mathf.Sin(a) * radius));
                    uvs.Add(new Vector2(s / (float)sides * bottomRadius * Mathf.PI * 2f * UvPerMeter, t * height * UvPerMeter));
                }
            }
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = start + r * (sides + 1) + s, b = a + 1, c = a + sides + 1, d = c + 1;
                    if (layer == 0)
                    {
                        // 안쪽 면: 관 가운데를 본다 (둘레가 x→z, 다음 고리가 위일 때 (a, b, c)가 안쪽)
                        triangles.Add(a); triangles.Add(b); triangles.Add(c);
                        triangles.Add(b); triangles.Add(d); triangles.Add(c);
                    }
                    else
                    {
                        // 바깥 면: 바깥을 본다
                        triangles.Add(a); triangles.Add(c); triangles.Add(b);
                        triangles.Add(b); triangles.Add(c); triangles.Add(d);
                    }
                }
            }
        }
        // 위 테두리: 안쪽 고리와 바깥 고리를 잇는 띠 (관 두께가 보이게 닫는다)
        int innerTop = rings * (sides + 1);
        int outerTop = (rings + 1) * (sides + 1) + rings * (sides + 1);
        for (int s = 0; s < sides; s++)
        {
            int a = innerTop + s, b = innerTop + s + 1, c = outerTop + s, d = outerTop + s + 1;
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(b); triangles.Add(d); triangles.Add(c);
        }
        return Finish(name, vertices, uvs, triangles);
    }

    private static Mesh Finish(string name, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
    {
        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals(); // 부드러운 면 (울퉁불퉁함이 빛으로 보인다)
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        mesh = EditorAssetUtility.SaveOrLoadMesh(MeshFolder, mesh);
        cache[name] = mesh;
        return mesh;
    }
}
