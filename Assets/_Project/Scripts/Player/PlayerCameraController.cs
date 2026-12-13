// =============================================================================
// PlayerCameraController.cs
// 역할: 1인칭 카메라. 플레이어 눈 높이에 카메라를 두고, 마우스로 고개를 돌린다.
//       좌우(yaw)로 돌린 방향은 PlayerMovement가 읽어 몸도 같은 쪽을 보게 한다.
// 붙이는 곳: Main Camera 오브젝트. target에 플레이어, head에 캐릭터의 Head 피벗을 연결한다.
//
// 왜 카메라를 플레이어의 "자식"으로 붙이지 않나:
//   자식으로 붙이면 걷기 동작(몸 흔들림)이 그대로 화면에 실려 멀미가 난다 (CLAUDE.md 11번: 눈 피로 금지).
//   그래서 평소에는 "몸 기준점 + 눈 높이"라는 흔들리지 않는 위치를 쓰고,
//   쓰러지거나 올가미에 매달렸을 때만 실제 머리(Head 피벗) 위치로 부드럽게 옮겨 간다.
//
// 개발용 3인칭 보기 (F1, 개발 빌드와 에디터에서만): 1인칭에서는 내 모습이 안 보여서, 뒤에서 내 캐릭터를 보는 시점으로 잠깐 바꾼다.
//   켜면 숨겼던 내 윗몸을 다시 보이게 하고 1인칭 손을 숨긴다. 다시 누르면 1인칭으로 돌아온다.
//
// 마우스 커서: 평소에는 잠겨(숨김) 있고, Esc로 옵션 메뉴를 열면 풀린다. 메뉴를 닫으면 다시 잠긴다.
// 실행 순서: 쓰러짐(100)·매달림(110) 동작이 머리를 옮긴 "다음"에 따라가야 해서 120으로 둔다.
//            맞았을 때 화면 밀림(CameraHitKick)은 이보다 뒤(130)에 더해진다.
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(120)]
public class PlayerCameraController : MonoBehaviour
{
    [Header("연결")]
    [SerializeField, Tooltip("카메라가 따라다닐 대상 (플레이어 오브젝트)")]
    private Transform target;

    [SerializeField, Tooltip("캐릭터의 머리 피벗 (Visual/UpperBody/Head). 쓰러짐·매달림 때 카메라가 이 위치를 따라간다")]
    private Transform head;

    [Header("눈 위치")]
    [SerializeField, Tooltip("플레이어 기준점(몸 가운데, 발에서 1.1m)에서 눈까지의 높이 (미터). 0.7이면 발에서 1.8m (가면 눈 높이)")]
    private float eyeHeight = 0.7f;

    [SerializeField, Tooltip("눈을 몸 가운데보다 앞으로 얼마나 내밀지 (미터). 아래를 볼 때 내 가슴 속이 보이지 않게 한다")]
    private float eyeForward = 0.1f;

    // 테스트 지적 (2026-12-13): "아래를 봤을 때 배가 너무 튀어나와서 시야를 가려".
    // 사람처럼 내려다보는 만큼 고개를 앞으로 숙여 배 너머를 보게 한다. 계산은 FirstPersonLookMath (자동 테스트가 지킨다).
    [SerializeField, Tooltip("끝까지 내려다볼 때 눈을 더 앞으로 내미는 거리 (미터). 크면 배 너머 발밑이 잘 보인다. 몸 반지름(0.5)에서 eyeForward를 뺀 값보다 작게")]
    private float lookDownLean = 0.35f; // 2026-12-13 두 번째 지적으로 0.3 → 0.35 (몸 반지름 0.5 안쪽)

    [SerializeField, Tooltip("이 각도보다 더 내려다볼 때부터 눈을 앞으로 내밀기 시작한다 (도). 앞을 볼 때는 눈 위치가 그대로다")]
    private float leanStartPitch = 20f;

    [SerializeField, Tooltip("가까운 물체를 잘라내는 거리 (미터). 작아야 내 손·몸이 잘려 보이지 않는다. 너무 작으면 먼 곳이 깜빡일 수 있다")]
    private float nearClip = 0.05f;

    [SerializeField, Tooltip("쓰러짐·매달림 때 머리 위치로 옮겨 가는 빠르기. 클수록 빨리 따라간다")]
    private float headFollowSpeed = 4f;

    [SerializeField, Tooltip("올가미에 거꾸로 매달릴 때 화면이 뒤집히는 빠르기. 작을수록 천천히 돈다 (멀미 방지)")]
    private float hangRollSpeed = 2.5f;

    [Header("마우스")]
    [SerializeField, Tooltip("기본 마우스 감도. 클수록 시점이 빨리 돈다. 옵션 메뉴의 감도(배율)가 여기에 곱해진다")]
    private float mouseSensitivity = 0.12f;

    [SerializeField, Tooltip("위아래 반전")]
    private bool invertY = false;

    [SerializeField, Tooltip("올려다볼 수 있는 최대 각도 (음수 = 위쪽)")]
    private float minPitch = -80f;

    [SerializeField, Tooltip("내려다볼 수 있는 최대 각도")]
    private float maxPitch = 80f;

    [Header("행동 중 시선 모으기")]
    [SerializeField, Tooltip("행동(매듭 풀기 등) 중 시선을 대상 쪽으로 돌리는 빠르기. 클수록 빨리 돈다 (너무 크면 화면이 휙 돌아 어지럽다)")]
    private float focusTurnSpeed = 6f;

    [Header("개발용 3인칭 보기 (F1)")]
    [SerializeField, Tooltip("3인칭 보기에서 카메라가 캐릭터 뒤로 떨어지는 거리 (미터)")]
    private float debugThirdPersonDistance = 3.5f;

    [SerializeField, Tooltip("3인칭 보기에서 카메라가 바라보는 점의 높이 (몸 가운데 기준, 미터). 풀 높이보다 높게 두어 카메라가 풀 속에 묻히지 않게 한다")]
    private float debugThirdPersonLookHeight = 0.8f;

    [SerializeField, Tooltip("3인칭 보기 카메라의 몸 두께 (미터). 뒤에 바위·나무가 있으면 이만큼 떨어진 앞에 멈춘다")]
    private float debugThirdPersonCameraRadius = 0.25f;

    private InputAction lookAction;

    // 개발용 3인칭 보기에 쓰는 부품 (Awake에서 한 번만 찾는다. 없으면 null)
    private FirstPersonBodyHider bodyHider;
    private FirstPersonHands firstPersonHands;
    private LanternRaise heldLanternTool; // 화면 오른쪽 아래 랜턴 (몬스터 시스템이 붙인다. 없으면 null)
    private bool isDebugThirdPerson;

    // 같은 오브젝트의 화면 흔들림 (없으면 null). Awake에서 한 번만 찾아 둔다.
    private CameraShake cameraShake;

    // 플레이어 상태 (매 프레임 GetComponent를 하지 않도록 Awake에서 찾아 둔다)
    private PlayerMovement playerMovement;
    private PlayerHealth playerHealth;

    // 현재 시점 각도. yaw = 좌우 회전, pitch = 위아래 회전 (양수 = 아래).
    private float yaw;
    private float pitch;

    // 0 = 평소 눈 위치, 1 = 실제 머리 위치. 쓰러짐·매달림 때 0 → 1로 천천히 바뀐다.
    private float headFollowWeight;

    // 행동 중 시선을 모을 곳 (BeginActionFocus ~ EndActionFocus). 그동안 마우스로 시점을 돌리지 않는다.
    private bool hasActionFocus;
    private Vector3 actionFocusPoint;

    // 0 = 똑바로, 1 = 화면이 거꾸로. 올가미에 매달린 정도(HeldUpsideDown)를 천천히 따라간다.
    private float hangRoll01;

    private void Awake()
    {
        if (InputSystem.actions == null)
        {
            Debug.LogError("[PlayerCameraController] 프로젝트 입력 설정(InputSystem.actions)을 찾지 못했습니다.");
            enabled = false;
            return;
        }
        lookAction = InputSystem.actions.FindAction("Player/Look", true);
        TryGetComponent(out cameraShake);

        if (target != null)
        {
            target.TryGetComponent(out playerMovement);
            target.TryGetComponent(out playerHealth);
            bodyHider = target.GetComponentInChildren<FirstPersonBodyHider>(true);
            target.TryGetComponent(out heldLanternTool);
            // 시작 방향은 플레이어가 보는 쪽. 첫 프레임에 화면이 튀지 않게 한다.
            yaw = target.eulerAngles.y;
        }

        firstPersonHands = GetComponentInChildren<FirstPersonHands>(true);

        // 1인칭에서는 내 손·몸이 카메라 바로 앞에 있으므로 가까운 곳까지 그려야 한다.
        if (TryGetComponent(out Camera ownCamera))
        {
            ownCamera.nearClipPlane = nearClip;
        }
    }

    /// <summary>
    /// 보는 방향을 한 번에 바꾼다 (지역 통로로 순간이동한 뒤 새 길 쪽을 보게 할 때). 위아래는 수평으로 되돌린다.
    /// </summary>
    public void SnapView(float newYaw)
    {
        yaw = Mathf.Repeat(newYaw + 180f, 360f) - 180f;
        pitch = 0f;
    }

    /// <summary>
    /// 행동하는 동안 시선을 worldPoint 쪽으로 부드럽게 모으고, 마우스 시점 돌리기를 멈춘다 (매듭 풀기 등).
    /// 1인칭 손 자세는 "대상을 보고 있다"고 가정하고 만들어서, 딴 곳을 보면 손이 허공을 비튼다 (테스트 지적).
    /// </summary>
    public void BeginActionFocus(Vector3 worldPoint)
    {
        hasActionFocus = true;
        actionFocusPoint = worldPoint;
    }

    /// <summary>행동이 끝났다: 다시 마우스로 돌린다 (지금 보는 방향에서 이어서, 화면이 튀지 않는다).</summary>
    public void EndActionFocus()
    {
        hasActionFocus = false;
    }

    private void Start()
    {
        SetCursorLocked(true);
    }

    private void Update()
    {
        // 마우스 커서는 메뉴(Esc)가 열려 있을 때만 풀어 준다. Esc 처리는 OptionsMenu가 한다.
        bool wantCursorLocked = !GameplayInputGate.IsMenuOpen;

        if (wantCursorLocked)
        {
            // 시작할 때 게임 창이 아직 포커스를 못 받았거나, 다른 창을 갔다 와서 잠금이 풀린 경우 다시 잠근다.
            // (잠기지 않으면 마우스가 화면 밖으로 나가 버린다)
            if (Cursor.lockState != CursorLockMode.Locked && Application.isFocused)
            {
                SetCursorLocked(true);
            }
        }
        else if (Cursor.lockState == CursorLockMode.Locked)
        {
            SetCursorLocked(false);
        }

        // 개발용 3인칭 보기 켜고 끄기. 출시 빌드(개발 빌드가 아닌 것)에서는 동작하지 않는다.
        Keyboard keyboard = Keyboard.current;
        if (Debug.isDebugBuild && wantCursorLocked && keyboard != null && keyboard.f1Key.wasPressedThisFrame)
        {
            SetDebugThirdPerson(!isDebugThirdPerson);
        }
    }

    private void SetDebugThirdPerson(bool on)
    {
        isDebugThirdPerson = on;
        if (bodyHider != null)
        {
            bodyHider.SetHidden(!on);
        }
        // 카메라에 붙은 1인칭 전용 모양(손, 손에 든 랜턴)은 3인칭에서는 카메라 앞에 둥둥 떠 보이므로 숨긴다.
        if (firstPersonHands != null)
        {
            firstPersonHands.gameObject.SetActive(!on);
        }
        if (heldLanternTool != null)
        {
            heldLanternTool.SetViewModelHidden(on);
        }
    }

    // 카메라는 LateUpdate에서 움직인다.
    // 이유: 플레이어가 Update에서 먼저 이동을 끝낸 "다음"에 따라가야 화면이 덜덜 떨리지 않는다.
    private void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        // 행동 중에는 시선을 대상 쪽으로 모은다 (마우스는 읽지 않는다).
        if (hasActionFocus)
        {
            Vector3 eye = target.position + Vector3.up * eyeHeight;
            Vector3 toFocus = actionFocusPoint - eye;
            ActionFocusMath.LookAngles(toFocus.x, toFocus.y, toFocus.z, out float focusYaw, out float focusPitch);
            // 1 - e^(-빠르기×시간): 프레임 수와 상관없이 같은 빠르기로 따라간다
            float blend = 1f - Mathf.Exp(-focusTurnSpeed * Time.deltaTime);
            yaw = ActionFocusMath.TurnToward(yaw, focusYaw, blend);
            pitch = Mathf.Clamp(Mathf.Lerp(pitch, focusPitch, blend), minPitch, maxPitch);
        }
        // 커서가 풀려 있을 때(메뉴를 보거나 창 밖을 클릭할 때)는 시점을 돌리지 않는다.
        else if (Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 lookDelta = lookAction.ReadValue<Vector2>();
            // 옵션 메뉴의 마우스 감도(배율)와 Y축 반전을 함께 쓴다. 설정 값 읽기는 이미 불러온 상자를 보는 것이라 가볍다.
            GameSettingsData settings = GameSettingsStore.Current;
            float sensitivity = mouseSensitivity * settings.mouseSensitivity;
            // Inspector의 반전과 옵션의 반전 중 하나만 켜져 있으면 반전 (둘 다 켜면 원래대로)
            bool invert = invertY != settings.invertY;
            yaw += lookDelta.x * sensitivity;
            pitch += (invert ? lookDelta.y : -lookDelta.y) * sensitivity;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            // yaw가 계속 커지면 소수점 정밀도가 떨어지므로 -180~180 안으로 되돌린다.
            yaw = Mathf.Repeat(yaw + 180f, 360f) - 180f;
        }

        Quaternion rotation = GetViewRotation(Time.deltaTime);
        Vector3 position = GetEyePosition(Time.deltaTime);
        if (isDebugThirdPerson)
        {
            // 몸 가운데 조금 위를 보며, 보는 방향 반대쪽(뒤)으로 떨어진 곳에 카메라를 둔다.
            // 뒤에 바위·나무·기둥이 있으면 그 앞에서 멈춘다. 안 그러면 카메라가 물체 속에 들어가
            // 바로 앞의 나무줄기 같은 것이 화면을 커다랗게 가린다 (테스트 지적: "튜브를 매고 있다").
            Vector3 lookPoint = target.position + Vector3.up * debugThirdPersonLookHeight;
            Vector3 back = rotation * Vector3.back;
            float distance = debugThirdPersonDistance;
            // 개발용 보기에서만 도는 검사라 매 프레임 한 번은 괜찮다. 트리거(함정 판정 상자)는 무시한다.
            // 시작점이 내 몸 충돌체 안이라 내 몸은 걸리지 않는다 (구 검사는 시작할 때 겹친 물체를 무시한다).
            if (Physics.SphereCast(lookPoint, debugThirdPersonCameraRadius, back, out RaycastHit hit, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                distance = Mathf.Max(0.3f, hit.distance);
            }
            position = lookPoint + back * distance;
        }

        // 함정이 터졌으면 화면을 살짝 흔든다 (설정에서 끄면 아무것도 안 한다).
        if (cameraShake != null)
        {
            cameraShake.ApplyShake(ref position, ref rotation);
        }

        // 위치와 회전을 한 번에 바꾸는 게 따로 바꾸는 것보다 빠르다.
        transform.SetPositionAndRotation(position, rotation);
    }

    // 카메라가 보는 방향.
    // 평소: 좌우(yaw) → 위아래(pitch).
    // 올가미에 거꾸로 매달리면: 좌우로 돈 다음, 보는 방향(앞)을 축으로 화면을 최대 180도 굴린다(roll).
    //   테스트 지적: 몸은 거꾸로 매달렸는데 화면은 똑바로 보였다. 실제로 거꾸로 매달리면 땅이 화면 위쪽에 보인다.
    //   굴린 뒤에 위아래(pitch)를 적용하므로 마우스를 올리면 "내 머리 쪽"(= 땅)을 보게 되어 자연스럽다.
    //   한 번에 휙 돌지 않고 hangRollSpeed로 천천히 돈다 (CLAUDE.md 11번: 눈 피로 금지).
    private Quaternion GetViewRotation(float deltaTime)
    {
        float targetRoll = 0f;
        if (playerMovement != null && playerMovement.IsHeld && !isDebugThirdPerson)
        {
            targetRoll = playerMovement.HeldUpsideDown;
        }
        hangRoll01 = Mathf.MoveTowards(hangRoll01, targetRoll, hangRollSpeed * deltaTime);
        if (hangRoll01 <= 0f)
        {
            return Quaternion.Euler(pitch, yaw, 0f); // 평소 (예전과 똑같은 계산)
        }
        float roll = 180f * Mathf.SmoothStep(0f, 1f, hangRoll01);
        return Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, roll) * Quaternion.Euler(pitch, 0f, 0f);
    }

    // 카메라(눈)가 있어야 할 위치.
    private Vector3 GetEyePosition(float deltaTime)
    {
        // 평소: 몸 기준점 + 눈 높이 + 바라보는 쪽으로 조금 앞 (내려다볼수록 더 앞). 걷기 동작의 흔들림이 섞이지 않는다.
        Quaternion yawRotation = Quaternion.Euler(0f, yaw, 0f);
        float lean = FirstPersonLookMath.LookDownLean(pitch, leanStartPitch, maxPitch, lookDownLean);
        Vector3 steadyEye = target.position + Vector3.up * eyeHeight + yawRotation * (Vector3.forward * (eyeForward + lean));

        if (head == null)
        {
            return steadyEye;
        }

        // 쓰러지는 중이거나 올가미에 매달렸으면 실제 머리를 따라간다 (땅에 엎어지면 시점도 땅 가까이로).
        // 유령이 되면 몸(머리)은 땅에 남으므로 다시 평소처럼 대원 기준점(= 유령)의 눈 높이로 돌아온다.
        bool isFalling = playerHealth != null && playerHealth.IsDead && !playerHealth.IsGhost;
        bool followHead = isFalling || (playerMovement != null && playerMovement.IsHeld);
        headFollowWeight = Mathf.MoveTowards(headFollowWeight, followHead ? 1f : 0f, headFollowSpeed * deltaTime);
        if (headFollowWeight <= 0f)
        {
            return steadyEye;
        }

        // SmoothStep: 처음과 끝을 느리게 해서 시점이 "툭" 움직이지 않게 한다.
        return Vector3.Lerp(steadyEye, head.position, Mathf.SmoothStep(0f, 1f, headFollowWeight));
    }

    private static void SetCursorLocked(bool isLocked)
    {
        Cursor.lockState = isLocked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !isLocked;
    }
}
