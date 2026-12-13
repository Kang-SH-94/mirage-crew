// =============================================================================
// CoopStatue.cs
// 역할: 둘이 양쪽 끝을 잡아야 들리는 "큰 석상 들것". 혼자서는 못 들고, 두 사람이 한쪽씩 잡으면 들려서 함께 옮길 수 있다.
//       캠프 근처 "내려놓는 자리"에 둘이 같이 내려놓으면 값비싼 보상을 나눠 받는다 (보상 계산은 방장 PC의 CoopCarryDirector).
//       혼자 하기(방 인원 1명)에서는 생기지 않는다: 이 오브젝트가 꺼진다 (CLAUDE.md 11번 "협동 전용은 혼자 하기에 없다").
// 붙이는 곳: 석상 들것 루트 오브젝트 (CoopStatueBuilder가 만든다). 루트 기준점 = 땅 중앙, 들것의 긴 쪽이 X축.
//           자식: GripA(-X쪽 막대 끝), GripB(+X쪽 막대 끝), Solid(걸어 다닐 때 부딪히는 충돌체).
//
// 흐름:
//   1) 한 사람이 E로 한쪽 끝을 잡는다 → 제자리에 서서 기다린다 (진행 막대 반쯤). E를 또 누르면 놓는다.
//   2) 다른 사람이 반대쪽 끝을 잡으면 방장 PC가 "들렸다"를 알린다 → 둘 다 걸을 수 있고(느리게, 점프 못 함) 석상이 둘 사이를 따라온다.
//   3) 한쪽이 E로 놓거나 맞거나 너무 멀어지면 그 자리에 내려앉는다. 내려놓는 자리 안에서 E로 놓으면 도착(보상).
//
// 판정(누가 잡았는지, 도착인지)은 방장 PC의 CoopCarryDirector가 한다. 이 스크립트는 부탁을 보내고 결과를 화면에 보여 준다.
// 석상 위치는 네트워크로 보내지 않는다: 모든 PC가 "들고 있는 두 사람의 몸" 사이 가운데로 계산해 그린다 (몸 위치는 이미 동기화된다).
// 성능: 평소 꺼 두고(enabled = false), 잡고 있거나 들려 있을 때만 Update/LateUpdate를 돌린다. 매 프레임 새 메모리 없음.
// =============================================================================
using UnityEngine;

public class CoopStatue : Interactable
{
    /// <summary>방장이 알려 주는 상태 번호 (Broadcast와 같은 값)</summary>
    public const byte StateResting = 0;
    public const byte StateWaiting = 1;
    public const byte StateLifted = 2;
    public const byte StateDelivered = 3;

    private enum Phase
    {
        Resting,
        Waiting,    // 한 사람이 잡고 기다린다
        Lifted,     // 둘이 들고 있다
        Delivered,  // 내려놓는 자리에 도착
    }

    [Header("연결 (맵 빌더가 채움)")]
    [SerializeField, Tooltip("-X쪽 막대 끝 (손이 가는 곳)")]
    private Transform gripA;

    [SerializeField, Tooltip("+X쪽 막대 끝")]
    private Transform gripB;

    [SerializeField, Tooltip("서 있을 때 걸어 다니는 사람이 부딪히는 충돌체. 들리면 끈다")]
    private Collider solidCollider;

    [Header("들기")]
    [SerializeField, Range(0.2f, 1f), Tooltip("들고 있을 때 이동 속도 배율. 0.5 = 절반. 값비싼 큰 석상이라 무겁게")]
    private float carrySpeedMultiplier = 0.5f;

    [SerializeField, Tooltip("들렸을 때 땅에서 들어 올려지는 높이 (미터). 막대가 허리 높이에 오게. 들것 막대 높이 0.25m에 더해져 손 높이가 된다")]
    private float liftHeight = 0.75f;

    [SerializeField, Tooltip("서 있는 사람 발에서 석상 루트까지 y 보정 (미터). 플레이어 기준점이 몸 가운데(발 + 1.1m)라서 그만큼 뺀다")]
    private float bodyCenterHeight = 1.1f;

    [SerializeField, Tooltip("한 사람이 잡고 기다릴 때 서는 자리: 막대 끝에서 바깥쪽으로 이만큼 (미터)")]
    private float standOutside = 0.6f;

    [SerializeField, Tooltip("두 손 사이 거리의 절반 (미터). 막대 두 개 사이 간격에 맞춘다")]
    private float gripHalfWidth = 0.3f;

    private CoopCarryDirector director;
    private int statueId = -1;
    private Phase phase = Phase.Resting;

    private ulong holderA;        // 들 때 첫 사람
    private ulong holderB;
    private bool firstSideIsB;    // 첫 사람이 +X쪽 끝을 잡았는가
    private Vector3 restPosition;
    private Quaternion restRotation;
    private Vector3 lastAxis = Vector3.right; // 두 사람이 겹쳐 방향을 못 구할 때 쓰는 마지막 방향

    // 이 PC 주인이 잡고 있을 때만 값이 있다
    private PlayerInteractor localInteractor;
    private float waitStartTime;
    private bool coopActive;

    public int StatueId => statueId;
    public bool IsLifted => phase == Phase.Lifted;
    public bool IsDelivered => phase == Phase.Delivered;

    /// <summary>CoopCarryDirector가 시작할 때 번호를 매겨 준다.</summary>
    public void Setup(CoopCarryDirector owner, int id)
    {
        director = owner;
        statueId = id;
        restPosition = transform.position;
        restRotation = transform.rotation;
        enabled = false;
    }

    /// <summary>방 인원이 바뀔 때 부른다. 혼자일 때는 석상이 아예 없다 (협동 전용 물건).</summary>
    public void RefreshCoopAvailability(bool active)
    {
        coopActive = active;
        if (gameObject.activeSelf != active)
        {
            gameObject.SetActive(active);
        }
    }

    // ---------------------------------------------------------------- 상호작용 (E)

    public override string GetPromptKey(PlayerInteractor who)
    {
        if (phase == Phase.Lifted && who == localInteractor)
        {
            return director != null && director.IsInsideDeliveryZone(transform.position) ? "interact.coop.deliver" : "interact.coop.putdown";
        }
        return "interact.coop.grab";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        if (!coopActive || phase == Phase.Delivered)
        {
            return false;
        }
        if (phase == Phase.Lifted)
        {
            return who == localInteractor; // 들고 있는 사람만 내려놓을 수 있다
        }
        // 서 있거나 한 명이 기다리는 중: 두 손이 비어 있어야 잡을 수 있다
        bool handsFree = who.CarriedRelic == null && who.CarriedStatue == null
                         && (who.HeldLoot == null || !who.HeldLoot.IsHolding);
        return handsFree && localInteractor == null;
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        if (director == null)
        {
            who.FinishInteraction(this);
            return;
        }

        if (phase == Phase.Lifted && who == localInteractor)
        {
            // 내려놓기: 방장에게 부탁한다. 내려놓는 자리 안이면 도착으로 쳐 달라고 같이 알린다.
            director.RequestRelease(statueId, director.IsInsideDeliveryZone(transform.position));
            who.FinishInteraction(this);
            return;
        }

        // 한쪽 끝 잡기. 첫 사람은 가까운 쪽 끝, 둘째는 반대쪽 끝이 된다 (방장이 순서를 정해 알려 준다).
        bool nearB = (who.transform.position - gripB.position).sqrMagnitude < (who.transform.position - gripA.position).sqrMagnitude;
        bool sideIsB = phase == Phase.Waiting ? !firstSideIsB : nearB;
        localInteractor = who;
        waitStartTime = Time.time;
        enabled = true;

        Transform grip = sideIsB ? gripB : gripA;
        Vector3 outward = (grip.position - transform.position);
        outward.y = 0f;
        outward = outward.sqrMagnitude > 0.001f ? outward.normalized : Vector3.right;
        Vector3 standPoint = grip.position + outward * standOutside;
        standPoint.y = who.transform.position.y;
        who.BeginAction(true, standPoint, grip.position);
        if (who.Pose != null)
        {
            who.Pose.SetPose(ActionPoseKind.TwoHandGrip, grip, gripHalfWidth);
        }
        if (PlayerInventory.Local != null && phase != Phase.Waiting)
        {
            PlayerInventory.Local.ShowNotice("coop.waiting");
        }
        director.RequestGrab(statueId, sideIsB);
    }

    // 기다리는 중 맞으면 놓는다. 들고 있는 중 맞으면 떨어뜨린다 (둘 다 방장에게 부탁).
    public override void Interrupt(PlayerInteractor who)
    {
        if (who == localInteractor && director != null)
        {
            director.RequestRelease(statueId, false);
        }
    }

    // 기다리는 동안 진행 막대를 반쯤 채워 "같이 들 사람을 기다리는 중"으로 보이게 한다 (HeavyFence와 같은 방식)
    public override float Progress01 => phase == Phase.Waiting && localInteractor != null && localInteractor.Active == this ? 0.5f : -1f;

    private void Update()
    {
        // 기다리는 중 E를 다시 누르면 놓는다. 잡은 바로 그 프레임의 E가 곧바로 놓기로 읽히지 않게 0.3초는 무시한다.
        if (phase == Phase.Waiting && localInteractor != null && localInteractor.Active == this
            && Time.time > waitStartTime + 0.3f && localInteractor.WasInteractPressedThisFrame)
        {
            director.RequestRelease(statueId, false);
        }
    }

    // 들려 있는 동안 두 사람 몸 사이를 따라간다. 몸이 움직인 뒤에 따라가려고 LateUpdate에서 한다.
    private void LateUpdate()
    {
        if (phase != Phase.Lifted)
        {
            return;
        }
        Transform bodyA = director.GetBody(holderA, localInteractor);
        Transform bodyB = director.GetBody(holderB, localInteractor);
        if (bodyA == null || bodyB == null)
        {
            return; // 아직 못 찾았다 (곧 방장이 놓인 자리를 알려 준다)
        }
        FollowBodies(bodyA.position, bodyB.position);
    }

    // 두 몸의 가운데에 놓고, 첫 사람 쪽이 첫 막대 끝이 되도록 돌린다.
    private void FollowBodies(Vector3 positionOfFirst, Vector3 positionOfSecond)
    {
        // 첫 사람이 -X끝(GripA)을 잡았으면 X축이 "첫 → 둘째" 방향, 아니면 반대
        Vector3 axis = firstSideIsB ? positionOfFirst - positionOfSecond : positionOfSecond - positionOfFirst;
        axis.y = 0f;
        if (axis.sqrMagnitude > 0.04f)
        {
            lastAxis = axis.normalized;
        }
        Vector3 middle = (positionOfFirst + positionOfSecond) * 0.5f;
        // 몸 기준점은 몸 가운데(발 + 1.1m)라서 발 높이로 내리고, 막대가 허리 높이에 오게 들어 올린다
        float groundY = middle.y - bodyCenterHeight;
        transform.SetPositionAndRotation(new Vector3(middle.x, groundY + liftHeight, middle.z),
            Quaternion.FromToRotation(Vector3.right, lastAxis));
    }

    /// <summary>방장 PC: 두 사람 몸 사이 거리 (너무 멀면 떨어뜨리려고). 몸을 못 찾으면 0.</summary>
    public float GetHolderDistance()
    {
        if (phase != Phase.Lifted)
        {
            return 0f;
        }
        Transform bodyA = director.GetBody(holderA, localInteractor);
        Transform bodyB = director.GetBody(holderB, localInteractor);
        if (bodyA == null || bodyB == null)
        {
            return 0f;
        }
        Vector3 offset = bodyA.position - bodyB.position;
        offset.y = 0f;
        return offset.magnitude;
    }

    /// <summary>방장 PC: 지금 자리 아래 땅에 내려놓을 자리와 방향.</summary>
    public void GetDropPose(out Vector3 position, out float yawDegrees)
    {
        Vector3 from = transform.position + Vector3.up * 1f;
        // 땅을 찾는다 (대원 레이어 제외). 못 찾으면 처음 자리로 돌려 영영 잃지 않게 한다.
        if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore))
        {
            position = hit.point;
        }
        else
        {
            position = restPosition;
        }
        yawDegrees = transform.eulerAngles.y;
    }

    // ---------------------------------------------------------------- 방장이 알려 준 상태 적용 (모든 PC)

    /// <summary>
    /// 방장이 알려 준 상태를 화면에 맞춘다. 이 PC 주인이 잡고 있었는데 상태에 내가 없으면(거절됨, 놓음, 떨어짐) 손을 놓는다.
    /// </summary>
    public void ApplyState(byte state, ulong first, ulong second, bool firstOnB, Vector3 position, float yawDegrees, int localShare)
    {
        ulong localId = director != null ? director.LocalClientId : 0;
        bool wasLifted = phase == Phase.Lifted;
        holderA = first;
        holderB = second;
        firstSideIsB = firstOnB;

        bool localHolds = localInteractor != null
            && ((state == StateLifted && (first == localId || second == localId))
                || (state == StateWaiting && first == localId));

        if (localInteractor != null && !localHolds)
        {
            EndLocal(); // 거절됐거나 놓았거나 떨어졌다
        }

        switch (state)
        {
            case StateWaiting:
                phase = Phase.Waiting;
                solidCollider.enabled = true;
                break;

            case StateLifted:
                phase = Phase.Lifted;
                solidCollider.enabled = false;
                enabled = true;
                if (localHolds)
                {
                    EnterLocalCarry(localId);
                }
                break;

            default: // 내려놓음 / 도착
                phase = state == StateDelivered ? Phase.Delivered : Phase.Resting;
                solidCollider.enabled = true;
                enabled = localInteractor != null;
                transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDegrees, 0f));
                if (wasLifted)
                {
                    AudioDirector.PlaySfx(SfxNames.StoneHit, position, 0.9f); // 쿵: 내려앉는 소리
                }
                if (state == StateDelivered && localShare > 0 && PlayerInventory.Local != null)
                {
                    PlayerInventory.Local.ShowNotice("coop.delivered", localShare);
                }
                break;
        }
    }

    // 들렸다: 기다리던 동작을 끝내고 막대를 든 채 걷게 한다 (느리게, 점프 못 함)
    private void EnterLocalCarry(ulong localId)
    {
        if (localInteractor.CarriedStatue == this)
        {
            return;
        }
        bool isFirst = holderA == localId;
        bool atB = isFirst ? firstSideIsB : !firstSideIsB;
        Transform grip = atB ? gripB : gripA;
        if (localInteractor.Pose != null)
        {
            localInteractor.Pose.SetPose(ActionPoseKind.TwoHandGrip, grip, gripHalfWidth);
        }
        localInteractor.FinishInteraction(this);   // 기다리는 동작(제자리 고정)을 끝낸다
        localInteractor.CarriedStatue = this;      // 이제부터 E는 "내려놓기"
        localInteractor.Movement.SetCarryLimits(carrySpeedMultiplier, true);
        AudioDirector.PlaySfx(SfxNames.Pickup, transform.position, 0.8f);
    }

    // 이 PC 주인이 손을 놓았다: 자세, 걸음, 상태를 모두 되돌린다
    private void EndLocal()
    {
        PlayerInteractor who = localInteractor;
        localInteractor = null;
        if (who == null)
        {
            return;
        }
        if (who.Pose != null)
        {
            who.Pose.ClearPose();
        }
        if (who.Active == this)
        {
            who.FinishInteraction(this);
        }
        if (who.CarriedStatue == this)
        {
            who.CarriedStatue = null;
            who.Movement.SetCarryLimits(1f, false);
        }
    }

    /// <summary>새 판 / 남의 방에 들어갈 때: 처음 자리로.</summary>
    public void ResetToStart()
    {
        EndLocal();
        phase = Phase.Resting;
        enabled = false;
        solidCollider.enabled = true;
        transform.SetPositionAndRotation(restPosition, restRotation);
    }

    private void OnDisable()
    {
        // 혼자 하기로 바뀌어 꺼질 때 잡고 있던 사람을 풀어 준다 (제자리에 묶인 채 남지 않게)
        if (localInteractor != null)
        {
            EndLocal();
        }
    }
}
