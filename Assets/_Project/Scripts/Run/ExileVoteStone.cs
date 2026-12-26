// =============================================================================
// ExileVoteStone.cs
// 역할: 야영지의 투표 돌판. 신기루 모드(4명 이상)일 때 중간 야영지에서 E를 길게 눌러 추방 투표를 열고,
//       투표 중에는 E로 "건너뛰기(아무도 쫓아내지 말자)" 한 표를 낸다.
// 붙이는 곳: 야영지의 VoteStone 오브젝트 (원정 맵 빌더가 추방 투표 만들기 도구로 붙인다).
//
// 왜 돌판인가: 캠프마다 이미 "가면 문양 + 눈금 8줄" 돌판과 조약돌 8개가 놓여 있다 (CampBuilder).
//   모양만 봐도 "여기서 뭔가 정한다"가 읽히고, 모두가 모닥불 곁에 모였을 때만 쓰게 된다.
// 3명 이하 판에서는 안내가 뜨지 않는 장식이다 (협동 기믹 규칙: 쓸 수 없는 판에서는 생기지 않은 것과 같게).
// 성능: 안내를 고를 때(0.1초마다) 거리 계산 몇 번. 누르는 동안만 Update가 돈다.
// =============================================================================
using UnityEngine;

public class ExileVoteStone : Interactable
{
    [SerializeField, Tooltip("추방 투표 서버 역할")]
    private ExileVoteAuthority authority;

    [SerializeField, Tooltip("손을 짚는 곳 (돌판 윗부분)")]
    private Transform handSpot;

    [SerializeField, Min(0.2f), Tooltip("투표를 열 때 두 손으로 돌판을 누르고 있어야 하는 시간 (초). 실수로 열지 않게")]
    private float openHoldSeconds = 1.2f;

    [SerializeField, Min(0.1f), Tooltip("건너뛰기 표를 낼 때 조약돌을 돌판에 올려놓는 시간 (초)")]
    private float skipHoldSeconds = 0.6f;

    private RunDirector director;
    private PlayerInteractor user;
    private float holdTime;
    private float holdNeeded;
    private bool skipping;

    public override float Progress01 => user != null ? Mathf.Clamp01(holdTime / holdNeeded) : -1f;

    private void Awake()
    {
        director = FindAnyObjectByType<RunDirector>();
        enabled = false; // 누르는 동안만 Update가 돈다
    }

    // 지금 이 돌판이 "목표 야영지"의 돌판이고, 투표가 있는 판인지
    private bool IsActiveHere()
    {
        if (authority == null || director == null || !authority.IsVoteModeNow
            || director.Phase == RunPhase.Finished || director.Phase == RunPhase.Failed)
        {
            return false;
        }
        // 사람마다 따로 가는 원정: 돌판이 서 있는 캠프가 투표 캠프다 (목표 캠프는 사람마다 다르다)
        if (director.IsIndividualMovement)
        {
            return ExileVoteRules.IsVoteCamp(director.CampIndexAt(transform.position), director.WaypointCount);
        }
        return ExileVoteRules.IsVoteCamp(director.TargetWaypoint, director.WaypointCount)
            && director.IsInsideTargetWaypoint(transform.position);
    }

    // 이 돌판의 야영지 번호 (한 방향 진행에서는 지금 목표 캠프)
    private int VoteCampHere()
    {
        return director.IsIndividualMovement ? director.CampIndexAt(transform.position) : director.TargetWaypoint;
    }

    public override string GetPromptKey(PlayerInteractor who)
    {
        if (authority.IsLocalExiled)
        {
            return "interact.vote.exiled";
        }
        if (authority.IsVoteOpen)
        {
            if (!authority.LocalHasVoted)
            {
                return "interact.vote.skip";
            }
            // 냈어도 닫히기 전까지 바꿀 수 있다: 건너뛰기에 냈으면 안내만, 누군가에게 냈으면 건너뛰기로 옮기기
            return authority.LocalVotedSkip ? "interact.vote.skipped" : "interact.vote.toSkip";
        }
        return authority.UsedAtWaypoint == VoteCampHere() ? "interact.vote.used" : "interact.vote.open";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        return who.CarriedRelic == null && IsActiveHere();
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        // 안내만 하는 상태(추방됨, 이미 함, 이미 냄)는 손을 대지 않고 끝낸다
        bool canOpen = !authority.IsVoteOpen && !authority.IsLocalExiled && authority.UsedAtWaypoint != VoteCampHere();
        bool canSkip = authority.CanLocalVote && !(authority.LocalHasVoted && authority.LocalVotedSkip);
        if (!canOpen && !canSkip)
        {
            who.FinishInteraction(this);
            return;
        }
        user = who;
        skipping = canSkip;
        holdTime = 0f;
        holdNeeded = skipping ? skipHoldSeconds : openHoldSeconds;
        Transform target = handSpot != null ? handSpot : transform;
        who.BeginAction(false, Vector3.zero, target.position);
        if (who.Pose != null)
        {
            // 열기 = 두 손으로 돌판을 짚는다 (뒤에서 봐도 "돌판에 뭔가 한다"가 보인다), 건너뛰기 = 한 손으로 조약돌을 올린다
            who.Pose.SetPose(skipping ? ActionPoseKind.OneHandReach : ActionPoseKind.TwoHandGrip, target);
        }
        enabled = true;
    }

    private void Update()
    {
        if (user == null)
        {
            enabled = false;
            return;
        }
        if (!user.IsInteractHeld || (skipping && !authority.CanLocalVote))
        {
            Finish(); // 손을 떼면 아무 일도 없다
            return;
        }
        holdTime += Time.deltaTime;
        if (holdTime < holdNeeded)
        {
            return;
        }
        PlayerInteractor done = user;
        bool wasSkipping = skipping;
        Finish();
        if (wasSkipping)
        {
            authority.RequestCast(0, true);
        }
        else
        {
            AudioDirector.PlaySfx(SfxNames.StoneSlide, transform.position);
            authority.RequestOpen(done.transform.position);
        }
    }

    public override void Interrupt(PlayerInteractor who)
    {
        Finish();
    }

    private void Finish()
    {
        PlayerInteractor finished = user;
        user = null;
        enabled = false;
        if (finished != null)
        {
            if (finished.Pose != null)
            {
                finished.Pose.ClearPose();
            }
            finished.FinishInteraction(this);
        }
    }
}
