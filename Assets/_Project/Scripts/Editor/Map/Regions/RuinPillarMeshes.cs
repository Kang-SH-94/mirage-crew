// =============================================================================
// RuinPillarMeshes.cs  (에디터 전용)
// 역할: 무너진 유적의 "깎은 돌" 모양 세 가지를 코드로 만든다. 네모 상자·밋밋한 원통이 너무 각져 보인다는
//       테스트 지적(2026-12-13)에 따라, 모서리가 깨지고 표면이 닳은 돌로 바꾼다.
//         1) FlutedColumn : 세로 홈이 파이고 위로 갈수록 가늘어지는 기둥 몸통 (가운데가 아주 조금 배부름)
//         2) Capital      : 기둥 머리 = 아래가 좁은 둥근 방석 (위의 네모 판은 ChippedBlock으로 따로)
//         3) ChippedBlock : 표면이 닳고 한쪽 위 모서리가 떨어져 나간 돌덩이 (들보, 무너진 들보 조각, 판)
// 붙이는 곳: 어디에도 붙이지 않는다. WideRuinsRegionBuilder(관문)가 RegionMeshKit.Place로 놓는다.
//
// 만드는 방법(성능과 안전): 맵을 만들 때 한 번만 만들어 파일로 저장한다 (게임 중에는 계산하지 않는다).
//   모든 모양은 닫힌 메시(바닥·윗면 포함)라 어느 각도에서 봐도 구멍이 없다 (CLAUDE.md 11번).
//   닳은 표면은 "점 위치만으로 정해지는" 노이즈로 흔들어서, 같은 자리의 점은 항상 같이 움직인다 → 면 사이에 틈이 안 생긴다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class RuinPillarMeshes
{
    private const float UvPerMeter = 0.25f;   // RegionMeshKit과 같은 질감 크기 (4m에 한 번 반복)
    private const int FluteCount = 12;        // 세로 홈 수
    private const int SegmentsPerFlute = 3;   // 홈 하나를 몇 칸으로 나눌지 (많을수록 홈이 둥글다)
    private const int Rings = 18;             // 기둥 높이를 나눈 띠 수

    // ------------------------------------------------------------------ 기둥 몸통

    /// <summary>
    /// 세로 홈 기둥. 바닥 가운데가 기준점, 위쪽이 +Y. 밑·윗면이 닫혀 있다.
    /// 아래 반지름 bottomRadius → 위 반지름 topRadius로 가늘어진다. wear = 표면이 닳은 정도(m, 0.03 안팎).
    /// </summary>
    public static Mesh FlutedColumn(string name, float bottomRadius, float topRadius, float height, float wear, int seed)
    {
        return FlutedColumn(name, bottomRadius, topRadius, height, wear, seed, 0f, 0f);
    }

    /// <summary>
    /// 위가 부러진 기둥. breakDrop(m) = 부러진 윗면에서 가장 낮은 쪽이 내려앉는 깊이, breakAngle(라디안) = 가장 낮은 쪽 방향.
    /// 윗면이 한쪽으로 비스듬히 깨져 있고 위쪽 띠 일부가 들쭉날쭉하게 뜯겨 나간다 (0이면 평평한 윗면).
    /// </summary>
    public static Mesh FlutedColumn(string name, float bottomRadius, float topRadius, float height, float wear, int seed, float breakDrop, float breakAngle)
    {
        int segments = FluteCount * SegmentsPerFlute;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        float perimeter = Mathf.PI * (bottomRadius + topRadius);
        for (int i = 0; i <= Rings; i++)
        {
            float t = i / (float)Rings;
            // 배흘림: 가운데가 아주 조금 굵다 (실제 돌기둥의 모양이라 곧은 원뿔보다 자연스럽다)
            float radius = Mathf.Lerp(bottomRadius, topRadius, t) + 0.04f * Mathf.Sin(t * Mathf.PI);
            for (int s = 0; s <= segments; s++)
            {
                float angle = s / (float)segments * Mathf.PI * 2f;
                // 홈: 반지름을 둘레 방향으로 7%까지 파낸다
                float flute = 1f - 0.07f * (0.5f + 0.5f * Mathf.Cos(angle * FluteCount));
                Vector3 p = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (radius * flute) + Vector3.up * (t * height);
                p += Vector3.Scale(RadialWear(p, seed), new Vector3(1f, 0.3f, 1f)) * wear; // 위아래보다 둘레 쪽으로 더 닳게
                if (breakDrop > 0f && t > 0.7f)
                {
                    // 부러진 윗부분: 한쪽이 더 깊이 내려앉은 비스듬한 면 + 들쭉날쭉한 뜯김
                    float rise = Mathf.SmoothStep(0f, 1f, (t - 0.7f) / 0.3f);
                    float side = 0.5f + 0.5f * Mathf.Cos(angle - breakAngle);
                    p.y -= breakDrop * rise * side + 0.18f * rise * Noise3(p * 3.1f, seed + 40);
                }
                vertices.Add(p);
                uvs.Add(new Vector2(s / (float)segments * perimeter, t * height) * UvPerMeter);
            }
        }
        int row = segments + 1;
        for (int i = 0; i < Rings; i++)
        {
            for (int s = 0; s < segments; s++)
            {
                int a = i * row + s, b = a + 1, c = a + row, d = c + 1;
                AddTriangle(vertices, triangles, a, c, d, null);
                AddTriangle(vertices, triangles, a, d, b, null);
            }
        }
        AddDiscCap(vertices, uvs, triangles, 0, row, segments, Vector3.down);
        AddDiscCap(vertices, uvs, triangles, Rings * row, row, segments, Vector3.up);
        return Finish(name, vertices, uvs, triangles);
    }

    // ------------------------------------------------------------------ 기둥 머리 방석

    /// <summary>
    /// 기둥 머리의 둥근 방석: 아래 반지름 bottomRadius에서 위 반지름 topRadius로 퍼지는 원뿔대 (밑·윗면 닫힘).
    /// 기준점은 바닥 가운데. 몸통 위에 얹고, 그 위에 네모 판(ChippedBlock)을 얹는다.
    /// </summary>
    public static Mesh Capital(string name, float bottomRadius, float topRadius, float height, float wear, int seed)
    {
        const int sides = 28;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        const int rings = 4;
        for (int i = 0; i <= rings; i++)
        {
            float t = i / (float)rings;
            // 옆면이 살짝 둥글게 부푼다 (방석 모양)
            float radius = Mathf.Lerp(bottomRadius, topRadius, Mathf.Sqrt(t)) ;
            for (int s = 0; s <= sides; s++)
            {
                float angle = s / (float)sides * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(angle) * radius, t * height, Mathf.Sin(angle) * radius);
                p += RadialWear(p, seed) * wear;
                vertices.Add(p);
                uvs.Add(new Vector2(s / (float)sides * 2f * Mathf.PI * radius, t * height) * UvPerMeter);
            }
        }
        int row = sides + 1;
        for (int i = 0; i < rings; i++)
        {
            for (int s = 0; s < sides; s++)
            {
                int a = i * row + s, b = a + 1, c = a + row, d = c + 1;
                AddTriangle(vertices, triangles, a, c, d, null);
                AddTriangle(vertices, triangles, a, d, b, null);
            }
        }
        AddDiscCap(vertices, uvs, triangles, 0, row, sides, Vector3.down);
        AddDiscCap(vertices, uvs, triangles, rings * row, row, sides, Vector3.up);
        return Finish(name, vertices, uvs, triangles);
    }

    // ------------------------------------------------------------------ 깨진 돌덩이

    /// <summary>
    /// 표면이 닳은 상자 모양 돌. 가운데가 기준점, size = (가로 x, 높이 y, 깊이 z).
    /// chipLength가 0보다 크면 +Z 쪽 끝의 윗모서리가 chipLength(길이 방향) × chipDrop(높이) 만큼 비스듬히 떨어져 나간다.
    /// </summary>
    public static Mesh ChippedBlock(string name, Vector3 size, float wear, float chipLength, float chipDrop, int seed)
    {
        const int grid = 8; // 한 면을 8×8로 나눈다 (닳은 표면과 깨진 모서리를 표현할 점 수)
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        Vector3 h = size * 0.5f;
        // 면 6개: 바깥 방향, 면 위의 두 축
        Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        Vector3[] axisU = { Vector3.forward, Vector3.back, Vector3.right, Vector3.right, Vector3.right, Vector3.left };
        Vector3[] axisV = { Vector3.up, Vector3.up, Vector3.forward, Vector3.back, Vector3.up, Vector3.up };
        for (int f = 0; f < 6; f++)
        {
            Vector3 n = normals[f];
            float extentU = Mathf.Abs(Vector3.Dot(axisU[f], h));
            float extentV = Mathf.Abs(Vector3.Dot(axisV[f], h));
            int start = vertices.Count;
            for (int iv = 0; iv <= grid; iv++)
            {
                for (int iu = 0; iu <= grid; iu++)
                {
                    float u = Mathf.Lerp(-1f, 1f, iu / (float)grid) * extentU;
                    float v = Mathf.Lerp(-1f, 1f, iv / (float)grid) * extentV;
                    Vector3 p = Vector3.Scale(n, h) + axisU[f] * u + axisV[f] * v;
                    p = Chip(p, h, wear, chipLength, chipDrop, seed);
                    vertices.Add(p);
                    uvs.Add(new Vector2(u, v) * UvPerMeter);
                }
            }
            for (int iv = 0; iv < grid; iv++)
            {
                for (int iu = 0; iu < grid; iu++)
                {
                    int a = start + iv * (grid + 1) + iu, b = a + 1, c = a + grid + 1, d = c + 1;
                    AddTriangle(vertices, triangles, a, c, d, n);
                    AddTriangle(vertices, triangles, a, d, b, n);
                }
            }
        }
        return Finish(name, vertices, uvs, triangles);
    }

    // 점 위치만으로 정해지는 깨짐·닳음 (같은 자리 점은 면이 달라도 같이 움직인다 → 틈 없음)
    private static Vector3 Chip(Vector3 p, Vector3 half, float wear, float chipLength, float chipDrop, int seed)
    {
        if (chipLength > 0f && chipDrop > 0f)
        {
            float into = p.z - (half.z - chipLength);   // +Z 끝에서 얼마나 안쪽까지 깨졌나
            if (into > 0f)
            {
                float k = into / chipLength;            // 0(깨짐 시작) → 1(맨 끝)
                float depth = chipDrop * k;
                // 윗쪽 점만 내린다 (아래 점은 그대로여서 밑면이 평평하게 남는다)
                float topness = Mathf.Clamp01((p.y - (half.y - chipDrop * 1.2f)) / (chipDrop * 1.2f));
                p.y -= depth * topness * (0.85f + 0.3f * Noise3(p * 2.1f, seed + 5));
            }
        }
        Vector3 d = new Vector3(Noise3(p * 1.7f, seed) - 0.5f, Noise3(p * 1.7f, seed + 11) - 0.5f, Noise3(p * 1.7f, seed + 23) - 0.5f);
        return p + d * (wear * 2f);
    }

    // ------------------------------------------------------------------ 작은 도움 함수

    private static Vector3 RadialWear(Vector3 p, int seed)
    {
        float n = Noise3(p * 1.6f, seed) - 0.5f;
        return new Vector3(p.x, 0f, p.z).normalized * (n * 2f) + new Vector3(0f, Noise3(p * 2.3f, seed + 9) - 0.5f, 0f);
    }

    // 3차원 노이즈 흉내: 2차원 퍼린 노이즈 셋의 평균 (0~1). 같은 점이면 항상 같은 값.
    private static float Noise3(Vector3 p, int seed)
    {
        float o = seed * 7.31f;
        return (Mathf.PerlinNoise(p.x + o, p.y + 3.7f) + Mathf.PerlinNoise(p.y + o, p.z + 9.1f) + Mathf.PerlinNoise(p.z + o, p.x + 1.3f)) / 3f;
    }

    // 삼각형 하나. outward가 있으면 그 방향을 보게, 없으면 물체 가운데에서 바깥을 보게 감는 방향을 맞춘다.
    private static void AddTriangle(List<Vector3> v, List<int> t, int a, int b, int c, Vector3? outward)
    {
        Vector3 normal = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
        Vector3 reference = outward ?? (new Vector3(v[a].x, 0f, v[a].z)); // 기둥은 축(Y)에서 바깥으로
        if (Vector3.Dot(normal, reference) > 0f)
        {
            // 유니티는 (b-a)×(c-a) 방향이 앞면이다. 이미 바깥을 보면 순서를 그대로 둔다
            t.Add(a); t.Add(b); t.Add(c);
        }
        else
        {
            t.Add(a); t.Add(c); t.Add(b);
        }
    }

    // 원기둥 밑·윗면 뚜껑: 띠 하나(firstIndex부터 row개 점)를 가운데 점과 이어 닫는다
    private static void AddDiscCap(List<Vector3> v, List<Vector2> uv, List<int> t, int firstIndex, int row, int segments, Vector3 outward)
    {
        Vector3 center = Vector3.zero;
        for (int s = 0; s < segments; s++)
        {
            center += v[firstIndex + s];
        }
        center /= segments;
        int centerIndex = v.Count;
        v.Add(center);
        uv.Add(new Vector2(center.x, center.z) * UvPerMeter);
        // 뚜껑 가장자리 점은 옆면 점과 따로 복사해 UV를 위에서 본 좌표로 둔다
        int ringStart = v.Count;
        for (int s = 0; s <= segments; s++)
        {
            Vector3 p = v[firstIndex + s];
            v.Add(p);
            uv.Add(new Vector2(p.x, p.z) * UvPerMeter);
        }
        for (int s = 0; s < segments; s++)
        {
            AddTriangle(v, t, centerIndex, ringStart + s, ringStart + s + 1, outward);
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
        return RegionMeshKit.SaveMesh(mesh); // 파일로 저장 (맵을 만드는 도구가 한 번만 만든다)
    }
}
