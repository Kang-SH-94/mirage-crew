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

    public bool IsActive => kind != ActionPoseKind.None;

    // 1인칭 손(FirstPersonHands)이 같은 행동을 화면 앞 손으로 보여 주려고 읽어 간다.
    /// <summary>지금(또는 빠져나가는 중인) 행동 종류</summary>
    public ActionPoseKind CurrentKind => fadingKind;
    /// <summary>행동 자세가 섞인 정도 (0 = 행동 없음, 1 = 행동 자세 그대로)</summary>
    public float Weight => weight;
    /// <summary>손이 닿을 곳 (월드 좌표)</summary>
    public Vector3 TargetPoint => target != null ? target.position : lastTargetPoint;
    /// <summary>두 손으로 잡을 때 손 사이 거리의 절반</summary>
    public float GripHalfWidth => gripHalfWidth;
    /// <summary>목표의 옆 방향 (두 손을 이 방향으로 벌린다)</summary>
    public Vector3 TargetSide => target != null ? target.right : transform.right;

    /// <summary>
    /// 행동 자세를 시작한다. target: 손이 닿을 곳 (움직여도 매 프레임 따라간다).
    /// gripHalfWidth: 두 손 사이 절반 거리. 0 이하면 기본값.
    /// </summary>
    public void SetPose(ActionPoseKind poseKind, Transform poseTarget, float gripHalfWidth = 0f)
    {
        kind = poseKind;
        target = poseTarget;
        this.gripHalfWidth = gripHalfWidth > 0f ? gripHalfWidth : defaultGripHalfWidth;
        if (poseKind != ActionPoseKind.None)
        {
            fadingKind = poseKind;
        }
    }

    /// <summary>행동 자세를 끝낸다. 바로 끊지 않고 걷기 자세로 부드럽게 돌아간다.</summary>
    public void ClearPose()
    {
        kind = ActionPoseKind.None;
        target = null;
    }

    private void LateUpdate()
    {
        float goal = kind != ActionPoseKind.None ? 1f : 0f;
        weight = Mathf.MoveTowards(weight, goal, blendSpeed * Time.deltaTime);
        if (weight <= 0f)
        {
            return; // 행동이 없을 때는 아무것도 안 한다 (비용 0)
        }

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

        // 걷기 자세의 몸 기울기에 행동 기울기를 섞는다. X축 + 가 앞으로 숙이기.
        Quaternion bent = Quaternion.Euler(bend, 0f, 0f);
        upperBody.localRotation = Quaternion.Slerp(upperBody.localRotation, bent, w);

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

        if (fadingKind == ActionPoseKind.OneHandReach)
        {
            AimArm(rightArm, lastTargetPoint, w);
        }
        else
        {
            AimArm(leftArm, lastTargetPoint - side * gripHalfWidth, w);
            AimArm(rightArm, lastTargetPoint + side * gripHalfWidth, w);
        }
    }

    // 팔(어깨가 기준점, 아래로 늘어진 모양)을 handPoint 쪽으로 돌린다.
    private void AimArm(Transform arm, Vector3 handPoint, float w)
    {
        // 어깨에서 손까지 방향을 몸통 기준 좌표로 바꾼다. (팔은 몸통의 자식이라 몸통 기준으로 돌려야 한다)
        Vector3 toHand = upperBody.InverseTransformDirection(handPoint - arm.position);
        if (toHand.sqrMagnitude < 0.0001f)
        {
            return;
        }
        // 팔이 닿지 않는 먼 곳이면 방향만 그쪽으로 (팔이 늘어나지는 않는다).
        // FromToRotation(아래, 방향): "아래로 늘어진 팔"을 "그 방향"으로 돌리는 회전.
        Quaternion aim = Quaternion.FromToRotation(Vector3.down, toHand);
        arm.localRotation = Quaternion.Slerp(arm.localRotation, aim, w);
    }

    /// <summary>
    /// 지금 한 손(오른손) 끝의 위치. 보석이 손으로 빨려 들어가는 연출에 쓴다.
    /// </summary>
    public Vector3 RightHandPosition => rightArm.position - rightArm.up * armLength;
}
