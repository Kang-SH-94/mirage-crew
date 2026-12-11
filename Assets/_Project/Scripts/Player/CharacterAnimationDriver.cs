// =============================================================================
// CharacterAnimationDriver.cs
// 역할: PlayerMovement의 현재 상태(얼마나 빨리 움직이는지, 땅에 있는지)를
//       캐릭터 모델의 Animator(애니메이터)에 넘겨서 대기/걷기/달리기/점프 동작이 나오게 한다.
// 붙이는 곳: 플레이어 오브젝트 (PlayerMovement와 같이). 캐릭터 모델은 플레이어의 자식으로 두고,
//            모델에 붙은 Animator를 animator 칸에 연결한다. (비워 두면 자식에서 찾는다)
//
// 왜 따로 나눴나:
//   PlayerMovement는 "어떻게 움직이는지"만, 이 스크립트는 "그걸 어떻게 보여 주는지"만 맡는다.
//   그래서 캐릭터 모델이나 그래픽 방향을 바꿔도 이동 코드는 건드리지 않아도 된다.
//
// Animator Controller(애니메이터 컨트롤러)에 아래 이름의 Parameter(파라미터)가 있어야 한다.
//   MoveSpeed     (Float) : 0 = 멈춤, 1 = 걷기 속도, 2 = 달리기 속도. 블렌드 트리로 대기/걷기/달리기를 섞는다.
//   IsGrounded    (Bool)  : 땅에 서 있으면 true. false가 되면 점프/낙하 동작으로 넘어간다.
//   VerticalSpeed (Float) : 위아래 속도. 올라가는 중(+)인지 떨어지는 중(-)인지로 점프 동작을 나눌 때 쓴다.
// =============================================================================
using UnityEngine;

[RequireComponent(typeof(PlayerMovement))]
public class CharacterAnimationDriver : MonoBehaviour
{
    [SerializeField, Tooltip("캐릭터 모델에 붙은 Animator. 비워 두면 시작할 때 자식 오브젝트에서 찾는다")]
    private Animator animator;

    [SerializeField, Tooltip("MoveSpeed 값이 목표에 따라붙는 데 걸리는 시간 (초). 작을수록 동작이 즉시 바뀌고, 클수록 부드럽게 섞인다")]
    private float speedDampTime = 0.1f;

    // 파라미터 이름을 매 프레임 문자열로 넘기면 유니티가 그때마다 이름을 찾아야 해서 느리다.
    // 그래서 Awake에서 한 번 숫자(해시)로 바꿔 두고 그 숫자로 값을 넣는다.
    // (static으로 두지 않은 이유: Unity 6.7은 static 값에 Play마다 초기화 표시를 요구해서, 그냥 인스턴스 변수로 둔다. 비용 차이는 없다)
    private int moveSpeedId;
    private int isGroundedId;
    private int verticalSpeedId;

    private PlayerMovement movement;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        moveSpeedId = Animator.StringToHash("MoveSpeed");
        isGroundedId = Animator.StringToHash("IsGrounded");
        verticalSpeedId = Animator.StringToHash("VerticalSpeed");

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }
        if (animator == null)
        {
            Debug.LogWarning("[CharacterAnimationDriver] 자식 오브젝트에서 Animator를 찾지 못했습니다. 캐릭터 모델이 연결됐는지 확인하세요.");
            enabled = false;
            return;
        }

        // 캐릭터 위치는 PlayerMovement(CharacterController)가 정한다.
        // 애니메이션 파일 안의 이동(Root Motion)까지 적용되면 두 쪽이 서로 캐릭터를 끌고 가서 미끄러지므로 끈다.
        animator.applyRootMotion = false;
    }

    // LateUpdate: 모든 Update(이동 계산)가 끝난 뒤에 불린다. 이번 프레임에 정해진 이동 상태를 그대로 보여 주기 위해서다.
    private void LateUpdate()
    {
        animator.SetFloat(moveSpeedId, GetNormalizedMoveSpeed(), speedDampTime, Time.deltaTime);
        animator.SetBool(isGroundedId, movement.IsGrounded);
        animator.SetFloat(verticalSpeedId, movement.VerticalSpeed);
    }

    // 실제 속도(초당 미터)를 0~2 단계 값으로 바꾼다. 0 = 멈춤, 1 = 걷기, 2 = 달리기.
    // 이렇게 해 두면 Inspector에서 걷기/달리기 속도를 바꿔도 Animator 쪽은 고칠 필요가 없다.
    private float GetNormalizedMoveSpeed()
    {
        float speed = movement.HorizontalSpeed;
        float walkSpeed = movement.WalkSpeed;
        float sprintSpeed = movement.SprintSpeed;

        // 0으로 나누는 실수를 막는다.
        if (walkSpeed <= 0.01f)
        {
            return 0f;
        }
        if (speed <= walkSpeed || sprintSpeed <= walkSpeed)
        {
            return speed / walkSpeed; // 0 ~ 1
        }
        // 걷기와 달리기 사이: 1 ~ 2
        return 1f + Mathf.Clamp01((speed - walkSpeed) / (sprintSpeed - walkSpeed));
    }
}
