// =============================================================================
// PlacementCheck.cs  (에디터 전용)
// 역할: 맵을 다 만든 뒤, 줍는 보물(진짜·환각 후보 자리)이 단단한 물체(바위, 상자, 구조물) 속에 묻혀 있지 않은지 확인한다.
//       묻혀 있으면 가까운 빈 땅(0.6~1.8m 둘레)으로 옮기고 Console(콘솔)에 알린다. 옮길 곳이 없으면 경고한다.
// 붙이는 곳: 어디에도 붙이지 않는다. ExpeditionMapBuilder가 맵 만들기 끝에 부른다.
//
// 왜 필요한가 (테스트 지적: "아이템이 돌이랑 겹쳐져 있어"):
//   보물 자리는 숫자로 적어 두는데, 나중에 바위·울타리·덤불 위치가 바뀌면 보물이 그 속에 묻힐 수 있다.
//   사람이 매번 눈으로 찾지 않아도 만들 때마다 물리 검사로 걸러 낸다 (CLAUDE.md 11번).
//
// 방법: 보물 발밑 0.22m 위에 작은 공(반지름 0.12m)을 놓고 겹치는 단단한 충돌체가 있는지 본다.
//       트리거(닿는 범위, 사다리 구역 등)와 보물 자신의 충돌체(원석이 박힌 바위)는 무시한다.
// 성능: 에디터에서 맵을 만들 때 한 번만 돈다. 게임 실행 중에는 쓰지 않는다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class PlacementCheck
{
    private const float ProbeHeight = 0.22f;  // 발밑에서 검사 공 가운데까지 (땅 자체에는 닿지 않는 높이)
    private const float ProbeRadius = 0.12f;  // 줍는 물건 크기 정도
    private const float MaxStepChange = 0.6f; // 옮긴 자리의 땅 높이가 이보다 크게 다르면 쓰지 않는다 (절벽 위·아래로 튀지 않게)
    private static readonly float[] SearchRadii = { 0.6f, 0.9f, 1.3f, 1.8f };
    private static readonly Collider[] overlapBuffer = new Collider[16];
    private static readonly RaycastHit[] rayBuffer = new RaycastHit[16];

    /// <summary>목록의 물건을 모두 확인한다. 옮긴 개수를 돌려준다.</summary>
    public static int SettleAll(IList<Transform> items)
    {
        Physics.SyncTransforms(); // 방금 만든 물체의 위치를 물리 검사에 반영한다 (에디터에서는 자동으로 안 될 수 있다)
        int moved = 0;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] != null && Settle(items[i]))
            {
                moved++;
            }
        }
        return moved;
    }

    // 하나를 확인하고, 묻혀 있으면 둘레 8방향 × 4거리 중 처음 찾은 빈 땅으로 옮긴다.
    private static bool Settle(Transform item)
    {
        Vector3 start = item.position;
        if (IsFree(start, item))
        {
            return false;
        }
        for (int r = 0; r < SearchRadii.Length; r++)
        {
            for (int a = 0; a < 8; a++)
            {
                float angle = a * 45f * Mathf.Deg2Rad;
                Vector3 candidate = start + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * SearchRadii[r];
                if (FindGround(candidate, item, out Vector3 ground) && Mathf.Abs(ground.y - start.y) < MaxStepChange && IsFree(ground, item))
                {
                    item.position = ground;
                    Physics.SyncTransforms();
                    Debug.Log("[PlacementCheck] " + item.name + "이(가) 단단한 물체 속이라 " + SearchRadii[r] + "m 옆 빈 땅으로 옮겼습니다.");
                    return true;
                }
            }
        }
        Debug.LogWarning("[PlacementCheck] " + item.name + " 자리가 단단한 물체 속인데 둘레에 빈 땅이 없습니다. 자리 숫자를 고쳐 주세요: " + start);
        return false;
    }

    // 발밑 바로 위 작은 공이 단단한 충돌체(트리거 아님, 이 물건 자신 아님)와 겹치지 않으면 빈 자리다.
    private static bool IsFree(Vector3 foot, Transform item)
    {
        int count = Physics.OverlapSphereNonAlloc(foot + Vector3.up * ProbeHeight, ProbeRadius, overlapBuffer,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (!overlapBuffer[i].transform.IsChildOf(item))
            {
                return false;
            }
        }
        return true;
    }

    // 위에서 아래로 광선을 쏴서 처음 닿는 "밟을 수 있는 면"(위를 보는 면)을 땅으로 쓴다.
    private static bool FindGround(Vector3 around, Transform item, out Vector3 ground)
    {
        ground = around;
        int count = Physics.RaycastNonAlloc(around + Vector3.up * 3f, Vector3.down, rayBuffer, 6f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = rayBuffer[i];
            if (hit.transform.IsChildOf(item) || hit.distance >= nearest)
            {
                continue;
            }
            nearest = hit.distance;
            ground = hit.point;
            found = hit.normal.y > 0.7f; // 가장 위에 닿은 면이 비탈·바위 옆면이면 쓰지 않는다
        }
        return found;
    }
}
