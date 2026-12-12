// =============================================================================
// PlayerHealth.cs
// 역할: 플레이어 체력. 피해를 받고, 체력이 0이 되거나 맵 밖으로 떨어지면 "쓰러진다".
//       쓰러진 뒤 잠시 기다렸다가 부활 지점에서 다시 일어난다.
// 붙이는 곳: 플레이어 오브젝트 (PlayerMovement와 같이).
//
// 다른 스크립트가 쓰는 입구:
//   - 피해 주기: TakeDamage(피해량), TakeDamage(피해량, 맞은 곳 위치), TakeDamage(피해량, 위치, 맞는 방식)
//     위치를 넘겨주면 맞은 방향에 맞춰 몸이 젖혀지고 카메라가 밀린다. (함정, 낙석 등에서 쓰기 좋다)
//     맞는 방식(HitStyle)을 넘겨주면 가시는 펄쩍, 올가미는 휘청처럼 자세가 달라진다.
//   - 소식 받기: Damaged(맞음), Died(쓰러짐), Respawned(다시 일어남) 이벤트
//
// 멀티플레이 준비 (CLAUDE.md 7번):
//   체력 계산(깎기, 쓰러짐 판정)은 나중에 서버가 할 일이다. 그래서 계산은 이 파일에만 두고,
//   화면 효과(움찔, 붉은 가장자리, HUD)는 이벤트로 "결과만" 받아서 보여 준다.
//
// 지금은 프로토타입이라 쓰러지면 몇 초 뒤 바로 부활한다.
// 기획서의 "유령" 상태(죽은 뒤 작은 동물에 빙의)는 Died 이벤트를 받아서 붙이면 된다.
// =============================================================================
using System;
using UnityEngine;

/// <summary>왜 쓰러졌는지. 화면 효과가 다르게 반응할 때 쓴다 (낙사는 몸이 화면 밖이라 쓰러지는 동작을 안 한다).</summary>
public enum DeathCause
{
    Damage, // 체력이 0이 됨
    Fall    // 맵 밖으로 떨어짐
}

/// <summary>
/// 피해 한 번의 정보. 이벤트로 화면 효과 쪽에 넘겨준다.
/// struct(값 타입)라서 이벤트로 넘겨도 메모리 할당(가비지)이 생기지 않는다.
/// </summary>
public struct DamageInfo
{
    /// <summary>실제로 깎인 체력.</summary>
    public int amount;

    /// <summary>
    /// 밀려나는 방향 (월드 기준, 수평, 길이 1). 맞은 곳 → 플레이어 쪽.
    /// 맞은 위치를 모르면 Vector3.zero 이다. (그때 화면 효과는 "앞에서 맞음"으로 처리한다)
    /// </summary>
    public Vector3 pushDirection;

    /// <summary>맞은 뒤 남은 체력.</summary>
    public int remainingHealth;

    /// <summary>맞는 방식 (가시에 찔림, 올가미에 당겨짐 등). 캐릭터 움찔 자세가 이걸 보고 달라진다.</summary>
    public HitStyle style;
}

[RequireComponent(typeof(PlayerMovement))]
public class PlayerHealth : MonoBehaviour, ICrewHealthEvents
{
    [SerializeField, Tooltip("최대 체력")]
    private int maxHealth = 100;

    [SerializeField, Tooltip("피해를 받은 뒤 다시 피해를 받지 않는 시간 (초). 함정 위에서 연속으로 맞는 것을 막는다")]
    private float invincibleDuration = 1f;

    [SerializeField, Tooltip("이 높이(y)보다 아래로 떨어지면 쓰러진 것으로 처리한다")]
    private float fallDeathHeight = -10f;

    [Header("쓰러짐과 부활")]
    [SerializeField, Tooltip("체력이 0이 되어 쓰러진 뒤 다시 일어나기까지 기다리는 시간 (초). 쓰러지는 동작을 볼 시간")]
    private float respawnDelay = 3f;

    [SerializeField, Tooltip("맵 밖으로 떨어졌을 때 다시 일어나기까지 기다리는 시간 (초). 몸이 안 보이므로 짧게")]
    private float fallRespawnDelay = 1f;

    [SerializeField, Tooltip("부활 위치. 비워 두면 게임 시작 위치에서 부활한다")]
    private Transform respawnPoint;

    // event: 상태가 바뀌면 "구독한" 쪽(HUD, 화면 효과 등)에 알려 준다.
    // VBA의 RaiseEvent / WithEvents와 같은 개념이다. 매 프레임 체력을 확인하지 않아도 되니 가볍다.

    /// <summary>체력이 바뀔 때. 넘겨주는 값: (현재 체력, 최대 체력)</summary>
    public event Action<int, int> HealthChanged;

    /// <summary>피해를 받았을 때 (쓰러지는 마지막 한 방도 포함).</summary>
    public event Action<DamageInfo> Damaged;

    /// <summary>쓰러졌을 때. 나중에 유령 상태로 바꾸는 코드가 여기에 붙는다.</summary>
    public event Action<DeathCause> Died;

    /// <summary>부활 지점에서 다시 일어났을 때.</summary>
    public event Action Respawned;

    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;

    /// <summary>쓰러져 있는지. 쓰러진 동안은 피해를 받지 않고 조작도 막힌다.</summary>
    public bool IsDead => isDead;

    private PlayerMovement movement;
    private int currentHealth;
    private float invincibleUntilTime;
    private Vector3 startPosition;

    private bool isDead;
    private float respawnAtTime;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        currentHealth = maxHealth;
        startPosition = transform.position;
    }

    private void Update()
    {
        // 아래 둘 다 숫자 비교라서 매 프레임 해도 비용이 거의 없다.
        if (isDead)
        {
            if (Time.time >= respawnAtTime)
            {
                Respawn();
            }
            return;
        }

        if (transform.position.y < fallDeathHeight)
        {
            Die(DeathCause.Fall);
        }
    }

    /// <summary>
    /// 피해를 준다 (맞은 위치를 모를 때). 무적 시간 중이거나 이미 쓰러져서 피해가 안 들어갔으면 false.
    /// (함정은 false일 때 넉백도 하지 않는다)
    /// </summary>
    public bool TakeDamage(int amount)
    {
        return ApplyDamage(amount, Vector3.zero, HitStyle.Push);
    }

    /// <summary>
    /// 피해를 준다. sourcePosition = 맞은 곳(함정 가운데, 돌이 날아온 곳 등)의 월드 위치.
    /// 이 위치를 보고 몸이 젖혀지는 방향과 카메라가 밀리는 방향을 정한다.
    /// </summary>
    public bool TakeDamage(int amount, Vector3 sourcePosition)
    {
        return TakeDamage(amount, sourcePosition, HitStyle.Push);
    }

    /// <summary>
    /// 피해를 준다. style = 맞는 방식 (함정이면 HitStyleUtility.FromTrapKind(종류)).
    /// </summary>
    public bool TakeDamage(int amount, Vector3 sourcePosition, HitStyle style)
    {
        Vector3 push = transform.position - sourcePosition;
        push.y = 0f;
        // 정확히 가운데에서 맞았으면 방향을 알 수 없으니 zero로 둔다 (화면 효과가 "앞에서 맞음"으로 처리).
        push = push.sqrMagnitude > 0.0001f ? push.normalized : Vector3.zero;
        return ApplyDamage(amount, push, style);
    }

    private bool ApplyDamage(int amount, Vector3 pushDirection, HitStyle style)
    {
        if (isDead || amount <= 0 || Time.time < invincibleUntilTime)
        {
            return false;
        }

        int before = currentHealth;
        currentHealth = Mathf.Max(0, currentHealth - amount);
        invincibleUntilTime = Time.time + invincibleDuration;

        DamageInfo info = new DamageInfo
        {
            amount = before - currentHealth,
            pushDirection = pushDirection,
            remainingHealth = currentHealth,
            style = style,
        };

        HealthChanged?.Invoke(currentHealth, maxHealth); // ?. = 구독한 쪽이 없으면 그냥 넘어간다
        Damaged?.Invoke(info);

        if (currentHealth == 0)
        {
            Die(DeathCause.Damage);
        }
        return true;
    }

    /// <summary>
    /// 체력을 채운다 (야영지 모닥불 쉬기 등). 최대 체력을 넘지 않고, 쓰러져 있으면 채워지지 않는다
    /// (쓰러진 사람은 부활 시간이 되면 일어난다). 실제로 채워진 양을 돌려준다.
    /// </summary>
    public int Heal(int amount)
    {
        if (isDead || amount <= 0 || currentHealth >= maxHealth)
        {
            return 0;
        }
        int before = currentHealth;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        HealthChanged?.Invoke(currentHealth, maxHealth);
        return currentHealth - before;
    }

    /// <summary>
    /// 부활 위치를 바꾼다. 15분 원정 맵에서 새 지역으로 출발할 때 판 진행(RunDirector)이 부른다
    /// (지나간 지역은 꺼지므로 그쪽에서 일어나면 안 된다).
    /// </summary>
    public void SetRespawnPoint(Transform point)
    {
        respawnPoint = point;
    }

    private void Die(DeathCause cause)
    {
        if (isDead)
        {
            return;
        }
        isDead = true;
        respawnAtTime = Time.time + (cause == DeathCause.Fall ? fallRespawnDelay : respawnDelay);

        // 쓰러진 동안은 움직이거나 점프할 수 없다. (중력과 넉백은 계속 받아서 몸이 땅에 떨어진다)
        movement.SetControlEnabled(false);

        Died?.Invoke(cause);
    }

    private void Respawn()
    {
        Vector3 respawnPosition = respawnPoint != null ? respawnPoint.position : startPosition;
        movement.TeleportTo(respawnPosition);
        movement.SetControlEnabled(true);

        isDead = false;
        currentHealth = maxHealth;
        // 일어나자마자 같은 함정에 또 맞지 않도록 무적 시간을 준다.
        invincibleUntilTime = Time.time + invincibleDuration;

        HealthChanged?.Invoke(currentHealth, maxHealth);
        Respawned?.Invoke();
    }
}
