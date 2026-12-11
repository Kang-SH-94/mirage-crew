// =============================================================================
// ProceduralMeshLibrary.cs  (에디터 전용)
// 역할: 유니티 기본 도형(큐브, 구, 캡슐, 원기둥)에 없는 모양을 코드로 만들어 .asset으로 저장한다.
//       도넛(Torus: 허리띠, 스카프, 가면 테두리, 밧줄 꾸러미), 원뿔(Cone: 귀, 코),
//       둥근 상자(RoundedBox: 배낭, 신발, 주머니).
// 붙이는 곳: 어디에도 붙이지 않는다. 캐릭터·맵 만들기 도구가 불러 쓴다.
//
// 왜 외부 3D 모델 대신 코드로 만드나:
//   필요한 모양이 단순해서 코드가 훨씬 작고(수 KB), 크기·둥글기를 숫자로 바로 고칠 수 있다.
//   같은 이름의 메시는 한 번만 만들어 저장하고 이후에는 불러 쓴다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class ProceduralMeshLibrary
{
    public const string MeshFolder = "Assets/_Project/Art/Meshes/Generated";

    // ------------------------------------------------------------------ 도넛

    /// <summary>
    /// 바닥에 눕힌 도넛 모양. 구멍이 Y축(위아래)을 향한다. 세우려면 X축으로 90도 돌린다.
    /// majorRadius: 도넛 중심에서 관 중심까지 거리, minorRadius: 관의 굵기(반지름).
    /// </summary>
    public static Mesh GetTorus(string name, float majorRadius, float minorRadius, int ringSegments, int tubeSegments)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<int> triangles = new List<int>();

        // 같은 점을 처음과 끝에 두 번 넣어(<= 사용) 이음매에서 삼각형을 닫는다.
        for (int i = 0; i <= ringSegments; i++)
        {
            float u = (float)i / ringSegments * Mathf.PI * 2f;
            Vector3 ringDirection = new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u));
            for (int j = 0; j <= tubeSegments; j++)
            {
                float v = (float)j / tubeSegments * Mathf.PI * 2f;
                Vector3 normal = ringDirection * Mathf.Cos(v) + Vector3.up * Mathf.Sin(v);
                vertices.Add(ringDirection * majorRadius + normal * minorRadius);
                normals.Add(normal);
            }
        }

        int stride = tubeSegments + 1;
        for (int i = 0; i < ringSegments; i++)
        {
            for (int j = 0; j < tubeSegments; j++)
            {
                int a = i * stride + j;
                int b = (i + 1) * stride + j;
                int c = (i + 1) * stride + j + 1;
                int d = i * stride + j + 1;
                AddTriangleFacing(triangles, vertices, a, b, c, normals[a]);
                AddTriangleFacing(triangles, vertices, a, c, d, normals[a]);
            }
        }
        return BuildMesh(name, vertices, normals, triangles);
    }

    // ------------------------------------------------------------------ 원뿔

    /// <summary>
    /// 위로 뾰족한 원뿔. 가운데(높이의 절반)가 기준점이다. 밑면도 막혀 있다.
    /// </summary>
    public static Mesh GetCone(string name, float radius, float height, int sides)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<int> triangles = new List<int>();

        float halfHeight = height * 0.5f;
        Vector3 apex = new Vector3(0f, halfHeight, 0f);

        // 옆면: 꼭짓점을 칸마다 따로 두어야 옆면이 부드럽게 보인다.
        for (int i = 0; i < sides; i++)
        {
            float angle0 = (float)i / sides * Mathf.PI * 2f;
            float angle1 = (float)(i + 1) / sides * Mathf.PI * 2f;
            Vector3 p0 = new Vector3(Mathf.Cos(angle0) * radius, -halfHeight, Mathf.Sin(angle0) * radius);
            Vector3 p1 = new Vector3(Mathf.Cos(angle1) * radius, -halfHeight, Mathf.Sin(angle1) * radius);
            Vector3 n0 = SideNormal(angle0, radius, height);
            Vector3 n1 = SideNormal(angle1, radius, height);
            Vector3 nApex = SideNormal((angle0 + angle1) * 0.5f, radius, height);

            int start = vertices.Count;
            vertices.Add(p0); normals.Add(n0);
            vertices.Add(p1); normals.Add(n1);
            vertices.Add(apex); normals.Add(nApex);
            AddTriangleFacing(triangles, vertices, start, start + 1, start + 2, nApex);
        }

        // 밑면
        int center = vertices.Count;
        vertices.Add(new Vector3(0f, -halfHeight, 0f));
        normals.Add(Vector3.down);
        for (int i = 0; i <= sides; i++)
        {
            float angle = (float)i / sides * Mathf.PI * 2f;
            vertices.Add(new Vector3(Mathf.Cos(angle) * radius, -halfHeight, Mathf.Sin(angle) * radius));
            normals.Add(Vector3.down);
        }
        for (int i = 0; i < sides; i++)
        {
            AddTriangleFacing(triangles, vertices, center, center + 1 + i, center + 2 + i, Vector3.down);
        }
        return BuildMesh(name, vertices, normals, triangles);
    }

    private static Vector3 SideNormal(float angle, float radius, float height)
    {
        // 원뿔 옆면은 바깥쪽과 위쪽 사이를 향한다. 기울기는 반지름과 높이의 비율로 정해진다.
        return new Vector3(Mathf.Cos(angle) * height, radius, Mathf.Sin(angle) * height).normalized;
    }

    // ------------------------------------------------------------------ 둥근 상자

    /// <summary>
    /// 모서리가 둥근 상자. size는 전체 크기(미터), cornerRadius는 모서리 둥글기.
    /// 만드는 법: 잘게 나눈 정육면체의 각 점을 "안쪽 작은 상자"에서 cornerRadius만큼 밖으로 밀어낸다.
    /// </summary>
    public static Mesh GetRoundedBox(string name, Vector3 size, float cornerRadius, int segmentsPerFace)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<int> triangles = new List<int>();

        Vector3 half = size * 0.5f;
        float radius = Mathf.Min(cornerRadius, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * 0.99f);
        Vector3 inner = half - Vector3.one * radius;

        // 정육면체의 6개 면: (면이 바라보는 방향, 면 위의 가로 방향, 세로 방향)
        Vector3[] faceNormals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        Vector3[] faceAxisU = { Vector3.forward, Vector3.back, Vector3.right, Vector3.right, Vector3.left, Vector3.right };
        Vector3[] faceAxisV = { Vector3.up, Vector3.up, Vector3.forward, Vector3.back, Vector3.up, Vector3.up };

        for (int face = 0; face < 6; face++)
        {
            int start = vertices.Count;
            for (int y = 0; y <= segmentsPerFace; y++)
            {
                for (int x = 0; x <= segmentsPerFace; x++)
                {
                    float fu = (float)x / segmentsPerFace * 2f - 1f;
                    float fv = (float)y / segmentsPerFace * 2f - 1f;
                    Vector3 cubePoint = faceNormals[face] + faceAxisU[face] * fu + faceAxisV[face] * fv;
                    Vector3 point = Vector3.Scale(cubePoint, half);

                    Vector3 clamped = new Vector3(
                        Mathf.Clamp(point.x, -inner.x, inner.x),
                        Mathf.Clamp(point.y, -inner.y, inner.y),
                        Mathf.Clamp(point.z, -inner.z, inner.z));
                    Vector3 offset = point - clamped;
                    Vector3 normal = offset.sqrMagnitude > 0.0000001f ? offset.normalized : faceNormals[face];
                    vertices.Add(clamped + normal * radius);
                    normals.Add(normal);
                }
            }

            int stride = segmentsPerFace + 1;
            for (int y = 0; y < segmentsPerFace; y++)
            {
                for (int x = 0; x < segmentsPerFace; x++)
                {
                    int a = start + y * stride + x;
                    int b = a + 1;
                    int c = a + stride + 1;
                    int d = a + stride;
                    AddTriangleFacing(triangles, vertices, a, b, c, faceNormals[face]);
                    AddTriangleFacing(triangles, vertices, a, c, d, faceNormals[face]);
                }
            }
        }
        return BuildMesh(name, vertices, normals, triangles);
    }

    // ------------------------------------------------------------------ 도움 함수

    // 삼각형을 넣을 때 앞면이 outward 쪽을 보도록 꼭짓점 순서를 맞춘다.
    // Unity는 (b-a)×(c-a) 방향을 앞면으로 본다. 반대면 b와 c를 바꿔 넣는다.
    // 이렇게 하면 도형마다 꼭짓점 순서를 손으로 따질 필요가 없어 실수가 줄어든다.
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

    private static Mesh BuildMesh(string name, List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
    {
        Mesh mesh = new Mesh();
        mesh.name = name;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        // UV(텍스처 좌표)는 점 위치로 대충 만든다. 무늬가 아주 옅은 텍스처라 이 정도로 충분하다.
        Vector2[] uvs = new Vector2[vertices.Count];
        for (int i = 0; i < vertices.Count; i++)
        {
            uvs[i] = new Vector2(vertices[i].x + vertices[i].z, vertices[i].y) * 2f;
        }
        mesh.uv = uvs;
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return EditorAssetUtility.SaveOrLoadMesh(MeshFolder, mesh);
    }
}
