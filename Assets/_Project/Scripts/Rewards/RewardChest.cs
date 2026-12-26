// =============================================================================
// RewardChest.cs
// 역할: E키를 누르고 있으면 열리는 상자. 다 열면 안의 돈이 연 사람 주머니로 바로 들어가고,
//       금액은 연 사람 화면에만 잠깐 뜬다 (ChestLootPopup). 상자를 끝까지 열면 기여도도 오른다.
// 붙이는 곳: 상자 오브젝트 (맵 빌더가 만든다). 자식으로 Lid(뚜껑 경첩), Lid/Grip(손 잡는 곳), StandPoint(서는 곳)가 있다.
//
// 이 스크립트는 상자 속 금액을 모른다. 번호(chestId)만 있고, 금액은 서버 역할(RewardAuthority)이 다 열었을 때 알려 준다.
// 다른 사람 눈에는 "누가 상자 앞에서 뚜껑을 열고 안을 뒤진다"만 보인다. 얼마였는지는 모른다.
//
// 멀티: 남이 다 연 상자는 서버 역할이 ApplyEmptiedByOther를 불러서 내 화면에서도 뚜껑이 열린다 (금액은 안 온다).
//       참가자 PC에서는 여는 동작을 먼저 보여 주고, 방장 PC가 거절하면(남이 먼저 열었다) ApplyDenied로 되돌린다.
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
        Looting,        // 다 열었다. 상자 안에 손을 넣어 꺼내는 짧은 동작
        Emptied,        // 빈 상자 (다시 못 연다)
    }

    [Header("연결 (맵 빌더가 채움)")]
    [SerializeField, Tooltip("상자 번호 (서버 역할의 장부 번호)")]
    private int chestId;

    [SerializeField, Tooltip("보상 서버 역할")]
    private RewardAuthority authority;

    [SerializeField, Tooltip("뚜껑 경첩. X축으로 돌아가며 열린다")]
    private Transform lid;

    [SerializeField, Tooltip("두 손이 잡는 곳 (뚜껑 앞쪽 가장자리)")]
    private Transform grip;

    [SerializeField, Tooltip("여는 사람이 서는 곳 (상자 앞)")]
    private Transform standPoint;

    [SerializeField, Tooltip("상자 안쪽 바닥 근처. 다 연 뒤 손을 넣어 내용물을 꺼내는 곳")]
    private Transform inside;

    [SerializeField, Tooltip("상자 속 동전 더미. 손으로 꺼내는 순간 사라진다. 모든 상자가 같은 모양이라 금액은 드러나지 않는다")]
    private GameObject contents;

    [Header("뚜껑 움직임")]
    [SerializeField, Tooltip("누르고 있는 동안 뚜껑이 들리는 최대 각도 (도). 힘겹게 비틀어 여는 느낌")]
    private float pryAngle = 18f;

    [SerializeField, Tooltip("다 열렸을 때 뚜껑 각도 (도)")]
    private float openAngle = 105f;

    [SerializeField, Tooltip("다 열린 뒤 뚜껑이 젖혀지는 빠르기 (초당 도)")]
    private float swingSpeed = 240f;

    [SerializeField, Tooltip("손을 뗐을 때 뚜껑이 닫히는 빠르기 (초당 도)")]
    private float closeSpeed = 120f;

    [SerializeField, Tooltip("다 연 뒤 상자 안에 손을 넣고 있는 시간 (초). 뒤에서 봐도 \"뒤지는 중\"이 보이게")]
    private float lootSeconds = 0.7f;

    [SerializeField, Tooltip("꺼내는 동작 중 이 비율(0~1)에서 내용물이 손으로 들어가 사라진다")]
    [Range(0f, 1f)]
    private float takeMoment = 0.55f;

    [SerializeField, Tooltip("앞쪽 이 각도 안에서만 열 수 있다 (도). 뒤에서는 경첩 때문에 못 연다")]
    private float frontAngleLimit = 70f;

    private Phase phase = Phase.Closed;
    private float holdTime;
    private float lidAngle;
    private PlayerInteractor opener;
    // 내가 다 열었다고 화면에 먼저 보여 준 상자인지. 방장 PC가 나중에 거절하면 되돌리려고 기억한다.
    private bool openedByMe;

    private void Awake()
    {
    }

    private void Start()
    {
        // Update는 필요할 때만 돈다. 꺼 두는 일은 Awake가 아니라 여기서 한다:
        // Awake에서 끄면 Unity가 Start를 켜질 때까지 부르지 않아, 아래 알림 등록·번호 등록이 영영 안 됐다 (2026-12-13 테스트: 획득 카드·상자 금액 안 뜸).
        enabled = false;
        // 서버 역할에 번호로 등록한다 (남이 열었다는 소식을 번호로 찾으려고).
        if (authority != null)
        {
            authority.RegisterChest(chestId, this);
        }
    }

    /// <summary>멀티: 다른 사람이 이 상자를 다 열었다. 뚜껑이 젖혀지고 빈 상자가 된다.</summary>
    public void ApplyEmptiedByOther()
    {
        if (phase == Phase.Looting || phase == Phase.Emptied)
        {
            return;
        }
        ReleaseOpener();
        openedByMe = false;
        phase = Phase.Emptied;
        AudioDirector.PlaySfx(SfxNames.ChestOpen, transform.position); // 남이 연 상자도 열리는 소리가 들린다
        SetContentsVisible(false); // 남이 이미 꺼내 갔다: 빈 깔개만 보인다
        enabled = true; // Update가 뚜껑을 끝까지 젖힌다
    }

    /// <summary>
    /// 멀티: 방장 PC가 내 "열기"를 거절했다 (남이 먼저 열고 있었거나, 시간이 맞지 않았다).
    /// 상자는 닫힌 상태로 돌아가고 나는 손을 뗀다.
    /// </summary>
    public void ApplyDenied()
    {
        if (opener == null && !openedByMe)
        {
            return; // 내가 열던 상자가 아니다 (남이 연 빈 상자 등). 늦게 온 거절은 무시한다.
        }
        openedByMe = false;
        phase = Phase.Closed;
        SetContentsVisible(true); // 먼저 꺼내는 모습을 보였다면 되돌린다
        ReleaseOpener();
        enabled = true; // Update가 뚜껑을 닫는다
    }

    /// <summary>방에 들어가거나 나와서 판이 새로 시작될 때: 닫힌 상자로 되돌린다.</summary>
    public void ResetToStart()
    {
        ReleaseOpener();
        openedByMe = false;
        phase = Phase.Closed;
        holdTime = 0f;
        SetLidAngle(0f);
        SetContentsVisible(true);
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
        AudioDirector.PlaySfx(SfxNames.ChestCreak, transform.position, 0.8f); // 뚜껑을 비틀어 여는 삐걱임
        phase = Phase.Opening;
        holdTime = 0f;
        enabled = true;

        who.BeginAction(true, standPoint.position, transform.position);
        if (who.Pose != null)
        {
            // 상자 폭에 맞춰 두 손을 뚜껑 양쪽에. 상자 크기(뚜껑의 실제 배율)만큼 벌리되 어깨 너비를 넘지 않게
            who.Pose.SetPose(ActionPoseKind.TwoHandGrip, grip, HandHalfWidth(0.28f, 0.42f));
        }
    }

    public override void Interrupt(PlayerInteractor who)
    {
        // 여는 중에 맞으면 처음부터. 이미 열었으면(돈은 들어감) 꺼내는 동작만 끝낸다.
        if (phase == Phase.Opening)
        {
            CancelOpening();
        }
        else if (phase == Phase.Looting)
        {
            phase = Phase.Emptied;
            SetContentsVisible(false); // 돈은 이미 들어갔다
            ReleaseOpener();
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

            case Phase.Looting:
                holdTime += deltaTime;
                SetLidAngle(Mathf.MoveTowards(lidAngle, openAngle, swingSpeed * deltaTime));
                if (holdTime >= lootSeconds * takeMoment)
                {
                    SetContentsVisible(false); // 손이 동전 더미를 집어 갔다
                }
                if (holdTime >= lootSeconds)
                {
                    phase = Phase.Emptied;
                    ReleaseOpener();
                }
                break;

            case Phase.Emptied:
                // 다 열렸으면 뚜껑을 끝까지 젖힌다. 끝까지 가면 Update를 끈다.
                SetLidAngle(Mathf.MoveTowards(lidAngle, openAngle, swingSpeed * deltaTime));
                if (lidAngle >= openAngle)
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
        // 서버가 시간을 확인하고, 돈을 연 사람 주머니에 넣고, 금액을 그 사람에게만 알린다.
        if (!authority.TryFinishChestOpen(opener.PlayerId, chestId))
        {
            CancelOpening();
            return;
        }
        phase = Phase.Looting;
        openedByMe = true;
        AudioDirector.PlaySfx(SfxNames.ChestOpen, transform.position);
        AudioDirector.PlaySfx2D(SfxNames.Coin, 0.8f); // 내 주머니에 들어오는 소리 (남에게는 들리지 않는다)
        holdTime = 0f;
        // 뚜껑은 뒤로 젖혀지고, 손은 상자 안으로 넣는다 (꺼내는 자세)
        if (opener.Pose != null)
        {
            opener.Pose.SetPose(ActionPoseKind.TwoHandGrip, inside, HandHalfWidth(0.18f, 0.3f));
        }
    }

    // 0.8m 기본 상자 기준 손 간격(절반)에 상자 배율을 곱한다. 큰 상자에서 손이 뚜껑 가운데로 몰려 엇갈려 보이지 않게.
    // (행동을 시작할 때 한 번만 부른다. lossyScale은 부모 배율까지 곱한 실제 배율)
    private float HandHalfWidth(float baseHalfWidth, float maxHalfWidth)
    {
        return Mathf.Min(maxHalfWidth, baseHalfWidth * grip.lossyScale.x);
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

    // 동전 더미 보이기/감추기 (값이 같으면 SetActive를 다시 부르지 않는다)
    private void SetContentsVisible(bool visible)
    {
        if (contents != null && contents.activeSelf != visible)
        {
            contents.SetActive(visible);
        }
    }

    private void SetLidAngle(float angle)
    {
        lidAngle = angle;
        // 경첩이 뒤쪽에 있어서 X축 음수(-)로 돌면 앞쪽이 들린다.
        lid.localRotation = Quaternion.Euler(-Mathf.Max(0f, angle), 0f, 0f);
    }
}
