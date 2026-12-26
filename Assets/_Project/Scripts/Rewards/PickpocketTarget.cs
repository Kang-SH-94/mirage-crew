// =============================================================================
// PickpocketTarget.cs
// 역할: 동료의 등 뒤에서 "[E 길게] 몰래 배낭 뒤지기". 3초 동안 두 손을 동료 배낭에 대고 있어야 하고,
//       그 사이 동료가 돌아서거나 멀어지면 멈춘다. 다 누르면 방장 PC에 요청한다 (PickpocketAuthority).
// 붙이는 곳: 네트워크 대원 프리팹 NetworkCrewAvatar (NetworkSetupBuilder가 붙인다). 남의 대원에서만 쓰인다.
//
// 왜 등 뒤에서만: 마주 보는 사람의 주머니는 뒤질 수 없다(현실). 그래서 "등을 보인 사람"이 생기고,
//   누가 내 뒤에 서 있는지 신경 쓰게 된다. 두 손을 배낭에 대는 큰 자세는 남의 화면에도 보여서 목격될 수 있다 (CLAUDE.md 11번).
// 소매치기 장갑(야영지 보급 상자에서 산다)이 없을 때, 투표 중, 길 잃은 자일 때, 짐을 든 동안에는 안내가 뜨지 않는다. 성능: 누르는 동안만 Update가 돈다.
// =============================================================================
using UnityEngine;

public class PickpocketTarget : Interactable
{
    [SerializeField, Tooltip("두 손을 대는 곳 (등에 멘 배낭)")]
    private Transform pocketPoint;

    // 3초: 1.6초는 너무 짧아 상대가 눈치챌 틈이 없었다 (2026-12-13 사용자). 걸으며 한 번 돌아볼 만한 시간.
    [SerializeField, Min(0.3f), Tooltip("배낭을 뒤지는 시간 (초). 길수록 들킬 틈이 커진다")]
    private float holdSeconds = 3f;

    private PickpocketNetworkChannel channel;
    private PickpocketAuthority authority;
    private bool isRemote;
    private PlayerInteractor user;
    private float holdTime;

    public override float Progress01 => user != null ? Mathf.Clamp01(holdTime / holdSeconds) : -1f;

    private void Awake()
    {
        enabled = false;
    }

    /// <summary>대원이 네트워크에 생길 때 통로가 부른다. 남의 대원이면 내 상호작용 후보에 넣는다.</summary>
    public void Setup(PickpocketNetworkChannel ownerChannel, PickpocketAuthority pickpocketAuthority, bool remote)
    {
        channel = ownerChannel;
        authority = pickpocketAuthority;
        isRemote = remote;
        if (!remote || authority == null)
        {
            return;
        }
        PlayerInteractor interactor = FindAnyObjectByType<PlayerInteractor>(); // 대원이 생길 때 한 번
        if (interactor != null)
        {
            interactor.AddCandidate(this);
        }
    }

    public override string GetPromptKey(PlayerInteractor who)
    {
        return "interact.pickpocket";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        return isRemote && authority != null && channel != null && authority.LocalUsesLeft > 0
            && !channel.IsDowned && !ExileVoteAuthority.IsAnyVoteOpen
            && !ExileVoteAuthority.IsLocalPlayerExiled // 길 잃은 자는 방해 행동을 못 한다 (기획서)
            && who.CarriedRelic == null && who.CarriedStatue == null && IsBehindAndClose(who);
    }

    // 등 뒤 + 손 닿는 거리 (방장도 같은 규칙으로 한 번 더 본다)
    private bool IsBehindAndClose(PlayerInteractor who)
    {
        Vector3 offset = who.transform.position - transform.position;
        Vector3 forward = transform.forward;
        PickpocketRules rules = authority.Rules;
        return rules.IsInReach(offset.x, offset.z) && rules.IsBehind(forward.x, forward.z, offset.x, offset.z);
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        user = who;
        holdTime = 0f;
        Transform target = pocketPoint != null ? pocketPoint : transform;
        who.BeginAction(false, Vector3.zero, target.position);
        if (who.Pose != null)
        {
            who.Pose.SetPose(ActionPoseKind.TwoHandGrip, target); // 두 손으로 배낭 덮개를 들춘다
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
        if (!user.IsInteractHeld)
        {
            Finish(); // 손을 떼면 아무 일도 없다 (횟수도 쓰지 않는다)
            return;
        }
        if (!CanInteract(user))
        {
            // 동료가 돌아섰거나 멀어졌다: 멈추고 알린다
            Finish();
            if (PlayerInventory.Local != null)
            {
                PlayerInventory.Local.ShowNotice("pickpocket.turned");
            }
            return;
        }
        holdTime += Time.deltaTime;
        if (holdTime >= holdSeconds)
        {
            Finish();
            authority.RequestSteal(channel.OwnerId);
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
