// =============================================================================
// PlayerMovement.cs
// 역할: 플레이어 캐릭터를 걷기/달리기/점프로 움직이고, 함정에 맞았을 때 밀려나게 한다.
//       가파른 비탈에서는 느려지고 미끄러진다 (경사 측정은 GroundSlopeSensor가 한다).
// 붙이는 곳: 플레이어 오브젝트 (CharacterController가 같이 붙어 있어야 한다).
//
// 왜 Rigidbody가 아니라 CharacterController인가:
//   Rigidbody(물리 엔진)는 미끄러짐, 튕김 같은 예측하기 어려운 움직임이 생기고
//   나중에 멀티플레이에서 위치를 맞추기도 까다롭다. CharacterController는
//   "이만큼 움직여라"를 우리가 직접 계산해서 넘기므로 조작감이 정확하고 가볍다.
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(GroundSlopeSensor))] // 없으면 Unity가 자동으로 붙인다
// ICrewMotionSource: 팔다리 움직임 코드가 속도·땅 여부를 읽어 가는 약속 (아래 HorizontalSpeed 등)
public class PlayerMovement : MonoBehaviour, ICrewMotionSource
{
    [Header("이동")]
    [SerializeField, Tooltip("걷는 속도 (초당 미터)")]
    private float walkSpeed = 4f;

    [SerializeField, Tooltip("달리기 키(왼쪽 Shift)를 누르고 있을 때 속도 (초당 미터)")]
    private float sprintSpeed = 7f;

    [SerializeField, Tooltip("목표 속도까지 붙는 빠르기. 클수록 키를 누르자마자 최고 속도가 된다")]
    private float acceleration = 30f;

    [SerializeField, Tooltip("캐릭터가 이동 방향으로 몸을 돌리는 빠르기. 클수록 빨리 돈다 (1인칭에서는 쓰지 않음)")]
    private float turnSpeed = 12f;

    [SerializeField, Tooltip("켜면(1인칭) 몸이 항상 카메라가 보는 좌우 방향을 본다. 끄면(3인칭) 걷는 방향으로 몸을 돌린다")]
    private bool faceCameraDirection = true;

    [Header("점프와 중력")]
    [SerializeField, Tooltip("점프 높이 (미터)")]
    private float jumpHeight = 1.2f;

    [SerializeField, Tooltip("중력 가속도. 음수여야 아래로 떨어진다. 현실은 -9.81이지만 게임은 조금 세게 해야 덜 둥둥 뜬다")]
    private float gravity = -20f;

    [Header("사다리")]
    [SerializeField, Tooltip("사다리를 오르내리는 속도 (초당 미터). W = 오르기, S = 내리기")]
    private float climbSpeed = 2.4f;

    [SerializeField, Tooltip("사다리에 붙어 있을 때 앞뒤좌우로 움직이는 속도 배율. 꼭대기에서 발판으로 넘어가거나 옆으로 내릴 때 쓴다")]
    private float climbHorizontalMultiplier = 0.5f;

    [SerializeField, Tooltip("사다리 구역 앞뒤 가장자리에서 이 거리(미터) 안으로 들어가면 가운데 쪽으로 몸을 되돌린다. 사다리에서 뒤로 빠져 떨어지지 않게")]
    private float ladderEdgeMargin = 0.3f;

    [SerializeField, Tooltip("사다리 구역 밖으로 빠지려 할 때 되돌리는 최대 빠르기 (미터/초)")]
    private float ladderPullSpeed = 2f;

    [SerializeField, Min(0.1f), Tooltip("사다리 가운데에서 옆으로 이만큼(미터)까지만 몸이 비껴날 수 있다. 넘으면 사다리에서 떨어진다 (구역 상자가 더 좁으면 상자 폭)")]
    private float ladderHalfWidth = 0.45f;

    [Header("사다리 꼭대기 넘기")]
    [SerializeField, Tooltip("사다리를 오르다 발판이 손 닿는 곳에 오면 앞쪽으로 얼마 떨어진 곳을 살필지 (미터)")]
    private float climbOverReach = 0.75f;

    [SerializeField, Tooltip("발판이 발 위로 이 높이(미터) 안에 있으면 짚고 올라선다")]
    private float climbOverMaxRise = 0.95f;

    [SerializeField, Tooltip("올라서는 동작 전체 시간 (초)")]
    private float climbOverSeconds = 0.85f;

    [SerializeField, Range(0.1f, 0.9f), Tooltip("동작 앞부분(몸을 끌어올리는 부분)이 차지하는 비율")]
    private float climbOverUpFraction = 0.55f;

    [Header("가파른 비탈 (각도 기준은 GroundSlopeSensor)")]
    [SerializeField, Tooltip("벽 직전(50도 근처) 비탈을 오를 때 속도 배율. 35도부터 점점 이 값까지 느려진다")]
    private float steepUphillSpeedMultiplier = 0.45f;

    [SerializeField, Tooltip("35~50도 비탈에서 저절로 아래로 밀리는 최대 속도 (초당 미터). 가파를수록 이 값에 가까워진다")]
    private float slopeCreepSpeed = 1.2f;

    [SerializeField, Tooltip("50도 이상 벽에서 미끄러져 내려오는 최고 속도 (초당 미터)")]
    private float wallSlideSpeed = 9f;

    [SerializeField, Tooltip("미끄러지는 속도가 붙는 빠르기. 클수록 벽에 닿자마자 빨리 미끄러진다")]
    private float slideAcceleration = 14f;

    [SerializeField, Tooltip("평지에 내려선 뒤 미끄러지던 힘이 멈추는 빠르기. 작을수록 비탈 아래에서 더 밀려 나간다")]
    private float slideStopDeceleration = 10f;

    [Header("넉백(밀려남)")]
    [SerializeField, Tooltip("함정에 맞고 밀려난 힘이 줄어드는 빠르기. 클수록 빨리 멈춘다")]
    private float knockbackDamping = 8f;

    [Header("연결")]
    [SerializeField, Tooltip("이동 방향의 기준이 되는 카메라. 비워 두면 시작할 때 Main Camera를 찾는다")]
    private Transform cameraTransform;

    // 땅에 서 있을 때 아래로 살짝 눌러 주는 속도.
    // 0으로 두면 경사로를 내려갈 때 isGrounded가 깜빡여서 점프가 안 되는 문제가 생긴다.
    private const float GroundStickVelocity = -2f;

    private CharacterController controller;
    private GroundSlopeSensor slopeSensor;

    // 입력 액션은 Awake에서 한 번만 찾아 둔다. (매 프레임 FindAction을 하면 느리다)
    private InputAction moveAction;
    private InputAction jumpAction;
    private InputAction sprintAction;

    // 현재 속도. 수평(바닥 방향)과 수직(위아래)을 따로 관리하면 점프/중력 계산이 쉬워진다.
    private Vector3 horizontalVelocity;
    private float verticalVelocity;
    private Vector3 knockbackVelocity;
    // 비탈에서 미끄러지는 속도 (아래쪽 성분 포함). 키 입력 속도와 따로 둬야 "걸으려 해도 밀리는" 느낌이 난다.
    private Vector3 slideVelocity;

    // false면 키 입력을 무시한다 (쓰러졌을 때 등). 중력과 넉백은 계속 받는다.
    private bool controlEnabled = true;

    [Header("유령")]
    [SerializeField, Tooltip("유령일 때 중력 배율. 작을수록 둥실둥실 천천히 떨어진다")]
    private float ghostGravityScale = 0.25f;

    [SerializeField, Tooltip("유령일 때 이동 속도 배율")]
    private float ghostSpeedMultiplier = 1.1f;

    [SerializeField, Tooltip("유령일 때 점프 키 한 번에 떠오르는 높이 (미터). 공중에서도 누를 수 있다")]
    private float ghostFlutterHeight = 0.9f;

    // 유령 상태인지. 쓰러진 뒤 몸을 떠나면 PlayerHealth가 켠다.
    private bool isGhost;

    // 함정 효과: 발이 묶인 시간(올가미, 구덩이 착지), 느려진 시간(독침).
    // "언제까지"를 시각으로 저장하면 매 프레임 남은 시간을 빼 줄 필요가 없다.
    private float immobilizedUntilTime;
    private float slowedUntilTime;
    private float slowMultiplier = 1f;

    // 상호작용(줍기, 상자 열기 등) 중에는 제자리에 선다. 무거운 짐을 들면 느려지고 점프를 못 한다.
    // 함정의 Immobilize/ApplySlow와 따로 두는 이유: 저건 "몇 초 동안"이고, 이건 "행동이 끝날 때까지"라서.
    private bool actionLocked;
    private float carrySpeedMultiplier = 1f;
    // 도구(랜턴 들기)를 쓰는 동안의 속도 배율. 1 = 원래 속도.
    private float toolSpeedMultiplier = 1f;
    private bool carryBlocksJump;

    // 올가미에 발목이 걸려 매달린 상태. 함정이 매 프레임 "발목 위치"를 정해 주고, 몸은 그 위치를 따라간다.
    // 매달린 동안은 키 입력, 중력, 넉백을 모두 무시한다 (몸의 위치는 함정이 정한다).
    private bool isHeld;
    private Vector3 heldAnklePosition;
    private float heldUpsideDown; // 0 = 똑바로, 1 = 거꾸로. 발목에서 몸 가운데까지 방향을 정한다

    // 사다리 구역 안에 마지막으로 있었던 시각 (LadderZone이 구역 안에 있는 동안 물리 틱마다 알린다).
    // 예전엔 들어옴/나감 횟수를 셌는데, 부활(순간이동)이나 뛰어내리기 뒤 구역 안에 그대로 서 있으면
    // "들어옴"이 다시 오지 않아 사다리를 못 오르는 버그가 있었다 (테스트 지적). 시각으로 보면 그런 일이 없다.
    private float lastLadderTouchTime = -10f;
    // 뛰어내린 직후 잠깐은 다시 붙지 않는다 (구역 안에서 점프하자마자 다시 달라붙지 않게)
    private float ladderReleaseUntilTime;
    private Transform currentLadder;      // 지금 붙은 사다리 구역 (앞뒤 = 구역의 z축)
    private float currentLadderHalfDepth; // 구역 깊이의 절반 (미터)
    private float currentLadderHalfWidth = 0.5f; // 구역 폭의 절반 (미터)
    // 사다리 꼭대기 넘기 (자동 동작) 상태
    private bool climbOverActive;
    private float climbOverStartTime;
    private Vector3 climbOverFrom;
    private Vector3 climbOverTo;
    private const float LadderTouchGrace = 0.15f; // 물리 틱 몇 번 사이의 틈은 "아직 붙어 있음"으로 본다

    // ---- 애니메이션 등 다른 스크립트가 "읽기만" 하는 현재 상태 ----
    // 값을 바꾸는 건 이 스크립트만 한다. (멀티플레이에서는 다른 사람 캐릭터의 이 값들을 서버에서 받아 채우게 된다)

    /// <summary>수평 이동 속도 (초당 미터). 넉백으로 밀려나는 속도는 빼고, 스스로 걷거나 뛰는 속도만.</summary>
    public float HorizontalSpeed => horizontalVelocity.magnitude;

    /// <summary>위아래 속도 (초당 미터). 양수면 올라가는 중, 음수면 떨어지는 중.</summary>
    public float VerticalSpeed => verticalVelocity;

    /// <summary>땅에 서 있는지.</summary>
    public bool IsGrounded { get; private set; }

    /// <summary>걷기 속도. 애니메이션이 "지금 걷는지 뛰는지" 판단할 때 기준으로 쓴다.</summary>
    public float WalkSpeed => walkSpeed;

    /// <summary>달리기 속도.</summary>
    public float SprintSpeed => sprintSpeed;

    /// <summary>올가미 등에 발이 묶여 움직일 수 없는 중인지. 애니메이션이 "버둥거리는" 자세를 고를 때 쓸 수 있다.</summary>
    public bool IsImmobilized => Time.time < immobilizedUntilTime;

    /// <summary>독침 등으로 느려진 중인지.</summary>
    public bool IsSlowed => Time.time < slowedUntilTime;

    /// <summary>올가미 등에 매달려 있는지. 매달린 자세(CharacterHangPose)가 읽는다.</summary>
    public bool IsHeld => isHeld;

    /// <summary>매달린 몸이 얼마나 뒤집혔는지 (0 = 똑바로, 1 = 완전히 거꾸로). 매달린 자세가 읽는다.</summary>
    public float HeldUpsideDown => heldUpsideDown;

    /// <summary>사다리에 붙어 있는지. 붙어 있으면 중력 대신 W/S로 오르내린다.</summary>
    public bool IsClimbing => !isHeld && Time.time >= ladderReleaseUntilTime && Time.time - lastLadderTouchTime < LadderTouchGrace;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        slopeSensor = GetComponent<GroundSlopeSensor>();

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        // InputSystem.actions = 프로젝트 전체에서 쓰는 입력 설정(Assets/InputSystem_Actions).
        // 나중에 키 변경(리바인딩) 기능을 붙여도 여기 코드는 그대로 쓸 수 있다.
        InputActionAsset actions = InputSystem.actions;
        if (actions == null)
        {
            Debug.LogError("[PlayerMovement] 프로젝트 입력 설정(InputSystem.actions)을 찾지 못했습니다. Project Settings > Input System Package를 확인하세요.");
            enabled = false;
            return;
        }
        moveAction = actions.FindAction("Player/Move", true);
        jumpAction = actions.FindAction("Player/Jump", true);
        sprintAction = actions.FindAction("Player/Sprint", true);
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;

        if (isHeld)
        {
            MoveToHeldPosition();
            return;
        }
        if (climbOverActive)
        {
            UpdateClimbOver();
            return;
        }

        // 발밑 경사를 먼저 잰다. 사다리에 붙어 있을 때는 벽에 붙은 게 정상이라 재지 않는다.
        if (!IsClimbing)
        {
            slopeSensor.Probe();
        }

        UpdateHorizontalVelocity(deltaTime);
        UpdateVerticalVelocity(deltaTime);
        UpdateSlideVelocity(deltaTime);

        // 넉백은 시간이 지나면서 0으로 줄어든다.
        knockbackVelocity = Vector3.MoveTowards(knockbackVelocity, Vector3.zero, knockbackDamping * deltaTime);

        // Vector3는 struct(값 타입)라서 new를 써도 힙 메모리 할당(가비지)이 생기지 않는다.
        Vector3 finalVelocity = horizontalVelocity + knockbackVelocity + slideVelocity;
        finalVelocity.y = verticalVelocity + slideVelocity.y;
        controller.Move(finalVelocity * deltaTime);
    }

    // 키 입력을 카메라 기준 방향으로 바꿔서 수평 속도를 정한다.
    private void UpdateHorizontalVelocity(float deltaTime)
    {
        // 조작이 막혀 있으면 키를 안 누른 것과 똑같이 처리한다 (속도가 부드럽게 0으로 줄어든다).
        // 발이 묶였을 때(올가미)도 같은 방식으로 제자리에 선다.
        bool canMove = controlEnabled && !IsImmobilized && !actionLocked;
        Vector2 input = canMove ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        if (IsClimbing)
        {
            // 사다리에서 S(뒤)는 "내려가기"다. 뒤로 걷기로도 읽으면 몸이 사다리에서 빠져 떨어진다 (테스트 지적).
            input.y = LadderClimbMath.WalkForwardInputOnLadder(input.y);
        }
        Vector3 moveDirection = GetCameraRelativeDirection(input);

        float targetSpeed = canMove && sprintAction.IsPressed() ? sprintSpeed : walkSpeed;
        if (IsSlowed)
        {
            targetSpeed *= slowMultiplier;
        }
        targetSpeed *= carrySpeedMultiplier;
        if (isGhost)
        {
            targetSpeed *= ghostSpeedMultiplier;
        }
        if (IsClimbing)
        {
            targetSpeed *= climbHorizontalMultiplier; // 사다리 위에서는 천천히 (꼭대기에서 발판으로 넘어가는 정도)
        }
        else
        {
            ApplySlopeToInput(ref moveDirection, ref targetSpeed);
        }
        targetSpeed *= toolSpeedMultiplier;
        Vector3 targetVelocity = moveDirection * targetSpeed;

        // MoveTowards: 현재 값에서 목표 값으로 "최대 이만큼씩만" 다가간다. 갑자기 튀지 않게 해 준다.
        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, acceleration * deltaTime);
        if (IsClimbing && currentLadder != null)
        {
            // 옆으로 비껴 나가면 가장자리에서 가운데로 되돌리고, 끝까지 나가면 손을 놓는다.
            // 오르는 중(W)에도 적용한다: 옆 허공에서 계속 오르던 버그 (테스트 지적).
            Vector3 sideAxis = currentLadder.right;
            sideAxis.y = 0f;
            if (sideAxis.sqrMagnitude > 0.0001f)
            {
                sideAxis.Normalize();
                float sideLimit = LadderClimbMath.LateralHalfWidth(currentLadderHalfWidth, ladderHalfWidth);
                float sideOffset = Vector3.Dot(transform.position - currentLadder.position, sideAxis);
                if (LadderClimbMath.IsBesideLadder(sideOffset, sideLimit, ladderEdgeMargin))
                {
                    lastLadderTouchTime = -10f;
                    ladderReleaseUntilTime = Time.time + 0.4f; // 떨어지는 동안 바로 다시 붙지 않는다
                }
                else
                {
                    float sidePull = LadderClimbMath.KeepInsideVelocity(sideOffset, sideLimit + ladderEdgeMargin, ladderEdgeMargin, ladderPullSpeed);
                    if (sidePull != 0f && Mathf.Sign(Vector3.Dot(horizontalVelocity, sideAxis)) == Mathf.Sign(sideOffset))
                    {
                        // 바깥으로 가는 속도만 없애고 되돌리는 속도를 준다
                        horizontalVelocity += sideAxis * (sidePull - Vector3.Dot(horizontalVelocity, sideAxis));
                    }
                }
            }
        }
        if (IsClimbing && currentLadder != null && input.y <= 0f)
        {
            // 내려가거나 매달려 있을 때만: 사다리 구역 앞뒤 가장자리 가까이 가면 가운데 쪽으로 되돌린다
            // (기운 사다리를 곧게 내려갈 때 밀려 나가는 것도 막는다). W로 오를 때는 꼭대기에서 앞으로 걸어
            // 발판으로 넘어가야 하니 붙잡지 않는다.
            Vector3 depthAxis = currentLadder.forward;
            depthAxis.y = 0f;
            if (depthAxis.sqrMagnitude > 0.0001f)
            {
                depthAxis.Normalize();
                float offset = Vector3.Dot(transform.position - currentLadder.position, depthAxis);
                float pull = LadderClimbMath.KeepInsideVelocity(offset, currentLadderHalfDepth, ladderEdgeMargin, ladderPullSpeed);
                horizontalVelocity += depthAxis * (pull - Vector3.Dot(horizontalVelocity, depthAxis) * (pull != 0f ? 1f : 0f));
            }
        }

        if (faceCameraDirection)
        {
            // 1인칭: 몸이 늘 내가 보는 쪽을 본다. 그래야 다른 사람 화면에서도 "저 사람이 어디를 보는지" 보이고,
            // E키 상호작용(PlayerInteractor)도 몸 앞쪽 = 화면 가운데 쪽을 고른다.
            // 조작이 막혔을 때(쓰러짐, 상자 여는 중 등)는 돌리지 않는다. 쓰러진 몸이 빙글빙글 돌면 이상하다.
            if (canMove && cameraTransform != null)
            {
                transform.rotation = Quaternion.Euler(0f, cameraTransform.eulerAngles.y, 0f);
            }
        }
        // 3인칭: 움직이는 중일 때만 몸을 이동 방향으로 돌린다. (멈추면 마지막 방향 유지)
        else if (moveDirection.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(moveDirection);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * deltaTime);
        }
    }

    // 가파른 비탈에서 오르막 쪽 입력을 줄인다.
    //   35~50도: 오르막으로 갈수록, 가파를수록 느려진다 (옆이나 내리막으로는 보통 속도).
    //   50도 이상(벽): 오르막 쪽 입력을 아예 지운다. 옆으로 비켜 가거나 내려가는 것만 된다.
    private void ApplySlopeToInput(ref Vector3 moveDirection, ref float targetSpeed)
    {
        float steepness = slopeSensor.HasGround ? slopeSensor.Steepness : 0f;
        if (steepness <= 0f)
        {
            return;
        }

        // 오르막 방향을 땅과 평행하게 눕힌다 (키 입력은 수평이라서).
        Vector3 uphill = -slopeSensor.DownhillDirection;
        uphill.y = 0f;
        if (uphill.sqrMagnitude < 0.0001f)
        {
            return;
        }
        uphill.Normalize();

        // dot: 정면으로 오르면 1, 옆으로 걸으면 0, 내려가면 음수
        float uphillAmount = Vector3.Dot(moveDirection, uphill);
        if (uphillAmount <= 0f)
        {
            return;
        }

        if (slopeSensor.IsOnWall)
        {
            moveDirection -= uphill * uphillAmount;
        }
        else
        {
            float slowest = Mathf.Lerp(1f, steepUphillSpeedMultiplier, steepness);
            targetSpeed *= Mathf.Lerp(1f, slowest, uphillAmount);
        }
    }

    // 비탈에서 저절로 아래로 밀리는 속도를 정한다.
    private void UpdateSlideVelocity(float deltaTime)
    {
        Vector3 targetSlide = Vector3.zero;
        float rate = slideStopDeceleration;

        if (!IsClimbing && slopeSensor.HasGround)
        {
            if (slopeSensor.IsOnWall)
            {
                // 벽: 서 있을 수 없다. 점점 빨라지며 미끄러져 내려온다.
                targetSlide = slopeSensor.DownhillDirection * wallSlideSpeed;
                rate = slideAcceleration;
            }
            else if (slopeSensor.Steepness > 0f)
            {
                // 가파른 비탈: 가만히 서 있어도 조금씩 밀린다. 가파를수록 빠르게.
                targetSlide = slopeSensor.DownhillDirection * (slopeCreepSpeed * slopeSensor.Steepness);
                rate = slideAcceleration;
            }
        }
        else if (!slopeSensor.HasGround)
        {
            // 공중: 아래로 떨어지는 건 중력이 맡는다. 미끄럼의 아래쪽 성분을 남기면 두 번 빨라진다.
            slideVelocity.y = 0f;
        }

        slideVelocity = Vector3.MoveTowards(slideVelocity, targetSlide, rate * deltaTime);
    }

    // W를 누르면 "카메라가 보는 쪽"으로 가야 자연스럽다. 그래서 카메라의 앞/오른쪽 방향을 기준으로 바꾼다.
    private Vector3 GetCameraRelativeDirection(Vector2 input)
    {
        if (cameraTransform == null)
        {
            return new Vector3(input.x, 0f, input.y);
        }

        // 카메라가 아래를 내려다봐도 땅을 파고들지 않도록 높이(y) 성분은 버린다.
        Vector3 forward = cameraTransform.forward;
        forward.y = 0f;
        forward.Normalize();
        Vector3 right = cameraTransform.right;
        right.y = 0f;
        right.Normalize();

        Vector3 direction = forward * input.y + right * input.x;

        // 대각선(W+D)으로 갈 때 더 빨라지지 않도록 길이를 1 이하로 자른다.
        if (direction.sqrMagnitude > 1f)
        {
            direction.Normalize();
        }
        return direction;
    }

    // 점프와 중력으로 위아래 속도를 정한다.
    private void UpdateVerticalVelocity(float deltaTime)
    {
        // 발이 어딘가에 닿았어도 그곳이 벽(50도 이상)이면 "서 있는" 것이 아니다.
        // 그래서 벽의 울퉁불퉁한 곳을 디딤판 삼아 점프로 타고 오르지 못한다.
        bool touchingGround = controller.isGrounded;
        bool onWall = touchingGround && !IsClimbing && slopeSensor.IsOnWall;
        bool isGrounded = touchingGround && !onWall;
        IsGrounded = isGrounded;

        // 벽에 닿아 있을 때도 아래로 누르는 속도를 리셋한다. 내려가는 건 미끄럼 속도가 맡는다 (중력이 계속 쌓이면 바닥에서 튄다).
        // 단, 발밑에 땅이 없는데 옆구리만 벽에 닿은 경우(절벽 벽에 딱 붙음)는 리셋하지 않는다.
        // 리셋하면 중력이 쌓이지 않아 벽에 붙은 채 안 떨어졌다 (테스트 지적). 이때는 그냥 떨어진다.
        if (touchingGround && verticalVelocity < 0f && (slopeSensor.HasGround || IsClimbing))
        {
            verticalVelocity = GroundStickVelocity;
        }

        bool canJump = controlEnabled && !IsImmobilized && !actionLocked && !carryBlocksJump;

        if (IsClimbing)
        {
            UpdateClimbVelocity(canJump);
            return; // 사다리에서는 중력을 받지 않는다
        }

        if (isGhost)
        {
            // 유령: 중력이 약하고, 공중에서도 점프 키로 둥실 떠오른다 (날갯짓처럼). 땅에 쿵 떨어지지 않는다.
            float ghostGravity = gravity * ghostGravityScale;
            if (canJump && jumpAction.WasPressedThisFrame())
            {
                verticalVelocity = Mathf.Sqrt(ghostFlutterHeight * -2f * ghostGravity);
            }
            verticalVelocity += ghostGravity * deltaTime;
            return;
        }

        if (isGrounded && canJump && jumpAction.WasPressedThisFrame())
        {
            // 물리 공식 v = √(2gh): 정확히 jumpHeight 만큼 올라가는 데 필요한 처음 속도.
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        verticalVelocity += gravity * deltaTime;
    }

    // 사다리: W(앞)를 누르면 오르고 S(뒤)를 누르면 내려간다. 손을 놓으면(키를 떼면) 그 자리에 멈춘다.
    // 점프 키를 누르면 사다리에서 손을 떼고 뒤로 살짝 뛰어내린다.
    private void UpdateClimbVelocity(bool canJump)
    {
        bool canMove = controlEnabled && !IsImmobilized && !actionLocked;
        float input = canMove ? moveAction.ReadValue<Vector2>().y : 0f;
        verticalVelocity = input * climbSpeed;
        IsGrounded = false;

        // 위로 오르는 중에 손 닿는 발판이 있으면 자동으로 짚고 올라선다 (허공을 쥔 채 오르지 않게)
        if (input > 0.1f && TryStartClimbOver())
        {
            verticalVelocity = 0f;
            return;
        }

        if (canJump && jumpAction.WasPressedThisFrame())
        {
            ladderReleaseUntilTime = Time.time + 0.5f; // 손을 뗐다. 0.5초 뒤에도 구역 안이면 다시 붙을 수 있다
            verticalVelocity = Mathf.Sqrt(jumpHeight * -1f * gravity); // 보통 점프의 약 70% 높이
            knockbackVelocity = -transform.forward * 2.5f; // 사다리 반대쪽(뒤)으로
        }
    }

    // 보는 방향 앞쪽에 올라설 만한 평평한 발판이 있는지 살핀다: 앞쪽 climbOverReach 지점의 위에서 아래로 광선을 쏴서
    // 발 위 climbOverMaxRise 안에 평평한 면(위쪽 성분 0.7 이상)이 있고, 그 위에 머리 공간이 있으면 그 자리로 올라선다.
    // 위쪽을 오르는 동안에만(그리고 한 번에 광선 하나) 부르므로 가볍다.
    private bool TryStartClimbOver()
    {
        Vector3 forward = transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
        {
            return false;
        }
        forward.Normalize();
        float feetY = controller.bounds.min.y;
        Vector3 probe = transform.position + forward * climbOverReach;
        probe.y = feetY + climbOverMaxRise + 0.05f;
        if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, climbOverMaxRise + 0.1f, ~(1 << 2), QueryTriggerInteraction.Ignore)
            || hit.normal.y < 0.7f)
        {
            return false;
        }
        // 올라설 자리: 발판 위. 몸 가운데 높이 = 발 높이에서 컨트롤러 가운데까지 + 여유
        float centerAboveFeet = controller.center.y + controller.height * 0.5f;
        Vector3 target = new Vector3(hit.point.x, hit.point.y + centerAboveFeet + controller.skinWidth + 0.02f, hit.point.z);
        // 그 자리에 몸이 들어가는지 (머리 위가 막혀 있으면 올라서지 않는다)
        float radius = controller.radius * 0.9f;
        Vector3 bottom = target + Vector3.up * (radius - centerAboveFeet + 0.05f);
        Vector3 top = target + Vector3.up * (controller.height - radius - centerAboveFeet + 0.05f);
        if (Physics.CheckCapsule(bottom, top, radius, ~(1 << 2), QueryTriggerInteraction.Ignore))
        {
            return false;
        }
        climbOverActive = true;
        climbOverStartTime = Time.time;
        climbOverFrom = transform.position;
        climbOverTo = target;
        horizontalVelocity = Vector3.zero;
        knockbackVelocity = Vector3.zero;
        return true;
    }

    // 올라서는 자동 동작: 앞부분은 위로(사다리 자세 그대로, 몸을 끌어올림), 뒷부분은 발판 쪽으로 걸어 들어간다.
    // 조작은 잠시 막힌다. 컨트롤러로 움직여서 벽·난간을 뚫지 않는다.
    private void UpdateClimbOver()
    {
        float t = (Time.time - climbOverStartTime) / climbOverSeconds;
        LadderClimbMath.ClimbOverPosition(climbOverFrom.x, climbOverFrom.y, climbOverFrom.z,
            climbOverTo.x, climbOverTo.y, climbOverTo.z, t, climbOverUpFraction, out float x, out float y, out float z);
        Vector3 wanted = new Vector3(x, y, z);
        controller.Move(wanted - transform.position);
        // 뒷부분에 들어서면 사다리 자세를 풀고 걷는 자세로 (두 손이 허공을 쥐지 않는다)
        if (t > climbOverUpFraction)
        {
            ladderReleaseUntilTime = Time.time + 0.6f;
        }
        if (t >= 1f)
        {
            climbOverActive = false;
            verticalVelocity = GroundStickVelocity;
            horizontalVelocity = Vector3.zero;
            lastLadderTouchTime = -10f;
            ladderReleaseUntilTime = Time.time + 0.6f; // 구역 안에서 끝나도 바로 다시 붙지 않는다
        }
    }

    /// <summary>사다리 구역 안에 있다 (LadderZone이 구역 안에 있는 동안 물리 틱마다 부른다).</summary>
    public void TouchLadder()
    {
        lastLadderTouchTime = Time.time;
    }

    /// <summary>사다리 구역 안에 있다. 구역 모양을 같이 받아 몸이 앞뒤로 빠지지 않게 붙잡는다 (LadderZone이 부른다).</summary>
    public void TouchLadder(Transform ladderZone, float halfDepth, float halfWidth)
    {
        currentLadderHalfWidth = halfWidth;
        TouchLadder(ladderZone, halfDepth);
    }

    public void TouchLadder(Transform ladderZone, float halfDepth)
    {
        lastLadderTouchTime = Time.time;
        currentLadder = ladderZone;
        currentLadderHalfDepth = halfDepth;
    }

    /// <summary>
    /// 캐릭터를 순간적으로 밀어낸다. 함정 같은 곳에서 부른다.
    /// impulse의 y가 양수면 위로도 튀어 오른다.
    /// </summary>
    public void ApplyKnockback(Vector3 impulse)
    {
        knockbackVelocity = new Vector3(impulse.x, 0f, impulse.z);
        if (impulse.y > 0f)
        {
            verticalVelocity = impulse.y;
        }
    }

    /// <summary>
    /// 키 입력으로 움직이는 것을 켜고 끈다. 쓰러졌을 때 PlayerHealth가 끈다.
    /// 꺼져 있어도 중력과 넉백은 계속 적용되어 몸이 자연스럽게 땅으로 떨어진다.
    /// </summary>
    public void SetControlEnabled(bool isEnabled)
    {
        controlEnabled = isEnabled;
    }

    /// <summary>
    /// 정해진 시간 동안 걷기와 점프를 막는다. (올가미, 구덩이에 떨어진 직후)
    /// 이미 묶여 있으면 더 늦게 끝나는 쪽을 따른다. 넉백과 중력은 계속 받는다.
    /// </summary>
    public void Immobilize(float duration)
    {
        immobilizedUntilTime = Mathf.Max(immobilizedUntilTime, Time.time + duration);
    }

    /// <summary>
    /// 정해진 시간 동안 이동 속도를 줄인다. multiplier 0.5면 절반 속도.
    /// </summary>
    public void ApplySlow(float multiplier, float duration)
    {
        slowMultiplier = Mathf.Clamp01(multiplier);
        slowedUntilTime = Mathf.Max(slowedUntilTime, Time.time + duration);
    }

    /// <summary>
    /// 상호작용 중 제자리에 세운다 (true). 끝나면 false. 키 입력만 막고 중력과 넉백은 계속 받는다.
    /// </summary>
    public void SetActionLocked(bool locked)
    {
        actionLocked = locked;
    }

    /// <summary>
    /// 도구를 쓰는 동안의 속도 배율 (랜턴을 들어 올리면 0.65 등). 1이면 원래 속도.
    /// 짐 들기(SetCarryLimits)와 따로 둬서 둘이 겹쳐도 서로 값을 덮어쓰지 않는다.
    /// </summary>
    public void SetToolSpeedMultiplier(float multiplier)
    {
        toolSpeedMultiplier = Mathf.Clamp01(multiplier);
    }

    /// <summary>
    /// 무거운 짐을 들었을 때의 제한. speedMultiplier 0.55면 걷기·달리기 모두 55% 속도. 짐을 내려놓으면 (1, false)로 되돌린다.
    /// </summary>
    public void SetCarryLimits(float speedMultiplier, bool blocksJump)
    {
        carrySpeedMultiplier = Mathf.Clamp01(speedMultiplier);
        carryBlocksJump = blocksJump;
    }

    /// <summary>
    /// 매달리기 시작 (올가미가 발목을 낚아챘을 때). 이때부터 몸은 SetHoldAnkle로 받은 위치를 따라간다.
    /// </summary>
    public void BeginHold(Vector3 anklePosition)
    {
        isHeld = true;
        climbOverActive = false;
        heldAnklePosition = anklePosition;
        heldUpsideDown = 0f;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        knockbackVelocity = Vector3.zero;
        slideVelocity = Vector3.zero;
    }

    /// <summary>
    /// 매달린 동안 매 프레임 부른다. anklePosition = 밧줄 끝(발목)의 월드 위치,
    /// upsideDown = 몸이 얼마나 뒤집혔는지 (0 = 똑바로 서 있음, 1 = 발목이 위, 머리가 아래).
    /// </summary>
    public void SetHoldAnkle(Vector3 anklePosition, float upsideDown)
    {
        heldAnklePosition = anklePosition;
        heldUpsideDown = Mathf.Clamp01(upsideDown);
    }

    /// <summary>
    /// 매달림을 끝낸다 (밧줄이 풀렸을 때). 그 자리에서 중력을 받아 떨어진다.
    /// </summary>
    public void EndHold()
    {
        isHeld = false;
        verticalVelocity = 0f;
    }

    // 몸 가운데 = 발목에서 (키의 절반)만큼 떨어진 곳. 똑바로면 아래, 거꾸로면 위가 발목이다.
    //   upsideDown 0 → 가운데 = 발목 + 위로 절반 (발이 아래)
    //   upsideDown 1 → 가운데 = 발목 - 위로 절반 (발이 위, 머리가 아래)
    private void MoveToHeldPosition()
    {
        float halfHeight = controller.height * 0.5f;
        Vector3 target = heldAnklePosition + Vector3.up * (halfHeight * (1f - 2f * heldUpsideDown));
        // Move로 옮기면 땅이나 바위에 박히지 않는다 (순간이동과 달리 충돌을 계산한다).
        controller.Move(target - transform.position);
        IsGrounded = false;
    }

    /// <summary>유령인지. 화면 효과나 다른 스크립트가 읽기만 한다.</summary>
    public bool IsGhost => isGhost;

    /// <summary>
    /// 유령 움직임을 켜고 끈다 (PlayerHealth가 부른다). 유령은 중력이 약하고 공중에서도 떠오를 수 있다.
    /// 켜는 순간 함정에 묶인 것, 느려진 것, 들고 있던 짐 제한이 모두 풀린다.
    /// </summary>
    public void SetGhostMode(bool ghost)
    {
        isGhost = ghost;
        isHeld = false;
        immobilizedUntilTime = 0f;
        slowedUntilTime = 0f;
        carrySpeedMultiplier = 1f;
        carryBlocksJump = false;
        verticalVelocity = 0f;
    }

    /// <summary>
    /// 캐릭터를 지정한 위치로 순간이동시킨다. (부활 지점으로 돌아갈 때 사용)
    /// </summary>
    public void TeleportTo(Vector3 position)
    {
        // CharacterController가 켜져 있으면 transform.position을 바꿔도 다음 프레임에 원래 위치로 되돌아간다.
        // 그래서 잠깐 끄고 옮긴 뒤 다시 켠다.
        controller.enabled = false;
        transform.position = position;
        controller.enabled = true;

        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        knockbackVelocity = Vector3.zero;
        slideVelocity = Vector3.zero;

        // 부활하면 함정 효과도 풀린다. 사다리에서도 떨어진다 (순간이동하면 구역 "나감"이 오지 않을 수 있다).
        isHeld = false;
        climbOverActive = false; // 사다리를 넘는 중이었어도 멈춘다
        lastLadderTouchTime = -10f; // 새 자리가 사다리 구역 안이면 다음 물리 틱에 다시 붙는다
        ladderReleaseUntilTime = 0f;
        immobilizedUntilTime = 0f;
        slowedUntilTime = 0f;
    }
}
