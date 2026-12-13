// =============================================================================
// TreasurePickup.cs
// 역할: 땅에 놓인 보물(옛 동전, 탐험가 주머니, 바위 틈 원석, 우상 조각)을 E키로 줍는다.
//       허리를 숙여 손을 뻗고, 잡으면 보물이 손으로 들어오고, 돈은 주운 사람 주머니로 간다.
// 붙이는 곳: 보물 오브젝트 (맵 빌더의 CreateTreasureShape가 진짜·가짜 보물 모두에 붙인다).
//            자식: Visual(줍는 보물 자체), Setting(흙더미·바위 같은 주변. 주워도 남는다).
//
// 진짜 보물과 환각 속 가짜 보물에 "똑같이" 붙어 있다.
//   그래야 가짜에도 [E] 줍기 안내가 똑같이 떠서, 안내만 보고 진짜/가짜를 가릴 수 없다.
//   - 진짜: pickupId가 0 이상. 잡는 순간 보상 서버(RewardAuthority)에 "이 번호 주웠어요"를 보낸다.
//           금액은 서버가 종류를 보고 정한다. 이 스크립트는 금액을 모른다.
//   - 가짜: phantom 칸이 채워져 있다. 잡는 순간 환각 화면(HallucinationView)에 "만졌어요"를 보낸다.
//           환각 쪽이 판정한다: 가짜 보물은 "신기루 함정"이라 손안에서 모래로 부서지고, 잡은 사람이 조금 다친다.
//   이 스크립트는 환각 규칙을 모른다. 결과는 환각 쪽이 정한다.
//
// 멀티: 남이 주운 보물은 서버 역할이 ApplyTakenByOther를 불러서 내 화면에서도 사라지게 한다.
//       참가자 PC에서는 줍기를 "먼저 보여 주고"(빠른 반응) 돈은 방장 PC가 확인한 뒤에 들어온다.
//
// 성능: 평소에는 꺼 두고(enabled = false) 줍는 동안만 Update를 돌린다.
// =============================================================================
using UnityEngine;

public class TreasurePickup : Interactable
{
    private enum Phase
    {
        Idle,
        Reaching,   // 허리를 숙여 손을 뻗는 중
        Pulling,    // 보물이 손으로 들어오는 중
        Fading,     // 오래 머문 지역: 아무도 안 주워서 땅속으로 가라앉는 중 (RegionLingerPressure)
        Done,       // 주워 갔다 (주변 흙더미·바위만 남는다)
    }

    [Header("연결 (맵 빌더가 채움)")]
    [SerializeField, Tooltip("진짜 보물 번호. 가짜 보물은 -1")]
    private int pickupId = -1;

    [SerializeField, Tooltip("보상 서버 역할. 진짜 보물만 연결")]
    private RewardAuthority authority;

    [SerializeField, Tooltip("가짜 보물일 때만: 이 보물의 환각 물체")]
    private PhantomObject phantom;

    [SerializeField, Tooltip("가짜 보물일 때만: 환각 화면 쪽")]
    private HallucinationView hallucinationView;

    [SerializeField, Tooltip("가방에 들어가는 보물인지 (원석, 우상 조각). 켜져 있으면 보물 가방이 가득일 때 못 줍는다. " +
                             "떨어진 돈(옛 동전, 주머니)은 바로 골드가 되어 끈다. 가짜 보물도 모양에 맞게 똑같이 둔다 (힌트가 되지 않게)")]
    private bool goesToBag;

    [SerializeField, Tooltip("보물 종류. 가방에 들어가는 보물은 주운 뒤 손에 들고 관찰·던질 수 있다 (HeldLoot). 맵 빌더가 채움")]
    private LootKind lootKind;

    [SerializeField, Tooltip("줍는 보물 자체 (Visual). 손이 이쪽으로 간다")]
    private Transform visual;

    [Header("동작 시간")]
    [SerializeField, Tooltip("허리를 숙여 손을 뻗는 시간 (초). 땅에 있는 것이라 너무 빠르면 어색하다")]
    private float reachSeconds = 0.5f;

    [SerializeField, Tooltip("보물이 손으로 들어오는 시간 (초)")]
    private float pullSeconds = 0.2f;

    [SerializeField, Tooltip("줍는 사람이 서는 거리 (보물 가운데에서, 미터). 팔이 닿게 가깝게")]
    private float standDistance = 0.75f;

    private Phase phase = Phase.Idle;
    private float phaseTime;
    private PlayerInteractor picker;
    private Vector3 pullStartPosition;
    private Vector3 visualBasePosition;
    private Vector3 visualBaseScale;

    private void Awake()
    {
        if (visual != null)
        {
            visualBasePosition = visual.localPosition;
            visualBaseScale = visual.localScale;
        }
    }

    // 줍는 도중에 보물이 꺼지면(가짜 보물이 몸에 닿아 먼저 사라진 경우 등) 플레이어를 풀어 준다.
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
            phase = Phase.Idle; // 가짜 보물은 풀에서 다시 꺼내 쓰므로 처음 상태로
            ResetVisual();
        }
    }

    private void Start()
    {
        // Update는 필요할 때만 돈다. 꺼 두는 일은 Awake가 아니라 여기서 한다:
        // Awake에서 끄면 Unity가 Start를 켜질 때까지 부르지 않아, 아래 알림 등록·번호 등록이 영영 안 됐다 (2026-12-13 테스트: 획득 카드·상자 금액 안 뜸).
        enabled = false;
        // 진짜 보물만 서버 역할에 번호로 등록한다. 남이 주웠다는 소식을 받을 때 번호로 찾으려고.
        // Start에서 하는 이유: 서버 역할의 Awake(장부 만들기)가 먼저 끝나 있어야 해서.
        if (pickupId >= 0 && authority != null)
        {
            authority.RegisterPickup(pickupId, this);
        }
    }

    /// <summary>
    /// 멀티: 다른 사람이 이 보물을 주웠다. 보물만 사라지고 주변(흙더미·바위)은 남는다.
    /// 내가 손을 뻗던 중이면 빈손으로 돌아온다.
    /// </summary>
    public void ApplyTakenByOther()
    {
        if (phase == Phase.Done)
        {
            return;
        }
        if (picker != null)
        {
            EndAction(pickedUp: false);
        }
        phase = Phase.Done;
        visual.gameObject.SetActive(false);
        AudioDirector.PlaySfx(SfxNames.Pickup, transform.position, 0.6f);
    }

    /// <summary>
    /// 오래 머문 지역에서 아무도 안 주운 보물이 땅속으로 가라앉는다 (서버 역할이 정해서 모두에게 알린다).
    /// 손을 뻗던 사람이 있으면 빈손으로 돌아온다. 모양은 환각 속 가짜 보물과 똑같다 (TreasureFadeLook).
    /// </summary>
    public void ApplyFadedAway()
    {
        if (phase == Phase.Done || phase == Phase.Fading)
        {
            return;
        }
        if (picker != null)
        {
            EndAction(pickedUp: false);
        }
        phase = Phase.Fading;
        phaseTime = 0f;
        TreasureFadeLook.PlayStartEffects(transform.position);
        enabled = true; // 가라앉는 동안만 Update를 돌린다
    }

    /// <summary>방에 들어가거나 나와서 판이 새로 시작될 때: 처음 상태로 되돌린다.</summary>
    public void ResetToStart()
    {
        if (picker != null)
        {
            EndAction(pickedUp: false);
        }
        phase = Phase.Idle;
        ResetVisual();
        enabled = false; // 가라앉던 중에 되돌렸을 때도 Update를 끈다
    }

    public override string GetPromptKey(PlayerInteractor who)
    {
        return IsLootBagFull() ? "interact.pickup.full" : "interact.pickup";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        // 진짜든 가짜든 같은 조건이어야 한다 (안내가 달라지면 힌트가 된다).
        // 보물 가방이 가득이면 못 줍는다. 안내 글자만 "가방 가득"으로 바뀐다 (GetPromptKey).
        return phase == Phase.Idle && who.CarriedRelic == null && (who.HeldLoot == null || !who.HeldLoot.IsHolding);
    }

    // 보물 가방이 가득인지. 가짜 보물에도 똑같이 적용해서 진짜/가짜 힌트가 되지 않게 한다.
    private bool IsLootBagFull()
    {
        if (!goesToBag)
        {
            return false;
        }
        PlayerInventory inventory = PlayerInventory.Local;
        return inventory != null && inventory.Data != null && inventory.Data.GetLootFreeSpace() <= 0;
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        if (IsLootBagFull())
        {
            // 가방이 가득이라 손을 뻗지 않고 안내만 띄운다 (진짜/가짜 똑같이).
            PlayerInventory.Local.ShowNotice("loot.bagFull");
            who.FinishInteraction(this);
            return;
        }
        picker = who;
        phase = Phase.Reaching;
        phaseTime = 0f;
        enabled = true;

        // 보물에서 반 걸음 떨어진 곳에 서서, 허리를 숙여 한 손을 뻗는다.
        // 손 자세는 목표 높이를 보고 숙이는 정도를 정한다 (땅이면 깊게, 바위 위면 덜).
        Vector3 away = who.transform.position - transform.position;
        away.y = 0f;
        Vector3 standPoint = transform.position + (away.sqrMagnitude > 0.0001f ? away.normalized : -transform.forward) * standDistance;
        who.BeginAction(true, standPoint, transform.position);
        if (who.Pose != null)
        {
            who.Pose.SetPose(ActionPoseKind.OneHandReach, visual != null ? visual : transform);
        }
    }

    public override void Interrupt(PlayerInteractor who)
    {
        // 손을 뻗는 중에 맞으면 못 줍는다. 이미 손에 들어오는 중이면 그대로 끝낸다.
        if (phase == Phase.Reaching)
        {
            EndAction(pickedUp: false);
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
        else if (phase == Phase.Fading)
        {
            UpdateFade();
        }
    }

    private void UpdateFade()
    {
        float t = phaseTime / TreasureFadeLook.Duration;
        TreasureFadeLook.Apply(visual, visualBasePosition, visualBaseScale, t);
        if (t >= 1f)
        {
            phase = Phase.Done;
            visual.gameObject.SetActive(false);
            enabled = false;
        }
    }

    // 손이 보물에 닿은 순간: 진짜면 서버에 줍기 요청, 가짜면 환각 쪽에 "만졌다" 알림.
    private void OnGrabMoment()
    {
        if (phantom != null)
        {
            // 판정과 연출은 환각 쪽이 한다.
            if (hallucinationView != null)
            {
                // 누가 만졌는지도 함께 보낸다. 신기루 함정이면 서버 역할이 이 사람에게 피해를 준다.
                hallucinationView.ReportTouch(phantom, picker);
            }
            EndAction(pickedUp: false);
            return;
        }

        if (authority != null && authority.TryClaimPickup(picker.PlayerId, pickupId))
        {
            phase = Phase.Pulling;
            AudioDirector.PlaySfx(SfxNames.Pickup, transform.position);
            phaseTime = 0f;
            pullStartPosition = visual.position;
            return;
        }

        // 다른 사람이 먼저 주웠다 (멀티에서 동시에 손을 뻗은 경우). 빈손으로 돌아온다.
        EndAction(pickedUp: false);
    }

    // 보물만 손으로 들어오고, 흙더미·바위(Setting)는 그 자리에 남는다.
    private void UpdatePull()
    {
        float t = Mathf.Clamp01(phaseTime / pullSeconds);
        float eased = Mathf.SmoothStep(0f, 1f, t);
        bool holdable = CanBeHeld();
        Vector3 hand = picker.Pose != null ? picker.Pose.RightHandPosition : picker.transform.position;
        // 들 수 있는 보물은 눈앞 들기 자리로 끌려오고, 그 자리에서 손에 든 모양으로 바뀐다 (크기 그대로)
        Vector3 target = holdable ? picker.HeldLoot.GetHoldWorldPosition() : hand;
        visual.position = Vector3.Lerp(pullStartPosition, target, eased);
        if (!holdable)
        {
            // 손에 쥐어지며 작아진다 (주머니에 넣는 느낌). 번쩍임 없이.
            visual.localScale = visualBaseScale * (1f - eased * 0.8f);
        }

        if (t >= 1f)
        {
            EndAction(pickedUp: true);
        }
    }

    // 이 보물을 줍고 손에 들 수 있는지: 진짜 보물이고, 가방에 들어가는 종류이고, 줍는 사람에게 HeldLoot가 있다.
    private bool CanBeHeld()
    {
        return phantom == null && goesToBag && picker != null && picker.HeldLoot != null
               && LootHoldInfo.IsHoldable(lootKind);
    }

    private void EndAction(bool pickedUp)
    {
        PlayerInteractor finishedPicker = picker;
        bool hold = pickedUp && CanBeHeld();
        if (picker != null)
        {
            if (picker.Pose != null)
            {
                // 주웠으면 손을 등 뒤 배낭 쪽으로 가져가며 자세를 푼다 (넣는 동작). 손에 드는 보물은 손을 그대로 두고 자세만 푼다.
                picker.Pose.ClearPose(pickedUp && !hold);
            }
            picker.FinishInteraction(this);
        }
        picker = null;
        enabled = false;

        if (!pickedUp)
        {
            phase = Phase.Idle;
            return;
        }
        // 주운 보물만 끈다. 주변(흙더미, 바위)은 남아서 "여기 뭔가 있었다"는 흔적이 된다.
        // Destroy 대신 SetActive(false): 가비지가 없고, 나중에 풀로 재사용할 수 있다.
        phase = Phase.Done;
        if (hold)
        {
            // 보물 모양을 복사해 손에 쥐여 준다. 원래 모양은 끄고 주변(항아리·지팡이)만 남긴다.
            // Instantiate는 줍는 순간 한 번뿐이라 가비지가 문제되지 않는다.
            GameObject copy = Instantiate(visual.gameObject, visual.position, visual.rotation);
            copy.name = "HeldCopy";
            finishedPicker.HeldLoot.BeginHolding(lootKind, copy.transform);
        }
        visual.gameObject.SetActive(false);
    }

    private void ResetVisual()
    {
        if (visual == null)
        {
            return;
        }
        visual.localPosition = visualBasePosition;
        visual.localScale = visualBaseScale;
        visual.gameObject.SetActive(true);
    }
}
