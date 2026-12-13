// =============================================================================
// TrapSiteProbe.cs  (에디터 전용)
// 역할: 함정 자리의 "열린 폭"(양옆으로 걸어갈 수 있는 거리)과 "길 방향"을 실제 맵(충돌체)에서 잰다.
//       테스트 지적(2026-12-13): 넓은 열린 땅 가운데 함정은 아무도 안 밟는다 → 놓기 전에 길목인지 숫자로 본다.
// 붙이는 곳: 어디에도 붙이지 않는다. TrapGate가 부른다. 맵을 만들 때만 돈다 (게임 중 아님).
//
// 막힌 곳으로 치는 것: 땅이 없는 곳(맵 밖), 한 걸음(0.5m)에 0.6m 넘게 솟는 가파른 곳(절벽·메사 벽·개울 둑),
//   무릎~가슴 높이를 막는 바위·나무·벽 충돌체. 풀·자갈 같은 충돌체 없는 것은 막지 않는다.
// =============================================================================
using System;
using UnityEngine;

public static class TrapSiteProbe
{
    private const float Step = 0.5f;          // 재는 걸음
    private const float MaxStepRise = 0.6f;   // 한 걸음에 이보다 솟으면 절벽
    private const float BodyRadius = 0.35f;   // 지나가려는 사람 몸 반지름

    /// <summary>
    /// pos에서 yaw 방향 기준 왼쪽(-)·오른쪽(+) 열린 거리. 막힌 곳이 없으면 ProbeReach.
    /// ignore: 이 아래 충돌체는 무시 (방금 만든 함정 모양 자신).
    /// </summary>
    public static void MeasureGap(Vector3 pos, float yaw, Transform ignore, out float left, out float right)
    {
        Physics.SyncTransforms(); // 방금 놓은 바위·벽을 반영
        Vector3 rightDir = RightOf(yaw);
        float ground = TrapGround.HeightAt(pos.x, pos.z);
        left = Reach(pos, -rightDir, ground, ignore);
        right = Reach(pos, rightDir, ground, ignore);
    }

    /// <summary>yaw(도) 방향의 오른쪽 단위 벡터. 앞은 (sin, cos).</summary>
    public static Vector3 RightOf(float yaw)
    {
        float r = yaw * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(r), 0f, -Mathf.Sin(r));
    }

    public static Vector3 ForwardOf(float yaw)
    {
        float r = yaw * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
    }

    private static float Reach(Vector3 origin, Vector3 dir, float centerGround, Transform ignore)
    {
        float previous = centerGround;
        for (float d = Step; d <= TrapPlacementRules.ProbeReach; d += Step)
        {
            Vector3 p = origin + dir * d;
            float h = TrapGround.HeightAt(p.x, p.z);
            if (Mathf.Abs(h - previous) > MaxStepRise || Mathf.Abs(h - centerGround) > 3f || IsObstacle(p, h, ignore))
            {
                return d - Step * 0.5f;
            }
            previous = h;
        }
        return TrapPlacementRules.ProbeReach;
    }

    // 땅 위 0.45~1.6m 높이에 단단한 (땅이 아닌) 충돌체가 있으면 막힌 곳
    private static bool IsObstacle(Vector3 p, float groundHeight, Transform ignore)
    {
        Collider[] hits = Physics.OverlapCapsule(new Vector3(p.x, groundHeight + 0.45f, p.z), new Vector3(p.x, groundHeight + 1.6f, p.z),
            BodyRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            if (TrapGround.IsGroundCollider(hits[i]))
            {
                continue;
            }
            if (ignore != null && hits[i].transform.IsChildOf(ignore))
            {
                continue;
            }
            return true;
        }
        return false;
    }

    /// <summary>
    /// 가장 가까운 길이 이어지는 방향(yaw, 도). 길 가운데에서 12방향으로 3m 떨어진 곳의 "길까지 거리" 합이 가장 작은 방향 = 길 방향.
    /// pathDistance: (x, z) → 가장 가까운 길 가운데까지 거리. 레이아웃 함수를 그대로 넘긴다.
    /// </summary>
    public static float PathYaw(Vector3 pos, Func<float, float, float> pathDistance)
    {
        float bestYaw = 0f;
        float best = float.MaxValue;
        for (int i = 0; i < 12; i++)
        {
            float yaw = i * 15f;
            Vector3 f = ForwardOf(yaw) * 3f;
            float sum = pathDistance(pos.x + f.x, pos.z + f.z) + pathDistance(pos.x - f.x, pos.z - f.z);
            if (sum < best)
            {
                best = sum;
                bestYaw = yaw;
            }
        }
        return bestYaw;
    }
}
