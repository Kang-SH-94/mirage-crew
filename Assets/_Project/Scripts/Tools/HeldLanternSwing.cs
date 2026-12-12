// =============================================================================
// HeldLanternSwing.cs
// 역할: 손에 든 랜턴 몸통이 손잡이에 "매달려" 보이게 한다.
//         1) 카메라가 위아래를 봐도 랜턴 몸통은 늘 땅 쪽(아래)으로 늘어진다. 실제 랜턴은 중력으로 매달리기 때문이다.
//            (예전에는 카메라에 딱 붙어 있어서, 아래를 보면 랜턴이 카메라 쪽으로 같이 기울어 어색했다)
//         2) 걷다 멈추거나 고개를 돌리면 몸통이 조금 늦게 따라오며 살짝 흔들리다 멈춘다 (진자처럼).
// 붙이는 곳: 카메라 자식 "HeldLantern" 아래 "LanternBody" (기준점 = 손잡이 꼭대기, 손이 쥐는 곳).
//            몬스터 시스템 만들기 도구(MonsterSystemBuilder)가 만든다.
//
// 성능: 매 프레임 벡터 계산 몇 번뿐. 새 메모리를 만들지 않는다.
// 눈 보호 (CLAUDE.md 11번): 흔들림은 작게, 빨리 가라앉게 한다. 화면 흔들림 설정을 끄면 흔들리지 않고 매달리기만 한다.
// =============================================================================
using UnityEngine;

// 카메라(120)와 쥔 손 자리(LanternRaise, Update)가 다 움직인 다음에 몸통 방향을 정한다.
[DefaultExecutionOrder(140)]
public class HeldLanternSwing : MonoBehaviour
{
    [SerializeField, Tooltip("흔들림 되돌아오는 힘. 클수록 빨리 흔들리고 빨리 제자리로 온다")]
    private float stiffness = 60f;

    [SerializeField, Tooltip("흔들림이 잦아드는 정도. 클수록 덜 출렁이고 빨리 멈춘다")]
    private float damping = 9f;

    [SerializeField, Tooltip("손이 움직인 만큼 몸통이 뒤처지는 정도. 클수록 크게 흔들린다")]
    private float inertia = 0.06f;

    [SerializeField, Tooltip("가장 크게 기울어지는 각도 (도). 너무 크면 눈이 피로하다")]
    private float maxSwingAngle = 14f;

    // 흔들림 상태: 몸통 아래쪽이 수평으로 얼마나 밀렸는지 (월드 기준, 길이 1 = 45도쯤)
    private Vector3 swing;
    private Vector3 swingVelocity;
    private Vector3 lastPivotPosition;
    private Vector3 lastPivotVelocity;
    private bool hasLast;

    private void OnEnable()
    {
        // 다시 보일 때(내려 두었다가 다시 들 때) 지난 위치로 계산하면 크게 튄다. 처음부터 다시 잰다.
        hasLast = false;
        swing = Vector3.zero;
        swingVelocity = Vector3.zero;
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
        {
            return;
        }
        Transform parent = transform.parent;
        Vector3 pivot = transform.position;

        bool swayAllowed = GameSettingsStore.Current.cameraShake;
        if (hasLast && swayAllowed)
        {
            // 손(기준점)의 가속도만큼 몸통이 반대쪽으로 밀린다. 수평 성분만 쓴다 (위아래로는 매달린 줄이 버틴다).
            Vector3 velocity = (pivot - lastPivotPosition) / deltaTime;
            Vector3 acceleration = (velocity - lastPivotVelocity) / deltaTime;
            lastPivotVelocity = velocity;
            acceleration.y = 0f;
            // 순간이동(지역 통로)처럼 말도 안 되게 큰 가속도는 무시한다
            if (acceleration.sqrMagnitude > 10000f)
            {
                acceleration = Vector3.zero;
            }
            // 용수철 + 마찰: 밀린 만큼 제자리로 당기고, 속도만큼 늦춘다
            Vector3 force = -stiffness * swing - damping * swingVelocity - acceleration * inertia;
            swingVelocity += force * deltaTime;
            swing += swingVelocity * deltaTime;
            swing.y = 0f;
            float maxOffset = Mathf.Tan(maxSwingAngle * Mathf.Deg2Rad);
            if (swing.sqrMagnitude > maxOffset * maxOffset)
            {
                swing = swing.normalized * maxOffset;
            }
        }
        else
        {
            lastPivotVelocity = Vector3.zero;
            swing = Vector3.zero;
            swingVelocity = Vector3.zero;
        }
        lastPivotPosition = pivot;
        hasLast = true;

        // 몸통 앞면은 카메라가 보는 좌우 방향을 따른다 (수평으로만). 아래쪽은 땅(+ 흔들림) 쪽.
        Vector3 facing = parent != null ? parent.forward : Vector3.forward;
        facing.y = 0f;
        if (facing.sqrMagnitude < 0.0001f)
        {
            facing = parent != null ? -parent.up : Vector3.forward; // 바로 아래·위를 볼 때
            facing.y = 0f;
        }
        Vector3 hangDown = (Vector3.down + swing).normalized;
        // 매달린 방향의 반대(위)를 위쪽으로, 카메라 좌우 방향을 앞쪽으로 하는 회전
        transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(facing, hangDown), -hangDown);
    }
}
