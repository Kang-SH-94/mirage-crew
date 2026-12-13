// =============================================================================
// FoliageSupportCheck.cs  (에디터 전용)
// 역할: 맵을 다 만든 뒤, 나무의 잎 덩어리(Leaves_*, Needles_*)가 같은 나무의 줄기·가지에 이어져 있는지 검사한다.
//       줄기·가지와 닿지 않는 잎 덩어리는 "허공에 뜬 풀덩이"다. 찾으면 Console(콘솔)에 나무 이름을 경고로 찍는다.
// 붙이는 곳: 어디에도 붙이지 않는다. 맵을 만드는 빌더가 FloatingObjectCheck.Run 바로 뒤에서 FoliageSupportCheck.Run(world)을 부른다.
//
// 왜 필요한가: 떠 있는 물체 검사(FloatingObjectCheck)는 땅 가까이 내려 앉히는 검사라, 일부러 높이 달린 잎을 땅으로 내려
//   줄기 옆에 붙여 버렸다. 잎은 그 검사에서 빼고, 대신 "가지에 닿았나"만 본다 (바운딩 상자가 줄기·가지 조각과 겹치는지).
// =============================================================================
using UnityEngine;

public static class FoliageSupportCheck
{
    private const float Tolerance = 0.05f; // 이 거리(m)만큼 벌어져도 닿은 것으로 본다

    /// <summary>world 아래 모든 나무를 보고, 줄기·가지에 이어지지 않은 잎 덩어리 수를 돌려준다.</summary>
    public static int Run(Transform world)
    {
        int trees = 0;
        int loose = 0;
        MeshRenderer[] renderers = world.GetComponentsInChildren<MeshRenderer>(false);
        for (int i = 0; i < renderers.Length; i++)
        {
            string leafName = renderers[i].name;
            if (!leafName.StartsWith("Leaves") && !leafName.StartsWith("Needles"))
            {
                continue;
            }
            Transform tree = renderers[i].transform.parent;
            if (tree == null)
            {
                continue;
            }
            trees++;
            Bounds leaf = renderers[i].bounds;
            leaf.Expand(Tolerance * 2f);
            bool supported = false;
            for (int k = 0; k < tree.childCount && !supported; k++)
            {
                Transform part = tree.GetChild(k);
                if (!part.name.StartsWith("Trunk") && !part.name.StartsWith("Branch") && !part.name.StartsWith("SnareBranch")
                    && !part.name.StartsWith("WeightFork"))
                {
                    continue;
                }
                MeshRenderer partRenderer = part.GetComponent<MeshRenderer>();
                supported = partRenderer != null && leaf.Intersects(partRenderer.bounds);
            }
            if (!supported)
            {
                loose++;
                Debug.LogWarning("[잎 받침 점검] 줄기·가지에 닿지 않은 잎: " + tree.name + "/" + renderers[i].name);
            }
        }
        Debug.Log("[잎 받침 점검] 잎 덩어리 " + trees + "개 검사, 줄기에 이어지지 않은 잎 " + loose + "곳");
        return loose;
    }
}
