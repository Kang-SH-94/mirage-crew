// =============================================================================
// SignpostBuilder.cs  (에디터 전용)
// 역할: 길 안내 표지판을 만든다. 끝이 뾰족한 화살표 판자가 가리키는 쪽으로 가면 되고,
//       판자 양면에 불에 지져 새긴 텐트 그림이 "이쪽 = 다음 야영지"를 알린다.
//       글자는 쓰지 않는다 (번역 없이 누구나 읽히게, CLAUDE.md 6번: 화면 글자는 번역표로만).
// 붙이는 곳: 어디에도 붙이지 않는다. ExpeditionMapBuilder(협곡 끝 굴 앞)가 부른다.
//
// 왜 이런 모양인가 (테스트 지적: "빈 사각 판이라 뭘 뜻하는지 모르겠다"):
//   꼭 전달해야 하는 안내는 한눈에 뜻이 보여야 한다 (CLAUDE.md 11번). 그래서 판자 끝을 뾰족하게 깎아
//   방향을 보여 주고, 목적지(야영지)를 그림으로 새긴다. 못 머리와 밧줄 묶음은 "사람이 세운 안내판"으로 읽히게 한다.
//
// 성능: 작은 메시 몇 개 + 기둥 충돌체 하나. 정적(static) 물체로 표시한다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class SignpostBuilder
{
    private const float PostHeight = 1.75f;     // 기둥 높이 (땅 위). 판자가 눈높이(약 1.5m)쯤에 온다
    private const float BoardHeightOnPost = 1.42f;
    private const float BoardThickness = 0.045f;

    /// <summary>
    /// 표지판 하나를 세운다. groundPosition = 기둥이 박히는 땅 위 점, pointTo = 화살표가 가리킬 곳 (높이는 무시).
    /// 기둥은 단단한 물체(충돌체 있음), 판자·장식은 기둥에 붙어 있어 따로 충돌체가 없다.
    /// </summary>
    public static Transform Build(Transform parent, string name, Vector3 groundPosition, Vector3 pointTo, TestMapMaterials materials)
    {
        Transform root = new GameObject(name).transform;
        root.SetParent(parent, false);
        Vector3 toTarget = pointTo - groundPosition;
        toTarget.y = 0f;
        // 판자의 로컬 +X(뾰족한 끝)가 목적지를 보게 돌린다
        Quaternion facing = toTarget.sqrMagnitude > 0.01f ? Quaternion.FromToRotation(Vector3.right, toTarget.normalized) : Quaternion.identity;
        root.SetPositionAndRotation(groundPosition, facing);

        // 기둥: 땅속 0.3m부터. 사람이 부딪히는 단단한 물체라 캡슐 충돌체를 단다.
        Mesh postMesh = RegionMeshKit.Cylinder(0.065f, 0.055f, PostHeight + 0.3f, 8);
        GameObject post = NatureDecorator.CreateMeshObject("Post", root, postMesh, materials.bark,
            new Vector3(0f, -0.3f, 0f), Quaternion.Euler(0f, 0f, 2f), Vector3.one, local: true);
        CapsuleCollider postCollider = post.AddComponent<CapsuleCollider>();
        postCollider.radius = 0.08f;
        postCollider.height = PostHeight + 0.3f;
        postCollider.center = new Vector3(0f, (PostHeight + 0.3f) * 0.5f, 0f);

        // 기둥 밑을 괸 돌 세 개 (땅에 박힌 접지 표시)
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        for (int i = 0; i < 3; i++)
        {
            float angle = (i * 120f + 15f) * Mathf.Deg2Rad;
            NatureDecorator.CreateMeshObject("PostStone", root, stone, materials.boulder,
                new Vector3(Mathf.Cos(angle) * 0.17f, 0.03f, Mathf.Sin(angle) * 0.17f), Quaternion.Euler(0f, i * 70f, 0f),
                new Vector3(0.15f, 0.1f, 0.13f), local: true);
        }

        // 화살표 판자: 기둥 옆면(+Z 쪽)에 못 박혀 있고, 뾰족한 끝이 목적지 쪽 (+X). 기둥을 뚫지 않게 기둥 반지름만큼 띄운다.
        Vector3 boardCenter = new Vector3(0.36f, BoardHeightOnPost, 0.068f + BoardThickness * 0.5f);
        Quaternion boardTilt = Quaternion.Euler(0f, 0f, -3f); // 세월에 살짝 처졌다
        GameObject board = NatureDecorator.CreateMeshObject("ArrowBoard", root, GetArrowBoard(), materials.plankLight,
            boardCenter, boardTilt, Vector3.one, local: true);

        // 양면에 지져 새긴 텐트 그림 (어두운 색, 판자 면보다 아주 조금 위). 텐트 = 다음 야영지.
        Mesh tent = GetTentIcon();
        for (int side = -1; side <= 1; side += 2)
        {
            float z = side * (BoardThickness * 0.5f + 0.002f);
            NatureDecorator.CreateMeshObject("TentIcon", board.transform, tent, materials.plankDark,
                new Vector3(-0.08f, -0.005f, z), Quaternion.identity, Vector3.one, local: true);
            // 못 머리 두 개 (기둥 쪽 끝)
            Mesh nail = RegionMeshKit.Cylinder(0.012f, 0.012f, 0.006f, 6);
            for (int k = -1; k <= 1; k += 2)
            {
                NatureDecorator.CreateMeshObject("NailHead", board.transform, nail, materials.plankDark,
                    new Vector3(-0.33f, k * 0.05f, z), Quaternion.Euler(side * 90f, 0f, 0f), Vector3.one, local: true);
            }
        }

        // 판자를 기둥에 한 번 더 묶은 밧줄 (못만으로는 흔들려서)
        Mesh lash = ProceduralMeshLibrary.GetTorus("Torus_SignLash", 0.12f, 0.014f, 14, 6);
        NatureDecorator.CreateMeshObject("Lashing", root, lash, materials.rope,
            new Vector3(0f, BoardHeightOnPost - 0.07f, 0.045f), Quaternion.Euler(0f, 0f, 8f), Vector3.one, local: true);

        NatureDecorator.MarkStatic(root.gameObject);
        return root;
    }

    // 끝이 뾰족한 판자 (가로 0.87m, 세로 0.22m, 두께 4.5cm). 기준점 = 판자 가운데, 뾰족한 끝 = +X.
    private static Mesh GetArrowBoard()
    {
        Vector2[] outline =
        {
            new Vector2(-0.42f, -0.11f), new Vector2(0.29f, -0.11f), new Vector2(0.45f, 0f),
            new Vector2(0.29f, 0.11f), new Vector2(-0.42f, 0.11f),
        };
        return ExtrudeConvex("Sign_ArrowBoard", outline, BoardThickness);
    }

    // 텐트 그림: 세모 하나 (폭 0.2m, 높이 0.16m). 아주 얇은 판이라 판자 면 위에 그려진 것처럼 보인다.
    private static Mesh GetTentIcon()
    {
        Vector2[] outline = { new Vector2(-0.1f, -0.075f), new Vector2(0.1f, -0.075f), new Vector2(0f, 0.085f) };
        return ExtrudeConvex("Sign_TentIcon", outline, 0.003f);
    }

    /// <summary>
    /// 볼록한 다각형(outline, 반시계 방향)을 두께만큼 Z로 늘린 기둥 메시. 면마다 점을 따로 둬서
    /// 법선이 0이 되지 않고 모서리가 각져 보인다 (CLAUDE.md 11번: 직접 만든 메시는 법선이 0이 되지 않게).
    /// </summary>
    internal static Mesh ExtrudeConvex(string name, Vector2[] outline, float thickness)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        float half = thickness * 0.5f;
        int n = outline.Length;

        // 앞면(-Z를 본다)과 뒷면(+Z를 본다): 0번 점에서 부채꼴로 나눈다 (볼록하니 이것으로 충분하다)
        for (int face = 0; face < 2; face++)
        {
            float z = face == 0 ? -half : half;
            int start = vertices.Count;
            for (int i = 0; i < n; i++)
            {
                vertices.Add(new Vector3(outline[i].x, outline[i].y, z));
                uvs.Add(outline[i]);
            }
            for (int i = 1; i < n - 1; i++)
            {
                // 유니티는 보는 쪽에서 시계 방향이 앞면 (외적 (b-a)x(c-a)가 보는 쪽을 향한다).
                // outline이 반시계(x→y)이면 (start, i, i+1)의 외적은 +Z를 향한다. 그러니 -Z 면(face 0)은 순서를 뒤집고,
                // +Z 면(face 1)이 그대로다. (예전엔 반대로 적어 판자가 안쪽 면만 그려졌다.)
                if (face == 0)
                {
                    triangles.Add(start); triangles.Add(start + i + 1); triangles.Add(start + i);
                }
                else
                {
                    triangles.Add(start); triangles.Add(start + i); triangles.Add(start + i + 1);
                }
            }
        }
        // 옆면: 변마다 사각형 하나
        for (int i = 0; i < n; i++)
        {
            Vector2 a = outline[i];
            Vector2 b = outline[(i + 1) % n];
            int start = vertices.Count;
            vertices.Add(new Vector3(a.x, a.y, -half));
            vertices.Add(new Vector3(b.x, b.y, -half));
            vertices.Add(new Vector3(b.x, b.y, half));
            vertices.Add(new Vector3(a.x, a.y, half));
            float length = Vector2.Distance(a, b);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(length, 0f));
            uvs.Add(new Vector2(length, thickness));
            uvs.Add(new Vector2(0f, thickness));
            // 반시계 outline의 변 a→b에서 (a, b', a')의 외적이 바깥을 향한다 (안쪽을 향하던 예전 순서를 뒤집었다)
            triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
            triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
        }

        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return EditorAssetUtility.SaveOrLoadMesh(ProceduralMeshLibrary.MeshFolder, mesh);
    }
}
