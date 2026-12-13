// =============================================================================
// ExileVoteTarget.cs
// 역할: 추방 투표 중에 "이 대원에게 한 표". 동료를 바라보고 E를 길게 누르면 손을 뻗어 가리키고, 그 대원에게 표가 간다.
// 붙이는 곳: 네트워크 대원 프리팹 NetworkCrewAvatar (NetworkSetupBuilder가 붙인다). 남의 대원에서만 쓰인다.
//
// 왜 동료를 직접 가리키나: 대원 번호를 고르는 창은 "대원 3이 누구였지?"를 헷갈리게 한다. 눈앞의 사람을 가리키면 틀릴 일이 없다.
//   표 자체는 숨겨지지만(방장 PC만 안다), 손을 뻗는 모습은 남의 화면에도 보인다 → "너 아까 누구 가리켰어?" 눈치 싸움.
// 닫히기 전까지 표를 옮길 수 있다: 이미 다른 사람에게 냈으면 "표를 이 대원으로 옮기기", 이 대원에게 냈으면 안내만 뜬다.
// 투표 중이 아니면 안내가 뜨지 않는다 (CanInteract = false). 성능: 누르는 동안만 Update가 돈다.
// =============================================================================
using UnityEngine;

public class ExileVoteTarget : Interactable
{
    [SerializeField, Tooltip("손을 뻗어 가리키는 곳 (가슴 높이)")]
    private Transform pointAt;

    [SerializeField, Min(0.2f), Tooltip("가리키고 있어야 하는 시간 (초). 지나가다 잘못 찍지 않게")]
    private float holdSeconds = 1f;

    private ExileVoteNetworkChannel channel;
    private ExileVoteAuthority authority;
    private bool isRemote;
    private PlayerInteractor user;
    private float holdTime;

    public override float Progress01 => user != null ? Mathf.Clamp01(holdTime / holdSeconds) : -1f;

    private void Awake()
    {
        enabled = false;
    }

    /// <summary>대원이 네트워크에 생길 때 통로가 부른다. 남의 대원이면 내 상호작용 후보에 넣는다.</summary>
    public void Setup(ExileVoteNetworkChannel ownerChannel, ExileVoteAuthority voteAuthority, bool remote)
    {
        channel = ownerChannel;
        authority = voteAuthority;
        isRemote = remote;
        if (!remote || authority == null)
        {
            return;
        }
        // 씬의 내 캐릭터는 하나라서 처음 한 번만 찾는다 (대원이 생길 때 한 번)
        PlayerInteractor interactor = FindAnyObjectByType<PlayerInteractor>();
        if (interactor != null)
        {
            interactor.AddCandidate(this);
        }
    }

    public override string GetPromptKey(PlayerInteractor who)
    {
        if (authority != null && channel != null && authority.IsLocalVoteOn(channel.OwnerId))
        {
            return "interact.vote.current"; // 이미 이 대원에게 냈다 (안내만)
        }
        return authority != null && authority.LocalHasVoted ? "interact.vote.move" : "interact.vote.cast";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        return isRemote && authority != null && channel != null && authority.CanLocalVote
            && !channel.IsExiled && !channel.IsDowned && who.CarriedRelic == null;
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        if (authority.IsLocalVoteOn(channel.OwnerId))
        {
            who.FinishInteraction(this); // 같은 사람에게 다시 낼 필요가 없다
            return;
        }
        user = who;
        holdTime = 0f;
        Transform target = pointAt != null ? pointAt : transform;
        who.BeginAction(false, Vector3.zero, target.position);
        if (who.Pose != null)
        {
            who.Pose.SetPose(ActionPoseKind.OneHandReach, target); // 한 팔을 뻗어 그 대원을 가리킨다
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
        if (!user.IsInteractHeld || !CanInteract(user))
        {
            Finish(); // 손을 떼거나, 그 사이 투표가 끝나거나 그 대원이 쓰러지면 취소
            return;
        }
        holdTime += Time.deltaTime;
        if (holdTime >= holdSeconds)
        {
            Finish();
            authority.RequestCast(channel.OwnerId, false);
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
