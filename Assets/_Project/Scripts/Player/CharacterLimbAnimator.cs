// =============================================================================
// CharacterLimbAnimator.cs
// 역할: 가면 원정대 캐릭터의 팔다리를 코드로 움직인다. 대기(숨쉬기·두리번), 걷기, 달리기, 점프, 착지.
//       디테일: 걸음마다 무게 이동(몸 좌우 기울기·허리 비틀기), 머리는 흔들림을 덜 받게 반대로 잡기,
//       출발·멈춤 때 앞뒤로 쏠림, 돌 때 안쪽으로 기울기, 높이 떨어질수록 깊게 주저앉는 착지,
//       오래 달린 뒤 멈추면 숨을 몰아쉬며 고개를 숙이는 "숨 고르기".
//       다리는 CrewLegGait이 맡는다 (땅에 닿은 발이 제자리를 지키고 비탈에 맞춘다).
//       배낭·랜턴·목도리처럼 따라 흔들리는 부품은 CharacterSecondaryMotion이 맡는다.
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
    [SerializeField, Tooltip("다리 걸음. 발이 땅에서 미끄러지지 않게 보폭과 박자를 정하고 비탈에 발을 맞춘다")]
    private CrewLegGait legGait = new CrewLegGait();
    [SerializeField, Tooltip("걸을 때 팔을 흔드는 최대 각도 (도)")]
    private float walkArmAngle = 28f;
    [SerializeField, Tooltip("달릴 때 팔을 흔드는 최대 각도 (도)")]
    private float runArmAngle = 45f;
    [SerializeField, Tooltip("걸음마다 몸이 위아래로 통통 튀는 높이 (미터)")]
    private float stepBounceHeight = 0.05f;
    [SerializeField, Tooltip("달릴 때 몸을 앞으로 숙이는 각도 (도)")]
    private float runLeanAngle = 12f;

    [Header("무게 이동 (걸음마다)")]
    [SerializeField, Tooltip("걸을 때 디딘 발 쪽으로 몸이 기우는 각도 (도)")]
    private float walkSwayAngle = 3f;
    [SerializeField, Tooltip("달릴 때 디딘 발 쪽으로 몸이 기우는 각도 (도)")]
    private float runSwayAngle = 4.5f;
    [SerializeField, Tooltip("팔 흔들기에 맞춰 어깨(허리 위)가 좌우로 비틀리는 각도 (도)")]
    private float torsoTwistAngle = 6f;
    [SerializeField, Range(0f, 1f), Tooltip("몸이 흔들려도 머리는 덜 흔들리게 반대로 잡아 주는 정도. 1이면 머리가 거의 수평 유지")]
    private float headStabilize = 0.7f;

    [Header("출발·멈춤·회전 쏠림")]
    [SerializeField, Tooltip("속도가 1(m/s²)씩 빨라지거나 느려질 때 앞뒤로 쏠리는 각도 (도). 출발하면 앞으로, 급히 멈추면 뒤로")]
    private float accelerationLeanPerUnit = 0.9f;
    [SerializeField, Tooltip("출발·멈춤 쏠림 최대 각도 (도)")]
    private float maxAccelerationLean = 9f;
    [SerializeField, Tooltip("1초에 1도 돌 때 안쪽으로 기우는 각도 (도). 달리면서 크게 돌면 자전거처럼 기운다")]
    private float turnLeanPerDegree = 0.03f;
    [SerializeField, Tooltip("회전 기울기 최대 각도 (도)")]
    private float maxTurnLean = 8f;

    [Header("대기")]
    [SerializeField, Tooltip("가만히 있을 때 팔을 몸에서 벌리는 각도 (도). 0이면 위팔이 몸통에 더 깊이 묻힌다. 크면 팔과 몸통 사이가 떠서 그림자에서 팔이 허공에 뜬 것처럼 보인다(어깨 0.47 기준 8도까지 붙어 보임)")]
    private float restArmSpread = 8f;
    [SerializeField, Tooltip("숨쉬기 빠르기 (초당 횟수에 가까운 값)")]
    private float breathSpeed = 1.6f;
    [SerializeField, Tooltip("숨쉴 때 몸이 오르내리는 높이 (미터)")]
    private float breathHeight = 0.012f;
    [SerializeField, Tooltip("두리번거릴 때 고개를 좌우로 돌리는 최대 각도 (도)")]
    private float lookAroundAngle = 14f;

    [Header("숨 고르기 (오래 달린 뒤)")]
    [SerializeField, Tooltip("이만큼(초) 계속 달리면 완전히 지친다")]
    private float secondsToTired = 4f;
    [SerializeField, Tooltip("지친 상태에서 숨이 완전히 돌아오는 시간 (초)")]
    private float secondsToRecover = 5f;
    [SerializeField, Tooltip("지쳤을 때 숨쉬기 빠르기 (평소 breathSpeed 대신)")]
    private float tiredBreathSpeed = 4.2f;
    [SerializeField, Tooltip("지쳤을 때 숨쉴 때 몸이 오르내리는 높이 (미터)")]
    private float tiredBreathHeight = 0.028f;
    [SerializeField, Tooltip("지쳐서 멈췄을 때 몸을 앞으로 숙이는 각도 (도)")]
    private float tiredLeanAngle = 16f;
    [SerializeField, Tooltip("지쳐서 멈췄을 때 고개를 떨구는 각도 (도)")]
    private float tiredHeadDrop = 12f;

    [Header("점프·착지")]
    [SerializeField, Tooltip("공중에서 팔을 옆으로 벌리는 각도 (도)")]
    private float airArmSpread = 55f;
    [SerializeField, Tooltip("공중에서 앞다리를 드는 각도 (도)")]
    private float airLegLift = 30f;
    [SerializeField, Tooltip("착지할 때 몸이 눌리는 정도 (0.15 = 15% 납작). 높이 떨어질수록 이 값까지 커진다")]
    private float landSquash = 0.14f;
    [SerializeField, Tooltip("눌린 몸이 원래대로 돌아오는 빠르기")]
    private float squashRecoverSpeed = 9f;
    [SerializeField, Tooltip("세게 착지할 때 무릎을 굽혀 허리가 내려가는 깊이 (미터)")]
    private float landDipHeight = 0.12f;
    [SerializeField, Tooltip("세게 착지할 때 몸을 앞으로 숙이는 각도 (도)")]
    private float landDipLean = 14f;
    [SerializeField, Tooltip("착지 자세에서 다시 일어서는 데 걸리는 시간 (초)")]
    private float landRecoverTime = 0.45f;
    [SerializeField, Tooltip("이 속도(m/s)보다 느리게 떨어지면 가볍게 착지 (작은 점프)")]
    private float lightLandingSpeed = 4f;
    [SerializeField, Tooltip("이 속도(m/s) 이상으로 떨어지면 가장 깊게 주저앉는다")]
    private float heavyLandingSpeed = 11f;
    [SerializeField, Tooltip("떨어질 때 팔을 위로 더 드는 각도 (도). 높은 곳에서 떨어지면 허우적댄다")]
    private float fallArmRaise = 30f;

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

    private float breathPhase;    // 숨쉬기 주기. 빠르기가 바뀌어도 끊기지 않게 시간 대신 누적한다
    private float fatigue;        // 0 = 멀쩡, 1 = 숨이 턱까지 참 (오래 달리면 오른다)
    private float landImpact;     // 착지 직후 주저앉은 정도 (1 → 0으로 줄어든다)
    private float lowestAirSpeed; // 이번 점프에서 가장 빨리 떨어진 속도 (음수)

    // 몸 전체가 실제로 어떻게 움직였는지 (위치·방향 변화로 계산). 내 캐릭터와 다른 사람 캐릭터 모두 같은 방법으로 잰다.
    private Vector3 lastRootPosition;
    private float lastYaw;
    private float lastSpeed;
    private float verticalSpeed;     // 위(+)/아래(-) 속도 (m/s)
    private float yawRate;           // 도는 빠르기 (초당 도). + = 오른쪽으로 돈다
    private Vector3 rootVelocity;    // 실제로 움직인 바닥 방향 속도 (m/s, 월드 기준)
    private Vector3 moveDirection = Vector3.forward; // 캐릭터 기준 움직이는 방향 (뒤로 걸으면 z가 음수)
    private float forwardAcceleration; // 빨라지는(+)/느려지는(-) 정도 (m/s²)
    private bool hasRootSample;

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
        legGait.Setup(transform, leftLeg, rightLeg);
    }

    private void OnEnable()
    {
        // 쓰러졌다가 다시 켜질 때 예전 위치로 속도를 계산해 튀지 않게 한다
        hasRootSample = false;
    }

    private void OnDisable()
    {
        // 쓰러짐 동작이 다리를 넘겨받는다. 비탈에 맞춰 옮겨 둔 다리와 장화를 처음 자리로 돌려놓는다.
        legGait.ResetPose();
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
        if (deltaTime <= 0f)
        {
            return; // 일시정지 중
        }
        TrackRootMotion(deltaTime);
        UpdateWeights(deltaTime);
        UpdateFatigue(deltaTime);

        // 걸음 박자. 발이 미끄러지지 않게 하는 보폭 계산은 CrewLegGait이 이 박자에 맞춰 한다.
        float groundSpeed = GroundSpeed();
        float cadence = legGait.GetCadence(groundSpeed, movement.WalkSpeed, movement.SprintSpeed);
        if (movement.IsGrounded && groundSpeed > 0.05f)
        {
            gaitPhase += cadence * deltaTime * Mathf.PI * 2f;
            if (gaitPhase > Mathf.PI * 2f)
            {
                gaitPhase -= Mathf.PI * 2f;
            }
        }
        idleTime += deltaTime;
        breathPhase += Mathf.Lerp(breathSpeed, tiredBreathSpeed, fatigue) * deltaTime;
        if (breathPhase > Mathf.PI * 2f)
        {
            breathPhase -= Mathf.PI * 2f;
        }
        landImpact = Mathf.MoveTowards(landImpact, 0f, deltaTime / Mathf.Max(0.05f, landRecoverTime));

        ApplyLegs(groundSpeed, cadence, deltaTime);
        ApplyArms();
        ApplyBodyAndHead();
        ApplySquash(deltaTime);
    }

    // 지금 얼마나 걷는지/뛰는지/떠 있는지를 0~1 값으로 부드럽게 따라가게 한다.
    private void UpdateWeights(float deltaTime)
    {
        float speed = GroundSpeed();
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

        // 공중에 있는 동안 가장 빨리 떨어진 속도를 기억한다 (착지 세기를 정하려고)
        if (!movement.IsGrounded)
        {
            lowestAirSpeed = Mathf.Min(lowestAirSpeed, verticalSpeed);
        }

        // 땅에 막 닿은 순간: 높이 떨어졌을수록 깊게 주저앉고 몸도 더 눌린다.
        // 작은 점프도 0.3만큼은 눌러 준다 (착지했다는 느낌)
        if (movement.IsGrounded && !wasGrounded)
        {
            float hardness = Mathf.InverseLerp(lightLandingSpeed, heavyLandingSpeed, -lowestAirSpeed);
            landImpact = Mathf.Lerp(0.3f, 1f, hardness);
            squash = landSquash * landImpact;
        }
        if (movement.IsGrounded)
        {
            lowestAirSpeed = 0f;
        }
        wasGrounded = movement.IsGrounded;
    }

    // 몸 전체의 위치·방향 변화로 위아래 속도, 도는 빠르기, 빨라지는 정도를 잰다.
    // 이동 스크립트에 새 값을 요구하지 않아서 네트워크 대원에도 그대로 쓸 수 있다.
    private void TrackRootMotion(float deltaTime)
    {
        Vector3 position = transform.position;
        float yaw = transform.eulerAngles.y;
        float speed = movement.HorizontalSpeed;
        // 처음이거나 순간이동(부활 등)이면 기록만 하고 넘어간다
        if (!hasRootSample || (position - lastRootPosition).sqrMagnitude > 4f)
        {
            hasRootSample = true;
            lastRootPosition = position;
            lastYaw = yaw;
            lastSpeed = speed;
            verticalSpeed = 0f;
            rootVelocity = Vector3.zero;
            yawRate = 0f;
            forwardAcceleration = 0f;
            return;
        }
        // 1 - e^(-빠르기×시간): 프레임 수가 달라도 같은 정도로 부드럽게 따라가는 비율
        float fast = 1f - Mathf.Exp(-12f * deltaTime);
        float slow = 1f - Mathf.Exp(-6f * deltaTime);
        verticalSpeed = Mathf.Lerp(verticalSpeed, (position.y - lastRootPosition.y) / deltaTime, fast);
        Vector3 moved = position - lastRootPosition;
        moved.y = 0f;
        rootVelocity = Vector3.Lerp(rootVelocity, moved / deltaTime, fast);
        // 어느 쪽으로 걷는지. 거의 멈췄을 때는 방향이 의미 없으니 마지막 방향을 그대로 둔다.
        if (rootVelocity.sqrMagnitude > 0.04f)
        {
            Vector3 local = transform.InverseTransformDirection(rootVelocity);
            local.y = 0f;
            // 앞에서 뒤로 바뀔 때 방향 길이가 줄었다 늘면서 보폭도 자연스럽게 줄었다 는다
            moveDirection = Vector3.Lerp(moveDirection, local.normalized, fast);
        }
        // DeltaAngle: 359도 → 1도를 "2도 돌았다"로 계산해 준다 (358도로 착각하지 않게)
        yawRate = Mathf.Lerp(yawRate, Mathf.DeltaAngle(lastYaw, yaw) / deltaTime, slow);
        forwardAcceleration = Mathf.Lerp(forwardAcceleration, Mathf.Clamp((speed - lastSpeed) / deltaTime, -30f, 30f), slow);
        lastRootPosition = position;
        lastYaw = yaw;
        lastSpeed = speed;
    }

    // 걸음에 쓰는 속도. 벽에 막혀 못 나아가면 이동 스크립트의 속도는 그대로여도 발은 멈춰야 한다.
    private float GroundSpeed()
    {
        return Mathf.Min(movement.HorizontalSpeed, rootVelocity.magnitude);
    }

    // 달리면 숨이 차오르고, 달리지 않으면 천천히 돌아온다.
    private void UpdateFatigue(float deltaTime)
    {
        float running = runWeight * moveWeight * (1f - airWeight);
        if (running > 0.5f)
        {
            fatigue += deltaTime / Mathf.Max(0.1f, secondsToTired);
        }
        else
        {
            fatigue -= deltaTime / Mathf.Max(0.1f, secondsToRecover);
        }
        fatigue = Mathf.Clamp01(fatigue);
    }

    private void ApplyLegs(float groundSpeed, float cadence, float deltaTime)
    {
        // 떨어지는 중에는 다리를 아래로 뻗어 착지를 준비한다 (올라갈 때는 앞다리를 든다)
        float falling = FallingWeight();
        float airLeft = Mathf.Lerp(-airLegLift, -airLegLift * 0.35f, falling);
        float airRight = Mathf.Lerp(airLegLift * 0.4f, airLegLift * 0.15f, falling);
        // 착지 직후에는 두 발을 조금 벌려 버틴다
        float brace = 5f * landImpact;
        legGait.Apply(groundSpeed, cadence, runWeight, moveDirection, gaitPhase, airWeight, airLeft, airRight, brace, deltaTime);
    }

    private void ApplyArms()
    {
        // 팔은 다리와 반대로 흔든다 (왼발이 앞이면 오른팔이 앞). 사람 걸음과 같다.
        float swing = Mathf.Sin(gaitPhase) * Mathf.Lerp(walkArmAngle, runArmAngle, runWeight) * moveWeight;
        float idleWeight = 1f - moveWeight;
        float tiredIdle = fatigue * idleWeight;
        float breath = Mathf.Sin(breathPhase);
        // 가만히 있을 때 숨에 맞춰 팔이 조금 벌어졌다 오므라든다. 지치면 어깨가 들썩여 더 크게.
        float idleSway = breath * Mathf.Lerp(2f, 5f, fatigue) * idleWeight;
        float falling = FallingWeight();
        float spread = Mathf.Lerp(restArmSpread + idleSway - 4f * tiredIdle, airArmSpread + 15f * falling, airWeight) + 20f * landImpact;
        // 지쳐서 멈추면 팔이 앞으로 축 늘어지고(무릎 짚기 직전), 세게 착지하면 균형을 잡으려고 팔이 앞으로 나간다
        float hangForward = -10f * tiredIdle - 25f * landImpact;
        float airForward = -20f - fallArmRaise * falling;

        leftArm.localRotation = Quaternion.Euler(Mathf.Lerp(swing + hangForward, airForward, airWeight), 0f, -spread);
        rightArm.localRotation = Quaternion.Euler(Mathf.Lerp(-swing + hangForward, airForward, airWeight), 0f, spread);
    }

    private void ApplyBodyAndHead()
    {
        float idleWeight = 1f - moveWeight;
        float groundWeight = 1f - airWeight;
        float tiredIdle = fatigue * idleWeight;

        // 걸음 높낮이: 다리가 몸 아래를 지나갈 때(sin = 0) 가장 높고, 발을 내디딜 때(sin = ±1) 가장 낮다.
        // 사람 걸음처럼 걸음마다 두 번 오르내린다.
        float bounce = (1f - Mathf.Abs(Mathf.Sin(gaitPhase))) * stepBounceHeight * moveWeight * groundWeight;
        // 숨쉬기: 지칠수록 빠르고 크게. 걸을 때도 지쳐 있으면 조금 보인다
        float breathHeightNow = Mathf.Lerp(breathHeight, tiredBreathHeight, fatigue);
        float breath = Mathf.Sin(breathPhase) * breathHeightNow * Mathf.Max(idleWeight, fatigue * 0.4f);
        // 착지: 무릎을 굽혀 허리가 내려간다. 사인 곡선으로 부드럽게 내려갔다 올라온다
        float dip = landDipHeight * Mathf.Sin(landImpact * Mathf.PI * 0.5f);
        Vector3 position = upperBodyBasePosition;
        position.y += bounce + breath - dip - legGait.BodyDrop;
        upperBody.localPosition = position;

        // 앞뒤(X축, + = 앞으로 숙이기): 달리기 + 출발·멈춤 쏠림 + 착지 + 지쳐서 숙이기
        float runLean = runLeanAngle * runWeight * moveWeight;
        float accelerationLean = Mathf.Clamp(forwardAcceleration * accelerationLeanPerUnit, -maxAccelerationLean, maxAccelerationLean) * groundWeight;
        float lean = runLean + accelerationLean + landDipLean * landImpact + tiredLeanAngle * tiredIdle;

        // 좌우(Z축, + = 왼쪽으로 기울기): 디딘 발 쪽으로 무게 이동 + 돌 때 안쪽으로
        float sway = Mathf.Sin(gaitPhase) * Mathf.Lerp(walkSwayAngle, runSwayAngle, runWeight) * moveWeight * groundWeight;
        float turnLean = -Mathf.Clamp(yawRate * turnLeanPerDegree, -maxTurnLean, maxTurnLean) * moveWeight * groundWeight;
        float roll = sway + turnLean;

        // 비틀기(Y축): 팔과 함께 어깨가 돌아간다 (오른팔이 앞이면 오른쪽 어깨가 앞으로)
        float twist = -Mathf.Sin(gaitPhase) * torsoTwistAngle * moveWeight * groundWeight;
        upperBody.localRotation = Quaternion.Euler(lean, twist, roll);

        // 머리: 몸이 흔들린 만큼 반대로 잡아 시선이 덜 흔들린다 (사람은 걸을 때 머리를 수평으로 유지한다).
        // 가만히 있을 때만 천천히 두리번거린다. 두 개의 느린 사인을 섞어 규칙적으로 안 보이게 한다.
        float look = (Mathf.Sin(idleTime * 0.45f) + Mathf.Sin(idleTime * 0.17f + 1.3f) * 0.6f) * 0.6f * lookAroundAngle * idleWeight * (1f - fatigue);
        // 지쳤을 때는 숨에 맞춰 고개가 조금 끄덕인다
        float headDrop = tiredHeadDrop * tiredIdle + Mathf.Sin(breathPhase) * 3f * tiredIdle;
        float headPitch = -runLean * 0.5f - (landDipLean * landImpact + accelerationLean) * headStabilize * 0.5f + headDrop;
        head.localRotation = Quaternion.Euler(headPitch, look - twist * headStabilize, -roll * headStabilize);
    }

    // 공중에서 아래로 떨어지는 정도 (0 = 올라가는 중, 1 = 빠르게 떨어지는 중)
    private float FallingWeight()
    {
        return Mathf.Clamp01(-verticalSpeed / 6f) * airWeight;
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
