// =============================================================================
// FallDamage.cs
// 역할: 높은 곳에서 떨어져 땅에 닿으면 떨어진 높이만큼 피해를 준다.
//       예전에는 "y가 -10보다 낮아지면 즉사"라서 절벽 중간에서 이유 없이 죽었다 (테스트 지적: 인과관계 없는 즉사 금지).
//       이제는 실제로 땅에 부딪힌 순간에만, 얼마나 높이서 떨어졌는지에 따라 피해가 들어가고 안내 글이 뜬다.
// 붙이는 곳: 플레이어 (PlayerMovement, PlayerHealth와 같은 오브젝트). 맵 빌더(TestMapBuilder.CreatePlayer)가 붙인다.
//
// 계산: 공중에 뜬 동안 가장 높았던 발 높이 - 착지한 발 높이 = 떨어진 높이.
//   safeDropHeight 까지는 괜찮다 (점프 1.2m, 얕은 구덩이·바위 턱). 그 위로 1m마다 damagePerMeter씩.
//   기본값: 4.5m = 0, 7m = 35, 9m = 63, 11.5m 넘으면 쓰러진다 (협곡 바닥 16m는 쓰러진다).
// =============================================================================
using UnityEngine;

[RequireComponent(typeof(PlayerMovement))]
[RequireComponent(typeof(PlayerHealth))]
public class FallDamage : MonoBehaviour
{
    [SerializeField, Tooltip("이 높이(미터)까지는 떨어져도 다치지 않는다. 구덩이 함정(최대 3m)은 함정이 따로 피해를 주므로 이보다 낮게 둔다")]
    private float safeDropHeight = 4.5f;

    [SerializeField, Tooltip("safeDropHeight를 넘은 1m마다 받는 피해")]
    private float damagePerMeter = 14f;

    [SerializeField, Tooltip("한 프레임에 이만큼(미터) 넘게 옮겨지면 순간이동(지역 이동·부활)으로 보고 높이 기록을 지운다")]
    private float teleportDistance = 4f;

    private PlayerMovement movement;
    private PlayerHealth health;
    private PlayerInventory inventory;   // 안내 글 (없어도 된다)
    private bool wasAirborne;
    private float highestFootY;
    private Vector3 lastPosition;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        health = GetComponent<PlayerHealth>();
        inventory = GetComponent<PlayerInventory>();
        lastPosition = transform.position;
    }

    private void Update()
    {
        // 숫자 비교만 하므로 매 프레임 해도 가볍다 (CLAUDE.md 1번)
        Vector3 position = transform.position;
        bool teleported = (position - lastPosition).sqrMagnitude > teleportDistance * teleportDistance;
        lastPosition = position;

        // 사다리·매달림·유령·쓰러짐·순간이동 때는 떨어진 것으로 세지 않는다
        if (teleported || health.IsDead || movement.IsGhost || movement.IsClimbing || movement.IsHeld)
        {
            wasAirborne = false;
            return;
        }

        if (!movement.IsGrounded)
        {
            if (!wasAirborne)
            {
                wasAirborne = true;
                highestFootY = position.y;
            }
            highestFootY = Mathf.Max(highestFootY, position.y);
            return;
        }

        if (wasAirborne)
        {
            wasAirborne = false;
            float drop = highestFootY - position.y;
            if (drop > safeDropHeight)
            {
                int damage = Mathf.RoundToInt((drop - safeDropHeight) * damagePerMeter);
                // 발밑에서 맞은 것으로 둔다: "떨어져서 쿵" 자세(HardLanding)와 화면 효과가 나온다
                if (health.TakeDamage(damage, position + Vector3.down, HitStyle.HardLanding) && inventory != null)
                {
                    inventory.ShowNotice("notice.fall_damage", Mathf.RoundToInt(drop), damage);
                }
            }
        }
    }
}
