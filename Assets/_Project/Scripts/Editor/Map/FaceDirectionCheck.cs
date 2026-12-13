// =============================================================================
// FaceDirectionCheck.cs  (에디터 전용)
// 역할: 맵을 다 만든 뒤, 보이는 소품 메시의 삼각형 앞면이 바깥을 보는지 검사한다 ("투명한 오크통", "뚫려 보이는 종유석" 방지).
//       뒤집힌 메시를 찾으면 Console(콘솔)에 메시 이름과 예시 물체를 경고로 찍는다. 계산은 MeshFacingMath(엔진 없는 계산)가 한다.
// 붙이는 곳: 어디에도 붙이지 않는다. 맵을 만드는 빌더가 MeshHoleCheck 바로 뒤에서 FaceDirectionCheck.Run(world)을 부른다.
//
// 왜 필요한가: 유니티는 뒷면을 그리지 않는다. 점 순서가 거꾸로인 메시는 속이 빈 것처럼 투명하게 보인다.
//   구멍 검사(MeshHoleCheck)는 "열린 가장자리"만 세므로 통째로 뒤집힌 닫힌 메시를 놓쳤다.
//
// 건너뛰는 것 (일부러 안쪽을 보거나 양면인 것):
//   - 양면으로 그리는 머티리얼(_Cull = Off), 지형·물·하늘·먼 땅
//   - 큰 메시(한 변 8m 초과): 동굴 굴·방은 일부러 안쪽에서 본다
//   - 삼각형 6000개 초과: 검사가 느리다 (소품은 이보다 작다)
// 같은 메시는 한 번만 검사한다. 맵을 만들 때 한 번만 돌고 게임 중에는 돌지 않는다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class FaceDirectionCheck
{
    private const float MaxMeshSize = 8f;          // 이보다 큰 메시는 안쪽에서 보는 지형·방으로 본다
    private const int MaxTriangles = 6000;
    private const int SampleTriangles = 60;        // 메시마다 고르는 삼각형 수
    private const float InvertedLimit = 0.5f;      // 이 비율을 넘게 안쪽을 보면 뒤집힌 메시로 본다

    private static readonly string[] SkipWords = { "Terrain", "Water", "Sky", "DistantLand", "Cave", "Tunnel", "Ground" };

    /// <summary>world 아래 소품 메시를 검사하고, 뒤집힌 메시 종류 수를 돌려준다.</summary>
    public static int Run(Transform world)
    {
        Dictionary<Mesh, float> fractionByMesh = new Dictionary<Mesh, float>();
        Dictionary<Mesh, string> example = new Dictionary<Mesh, string>();
        MeshFilter[] filters = world.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < filters.Length; i++)
        {
            Mesh mesh = filters[i].sharedMesh;
            if (mesh == null || fractionByMesh.ContainsKey(mesh) || ShouldSkip(filters[i], mesh))
            {
                continue;
            }
            fractionByMesh[mesh] = MeasureInvertedFraction(mesh);
            example[mesh] = filters[i].transform.parent != null ? filters[i].transform.parent.name + "/" + filters[i].name : filters[i].name;
        }

        int bad = 0;
        foreach (KeyValuePair<Mesh, float> pair in fractionByMesh)
        {
            if (pair.Value <= InvertedLimit)
            {
                continue;
            }
            bad++;
            Debug.LogWarning("[면 방향 검사] " + pair.Key.name + ": 앞면이 안쪽을 본다 (" + Mathf.RoundToInt(pair.Value * 100f)
                + "%) → 투명하게 보인다. 메시 만드는 코드의 점 순서를 뒤집어 주세요 (예: " + example[pair.Key] + ")");
        }
        Debug.Log("[면 방향 검사] 메시 " + fractionByMesh.Count + "종 검사, 뒤집힌 메시 " + bad + "종");
        return bad;
    }

    private static bool ShouldSkip(MeshFilter filter, Mesh mesh)
    {
        MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
        if (renderer == null || !renderer.enabled)
        {
            return true;
        }
        Material material = renderer.sharedMaterial;
        if (material != null && material.HasProperty("_Cull") && material.GetFloat("_Cull") < 0.5f)
        {
            return true; // 양면 머티리얼
        }
        Vector3 size = mesh.bounds.size;
        if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > MaxMeshSize)
        {
            return true;
        }
        for (int i = 0; i < SkipWords.Length; i++)
        {
            if (mesh.name.Contains(SkipWords[i]) || filter.name.Contains(SkipWords[i]))
            {
                return true;
            }
        }
        int triangleCount = 0;
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            triangleCount += (int)(mesh.GetIndexCount(sub) / 3);
        }
        return triangleCount == 0 || triangleCount > MaxTriangles;
    }

    private static float MeasureInvertedFraction(Mesh mesh)
    {
        Vector3[] vertices = mesh.vertices;
        float[] positions = new float[vertices.Length * 3];
        for (int i = 0; i < vertices.Length; i++)
        {
            positions[i * 3] = vertices[i].x;
            positions[i * 3 + 1] = vertices[i].y;
            positions[i * 3 + 2] = vertices[i].z;
        }
        // 서브메시를 한 목록으로 합친다 (다른 머티리얼로 칠한 부분도 같은 덩어리다)
        List<int> all = new List<int>();
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            all.AddRange(mesh.GetTriangles(sub));
        }
        return MeshFacingMath.InvertedFraction(positions, all.ToArray(), SampleTriangles);
    }
}
