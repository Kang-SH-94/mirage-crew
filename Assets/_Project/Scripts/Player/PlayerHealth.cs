// =============================================================================
// PlayerHealth.cs
// 역할: 플레이어 체력. 피해를 받고, 체력이 0이 되거나 맵 밖으로 떨어지면 부활 지점으로 돌아간다.
// 붙이는 곳: 플레이어 오브젝트 (PlayerMovement와 같이).
//
// 지금은 프로토타입이라 죽으면 바로 부활한다.
// 나중에 기획서의 "유령" 상태(죽은 뒤 작은 동물에 빙의)로 바꿀 자리다.
// =============================================================================
using System;
using UnityEngine;

[RequireComponent(typeof(PlayerMovement))]
public class PlayerHealth : MonoBehaviour
{
    [SerializeField, Tooltip("최대 체력")]
    private int maxHealth = 100;

    [SerializeField, Tooltip("피해를 받은 뒤 다시 피해를 받지 않는 시간 (초). 함정 위에서 연속으로 맞는 것을 막는다")]
    private float invincibleDuration = 1f;

    [SerializeField, Tooltip("이 높이(y)보다 아래로 떨어지면 죽은 것으로 처리한다")]
    private float fallDeathHeight = -10f;

    [SerializeField, Tooltip("부활 위치. 비워 두면 게임 시작 위치에서 부활한다")]
    private Transform respawnPoint;

    // event: 체력이 바뀌면 "구독한" 쪽(HUD 등)에 알려 준다.
    // VBA의 RaiseEvent / WithEvents와 같은 개념이다. 매 프레임 체력을 확인하지 않아도 되니 가볍다.
    // 넘겨주는 값: (현재 체력, 최대 체력)
    public event Action<int, int> HealthChanged;

    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;

    private PlayerMovement movement;
    private int currentHealth;
    private float invincibleUntilTime;
    private Vector3 startPosition;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        currentHealth = maxHealth;
        startPosition = transform.position;
    }

    private void Update()
    {
        // 위치 숫자 하나 비교라서 매 프레임 해도 비용이 거의 없다.
        if (transform.position.y < fallDeathHeight)
        {
            Die();
        }
    }

    /// <summary>
    /// 피해를 준다. 무적 시간 중이라 피해가 안 들어갔으면 false를 돌려준다.
    /// (함정은 false일 때 넉백도 하지 않는다)
    /// </summary>
    public bool TakeDamage(int amount)
    {
        if (amount <= 0 || Time.time < invincibleUntilTime)
        {
            return false;
        }

        currentHealth = Mathf.Max(0, currentHealth - amount);
        invincibleUntilTime = Time.time + invincibleDuration;
        HealthChanged?.Invoke(currentHealth, maxHealth); // ?. = 구독한 쪽이 없으면 그냥 넘어간다

        if (currentHealth == 0)
        {
            Die();
        }
        return true;
    }

    private void Die()
    {
        Vector3 respawnPosition = respawnPoint != null ? respawnPoint.position : startPosition;
        movement.TeleportTo(respawnPosition);

        currentHealth = maxHealth;
        HealthChanged?.Invoke(currentHealth, maxHealth);
    }
}
