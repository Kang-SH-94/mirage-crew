// =============================================================================
// RewardChest.cs
// 역할: E키를 누르고 있으면 열리는 상자. 다 열면 안의 금액이 "연 사람에게만" 보이고,
//       팀 금고와 내 주머니에 얼마씩 넣을지 고른다 (ChestSplitView 화면).
// 붙이는 곳: 상자 오브젝트 (맵 빌더가 만든다). 자식으로 Lid(뚜껑 경첩), Lid/Grip(손 잡는 곳), StandPoint(서는 곳)가 있다.
//
// 이 스크립트는 상자 속 금액을 모른다. 번호(chestId)만 있고, 금액은 서버 역할(RewardAuthority)이 다 열었을 때 알려 준다.
// 다른 사람 눈에는 "누가 상자 앞에 쪼그려 뚜껑을 열고 있다"와 "팀 금고가 얼마 늘었다"만 보인다.
//
// 여는 동안은 무방비다: 손을 떼거나 맞으면 처음부터 다시 열어야 한다.
// 성능: 뚜껑이 움직이는 동안만 Update를 돌리고, 그 외에는 꺼 둔다.
// =============================================================================
using UnityEngine;

public class RewardChest : Interactable
{
    private enum Phase
    {
        Closed,
        Opening,        // E를 누르고 있는 중
        Choosing,       // 다 열었다. 금고/주머니 중 하나를 고르는 중
        Emptied,        // 빈 상자 (다시 못 연다)
    }

    [Header("연결 (맵 빌더가 채움)")]
    [SerializeField, Tooltip("상자 번호 (서버 역할의 장부 번호)")]
    private int chestId;

    [SerializeField, Tooltip("보상 서버 역할")]
    private RewardAuthority authority;

    [SerializeField, Tooltip("금고/주머니 선택 창")]
    private ChestSplitView splitView;

    [SerializeField, Tooltip("뚜껑 경첩. X축으로 돌아가며 열린다")]
    private Transform lid;

    [SerializeField, Tooltip("두 손이 잡는 곳 (뚜껑 앞쪽 가장자리)")]
    private Transform grip;

    [SerializeField, Tooltip("여는 사람이 서는 곳 (상자 앞)")]
    private Transform standPoint;

    [SerializeField, Tooltip("상자 안쪽 바닥 근처. 다 연 뒤 손을 넣어 내용물을 꺼내는 곳")]
    private Transform inside;

    [Header("뚜껑 움직임")]
    [SerializeField, Tooltip("누르고 있는 동안 뚜껑이 들리는 최대 각도 (도). 힘겹게 비틀어 여는 느낌")]
    private float pryAngle = 18f;

    [SerializeField, Tooltip("다 열렸을 때 뚜껑 각도 (도)")]
    private float openAngle = 105f;

    [SerializeField, Tooltip("다 열린 뒤 뚜껑이 젖혀지는 빠르기 (초당 도)")]
    private float swingSpeed = 240f;

    [SerializeField, Tooltip("손을 뗐을 때 뚜껑이 닫히는 빠르기 (초당 도)")]
    private float closeSpeed = 120f;

    [SerializeField, Tooltip("앞쪽 이 각도 안에서만 열 수 있다 (도). 뒤에서는 경첩 때문에 못 연다")]
    private float frontAngleLimit = 70f;

    private Phase phase = Phase.Closed;
    private float holdTime;
    private float lidAngle;
    private PlayerInteractor opener;

    private void Awake()
    {
        enabled = false;
    }

    public override string GetPromptKey(PlayerInteractor who)
    {
        return "interact.open";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        if (phase != Phase.Closed || who.CarriedRelic != null)
        {
            return false;
        }
        // 상자 앞쪽에 있을 때만 (사람은 경첩 반대쪽에서 뚜껑을 연다)
        Vector3 toPlayer = who.transform.position - transform.position;
        toPlayer.y = 0f;
        return Vector3.Angle(transform.forward, toPlayer) <= frontAngleLimit;
    }

    public override float Progress01
    {
        get
        {
            if (phase != Phase.Opening || authority == null)
            {
                return -1f;
            }
            return Mathf.Clamp01(holdTime / authority.ChestOpenSeconds);
        }
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        if (authority == null || !authority.TryBeginChestOpen(who.PlayerId, chestId))
        {
            // 다른 사람이 여는 중이다
            who.FinishInteraction(this);
            return;
        }
        opener = who;
        phase = Phase.Opening;
        holdTime = 0f;
        enabled = true;

        who.BeginAction(true, standPoint.position, transform.position);
        if (who.Pose != null)
        {
            // 상자 폭에 맞춰 두 손을 뚜껑 양쪽에
            who.Pose.SetPose(ActionPoseKind.TwoHandGrip, grip, 0.28f);
        }
    }

    public override void Interrupt(PlayerInteractor who)
    {
        // 여는 중에 맞으면 처음부터. 고르는 화면은 맞아도 그대로 둔다 (돈을 잃게 하지 않으려고).
        if (phase == Phase.Opening)
        {
            CancelOpening();
        }
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;

        switch (phase)
        {
            case Phase.Opening:
                if (opener == null || !opener.IsInteractHeld)
                {
                    CancelOpening();
                    break;
                }
                holdTime += deltaTime;
                // 처음엔 조금씩 들리다가(비트는 느낌), 끝날 때쯤 틈이 커진다. 사인으로 살짝 덜컥거림을 더한다 (아주 작게).
                float progress = Mathf.Clamp01(holdTime / authority.ChestOpenSeconds);
                float rattle = Mathf.Sin(holdTime * 14f) * 1.2f * (1f - progress);
                SetLidAngle(progress * progress * pryAngle + rattle);
                if (holdTime >= authority.ChestOpenSeconds)
                {
                    FinishOpening();
                }
                break;

            case Phase.Choosing:
            case Phase.Emptied:
                // 다 열렸으면 뚜껑을 끝까지 젖힌다. 끝까지 가면 Update를 끈다.
                SetLidAngle(Mathf.MoveTowards(lidAngle, openAngle, swingSpeed * deltaTime));
                if (phase == Phase.Emptied && lidAngle >= openAngle)
                {
                    enabled = false;
                }
                break;

            case Phase.Closed:
                // 손을 뗐다: 뚜껑이 다시 닫힌다.
                SetLidAngle(Mathf.MoveTowards(lidAngle, 0f, closeSpeed * deltaTime));
                if (lidAngle <= 0f)
                {
                    enabled = false;
                }
                break;
        }
    }

    private void CancelOpening()
    {
        if (opener != null)
        {
            authority.CancelChestOpen(opener.PlayerId, chestId);
        }
        phase = Phase.Closed; // Update가 뚜껑을 닫는다
        ReleaseOpener();
    }

    private void FinishOpening()
    {
        if (!authority.TryFinishChestOpen(opener.PlayerId, chestId, out int contents))
        {
            CancelOpening();
            return;
        }
        phase = Phase.Choosing;
        // 뚜껑은 뒤로 젖혀지고, 손은 상자 안으로 넣는다 (내용물을 확인하는 자세)
        if (opener.Pose != null)
        {
            opener.Pose.SetPose(ActionPoseKind.TwoHandGrip, inside, 0.18f);
        }
        // 금액은 여기서 처음 알게 된다. 연 사람의 화면에만 보여 준다.
        splitView.Show(this, contents);
    }

    /// <summary>
    /// 선택 창에서 1키(전부 금고) 또는 2키(전부 주머니)를 누르면 바로 불린다. vaultAmount는 팀 금고로, 나머지는 주머니로.
    /// </summary>
    public void ConfirmSplit(int vaultAmount)
    {
        if (phase != Phase.Choosing || opener == null)
        {
            return;
        }
        if (!authority.TryConfirmChestSplit(opener.PlayerId, chestId, vaultAmount))
        {
            return; // 서버가 거절 (화면 쪽 버그). 화면은 그대로 두어 다시 고르게 한다.
        }
        splitView.Hide();
        phase = Phase.Emptied;
        ReleaseOpener();
    }

    private void ReleaseOpener()
    {
        if (opener == null)
        {
            return;
        }
        if (opener.Pose != null)
        {
            opener.Pose.ClearPose();
        }
        opener.FinishInteraction(this);
        opener = null;
    }

    private void SetLidAngle(float angle)
    {
        lidAngle = angle;
        // 경첩이 뒤쪽에 있어서 X축 음수(-)로 돌면 앞쪽이 들린다.
        lid.localRotation = Quaternion.Euler(-Mathf.Max(0f, angle), 0f, 0f);
    }
}
