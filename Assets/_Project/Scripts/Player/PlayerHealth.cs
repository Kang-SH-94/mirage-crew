// =============================================================================
// PlayerHealth.cs
// 역할: 플레이어 체력. 피해를 받고, 체력이 0이 되거나 맵 밖으로 떨어지면 "쓰러진다".
//       쓰러지고 잠시 뒤(쓰러지는 동작이 끝날 즈음) 몸은 그 자리에 남고 "유령"이 되어 계속 움직인다.
//       체크포인트 부활은 없다 (기획: 죽으면 유령으로 계속 플레이). 다시 살아나는 건 Revive()를 부를 때뿐이다
//       (원정 실패 뒤 새 판, 나중에 넣을 "캠프에서 돈 내고 부활" 등).
// 붙이는 곳: 플레이어 오브젝트 (PlayerMovement와 같이).
//
// 다른 스크립트가 쓰는 입구:
//   - 피해 주기: TakeDamage(피해량), TakeDamage(피해량, 맞은 곳 위치), TakeDamage(피해량, 위치, 맞는 방식)
//     위치를 넘겨주면 맞은 방향에 맞춰 몸이 젖혀지고 카메라가 밀린다. (함정, 낙석 등에서 쓰기 좋다)
//     맞는 방식(HitStyle)을 넘겨주면 가시는 펄쩍, 올가미는 휘청처럼 자세가 달라진다.
//   - 소식 받기: Damaged(맞음), Died(쓰러짐), BecameGhost(몸을 떠나 유령이 됨), Respawned(다시 살아남) 이벤트
//   - 살리기: Revive(위치)
//
// 멀티플레이 준비 (CLAUDE.md 7번):
//   체력 계산(깎기, 쓰러짐 판정)은 나중에 서버가 할 일이다. 그래서 계산은 이 파일에만 두고,
//   화면 효과(움찔, 붉은 가장자리, HUD)는 이벤트로 "결과만" 받아서 보여 준다.
//
// 유령이 할 수 있는 것: 둥실둥실 돌아다니기, 지역 통로 지나가기. 할 수 없는 것: 줍기·상자·함정 발동(IsDead를 보고 막는다).
// 기획서의 빙의(작은 동물), 유령 의뢰는 아직 없다 (LATER.md).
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

    [SerializeField, Tooltip("이 높이(y)보다 아래로 떨어지면 맵 밖으로 떨어진 것으로 처리한다. 모든 지역 바닥(협곡 바닥 -16m 등)보다 훨씬 낮게 둔다. " +
        "절벽에서 떨어진 피해는 땅에 닿을 때 FallDamage가 준다 (예전 -10은 협곡 중간에서 이유 없이 죽게 했다)")]
    private float fallDeathHeight = -60f;

    [Header("쓰러짐과 유령")]
    [SerializeField, Tooltip("쓰러진 뒤 유령이 되어 다시 움직일 수 있기까지의 시간 (초). 쓰러지는 동작(약 1.2초)을 볼 시간. CrewGhostForm의 같은 값과 맞춘다")]
    private float becomeGhostDelay = 1.6f;

    [SerializeField, Tooltip("Revive()에 위치를 안 주었을 때 살아나는 자리. 비워 두면 게임 시작 위치")]
    private Transform respawnPoint;

    // event: 상태가 바뀌면 "구독한" 쪽(HUD, 화면 효과 등)에 알려 준다.
    // VBA의 RaiseEvent / WithEvents와 같은 개념이다. 매 프레임 체력을 확인하지 않아도 되니 가볍다.

    /// <summary>체력이 바뀔 때. 넘겨주는 값: (현재 체력, 최대 체력)</summary>
    public event Action<int, int> HealthChanged;

    /// <summary>피해를 받았을 때 (쓰러지는 마지막 한 방도 포함).</summary>
    public event Action<DamageInfo> Damaged;

    /// <summary>쓰러졌을 때. 나중에 유령 상태로 바꾸는 코드가 여기에 붙는다.</summary>
    public event Action<DeathCause> Died;

    /// <summary>쓰러진 몸을 떠나 유령이 되었을 때 (다시 움직일 수 있다).</summary>
    public event Action BecameGhost;

    /// <summary>다시 살아났을 때 (Revive).</summary>
    public event Action Respawned;

    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;

    /// <summary>쓰러져 있는지 (유령 포함). 쓰러진 동안은 피해를 받지 않고, 줍기·함정 같은 상호작용을 하지 않는다.</summary>
    public bool IsDead => isDead;

    /// <summary>몸을 떠나 유령으로 돌아다니는 중인지. (쓰러지는 동작 중에는 false)</summary>
    public bool IsGhost => isGhost;

    /// <summary>마지막으로 땅에 서 있던 자리. 제자리 부활(InstantRespawn)이 떨어져 죽었을 때 돌아갈 곳으로 쓴다.</summary>
    public Vector3 LastSafePosition => lastSafePosition;

    private PlayerMovement movement;
    private int currentHealth;
    private float invincibleUntilTime;
    private Vector3 startPosition;

    private bool isDead;
    private bool isGhost;
    private float becomeGhostAtTime;
    private DeathCause deathCause;
    // 마지막으로 땅을 딛고 서 있던 자리. 맵 밖으로 떨어지면 유령은 여기서 나타난다.
    private Vector3 lastSafePosition;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        currentHealth = maxHealth;
        startPosition = transform.position;
        lastSafePosition = startPosition;
    }

    private void Update()
    {
        // 아래는 모두 숫자 비교·값 복사라서 매 프레임 해도 비용이 거의 없다.
        if (isDead)
        {
            if (!isGhost && Time.time >= becomeGhostAtTime)
            {
                BecomeGhost();
            }
            else if (isGhost && transform.position.y < fallDeathHeight)
            {
                // 유령이 맵 밖으로 떨어지면 마지막으로 서 있던 곳으로 되돌린다 (두 번 죽지는 않는다).
                movement.TeleportTo(lastSafePosition);
            }
            return;
        }

        if (transform.position.y < fallDeathHeight)
        {
            Die(DeathCause.Fall);
            return;
        }
        if (movement.IsGrounded)
        {
            lastSafePosition = transform.position;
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
    /// (쓰러진 사람은 유령이라 채워지지 않는다). 실제로 채워진 양을 돌려준다.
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
    /// Revive()에 위치를 안 줬을 때 살아날 자리를 바꾼다. 15분 원정 맵에서 새 지역으로 출발할 때 판 진행(RunDirector)이 부른다.
    /// 쓰러져도 저절로 여기서 살아나지는 않는다 (체크포인트 없음). 나중에 "캠프에서 부활"을 넣을 때 쓴다.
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
        deathCause = cause;
        // 떨어져 죽었으면 보여 줄 쓰러지는 동작이 없으니 바로 유령이 된다.
        becomeGhostAtTime = Time.time + (cause == DeathCause.Fall ? 0f : becomeGhostDelay);

        // 쓰러진 동안은 움직이거나 점프할 수 없다. (중력과 넉백은 계속 받아서 몸이 땅에 떨어진다)
        movement.SetControlEnabled(false);

        Died?.Invoke(cause);
    }

    // 쓰러진 몸을 떠나 유령이 된다: 다시 움직일 수 있고, 중력이 약하다. 체력은 0 그대로다.
    private void BecomeGhost()
    {
        isGhost = true;
        if (deathCause == DeathCause.Fall)
        {
            // 맵 밖에서 나타나면 또 떨어지니, 마지막으로 서 있던 곳 조금 위에서 나타난다.
            movement.TeleportTo(lastSafePosition + Vector3.up * 0.5f);
        }
        movement.SetGhostMode(true);
        movement.SetControlEnabled(true);
        BecameGhost?.Invoke();
    }

    /// <summary>
    /// 다시 살린다: position에서 체력을 가득 채워 일어난다. 쓰러지지 않았으면 체력만 채운다.
    /// (원정 실패 뒤 새 판을 시작할 때 RunDirector가 부른다. 나중에 "캠프에서 돈 내고 부활"도 이걸 쓴다)
    /// </summary>
    public void Revive(Vector3 position)
    {
        movement.TeleportTo(position);
        movement.SetGhostMode(false);
        movement.SetControlEnabled(true);
        lastSafePosition = position;

        bool wasDead = isDead;
        isDead = false;
        isGhost = false;
        currentHealth = maxHealth;
        // 일어나자마자 같은 함정에 또 맞지 않도록 무적 시간을 준다.
        invincibleUntilTime = Time.time + invincibleDuration;

        HealthChanged?.Invoke(currentHealth, maxHealth);
        if (wasDead)
        {
            Respawned?.Invoke();
        }
    }

    /// <summary>위치를 주지 않으면 respawnPoint(없으면 게임 시작 위치)에서 살아난다.</summary>
    public void Revive()
    {
        Revive(respawnPoint != null ? respawnPoint.position : startPosition);
    }
}
