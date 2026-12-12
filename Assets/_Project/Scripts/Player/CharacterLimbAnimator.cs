// =============================================================================
// CharacterLimbAnimator.cs
// 역할: 가면 원정대 캐릭터의 팔다리를 코드로 움직인다. 대기(숨쉬기·두리번), 걷기, 달리기, 점프, 착지.
// 붙이는 곳: 플레이어 아래의 "Visual" 오브젝트 (발바닥이 기준점인 캐릭터 모양 묶음).
//            부모 쪽에 속도를 알려 주는 스크립트(ICrewMotionSource: 내 캐릭터는 PlayerMovement,
//            다른 사람 캐릭터는 NetworkCrewAvatar)가 있어야 한다. 팔·다리·몸·머리 칸은 만들기 도구가 자동으로 채운다.
//
// 왜 애니메이션 파일(Animator) 대신 코드로 움직이나:
//   우리 캐릭터는 조각(몸통, 팔, 다리)을 이어 붙인 모양이라 뼈대(리그)가 없다.
//   팔다리를 "흔드는 각도"만 계산하면 되므로 코드가 가볍고, 숫자 몇 개로 느낌을 바로 고칠 수 있다.
//   멀리 있는 다른 대원도 같은 코드로 움직이므로, 네트워크로는 "속도와 땅에 있는지"만 보내면 된다.
//
// 각도 방향 정리 (유니티 기준):
//   팔·다리는 아래로 늘어져 있다. X축 회전이 음수(-)면 앞으로, 양수(+)면 뒤로 흔들린다.
//   Z축 회전은 옆으로 벌리기. 왼쪽(-x에 있는 팔)은 음수(-)일 때 바깥으로 벌어진다.
// =============================================================================
using UnityEngine;

public class CharacterLimbAnimator : MonoBehaviour
{
    [Header("연결 (만들기 도구가 자동으로 채움)")]
    [SerializeField, Tooltip("허리 위 전체(몸통, 머리, 팔, 배낭). 숨쉬기·몸 기울이기에 쓴다")]
    private Transform upperBody;
    [SerializeField, Tooltip("머리(가면). 두리번거리기에 쓴다")]
    private Transform head;
    [SerializeField] private Transform leftArm;
    [SerializeField] private Transform rightArm;
    [SerializeField] private Transform leftLeg;
    [SerializeField] private Transform rightLeg;

    [Header("걷기·달리기")]
    // 팔다리 흔드는 빠르기 = 이동 속도 ÷ 보폭. 보폭이 짧으면 같은 속도에서 팔다리를 더 빨리 흔든다.
    // 걷기 4m/s ÷ 2.4m ≒ 초당 1.7번, 달리기 7m/s ÷ 3.8m ≒ 초당 1.8번 (사람이 보기에 자연스러운 빠르기)
    [SerializeField, Tooltip("걸을 때 발걸음 한 쌍(왼발+오른발)에 나아가는 거리 (미터). 클수록 팔다리를 천천히 흔든다")]
    private float walkStrideLength = 2.4f;
    [SerializeField, Tooltip("달릴 때 발걸음 한 쌍에 나아가는 거리 (미터). 클수록 팔다리를 천천히 흔든다")]
    private float runStrideLength = 3.8f;
    [SerializeField, Tooltip("팔다리를 흔드는 최대 빠르기 (초당 한 쌍). 아무리 빨라도 이보다 빨리 흔들지 않는다")]
    private float maxStepsPerSecond = 2.2f;
    [SerializeField, Tooltip("걸을 때 다리를 앞뒤로 흔드는 최대 각도 (도)")]
    private float walkLegAngle = 32f;
    [SerializeField, Tooltip("달릴 때 다리를 앞뒤로 흔드는 최대 각도 (도)")]
    private float runLegAngle = 42f;
    [SerializeField, Tooltip("걸을 때 팔을 흔드는 최대 각도 (도)")]
    private float walkArmAngle = 28f;
    [SerializeField, Tooltip("달릴 때 팔을 흔드는 최대 각도 (도)")]
    private float runArmAngle = 45f;
    [SerializeField, Tooltip("걸음마다 몸이 위아래로 통통 튀는 높이 (미터)")]
    private float stepBounceHeight = 0.05f;
    [SerializeField, Tooltip("달릴 때 몸을 앞으로 숙이는 각도 (도)")]
    private float runLeanAngle = 12f;

    [Header("대기")]
    [SerializeField, Tooltip("가만히 있을 때 팔을 몸에서 벌리는 각도 (도). 0이면 팔이 몸통에 파묻힌다")]
    private float restArmSpread = 8f;
    [SerializeField, Tooltip("숨쉬기 빠르기 (초당 횟수에 가까운 값)")]
    private float breathSpeed = 1.6f;
    [SerializeField, Tooltip("숨쉴 때 몸이 오르내리는 높이 (미터)")]
    private float breathHeight = 0.012f;
    [SerializeField, Tooltip("두리번거릴 때 고개를 좌우로 돌리는 최대 각도 (도)")]
    private float lookAroundAngle = 14f;

    [Header("점프·착지")]
    [SerializeField, Tooltip("공중에서 팔을 옆으로 벌리는 각도 (도)")]
    private float airArmSpread = 55f;
    [SerializeField, Tooltip("공중에서 앞다리를 드는 각도 (도)")]
    private float airLegLift = 30f;
    [SerializeField, Tooltip("착지할 때 몸이 눌리는 정도 (0.15 = 15% 납작)")]
    private float landSquash = 0.14f;
    [SerializeField, Tooltip("눌린 몸이 원래대로 돌아오는 빠르기")]
    private float squashRecoverSpeed = 9f;

    [Header("섞임 속도")]
    [SerializeField, Tooltip("대기↔걷기↔달리기 자세가 섞이는 빠르기. 클수록 바로 바뀐다")]
    private float poseBlendSpeed = 8f;

    // 피격 반응·쓰러짐 동작(CharacterHitReaction, CharacterDeathMotion)이 같은 팔다리를 움직이려고 읽어 간다.
    // 읽기만 가능하다 (=> 는 "이 값을 돌려준다"는 짧은 속성 문법).
    public Transform UpperBody => upperBody;
    public Transform Head => head;
    public Transform LeftArm => leftArm;
    public Transform RightArm => rightArm;
    public Transform LeftLeg => leftLeg;
    public Transform RightLeg => rightLeg;

    // 내 캐릭터면 PlayerMovement, 다른 사람 캐릭터면 NetworkCrewAvatar가 들어온다. 팔다리 코드는 어느 쪽인지 몰라도 된다.
    private ICrewMotionSource movement;

    // 처음 자세를 기억해 두고, 매 프레임 "처음 자세 + 흔들림"으로 덮어쓴다.
    // (흔들림을 누적해서 더하면 오차가 쌓여 팔다리가 점점 틀어진다)
    private Vector3 upperBodyBasePosition;
    private Vector3 baseScale;

    private float gaitPhase;      // 걸음 주기 (0 ~ 2π)
    private float idleTime;       // 숨쉬기·두리번용 시간
    private float moveWeight;     // 0 = 멈춤, 1 = 걷는 중
    private float runWeight;      // 0 = 걷기, 1 = 달리기
    private float airWeight;      // 0 = 땅, 1 = 공중
    private float squash;         // 착지 눌림 (0이면 원래 모양)
    private bool wasGrounded = true;

    private void Awake()
    {
        movement = GetComponentInParent<ICrewMotionSource>();
        AttachCrewAudio();
        if (movement == null || upperBody == null || head == null ||
            leftArm == null || rightArm == null || leftLeg == null || rightLeg == null)
        {
            Debug.LogWarning("[CharacterLimbAnimator] 연결 칸이 비어 있습니다. Mirage Crew → Build Test Map으로 다시 만들어 보세요.");
            enabled = false;
            return;
        }
        upperBodyBasePosition = upperBody.localPosition;
        baseScale = transform.localScale;
    }

    // 발소리·점프·맞는 소리를 내는 CrewAudio를 대원 몸(속도를 알려 주는 오브젝트)에 붙인다.
    // 내 캐릭터와 다른 사람 캐릭터가 모두 이 팔다리 스크립트를 쓰므로, 여기서 붙이면 모두의 소리가 한 번에 해결된다.
    private void AttachCrewAudio()
    {
        if (movement is Component body && !body.TryGetComponent(out CrewAudio _))
        {
            body.gameObject.AddComponent<CrewAudio>();
        }
    }

    // LateUpdate: 이동(Update)이 끝난 뒤에 이번 프레임의 상태로 자세를 만든다.
    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        UpdateWeights(deltaTime);

        // 걸음 주기는 "실제로 움직인 거리"만큼 나아간다. 그래야 발이 땅에서 미끄러져 보이지 않는다.
        if (movement.IsGrounded)
        {
            // 걷기와 달리기 사이에서는 보폭도 섞는다 (갑자기 빨라지지 않게)
            float stride = Mathf.Lerp(walkStrideLength, runStrideLength, runWeight);
            float stepsPerSecond = Mathf.Min(movement.HorizontalSpeed / stride, maxStepsPerSecond);
            gaitPhase += stepsPerSecond * deltaTime * Mathf.PI * 2f;
            if (gaitPhase > Mathf.PI * 2f)
            {
                gaitPhase -= Mathf.PI * 2f;
            }
        }
        idleTime += deltaTime;

        ApplyLegs();
        ApplyArms();
        ApplyBodyAndHead();
        ApplySquash(deltaTime);
    }

    // 지금 얼마나 걷는지/뛰는지/떠 있는지를 0~1 값으로 부드럽게 따라가게 한다.
    private void UpdateWeights(float deltaTime)
    {
        float speed = movement.HorizontalSpeed;
        float walkSpeed = Mathf.Max(0.01f, movement.WalkSpeed);
        float targetMove = Mathf.Clamp01(speed / walkSpeed);
        float targetRun = movement.SprintSpeed > walkSpeed
            ? Mathf.Clamp01((speed - walkSpeed) / (movement.SprintSpeed - walkSpeed))
            : 0f;
        float targetAir = movement.IsGrounded ? 0f : 1f;

        float step = poseBlendSpeed * deltaTime;
        moveWeight = Mathf.MoveTowards(moveWeight, targetMove, step);
        runWeight = Mathf.MoveTowards(runWeight, targetRun, step);
        airWeight = Mathf.MoveTowards(airWeight, targetAir, step);

        // 땅에 막 닿은 순간 몸을 살짝 눌러 준다 (통통한 몸이 착지하는 느낌).
        if (movement.IsGrounded && !wasGrounded)
        {
            squash = landSquash;
        }
        wasGrounded = movement.IsGrounded;
    }

    private void ApplyLegs()
    {
        float swing = Mathf.Sin(gaitPhase) * Mathf.Lerp(walkLegAngle, runLegAngle, runWeight) * moveWeight;

        // 땅: 왼발 앞(-)이면 오른발 뒤(+). 공중: 앞다리를 들고 뒷다리는 살짝 뒤로.
        float leftX = Mathf.Lerp(-swing, -airLegLift, airWeight);
        float rightX = Mathf.Lerp(swing, airLegLift * 0.4f, airWeight);
        leftLeg.localRotation = Quaternion.Euler(leftX, 0f, 0f);
        rightLeg.localRotation = Quaternion.Euler(rightX, 0f, 0f);
    }

    private void ApplyArms()
    {
        // 팔은 다리와 반대로 흔든다 (왼발이 앞이면 오른팔이 앞). 사람 걸음과 같다.
        float swing = Mathf.Sin(gaitPhase) * Mathf.Lerp(walkArmAngle, runArmAngle, runWeight) * moveWeight;
        float idleSway = Mathf.Sin(idleTime * breathSpeed) * 2f * (1f - moveWeight);
        float spread = Mathf.Lerp(restArmSpread + idleSway, airArmSpread, airWeight);
        float airForward = -20f * airWeight;

        leftArm.localRotation = Quaternion.Euler(Mathf.Lerp(swing, airForward, airWeight), 0f, -spread);
        rightArm.localRotation = Quaternion.Euler(Mathf.Lerp(-swing, airForward, airWeight), 0f, spread);
    }

    private void ApplyBodyAndHead()
    {
        float idleWeight = 1f - moveWeight;

        // 걸음마다 두 번 통통 (|sin|은 한 주기에 봉우리가 두 개). 가만히 있으면 숨쉬기.
        float bounce = Mathf.Abs(Mathf.Sin(gaitPhase)) * stepBounceHeight * moveWeight * (1f - airWeight);
        float breath = Mathf.Sin(idleTime * breathSpeed) * breathHeight * idleWeight;
        Vector3 position = upperBodyBasePosition;
        position.y += bounce + breath;
        upperBody.localPosition = position;

        // X축 + 방향 = 앞으로 숙이기
        float lean = runLeanAngle * runWeight * moveWeight;
        upperBody.localRotation = Quaternion.Euler(lean, 0f, 0f);

        // 가만히 있을 때만 천천히 두리번거린다. 두 개의 느린 사인을 섞어 규칙적으로 안 보이게 한다.
        float look = (Mathf.Sin(idleTime * 0.45f) + Mathf.Sin(idleTime * 0.17f + 1.3f) * 0.6f) * 0.6f * lookAroundAngle * idleWeight;
        head.localRotation = Quaternion.Euler(-lean * 0.5f, look, 0f);
    }

    private void ApplySquash(float deltaTime)
    {
        squash = Mathf.MoveTowards(squash, 0f, squashRecoverSpeed * landSquash * deltaTime);
        // 기준점이 발바닥이라서 세로로 눌러도 발은 땅에 붙어 있다.
        // 부피가 줄어 보이지 않게, 납작해진 만큼 옆으로 조금 퍼지게 한다.
        transform.localScale = new Vector3(
            baseScale.x * (1f + squash * 0.5f),
            baseScale.y * (1f - squash),
            baseScale.z * (1f + squash * 0.5f));
    }
}
