// =============================================================================
// CharacterActionPose.cs
// 역할: 줍기·상자 열기·짐 들기 같은 "손을 쓰는 행동" 자세를 만든다.
//       손이 닿아야 할 곳(목표 지점)을 주면, 몸을 숙이고 팔을 그쪽으로 뻗는다.
// 붙이는 곳: 플레이어 아래 "Visual" 오브젝트 (CharacterLimbAnimator와 같은 곳). 연결 칸은 맵 빌더가 채운다.
//
// 어떻게 동작하나:
//   1) CharacterLimbAnimator가 먼저 걷기·대기 자세를 만든다.
//   2) 이 스크립트가 그 위에 "행동 자세"를 섞어 덮는다. 섞는 비율(weight)이 0→1로 부드럽게 오르내린다.
//   3) 맞았을 때 움찔(CharacterHitReaction, 순서 100)은 이보다 나중이라 행동 중에도 보인다.
//
// 자연스럽게 보이게 한 규칙 (CLAUDE.md 11번):
//   - 목표가 낮을수록 허리를 더 숙인다. 바닥 근처는 한 발을 앞으로 내딛고 숙인다 (사람이 물건을 집을 때처럼).
//   - 팔은 실제로 목표 쪽을 가리키도록 매 프레임 계산한다. 상자 뚜껑이 올라가면 손도 같이 올라간다.
//   - 무거운 짐을 안고 걸을 때는 다리는 걷기 그대로, 허리를 살짝 뒤로 젖혀 무게 중심을 맞춘다.
//   - 상호작용마다 그 일에 맞는 동작을 한다 (CLAUDE.md 11번). 매듭은 비틀며 당기고, 무거운 판은 힘주어 밀어 올리고,
//     썩은 울타리는 발로 차고, 손잡이는 손목을 돌린다. 줍기는 집은 뒤 손을 등 뒤 배낭 쪽으로 가져간다.
//   - 사다리에서는 팔다리를 번갈아 뻗는다 (내 캐릭터만. PlayerMovement가 있을 때).
//   - 1인칭 손(FirstPersonHands)은 여기서 계산한 손 위치(LeftHandPoint/RightHandPoint)와 손목 비틀기를 그대로 쓴다.
//
// 멀티플레이: 다른 사람 캐릭터는 "어떤 자세 + 목표 물체 번호"만 받아서 같은 코드로 그리면 된다.
// =============================================================================
using UnityEngine;

public enum ActionPoseKind
{
    None = 0,
    OneHandReach = 1,   // 한 손으로 집기 (보석)
    TwoHandGrip = 2,    // 두 손으로 잡기 (상자 뚜껑, 유물 들어 올리기·내려놓기). 목표 높이에 따라 숙인다
    TwoHandCarry = 3,   // 무거운 것을 안고 걷기. 허리를 살짝 뒤로 젖히고 다리는 걷기 그대로
    UntieKnot = 4,      // 매듭 풀기: 두 손으로 매듭을 잡고 번갈아 비틀며 당긴다 (KnotFence)
    LiftHeavy = 5,      // 무거운 것 들어 올리기: 두 손으로 받쳐 힘주어 밀어 올린다 (HeavyFence)
    KickBreak = 6,      // 발로 차서 부수기: 팔을 벌려 균형을 잡고 한 발로 걷어찬다 (BreakableFence)
    TurnDial = 7,       // 손잡이 돌리기: 한 손으로 잡고 손목을 비튼다 (MaskDial)
    ThrowStone = 8,     // 돌 던질 준비: 오른팔을 머리 뒤로 젖히고 왼팔로 겨눈다 (StoneThrower, 클릭을 누르고 있는 동안)
}

// [DefaultExecutionOrder(50)]: 같은 프레임에서 실행 순서를 정한다. 숫자가 클수록 나중.
// CharacterLimbAnimator(0) 다음, CharacterHitReaction(100) 전에 돌아야 걷기 자세 위에 덮고, 움찔은 그 위에 보인다.
[DefaultExecutionOrder(50)]
public class CharacterActionPose : MonoBehaviour
{
    [Header("연결 (맵 빌더가 자동으로 채움)")]
    [SerializeField] private Transform upperBody;
    [SerializeField] private Transform leftArm;
    [SerializeField] private Transform rightArm;
    [SerializeField] private Transform leftLeg;
    [SerializeField] private Transform rightLeg;

    [Header("숙이기")]
    [SerializeField, Tooltip("목표가 발 높이일 때 허리를 숙이는 각도 (도)")]
    private float maxBendAngle = 55f;
    [SerializeField, Tooltip("무거운 짐을 안고 걸을 때 허리를 뒤로 젖히는 각도 (도). 무게 중심을 맞추는 자세")]
    private float leanBackAngle = 6f;
    [SerializeField, Tooltip("이 높이(발에서 미터)보다 낮으면 최대로 숙인다")]
    private float lowTargetHeight = 0.1f;
    [SerializeField, Tooltip("이 높이보다 높으면 숙이지 않는다")]
    private float highTargetHeight = 1.1f;
    [SerializeField, Tooltip("많이 숙일 때 한 발을 앞으로 내딛는 각도 (도). 크면 발이 땅에서 뜨므로 작게")]
    private float lungeLegAngle = 15f;

    [Header("팔")]
    [SerializeField, Tooltip("어깨에서 손바닥까지 거리 (미터). 캐릭터 만들기 도구의 팔 길이와 맞춘다")]
    private float armLength = 0.6f;
    [SerializeField, Tooltip("두 손으로 잡을 때 손 사이 거리의 절반 (미터)")]
    private float defaultGripHalfWidth = 0.25f;

    [Header("매듭 풀기 (UntieKnot)")]
    [SerializeField, Tooltip("매듭을 잡는 두 손 사이 거리의 절반 (미터). 매듭이 작아서 좁게")]
    private float knotHandHalfWidth = 0.09f;
    [SerializeField, Tooltip("비틀기 빠르기 (초당 라디안). 7이면 약 1초에 한 번 왕복")]
    private float knotTwistSpeed = 7f;
    [SerializeField, Tooltip("손목을 비트는 최대 각도 (도). 두 손이 서로 반대로 비튼다")]
    private float knotTwistAngle = 35f;
    [SerializeField, Tooltip("두 손이 위아래로 엇갈리는 높이 (미터)")]
    private float knotHandOffset = 0.04f;
    [SerializeField, Tooltip("몸 쪽으로 당기는 거리 (미터)")]
    private float knotPullDistance = 0.06f;

    [Header("들어 올리기 (LiftHeavy)")]
    [SerializeField, Tooltip("힘주어 밀어 올리는 빠르기 (초당 라디안). 느리게 해야 무거워 보인다")]
    private float heaveSpeed = 3.5f;
    [SerializeField, Tooltip("밀어 올릴 때 손이 올라가는 높이 (미터)")]
    private float heaveHeight = 0.05f;
    [SerializeField, Tooltip("힘줄 때 허리를 뒤로 젖히는 각도 (도)")]
    private float heaveLeanAngle = 7f;
    [SerializeField, Tooltip("버티려고 다리를 앞뒤로 벌리는 각도 (도)")]
    private float braceLegAngle = 14f;

    [Header("발로 차기 (KickBreak)")]
    [SerializeField, Tooltip("한 번 차는 데 걸리는 시간 (초)")]
    private float kickPeriod = 0.75f;
    [SerializeField, Tooltip("찰 때 다리를 앞으로 드는 각도 (도)")]
    private float kickLegAngle = 70f;
    [SerializeField, Tooltip("차기 전에 다리를 뒤로 빼는 각도 (도)")]
    private float kickWindupAngle = 20f;
    [SerializeField, Tooltip("균형을 잡으려고 팔을 옆으로 벌리는 각도 (도)")]
    private float kickArmSpread = 45f;
    [SerializeField, Tooltip("찰 때 허리를 뒤로 젖히는 각도 (도)")]
    private float kickLeanAngle = 12f;

    [Header("손잡이 돌리기 (TurnDial)")]
    [SerializeField, Tooltip("손목을 돌리는 최대 각도 (도)")]
    private float dialTwistAngle = 40f;
    [SerializeField, Tooltip("손목을 돌리는 빠르기 (초당 라디안)")]
    private float dialTwistSpeed = 2.5f;

    [Header("줍고 넣기")]
    [SerializeField, Tooltip("주운 뒤 손을 가져가는 배낭 쪽 자리 (몸통 기준, 미터). 오른쪽 어깨 너머 뒤")]
    private Vector3 stowPoint = new Vector3(0.3f, 1.0f, -0.35f);

    [Header("돌 던지기 (ThrowStone)")]
    [SerializeField, Tooltip("던질 준비 때 오른손 자리 (몸통 기준, 미터). 오른쪽 어깨 위 뒤 = 머리 뒤로 젖힌 팔")]
    private Vector3 throwBackPoint = new Vector3(0.36f, 1.25f, -0.28f);
    [SerializeField, Tooltip("던질 준비 때 몸을 뒤로 젖히는 각도 (도)")]
    private float throwLeanAngle = 8f;
    [SerializeField, Tooltip("던질 준비 때 왼발을 앞으로 내딛는 각도 (도)")]
    private float throwStepAngle = 18f;

    [Header("사다리")]
    [SerializeField, Tooltip("사다리를 1m 오를 때 손을 바꿔 잡는 횟수")]
    private float climbStepsPerMeter = 2.5f;
    [SerializeField, Tooltip("사다리에서 팔을 위로 드는 기본 각도 (도)")]
    private float climbArmAngle = 150f;
    [SerializeField, Tooltip("번갈아 뻗을 때 팔이 위아래로 움직이는 각도 (도)")]
    private float climbArmSwing = 25f;
    [SerializeField, Tooltip("번갈아 디딜 때 다리를 드는 각도 (도)")]
    private float climbLegSwing = 30f;

    [Header("섞임")]
    [SerializeField, Tooltip("행동 자세로 들어가고 나오는 빠르기. 클수록 빨리 바뀐다 (4 = 약 0.25초)")]
    private float blendSpeed = 4f;

    private ActionPoseKind kind;
    private Transform target;
    private float gripHalfWidth;
    private float weight;

    // 마지막으로 쓴 자세와 목표. 자세를 끈 뒤 weight가 0이 될 때까지 이걸로 부드럽게 빠져나간다.
    private ActionPoseKind fadingKind;
    private Vector3 lastTargetPoint;

    // 반복 동작(비틀기, 차기, 밀어 올리기)의 시간. 새 행동을 시작할 때 0으로 돌린다.
    private float actionTime;
    // 주운 뒤 배낭에 넣는 중인지 (ClearPose(true)로 켜진다)
    private bool stowing;

    // 사다리 (내 캐릭터일 때만 있다. 다른 사람 캐릭터는 null)
    private PlayerMovement climbSource;
    // 남의 대원(네트워크 대원)은 PlayerMovement가 없어서, 사다리에 있는지를 통로(ActionPoseNetworkChannel)가 알려 준다.
    private bool hasRemoteClimb;
    private bool remoteClimbing;
    private float climbPhase;
    private float climbWeight;
    private Vector3 lastClimbPosition;

    // 이번 프레임에 계산한 손 위치와 손목 비틀기 (1인칭 손이 같은 동작을 보여 주려고 읽는다)
    private Vector3 leftHandPoint;
    private Vector3 rightHandPoint;
    private float leftHandRoll;
    private float rightHandRoll;

    public bool IsActive => kind != ActionPoseKind.None;

    /// <summary>
    /// true면 허리를 숙이거나 젖히지 않는다 (팔·다리 동작은 그대로). 1인칭에서 내 몸에 켠다 (FirstPersonBodyHider).
    /// 테스트 지적 (2026-12-12): "1인칭에서 상자 여는 모션이 이상하다. 1인칭인데 몸이 보이는 것 같다".
    /// 카메라는 눈 높이에 그대로 있는데 몸만 55도까지 숙이면, 배낭·몸통이 카메라 앞·아래로 튀어나오고
    /// 그 그림자가 상자 위에 "숙인 사람" 모양으로 드리워져 내 몸이 보이는 것처럼 느껴졌다.
    /// 1인칭에서는 손(FirstPersonHands)이 동작을 보여 주므로 몸은 서 있게 둔다. 다른 사람에게 보이는 내 모습은 네트워크 대원이라 상관없다.
    /// </summary>
    public bool KeepUpright { get; set; }

    // 1인칭 손(FirstPersonHands)이 같은 행동을 화면 앞 손으로 보여 주려고 읽어 간다.
    /// <summary>지금(또는 빠져나가는 중인) 행동 종류</summary>
    public ActionPoseKind CurrentKind => fadingKind;
    /// <summary>행동 자세가 섞인 정도 (0 = 행동 없음, 1 = 행동 자세 그대로)</summary>
    public float Weight => weight;
    /// <summary>손이 닿을 곳 (월드 좌표)</summary>
    public Vector3 TargetPoint => target != null ? target.position : lastTargetPoint;
    /// <summary>두 손으로 잡을 때 손 사이 거리의 절반</summary>
    public float GripHalfWidth => gripHalfWidth;

    /// <summary>두 손이 물건 양옆 면을 감싸 쥐는 중인지 (유물 들기·안고 걷기). 1인칭 손이 손바닥을 안쪽으로 돌린다.</summary>
    public bool IsSideGrip { get; private set; }
    /// <summary>목표의 옆 방향 (두 손을 이 방향으로 벌린다)</summary>
    public Vector3 TargetSide => target != null ? target.right : transform.right;
    /// <summary>이번 프레임 왼손이 가야 할 곳 (월드 좌표). 비틀기·당기기 같은 반복 동작이 들어 있다</summary>
    public Vector3 LeftHandPoint => leftHandPoint;
    /// <summary>이번 프레임 오른손이 가야 할 곳 (월드 좌표)</summary>
    public Vector3 RightHandPoint => rightHandPoint;
    /// <summary>왼손 손목 비틀기 (도)</summary>
    public float LeftHandRoll => leftHandRoll;
    /// <summary>오른손 손목 비틀기 (도)</summary>
    public float RightHandRoll => rightHandRoll;
    /// <summary>주운 것을 배낭에 넣는 중 (손이 등 뒤로 간다)</summary>
    public bool IsStowing => stowing;
    /// <summary>발로 차기에서 지금 찬 다리가 앞으로 나간 정도 (0~1). 1인칭 손이 균형 잡는 모양에 쓴다</summary>
    public float KickAmount { get; private set; }

    private void Awake()
    {
        // 내 캐릭터면 PlayerMovement가 부모에 있다. 시작할 때 한 번만 찾는다 (매 프레임 찾지 않는다).
        climbSource = GetComponentInParent<PlayerMovement>();
        lastClimbPosition = transform.position;
    }

    /// <summary>
    /// 행동 자세를 시작한다. target: 손이 닿을 곳 (움직여도 매 프레임 따라간다).
    /// gripHalfWidth: 두 손 사이 절반 거리. 0 이하면 기본값.
    /// sideGrip: 물건 양옆 면을 손바닥으로 잡는다 (유물처럼 통째로 드는 물건). false면 위에서 모서리를 잡는다 (상자 뚜껑).
    /// </summary>
    public void SetPose(ActionPoseKind poseKind, Transform poseTarget, float gripHalfWidth = 0f, bool sideGrip = false)
    {
        IsSideGrip = sideGrip;
        if (poseKind != kind)
        {
            actionTime = 0f;
        }
        kind = poseKind;
        target = poseTarget;
        stowing = false;
        this.gripHalfWidth = gripHalfWidth > 0f ? gripHalfWidth : defaultGripHalfWidth;
        if (poseKind != ActionPoseKind.None)
        {
            fadingKind = poseKind;
        }
    }

    /// <summary>남의 대원이 사다리에 있는지 (ActionPoseNetworkChannel이 부른다). 한 번 부르면 이 값으로 사다리 자세를 만든다.</summary>
    public void SetRemoteClimbing(bool climbing)
    {
        hasRemoteClimb = true;
        remoteClimbing = climbing;
    }

    /// <summary>
    /// 행동 자세를 끝낸다. 바로 끊지 않고 걷기 자세로 부드럽게 돌아간다.
    /// stowInPack: 물건을 주웠으면 true. 빠져나가는 동안 손을 등 뒤 배낭 쪽으로 가져간다 (한 손 줍기만).
    /// </summary>
    public void ClearPose(bool stowInPack = false)
    {
        kind = ActionPoseKind.None;
        target = null;
        stowing = stowInPack && fadingKind == ActionPoseKind.OneHandReach;
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        ApplyClimbing(deltaTime);

        float goal = kind != ActionPoseKind.None ? 1f : 0f;
        weight = Mathf.MoveTowards(weight, goal, blendSpeed * deltaTime);
        if (weight <= 0f)
        {
            stowing = false;
            KickAmount = 0f;
            return; // 행동이 없을 때는 아무것도 안 한다 (비용 0)
        }
        actionTime += deltaTime;

        if (target != null)
        {
            lastTargetPoint = target.position;
        }
        // SmoothStep: 들어갈 때와 나올 때 모두 부드럽게 (처음과 끝이 느린 곡선)
        float w = Mathf.SmoothStep(0f, 1f, weight);

        ApplyBend(w);
        ApplyArms(w);
    }

    // 목표 높이에 따라 허리를 숙이고, 많이 숙일 때는 한 발을 앞으로 내딛는다.
    private void ApplyBend(float w)
    {
        // 발바닥 높이(이 오브젝트 위치)에서 목표까지의 높이
        float targetHeight = lastTargetPoint.y - transform.position.y;
        // InverseLerp: 낮은 높이면 0, 높은 높이면 1. 그 사이는 비율.
        float t = Mathf.InverseLerp(lowTargetHeight, highTargetHeight, targetHeight);
        float bend = fadingKind == ActionPoseKind.TwoHandCarry ? -leanBackAngle : Mathf.Lerp(maxBendAngle, 0f, t);
        if (fadingKind == ActionPoseKind.KickBreak)
        {
            // 찰 때는 숙이지 않고 오히려 뒤로 젖혀 균형을 잡는다
            bend = -kickLeanAngle * KickCurve();
        }
        else if (fadingKind == ActionPoseKind.LiftHeavy)
        {
            // 힘줄 때마다 허리를 살짝 뒤로 젖힌다 (밀어 올리는 반동)
            bend = Mathf.Min(bend, 15f) - heaveLeanAngle * Heave();
        }
        else if (fadingKind == ActionPoseKind.ThrowStone)
        {
            bend = -throwLeanAngle; // 던지기 전 몸을 살짝 뒤로 젖혀 힘을 싣는다
        }
        else if (fadingKind == ActionPoseKind.UntieKnot)
        {
            bend -= 4f * KnotPull(); // 당길 때 몸이 살짝 뒤로
        }

        if (KeepUpright)
        {
            bend = 0f; // 1인칭: 숙이지 않는다 (위 KeepUpright 설명). 아래 발 벌리기도 숙임 각도를 따르므로 같이 꺼진다.
        }

        // 걷기 자세의 몸 기울기에 행동 기울기를 섞는다. X축 + 가 앞으로 숙이기.
        Quaternion bent = Quaternion.Euler(bend, 0f, 0f);
        upperBody.localRotation = Quaternion.Slerp(upperBody.localRotation, bent, w);

        if (fadingKind == ActionPoseKind.KickBreak)
        {
            ApplyKickLegs(w);
            return;
        }
        if (fadingKind == ActionPoseKind.ThrowStone)
        {
            // 왼발은 앞으로, 오른발은 뒤로 (던지는 사람의 발 벌리기). 뒤에서 봐도 "던지려 한다"로 읽힌다.
            leftLeg.localRotation = Quaternion.Slerp(leftLeg.localRotation, Quaternion.Euler(-throwStepAngle, 0f, 0f), w);
            rightLeg.localRotation = Quaternion.Slerp(rightLeg.localRotation, Quaternion.Euler(throwStepAngle * 0.6f, 0f, 0f), w);
            return;
        }
        if (fadingKind == ActionPoseKind.LiftHeavy)
        {
            // 무거운 것을 들 때는 한 발을 앞에, 한 발을 뒤에 두고 버틴다
            leftLeg.localRotation = Quaternion.Slerp(leftLeg.localRotation, Quaternion.Euler(-braceLegAngle, 0f, 0f), w);
            rightLeg.localRotation = Quaternion.Slerp(rightLeg.localRotation, Quaternion.Euler(braceLegAngle * 0.7f, 0f, 0f), w);
            return;
        }

        // 30도 넘게 숙일 때만 발을 벌린다. 짐을 안고 걸을 때(숙이지 않음)는 걷기 다리를 그대로 둔다.
        float lunge = Mathf.InverseLerp(30f, maxBendAngle, bend) * lungeLegAngle * w;
        if (lunge > 0.01f)
        {
            leftLeg.localRotation = Quaternion.Slerp(leftLeg.localRotation, Quaternion.Euler(-lunge, 0f, 0f), w);
            rightLeg.localRotation = Quaternion.Slerp(rightLeg.localRotation, Quaternion.Euler(lunge * 0.6f, 0f, 0f), w);
        }
    }

    private void ApplyArms(float w)
    {
        // 목표의 "옆 방향". 두 손을 목표 양옆에 둔다. 목표가 없으면 캐릭터 기준 옆.
        Vector3 side = target != null ? target.right : transform.right;
        // 목표의 오른쪽이 내 오른쪽과 반대면 뒤집는다. 상자처럼 앞쪽(+Z)에서 마주 보고 서면 목표의 오른쪽은 내 왼쪽이라,
        // 그대로 쓰면 왼손이 오른쪽으로, 오른손이 왼쪽으로 가서 팔이 X자로 엇갈려 몸을 뚫었다 (테스트 지적).
        if (Vector3.Dot(side, transform.right) < 0f)
        {
            side = -side;
        }
        leftHandRoll = 0f;
        rightHandRoll = 0f;

        switch (fadingKind)
        {
            case ActionPoseKind.OneHandReach:
                // 주운 뒤에는 손을 오른쪽 어깨 너머 배낭 쪽으로 가져간다 (넣는 동작)
                rightHandPoint = stowing ? upperBody.TransformPoint(stowPoint) : lastTargetPoint;
                leftHandPoint = leftArm.position + Vector3.down;
                AimArm(rightArm, rightHandPoint, 0f, w);
                break;

            case ActionPoseKind.TurnDial:
                // 한 손으로 잡고 손목을 좌우로 천천히 비튼다
                rightHandPoint = lastTargetPoint;
                leftHandPoint = leftArm.position + Vector3.down;
                rightHandRoll = Mathf.Sin(actionTime * dialTwistSpeed) * dialTwistAngle;
                AimArm(rightArm, rightHandPoint, rightHandRoll, w);
                break;

            case ActionPoseKind.UntieKnot:
            {
                // 두 손을 매듭 양옆 가까이 두고, 한 손이 올라가면 다른 손은 내려가며 서로 반대로 비튼다.
                // 그러면서 몸 쪽으로 당겼다 놓기를 반복한다 (매듭을 비틀어 푸는 손놀림).
                float twist = Mathf.Sin(actionTime * knotTwistSpeed);
                Vector3 toBody = transform.position - lastTargetPoint;
                toBody.y = 0f;
                toBody = toBody.sqrMagnitude > 0.0001f ? toBody.normalized : -transform.forward;
                Vector3 pull = toBody * (knotPullDistance * KnotPull());
                leftHandPoint = lastTargetPoint - side * knotHandHalfWidth + Vector3.up * (knotHandOffset * twist) + pull;
                rightHandPoint = lastTargetPoint + side * knotHandHalfWidth - Vector3.up * (knotHandOffset * twist) + pull;
                leftHandRoll = twist * knotTwistAngle;
                rightHandRoll = -twist * knotTwistAngle;
                AimArm(leftArm, leftHandPoint, leftHandRoll, w);
                AimArm(rightArm, rightHandPoint, rightHandRoll, w);
                break;
            }

            case ActionPoseKind.LiftHeavy:
            {
                // 두 손으로 아래에서 받쳐 들고, 천천히 힘주어 밀어 올렸다 버티기를 반복한다
                Vector3 up = Vector3.up * (heaveHeight * Heave());
                leftHandPoint = lastTargetPoint - side * gripHalfWidth + up;
                rightHandPoint = lastTargetPoint + side * gripHalfWidth + up;
                AimArm(leftArm, leftHandPoint, 0f, w);
                AimArm(rightArm, rightHandPoint, 0f, w);
                break;
            }

            case ActionPoseKind.ThrowStone:
            {
                // 오른손(돌을 쥔 손)은 머리 뒤로 젖히고, 왼팔은 던질 쪽을 가리킨다 (실제 던지기 자세)
                rightHandPoint = upperBody.TransformPoint(throwBackPoint);
                Vector3 toAim = lastTargetPoint - leftArm.position;
                leftHandPoint = leftArm.position + (toAim.sqrMagnitude > 0.0001f ? toAim.normalized : transform.forward) * armLength;
                AimArm(rightArm, rightHandPoint, 0f, w);
                AimArm(leftArm, leftHandPoint, 0f, w);
                break;
            }

            case ActionPoseKind.KickBreak:
            {
                // 팔은 옆으로 벌려 균형을 잡는다. 찰 때 더 벌어진다.
                float spread = kickArmSpread * (0.6f + 0.4f * KickAmount);
                leftArm.localRotation = Quaternion.Slerp(leftArm.localRotation, Quaternion.Euler(-10f, 0f, -spread), w);
                rightArm.localRotation = Quaternion.Slerp(rightArm.localRotation, Quaternion.Euler(10f, 0f, spread), w);
                leftHandPoint = leftArm.position - leftArm.up * armLength;
                rightHandPoint = rightArm.position - rightArm.up * armLength;
                break;
            }

            default:
                // 두 손으로 잡기·안기 (상자 뚜껑, 유물)
                leftHandPoint = lastTargetPoint - side * gripHalfWidth;
                rightHandPoint = lastTargetPoint + side * gripHalfWidth;
                AimArm(leftArm, leftHandPoint, 0f, w);
                AimArm(rightArm, rightHandPoint, 0f, w);
                break;
        }
    }

    // 매듭 당기기 정도 (0~1). 비틀기보다 느리게 당겼다 놓는다.
    private float KnotPull()
    {
        return 0.5f + 0.5f * Mathf.Sin(actionTime * knotTwistSpeed * 0.5f);
    }

    // 밀어 올리기 정도 (0~1). 천천히 올렸다 버티는 느낌이 나게 사인 곡선의 위쪽을 길게 쓴다.
    private float Heave()
    {
        float s = 0.5f + 0.5f * Mathf.Sin(actionTime * heaveSpeed);
        return Mathf.SmoothStep(0f, 1f, s);
    }

    // 차기 곡선 (0~1, 1 = 다리가 가장 앞으로 나간 순간). 뒤로 빼기 → 빠르게 차기 → 천천히 내리기.
    private float KickCurve()
    {
        float p = Mathf.Repeat(actionTime / kickPeriod, 1f);
        if (p < 0.3f)
        {
            return -Mathf.SmoothStep(0f, 1f, p / 0.3f) * (kickWindupAngle / kickLegAngle); // 뒤로 빼기 (음수)
        }
        if (p < 0.45f)
        {
            return Mathf.Lerp(-kickWindupAngle / kickLegAngle, 1f, (p - 0.3f) / 0.15f); // 빠르게 앞으로
        }
        return Mathf.SmoothStep(1f, 0f, (p - 0.45f) / 0.55f); // 천천히 내리기
    }

    private void ApplyKickLegs(float w)
    {
        float kick = KickCurve();
        KickAmount = Mathf.Max(0f, kick) * w;
        // 오른발로 찬다. 다리 X축 음수 = 앞으로. 디딘 왼발은 살짝 굽혀 버틴다.
        rightLeg.localRotation = Quaternion.Slerp(rightLeg.localRotation, Quaternion.Euler(-kick * kickLegAngle, 0f, 0f), w);
        leftLeg.localRotation = Quaternion.Slerp(leftLeg.localRotation, Quaternion.Euler(6f, 0f, 0f), w);
    }

    // 사다리: 오르내린 거리만큼 팔다리를 번갈아 뻗는다. 내 캐릭터(PlayerMovement 있음)만.
    private void ApplyClimbing(float deltaTime)
    {
        if (climbSource == null && !hasRemoteClimb)
        {
            return;
        }
        float climbed = Mathf.Abs(transform.position.y - lastClimbPosition.y);
        lastClimbPosition = transform.position;
        climbWeight = Mathf.MoveTowards(climbWeight, (climbSource != null ? climbSource.IsClimbing : remoteClimbing) ? 1f : 0f, blendSpeed * deltaTime);
        if (climbWeight <= 0f)
        {
            return;
        }
        climbPhase += climbed * climbStepsPerMeter * Mathf.PI;
        float swing = Mathf.Sin(climbPhase);
        float w = Mathf.SmoothStep(0f, 1f, climbWeight);
        // 팔은 위로 들어 사다리를 잡고, 한쪽이 올라가면 반대쪽은 내려간다. 다리도 반대로 엇갈린다.
        leftArm.localRotation = Quaternion.Slerp(leftArm.localRotation, Quaternion.Euler(-(climbArmAngle + swing * climbArmSwing), 0f, -8f), w);
        rightArm.localRotation = Quaternion.Slerp(rightArm.localRotation, Quaternion.Euler(-(climbArmAngle - swing * climbArmSwing), 0f, 8f), w);
        leftLeg.localRotation = Quaternion.Slerp(leftLeg.localRotation, Quaternion.Euler(-Mathf.Max(0f, -swing) * climbLegSwing, 0f, 0f), w);
        rightLeg.localRotation = Quaternion.Slerp(rightLeg.localRotation, Quaternion.Euler(-Mathf.Max(0f, swing) * climbLegSwing, 0f, 0f), w);
    }

    // 팔(어깨가 기준점, 아래로 늘어진 모양)을 handPoint 쪽으로 돌린다.
    // roll: 팔 길이 방향을 축으로 손목·팔을 비트는 각도 (도). 매듭 풀기·손잡이 돌리기에 쓴다.
    private void AimArm(Transform arm, Vector3 handPoint, float roll, float w)
    {
        // 어깨에서 손까지 방향을 몸통 기준 좌표로 바꾼다. (팔은 몸통의 자식이라 몸통 기준으로 돌려야 한다)
        Vector3 toHand = upperBody.InverseTransformDirection(handPoint - arm.position);
        if (toHand.sqrMagnitude < 0.0001f)
        {
            return;
        }
        // 팔이 닿지 않는 먼 곳이면 방향만 그쪽으로 (팔이 늘어나지는 않는다).
        // FromToRotation(아래, 방향): "아래로 늘어진 팔"을 "그 방향"으로 돌리는 회전.
        Quaternion aim = Quaternion.FromToRotation(Vector3.down, toHand) * Quaternion.Euler(0f, roll, 0f);
        arm.localRotation = Quaternion.Slerp(arm.localRotation, aim, w);
    }

    /// <summary>
    /// 지금 한 손(오른손) 끝의 위치. 보석이 손으로 빨려 들어가는 연출에 쓴다.
    /// </summary>
    public Vector3 RightHandPosition => rightArm.position - rightArm.up * armLength;
}
