// =============================================================================
// TerrainMeshBuilder.cs  (에디터 전용)
// 역할: TestMapLayout의 높이 공식으로 지형 메시(땅 한 장)를 만들고, 밟을 수 있게 MeshCollider를 붙인다.
//       삼각형마다 "풀밭 / 흙길 / 바위"를 골라 세 가지 머티리얼로 나눠 칠한다.
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder가 불러 쓴다.
//
// 왜 Unity Terrain 대신 메시를 쓰나:
//   Unity Terrain은 깊은 절벽(거의 수직인 벽)을 잘 못 만들고, 기본 설정 그대로면 용량과 그리기 비용이 크다.
//   80m 맵 하나는 점 2.6만 개짜리 메시 한 장이면 충분하고, 그리기 호출도 3번(머티리얼 3개)뿐이다.
//
// 칠하는 규칙 (CLAUDE.md 11번: 지형 논리):
//   - 가파른 곳(절벽), 협곡 아래, 구덩이 함정 안은 바위. 절벽과 협곡 바닥에는 풀을 칠하지 않는다.
//   - 길 위는 흙.
//   - 나머지 평평한 곳은 풀밭.
// =============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class TerrainMeshBuilder
{
    private const string MeshFolder = "Assets/_Project/Art/Meshes/Generated";

    // 이 값보다 표면이 기울면(법선의 위쪽 성분이 작으면) 바위로 칠한다. 0.8 ≒ 37도
    private const float SteepNormalY = 0.8f;
    // 이 높이보다 낮으면 협곡 안이므로 바위로 칠한다
    private const float ChasmRockHeight = -2.5f;

    /// <summary>
    /// 지형 오브젝트를 만든다. grass, path, rock 머티리얼 순서로 메시의 세 부분(서브메시)을 칠한다.
    /// </summary>
    public static GameObject Build(Transform parent, Material grass, Material path, Material rock)
    {
        Mesh mesh = CreateMesh();

        GameObject terrain = new GameObject("Terrain");
        terrain.transform.SetParent(parent, false);
        terrain.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = terrain.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = new[] { grass, path, rock };

        // 밟고 서기 위한 충돌체. 메시와 같은 모양을 쓴다.
        MeshCollider collider = terrain.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;

        GameObjectUtility.SetStaticEditorFlags(terrain, StaticEditorFlags.BatchingStatic);
        return terrain;
    }

    private static Mesh CreateMesh()
    {
        int count = TestMapLayout.GridCount;   // 칸 수 (한 변)
        int pointsPerSide = count + 1;         // 점 수 (한 변)

        // 1) 점 높이 계산
        Vector3[] vertices = new Vector3[pointsPerSide * pointsPerSide];
        Vector2[] uvs = new Vector2[vertices.Length];
        for (int z = 0; z < pointsPerSide; z++)
        {
            for (int x = 0; x < pointsPerSide; x++)
            {
                float worldX = TestMapLayout.GridToWorld(x);
                float worldZ = TestMapLayout.GridToWorld(z);
                int index = z * pointsPerSide + x;
                vertices[index] = new Vector3(worldX, TestMapLayout.GetRawHeight(worldX, worldZ), worldZ);
                // 결 무늬 텍스처가 4m마다 한 번 반복되게
                uvs[index] = new Vector2(worldX, worldZ) * 0.25f;
            }
        }

        // 2) 칸마다 삼각형 2개를 만들고, 삼각형마다 풀/흙/바위 중 하나에 넣는다.
        //    대각선 방향은 TestMapLayout.GetSurfaceHeight와 같아야 물건이 땅에 정확히 놓인다: (0,0)-(1,1)
        List<int> grassTriangles = new List<int>();
        List<int> pathTriangles = new List<int>();
        List<int> rockTriangles = new List<int>();
        for (int z = 0; z < count; z++)
        {
            for (int x = 0; x < count; x++)
            {
                int i00 = z * pointsPerSide + x;
                int i10 = i00 + 1;
                int i01 = i00 + pointsPerSide;
                int i11 = i01 + 1;

                // 위에서 봤을 때 시계 방향으로 넣어야 앞면이 위를 본다 (Unity 규칙).
                AddClassifiedTriangle(vertices, i00, i11, i10, grassTriangles, pathTriangles, rockTriangles);
                AddClassifiedTriangle(vertices, i00, i01, i11, grassTriangles, pathTriangles, rockTriangles);
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = "Terrain_TestMap";
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.subMeshCount = 3;
        mesh.SetTriangles(grassTriangles, 0);
        mesh.SetTriangles(pathTriangles, 1);
        mesh.SetTriangles(rockTriangles, 2);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return EditorAssetUtility.SaveOrLoadMesh(MeshFolder, mesh);
    }

    private static void AddClassifiedTriangle(Vector3[] vertices, int a, int b, int c,
        List<int> grass, List<int> path, List<int> rock)
    {
        Vector3 pa = vertices[a];
        Vector3 pb = vertices[b];
        Vector3 pc = vertices[c];
        Vector3 normal = Vector3.Cross(pb - pa, pc - pa).normalized;
        Vector3 center = (pa + pb + pc) / 3f;

        List<int> target;
        // 구덩이 안쪽도 바위·어두운 흙으로 칠한다 (CLAUDE.md 11번: 깊은 곳은 바위와 어둠으로)
        bool isInsidePit = TestMapLayout.GetPitDepth(center.x, center.z) > 0.25f;
        if (normal.y < SteepNormalY || center.y < ChasmRockHeight || isInsidePit)
        {
            target = rock;
        }
        else if (TestMapLayout.DistanceFromPath(center.x, center.z) < TestMapLayout.PathHalfWidth)
        {
            target = path;
        }
        else
        {
            target = grass;
        }

        target.Add(a);
        target.Add(b);
        target.Add(c);
    }
}
