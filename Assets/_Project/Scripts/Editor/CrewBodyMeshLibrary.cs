// =============================================================================
// CrewBodyMeshLibrary.cs  (에디터 전용)
// 역할: 원정대 캐릭터의 몸·옷 모양을 코드로 만든다.
//       - 뼈대 관(SweptTube): 점 몇 개(어깨→팔꿈치→손목 등)와 굵기만 주면 매끈하게 이어진 관을 만든다.
//         예전처럼 구·캡슐을 이어 붙이면 이음매가 보여 "인형"처럼 보였는데, 하나로 이어진 관은 사람 몸·소매처럼 보인다.
//       - 머리에 붙는 가면(FaceMask): 머리 표면을 따라가는 껍데기에 눈구멍, 콧날, 눈썹뼈를 새긴다. 가면 위 칠 무늬도 같은 계산.
//       - 후드(Hood): 가면보다 한 겹 바깥에 있는 천 껍데기. 얼굴 쪽은 열려 있고 어깨 쪽으로 퍼진다.
// 붙이는 곳: 어디에도 붙이지 않는다. MaskCrewCharacterBuilder가 불러 쓴다.
//
// 좌표: 유니티 기준 앞 = +Z, 오른쪽 = +X, 위 = +Y. 단위 미터.
// 만든 메시는 Art/Meshes/Generated/Crew 에 .asset으로 저장된다 (git에 올리지 않는 결과물).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class CrewBodyMeshLibrary
{
    private const string MeshFolder = "Assets/_Project/Art/Meshes/Generated/Crew";

    // 둘레 한 바퀴를 몇 조각으로 나눌지. 18이면 가까이서 봐도 둥글고, 캐릭터 하나에 몇천 삼각형이라 가볍다.
    private const int RingSegments = 18;
    // 점과 점 사이를 몇 단계로 나눠 부드럽게 휘게 할지
    private const int StepsPerSegment = 5;
    // 관 끝을 둥글게 닫는 고리 수
    private const int CapRings = 4;

    /// <summary>
    /// 점들을 지나는 매끈한 관. radii[i] = (옆 반지름, 앞뒤 반지름). 몸통처럼 납작한 타원도 된다.
    /// roundCaps: 양 끝을 둥글게 닫을지 (치마처럼 끝이 열린 옷은 false).
    /// </summary>
    public static Mesh GetSweptTube(string name, Vector3[] points, Vector2[] radii, bool roundCaps = true, bool backHalfOnly = false)
    {
        // 1) 점 사이를 부드러운 곡선(Catmull-Rom)으로 채운다. 굵기도 같이 부드럽게 바뀐다.
        List<Vector3> centers = new List<Vector3>();
        List<Vector2> sizes = new List<Vector2>();
        for (int i = 0; i < points.Length - 1; i++)
        {
            Vector3 p0 = points[Mathf.Max(i - 1, 0)];
            Vector3 p1 = points[i];
            Vector3 p2 = points[i + 1];
            Vector3 p3 = points[Mathf.Min(i + 2, points.Length - 1)];
            for (int s = 0; s < StepsPerSegment; s++)
            {
                float t = (float)s / StepsPerSegment;
                centers.Add(CatmullRom(p0, p1, p2, p3, t));
                sizes.Add(Vector2.Lerp(radii[i], radii[i + 1], Mathf.SmoothStep(0f, 1f, t)));
            }
        }
        centers.Add(points[points.Length - 1]);
        sizes.Add(radii[radii.Length - 1]);

        // 2) 각 점의 진행 방향과 옆·앞 방향을 구한다.
        int count = centers.Count;
        Vector3[] tangents = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            Vector3 ahead = centers[Mathf.Min(i + 1, count - 1)];
            Vector3 behind = centers[Mathf.Max(i - 1, 0)];
            tangents[i] = (ahead - behind).normalized;
        }

        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        List<int> ringStarts = new List<int>();

        // 앞쪽 끝 둥근 마개 (안쪽에서 바깥으로)
        if (roundCaps)
        {
            AddCapRings(vertices, uvs, ringStarts, centers[0], tangents[0] * -1f, sizes[0], tangents[0], true);
        }

        float pathLength = 0f;
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
            {
                pathLength += Vector3.Distance(centers[i], centers[i - 1]);
            }
            ringStarts.Add(vertices.Count);
            AddRing(vertices, uvs, centers[i], tangents[i], sizes[i], pathLength);
        }

        // 뒤쪽 끝 둥근 마개
        if (roundCaps)
        {
            AddCapRings(vertices, uvs, ringStarts, centers[count - 1], tangents[count - 1], sizes[count - 1], tangents[count - 1], false);
        }

        // 3) 이웃한 고리끼리 삼각형으로 잇는다.
        int stride = RingSegments + 1;
        for (int r = 0; r < ringStarts.Count - 1; r++)
        {
            int a0 = ringStarts[r];
            int b0 = ringStarts[r + 1];
            for (int k = 0; k < RingSegments; k++)
            {
                triangles.Add(a0 + k); triangles.Add(b0 + k); triangles.Add(b0 + k + 1);
                triangles.Add(a0 + k); triangles.Add(b0 + k + 1); triangles.Add(a0 + k + 1);
            }
        }

        if (backHalfOnly)
        {
            // 앞(얼굴 쪽)이 열린 천(뒷목 가리개)을 만들 때: 가운데가 z < 0.02 인 삼각형만 남긴다
            List<int> kept = new List<int>();
            for (int t = 0; t < triangles.Count; t += 3)
            {
                float centerZ = (vertices[triangles[t]].z + vertices[triangles[t + 1]].z + vertices[triangles[t + 2]].z) / 3f;
                if (centerZ < 0.02f)
                {
                    kept.Add(triangles[t]); kept.Add(triangles[t + 1]); kept.Add(triangles[t + 2]);
                }
            }
            triangles = kept;
        }

        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        FixWindingOutward(mesh, centers);
        mesh.RecalculateNormals();
        SmoothSeam(mesh, ringStarts, stride);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents(); // 노멀맵(울퉁불퉁한 천 결)이 제대로 비치려면 필요
        return EditorAssetUtility.SaveOrLoadMesh(MeshFolder, mesh);
    }

    // 고리 하나: 중심을 둘러 RingSegments+1개 점 (처음과 끝 점은 같은 자리, 텍스처 이음매용)
    private static void AddRing(List<Vector3> vertices, List<Vector2> uvs, Vector3 center, Vector3 tangent, Vector2 size, float v)
    {
        GetSideAndFront(tangent, out Vector3 side, out Vector3 front);
        float averageCircumference = Mathf.PI * (size.x + size.y);
        for (int k = 0; k <= RingSegments; k++)
        {
            float angle = (float)k / RingSegments * Mathf.PI * 2f;
            vertices.Add(center + side * (Mathf.Cos(angle) * size.x) + front * (Mathf.Sin(angle) * size.y));
            // 텍스처는 미터 기준으로 깔린다 (0.5m마다 한 번 반복) → 굵은 몸통·가는 팔의 천 결 크기가 같다
            uvs.Add(new Vector2((float)k / RingSegments * averageCircumference * 2f, v * 2f));
        }
    }

    // 관 끝을 반구처럼 둥글게: 고리를 점점 작게 하며 바깥으로 내민다.
    private static void AddCapRings(List<Vector3> vertices, List<Vector2> uvs, List<int> ringStarts,
        Vector3 center, Vector3 outward, Vector2 size, Vector3 ringTangent, bool isStart)
    {
        float depth = Mathf.Min(size.x, size.y) * 0.9f;
        if (isStart)
        {
            // 가장 바깥(가장 작은 고리)부터 넣어야 고리 순서가 관 방향과 맞는다
            for (int j = CapRings; j >= 1; j--)
            {
                AddCapRing(vertices, uvs, ringStarts, center, outward, size, ringTangent, depth, j);
            }
        }
        else
        {
            for (int j = 1; j <= CapRings; j++)
            {
                AddCapRing(vertices, uvs, ringStarts, center, outward, size, ringTangent, depth, j);
            }
        }
    }

    private static void AddCapRing(List<Vector3> vertices, List<Vector2> uvs, List<int> ringStarts,
        Vector3 center, Vector3 outward, Vector2 size, Vector3 ringTangent, float depth, int step)
    {
        float angle = (float)step / CapRings * Mathf.PI * 0.5f;
        // 마지막 고리는 아주 작게(0이면 삼각형이 찌그러져 그림자가 튈 수 있어 2%)
        float scale = Mathf.Max(Mathf.Cos(angle), 0.02f);
        ringStarts.Add(vertices.Count);
        AddRing(vertices, uvs, center + outward * (Mathf.Sin(angle) * depth), ringTangent, size * scale, 0f);
    }

    // 진행 방향(tangent)에 수직인 "옆"과 "앞" 방향. 옆은 되도록 +X, 앞은 되도록 +Z 쪽을 향하게 맞춘다.
    // (팔·다리·몸통 모두 타원의 넓은 쪽이 옆을 향해야 사람 몸처럼 보인다)
    private static void GetSideAndFront(Vector3 tangent, out Vector3 side, out Vector3 front)
    {
        side = Vector3.Cross(tangent, Vector3.forward);
        if (side.sqrMagnitude < 0.0001f)
        {
            side = Vector3.Cross(tangent, Vector3.up); // 앞뒤로 누운 관(신발 앞코 등)
        }
        side.Normalize();
        if (Vector3.Dot(side, Vector3.right) < 0f)
        {
            side = -side;
        }
        front = Vector3.Cross(side, tangent).normalized;
        if (Vector3.Dot(front, Vector3.forward) < 0f && Mathf.Abs(Vector3.Dot(tangent, Vector3.forward)) < 0.7f)
        {
            front = -front;
        }
        else if (Mathf.Abs(Vector3.Dot(tangent, Vector3.forward)) >= 0.7f && Vector3.Dot(front, Vector3.up) < 0f)
        {
            front = -front; // 앞뒤로 누운 관은 "앞" 대신 "위"를 기준으로
        }
    }

    // 삼각형이 바깥을 보게 한다. 옆/앞 방향을 뒤집는 경우가 있어 감는 방향이 섞일 수 있으므로,
    // 삼각형마다 "관 중심에서 바깥쪽"과 비교해서 반대면 뒤집는다 (ProceduralMeshLibrary와 같은 방법).
    private static void FixWindingOutward(Mesh mesh, List<Vector3> centers)
    {
        Vector3[] v = mesh.vertices;
        int[] t = mesh.triangles;
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
            Vector3 faceNormal = Vector3.Cross(b - a, c - a);
            if (faceNormal.sqrMagnitude < 1e-12f)
            {
                continue; // 끝 마개의 아주 작은 삼각형
            }
            Vector3 middle = (a + b + c) / 3f;
            Vector3 outward = middle - NearestCenter(centers, middle);
            if (Vector3.Dot(faceNormal, outward) < 0f)
            {
                int temp = t[i + 1];
                t[i + 1] = t[i + 2];
                t[i + 2] = temp;
            }
        }
        mesh.triangles = t;
    }

    private static Vector3 NearestCenter(List<Vector3> centers, Vector3 point)
    {
        Vector3 best = centers[0];
        float bestDistance = float.MaxValue;
        for (int i = 0; i < centers.Count; i++)
        {
            float d = (centers[i] - point).sqrMagnitude;
            if (d < bestDistance)
            {
                bestDistance = d;
                best = centers[i];
            }
        }
        return best;
    }

    // 고리의 처음과 끝 점은 같은 자리에 있는 다른 점이라 그림자 줄이 생긴다. 두 점의 방향을 평균내서 이음매를 지운다.
    private static void SmoothSeam(Mesh mesh, List<int> ringStarts, int stride)
    {
        Vector3[] normals = mesh.normals;
        for (int r = 0; r < ringStarts.Count; r++)
        {
            int first = ringStarts[r];
            int last = first + stride - 1;
            Vector3 n = (normals[first] + normals[last]).normalized;
            normals[first] = n;
            normals[last] = n;
        }
        mesh.normals = normals;
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        // 네 점을 지나는 부드러운 곡선의 표준 공식. t=0이면 p1, t=1이면 p2.
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
    }

    // ------------------------------------------------------------------ 머리에 붙는 가면
    // 가면을 판처럼 얼굴 앞에 세우면 옆에서 볼 때 떠 보이고 머리 천·끈과 겹친다.
    // 그래서 머리(천) 타원체 표면을 그대로 따라가는 껍데기로 만든다: 머리 표면에서 MaskLift만큼 띄우고 MaskThickness 두께.
    // 대원마다 가면 모양이 다르다 (MaskShape 프리셋 4종). 같은 계산으로 가면 위 칠 무늬도 만들어 가면에 딱 붙인다.

    /// <summary>머리(천) 타원체 반지름 (x 좌우, y 위아래, z 앞뒤). MaskCrewCharacterBuilder의 머리 천 크기와 같다.</summary>
    public static readonly Vector3 HeadRadius = new Vector3(0.1f, 0.125f, 0.115f);
    public const float MaskLift = 0.006f;       // 머리 표면에서 띄우는 거리
    public const float MaskThickness = 0.014f;  // 가면 두께
    private const float JawHeight = -0.06f;     // 이 아래부터 턱 (모양에 따라 머리 타원보다 길게 늘인다)

    /// <summary>
    /// 가면 모양을 정하는 숫자 묶음. 높이는 머리 중심 기준 미터, 각도는 정면에서 좌우로 돈 라디안.
    /// 새 모양을 만들려면 아래 프리셋 하나를 복사해 숫자만 바꾸면 된다.
    /// </summary>
    [System.Serializable]
    public struct MaskShape
    {
        public string id;            // 메시 파일 이름에 붙는 구분자
        public float bottom, top;    // 가면 아래 끝(턱) / 위 끝(이마) 높이
        public float chinSize;       // 턱 끝에서 머리 단면 크기 (작을수록 뾰족)
        public float baseWidth, widthSwell, topNarrow; // 좌우 폭(라디안): 기본 + 눈 높이에서 더 넓힘 - 이마에서 좁힘
        public float jawNarrowTo;    // 턱선 아래에서 좁아지는 폭 (0 이하면 좁히지 않음)
        public float frontFlatness;  // 앞면 평평함 (1 = 둥근 공, 작을수록 평평하고 옆이 꺾임)
        public float eyeAngle, eyeHalfWidth, eyeHalfHeight, eyeHeight, eyeSlant; // 눈구멍 타원
        public float noseHeight, noseWidth, beakHeight; // 콧날, 부리(아래로 갈수록 튀어나옴)
        public float browHeight, cheekboneHeight, cheekHollow, jawRidge; // 깎은 굴곡 크기
    }

    /// <summary>긴 턱: 뾰족하고 긴 턱, 비스듬한 눈, 광대와 볼 패임 (기괴한 해골 느낌)</summary>
    public static MaskShape HollowMask()
    {
        return new MaskShape
        {
            id = "Hollow", bottom = -0.17f, top = 0.07f, chinSize = 0.32f,
            baseWidth = 0.55f, widthSwell = 0.75f, topNarrow = 0.12f, jawNarrowTo = 0.42f, frontFlatness = 0.55f,
            eyeAngle = 0.4f, eyeHalfWidth = 0.2f, eyeHalfHeight = 0.02f, eyeHeight = 0.02f, eyeSlant = 0.008f,
            noseHeight = 0.02f, noseWidth = 0.12f, beakHeight = 0f,
            browHeight = 0.012f, cheekboneHeight = 0.014f, cheekHollow = -0.006f, jawRidge = 0.005f,
        };
    }

    /// <summary>부리 반가면: 이마~코까지만 덮고 부리처럼 튀어나온 코, 둥글고 큰 눈 (아래는 머리 천이 보인다)</summary>
    public static MaskShape BeakMask()
    {
        return new MaskShape
        {
            id = "Beak", bottom = -0.065f, top = 0.07f, chinSize = 0.85f,
            baseWidth = 0.95f, widthSwell = 0.35f, topNarrow = 0.1f, jawNarrowTo = -1f, frontFlatness = 0.6f,
            eyeAngle = 0.42f, eyeHalfWidth = 0.16f, eyeHalfHeight = 0.026f, eyeHeight = 0.02f, eyeSlant = -0.01f,
            noseHeight = 0.018f, noseWidth = 0.11f, beakHeight = 0.055f,
            browHeight = 0.014f, cheekboneHeight = 0.01f, cheekHollow = 0f, jawRidge = 0f,
        };
    }

    /// <summary>각진 판: 넓고 평평한 사각 얼굴, 가늘게 판 눈, 두꺼운 눈썹 턱 (나무 방패 같은 인상)</summary>
    public static MaskShape BlockMask()
    {
        return new MaskShape
        {
            id = "Block", bottom = -0.13f, top = 0.07f, chinSize = 0.8f,
            baseWidth = 1.12f, widthSwell = 0.05f, topNarrow = 0.05f, jawNarrowTo = 1f, frontFlatness = 0.3f,
            eyeAngle = 0.36f, eyeHalfWidth = 0.21f, eyeHalfHeight = 0.014f, eyeHeight = 0.02f, eyeSlant = 0f,
            noseHeight = 0.012f, noseWidth = 0.2f, beakHeight = 0f,
            browHeight = 0.018f, cheekboneHeight = 0f, cheekHollow = 0f, jawRidge = 0f,
        };
    }

    /// <summary>가로 틈: 좁고 긴 얼굴에 눈 대신 가로로 길게 판 틈 하나 (투구 같은 인상)</summary>
    public static MaskShape SlitMask()
    {
        return new MaskShape
        {
            id = "Slit", bottom = -0.19f, top = 0.07f, chinSize = 0.45f,
            baseWidth = 0.45f, widthSwell = 0.5f, topNarrow = 0.15f, jawNarrowTo = 0.35f, frontFlatness = 0.7f,
            eyeAngle = 0.22f, eyeHalfWidth = 0.34f, eyeHalfHeight = 0.012f, eyeHeight = 0.02f, eyeSlant = 0f,
            noseHeight = 0f, noseWidth = 0.12f, beakHeight = 0f,
            browHeight = 0.02f, cheekboneHeight = 0.008f, cheekHollow = -0.01f, jawRidge = 0f,
        };
    }

    /// <summary>
    /// 가면(twoSided = true) 또는 가면 위 칠 무늬(twoSided = false) 메시.
    /// y0~y1 높이, u0~u1 좌우 범위(-1 왼쪽 끝 ~ 1 오른쪽 끝)만 만든다.
    /// maxEyeDistance가 0보다 크면 눈구멍 둘레(눈 거리 1 ~ maxEyeDistance)만 남긴다 (눈 고리 무늬용).
    /// </summary>
    public static Mesh GetFaceMask(string name, MaskShape shape, float y0, float y1, float u0, float u1, float extraLift, bool twoSided, float maxEyeDistance, int columns, int rows)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        int layers = twoSided ? 2 : 1;
        for (int layer = 0; layer < layers; layer++)
        {
            // 0번 층 = 바깥 면, 1번 층 = 머리 쪽 안쪽 면
            float lift = layer == 0 ? MaskLift + MaskThickness + extraLift : MaskLift;
            for (int j = 0; j <= rows; j++)
            {
                float y = Mathf.Lerp(y0, y1, (float)j / rows);
                for (int i = 0; i <= columns; i++)
                {
                    float u = Mathf.Lerp(u0, u1, (float)i / columns);
                    // 눈구멍(과 눈 고리 바깥) 테두리 근처 점은 타원 위로 옮겨 격자 계단을 없앤다
                    Vector2 snapped = SnapToEye(shape, u * FaceHalfAngle(shape, y), y, maxEyeDistance);
                    vertices.Add(FacePoint(shape, snapped.x, snapped.y, lift));
                    uvs.Add(new Vector2(u * 0.5f + 0.5f, (y - shape.bottom) / (shape.top - shape.bottom)));
                }
            }
        }

        int gridSize = (columns + 1) * (rows + 1);
        for (int j = 0; j < rows; j++)
        {
            for (int i = 0; i < columns; i++)
            {
                float y = Mathf.Lerp(y0, y1, (j + 0.5f) / rows);
                float angle = Mathf.Lerp(u0, u1, (i + 0.5f) / columns) * FaceHalfAngle(shape, y);
                float eye = EyeDistance(shape, angle, y);
                if (eye < 1f || (maxEyeDistance > 0f && eye > maxEyeDistance))
                {
                    continue; // 눈구멍이거나, 눈 고리 바깥
                }
                int a = j * (columns + 1) + i;
                int b = a + 1;
                int c = a + columns + 2;
                int d = a + columns + 1;
                // 머리 중심(0,0,0)에서 바깥쪽이 앞면
                Vector3 outward = vertices[a];
                AddFacing(triangles, vertices, a, b, c, outward);
                AddFacing(triangles, vertices, a, c, d, outward);
                if (twoSided)
                {
                    AddFacing(triangles, vertices, a + gridSize, c + gridSize, b + gridSize, -outward);
                    AddFacing(triangles, vertices, a + gridSize, d + gridSize, c + gridSize, -outward);
                }
            }
        }

        if (twoSided)
        {
            // 가장자리 벽: 두께가 보이게 바깥 면과 안쪽 면을 잇는다. 바깥 방향은 이웃 점에서 멀어지는 쪽
            for (int i = 0; i < columns; i++)
            {
                int top = rows * (columns + 1) + i;
                AddEdgeWall(triangles, vertices, i, i + 1, gridSize, vertices[i] - vertices[i + columns + 1]);
                AddEdgeWall(triangles, vertices, top, top + 1, gridSize, vertices[top] - vertices[top - columns - 1]);
            }
            for (int j = 0; j < rows; j++)
            {
                int left = j * (columns + 1);
                int right = left + columns;
                AddEdgeWall(triangles, vertices, left, left + columns + 1, gridSize, vertices[left] - vertices[left + 1]);
                AddEdgeWall(triangles, vertices, right, right + columns + 1, gridSize, vertices[right] - vertices[right - 1]);
            }
        }

        Mesh mesh = new Mesh { name = name };
        mesh.indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return EditorAssetUtility.SaveOrLoadMesh(MeshFolder, mesh);
    }

    /// <summary>높이 y에서 가면이 붙는 머리 단면 크기(0~1). 턱 아래는 모양마다 정한 크기(chinSize)까지 좁아진다.</summary>
    private static float FaceRing(MaskShape shape, float y)
    {
        if (y >= JawHeight || shape.bottom >= JawHeight)
        {
            return Mathf.Sqrt(Mathf.Max(0f, 1f - (y / HeadRadius.y) * (y / HeadRadius.y)));
        }
        float atJaw = Mathf.Sqrt(1f - (JawHeight / HeadRadius.y) * (JawHeight / HeadRadius.y));
        float t = (y - JawHeight) / (shape.bottom - JawHeight); // 0 = 턱선, 1 = 턱 끝
        return atJaw + (shape.chinSize - atJaw) * Mathf.Pow(t, 1.3f);
    }

    /// <summary>높이 y에서 가면 좌우 폭(라디안).</summary>
    private static float FaceHalfAngle(MaskShape shape, float y)
    {
        float t = (y - shape.bottom) / (shape.top - shape.bottom); // 0 턱 ~ 1 이마
        float width = shape.baseWidth + shape.widthSwell * Mathf.Sin(Mathf.Min(1f, t * 1.35f) * Mathf.PI * 0.5f) - shape.topNarrow * Mathf.Max(0f, t - 0.8f) / 0.2f;
        if (shape.jawNarrowTo > 0f && t < 0.3f)
        {
            // 턱선 아래는 곧게 좁아져 각진 턱 끝이 된다 (둥근 달걀형 대신)
            width = shape.jawNarrowTo + (width - shape.jawNarrowTo) * Mathf.Pow(t / 0.3f, 0.6f);
        }
        return width;
    }

    /// <summary>머리 표면의 한 점을 바깥(노멀) 방향으로 lift만큼 띄운 위치. 모양마다 깎은 굴곡을 더한다.</summary>
    private static Vector3 FacePoint(MaskShape shape, float angle, float y, float lift)
    {
        float ring = FaceRing(shape, y);
        // cos^frontFlatness: 작을수록 정면은 평평하고 옆으로 꺾이는 각진 얼굴 (1이면 공처럼 동그랗다)
        float cosine = Mathf.Cos(angle);
        float front = Mathf.Sign(cosine) * Mathf.Pow(Mathf.Abs(cosine), shape.frontFlatness);
        Vector3 p = new Vector3(HeadRadius.x * ring * Mathf.Sin(angle), y, HeadRadius.z * ring * front);
        Vector3 normal = new Vector3(p.x / (HeadRadius.x * HeadRadius.x), 0.4f * y / (HeadRadius.y * HeadRadius.y), p.z / (HeadRadius.z * HeadRadius.z)).normalized;

        float a = Mathf.Abs(angle);
        float nose = shape.noseHeight * Bump(angle, 0f, shape.noseWidth) * ((y > -0.1f && y < shape.eyeHeight + 0.015f) ? 1f : 0.3f);
        // 부리: 눈 아래부터 가면 아래 끝으로 갈수록 앞으로 튀어나온다
        float beakT = Mathf.Clamp01((shape.eyeHeight - y) / (shape.eyeHeight - shape.bottom));
        float beak = shape.beakHeight * Bump(angle, 0f, shape.noseWidth) * Mathf.Pow(beakT, 1.2f);
        float brow = shape.browHeight * Bump(y, shape.eyeHeight + shape.eyeHalfHeight + 0.012f, 0.011f) * (1f - 0.6f * Mathf.Min(1f, a));
        float cheekbone = shape.cheekboneHeight * Bump(a, 0.62f, 0.15f) * Bump(y, -0.02f, 0.028f);
        float hollow = shape.cheekHollow * Bump(a, 0.5f, 0.16f) * Bump(y, -0.08f, 0.028f);
        float jaw = shape.jawRidge * Bump(a, 0.55f, 0.12f) * Bump(y, shape.bottom + 0.045f, 0.02f);
        return p + normal * (lift + nose + beak + brow + cheekbone + hollow + jaw);
    }

    // 종 모양 볼록: value가 center일 때 1, width만큼 멀어지면 약 0.37
    private static float Bump(float value, float center, float width)
    {
        float d = (value - center) / width;
        return Mathf.Exp(-d * d);
    }

    /// <summary>
    /// 눈구멍 테두리 근처 점(거리 0.6~1.3)을 눈 타원(거리 1) 위로 옮긴다. 격자를 그대로 쓰면 구멍 가장자리가 계단처럼 보인다.
    /// outer가 0보다 크면 눈 고리 무늬의 바깥 테두리(거리 outer)도 같은 방법으로 매끈하게 한다.
    /// 반환값: x = 각도, y = 높이
    /// </summary>
    private static Vector2 SnapToEye(MaskShape shape, float angle, float y, float outer)
    {
        float distance = EyeDistance(shape, angle, y);
        float target = 1f;
        if (outer > 0f && Mathf.Abs(distance - outer) < 0.3f)
        {
            target = outer;
        }
        else if (distance < 0.6f || distance > 1.3f)
        {
            return new Vector2(angle, y);
        }
        // EyeDistance 계산을 거꾸로 풀어서, 같은 방향으로 거리만 target이 되게 한다
        float du = (Mathf.Abs(angle) - shape.eyeAngle) / shape.eyeHalfWidth;
        float dv = (y - shape.eyeHeight - shape.eyeSlant * du) / shape.eyeHalfHeight;
        du *= target / distance;
        dv *= target / distance;
        float side = angle < 0f ? -1f : 1f;
        return new Vector2(side * (shape.eyeAngle + shape.eyeHalfWidth * du), shape.eyeHeight + shape.eyeSlant * du + shape.eyeHalfHeight * dv);
    }

    /// <summary>눈구멍 타원 안이면 1보다 작다. eyeSlant로 바깥 눈꼬리를 올리거나 내린다.</summary>
    public static float EyeDistance(MaskShape shape, float angle, float y)
    {
        float du = (Mathf.Abs(angle) - shape.eyeAngle) / shape.eyeHalfWidth;
        float dv = (y - shape.eyeHeight - shape.eyeSlant * du) / shape.eyeHalfHeight;
        return Mathf.Sqrt(du * du + dv * dv);
    }

    // ------------------------------------------------------------------ 후드
    // 예전 후드는 공(Sphere) 하나를 머리 뒤에 놓아서, 가면 가장자리가 후드를 뚫고 나오거나 후드가 가면을 덮어 겹쳐 보였다.
    // 이제는 후드를 "가면보다 한 겹 바깥에 있는 천 껍데기"로 직접 만든다:
    //   - 모든 가면 모양(4종)의 가장 튀어나온 곳보다 바깥에 있도록 크기를 맞췄다 (시안 스크립트로 틈을 계산해 확인).
    //   - 얼굴 쪽은 이마부터 아래로 열려 있고(가면이 다 보임), 옆·뒤는 목 아래 어깨까지 내려와 퍼진다.
    //   - 안쪽 면도 만들어 두께가 보이고, 끝단은 말린 천(HoodHem)으로 둥글게 마감한다.

    /// <summary>후드 타원체 중심과 반지름 (머리 중심 기준). 머리 천(HeadRadius)보다 크다.</summary>
    public static readonly Vector3 HoodCenter = new Vector3(0f, 0.01f, 0f);
    public static readonly Vector3 HoodRadius = new Vector3(0.145f, 0.155f, 0.165f);
    private const float HoodThickness = 0.01f;
    private const float HoodNeckLevel = -0.45f;  // 이 높이(반지름 비율) 아래로는 어깨 쪽으로 퍼진다
    private const float HoodFlareSide = 0.45f;   // 아래로 1m 내려갈 때 옆으로 퍼지는 양
    private const float HoodFlareFront = 0.3f;   // 앞뒤로 퍼지는 양
    private const float HoodFrontEdge = 0.075f;  // 얼굴 쪽 끝단 높이: 가면 윗선(0.07) 바로 위
    private const float HoodSideEdge = -0.22f;   // 옆: 어깨까지 내려온다
    private const float HoodBackEdge = -0.11f;   // 뒤: 배낭 침낭에 닿지 않게 목덜미까지만
    private const float HoodHemRadius = 0.01f;
    private const int HoodColumns = 48;
    private const int HoodRows = 28;

    /// <summary>후드 천 (바깥 면 + 안쪽 면 + 아래 끝 두께).</summary>
    public static Mesh GetHood(string name)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        float top = HoodCenter.y + HoodRadius.y;
        int width = HoodColumns + 1;
        int gridSize = width * (HoodRows + 1);

        // 0번 층 = 바깥 면, 1번 층 = 안쪽 면 (두께만큼 안으로)
        for (int layer = 0; layer < 2; layer++)
        {
            float inset = layer == 0 ? 0f : HoodThickness;
            for (int j = 0; j <= HoodRows; j++)
            {
                for (int i = 0; i <= HoodColumns; i++)
                {
                    float angle = -Mathf.PI + 2f * Mathf.PI * i / HoodColumns; // 0 = 정면, ±π = 뒤
                    float low = HoodLowEdge(angle);
                    float y = Mathf.Lerp(low, top - inset * 0.5f, (float)j / HoodRows);
                    vertices.Add(HoodPoint(angle, y, inset));
                    uvs.Add(new Vector2((float)i / HoodColumns * 3f, (y - low) * 4f));
                }
            }
        }

        for (int j = 0; j < HoodRows; j++)
        {
            for (int i = 0; i < HoodColumns; i++)
            {
                int a = j * width + i;
                int b = a + 1;
                int c = a + width + 1;
                int d = a + width;
                // 바깥 면은 머리 중심에서 멀어지는 쪽, 안쪽 면은 머리 쪽을 본다
                Vector3 outward = vertices[a] - HoodCenter;
                AddFacing(triangles, vertices, a, b, c, outward);
                AddFacing(triangles, vertices, a, c, d, outward);
                AddFacing(triangles, vertices, a + gridSize, c + gridSize, b + gridSize, -outward);
                AddFacing(triangles, vertices, a + gridSize, d + gridSize, c + gridSize, -outward);
            }
        }
        // 아래 끝: 바깥 면과 안쪽 면을 잇는 좁은 띠 (아래를 본다)
        for (int i = 0; i < HoodColumns; i++)
        {
            AddEdgeWall(triangles, vertices, i, i + 1, gridSize, Vector3.down);
        }
        return SaveHoodMesh(name, vertices, uvs, triangles);
    }

    /// <summary>후드 끝단을 따라 한 바퀴 도는 말린 천. 끝이 종이처럼 얇아 보이지 않게 한다.</summary>
    public static Mesh GetHoodHem(string name)
    {
        const int sides = 8;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        Vector3[] centers = new Vector3[HoodColumns];
        for (int i = 0; i < HoodColumns; i++)
        {
            float angle = -Mathf.PI + 2f * Mathf.PI * i / HoodColumns;
            // 바깥 면보다 조금 더 바깥: 안쪽의 가면과 닿지 않게
            centers[i] = HoodPoint(angle, HoodLowEdge(angle), -0.002f);
        }
        for (int i = 0; i < HoodColumns; i++)
        {
            Vector3 tangent = (centers[(i + 1) % HoodColumns] - centers[(i + HoodColumns - 1) % HoodColumns]).normalized;
            Vector3 outward = new Vector3(centers[i].x, 0f, centers[i].z).normalized;
            Vector3 side = Vector3.Cross(tangent, outward).normalized;
            outward = Vector3.Cross(side, tangent).normalized;
            for (int s = 0; s < sides; s++)
            {
                float a = 2f * Mathf.PI * s / sides;
                vertices.Add(centers[i] + outward * (HoodHemRadius * Mathf.Cos(a)) + side * (HoodHemRadius * Mathf.Sin(a)));
                uvs.Add(new Vector2((float)i / HoodColumns * 6f, (float)s / sides));
            }
        }
        for (int i = 0; i < HoodColumns; i++)
        {
            int next = (i + 1) % HoodColumns;
            for (int s = 0; s < sides; s++)
            {
                int a = i * sides + s;
                int b = i * sides + (s + 1) % sides;
                int c = next * sides + (s + 1) % sides;
                int d = next * sides + s;
                // 관의 중심선에서 바깥쪽이 앞면
                Vector3 outward = vertices[a] - centers[i];
                AddFacing(triangles, vertices, a, b, c, outward);
                AddFacing(triangles, vertices, a, c, d, outward);
            }
        }
        return SaveHoodMesh(name, vertices, uvs, triangles);
    }

    // 각도(정면 0, 뒤 ±π)마다 후드 아래 끝 높이. 앞은 이마 위, 옆은 어깨, 뒤는 목덜미.
    private static float HoodLowEdge(float angle)
    {
        float a = Mathf.Abs(angle);
        return HoodFrontEdge
            + (HoodSideEdge - HoodFrontEdge) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.1f, 1.75f, a))
            + (HoodBackEdge - HoodSideEdge) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.1f, 2.7f, a));
    }

    // 후드 표면의 한 점. inset만큼 안쪽(음수면 바깥쪽)으로 들인다.
    private static Vector3 HoodPoint(float angle, float y, float inset)
    {
        float normalizedY = (y - HoodCenter.y) / HoodRadius.y;
        float sideRadius;
        float frontRadius;
        if (normalizedY >= HoodNeckLevel)
        {
            float ring = Mathf.Sqrt(Mathf.Max(0f, 1f - normalizedY * normalizedY));
            sideRadius = HoodRadius.x * ring;
            frontRadius = HoodRadius.z * ring;
        }
        else
        {
            // 목 아래: 어깨 위로 천이 퍼져 내려온다 (원뿔처럼 조금씩 넓어짐)
            float ring = Mathf.Sqrt(1f - HoodNeckLevel * HoodNeckLevel);
            float below = (HoodCenter.y + HoodNeckLevel * HoodRadius.y) - y;
            sideRadius = HoodRadius.x * ring + below * HoodFlareSide;
            frontRadius = HoodRadius.z * ring + below * HoodFlareFront;
        }
        sideRadius -= inset;
        frontRadius -= inset;
        Vector3 point = new Vector3(sideRadius * Mathf.Sin(angle), y, frontRadius * Mathf.Cos(angle));

        // 뒤통수 위: 천이 살짝 뾰족하게 남는다 (공처럼 동그란 머리 대신 천 후드로 보이게)
        float back = Mathf.Max(0f, -Mathf.Cos(angle));
        if (normalizedY > 0.3f)
        {
            float t = (normalizedY - 0.3f) / 0.7f;
            float peak = t * t * back;
            point.y += 0.03f * peak;
            point.z -= 0.025f * peak;
        }
        return point;
    }

    private static Mesh SaveHoodMesh(string name, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
    {
        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return EditorAssetUtility.SaveOrLoadMesh(MeshFolder, mesh);
    }

    private static void AddEdgeWall(List<int> triangles, List<Vector3> vertices, int a, int b, int gridSize, Vector3 outward)
    {
        AddFacing(triangles, vertices, a, b, b + gridSize, outward);
        AddFacing(triangles, vertices, a, b + gridSize, a + gridSize, outward);
    }

    private static void AddFacing(List<int> triangles, List<Vector3> vertices, int a, int b, int c, Vector3 outward)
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
}
