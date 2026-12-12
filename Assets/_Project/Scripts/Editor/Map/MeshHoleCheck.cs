// =============================================================================
// MeshHoleCheck.cs  (에디터 전용)
// 역할: 맵을 만든 뒤, 보이는 메시마다 "열린 가장자리(구멍)"가 있는지 센다.
//       삼각형 하나에만 쓰인 모서리 = 막히지 않은 가장자리다. 닫힌 물체(통나무, 바위, 상자)는 이 수가 0이어야 한다.
//       테스트 지적 "통나무 끝이 비어 있다": 원기둥 메시가 아랫면을 빼먹었는데 겹침 검사(OverlapCheck)는
//       물체끼리 겹침만 보고 메시 자체의 구멍은 보지 않아서 놓쳤다. 그래서 이 검사를 따로 둔다.
// 붙이는 곳: 어디에도 붙이지 않는다. ExpeditionMapBuilder가 맵을 다 만든 뒤 MeshHoleCheck.Run(world)을 부른다.
//
// 일부러 열린 메시는 건너뛴다:
//   - 양면으로 그리는 머티리얼(_Cull = Off): 풀잎, 천 등
//   - 이름이 아래 목록에 있는 것: 지형(가장자리가 맵 끝), 땅 얼룩(바닥에 붙은 판), 종유석 뿌리(천장 속에 묻힘) 등
// 같은 메시는 한 번만 검사한다 (메시 수천 개를 다 세면 느리다).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class MeshHoleCheck
{
    // 이 글자가 메시나 물체 이름에 들어 있으면 일부러 열린 메시로 보고 건너뛴다
    private static readonly string[] OpenByDesignWords =
    {
        "Terrain", "Grass", "Blob", "Stain", "Decal", "Drip_", "Chimney", "DistantLand", "Sky", "Water",
    };

    /// <summary>world 아래의 메시를 검사하고, 구멍이 있는 메시 종류 수를 돌려준다. Console에 결과를 찍는다.</summary>
    public static int Run(Transform world)
    {
        Dictionary<Mesh, int> openEdgesByMesh = new Dictionary<Mesh, int>();
        Dictionary<Mesh, string> exampleObject = new Dictionary<Mesh, string>();
        MeshFilter[] filters = world.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter filter = filters[i];
            Mesh mesh = filter.sharedMesh;
            if (mesh == null || openEdgesByMesh.ContainsKey(mesh) || IsOpenByDesign(filter))
            {
                continue;
            }
            openEdgesByMesh[mesh] = CountOpenEdges(mesh);
            exampleObject[mesh] = filter.transform.parent != null ? filter.transform.parent.name + "/" + filter.name : filter.name;
        }

        int badMeshes = 0;
        foreach (KeyValuePair<Mesh, int> pair in openEdgesByMesh)
        {
            if (pair.Value == 0)
            {
                continue;
            }
            badMeshes++;
            Debug.LogWarning("[구멍 검사] " + pair.Key.name + ": 열린 가장자리 " + pair.Value + "개 (예: " + exampleObject[pair.Key] + ")");
        }
        Debug.Log("[구멍 검사] 메시 " + openEdgesByMesh.Count + "종 검사, 구멍 있는 메시 " + badMeshes + "종");
        return badMeshes;
    }

    private static bool IsOpenByDesign(MeshFilter filter)
    {
        MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
        if (renderer == null || !renderer.enabled)
        {
            return true; // 그려지지 않는 메시는 보이지 않는다
        }
        Material material = renderer.sharedMaterial;
        if (material != null && material.HasProperty("_Cull") && material.GetFloat("_Cull") < 0.5f)
        {
            return true; // 양면으로 그리는 머티리얼: 뒤에서 봐도 비지 않는다
        }
        string meshName = filter.sharedMesh.name;
        string objectName = filter.name;
        for (int i = 0; i < OpenByDesignWords.Length; i++)
        {
            if (meshName.Contains(OpenByDesignWords[i]) || objectName.Contains(OpenByDesignWords[i]))
            {
                return true;
            }
        }
        return false;
    }

    // 삼각형 하나에만 쓰인 모서리 수. 각진 면을 위해 같은 자리에 점을 따로 둔 메시가 많아서,
    // 점 번호가 아니라 "위치"(1mm 단위로 반올림)로 모서리를 센다.
    // 양면 천처럼 앞뒤 삼각형이 같은 위치를 쓰면 가장자리가 두 번 쓰여 구멍으로 세지 않는다 (실제로도 비어 보이지 않는다).
    private static int CountOpenEdges(Mesh mesh)
    {
        Vector3[] vertices = mesh.vertices;
        int[] positionId = new int[vertices.Length];
        Dictionary<Vector3Int, int> idByPosition = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3Int key = Vector3Int.RoundToInt(vertices[i] * 1000f);
            if (!idByPosition.TryGetValue(key, out int id))
            {
                id = idByPosition.Count;
                idByPosition[key] = id;
            }
            positionId[i] = id;
        }

        Dictionary<long, int> edgeUse = new Dictionary<long, int>();
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            int[] triangles = mesh.GetTriangles(sub);
            for (int t = 0; t < triangles.Length; t += 3)
            {
                AddEdge(edgeUse, positionId[triangles[t]], positionId[triangles[t + 1]]);
                AddEdge(edgeUse, positionId[triangles[t + 1]], positionId[triangles[t + 2]]);
                AddEdge(edgeUse, positionId[triangles[t + 2]], positionId[triangles[t]]);
            }
        }

        int open = 0;
        foreach (int uses in edgeUse.Values)
        {
            if (uses == 1)
            {
                open++;
            }
        }
        return open;
    }

    // 모서리 (a, b)와 (b, a)는 같은 모서리다. 작은 번호를 앞에 두고 하나의 숫자로 묶어 센다.
    private static void AddEdge(Dictionary<long, int> edgeUse, int a, int b)
    {
        if (a == b)
        {
            return; // 점 두 개가 같은 자리(아주 가는 원뿔 끝 등): 모서리가 아니다
        }
        long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
        edgeUse.TryGetValue(key, out int count);
        edgeUse[key] = count + 1;
    }
}
