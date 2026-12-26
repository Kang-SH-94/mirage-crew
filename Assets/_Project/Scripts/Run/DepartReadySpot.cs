// =============================================================================
// DepartReadySpot.cs
// 역할: 캠프 깃발에서 E를 눌러 "출발 준비"를 하는 자리. 한 번 더 누르면 "준비 취소".
//       캠프 안 모두가 준비하면 RunDirector가 바로 출발시킨다 (10초 기다리기 대신, 2026-12-13 사용자 요청).
// 붙이는 곳: 각 캠프의 원정대 깃발(CrewFlag) 오브젝트 (원정 맵 빌더가 붙인다). 그 캠프의 모이는 곳(RunWaypoint)과 연결한다.
//
// 여럿이 할 때만 안내가 뜬다. 혼자 하기는 캠프에 도착하면 바로 출발하므로 준비할 일이 없다.
// 이 스크립트는 판정하지 않는다. "준비했어요"를 RunDirector에 부탁만 하고, 방장(혼자면 이 PC)이 센다 (CLAUDE.md 7번).
// 깃대를 한 손으로 툭 잡는 짧은 동작을 넣어, 뒤에서 봐도 "깃발에서 뭔가 했다"가 보이게 한다 (CLAUDE.md 11번).
// =============================================================================
using UnityEngine;

public class DepartReadySpot : Interactable
{
    [SerializeField, Tooltip("이 깃발이 속한 캠프(모이는 곳). 이 캠프가 지금 목표일 때만 준비할 수 있다")]
    private RunWaypoint waypoint;

    [SerializeField, Tooltip("판 진행. 비우면 시작할 때 씬에서 한 번 찾는다")]
    private RunDirector director;

    [SerializeField, Tooltip("손이 닿는 깃대 자리. 비우면 깃발 밑동에서 1.3m 위")]
    private Transform grip;

    [SerializeField, Tooltip("깃대를 잡는 동작 시간 (초). 짧게 해서 기다리는 느낌이 없게")]
    private float gripSeconds = 0.35f;

    // 번역표 키 (오타를 한곳에서만 고치도록 상수로 둔다)
    private const string ReadyKey = "interact.departReady";     // "[{0}] 출발 준비"
    private const string UnreadyKey = "interact.departUnready"; // "[{0}] 준비 취소"

    private PlayerInteractor actor;
    private float actionTime;

    private void Awake()
    {
        if (director == null)
        {
            director = FindAnyObjectByType<RunDirector>(); // 시작할 때 한 번만 찾는다
        }
        enabled = false; // 동작하는 동안에만 Update를 돌린다
    }

    public override string GetPromptKey(PlayerInteractor who)
    {
        return director != null && director.IsLocalReady ? UnreadyKey : ReadyKey;
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        // 무거운 유물을 들고 있으면 손이 비지 않는다
        return director != null && who.CarriedRelic == null && director.CanLocalReadyAt(waypoint);
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        // 누르는 순간 바로 준비를 바꾼다 (동작은 보여 주기만 한다. 동작이 끊겨도 준비는 그대로)
        director.LocalToggleReady(waypoint);

        actor = who;
        actionTime = 0f;
        enabled = true;
        Vector3 target = GripPosition;
        who.BeginAction(false, Vector3.zero, target);
        if (who.Pose != null)
        {
            who.Pose.SetPose(ActionPoseKind.OneHandReach, grip != null ? grip : transform);
        }
    }

    private Vector3 GripPosition => grip != null ? grip.position : transform.position + Vector3.up * 1.3f;

    private void Update()
    {
        actionTime += Time.deltaTime;
        if (actionTime >= gripSeconds)
        {
            EndAction();
        }
    }

    public override void Interrupt(PlayerInteractor who)
    {
        EndAction();
    }

    private void EndAction()
    {
        enabled = false;
        if (actor == null)
        {
            return;
        }
        if (actor.Pose != null)
        {
            actor.Pose.ClearPose();
        }
        PlayerInteractor who = actor;
        actor = null;
        who.FinishInteraction(this);
    }
}
