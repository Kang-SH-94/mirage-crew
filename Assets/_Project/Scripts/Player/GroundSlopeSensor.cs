// =============================================================================
// GroundSlopeSensor.cs
// 역할: 발밑 땅이 얼마나 기울었는지(경사 각도)와 내리막 방향을 매 프레임 알아낸다.
//       PlayerMovement가 이 값을 읽어 "가파른 곳에서는 느려지고 미끄러지게" 한다.
// 붙이는 곳: 플레이어 오브젝트 (PlayerMovement가 [RequireComponent]로 자동으로 붙인다).
//
// 경사 세 단계 (숫자는 Inspector에서 고칠 수 있다):
//   0 ~ 35도   보통 땅. 그냥 걷는다.
//   35 ~ 50도  가파른 비탈. 오르막이 느려지고 조금씩 아래로 밀린다.
//   50도 이상  벽. 서 있을 수 없고 아래로 미끄러져 내려온다. 점프도 안 된다.
//
// 왜 CharacterController의 isGrounded만 쓰지 않나:
//   isGrounded는 "어디든 발이 닿았는지"만 알려 준다. 절벽 벽면의 울퉁불퉁한 곳에 발끝만 닿아도 true라서
//   점프를 반복해 벽을 타고 올라갈 수 있었다. 그래서 닿은 면의 기울기를 직접 잰다.
// 왜 바위 턱·계단 모서리에서 미끄러지지 않나:
//   둥근 공을 아래로 굴려 보면(SphereCast) 모서리에서는 비스듬한 값이 나온다. 그래서 닿은 점 바로 위에서
//   한 번 더 수직으로 쏴(Raycast) 실제 윗면 기울기를 확인하고, 둘 중 완만한 쪽을 믿는다.
// 성능: 매 프레임 SphereCast 1번 + Raycast 1번. 결과를 out 변수로 받아 메모리 할당이 없다.
// =============================================================================
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class GroundSlopeSensor : MonoBehaviour
{
    [Header("경사 기준 (도)")]
    [SerializeField, Tooltip("이 각도까지는 보통 땅처럼 걷는다")]
    private float gentleSlopeAngle = 35f;

    [SerializeField, Tooltip("이 각도부터는 벽: 서 있을 수 없고 미끄러져 내려온다. CharacterController의 Slope Limit도 이 값으로 맞춘다")]
    private float steepSlopeAngle = 50f;

    [Header("검사")]
    [SerializeField, Tooltip("발바닥 아래 얼마까지 땅을 찾을지 (미터). 너무 길면 공중에서도 땅으로 착각한다")]
    private float probeDistance = 0.25f;

    [SerializeField, Tooltip("땅으로 볼 레이어. 플레이어 몸(Ignore Raycast)은 빠져 있어야 한다")]
    private LayerMask groundMask = Physics.DefaultRaycastLayers;

    private CharacterController controller;

    /// <summary>발밑에 땅이 있는지 (probeDistance 안).</summary>
    public bool HasGround { get; private set; }

    /// <summary>발밑 땅의 기울기 (도). 0 = 평지, 90 = 수직 벽. 땅이 없으면 0.</summary>
    public float SlopeAngle { get; private set; }

    /// <summary>땅을 따라 내려가는 방향 (길이 1, 아래쪽 성분 포함). 평지면 0.</summary>
    public Vector3 DownhillDirection { get; private set; }

    /// <summary>0 = 보통 땅(35도 이하), 1 = 벽(50도 이상). 그 사이는 0~1로 이어진다.</summary>
    public float Steepness => Mathf.InverseLerp(gentleSlopeAngle, steepSlopeAngle, SlopeAngle);

    /// <summary>서 있을 수 없는 벽인지 (50도 이상).</summary>
    public bool IsOnWall => HasGround && SlopeAngle >= steepSlopeAngle;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        // 컨트롤러도 같은 각도부터 "오르막으로 걸어 올라가기"를 막게 한다. 숫자를 한 곳에서만 고치면 되게.
        controller.slopeLimit = steepSlopeAngle;
    }

    /// <summary>
    /// 발밑 땅을 다시 잰다. PlayerMovement가 매 프레임 이동 계산 전에 부른다.
    /// </summary>
    public void Probe()
    {
        // 컨트롤러 캡슐의 아래쪽 공 중심에서 조금 작은 공을 아래로 굴린다.
        float radius = controller.radius * 0.9f;
        Vector3 center = transform.TransformPoint(controller.center);
        float toBottomSphere = Mathf.Max(0f, controller.height * 0.5f - controller.radius);
        float distance = toBottomSphere + (controller.radius - radius) + controller.skinWidth + probeDistance;

        if (!Physics.SphereCast(center, radius, Vector3.down, out RaycastHit hit, distance, groundMask, QueryTriggerInteraction.Ignore))
        {
            HasGround = false;
            SlopeAngle = 0f;
            DownhillDirection = Vector3.zero;
            return;
        }

        Vector3 normal = hit.normal;
        // 모서리 확인: 닿은 점 바로 위에서 수직으로 쏴 본 면이 더 완만하면 그쪽을 쓴다 (바위 턱 윗면, 계단 디딤판).
        if (Physics.Raycast(hit.point + Vector3.up * 0.1f, Vector3.down, out RaycastHit faceHit, 0.2f, groundMask, QueryTriggerInteraction.Ignore)
            && faceHit.normal.y > normal.y)
        {
            normal = faceHit.normal;
        }

        HasGround = true;
        SlopeAngle = Vector3.Angle(normal, Vector3.up);
        // 아래 방향(중력)을 비탈면 위로 눕히면 = 공이 굴러갈 방향
        Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, normal);
        DownhillDirection = downhill.sqrMagnitude > 0.0001f ? downhill.normalized : Vector3.zero;
    }
}
