// =============================================================================
// TreasurePickup.cs
// 역할: 떠 있는 보석을 E키로 줍는다. 손을 뻗어 잡으면 보석이 손으로 빨려 들어가고, 돈은 주운 사람 주머니로 간다.
// 붙이는 곳: 보석 오브젝트 (맵 빌더의 CreateTreasureShape가 진짜·가짜 보석 모두에 붙인다).
//
// 진짜 보석과 환각 속 가짜 보석에 "똑같이" 붙어 있다.
//   그래야 가짜 보석에도 [E] 줍기 안내가 똑같이 떠서, 안내만 보고 진짜/가짜를 가릴 수 없다.
//   - 진짜: pickupId가 0 이상. 잡는 순간 보상 서버(RewardAuthority)에 "이 번호 주웠어요"를 보낸다.
//   - 가짜: phantom 칸이 채워져 있다. 잡는 순간 환각 화면(HallucinationView)에 "만졌어요"를 보낸다.
//           환각 쪽이 판정한다: 가짜 보석은 "신기루 함정"이라 손안에서 모래로 부서지고, 잡은 사람이 조금 다친다.
//   이 스크립트는 환각 규칙을 모른다. 결과는 환각 쪽이 정한다.
//
// 성능: 평소에는 꺼 두고(enabled = false) 줍는 동안만 Update를 돌린다.
// =============================================================================
using UnityEngine;

public class TreasurePickup : Interactable
{
    private enum Phase
    {
        Idle,
        Reaching,   // 손을 뻗는 중
        Pulling,    // 보석이 손으로 들어오는 중
        Done,
    }

    [Header("연결 (맵 빌더가 채움)")]
    [SerializeField, Tooltip("진짜 보석 번호. 가짜 보석은 -1")]
    private int pickupId = -1;

    [SerializeField, Tooltip("보상 서버 역할. 진짜 보석만 연결")]
    private RewardAuthority authority;

    [SerializeField, Tooltip("가짜 보석일 때만: 이 보석의 환각 물체")]
    private PhantomObject phantom;

    [SerializeField, Tooltip("가짜 보석일 때만: 환각 화면 쪽")]
    private HallucinationView hallucinationView;

    [SerializeField, Tooltip("겉모습 자식 (Visual)")]
    private Transform visual;

    [SerializeField, Tooltip("빙글빙글 도는 움직임. 손으로 끌려오는 동안은 멈춘다")]
    private FloatingSpin floatingSpin;

    [Header("동작 시간")]
    [SerializeField, Tooltip("손을 뻗는 시간 (초)")]
    private float reachSeconds = 0.35f;

    [SerializeField, Tooltip("보석이 손으로 빨려 들어가는 시간 (초)")]
    private float pullSeconds = 0.2f;

    private Phase phase = Phase.Idle;
    private float phaseTime;
    private PlayerInteractor picker;
    private Vector3 pullStartPosition;
    private Vector3 visualBaseScale;

    private void Awake()
    {
        if (visual != null)
        {
            visualBaseScale = visual.localScale;
        }
        enabled = false;
    }

    // 줍는 도중에 보석이 꺼지면(가짜 보석이 몸에 닿아 먼저 사라진 경우 등) 플레이어를 풀어 준다.
    // 이걸 안 하면 플레이어가 제자리에 묶인 채로 남는다.
    // (이 스크립트를 enabled = false로 끌 때도 불리지만, 그때는 picker가 이미 비어 있어서 아무 일도 없다)
    private void OnDisable()
    {
        if (picker != null)
        {
            if (picker.Pose != null)
            {
                picker.Pose.ClearPose();
            }
            picker.FinishInteraction(this);
            picker = null;
        }
        if (phase != Phase.Done)
        {
            phase = Phase.Idle; // 가짜 보석은 풀에서 다시 꺼내 쓰므로 처음 상태로
        }
    }

    public override string GetPromptKey(PlayerInteractor who)
    {
        return "interact.pickup";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        // 진짜든 가짜든 같은 조건이어야 한다 (안내가 달라지면 힌트가 된다).
        return phase == Phase.Idle && who.CarriedRelic == null;
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        picker = who;
        phase = Phase.Reaching;
        phaseTime = 0f;
        enabled = true;

        // 보석은 손 높이에 떠 있으니 발을 옮기지 않고 몸만 돌려 손을 뻗는다.
        who.BeginAction(false, Vector3.zero, transform.position);
        if (who.Pose != null)
        {
            who.Pose.SetPose(ActionPoseKind.OneHandReach, transform);
        }
    }

    public override void Interrupt(PlayerInteractor who)
    {
        // 손을 뻗는 중에 맞으면 못 줍는다. 이미 손에 들어오는 중이면 그대로 끝낸다.
        if (phase == Phase.Reaching)
        {
            EndAction(keepItem: true);
        }
    }

    private void Update()
    {
        phaseTime += Time.deltaTime;

        if (phase == Phase.Reaching && phaseTime >= reachSeconds)
        {
            OnGrabMoment();
        }
        else if (phase == Phase.Pulling)
        {
            UpdatePull();
        }
    }

    // 손이 보석에 닿은 순간: 진짜면 서버에 줍기 요청, 가짜면 환각 쪽에 "만졌다" 알림.
    private void OnGrabMoment()
    {
        if (phantom != null)
        {
            // 판정은 환각 쪽이 한다. 신기루면 보석이 스스로 사라지는 연출을 한다.
            if (hallucinationView != null)
            {
                // 누가 만졌는지도 함께 보낸다. 신기루 함정이면 서버 역할이 이 사람에게 피해를 준다.
                hallucinationView.ReportTouch(phantom, picker);
            }
            EndAction(keepItem: true);
            return;
        }

        if (authority != null && authority.TryClaimPickup(picker.PlayerId, pickupId))
        {
            phase = Phase.Pulling;
            phaseTime = 0f;
            pullStartPosition = transform.position;
            if (floatingSpin != null)
            {
                floatingSpin.enabled = false; // 빙글 움직임이 위치를 덮어쓰지 않게
            }
            return;
        }

        // 다른 사람이 먼저 주웠다 (멀티에서 동시에 손을 뻗은 경우). 빈손으로 돌아온다.
        EndAction(keepItem: true);
    }

    private void UpdatePull()
    {
        float t = Mathf.Clamp01(phaseTime / pullSeconds);
        float eased = Mathf.SmoothStep(0f, 1f, t);
        Vector3 hand = picker.Pose != null ? picker.Pose.RightHandPosition : picker.transform.position;
        transform.position = Vector3.Lerp(pullStartPosition, hand, eased);
        if (visual != null)
        {
            // 손에 쥐어지며 작아진다 (주머니에 넣는 느낌). 번쩍임 없이.
            visual.localScale = visualBaseScale * (1f - eased * 0.8f);
        }

        if (t >= 1f)
        {
            EndAction(keepItem: false);
        }
    }

    private void EndAction(bool keepItem)
    {
        if (picker != null)
        {
            if (picker.Pose != null)
            {
                picker.Pose.ClearPose();
            }
            picker.FinishInteraction(this);
        }
        picker = null;
        enabled = false;

        if (keepItem)
        {
            phase = Phase.Idle;
            return;
        }
        // 주운 보석은 끈다 (Destroy 대신 SetActive(false): 가비지가 없고, 나중에 풀로 재사용할 수 있다).
        phase = Phase.Done;
        if (visual != null)
        {
            visual.localScale = visualBaseScale;
        }
        gameObject.SetActive(false);
    }
}
