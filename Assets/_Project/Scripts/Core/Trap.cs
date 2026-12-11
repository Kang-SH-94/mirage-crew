// =============================================================================
// Trap.cs
// 역할: 함정. 플레이어가 밟으면 피해를 주고 밖으로 튕겨 낸다.
// 붙이는 곳: 함정 오브젝트. Collider가 있어야 하고 Is Trigger를 켜야 한다.
//
// Trigger란: 부딪혀서 막히지 않고 "겹쳤다"는 신호만 주는 Collider.
// 환각으로 보이는 "가짜 함정"은 이 스크립트가 아니라 PhantomObject.cs를 쓴다 (밟아도 피해가 없다).
// 환각에 걸리면 진짜 함정이 눈에서 사라질 수 있지만, 이 스크립트는 그대로 살아 있어서 밟으면 아프다.
// =============================================================================
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class Trap : MonoBehaviour
{
    [SerializeField, Tooltip("밟았을 때 주는 피해량")]
    private int damage = 25;

    [SerializeField, Tooltip("옆으로 밀어내는 힘 (초당 미터)")]
    private float knockbackForce = 7f;

    [SerializeField, Tooltip("위로 튀어 오르게 하는 힘 (초당 미터)")]
    private float knockbackUpwardForce = 5f;

    // Reset은 Inspector에서 컴포넌트를 처음 붙이거나 Reset 메뉴를 누를 때 에디터에서만 불린다.
    // Is Trigger를 깜빡하는 실수를 막으려고 자동으로 켜 준다.
    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    // 무언가가 함정에 "처음 들어온 순간" 한 번만 불린다. (매 프레임이 아니므로 TryGetComponent를 써도 괜찮다)
    private void OnTriggerEnter(Collider other)
    {
        // TryGetComponent: 컴포넌트가 있으면 true와 함께 꺼내 준다. GetComponent보다 빠르고, 없을 때 가비지도 안 생긴다.
        if (!other.TryGetComponent(out PlayerHealth health))
        {
            return;
        }

        // 무적 시간이라 피해가 안 들어갔으면 넉백도 하지 않는다.
        if (!health.TakeDamage(damage))
        {
            return;
        }

        if (other.TryGetComponent(out PlayerMovement movement))
        {
            movement.ApplyKnockback(GetKnockbackImpulse(other.transform));
        }
    }

    // 함정 가운데에서 플레이어 쪽으로 밀어낸다.
    private Vector3 GetKnockbackImpulse(Transform player)
    {
        Vector3 direction = player.position - transform.position;
        direction.y = 0f;

        // 정확히 가운데에 떨어졌으면 방향을 알 수 없으니 플레이어 뒤쪽으로 민다.
        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = -player.forward;
        }
        direction.Normalize();

        return direction * knockbackForce + Vector3.up * knockbackUpwardForce;
    }
}
