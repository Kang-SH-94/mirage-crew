// =============================================================================
// DistantLandBuilder.cs  (에디터 전용)
// 역할: 맵 밖 먼 땅(능선, 언덕, 먼 산)을 거친 메시 한 장으로 만든다. 밟을 수 없는 배경이다.
//       예전엔 맵 경계 언덕 뒤가 바로 하늘이라 "벽으로 둘러싼 실험장"처럼 보였다 (테스트 지적).
//       이제 경계 언덕 너머로 땅이 이어지고, 멀수록 높아지는 산줄기가 보인다.
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder가 지형을 만든 뒤 부른다.
//
// 성능: 점 간격 5m, 한 변 300m → 점 3,700개 남짓, 그리기 2번(풀·바위). 충돌체 없음, 그림자 만들지 않음.
//       (먼 배경 그림자는 그림자 거리 밖이라 계산해도 보이지 않는다)
// =============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class DistantLandBuilder
{
    private const string MeshFolder = "Assets/_Project/Art/Meshes/Generated";
    private const float HalfSize = 150f;   // 맵 가운데에서 먼 땅 끝까지 (미터)
    private const float Step = 5f;         // 점 간격 (멀리 있어서 거칠어도 된다)
    private const float SteepNormalY = 0.75f; // 이보다 가파르면 바위색

    public static GameObject Build(Transform parent, Material grass, Material rock)
    {
        int count = Mathf.RoundToInt(HalfSize * 2f / Step);
        int perSide = count + 1;
        Vector3[] vertices = new Vector3[perSide * perSide];
        Vector2[] uvs = new Vector2[vertices.Length];
        for (int z = 0; z < perSide; z++)
        {
            for (int x = 0; x < perSide; x++)
            {
                float wx = -HalfSize + x * Step;
                float wz = -HalfSize + z * Step;
                int i = z * perSide + x;
                float height = TestMapLayout.GetDistantHeight(wx, wz);
                // 바깥 끝 30m는 지평선 아래로 내려간다 (치마처럼). 끝이 칼로 자른 단면으로 보이지 않고 안개 속으로 가라앉는다.
                float rim = Mathf.Max(Mathf.Abs(wx), Mathf.Abs(wz));
                float skirt = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HalfSize - 30f, HalfSize, rim));
                height = Mathf.Lerp(height, -40f, skirt);
                vertices[i] = new Vector3(wx, height, wz);
                uvs[i] = new Vector2(wx, wz) * 0.05f; // 20m마다 반복 (멀리서 보면 결이 너무 잘게 보이지 않게)
            }
        }

        // 맵 안쪽(경계에서 5m 안)은 칸을 만들지 않는다. 맵 지형 아래에 겹쳐 그릴 필요가 없다.
        float inner = TestMapLayout.MapHalfSize - Step;
        List<int> grassTriangles = new List<int>();
        List<int> rockTriangles = new List<int>();
        for (int z = 0; z < count; z++)
        {
            for (int x = 0; x < count; x++)
            {
                float cx = -HalfSize + (x + 0.5f) * Step;
                float cz = -HalfSize + (z + 0.5f) * Step;
                if (Mathf.Abs(cx) < inner && Mathf.Abs(cz) < inner)
                {
                    continue;
                }
                int i00 = z * perSide + x;
                int i10 = i00 + 1;
                int i01 = i00 + perSide;
                int i11 = i01 + 1;
                AddTriangle(vertices, i00, i11, i10, grassTriangles, rockTriangles);
                AddTriangle(vertices, i00, i01, i11, grassTriangles, rockTriangles);
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = "Terrain_DistantLand";
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(grassTriangles, 0);
        mesh.SetTriangles(rockTriangles, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        mesh = EditorAssetUtility.SaveOrLoadMesh(MeshFolder, mesh);

        GameObject land = new GameObject("DistantLand");
        land.transform.SetParent(parent, false);
        land.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = land.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = new[] { grass, rock };
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        GameObjectUtility.SetStaticEditorFlags(land, StaticEditorFlags.BatchingStatic);
        return land;
    }

    private static void AddTriangle(Vector3[] v, int a, int b, int c, List<int> grass, List<int> rock)
    {
        Vector3 normal = Vector3.Cross(v[b] - v[a], v[c] - v[a]).normalized;
        List<int> target = normal.y < SteepNormalY ? rock : grass;
        target.Add(a);
        target.Add(b);
        target.Add(c);
    }
}
