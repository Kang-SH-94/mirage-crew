// =============================================================================
// PlayerCameraController.cs
// 역할: 3인칭 카메라. 마우스로 플레이어 주위를 돌려 보고, 벽에 가려지면 앞으로 당겨 온다.
// 붙이는 곳: Main Camera 오브젝트. target에 플레이어를 연결한다.
//
// 마우스 커서: 평소에는 잠겨(숨김) 있고, Esc로 옵션 메뉴를 열면 풀린다. 메뉴를 닫으면 다시 잠긴다.
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCameraController : MonoBehaviour
{
    [Header("연결")]
    [SerializeField, Tooltip("카메라가 따라다닐 대상 (플레이어)")]
    private Transform target;

    [Header("위치")]
    [SerializeField, Tooltip("대상과 카메라 사이 거리 (미터)")]
    private float distance = 6f;

    [SerializeField, Tooltip("대상의 발밑에서 얼마나 위를 바라볼지 (미터). 보통 머리 높이")]
    private float pivotHeight = 1.5f;

    [Header("마우스")]
    [SerializeField, Tooltip("기본 마우스 감도. 클수록 카메라가 빨리 돈다. 옵션 메뉴의 감도(배율)가 여기에 곱해진다")]
    private float mouseSensitivity = 0.15f;

    [SerializeField, Tooltip("위아래 반전")]
    private bool invertY = false;

    [SerializeField, Tooltip("아래로 내려다볼 수 있는 최대 각도 (음수 = 아래에서 올려다보기)")]
    private float minPitch = -30f;

    [SerializeField, Tooltip("위에서 내려다볼 수 있는 최대 각도")]
    private float maxPitch = 70f;

    [Header("벽 충돌")]
    [SerializeField, Tooltip("카메라가 부딪힐 레이어. 플레이어 레이어는 빼야 카메라가 플레이어에 걸리지 않는다")]
    private LayerMask collisionMask = 1; // 1 = Default 레이어

    [SerializeField, Tooltip("벽 검사에 쓰는 카메라의 두께 (미터)")]
    private float collisionRadius = 0.25f;

    private InputAction lookAction;

    // 같은 오브젝트의 화면 흔들림 (없으면 null). Awake에서 한 번만 찾아 둔다.
    private CameraShake cameraShake;

    // 현재 카메라 각도. yaw = 좌우 회전, pitch = 위아래 회전.
    private float yaw;
    private float pitch = 15f;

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

        // 시작 각도를 현재 카메라 방향에서 가져와 첫 프레임에 화면이 튀지 않게 한다.
        yaw = transform.eulerAngles.y;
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
    }

    // 카메라는 LateUpdate에서 움직인다.
    // 이유: 플레이어가 Update에서 먼저 이동을 끝낸 "다음"에 따라가야 화면이 덜덜 떨리지 않는다.
    private void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        // 커서가 풀려 있을 때(메뉴를 보거나 창 밖을 클릭할 때)는 카메라를 돌리지 않는다.
        if (Cursor.lockState == CursorLockMode.Locked)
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
        }

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = target.position + Vector3.up * pivotHeight;
        Vector3 backward = rotation * Vector3.back;

        // 플레이어와 카메라 사이에 벽이 있으면 카메라를 벽 앞까지 당긴다.
        // SphereCast는 결과를 out 변수 하나로 받기 때문에 메모리 할당이 없다.
        float actualDistance = distance;
        if (Physics.SphereCast(pivot, collisionRadius, backward, out RaycastHit hit, distance, collisionMask, QueryTriggerInteraction.Ignore))
        {
            actualDistance = hit.distance;
        }

        Vector3 position = pivot + backward * actualDistance;

        // 함정이 터졌으면 화면을 살짝 흔든다 (설정에서 끄면 아무것도 안 한다).
        if (cameraShake != null)
        {
            cameraShake.ApplyShake(ref position, ref rotation);
        }

        // 위치와 회전을 한 번에 바꾸는 게 따로 바꾸는 것보다 빠르다.
        transform.SetPositionAndRotation(position, rotation);
    }

    private static void SetCursorLocked(bool isLocked)
    {
        Cursor.lockState = isLocked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !isLocked;
    }
}
