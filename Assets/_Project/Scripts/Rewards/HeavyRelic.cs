// =============================================================================
// HeavyRelic.cs
// 역할: 두 팔로 안고 날라야 하는 무거운 유물 (흙 항아리). 캠프 안에 내려놓으면 나른 사람 주머니에 돈이 들어가고,
//       나른 사람의 기여도가 오른다.
// 붙이는 곳: 유물 오브젝트 (맵 빌더가 만든다). 자식으로 Visual(겉모습), Grip(두 손이 잡는 곳)이 있다.
//
// 들고 있는 동안:
//   - 느리게 걷고(기본 55%) 점프를 못 한다. 뒤에서 봐도 "저 사람 뭘 안고 간다"가 보인다.
//   - 맞으면 그 자리에 떨어뜨린다. 떨어진 유물은 누구나 다시 들 수 있다 (남이 가로채 캠프에 가져가면 기여도는 그 사람 것).
//   - 낭떠러지 아래로 떨어뜨리면 처음 자리로 돌아간다 (영영 잃어버리지 않게).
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
    }

    [Header("연결 (맵 빌더가 채움)")]
    [SerializeField, Tooltip("유물 번호 (서버 역할의 장부 번호)")]
    private int relicId;

    [SerializeField, Tooltip("보상 서버 역할")]
    private RewardAuthority authority;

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

    // 땅을 찾을 때 위에서 아래로 쏘는 광선 길이 (미터)
    private const float GroundProbeHeight = 2f;
    private const float GroundProbeLength = 6f;

    private Phase phase = Phase.Resting;
    private float phaseTime;
    private PlayerInteractor carrier;
    private Vector3 homePosition;
    private Quaternion homeRotation;
    private Vector3 moveFromPosition;
    private Quaternion moveFromRotation;
    private Vector3 moveToPosition;
    private Quaternion moveToRotation;

    private void Awake()
    {
        homePosition = transform.position;
        homeRotation = transform.rotation;
        enabled = false;
    }

    public override string GetPromptKey(PlayerInteractor who)
    {
        if (phase == Phase.Carried)
        {
            // 캠프 안이면 "캠프에 내려놓기"로 안내해서 어디에 둬야 하는지 알게 한다 (캠프 위치는 공개 정보).
            return authority != null && authority.IsInsideCamp(who.transform.position) ? "interact.deliver" : "interact.putdown";
        }
        return "interact.carry";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        if (phase == Phase.Carried)
        {
            return carrier == who;
        }
        return phase == Phase.Resting && who.CarriedRelic == null;
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        if (phase == Phase.Carried && carrier == who)
        {
            BeginLowering();
            return;
        }
        if (authority == null || !authority.TryTakeRelic(who.PlayerId, relicId))
        {
            who.FinishInteraction(this); // 다른 사람이 먼저 들었다
            return;
        }

        carrier = who;
        who.CarriedRelic = this;
        phase = Phase.Lifting;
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
            who.Pose.SetPose(ActionPoseKind.TwoHandGrip, grip, gripHalfWidth);
        }

        moveFromPosition = transform.position;
        moveFromRotation = transform.rotation;
    }

    private void Update()
    {
        phaseTime += Time.deltaTime;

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

    private void FinishLifting()
    {
        phase = Phase.Carried;
        enabled = false;
        // 플레이어 가슴 앞 자리의 자식으로 붙인다. 이제 플레이어가 움직이면 저절로 따라온다.
        transform.SetParent(carrier.CarryAnchor, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;

        carrier.Movement.SetCarryLimits(carrySpeedMultiplier, true);
        if (carrier.Pose != null)
        {
            carrier.Pose.SetPose(ActionPoseKind.TwoHandCarry, grip, gripHalfWidth);
        }
        // 행동은 끝나서 다시 걸을 수 있다 (안고 걷기 자세는 유지).
        carrier.FinishInteraction(this);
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
            carrier.Pose.SetPose(ActionPoseKind.TwoHandGrip, grip, gripHalfWidth);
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

    private void ReleaseFromCarrier(PlayerInteractor who, bool tryDeliver)
    {
        enabled = false;
        carrier = null;
        who.CarriedRelic = null;
        who.Movement.SetCarryLimits(1f, false);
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
        solidCollider.enabled = true;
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
