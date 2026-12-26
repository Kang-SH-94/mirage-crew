// =============================================================================
// TrapPlacementCheck.cs  (에디터 전용)
// 역할: 맵을 다 만든 뒤, 놓인 모든 함정이 배치 규칙(TrapPlacementRules)에 맞는지 다시 잰다.
//       TrapGate가 바위로 길목을 만든 "뒤"의 최종 모습으로 잰다 (바위가 서 있어야 폭이 좁아져 있다).
//       Console(콘솔)에 "열린 땅 함정 0곳"이 나와야 테스트로 넘긴다 (CLAUDE.md 11번 "함정 배치").
// 붙이는 곳: 어디에도 붙이지 않는다. Wide*SceneBuilder가 맵 마무리에서 Run(world)를 부른다.
// 실내(동굴·던전)는 벽이 길목이라 재지 않는다 (함정 이름 대신 부모 이름으로 가리지 않고, 실내 빌더는 이 검사를 부르지 않는다).
// =============================================================================
using UnityEngine;

public static class TrapPlacementCheck
{
    /// <summary>world 아래 모든 함정을 재서 규칙에 안 맞는 곳을 Console에 적는다. 안 맞는 개수를 돌려준다.</summary>
    public static int Run(Transform world)
    {
        Trap[] traps = world.GetComponentsInChildren<Trap>(true);
        int open = 0;
        for (int i = 0; i < traps.Length; i++)
        {
            Trap trap = traps[i];
            Transform t = trap.transform;
            TrapSiteRole role = TrapGate.RoleOf(trap.Kind);
            Vector2? bait = TrapGate.FindNearestPickup(t.position);
            float baitDistance = bait.HasValue ? Vector2.Distance(new Vector2(t.position.x, t.position.z), bait.Value) : 999f;

            // 줄 함정·벽 창은 놓은 방향이 길 방향. 그 밖의 발판은 방향을 모르니 6방향 중 가장 좁은 폭(= 길목 방향)으로 본다.
            float width;
            if (role == TrapSiteRole.Tripwire || trap.Kind == TrapKind.SpearWall)
            {
                TrapSiteProbe.MeasureGap(t.position, t.eulerAngles.y, t, out float l, out float r);
                width = l + r;
            }
            else
            {
                width = float.MaxValue;
                for (int k = 0; k < 6; k++)
                {
                    TrapSiteProbe.MeasureGap(t.position, k * 30f, t, out float l, out float r);
                    width = Mathf.Min(width, l + r);
                }
            }
            if (role == TrapSiteRole.Tripwire && !TripwireFit.Check(t, out string wireReason))
            {
                open++;
                Debug.LogWarning("[함정 배치 검사] " + t.name + " 줄: " + wireReason);
            }
            if (!TrapPlacementRules.IsPlacementOk(role, width, baitDistance, out string reason))
            {
                open++;
                Debug.LogWarning("[함정 배치 검사] " + t.name + ": " + reason);
            }
        }
        Debug.Log("[함정 배치 검사] 열린 땅 함정 " + open + "곳 (전체 " + traps.Length + "개)");
        return open;
    }
}
