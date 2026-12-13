// =============================================================================
// FirstPersonHands.cs
// 역할: 1인칭 화면에서 "내 손"을 보여 준다. 줍기·상자 열기·유물 들기·사다리 오르기·어두운 곳에서 랜턴 들기를 할 때
//       화면 아래에서 손(소매 + 장갑)이 올라와 그 동작을 한다. 평소 걸을 때는 화면 밖에 내려가 있어 시야를 가리지 않는다.
// 붙이는 곳: Main Camera 아래 "FirstPersonHands" 오브젝트. TestMapBuilder.SetupCamera가 만들고 칸을 채운다.
//
// 왜 몸의 팔을 그대로 보여 주지 않나:
//   1인칭 카메라는 눈 높이에 고정되어 있고 몸은 숙이거나 흔들리므로, 몸의 팔은 화면에 반쯤 걸치거나 카메라를 뚫는다.
//   그래서 1인칭에서는 몸의 팔을 숨기고(그림자만 남김, FirstPersonBodyHider), 카메라에 붙은 손을 따로 움직인다.
//   다른 사람에게 보이는 내 모습은 네트워크 대원이라 이 손과 상관없다.
//
// 성능: 손이 화면 밖에 쉬고 있으면 그리지 않는다(렌더러 끔). 매 프레임 새 메모리를 만들지 않는다.
// =============================================================================
using UnityEngine;

// 몸의 행동 자세(50)와 팔다리 움직임이 끝난 뒤 그 결과를 읽어 손을 놓는다.
[DefaultExecutionOrder(130)]
public class FirstPersonHands : MonoBehaviour
{
    [Header("연결 (만들기 도구가 자동으로 채움)")]
    [SerializeField, Tooltip("내 플레이어 (PlayerMovement, PlayerHealth가 붙은 오브젝트)")]
    private Transform player;
    [SerializeField, Tooltip("왼손 (손바닥 가운데가 기준점, 소매는 뒤쪽으로 뻗어 있다)")]
    private Transform leftHand;
    [SerializeField, Tooltip("오른손")]
    private Transform rightHand;
    [SerializeField, Tooltip("어두운 지역에서 왼손에 드는 랜턴 (왼손의 자식)")]
    private GameObject heldLantern;

    [Header("자리 (카메라 기준, 미터. x 오른쪽, y 위, z 앞)")]
    [SerializeField, Tooltip("쉬는 자리: 화면 아래 밖. 오른손 기준이고 왼손은 x만 반대")]
    private Vector3 restPosition = new Vector3(0.24f, -0.62f, 0.3f);
    [SerializeField, Tooltip("어깨 위치 (오른쪽). 손이 어깨→손 방향을 보게 돌려서 소매가 어깨 쪽으로 이어진다")]
    private Vector3 shoulderPosition = new Vector3(0.25f, -0.55f, -0.1f);
    [SerializeField, Tooltip("손을 뻗을 때 눈에서 손까지 최대 거리 (미터). 목표가 더 멀면 그 방향으로 이만큼만 뻗는다")]
    private float armReach = 0.6f;
    [SerializeField, Tooltip("손을 뻗을 때 눈에서 손까지 최소 거리 (미터). 너무 가까우면 손이 화면을 가린다")]
    private float minReach = 0.32f;
    [SerializeField, Tooltip("뻗은 손을 목표를 바라보는 선에서 아래·옆으로 비키는 거리 (미터). 손이 목표를 가리지 않게")]
    private Vector3 reachOffset = new Vector3(0.05f, -0.05f, 0f);
    [SerializeField, Tooltip("무거운 짐을 안고 걸을 때 손 자리 (오른손 기준)")]
    private Vector3 carryPosition = new Vector3(0.2f, -0.2f, 0.45f);
    [SerializeField, Tooltip("물건 양옆을 쥘 때 손바닥을 안쪽으로 돌리는 각도 (도). 90이면 손바닥이 완전히 옆을 본다")]
    private float sideGripRoll = 68f;
    [SerializeField, Tooltip("쥔 물건이 카메라 앞으로 이보다 가까우면(미터) 손을 화면 밖으로 뺀다 (올려다볼 때 소매가 화면을 가리지 않게)")]
    private float minGripDepth = 0.2f;
    [SerializeField, Tooltip("랜턴을 든 왼손 자리 (왼손 기준, x가 음수)")]
    private Vector3 lanternPosition = new Vector3(-0.24f, -0.12f, 0.5f);
    [SerializeField, Tooltip("사다리 가로대를 잡는 손 자리 (오른손 기준). 위아래로 번갈아 움직인다")]
    private Vector3 climbPosition = new Vector3(0.19f, -0.06f, 0.36f);

    [Header("움직임")]
    [SerializeField, Tooltip("발로 찰 때 균형을 잡으려 벌린 손 자리 (오른손 기준). 화면 아래 양옆에 살짝 보인다")]
    private Vector3 kickBalancePosition = new Vector3(0.36f, -0.4f, 0.32f);
    [SerializeField, Tooltip("주운 것을 배낭에 넣을 때 손이 가는 자리 (오른손 기준, 화면 아래 오른쪽 뒤 = 화면 밖)")]
    private Vector3 stowPosition = new Vector3(0.32f, -0.7f, -0.05f);
    [SerializeField, Tooltip("손이 목표 자리로 따라가는 빠르기. 클수록 빨리 붙는다")]
    private float followSpeed = 12f;
    [SerializeField, Tooltip("사다리에서 1m 오를 때 손을 번갈아 뻗는 횟수")]
    private float climbStepsPerMeter = 2.2f;
    [SerializeField, Tooltip("사다리에서 손을 위아래로 옮기는 높이 (미터)")]
    private float climbReachHeight = 0.13f;
    [SerializeField, Tooltip("걸을 때 손이 흔들리는 크기 (미터). 랜턴·짐을 든 손에만 보인다")]
    private float walkBobHeight = 0.012f;
    [SerializeField, Tooltip("랜턴을 들어 올렸을 때 왼손 자리 (오른쪽 클릭, LanternRaise). 머리 위 앞")]
    private Vector3 lanternRaisedPosition = new Vector3(-0.12f, 0.12f, 0.55f);

    [Header("돌 던지기")]
    [SerializeField, Tooltip("클릭을 막 눌렀을 때 오른손 자리 (돌을 쥐고 어깨 앞으로 든다)")]
    private Vector3 throwReadyPosition = new Vector3(0.27f, -0.22f, 0.36f);
    [SerializeField, Tooltip("힘을 끝까지 모았을 때 오른손 자리 (화면 오른쪽 위 가장자리까지 뒤로 당긴다)")]
    private Vector3 throwBackPosition = new Vector3(0.38f, -0.02f, 0.16f);
    [SerializeField, Tooltip("손을 놓은 뒤 팔을 앞으로 뻗는 자리")]
    private Vector3 throwFollowPosition = new Vector3(0.1f, -0.15f, 0.6f);
    [SerializeField, Tooltip("오른손에 쥔 돌 모양 (힘을 모으는 동안만 보인다, 만들기 도구가 채움)")]
    private GameObject heldStone;

    /// <summary>오른손 (만들기 도구가 쥔 돌을 붙일 때 쓴다).</summary>
    public Transform RightHand => rightHand;

    private StoneThrower thrower;

    // 0 = 내린 랜턴, 1 = 들어 올린 랜턴. LanternRaise가 매 프레임 알려 준다 (빛먹이 쫓기).
    private float lanternRaise01;

    // true면 랜턴은 LanternRaise가 자기 손과 함께 보여 준다 (원정·테스트 맵). 이 스크립트는 왼손에 랜턴을 들지 않는다.
    // 테스트 지적: 밝은 곳에서는 오른쪽 랜턴, 어두운 곳에서는 왼손의 다른 모양 랜턴이 보여서 랜턴이 두 종류였다.
    private bool lanternShownElsewhere;

    /// <summary>
    /// 왼손이 지금 다른 일(두 손 동작, 사다리, 발차기, 쓰러짐·매달림)을 하고 있는지.
    /// LanternRaise가 읽어서, 그동안 손에 든 랜턴을 화면 아래로 내린다 (왼손이 둘로 보이지 않게).
    /// </summary>
    public bool LeftHandBusy { get; private set; }

    /// <summary>랜턴을 LanternRaise가 따로 보여 준다고 알린다. 그러면 이 손은 랜턴을 들지 않는다.</summary>
    public void SetLanternShownElsewhere(bool shownElsewhere)
    {
        lanternShownElsewhere = shownElsewhere;
    }

    /// <summary>랜턴을 얼마나 들어 올렸는지 (0~1). 어두운 지역에서 왼손 랜턴이 이만큼 올라간다.</summary>
    public void SetLanternRaise(float raise01)
    {
        lanternRaise01 = Mathf.Clamp01(raise01);
    }

    private PlayerMovement movement;
    private PlayerHealth health;
    private CharacterActionPose actionPose;
    private Renderer[] leftRenderers;
    private Renderer[] rightRenderers;
    private bool leftVisible = true;
    private bool rightVisible = true;

    private Vector3 leftCurrent;
    private Vector3 rightCurrent;
    private float climbPhase;
    private float walkPhase;

    private void Start()
    {
        if (player == null || leftHand == null || rightHand == null)
        {
            Debug.LogWarning("[FirstPersonHands] 연결 칸이 비어 있습니다. Build Test Map을 다시 눌러 보세요.");
            enabled = false;
            return;
        }
        movement = player.GetComponent<PlayerMovement>();
        health = player.GetComponent<PlayerHealth>();
        // 행동 자세는 보상 시스템 만들기 도구가 나중에 붙이므로 여기서 찾는다 (시작할 때 한 번)
        actionPose = player.GetComponentInChildren<CharacterActionPose>();
        thrower = player.GetComponent<StoneThrower>(); // 없을 수 있다 (몬스터 시스템이 없는 맵)
        if (heldStone != null)
        {
            heldStone.SetActive(false);
        }
        leftRenderers = leftHand.GetComponentsInChildren<Renderer>(true);
        rightRenderers = rightHand.GetComponentsInChildren<Renderer>(true);

        leftCurrent = Mirror(restPosition);
        rightCurrent = restPosition;
        if (heldLantern != null)
        {
            heldLantern.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        Vector3 leftGoal = Mirror(restPosition);
        Vector3 rightGoal = restPosition;
        bool holdingLantern = false;

        bool dead = health != null && health.IsDead;
        bool held = movement != null && movement.IsHeld;
        if (!dead && !held)
        {
            ChooseGoals(deltaTime, ref leftGoal, ref rightGoal, ref holdingLantern);
        }
        // 왼손이 쉬는 자리를 떠나 다른 일을 하면 "바쁨". 랜턴을 든 것은 바쁨이 아니다.
        LeftHandBusy = dead || held || (!holdingLantern && (leftGoal - Mirror(restPosition)).sqrMagnitude > 0.0004f);

        // 1 - e^(-빠르기×시간): 프레임 수와 상관없이 같은 빠르기로 따라간다
        float follow = 1f - Mathf.Exp(-followSpeed * deltaTime);
        leftCurrent = Vector3.Lerp(leftCurrent, leftGoal, follow);
        rightCurrent = Vector3.Lerp(rightCurrent, rightGoal, follow);

        // 손목 비틀기 (매듭 풀기·손잡이 돌리기). 몸 동작과 같은 값을 쓴다.
        float actionW = actionPose != null && !dead && !held ? Mathf.SmoothStep(0f, 1f, actionPose.Weight) : 0f;
        float leftRoll = actionPose != null ? actionPose.LeftHandRoll * actionW : 0f;
        float rightRoll = actionPose != null ? actionPose.RightHandRoll * actionW : 0f;
        if (actionPose != null && actionPose.IsSideGrip)
        {
            // 양옆을 쥘 때: 손바닥이 물건 쪽(안쪽)을 보게 손목을 돌린다. 오른손은 -, 왼손은 + 방향
            rightRoll -= sideGripRoll * actionW;
            leftRoll += sideGripRoll * actionW;
        }
        PlaceHand(leftHand, leftCurrent, Mirror(shoulderPosition), -1f, leftRoll);
        PlaceHand(rightHand, rightCurrent, shoulderPosition, 1f, rightRoll);

        // 쥔 돌: 힘을 모으는 동안만 손에 보인다 (놓으면 날아가는 돌이 이어받는다)
        bool showStone = thrower != null && thrower.IsCharging && !dead && !held;
        if (heldStone != null && heldStone.activeSelf != showStone)
        {
            heldStone.SetActive(showStone);
        }
        if (heldLantern != null && heldLantern.activeSelf != holdingLantern)
        {
            heldLantern.SetActive(holdingLantern);
        }
        // 쉬는 자리 근처면 화면 밖이므로 그리지 않는다
        SetVisible(leftRenderers, ref leftVisible, (leftCurrent - Mirror(restPosition)).sqrMagnitude > 0.0004f);
        SetVisible(rightRenderers, ref rightVisible, (rightCurrent - restPosition).sqrMagnitude > 0.0004f);
    }

    // 지금 상황에 맞는 손 자리를 고른다. 우선순위: 사다리 > 손을 쓰는 행동 > 랜턴.
    private void ChooseGoals(float deltaTime, ref Vector3 leftGoal, ref Vector3 rightGoal, ref bool holdingLantern)
    {
        float speed = movement != null ? movement.HorizontalSpeed : 0f;
        walkPhase += speed * deltaTime * 2.6f;
        Vector3 bob = new Vector3(Mathf.Sin(walkPhase) * walkBobHeight * 0.6f, Mathf.Abs(Mathf.Cos(walkPhase)) * walkBobHeight, 0f);

        if (movement != null && movement.IsClimbing)
        {
            // 오르내린 거리만큼 손을 번갈아 뻗는다. 왼손이 위면 오른손은 아래 (실제 사다리 오르기처럼)
            climbPhase += Mathf.Abs(movement.VerticalSpeed) * deltaTime * climbStepsPerMeter * Mathf.PI;
            float reach = Mathf.Sin(climbPhase) * climbReachHeight;
            rightGoal = climbPosition + new Vector3(0f, reach, 0f);
            leftGoal = Mirror(climbPosition) + new Vector3(0f, -reach, 0f);
            return;
        }

        float actionWeight = actionPose != null ? actionPose.Weight : 0f;
        if (actionWeight > 0.01f)
        {
            float w = Mathf.SmoothStep(0f, 1f, actionWeight);
            ActionPoseKind kind = actionPose.CurrentKind;
            if (actionPose.IsSideGrip)
            {
                // 통째로 드는 물건(유물): 손을 몸 동작이 정한 "물건 양옆 면" 자리에 그대로 둔다.
                // 테스트 지적: 손이 정해진 자리(carryPosition)에 떠 있고 유물은 그 사이 허공에 떠 보였다.
                // 물건이 손 사이에 있으니 ReachToward처럼 비키지 않는다. 손바닥은 안쪽(물건 쪽)으로 돌린다 (PlaceHand의 roll).
                rightGoal = Vector3.Lerp(rightGoal, GripPoint(actionPose.RightHandPoint, restPosition), w);
                leftGoal = Vector3.Lerp(leftGoal, GripPoint(actionPose.LeftHandPoint, Mirror(restPosition)), w);
                return;
            }
            if (kind == ActionPoseKind.TwoHandCarry)
            {
                rightGoal = Vector3.Lerp(rightGoal, carryPosition + bob, w);
                leftGoal = Vector3.Lerp(leftGoal, Mirror(carryPosition) + bob, w);
                return;
            }
            switch (kind)
            {
                case ActionPoseKind.OneHandReach:
                    // 집는 손. 주운 뒤에는 화면 아래 오른쪽 뒤(배낭 쪽)로 가져간다.
                    Vector3 reach = actionPose.IsStowing ? stowPosition : ReachToward(actionPose.RightHandPoint, 1f);
                    rightGoal = Vector3.Lerp(rightGoal, reach, w);
                    break;

                case ActionPoseKind.ThrowStone:
                    // 돌 던지기: 누르는 동안 힘만큼 뒤로 당기고, 놓으면 앞으로 뻗는다. 왼손(랜턴)은 그대로.
                    rightGoal = Vector3.Lerp(rightGoal, ThrowHandGoal(), w);
                    break;

                case ActionPoseKind.TurnDial:
                    rightGoal = Vector3.Lerp(rightGoal, ReachToward(actionPose.RightHandPoint, 1f), w);
                    break;

                case ActionPoseKind.KickBreak:
                    // 발로 찰 때는 두 손을 옆으로 벌려 균형을 잡는다. 찰 때 손이 살짝 올라간다. 찬 발은 화면 아래로 보인다.
                    Vector3 lift = new Vector3(0.04f, 0.06f, 0f) * actionPose.KickAmount;
                    rightGoal = Vector3.Lerp(rightGoal, kickBalancePosition + lift, w);
                    leftGoal = Vector3.Lerp(leftGoal, Mirror(kickBalancePosition + lift), w);
                    return;

                default:
                    // 두 손 동작 (상자 뚜껑, 유물, 매듭, 무거운 판): 몸 동작이 계산한 두 손 자리를 그대로 따라간다.
                    // 매듭의 비틀기·당기기, 무거운 판 밀어 올리기가 손 위치에 이미 들어 있다.
                    rightGoal = Vector3.Lerp(rightGoal, ReachToward(actionPose.RightHandPoint, 1f), w);
                    leftGoal = Vector3.Lerp(leftGoal, ReachToward(actionPose.LeftHandPoint, -1f), w);
                    return; // 두 손을 다 쓰면 랜턴은 잠깐 내려놓는다 (화면 밖)
            }
        }

        if (RegionLookSwitcher.LanternNeeded && !lanternShownElsewhere)
        {
            leftGoal = Vector3.Lerp(lanternPosition, lanternRaisedPosition, lanternRaise01) + bob;
            holdingLantern = true;
        }
    }

    // 돌 던지기 오른손 자리: 모으는 중이면 모은 힘만큼 뒤로, 막 던졌으면 앞으로 뻗은 자리.
    private Vector3 ThrowHandGoal()
    {
        if (thrower == null)
        {
            return throwReadyPosition;
        }
        if (thrower.IsCharging)
        {
            return Vector3.Lerp(throwReadyPosition, throwBackPosition, thrower.Charge01);
        }
        return thrower.IsFollowingThrough ? throwFollowPosition : throwReadyPosition;
    }

    // 물건을 쥔 손 자리 (카메라 기준). 위를 올려다봐서 물건이 카메라 뒤쪽으로 가면
    // 소매가 카메라를 뚫고 보이지 않게 손을 쉬는 자리(화면 밖)로 보낸다.
    private Vector3 GripPoint(Vector3 worldPoint, Vector3 fallback)
    {
        Vector3 local = transform.InverseTransformPoint(worldPoint);
        return local.z > minGripDepth ? local : fallback;
    }

    // 손을 "눈에서 목표를 바라보는 선" 위에 둔다. 그러면 목표가 화면에 보이는 한 손도 화면 안에 있다.
    // (실제 몸은 숙여서 손이 닿지만 1인칭 카메라는 숙이지 않으므로, 어깨 기준으로 계산하면 손이 화면 아래로 빠진다)
    // 목표가 멀면 팔 길이(armReach)까지만 뻗고, 손이 목표를 가리지 않게 살짝 아래·바깥으로 비킨다.
    private Vector3 ReachToward(Vector3 worldPoint, float side)
    {
        Vector3 local = transform.InverseTransformPoint(worldPoint);
        float distance = Mathf.Clamp(local.magnitude - 0.05f, minReach, armReach);
        Vector3 offset = new Vector3(reachOffset.x * side, reachOffset.y, reachOffset.z);
        return local.normalized * distance + offset;
    }

    // 손을 자리에 두고, 어깨 → 손 방향을 보게 돌린다. 그러면 뒤로 뻗은 소매가 자연스럽게 어깨 쪽으로 이어진다.
    // roll: 손목을 비트는 각도 (도). 손등 방향 축(손끝 방향)으로 돌린다.
    private void PlaceHand(Transform hand, Vector3 localPosition, Vector3 shoulder, float side, float roll)
    {
        hand.localPosition = localPosition;
        Vector3 forward = localPosition - shoulder;
        if (forward.sqrMagnitude < 0.0001f)
        {
            return;
        }
        // 손등이 바깥·위를 보게 살짝 비튼다 (side: 왼손 -1, 오른손 +1)
        hand.localRotation = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(0f, 0f, -12f * side + roll);
    }

    private static void SetVisible(Renderer[] renderers, ref bool current, bool visible)
    {
        if (renderers == null || current == visible)
        {
            return;
        }
        current = visible;
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].enabled = visible;
        }
    }

    // 오른손 기준 자리를 왼손 자리로 (좌우만 뒤집기)
    private static Vector3 Mirror(Vector3 rightSide)
    {
        return new Vector3(-rightSide.x, rightSide.y, rightSide.z);
    }
}
