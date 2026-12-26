// =============================================================================
// CrewBodyMeshLibrary.cs  (에디터 전용)
// 역할: 원정대 캐릭터의 몸·옷 모양을 코드로 만든다.
//       - 뼈대 관(SweptTube): 점 몇 개(어깨→팔꿈치→손목 등)와 굵기만 주면 매끈하게 이어진 관을 만든다.
//         예전처럼 구·캡슐을 이어 붙이면 이음매가 보여 "인형"처럼 보였는데, 하나로 이어진 관은 사람 몸·소매처럼 보인다.
//       (지금은 1인칭 손의 소매에 쓴다. 둥근 가면 원정대로 되돌리며 깎은 가면·후드 껍데기 코드는 지웠다.)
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

}
