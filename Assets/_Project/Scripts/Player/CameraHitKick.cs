// =============================================================================
// CameraHitKick.cs
// 역할: 플레이어가 맞았을 때 카메라를 맞은 방향으로 "살짝" 밀었다가 되돌린다. 덜덜 떨리는 흔들기가 아니라 한 번 밀림.
// 붙이는 곳: Main Camera (PlayerCameraController와 같은 곳). playerHealth에 플레이어를 연결한다.
//
// 어떻게 섞나:
//   PlayerCameraController가 매 프레임 카메라 위치를 새로 정한 "다음"에 이 스크립트가 밀린 만큼 더한다.
//   그래서 [DefaultExecutionOrder(130)]로 나중에 실행되게 했다. (1인칭 카메라는 120)
//
// 멀미·눈 피로 (CLAUDE.md 11번): 이동 거리를 작게, 한 번만, 부드럽게 돌아오게 했다.
// 설정의 "화면 흔들림"(VisualComfortSettings.CameraShakeEnabled)이 꺼져 있으면 밀지 않는다.
// 이 카메라만 따로 끄고 싶으면 KickEnabled를 false로 둔다.
// =============================================================================
using UnityEngine;

[DefaultExecutionOrder(130)]
public class CameraHitKick : MonoBehaviour
{
    [SerializeField, Tooltip("맞은 소식을 받을 플레이어 체력")]
    private PlayerHealth playerHealth;

    [SerializeField, Tooltip("켜면 맞을 때 카메라가 살짝 밀린다. 설정의 '화면 흔들림'이 꺼져 있으면 이 값과 상관없이 밀지 않는다")]
    private bool kickEnabled = true;

    [SerializeField, Tooltip("카메라가 밀리는 거리 (미터). 크면 멀미가 날 수 있으니 0.2 이하 권장")]
    private float kickDistance = 0.12f;

    [SerializeField, Tooltip("밀렸다가 돌아오는 데 걸리는 시간 (초)")]
    private float kickTime = 0.28f;

    /// <summary>설정 메뉴에서 켜고 끈다. 끄는 순간 진행 중이던 밀림도 멈춘다.</summary>
    public bool KickEnabled
    {
        get => kickEnabled;
        set
        {
            kickEnabled = value;
            if (!value)
            {
                isPlaying = false;
            }
        }
    }

    private Vector3 kickDirection;
    private float elapsed;
    private bool isPlaying;

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.Damaged += OnDamaged;
        }
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.Damaged -= OnDamaged;
        }
        isPlaying = false;
    }

    private void OnDamaged(DamageInfo info)
    {
        if (!kickEnabled || !VisualComfortSettings.CameraShakeEnabled)
        {
            return;
        }

        // 몸이 밀리는 방향으로 카메라도 같이 밀린다. 방향을 모르면 카메라 뒤쪽으로 (앞에서 맞은 느낌).
        kickDirection = info.pushDirection.sqrMagnitude > 0f ? info.pushDirection : -transform.forward;
        elapsed = 0f;
        isPlaying = true;
    }

    private void LateUpdate()
    {
        if (!isPlaying)
        {
            return;
        }

        elapsed += Time.deltaTime;
        float t = elapsed / kickTime;
        if (t >= 1f)
        {
            isPlaying = false;
            return;
        }

        // sin(π·t)는 0 → 1 → 0. (1-t)를 곱해 빨리 밀리고 천천히 돌아오는 모양으로 만든다.
        float amount = Mathf.Sin(t * Mathf.PI) * (1f - t) * 2f;
        transform.position += kickDirection * (kickDistance * amount);
    }
}
