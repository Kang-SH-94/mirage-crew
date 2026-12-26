// =============================================================================
// GimmickVisibilityCheck.cs  (에디터 전용)
// 역할: 맵을 만든 뒤, 기믹의 "무엇을 할지 보여 주는 모양"(매듭 울타리의 큰 매듭 등)이 땅·암벽·바위 속에 묻혀
//       안 보이는 곳이 없는지 검사한다. Console(콘솔)에 "[기믹 점검] 땅·벽에 묻힌 매듭 0곳"이 나와야 테스트로 넘긴다.
// 붙이는 곳: 어디에도 붙이지 않는다. 맵 만들기 도구(ExpeditionMapBuilder 등)가 마지막에 부른다.
//
// 왜: 매듭 울타리 모양을 크게 고쳤는데도(PR 67) 캠프 출구 문은 폭이 길보다 넓어 매듭 쪽 기둥이 암벽 비탈 속에 묻혔다.
//     모양을 만드는 코드만 고치고, 그 모양이 실제 놓인 자리에서 보이는지는 아무도 확인하지 않아 같은 지적이 다시 나왔다 (2026-12-13).
// 방법: 매듭 자리에 작은 공(반지름 0.18m)을 놓고 겹치는 단단한 충돌체를 찾는다. 울타리 자신의 충돌체는 뺀다.
// =============================================================================
using UnityEngine;

public static class GimmickVisibilityCheck
{
    private const float ProbeRadius = 0.18f; // 매듭 덩어리 크기쯤

    /// <summary>root 아래 모든 매듭 울타리의 매듭이 묻혔는지 검사하고, 묻힌 곳 수를 돌려준다.</summary>
    public static int Run(Transform root)
    {
        Physics.SyncTransforms(); // 방금 만든 지형·바위 충돌체를 겹침 검사에 반영
        int buried = 0;
        KnotFence[] fences = root.GetComponentsInChildren<KnotFence>(true);
        for (int i = 0; i < fences.Length; i++)
        {
            Transform knot = new UnityEditor.SerializedObject(fences[i]).FindProperty("knotVisual").objectReferenceValue as Transform;
            if (knot == null)
            {
                continue;
            }
            Transform fenceRoot = fences[i].transform.parent != null ? fences[i].transform.parent : fences[i].transform;
            string blocker = FindBlocker(knot.position, fenceRoot);
            if (blocker != null)
            {
                buried++;
                Debug.LogWarning("[기믹 점검] " + fenceRoot.name + "의 매듭이 " + blocker + " 속에 묻혀 안 보입니다 (위치 " + knot.position + ")", fences[i]);
            }
        }
        Debug.Log("[기믹 점검] 땅·벽에 묻힌 매듭 " + buried + "곳 (울타리 " + fences.Length + "개 검사)");
        return buried;
    }

    // 매듭을 덮은 물체 이름 (없으면 null).
    // 1) 작은 공과 겹치는 단단한 충돌체 (바위·벽 겉면에 걸친 경우)
    // 2) 매듭 3m 위에서 아래로 쏜 광선이 매듭보다 높은 곳에서 지형에 맞음 (땅속에 완전히 묻힌 경우: 공이 지형 겉면에 안 닿는다)
    private static string FindBlocker(Vector3 position, Transform fenceRoot)
    {
        Collider[] hits = Physics.OverlapSphere(position, ProbeRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int h = 0; h < hits.Length; h++)
        {
            if (!hits[h].transform.IsChildOf(fenceRoot))
            {
                return hits[h].name; // 울타리 자기 몸(막는 상자, 기둥)은 빼고
            }
        }
        RaycastHit[] down = Physics.RaycastAll(position + Vector3.up * 3f, Vector3.down, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int h = 0; h < down.Length; h++)
        {
            if (!down[h].transform.IsChildOf(fenceRoot) && down[h].normal.y > 0.3f && down[h].point.y > position.y)
            {
                return down[h].collider.name; // 매듭 위를 덮은 땅 (위를 보는 면)
            }
        }
        return null;
    }
}
