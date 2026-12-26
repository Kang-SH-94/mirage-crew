// =============================================================================
// HeavyRelic.cs
// 역할: 유물 하나 (고대 유적에서 나온 가면 조각, 석판, 우상 머리, 별자리 원반 중 하나). 크기에 따라 다루는 법이 다르다:
//       큰 유물(석판, 우상 머리) = 두 팔로 안고 날라야 하는 무거운 유물 (아래 설명).
//       작은 유물(가면 조각, 별자리 원반) = 한 손으로 집어 가방에 넣는다 (RelicSizeInfo가 정한다). 가방에 든 동안은 맵에서 숨겨 두고,
//         야영지에서 가방 창의 [사용]으로 꺼내 바치면 발 앞에 놓이며 바침이 된다 (TryDeliverStashed). 서버 장부에서는 계속 "내가 든 유물"이다.
//       (원래 설명) 두 팔로 안고 날라야 하는 무거운 유물 (고대 유적에서 나온 가면 조각, 석판, 우상 머리, 별자리 원반 중 하나).
//       캠프 안에 내려놓으면 나른 사람의 기여도가 오르고, 다음 지역의 길잡이가 밝아지며, 바친 사람만 속삭임을 받는다.
//       (보상 계산은 서버 역할 RewardAuthority가 한다. 바로 받는 골드는 없다)
// 붙이는 곳: 유물 오브젝트 (맵 빌더가 만든다). 자식으로 Visual(겉모습), Grip(두 손이 잡는 곳)이 있다.
//
// 들고 있는 동안:
//   - 진실의 유물: 환각 중이면 가짜가 평소보다 또렷이 흔들려 보인다 (RelicCarryState → HallucinationWobble).
//   - 느리게 걷고(기본 55%) 점프를 못 한다. 뒤에서 봐도 "저 사람 뭘 안고 간다"가 보인다.
//   - 맞으면 그 자리에 떨어뜨린다. 떨어진 유물은 누구나 다시 들 수 있다 (남이 가로채 캠프에 가져가면 기여도는 그 사람 것).
//   - 낭떠러지 아래로 떨어뜨리면 처음 자리로 돌아간다 (영영 잃어버리지 않게).
//
// 멀티: 남이 들고 있는 유물은 그 사람의 네트워크 대원(NetworkCrewAvatar) 가슴 앞을 따라간다 (ApplyCarriedByOther).
//       남이 내려놓거나 캠프에 가져다 놓으면 서버 역할이 알려 준 자리로 옮긴다 (ApplyPlacedByOther).
//       참가자 PC에서는 들기를 먼저 보여 주고, 방장 PC가 거절하면(남이 먼저 들었다) ApplyDenied로 되돌린다.
//
// 성능: 들거나 내려놓는 짧은 순간에만 Update를 돌린다. 들고 다닐 때는 플레이어의 자식으로 붙어서 따라가므로 계산이 없다.
// =============================================================================
using UnityEngine;

public class HeavyRelic : Interactable
{
    private enum Phase
    {
        Resting,      // 땅에 놓여 있다
        Lifting,      // 들어 올리는 중
        Carried,      // 안고 다니는 중
        Lowering,     // 내려놓는 중
        Delivered,    // 캠프에 도착 (더는 못 든다)
        Stashed,      // 작은 유물: 내 가방에 들어 있다 (맵에서는 숨김)
        StashedByOther, // 작은 유물: 남의 가방에 들어 있다 (내 화면에서는 숨김)
    }

    [Header("연결 (맵 빌더가 채움)")]
    [SerializeField, Tooltip("유물 번호 (서버 역할의 장부 번호)")]
    private int relicId;

    [SerializeField, Tooltip("보상 서버 역할")]
    private RewardAuthority authority;

    [SerializeField, Tooltip("겉모습의 놓임/안음 자세 (밑이 납작하지 않게 눕혀 둔다). 비어 있으면 자세를 바꾸지 않는다")]
    private RelicRestPose restPose;

    [SerializeField, Tooltip("두 손이 잡는 곳 (항아리 허리 양옆의 가운데)")]
    private Transform grip;

    [SerializeField, Tooltip("놓여 있을 때 다른 사람이 부딪히는 충돌체. 들고 있는 동안은 끈다")]
    private Collider solidCollider;

    [Header("들기")]
    [SerializeField, Range(0.2f, 1f), Tooltip("들고 있을 때 이동 속도 배율. 0.55 = 55%")]
    private float carrySpeedMultiplier = 0.55f;

    [SerializeField, Tooltip("들어 올리는 시간 (초). 무거워 보이게 너무 짧지 않게")]
    private float liftSeconds = 0.7f;

    [SerializeField, Tooltip("내려놓는 시간 (초)")]
    private float lowerSeconds = 0.5f;

    [SerializeField, Tooltip("내려놓는 자리: 몸 앞 이 거리 (미터)")]
    private float putDownDistance = 0.85f;

    [SerializeField, Tooltip("두 손 사이 거리의 절반 (미터). 항아리 폭에 맞춘다")]
    private float gripHalfWidth = 0.27f;

    [SerializeField, Tooltip("남이 들고 있을 때 그 사람 몸 가운데 기준 유물 자리 (미터). 내 캐릭터의 CarryAnchor와 같게: 아래로 0.4, 앞으로 0.62")]
    private Vector3 remoteCarryOffset = new Vector3(0f, -0.4f, 0.62f);

    // 땅을 찾을 때 위에서 아래로 쏘는 광선 길이 (미터)
    private const float GroundProbeHeight = 2f;
    private const float GroundProbeLength = 6f;

    [Header("작은 유물 (가방에 넣는 쪽)")]
    [SerializeField, Min(0.1f), Tooltip("작은 유물을 집을 때 서는 거리 (맵 빌더가 정한 줍기 거리와 같게, 미터)")]
    private float stashStandDistance = 0.75f;

    [SerializeField, Min(0.1f), Tooltip("작은 유물을 집으려 손을 뻗는 시간 (초). 가방에 넣는 짧은 동작이라 안아 올리기보다 빠르다")]
    private float stashReachSeconds = 0.5f;

    [SerializeField, Min(0.05f), Tooltip("집은 유물이 손으로 들어와 가방으로 사라지는 시간 (초)")]
    private float stashPullSeconds = 0.25f;

    // 내 가방에 들어 있는 작은 유물들. 바칠 때 종류로 찾는다. 판이 새로 시작되면 ResetToStart가 비운다.
    // 정적 목록인 이유: 가방 창·ItemUser가 유물 오브젝트를 직접 모르기 때문이다. 항목은 많아야 둘이라 가볍다.
    private static readonly System.Collections.Generic.List<HeavyRelic> stashedByMe = new System.Collections.Generic.List<HeavyRelic>(2);

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        stashedByMe.Clear(); // 에디터에서 도메인 리로드를 끄고 실행해도 지난 판의 목록이 남지 않게
    }

    private Phase phase = Phase.Resting;
    private Vector3 baseScale = Vector3.one;
    private float phaseTime;
    private PlayerInteractor carrier;
    private Vector3 homePosition;
    private Quaternion homeRotation;
    private Vector3 moveFromPosition;
    private Quaternion moveFromRotation;
    private Vector3 moveToPosition;
    private Quaternion moveToRotation;
    // 남이 들고 있을 때 따라갈 대상 (그 사람의 네트워크 대원). 내가 들 때는 비어 있다.
    private Transform remoteCarrier;
    // 남을 따라가는 중인지. 대원이 지워지면 remoteCarrier가 null처럼 보여서, 따로 표시를 둔다.
    private bool followsRemoteCarrier;

    private void Awake()
    {
        homePosition = transform.position;
        homeRotation = transform.rotation;
        baseScale = transform.localScale;
    }

    /// <summary>이 유물의 종류 (번호로 정해진다. 서버 역할도 같은 규칙으로 종류를 정한다).</summary>
    private RelicKind Kind => RelicRules.KindForIndex(relicId);

    /// <summary>작은 유물이라 가방에 넣는지 (false면 두 팔로 안고 간다).</summary>
    private bool IsSmall => RelicSizeInfo.IsSmall(Kind);

    private void Start()
    {
        // Update는 필요할 때만 돈다. 꺼 두는 일은 Awake가 아니라 여기서 한다:
        // Awake에서 끄면 Unity가 Start를 켜질 때까지 부르지 않아, 아래 알림 등록·번호 등록이 영영 안 됐다 (2026-12-13 테스트: 획득 카드·상자 금액 안 뜸).
        enabled = false;
        // 서버 역할에 번호로 등록한다 (남이 들었다·내려놓았다는 소식을 번호로 찾으려고).
        if (authority != null)
        {
            authority.RegisterRelic(relicId, this);
        }
    }

    /// <summary>지금 남이 들고 있는지 (멀티에서 다른 사람 대원을 따라가는 중)</summary>
    public bool IsCarriedByOther => followsRemoteCarrier;

    // ---------------------------------------------------------------- 멀티: 서버가 알려 준 소식

    /// <summary>
    /// 멀티: 다른 사람이 이 유물을 들었다. 그 사람 대원(carrierBody)의 가슴 앞을 따라간다.
    /// 내가 들고 있다고 먼저 보여 주던 중이면(동시에 손을 뻗었다) 방장 PC의 판정을 따라 내려놓는다.
    /// </summary>
    public void ApplyCarriedByOther(Transform carrierBody)
    {
        if (phase == Phase.Stashed)
        {
            return; // 내가 가방에 넣은 유물: 서버가 돌려준 내 소식이다
        }
        if (IsSmall)
        {
            // 작은 유물은 남의 가방에 들어간 것이라 가슴 앞에 안 보인다. 내려놓거나 바치면 ApplyPlacedByOther가 다시 보여 준다.
            if (carrier != null)
            {
                DetachFromLocalCarrier();
            }
            phase = Phase.StashedByOther;
            gameObject.SetActive(false);
            return;
        }
        if (carrier != null)
        {
            DetachFromLocalCarrier();
        }
        if (carrierBody == null)
        {
            // 대원을 못 찾았다 (이미 나갔다). 제자리에 둔다. 곧 서버가 놓인 자리를 알려 준다.
            return;
        }
        remoteCarrier = carrierBody;
        followsRemoteCarrier = true;
        SetPose(held: true);
        phase = Phase.Carried;
        solidCollider.enabled = false;
        enabled = true; // Update가 따라간다
    }

    /// <summary>
    /// 멀티: 다른 사람이 이 유물을 이 자리에 내려놓았다 (delivered면 캠프에 도착해서 더는 못 든다).
    /// </summary>
    public void ApplyPlacedByOther(Vector3 position, float yawDegrees, bool delivered)
    {
        if (carrier != null)
        {
            DetachFromLocalCarrier();
        }
        ClearLocalStash(); // 내 가방에 있던 유물을 서버가 바닥에 내렸다 (나가기, 추방 등). 가방에서도 뺀다
        RevealIfHidden();
        remoteCarrier = null;
        followsRemoteCarrier = false;
        enabled = false;
        transform.SetParent(null, true);
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDegrees, 0f));
        SetPose(held: false);
        solidCollider.enabled = true;
        phase = delivered ? Phase.Delivered : Phase.Resting;
    }

    /// <summary>
    /// 멀티 참가자 PC: 내가 캠프에 내려놓은 유물을 방장 PC가 "도착"으로 인정했다. 더는 못 들게 한다.
    /// (내려놓는 동작은 이미 끝나서 자리는 그대로 둔다)
    /// </summary>
    public void MarkDeliveredIfResting()
    {
        if (phase == Phase.Resting)
        {
            phase = Phase.Delivered;
        }
    }

    /// <summary>
    /// 멀티 참가자 PC: 방장 PC가 내 "들기"를 거절했다 (남이 먼저 들었거나 이미 캠프에 있다).
    /// 들던 유물을 처음 자리에 내려놓고 손을 뗀다.
    /// </summary>
    public void ApplyDenied()
    {
        if (carrier == null)
        {
            return; // 이미 서버 소식(남이 들었다 등)으로 정리됐다
        }
        DetachFromLocalCarrier();
        PlaceOnGroundOrHome(moveFromPosition, moveFromRotation);
        phase = Phase.Resting;
    }

    /// <summary>
    /// 방장 PC: 이 유물을 들고 있던 참가자가 방을 나갔다. 따라가던 자리 아래 땅에 떨어뜨린다.
    /// 떨어진 자리를 돌려준다 (다른 사람들에게 알려 주려고).
    /// </summary>
    public void DropFromLeaver(out Vector3 position, out float yawDegrees)
    {
        RevealIfHidden();
        remoteCarrier = null;
        followsRemoteCarrier = false;
        enabled = false;
        Vector3 ground = FindGround(transform.position, out bool found);
        PlaceOnGroundOrHome(ground, Quaternion.Euler(0f, transform.eulerAngles.y, 0f), forceHome: !found);
        phase = Phase.Resting;
        position = transform.position;
        yawDegrees = transform.eulerAngles.y;
    }

    /// <summary>방에 들어가거나 나와서 판이 새로 시작될 때: 처음 자리로 되돌린다.</summary>
    public void ResetToStart()
    {
        if (carrier != null)
        {
            DetachFromLocalCarrier();
        }
        ClearLocalStash();
        RevealIfHidden();
        remoteCarrier = null;
        followsRemoteCarrier = false;
        enabled = false;
        transform.SetParent(null, true);
        PlaceOnGroundOrHome(homePosition, homeRotation, forceHome: true);
        phase = Phase.Resting;
    }

    public override string GetPromptKey(PlayerInteractor who)
    {
        if (phase == Phase.Carried)
        {
            // 캠프 안이면 "캠프에 내려놓기"로 안내해서 어디에 둬야 하는지 알게 한다 (캠프 위치는 공개 정보).
            return authority != null && authority.IsInsideCamp(who.transform.position) ? "interact.deliver" : "interact.putdown";
        }
        // 추방된 "길 잃은 자"는 태양의 가면 조각을 들 수 없다. 안내 글자로 이유를 알린다 (방장도 한 번 더 막는다)
        if (ExileVoteAuthority.IsLocalPlayerExiled)
        {
            return "interact.relic.exiled";
        }
        // 작은 유물은 "가방에 넣기", 큰 유물은 "들기"로 안내해서 줍기 전에 어떻게 다룰지 알게 한다.
        if (IsSmall)
        {
            return IsStashBagFull() ? "interact.pickup.full" : "interact.stash";
        }
        return "interact.carry";
    }

    // 보물 칸이 가득인지 (작은 유물도 보물 칸을 쓴다).
    private static bool IsStashBagFull()
    {
        PlayerInventory inventory = PlayerInventory.Local;
        return inventory != null && inventory.Data != null && inventory.Data.GetLootFreeSpace() <= 0;
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        if (phase == Phase.Carried)
        {
            return carrier == who;
        }
        return phase == Phase.Resting && who.CarriedRelic == null && who.CarriedStatue == null && (who.HeldLoot == null || !who.HeldLoot.IsHolding);
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        if (phase == Phase.Carried && carrier == who)
        {
            BeginLowering();
            return;
        }
        if (ExileVoteAuthority.IsLocalPlayerExiled)
        {
            who.FinishInteraction(this);
            return;
        }
        bool small = IsSmall;
        if (small && IsStashBagFull())
        {
            // 가방이 가득이라 손을 뻗지 않고 안내만 띄운다 (서버에 "내가 든다"를 알리기 전에 막는다)
            PlayerInventory.Local.ShowNotice("loot.bagFull");
            who.FinishInteraction(this);
            return;
        }
        if (authority == null || !authority.TryTakeRelic(who.PlayerId, relicId))
        {
            who.FinishInteraction(this); // 다른 사람이 먼저 들었다
            return;
        }
        if (small)
        {
            BeginStashing(who);
            return;
        }

        carrier = who;
        who.CarriedRelic = this;
        phase = Phase.Lifting;
        AudioDirector.PlaySfx(SfxNames.RelicLift, transform.position);
        phaseTime = 0f;
        enabled = true;
        solidCollider.enabled = false; // 안고 있는 동안 내 몸과 부딪히지 않게

        // 항아리 쪽에서 반 걸음 떨어진 곳에 서서 허리를 숙여 잡는다
        Vector3 away = who.transform.position - transform.position;
        away.y = 0f;
        Vector3 standPoint = transform.position + (away.sqrMagnitude > 0.0001f ? away.normalized : -transform.forward) * putDownDistance;
        who.BeginAction(true, standPoint, transform.position);
        if (who.Pose != null)
        {
            who.Pose.SetPose(ActionPoseKind.TwoHandGrip, grip, gripHalfWidth, true);
        }

        moveFromPosition = transform.position;
        moveFromRotation = transform.rotation;
    }

    public override void Interrupt(PlayerInteractor who)
    {
        // 작은 유물을 집으려 손을 뻗는 중에 맞으면 못 집는다 (서버에 내려놓았다고 알리고 제자리에 둔다).
        // 손이 이미 닿아 끌려오는 중이면 그대로 끝낸다 (TreasurePickup과 같은 규칙).
        if (phase == Phase.Lifting && IsSmall && carrier == who && phaseTime < stashReachSeconds)
        {
            DetachFromLocalCarrier();
            authority.ReleaseRelic(who.PlayerId, relicId);
            phase = Phase.Resting;
        }
    }

    private void Update()
    {
        phaseTime += Time.deltaTime;

        if (followsRemoteCarrier)
        {
            FollowRemoteCarrier();
            return;
        }
        if (phase == Phase.Lifting && IsSmall)
        {
            UpdateStashing();
            return;
        }
        if (phase == Phase.Lifting)
        {
            // 처음 0.3초는 허리를 숙여 손을 대는 시간, 그 뒤에 들어 올린다 (바로 뜨면 무게감이 없다).
            float t = Mathf.Clamp01((phaseTime - 0.3f) / Mathf.Max(0.01f, liftSeconds - 0.3f));
            float eased = Mathf.SmoothStep(0f, 1f, t);
            Transform anchor = carrier.CarryAnchor;
            transform.position = Vector3.Lerp(moveFromPosition, anchor.position, eased);
            transform.rotation = Quaternion.Slerp(moveFromRotation, anchor.rotation, eased);
            if (t >= 1f)
            {
                FinishLifting();
            }
        }
        else if (phase == Phase.Lowering)
        {
            float t = Mathf.Clamp01(phaseTime / lowerSeconds);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            transform.position = Vector3.Lerp(moveFromPosition, moveToPosition, eased);
            transform.rotation = Quaternion.Slerp(moveFromRotation, moveToRotation, eased);
            if (t >= 1f)
            {
                FinishLowering();
            }
        }
    }

    // ---------------------------------------------------------------- 작은 유물: 집어서 가방에 넣기

    // 서버가 "내가 든다"를 인정한 뒤: 한 손을 뻗어 집는다. 두 팔로 안지 않으므로 손은 바로 자유로워진다.
    private void BeginStashing(PlayerInteractor who)
    {
        carrier = who;
        phase = Phase.Lifting;
        phaseTime = 0f;
        enabled = true;
        solidCollider.enabled = false;
        AudioDirector.PlaySfx(SfxNames.Pickup, transform.position);

        Vector3 away = who.transform.position - transform.position;
        away.y = 0f;
        Vector3 standPoint = transform.position + (away.sqrMagnitude > 0.0001f ? away.normalized : -transform.forward) * stashStandDistance;
        who.BeginAction(true, standPoint, transform.position);
        if (who.Pose != null)
        {
            who.Pose.SetPose(ActionPoseKind.OneHandReach, grip);
        }
        moveFromPosition = transform.position;
        moveFromRotation = transform.rotation;
    }

    // 손을 뻗는 동안은 제자리, 닿으면 손으로 끌려오며 작아져 가방으로 들어간다 (TreasurePickup의 줍기와 같은 느낌).
    private void UpdateStashing()
    {
        if (phaseTime < stashReachSeconds)
        {
            return;
        }
        float t = Mathf.Clamp01((phaseTime - stashReachSeconds) / stashPullSeconds);
        float eased = Mathf.SmoothStep(0f, 1f, t);
        Vector3 hand = carrier.Pose != null ? carrier.Pose.RightHandPosition : carrier.transform.position;
        transform.position = Vector3.Lerp(moveFromPosition, hand, eased);
        transform.localScale = baseScale * (1f - eased * 0.8f); // 손에 쥐어지며 작아진다. 번쩍임 없이
        if (t >= 1f)
        {
            FinishStashing();
        }
    }

    private void FinishStashing()
    {
        PlayerInteractor who = carrier;
        enabled = false;
        carrier = null;
        if (who.Pose != null)
        {
            who.Pose.ClearPose(true); // 손을 등 뒤 배낭 쪽으로 가져가며 푼다 (넣는 동작)
        }

        PlayerInventory inventory = PlayerInventory.Local;
        bool stored = RelicSizeInfo.TryGetItemKind(Kind, out ItemKind item) && inventory != null && inventory.Data != null
                      && inventory.Data.TryAdd(item, 1, out int _);
        if (!stored)
        {
            // 그 사이 가방이 찼다 (드문 경우). 서버에 "내려놓았다"를 알리고 제자리에 둔다.
            transform.localScale = baseScale;
            transform.position = moveFromPosition;
            solidCollider.enabled = true;
            authority.ReleaseRelic(who.PlayerId, relicId);
            phase = Phase.Resting;
            who.FinishInteraction(this);
            return;
        }

        stashedByMe.Add(this);
        phase = Phase.Stashed;
        transform.localScale = baseScale;   // 다시 꺼낼 때 원래 크기로 나오게 (숨기기 전에 되돌린다)
        gameObject.SetActive(false);        // 가방에 있는 동안 맵에서 숨긴다. 서버 장부에서는 계속 내가 든 유물이다
        ShowStashCard(item);
        who.FinishInteraction(this);
    }

    // 가방에 넣으면 "무슨 유물인지, 어떻게 바치는지"를 카드로 알린다 (이름과 설명은 가방 아이템 번역을 쓴다)
    private static void ShowStashCard(ItemKind item)
    {
        PlayerInventory inventory = PlayerInventory.Local;
        if (inventory != null)
        {
            inventory.ShowPickupCard(PlayerInventory.GetItemName(item), Localization.Get("item." + (int)item + ".desc"),
                new Color(0.82f, 0.62f, 0.30f), item);
        }
    }

    /// <summary>
    /// 가방 창·ItemUser가 부른다: 야영지 안에서 가방의 작은 유물을 꺼내 바친다.
    /// 성공하면 true. 실패하면 이유를 안내 글자 키로 돌려준다 (야영지 밖, 가방에 없음).
    /// </summary>
    public static bool TryDeliverStashed(PlayerInteractor who, ItemKind item, out string failNoticeKey)
    {
        failNoticeKey = null;
        if (!RelicSizeInfo.TryGetRelicKind(item, out RelicKind kind))
        {
            return false;
        }
        HeavyRelic found = null;
        for (int i = 0; i < stashedByMe.Count; i++)
        {
            if (stashedByMe[i] != null && stashedByMe[i].Kind == kind)
            {
                found = stashedByMe[i];
                break;
            }
        }
        if (found == null)
        {
            return false;
        }
        if (found.authority == null || !found.authority.IsInsideCamp(who.transform.position))
        {
            failNoticeKey = "relic.needCamp"; // 캠프 위치는 공개 정보라 이유를 알려 줘도 된다
            return false;
        }
        found.DeliverFromBag(who, item);
        return true;
    }

    // 가방에서 꺼내 발 앞 땅에 내려놓고, 바로 서버에 "바친다"를 요청한다 (큰 유물을 캠프에 내려놓는 것과 같은 규칙).
    private void DeliverFromBag(PlayerInteractor who, ItemKind item)
    {
        PlayerInventory inventory = PlayerInventory.Local;
        if (inventory == null || inventory.Data == null || !inventory.Data.TryRemove(item, 1))
        {
            return;
        }
        stashedByMe.Remove(this);

        // 발 앞에 놓되, 그 자리가 캠프 밖이면(캠프 가장자리) 내 발밑에 놓는다.
        Vector3 front = who.transform.position + who.transform.forward * 0.9f;
        if (!authority.IsInsideCamp(front))
        {
            front = who.transform.position;
        }
        Vector3 ground = FindGround(front, out bool found);
        Quaternion rotation = Quaternion.Euler(0f, who.transform.eulerAngles.y, 0f);
        gameObject.SetActive(true);
        transform.localScale = baseScale;
        PlaceOnGroundOrHome(found ? ground : front, rotation, forceHome: false);
        AudioDirector.PlaySfx(SfxNames.RelicLift, transform.position);

        if (authority.TryDeliverRelic(who.PlayerId, relicId, transform.position))
        {
            phase = Phase.Delivered; // 캠프에 전시된다. 더는 못 든다.
        }
        else
        {
            authority.ReleaseRelic(who.PlayerId, relicId);
            phase = Phase.Resting;
        }
    }

    // 내 가방에 들어 있던 상태라면 가방에서 빼고 목록에서 지운다 (서버가 유물을 바닥에 내렸거나 판이 새로 시작될 때).
    private void ClearLocalStash()
    {
        if (phase != Phase.Stashed)
        {
            return;
        }
        stashedByMe.Remove(this);
        PlayerInventory inventory = PlayerInventory.Local;
        if (inventory != null && inventory.Data != null && RelicSizeInfo.TryGetItemKind(Kind, out ItemKind item))
        {
            inventory.Data.TryRemove(item, 1);
        }
    }

    // 숨겨져 있던 작은 유물을 다시 보이게 한다 (놓였다, 떨어졌다, 판이 새로 시작됐다).
    private void RevealIfHidden()
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }
        transform.localScale = baseScale;
    }

    private void FinishLifting()
    {
        phase = Phase.Carried;
        enabled = false;
        // 플레이어 가슴 앞 자리의 자식으로 붙인다. 이제 플레이어가 움직이면 저절로 따라온다.
        transform.SetParent(carrier.CarryAnchor, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;

        SetPose(held: true); // 들어 올리면 안은 사람 쪽으로 세워진다
        carrier.Movement.SetCarryLimits(carrySpeedMultiplier, true);
        ShowRelicCard();
        RelicCarryState.SetLocalCarrying(true); // 진실의 유물: 환각의 가짜가 더 또렷이 흔들려 보인다
        if (carrier.Pose != null)
        {
            carrier.Pose.SetPose(ActionPoseKind.TwoHandCarry, grip, gripHalfWidth, true);
        }
        // 행동은 끝나서 다시 걸을 수 있다 (안고 걷기 자세는 유지).
        carrier.FinishInteraction(this);
    }

    // 들어 올리면 "무슨 유물인지, 무슨 효과인지"를 카드로 알린다 (예전엔 이름 없이 들기만 해서 정체를 몰랐다)
    private void ShowRelicCard()
    {
        PlayerInventory inventory = PlayerInventory.Local;
        if (inventory == null)
        {
            return;
        }
        int kindNumber = (int)RelicRules.KindForIndex(relicId);
        inventory.ShowPickupCard(Localization.Get("relic." + kindNumber + ".name"), Localization.Get("relic." + kindNumber + ".desc"),
            new Color(0.82f, 0.62f, 0.30f));
    }

    private void BeginLowering()
    {
        phase = Phase.Lowering;
        phaseTime = 0f;
        enabled = true;
        carrier.BeginAction(false, Vector3.zero, carrier.transform.position + carrier.transform.forward);
        if (carrier.Pose != null)
        {
            // 내려놓는 동안은 다시 "잡기" 자세: 항아리가 내려가는 만큼 허리를 숙인다
            carrier.Pose.SetPose(ActionPoseKind.TwoHandGrip, grip, gripHalfWidth, true);
        }

        transform.SetParent(null, true);
        moveFromPosition = transform.position;
        moveFromRotation = transform.rotation;
        Vector3 front = carrier.transform.position + carrier.transform.forward * putDownDistance;
        moveToPosition = FindGround(front, out bool found);
        if (!found)
        {
            moveToPosition = front; // 땅이 없으면(낭떠러지) 일단 앞에 두고, 끝날 때 처음 자리로 돌린다
        }
        moveToRotation = Quaternion.Euler(0f, carrier.transform.eulerAngles.y, 0f);
    }

    private void FinishLowering()
    {
        PlayerInteractor who = carrier;
        PlaceOnGroundOrHome(moveToPosition, moveToRotation);
        ReleaseFromCarrier(who, tryDeliver: true);
        who.FinishInteraction(this);
    }

    /// <summary>
    /// 맞거나 쓰러졌을 때 PlayerInteractor가 부른다. 내려놓는 동작 없이 바로 발 앞에 떨어뜨린다.
    /// </summary>
    public void DropImmediately(PlayerInteractor who)
    {
        if (carrier != who || (phase != Phase.Carried && phase != Phase.Lifting && phase != Phase.Lowering))
        {
            return;
        }
        bool wasActing = phase != Phase.Carried;
        transform.SetParent(null, true);
        Vector3 front = who.transform.position + who.transform.forward * 0.6f;
        Vector3 ground = FindGround(front, out bool found);
        if (found)
        {
            PlaceOnGroundOrHome(ground, Quaternion.Euler(0f, who.transform.eulerAngles.y + 20f, 0f));
        }
        else
        {
            PlaceOnGroundOrHome(transform.position, transform.rotation, forceHome: true);
        }
        // 떨어뜨린 것은 돈이 되지 않는다 (캠프 안이라도 "내려놓기"를 해야 한다)
        ReleaseFromCarrier(who, tryDeliver: false);
        if (wasActing)
        {
            who.FinishInteraction(this);
        }
    }

    // 남의 대원 가슴 앞으로 옮긴다. 자식으로 붙이지 않는 이유: 그 사람이 나가서 대원이 지워지면
    // 자식인 유물까지 같이 지워지기 때문이다. 대원이 사라지면(null) 그 자리 땅에 떨어뜨린다.
    private void FollowRemoteCarrier()
    {
        // Unity 오브젝트는 지워지면 == null이 참이 된다.
        if (remoteCarrier == null)
        {
            DropFromLeaver(out _, out _);
            return;
        }
        Vector3 position = remoteCarrier.position + remoteCarrier.rotation * remoteCarryOffset;
        transform.SetPositionAndRotation(position, remoteCarrier.rotation);
    }

    // 내 캐릭터가 들고 있던(또는 들던·내려놓던) 상태를 모두 풀어 준다. 서버 소식을 따를 때 쓴다.
    private void DetachFromLocalCarrier()
    {
        PlayerInteractor who = carrier;
        bool wasActing = phase != Phase.Carried;
        transform.SetParent(null, true);
        transform.localScale = baseScale; // 작은 유물을 집다 만 경우 줄어든 크기를 되돌린다
        enabled = false;
        carrier = null;
        who.CarriedRelic = null;
        who.Movement.SetCarryLimits(1f, false);
        RelicCarryState.SetLocalCarrying(false);
        if (who.Pose != null)
        {
            who.Pose.ClearPose();
        }
        if (wasActing)
        {
            who.FinishInteraction(this);
        }
        solidCollider.enabled = true;
    }

    private void ReleaseFromCarrier(PlayerInteractor who, bool tryDeliver)
    {
        enabled = false;
        carrier = null;
        who.CarriedRelic = null;
        who.Movement.SetCarryLimits(1f, false);
        RelicCarryState.SetLocalCarrying(false);
        if (who.Pose != null)
        {
            who.Pose.ClearPose();
        }

        if (tryDeliver && authority.TryDeliverRelic(who.PlayerId, relicId, transform.position))
        {
            phase = Phase.Delivered; // 캠프에 전시된다. 더는 못 든다.
        }
        else
        {
            authority.ReleaseRelic(who.PlayerId, relicId);
            phase = Phase.Resting;
        }
    }

    // 땅에 내려놓는다. 땅이 없거나 맵 아래로 떨어질 자리면 처음 자리로 돌아간다.
    private void PlaceOnGroundOrHome(Vector3 position, Quaternion rotation, bool forceHome = false)
    {
        if (forceHome || !IsGroundAt(position))
        {
            position = homePosition;
            rotation = homeRotation;
        }
        transform.SetPositionAndRotation(position, rotation);
        SetPose(held: false); // 땅에 놓인 자세: 눕거나 비스듬히
        solidCollider.enabled = true;
    }

    private void SetPose(bool held)
    {
        if (restPose != null)
        {
            restPose.SetHeld(held);
        }
    }

    private bool IsGroundAt(Vector3 position)
    {
        FindGround(position, out bool found);
        return found;
    }

    // 위에서 아래로 광선을 쏴서 땅 높이를 찾는다. 플레이어(Ignore Raycast 레이어)와 트리거는 무시한다.
    // Physics.Raycast는 결과를 struct로 돌려줘서 가비지가 생기지 않는다.
    private Vector3 FindGround(Vector3 around, out bool found)
    {
        Vector3 origin = around + Vector3.up * GroundProbeHeight;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, GroundProbeLength,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            found = true;
            // 바닥에 1cm 묻어 틈이 안 보이게 (CLAUDE.md 11번: 공중에 떠 보이면 안 된다)
            return hit.point - Vector3.up * 0.01f;
        }
        found = false;
        return around;
    }
}
