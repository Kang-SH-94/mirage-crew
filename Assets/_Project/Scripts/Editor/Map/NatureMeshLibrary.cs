// =============================================================================
// NatureMeshLibrary.cs  (에디터 전용)
// 역할: 맵 꾸미기에 쓰는 자연물 메시를 코드로 만들어 .asset으로 저장한다.
//       울퉁불퉁한 구(돌, 나뭇잎 덩어리, 보석), 위가 가는 원기둥(나무 줄기), 풀 한 포기.
// 붙이는 곳: 어디에도 붙이지 않는다. 맵 만들기 도구가 불러 쓴다.
//
// 왜 면이 각진(Flat) 모양인가:
//   점을 면마다 따로 두면 면 하나가 한 가지 밝기로 칠해져 "깎아 만든 장난감" 느낌이 난다.
//   폴리곤 수가 적어도 예쁘게 보여서 성능과 그림체 둘 다에 좋다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class NatureMeshLibrary
{
    private const string MeshFolder = "Assets/_Project/Art/Meshes/Generated";

    // ------------------------------------------------------------------ 울퉁불퉁한 구

    /// <summary>
    /// 정이십면체를 잘게 나눈 구(반지름 1)를 만들고, 점마다 바깥/안쪽으로 조금씩 밀어 울퉁불퉁하게 한다.
    /// subdivisions: 0이면 면 20개(보석), 1이면 80개(돌, 나뭇잎), 2면 320개.
    /// bumpiness: 0이면 매끈한 구, 0.2면 꽤 울퉁불퉁.
    /// seed: 같은 숫자면 항상 같은 모양이 나온다 (다시 만들어도 맵이 그대로).
    /// </summary>
    public static Mesh GetLumpySphere(string name, int subdivisions, float bumpiness, int seed)
    {
        List<Vector3> points = new List<Vector3>();
        List<int> faces = new List<int>();
        BuildIcosahedron(points, faces);
        for (int i = 0; i < subdivisions; i++)
        {
            faces = Subdivide(points, faces);
        }

        // 점을 밀어낼 때 같은 점은 한 번만 민다. 그래야 면 사이에 틈이 생기지 않는다.
        System.Random random = new System.Random(seed);
        for (int i = 0; i < points.Count; i++)
        {
            float push = 1f + ((float)random.NextDouble() * 2f - 1f) * bumpiness;
            points[i] = points[i].normalized * push;
        }

        return BuildFlatShadedMesh(name, points, faces);
    }

    // ------------------------------------------------------------------ 자연스러운 바위 (종류별)

    /// <summary>
    /// 바위 모양 4종류. 돌마다 비율이 달라야 "같은 돌이 반복된다"는 느낌이 사라진다.
    /// </summary>
    public enum RockKind { Slab, Block, Round, Spire }

    /// <summary>
    /// 종류별 높이(반지름 1 기준 절반 높이). 바위를 땅에 묻을 때 "높이의 몇 %"를 계산하는 데 쓴다.
    /// </summary>
    public static float GetRockHalfHeight(RockKind kind)
    {
        switch (kind)
        {
            case RockKind.Slab: return 0.45f;
            case RockKind.Spire: return 1.5f;
            case RockKind.Round: return 0.75f;
            default: return 0.85f;
        }
    }

    /// <summary>
    /// 구를 종류별 비율로 찌그러뜨리고, 낮은 주파수 굴곡을 주고, 평면 몇 개로 잘라 각진 면을 만든 바위.
    /// 왜 이렇게: 지금의 "둥근 덩어리 3종"은 크기만 바뀌어 모두 같은 돌로 보인다. 잘린 면과 비율 차이로 돌마다 다르게 만든다.
    /// 면 320개(분할 2회)라 80면 돌보다 조금 무겁지만, 종류당 몇 개만 만들어 인스턴스로 재사용하므로 부담이 작다.
    /// seed가 같으면 항상 같은 모양이다 (맵을 다시 만들어도 그대로).
    /// </summary>
    public static Mesh GetNaturalRock(string name, RockKind kind, int seed)
    {
        List<Vector3> points = new List<Vector3>();
        List<int> faces = new List<int>();
        BuildIcosahedron(points, faces);
        for (int i = 0; i < 2; i++)
        {
            faces = Subdivide(points, faces);
        }

        System.Random random = new System.Random(seed);
        Vector3 stretch;
        int planeCount;
        switch (kind)
        {
            case RockKind.Slab: stretch = new Vector3(1.5f, 0.45f, 1.1f); planeCount = 5; break;
            case RockKind.Spire: stretch = new Vector3(0.6f, 1.5f, 0.6f); planeCount = 6; break;
            case RockKind.Round: stretch = new Vector3(1f, 0.75f, 0.9f); planeCount = 3; break;
            default: stretch = new Vector3(1f, 0.85f, 0.9f); planeCount = 8; break;
        }
        float maxExtent = Mathf.Max(stretch.x, Mathf.Max(stretch.y, stretch.z));

        // 자를 평면: 방향은 무작위, 위쪽(y)은 덜 자르게 해서 윗면이 완전히 납작해지지 않게 한다.
        Vector3[] planeNormals = new Vector3[planeCount];
        float[] planeOffsets = new float[planeCount];
        for (int i = 0; i < planeCount; i++)
        {
            planeNormals[i] = new Vector3(Gauss(random), Gauss(random) * 0.6f, Gauss(random)).normalized;
            planeOffsets[i] = (0.62f + (float)random.NextDouble() * 0.23f) * maxExtent * (kind == RockKind.Round ? 1f : 0.75f);
        }
        // 굴곡용 위상 (사인 파를 겹쳐 쓰는 값 소음. Perlin 대신 써서 계산이 단순하다)
        float p1 = (float)random.NextDouble() * 50f, p2 = (float)random.NextDouble() * 50f, p3 = (float)random.NextDouble() * 50f;
        float cutStrength = kind == RockKind.Round ? 0.35f : 0.9f;

        for (int i = 0; i < points.Count; i++)
        {
            Vector3 dir = points[i].normalized;
            float bump = Mathf.Sin(dir.x * 3.1f + p1) * Mathf.Sin(dir.y * 2.7f + p2) * 0.14f
                       + Mathf.Sin(dir.z * 4.3f + p3) * Mathf.Sin(dir.x * 5.1f + p2) * 0.05f;
            Vector3 p = dir * (1f + bump);
            p = new Vector3(p.x * stretch.x, p.y * stretch.y, p.z * stretch.z);
            for (int k = 0; k < planeCount; k++)
            {
                float over = Vector3.Dot(p, planeNormals[k]) - planeOffsets[k];
                if (over > 0f)
                {
                    p -= planeNormals[k] * (over * cutStrength); // 평면 쪽으로 눌러 각진 면을 만든다
                }
            }
            // 층리: 높이에 따라 옆으로 살짝 들락날락 (퇴적암의 가로 결)
            float layer = 1f + 0.025f * Mathf.Sin(p.y * 14f + seed);
            p.x *= layer;
            p.z *= layer;
            points[i] = p;
        }
        return BuildFlatShadedMesh(name, points, faces);
    }

    // 평균 0, 대략 1 범위의 정규분포 난수 (평면 방향용)
    private static float Gauss(System.Random random)
    {
        return (float)(random.NextDouble() + random.NextDouble() + random.NextDouble() - 1.5) * 1.6f;
    }

    // ------------------------------------------------------------------ 나무 줄기

    /// <summary>
    /// 아래가 굵고 위가 가는 원기둥. 바닥 가운데가 기준점이다 (땅에 꽂기 쉽게).
    /// </summary>
    public static Mesh GetTaperedCylinder(string name, float bottomRadius, float topRadius, float height, int sides)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<int> triangles = new List<int>();

        // 옆면: 칸마다 점 4개를 따로 두어 각진 면으로 보이게 한다.
        for (int i = 0; i < sides; i++)
        {
            float angleA = i * Mathf.PI * 2f / sides;
            float angleB = (i + 1) * Mathf.PI * 2f / sides;
            Vector3 dirA = new Vector3(Mathf.Cos(angleA), 0f, Mathf.Sin(angleA));
            Vector3 dirB = new Vector3(Mathf.Cos(angleB), 0f, Mathf.Sin(angleB));

            Vector3 bottomA = dirA * bottomRadius;
            Vector3 bottomB = dirB * bottomRadius;
            Vector3 topA = dirA * topRadius + Vector3.up * height;
            Vector3 topB = dirB * topRadius + Vector3.up * height;

            Vector3 outward = ((dirA + dirB) * 0.5f).normalized;
            AddFlatQuad(vertices, normals, triangles, bottomA, bottomB, topB, topA, outward);
        }

        // 아랫면: 예전에는 "땅에 묻혀 안 보인다"며 빼먹었지만, 같은 메시를 눕힌 통나무·막대·결정에도 써서
        // 끝이 뚫려 보였다 (테스트 지적). 삼각형 몇 개라 비용은 거의 없으니 항상 닫는다.
        int bottomCenter = vertices.Count;
        vertices.Add(Vector3.zero);
        normals.Add(Vector3.down);
        for (int i = 0; i <= sides; i++)
        {
            float angle = i * Mathf.PI * 2f / sides;
            vertices.Add(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * bottomRadius);
            normals.Add(Vector3.down);
        }
        for (int i = 0; i < sides; i++)
        {
            AddTriangleFacing(triangles, vertices, bottomCenter, bottomCenter + 1 + i, bottomCenter + 2 + i, Vector3.down);
        }

        // 윗면
        int center = vertices.Count;
        vertices.Add(Vector3.up * height);
        normals.Add(Vector3.up);
        for (int i = 0; i <= sides; i++)
        {
            float angle = i * Mathf.PI * 2f / sides;
            vertices.Add(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * topRadius + Vector3.up * height);
            normals.Add(Vector3.up);
        }
        for (int i = 0; i < sides; i++)
        {
            AddTriangleFacing(triangles, vertices, center, center + 1 + i, center + 2 + i, Vector3.up);
        }

        return SaveMesh(name, vertices, normals, triangles);
    }

    // ------------------------------------------------------------------ 결정 한 개

    /// <summary>
    /// 결정(수정·원석) 한 개를 "메시 하나"로 만든다: 육각기둥 몸통 + 그 윗면 모서리에서 이어지는 뾰족한 끝.
    /// 반지름 1, 길이 1이 기준이고 크기는 배율(localScale)로 준다. 기준점 = 뿌리(아래 끝) 가운데.
    /// 왜 하나로 만드나 (2026-12-13 테스트 지적: "원석 이음새가 이상해, 디자인적으로 연결이 떨어져 보이는 건 이상해"):
    ///   예전엔 몸통(육각기둥)과 끝(원뿔)을 따로 만들어 겹쳐 놓았고, 끝을 30° 돌려서 두 육각형의 모서리가 어긋났다.
    ///   한 메시로 만들면 몸통 윗고리와 끝 아랫고리가 같은 점이라 이음새가 틈 없이 이어진다 (CLAUDE.md 11번 "하나인 물체는 하나로 이어 붙인다").
    /// shoulder: 몸통이 끝나고 뾰족해지기 시작하는 높이 (0~1). 윗고리는 아래고리보다 살짝 좁아 자연스럽게 가늘어진다.
    /// </summary>
    public static Mesh GetCrystal(string name, int sides, float shoulder)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<int> triangles = new List<int>();
        const float shoulderRadius = 0.9f;
        Vector3 apex = new Vector3(0f, 1f, 0f);

        for (int i = 0; i < sides; i++)
        {
            float angleA = i * Mathf.PI * 2f / sides;
            float angleB = (i + 1) * Mathf.PI * 2f / sides;
            Vector3 dirA = new Vector3(Mathf.Cos(angleA), 0f, Mathf.Sin(angleA));
            Vector3 dirB = new Vector3(Mathf.Cos(angleB), 0f, Mathf.Sin(angleB));
            Vector3 outward = ((dirA + dirB) * 0.5f).normalized;
            Vector3 bottomA = dirA;
            Vector3 bottomB = dirB;
            // 어깨 고리: 몸통 윗면 모서리이자 끝 면의 아랫 모서리 (같은 좌표를 두 곳에서 쓴다)
            Vector3 shoulderA = dirA * shoulderRadius + Vector3.up * shoulder;
            Vector3 shoulderB = dirB * shoulderRadius + Vector3.up * shoulder;
            AddFlatQuad(vertices, normals, triangles, bottomA, bottomB, shoulderB, shoulderA, outward);
            AddFlatTriangle(vertices, normals, triangles, shoulderA, shoulderB, apex, outward);
        }
        // 아랫면 (눕힌 결정이 비어 보이지 않게 닫는다)
        int bottomCenter = vertices.Count;
        vertices.Add(Vector3.zero);
        normals.Add(Vector3.down);
        for (int i = 0; i <= sides; i++)
        {
            float angle = i * Mathf.PI * 2f / sides;
            vertices.Add(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)));
            normals.Add(Vector3.down);
        }
        for (int i = 0; i < sides; i++)
        {
            AddTriangleFacing(triangles, vertices, bottomCenter, bottomCenter + 1 + i, bottomCenter + 2 + i, Vector3.down);
        }
        return SaveMesh(name, vertices, normals, triangles);
    }

    // 삼각형 하나를 각진 면으로 넣는다 (점 3개를 따로 두어 면마다 법선이 다르다).
    private static void AddFlatTriangle(List<Vector3> vertices, List<Vector3> normals, List<int> triangles,
        Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
    {
        int start = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
        if (Vector3.Dot(normal, outward) < 0f)
        {
            normal = -normal;
        }
        for (int i = 0; i < 3; i++)
        {
            normals.Add(normal);
        }
        AddTriangleFacing(triangles, vertices, start, start + 1, start + 2, outward);
    }

    // ------------------------------------------------------------------ 풀 한 포기

    /// <summary>
    /// 가는 풀잎 여러 장이 바깥으로 살짝 벌어진 풀 한 포기. 바닥 가운데가 기준점이다.
    /// 풀잎은 양면으로 그려야 해서 머티리얼에서 뒷면 그리기를 켠다 (Render Face: Both).
    /// </summary>
    public static Mesh GetGrassTuft(string name, int bladeCount, float height, float bladeWidth, int seed)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<int> triangles = new List<int>();
        System.Random random = new System.Random(seed);

        for (int i = 0; i < bladeCount; i++)
        {
            // 잎마다 방향, 키, 기울기를 조금씩 다르게 해서 자연스럽게
            float angle = i * Mathf.PI * 2f / bladeCount + (float)random.NextDouble() * 0.8f;
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 side = new Vector3(-outward.z, 0f, outward.x);
            float bladeHeight = height * (0.7f + (float)random.NextDouble() * 0.5f);
            float lean = 0.15f + (float)random.NextDouble() * 0.25f;
            Vector3 root = outward * 0.04f;

            // 잎 하나 = 아래 넓고 위로 갈수록 좁아지는 점 5개 (아래 2, 가운데 2, 끝 1)
            Vector3 bottomLeft = root - side * bladeWidth * 0.5f;
            Vector3 bottomRight = root + side * bladeWidth * 0.5f;
            Vector3 middle = root + outward * lean * 0.35f * bladeHeight + Vector3.up * bladeHeight * 0.55f;
            Vector3 middleLeft = middle - side * bladeWidth * 0.35f;
            Vector3 middleRight = middle + side * bladeWidth * 0.35f;
            Vector3 tip = root + outward * lean * bladeHeight + Vector3.up * bladeHeight;

            int start = vertices.Count;
            vertices.Add(bottomLeft);
            vertices.Add(bottomRight);
            vertices.Add(middleLeft);
            vertices.Add(middleRight);
            vertices.Add(tip);

            // 풀은 빛을 받는 방향이 제각각이면 얼룩져 보인다. 모두 위쪽(살짝 바깥)을 보게 해서 부드럽게 칠한다.
            Vector3 softUp = (Vector3.up + outward * 0.3f).normalized;
            for (int n = 0; n < 5; n++)
            {
                normals.Add(softUp);
            }

            triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 1);
            triangles.Add(start + 1); triangles.Add(start + 2); triangles.Add(start + 3);
            triangles.Add(start + 2); triangles.Add(start + 4); triangles.Add(start + 3);
        }

        return SaveMesh(name, vertices, normals, triangles);
    }

    // ------------------------------------------------------------------ 눕힌 마른 풀줄기 덮개

    /// <summary>
    /// 땅에 눕힌 마른 풀줄기 수백 가닥을 "메시 하나"로 합친 덮개 (함정 숨기기용).
    /// 왜 하나로 합치나: 줄기마다 오브젝트를 만들면 함정 하나에 수백 개가 생겨 저사양에서 느려진다.
    /// 줄기 하나 = 끝이 뾰족하고 살짝 휜 얇은 띠 (양면으로 그리는 풀 머티리얼에 맞춘다).
    /// radius: 덮는 반지름(m). clearX: 이 값보다 +X 쪽은 줄기를 75% 빼서 말뚝·사슬이 살짝 비치게 한다 (단서).
    /// 줄기는 중심에 몰려 있고 가장자리로 갈수록 옅다 (CLAUDE.md 11번: 고르게 뿌리지 않는다).
    /// </summary>
    public static Mesh GetLyingStalkPatch(string name, int stalkCount, float radius, float clearX, int seed)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<int> triangles = new List<int>();
        System.Random random = new System.Random(seed);
        const int Segments = 4;

        for (int i = 0; i < stalkCount; i++)
        {
            // 중심 쪽에 더 모이게: 난수를 0.8제곱 (작은 값이 더 자주 나온다)
            float distance = radius * Mathf.Pow((float)random.NextDouble(), 0.8f);
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float x = Mathf.Cos(angle) * distance;
            float z = Mathf.Sin(angle) * distance * 0.95f;
            if (x > clearX && random.NextDouble() < 0.75)
            {
                continue; // 단서 쪽은 얇게
            }

            // 줄기 방향은 완전 무작위가 아니라 한쪽(바람 방향) 둘레로 쏠리게 한다
            float yaw = (25f + (float)(random.NextDouble() + random.NextDouble() + random.NextDouble() - 1.5) * 110f) * Mathf.Deg2Rad;
            Vector3 along = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            Vector3 side = new Vector3(-along.z, 0f, along.x);
            float length = 0.18f + (float)random.NextDouble() * 0.16f;
            float width = 0.011f;
            float baseHeight = 0.008f + (float)random.NextDouble() * 0.03f; // 겹겹이 쌓이는 높이 (최대 약 4cm)
            float rise = (float)random.NextDouble() * 0.05f;                 // 끝이 살짝 들리는 정도

            int start = vertices.Count;
            for (int k = 0; k <= Segments; k++)
            {
                float t = k / (float)Segments;
                float halfWidth = width * 0.5f * (1f - t * 0.85f); // 끝으로 갈수록 뾰족
                Vector3 center = new Vector3(x, baseHeight + rise * t * t, z) + along * (length * t);
                vertices.Add(center - side * halfWidth);
                vertices.Add(center + side * halfWidth);
                normals.Add(Vector3.up);
                normals.Add(Vector3.up);
            }
            for (int k = 0; k < Segments; k++)
            {
                int a = start + k * 2;
                // 앞면이 위를 보게 (예전엔 아래를 봐서 양면 머티리얼이 아니면 위에서 안 보였다)
                triangles.Add(a); triangles.Add(a + 1); triangles.Add(a + 2);
                triangles.Add(a + 1); triangles.Add(a + 3); triangles.Add(a + 2);
            }
        }

        return SaveMesh(name, vertices, normals, triangles);
    }

    /// <summary>
    /// 풀줄기 덮개에서 isBlocked가 true인 줄기를 뺀 새 메시. 줄기 하나는 꼭짓점 10개(GetLyingStalkPatch의 (Segments+1)*2)로 이어져 있다.
    /// 왜: 덮개를 만든 뒤에 놓인 바위가 풀줄기를 뚫고 나온다 (테스트 지적: "돌은 관통되면 안돼").
    ///     바위에 닿는 줄기만 통째로 빼면 바위 둘레에서 풀이 자연스럽게 끊긴다.
    /// isBlocked는 메시 좌표의 한 점이 바위 속인지 알려 준다. 빠진 줄기가 없으면 null (원래 메시를 그대로 쓴다).
    /// </summary>
    public static Mesh TrimStalkPatch(Mesh source, string name, System.Predicate<Vector3> isBlocked)
    {
        const int VerticesPerStalk = 10;
        Vector3[] sourceVertices = source.vertices;
        Vector3[] sourceNormals = source.normals;
        int[] sourceTriangles = source.triangles;
        int stalkCount = sourceVertices.Length / VerticesPerStalk;
        int trianglesPerStalk = sourceTriangles.Length / Mathf.Max(1, stalkCount);

        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<int> triangles = new List<int>();
        bool removedAny = false;
        for (int i = 0; i < stalkCount; i++)
        {
            int first = i * VerticesPerStalk;
            bool blocked = false;
            for (int k = 0; k < VerticesPerStalk && !blocked; k++)
            {
                blocked = isBlocked(sourceVertices[first + k]);
            }
            if (blocked)
            {
                removedAny = true;
                continue;
            }
            int start = vertices.Count;
            for (int k = 0; k < VerticesPerStalk; k++)
            {
                vertices.Add(sourceVertices[first + k]);
                normals.Add(sourceNormals[first + k]);
            }
            for (int t = 0; t < trianglesPerStalk; t++)
            {
                triangles.Add(sourceTriangles[i * trianglesPerStalk + t] - first + start);
            }
        }
        return removedAny ? SaveMesh(name, vertices, normals, triangles) : null;
    }

    // ------------------------------------------------------------------ 도움 함수

    // 정이십면체: 점 12개, 면 20개. 모든 점이 반지름 1인 구 위에 있다.
    private static void BuildIcosahedron(List<Vector3> points, List<int> faces)
    {
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f; // 황금비. 정이십면체 꼭짓점 좌표에 쓰이는 값
        Vector3[] raw =
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        };
        for (int i = 0; i < raw.Length; i++)
        {
            points.Add(raw[i].normalized);
        }

        int[] indices =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
            1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
            4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };
        faces.AddRange(indices);
    }

    // 삼각형 하나를 4개로 나눈다. 변의 가운데 점은 이웃 삼각형과 같이 쓰도록 사전(Dictionary)에 기억한다.
    private static List<int> Subdivide(List<Vector3> points, List<int> faces)
    {
        List<int> result = new List<int>();
        Dictionary<long, int> middleCache = new Dictionary<long, int>();
        for (int i = 0; i < faces.Count; i += 3)
        {
            int a = faces[i];
            int b = faces[i + 1];
            int c = faces[i + 2];
            int ab = GetMiddlePoint(points, middleCache, a, b);
            int bc = GetMiddlePoint(points, middleCache, b, c);
            int ca = GetMiddlePoint(points, middleCache, c, a);
            result.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
        }
        return result;
    }

    private static int GetMiddlePoint(List<Vector3> points, Dictionary<long, int> cache, int a, int b)
    {
        // 두 점 번호로 열쇠를 만든다. 작은 번호를 앞에 두어 (a,b)와 (b,a)가 같은 열쇠가 되게 한다.
        long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
        if (cache.TryGetValue(key, out int existing))
        {
            return existing;
        }
        points.Add(((points[a] + points[b]) * 0.5f).normalized);
        cache[key] = points.Count - 1;
        return points.Count - 1;
    }

    // 면마다 점을 따로 만들어 각진 느낌으로 칠한다. 앞면은 구의 바깥쪽을 보게 맞춘다.
    private static Mesh BuildFlatShadedMesh(string name, List<Vector3> points, List<int> faces)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<int> triangles = new List<int>();
        for (int i = 0; i < faces.Count; i += 3)
        {
            Vector3 a = points[faces[i]];
            Vector3 b = points[faces[i + 1]];
            Vector3 c = points[faces[i + 2]];
            Vector3 outward = (a + b + c).normalized;
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(normal, outward) < 0f)
            {
                normal = -normal;
            }

            int start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);
            AddTriangleFacing(triangles, vertices, start, start + 1, start + 2, outward);
        }
        return SaveMesh(name, vertices, normals, triangles);
    }

    // 네모 한 칸을 각진 면으로 넣는다 (점 4개, 삼각형 2개).
    private static void AddFlatQuad(List<Vector3> vertices, List<Vector3> normals, List<int> triangles,
        Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
    {
        int start = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        vertices.Add(d);
        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
        if (Vector3.Dot(normal, outward) < 0f)
        {
            normal = -normal;
        }
        for (int i = 0; i < 4; i++)
        {
            normals.Add(normal);
        }
        AddTriangleFacing(triangles, vertices, start, start + 1, start + 2, outward);
        AddTriangleFacing(triangles, vertices, start, start + 2, start + 3, outward);
    }

    // Unity는 (b-a)×(c-a) 방향을 앞면으로 본다. 반대면 b와 c를 바꿔 넣는다.
    private static void AddTriangleFacing(List<int> triangles, List<Vector3> vertices, int a, int b, int c, Vector3 outward)
    {
        Vector3 faceNormal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
        if (Vector3.Dot(faceNormal, outward) < 0f)
        {
            int temp = b;
            b = c;
            c = temp;
        }
        triangles.Add(a);
        triangles.Add(b);
        triangles.Add(c);
    }

    private static Mesh SaveMesh(string name, List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
    {
        Mesh mesh = new Mesh();
        mesh.name = name;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        // UV: 면이 바라보는 방향에 따라 위치를 세 방향 중 하나로 비춘다 (상자 투영).
        //   위·아래를 보는 면 → (x, z), 옆(X)을 보는 면 → (z, y), 앞뒤(Z)를 보는 면 → (x, y).
        // 예전처럼 모든 면에 (x+z, y)를 쓰면 뚜껑·옆을 보는 면에서 한쪽 값이 거의 안 변해
        // 질감이 길게 늘어난 줄무늬로 보였다 (테스트 지적: 통나무 끝, 바위 옆면).
        Vector2[] uvs = new Vector2[vertices.Count];
        for (int i = 0; i < vertices.Count; i++)
        {
            Vector3 p = vertices[i];
            Vector3 n = normals[i];
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ay >= ax && ay >= az)
            {
                uvs[i] = new Vector2(p.x, p.z);
            }
            else if (ax >= az)
            {
                uvs[i] = new Vector2(p.z, p.y);
            }
            else
            {
                uvs[i] = new Vector2(p.x, p.y);
            }
        }
        mesh.uv = uvs;
        mesh.RecalculateBounds();
        // 사진 질감의 노멀맵(바위·나무껍질 울퉁불퉁함)이 제대로 비치려면 탄젠트가 필요하다
        mesh.RecalculateTangents();
        return EditorAssetUtility.SaveOrLoadMesh(MeshFolder, mesh);
    }
}
