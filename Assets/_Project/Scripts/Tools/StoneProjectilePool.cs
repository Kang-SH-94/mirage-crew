// =============================================================================
// StoneProjectilePool.cs
// 역할: 날아가는 돌의 "모양"을 미리 몇 개 만들어 두고 돌려 쓴다 (오브젝트 풀, CLAUDE.md 1번).
//       포물선으로 날아가다 땅·벽에 닿으면 실제 돌처럼 튕기고(탄성 0.4, 부딪힌 면에 따라 방향이 바뀐다), 몇 번 튕기면 굴러가다 멈춘다.
//       세게 부딪히면 깨져 부스러기로 흩어지고(주울 수 없음), 깨지지 않은 돌은 멈춘 자리에 남아 E로 다시 주울 수 있다
//       (ThrownStonePickup, 테스트 요청). 오래 두면 사라진다.
//       튕김·구르기를 넣은 이유 (사용자 2026-12-13): 숨은 함정을 돌을 던져 찾으려면, 돌이 떨어진 자리에서 멈추지 않고 현실처럼 튀고 굴러야
//       함정 위를 지나가며 맞힐 수 있다. 부딪힐 때마다 Impacted 알림을 보내서 함정 쪽이 "돌이 여기 떨어졌다/굴러갔다"를 들을 수 있다.
//       내가 던진 돌, 그리고 다른 사람이 던졌다는 소식을 받은 돌을 모두 여기서 그린다.
// 붙이는 곳: 씬의 MonsterSystem 오브젝트 아래 "StoneProjectiles" (만들기 도구가 돌 모양을 자식으로 만든다).
//
// 화면용이다: 이 돌이 몬스터에 맞았는지는 서버 역할이 따로 계산한다. 그래서 이 돌은 몬스터를 그냥 지나간다
//             (신기루 몬스터를 지나가는 것과 진짜에 맞는 것이 화면 돌로는 구별되지 않게, 반응은 몬스터가 보여 준다).
// 성능: 날아가는 돌이 있을 때만 Update가 일한다. 땅 검사는 돌마다 프레임당 Raycast 한 번.
// =============================================================================
using System;
using UnityEngine;

public class StoneProjectilePool : MonoBehaviour
{
    [SerializeField, Tooltip("미리 만들어 둔 돌 모양들 (꺼진 채로 대기)")]
    private Transform[] stones;

    [SerializeField, Tooltip("땅에 떨어진 뒤 남아 있는 시간 (초). 이 안에 다시 주울 수 있다")]
    private float restSeconds = 120f;

    [SerializeField, Range(0f, 0.9f), Tooltip("땅에 부딪힌 뒤 튀어 오르는 정도 (0 = 달라붙음, 1 = 속도 그대로 튐). 돌은 낮게 둔다")]
    private float bounceRestitution = 0.4f;

    [SerializeField, Range(0f, 1f), Tooltip("부딪힌 뒤 옆으로 미끄러지는 속도가 남는 비율 (마찰). 낮을수록 부딪힐 때마다 많이 느려진다")]
    private float tangentKeep = 0.75f;

    [SerializeField, Min(0.1f), Tooltip("튀어 오르는 속도가 이 값(초당 미터)보다 작으면 더 튀지 않고 구르기 시작한다")]
    private float rollStartBounceSpeed = 1.2f;

    [SerializeField, Min(1), Tooltip("이만큼 튕기면 구르기로 넘어간다")]
    private int maxBounces = 5;

    [SerializeField, Min(0.1f), Tooltip("구르는 동안 속도가 줄어드는 정도 (초당 미터). 클수록 빨리 멈춘다")]
    private float rollFriction = 3.5f;

    [SerializeField, Min(0.05f), Tooltip("구르는 속도가 이 값보다 느려지면 멈춘다")]
    private float rollStopSpeed = 0.25f;

    [SerializeField, Min(0.5f), Tooltip("구르기가 이 시간(초)을 넘기면 멈춘다 (끝없이 구르지 않게)")]
    private float rollMaxSeconds = 5f;

    [SerializeField, Tooltip("깨질 때 흩어지는 부스러기 색 (던지는 돌 색과 맞춘다)")]
    private Color shardColor = new Color(0.72f, 0.68f, 0.6f);

    [SerializeField, Tooltip("깨질 때 흩어지는 부스러기 개수 (눈에 띄게 많이)")]
    private int breakShardCount = 14;

    [SerializeField, Tooltip("이 값보다 가파른 면(벽·천장)은 땅으로 보지 않는다: 맞으면 튕겨 나올 뿐 그 위를 구르거나 멈추지 않는다. 땅 면은 위쪽 방향 성분이 1, 수직 벽은 0")]
    private float minRestNormalY = 0.4f;

    [SerializeField, Tooltip("다른 PC에서 '이 자리 돌을 주웠다'를 받았을 때, 이 거리 안의 떨어진 돌을 같은 돌로 본다 (미터)")]
    private float pickMatchRadius = 0.8f;

    [SerializeField, Tooltip("땅·벽으로 칠 레이어. 대원(Ignore Raycast)은 빼서 내 몸에 맞지 않게 한다")]
    private LayerMask groundMask = ~(1 << 2);

    // 돌 하나의 상태. struct 배열이라 메모리를 새로 쓰지 않는다.
    private struct Flight
    {
        public bool flying;
        public bool resting;
        public Vector3 origin;
        public Vector3 velocity;
        public float gravity;
        public float elapsed;
        public float maxSeconds;
        public float hideTime;
        public float breakImpactSpeed;
        public int bounces;      // 지금까지 튕긴 횟수
        public bool rolling;     // 땅 위를 구르는 중
        public float rollTime;   // 구른 시간
    }

    /// <summary>
    /// 돌이 땅·벽에 부딪힐 때마다 알린다 (부딪힌 자리, 부딪힌 빠르기). 함정이 "돌이 여기 떨어졌다"를 듣는 자리.
    /// 내 화면에서 그려지는 돌만 알린다 (다른 PC가 던진 돌도 그 PC에서 같은 규칙으로 그려서 알린다).
    /// </summary>
    public event Action<Vector3, float> Impacted;

    private Flight[] flights;
    private int nextIndex;
    private int busyCount;

    private void Awake()
    {
        flights = new Flight[stones.Length];
        for (int i = 0; i < stones.Length; i++)
        {
            stones[i].gameObject.SetActive(false);
            ThrownStonePickup pickup = stones[i].GetComponent<ThrownStonePickup>(); // 시작할 때 한 번만
            if (pickup != null)
            {
                pickup.Setup(this, i);
            }
        }
        enabled = false;
    }

    /// <summary>
    /// 돌 하나를 날린다. 모두 쓰는 중이면 가장 오래된 돌을 다시 쓴다 (땅에 남은 돌 중 가장 오래된 것이 사라진다).
    /// breakImpactSpeed: 이보다 빠르게 부딪히면 깨진다. 생략하면 깨지지 않는다.
    /// </summary>
    public void Launch(Vector3 origin, Vector3 velocity, float gravity, float maxSeconds, float breakImpactSpeed = float.MaxValue)
    {
        if (stones.Length == 0)
        {
            return;
        }
        AudioDirector.PlaySfx(SfxNames.StoneThrow, origin, 0.6f); // 휙: 누가 돌을 던졌는지 들리게
        int index = nextIndex;
        nextIndex = (nextIndex + 1) % stones.Length;
        if (!flights[index].flying && !flights[index].resting)
        {
            busyCount++;
        }
        flights[index] = new Flight
        {
            flying = true,
            origin = origin,
            velocity = velocity,
            gravity = gravity,
            maxSeconds = maxSeconds,
            breakImpactSpeed = breakImpactSpeed,
        };
        stones[index].position = origin;
        stones[index].gameObject.SetActive(true);
        enabled = true;
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        for (int i = 0; i < flights.Length; i++)
        {
            if (flights[i].flying)
            {
                Fly(i, deltaTime);
            }
            else if (flights[i].resting && Time.time >= flights[i].hideTime)
            {
                // 오래 둔 돌이 말없이 사라지면 어색하니 작은 먼지로 흩어진다
                if (TrapImpactEffects.Instance != null)
                {
                    TrapImpactEffects.Instance.PlayDust(stones[i].position, 0.15f, 3);
                }
                flights[i].resting = false;
                stones[i].gameObject.SetActive(false);
                busyCount--;
            }
        }
        if (busyCount <= 0)
        {
            busyCount = 0;
            enabled = false; // 다 쉬면 Update를 끈다
        }
    }

    // 날아가는 중. 예전에는 처음 속도로 한 번에 포물선을 계산했지만, 튕기면 속도가 바뀌므로 매 프레임 속도를 직접 갱신한다
    // (속도 += 중력 × 시간, 위치 += 속도 × 시간). 한 프레임에 지나는 길을 Raycast로 재서 벽을 뚫지 않는다.
    private void Fly(int i, float deltaTime)
    {
        if (flights[i].rolling)
        {
            Roll(i, deltaTime);
            return;
        }
        Vector3 from = stones[i].position;
        flights[i].elapsed += deltaTime;
        Vector3 velocity = flights[i].velocity;
        velocity.y += flights[i].gravity * deltaTime;
        flights[i].velocity = velocity;
        Vector3 segment = velocity * deltaTime;
        float length = segment.magnitude;
        if (length > 0.0001f && Physics.Raycast(from, segment / length, out RaycastHit hit, length, groundMask, QueryTriggerInteraction.Ignore))
        {
            OnHit(i, hit.point + hit.normal * 0.038f, hit.normal); // 돌 반지름(약 4cm)만큼 띄워 닿게 놓는다
            return;
        }
        stones[i].position = from + segment;
        stones[i].Rotate(540f * deltaTime, 0f, 0f, Space.Self); // 빙글빙글
        if (flights[i].elapsed >= flights[i].maxSeconds)
        {
            // 한 번 날아간 시간이 다 되도록 아무 데도 안 닿았다: 땅이 없는 곳(낭떠러지 아래 등)이라 사라진다
            VanishQuietly(i, stones[i].position);
        }
    }

    // 땅·벽에 부딪혔다: 깨지거나, 튕기거나, 구르기 시작하거나, 멈춘다.
    private void OnHit(int i, Vector3 point, Vector3 normal)
    {
        stones[i].position = point;
        Vector3 incoming = flights[i].velocity;
        float speed = incoming.magnitude;
        Impacted?.Invoke(point, speed);

        if (MonsterRuleMath.StoneBreaks(speed, flights[i].breakImpactSpeed))
        {
            // 깨졌다: 부스러기와 먼지, 큰 소리. 주울 돌은 남지 않는다 (사용자 요청: 부서질 때 이펙트와 사운드로 알 수 있게).
            AudioDirector.PlaySfx(SfxNames.StoneHit, point, 1f);
            if (TrapImpactEffects.Instance != null)
            {
                TrapImpactEffects.Instance.PlayDebris(point, shardColor, breakShardCount);
                TrapImpactEffects.Instance.PlayDust(point, 0.4f, 8);
            }
            HideStone(i);
            return;
        }

        // 튕긴 뒤 속도 (MonsterRuleMath.StoneBounceVelocity, 테스트 있음)
        Vector3 outgoing = MonsterRuleMath.StoneBounceVelocity(incoming, normal, bounceRestitution, tangentKeep);
        if (speed > 2f)
        {
            AudioDirector.PlaySfx(SfxNames.StoneHit, point, Mathf.Clamp(speed / 25f, 0.15f, 0.6f)); // 센 충돌일수록 크게
        }
        flights[i].bounces++;
        flights[i].elapsed = 0f; // 다음 날아가기 시간은 새로 센다
        float upwardSpeed = Vector3.Dot(outgoing, normal);
        bool groundLike = normal.y >= minRestNormalY;
        if (groundLike && (upwardSpeed < rollStartBounceSpeed || flights[i].bounces >= maxBounces))
        {
            // 더 튀지 않는다: 땅 위를 굴러가기 시작
            Vector3 along = outgoing - normal * upwardSpeed;
            flights[i].velocity = along;
            flights[i].rolling = true;
            flights[i].rollTime = 0f;
            return;
        }
        flights[i].velocity = outgoing; // 벽에 맞았으면 반대로 튕겨 나오고, 땅이면 다시 솟는다
    }

    // 땅 위를 구르는 중: 마찰로 느려지고, 비탈이면 내려가며, 벽에 닿으면 튕기고, 땅이 끊기면 다시 떨어진다.
    private void Roll(int i, float deltaTime)
    {
        flights[i].rollTime += deltaTime;
        Vector3 velocity = flights[i].velocity;
        float speed = velocity.magnitude;
        if (speed < rollStopSpeed || flights[i].rollTime > rollMaxSeconds)
        {
            Rest(i);
            return;
        }
        velocity *= Mathf.Max(0f, speed - rollFriction * deltaTime) / speed; // 마찰
        Vector3 position = stones[i].position;
        Vector3 direction = velocity.normalized;
        float step = velocity.magnitude * deltaTime;

        // 앞에 벽이 있으면 튕긴다
        if (Physics.Raycast(position, direction, out RaycastHit wall, step + 0.05f, groundMask, QueryTriggerInteraction.Ignore)
            && wall.normal.y < minRestNormalY)
        {
            Impacted?.Invoke(wall.point, speed);
            flights[i].velocity = MonsterRuleMath.StoneBounceVelocity(velocity, wall.normal, bounceRestitution, tangentKeep);
            return;
        }

        Vector3 next = position + direction * step;
        if (Physics.Raycast(next + Vector3.up * 0.5f, Vector3.down, out RaycastHit ground, 1.5f, groundMask, QueryTriggerInteraction.Ignore))
        {
            if (ground.normal.y < minRestNormalY)
            {
                Rest(i); // 너무 가파른 곳에는 놓이지 않는다 (그 자리에 멈춘다)
                return;
            }
            stones[i].position = ground.point + ground.normal * 0.038f;
            // 비탈이면 내려가는 쪽으로 가속한다 (중력의 비탈 방향 성분)
            velocity += Vector3.ProjectOnPlane(Vector3.down, ground.normal) * (-flights[i].gravity) * deltaTime;
            flights[i].velocity = velocity;
            // 구르는 모양: 가는 방향에 수직인 축으로 돌아간다 (돌 반지름 약 4cm)
            Vector3 axis = Vector3.Cross(Vector3.up, direction);
            if (axis.sqrMagnitude > 0.0001f)
            {
                stones[i].Rotate(axis.normalized, step / 0.04f * Mathf.Rad2Deg, Space.World);
            }
        }
        else
        {
            // 땅이 끊겼다 (낭떠러지 가장자리): 다시 날아 떨어진다
            flights[i].rolling = false;
            flights[i].velocity = velocity;
            flights[i].elapsed = 0f;
            stones[i].position = next;
        }
    }

    // 멈춰서 주울 수 있는 돌로 남는다
    private void Rest(int i)
    {
        flights[i].rolling = false;
        flights[i].flying = false;
        flights[i].resting = true;
        flights[i].hideTime = Time.time + restSeconds;
    }

    // 놓일 곳이 없는 돌: 작은 먼지와 함께 조용히 사라진다
    private void VanishQuietly(int i, Vector3 point)
    {
        AudioDirector.PlaySfx(SfxNames.StoneHit, point, 0.4f);
        if (TrapImpactEffects.Instance != null)
        {
            TrapImpactEffects.Instance.PlayDust(point, 0.2f, 4);
        }
        HideStone(i);
    }

    /// <summary>index번 돌이 땅에 놓여 있어 주울 수 있는지 (ThrownStonePickup이 읽는다).</summary>
    public bool IsResting(int index)
    {
        return index >= 0 && index < flights.Length && flights[index].resting;
    }

    /// <summary>index번 돌을 숨긴다 (주웠거나 깨졌다).</summary>
    public void HideStone(int index)
    {
        if (index < 0 || index >= flights.Length || (!flights[index].flying && !flights[index].resting))
        {
            return;
        }
        flights[index].flying = false;
        flights[index].resting = false;
        stones[index].gameObject.SetActive(false);
        busyCount--;
    }

    /// <summary>다른 PC가 주운 돌: 그 자리에서 가장 가까운 떨어진 돌을 숨긴다. 같은 던지기를 각 PC가 따로 그려서 번호가 달라 자리로 맞춘다.</summary>
    public void HideRestingNear(Vector3 position)
    {
        int best = -1;
        float bestSqr = pickMatchRadius * pickMatchRadius;
        for (int i = 0; i < flights.Length; i++)
        {
            if (!flights[i].resting)
            {
                continue;
            }
            float sqr = (stones[i].position - position).sqrMagnitude;
            if (sqr <= bestSqr)
            {
                bestSqr = sqr;
                best = i;
            }
        }
        HideStone(best);
    }
}
