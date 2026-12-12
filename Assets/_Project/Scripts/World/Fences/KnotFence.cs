// =============================================================================
// KnotFence.cs
// 역할: 밧줄 매듭으로 묶인 나무 울타리 문. E를 길게 눌러(약 2.5초) 매듭을 풀면 문이 젖혀 열린다.
//       캠프 출구 문으로 쓸 때는 "모두 모닥불에 모여 출발 초 세기가 끝나야" 풀 수 있다 (lockedByWaypoint).
//       잠겨 있으면 다가갔을 때 어떻게 여는지 안내가 뜬다 (CLAUDE.md 11번: 막는 물체는 여는 법이 보여야 한다).
// 붙이는 곳: 울타리 문 가운데의 매듭 오브젝트 (맵 빌더가 만든다).
//
// 푸는 동안 다른 사람이 지켜 주는 장면은 몬스터가 들어오면 생긴다. 지금은 푸는 동작만 있다.
// =============================================================================
using UnityEngine;

public class KnotFence : FenceGimmick
{
    [SerializeField, Tooltip("매듭을 푸는 데 걸리는 초 (E를 누르고 있는 시간)")]
    private float untieSeconds = 2.5f;

    [SerializeField, Tooltip("캠프 출구 문이면 그 캠프(모이는 곳). 거기서 출발해야 풀 수 있다. 보통 울타리는 비워 둔다")]
    private RunWaypoint lockedByWaypoint;

    private bool IsLocked => lockedByWaypoint != null && !lockedByWaypoint.HasDeparted;

    public override bool ServerAllowsOpen => !IsOpen && !IsLocked;

    // 누르는 동안: 두 손으로 매듭을 잡고 번갈아 비틀며 당긴다
    protected override ActionPoseKind HoldPose => ActionPoseKind.UntieKnot;

    public override string GetPromptKey(PlayerInteractor who)
    {
        return IsLocked ? "interact.fenceLocked" : "interact.untie";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        // 잠겨 있어도 true: 안내 글자("모두 모이면 풀 수 있어요")를 보여 주려고. 눌러도 아무 일이 없다.
        return !IsOpen && who.CarriedRelic == null;
    }

    public override float Progress01 => Actor != null ? Mathf.Clamp01(HoldTime / untieSeconds) : -1f;

    public override void BeginInteraction(PlayerInteractor who)
    {
        if (IsLocked)
        {
            who.FinishInteraction(this);
            return;
        }
        BeginHold(who);
    }

    private void Update()
    {
        if (!TickHold(Time.deltaTime))
        {
            EndHold(); // 손을 뗐다: 처음부터 다시 풀어야 한다
            return;
        }
        if (HoldTime >= untieSeconds)
        {
            EndHold();
            Director.RequestOpen(FenceId);
        }
    }
}
