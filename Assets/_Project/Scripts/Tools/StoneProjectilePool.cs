// =============================================================================
// StoneProjectilePool.cs
// 역할: 날아가는 돌의 "모양"을 미리 몇 개 만들어 두고 돌려 쓴다 (오브젝트 풀, CLAUDE.md 1번).
//       포물선으로 날아가다 땅·벽에 닿으면 멈춘다. 세게 부딪히면 깨져 부스러기로 흩어지고(주울 수 없음),
//       깨지지 않은 돌은 떨어진 자리에 남아 E로 다시 주울 수 있다 (ThrownStonePickup, 테스트 요청). 오래 두면 사라진다.
//       내가 던진 돌, 그리고 다른 사람이 던졌다는 소식을 받은 돌을 모두 여기서 그린다.
// 붙이는 곳: 씬의 MonsterSystem 오브젝트 아래 "StoneProjectiles" (만들기 도구가 돌 모양을 자식으로 만든다).
//
// 화면용이다: 이 돌이 몬스터에 맞았는지는 서버 역할이 따로 계산한다. 그래서 이 돌은 몬스터를 그냥 지나간다
//             (신기루 몬스터를 지나가는 것과 진짜에 맞는 것이 화면 돌로는 구별되지 않게, 반응은 몬스터가 보여 준다).
//       튕김과 구르기 (테스트 지적 2026-12-13: 돌이 튕기지 않아 함정 위에 맞히기 어렵다): 땅에 떨어진 돌은 몇 번 튕기고,
//       마지막에는 조금 구르다 멈춘다. 계산은 StoneBounceMath(물리 엔진 대신 직접 계산: 가볍고 모든 PC에서 같다).
//       화면용 움직임일 뿐이라 몬스터를 맞히는 판정(서버 역할)은 첫 포물선만 쓰고, 튕김은 영향을 주지 않는다.
//       돌이 땅에 닿을 때마다 StoneTapped를 알려서, 함정이 "내 덮개 위에 떨어졌다"를 알아챌 수 있다 (함정 찾기).
// 성능: 날아가거나 구르는 돌이 있을 때만 Update가 일한다. 땅 검사는 돌마다 프레임당 Raycast 한두 번.
// =============================================================================
using UnityEngine;

public class StoneProjectilePool : MonoBehaviour
{
    [SerializeField, Tooltip("미리 만들어 둔 돌 모양들 (꺼진 채로 대기)")]
    private Transform[] stones;

    [SerializeField, Tooltip("땅에 떨어진 뒤 남아 있는 시간 (초). 이 안에 다시 주울 수 있다")]
    private float restSeconds = 120f;

    [SerializeField, Tooltip("깨질 때 흩어지는 부스러기 색 (던지는 돌 색과 맞춘다)")]
    private Color shardColor = new Color(0.72f, 0.68f, 0.6f);

    [SerializeField, Tooltip("다른 PC에서 '이 자리 돌을 주웠다'를 받았을 때, 이 거리 안의 떨어진 돌을 같은 돌로 본다 (미터)")]
    private float pickMatchRadius = 0.8f;

    [SerializeField, Tooltip("땅·벽으로 칠 레이어. 대원(Ignore Raycast)은 빼서 내 몸에 맞지 않게 한다")]
    private LayerMask groundMask = ~(1 << 2);

    [Header("튕김과 구르기")]
    [SerializeField, Range(0f, 0.9f), Tooltip("튕길 때 면에 수직인 속도가 살아남는 비율. 0.4면 떨어진 속도의 40%로 되튄다 (돌은 공보다 훨씬 덜 튄다)")]
    private float restitution = 0.4f;

    [SerializeField, Range(0f, 0.9f), Tooltip("튕길 때 앞으로 가는 속도가 깎이는 비율. 높을수록 덜 미끄러진다")]
    private float bounceFriction = 0.2f;

    [SerializeField, Tooltip("면에 수직으로 이 속도(m/s)보다 느리게 부딪히면 더는 튕기지 않고 구른다")]
    private float minBounceSpeed = 2.2f;

    [SerializeField, Tooltip("한 번 던져 최대 몇 번까지 튕기나 (끝없이 작게 튀는 것을 막는다)")]
    private int maxBounces = 4;

    [SerializeField, Tooltip("구를 때 느려지는 정도 (초당 m/s). 높을수록 빨리 선다")]
    private float rollDeceleration = 5f;

    [SerializeField, Tooltip("구르는 속도가 이보다 느리면 멈춘 것으로 본다 (m/s)")]
    private float rollStopSpeed = 0.3f;

    [SerializeField, Tooltip("아무리 길어도 이 시간(초) 안에는 멈춘다")]
    private float maxRollSeconds = 3f;

    [SerializeField, Tooltip("이 속도(m/s)로 면에 부딪히면 소리가 가장 크다")]
    private float loudImpactSpeed = 12f;

    /// <summary>
    /// 돌이 땅에 부딪혔다 (위치, 소리 크기 0~1). 함정이 자기 덮개 위인지 알아챌 때 듣는다 (Trap).
    /// 멀티플레이에서는 다른 사람이 던진 돌도 각 PC에서 같은 모양으로 그려지므로 같은 반응이 난다.
    /// </summary>
    public static event System.Action<Vector3, float> StoneTapped;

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
        public int bounces;          // 지금까지 튕긴 횟수
        public bool rolling;         // 땅 위를 구르는 중
        public Vector3 rollVelocity; // 구르는 속도 (수평)
        public float rollElapsed;
    }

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
            // 튕김 횟수·구르기는 처음 값(0, false)으로 시작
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

    private void Fly(int i, float deltaTime)
    {
        if (flights[i].rolling)
        {
            Roll(i, deltaTime);
            return;
        }
        Vector3 from = stones[i].position;
        flights[i].elapsed += deltaTime;
        Vector3 to = MonsterRuleMath.StonePosition(flights[i].origin, flights[i].velocity, flights[i].gravity, flights[i].elapsed);
        Vector3 segment = to - from;
        float length = segment.magnitude;
        if (length > 0.0001f && Physics.Raycast(from, segment / length, out RaycastHit hit, length, groundMask, QueryTriggerInteraction.Ignore))
        {
            OnHit(i, hit);
            return;
        }
        stones[i].position = to;
        stones[i].Rotate(540f * deltaTime, 0f, 0f, Space.Self); // 빙글빙글
        if (flights[i].elapsed >= flights[i].maxSeconds)
        {
            Land(i, to, false);
        }
    }

    // 땅·벽에 닿았다: 깨지거나, 튕기거나, 구르기 시작하거나, (벽에 느리게 닿으면) 흘러내린다
    private void OnHit(int i, RaycastHit hit)
    {
        Vector3 point = hit.point + hit.normal * 0.038f; // 돌 반지름(약 4cm)만큼 띄워 땅에 닿게 놓는다
        // 부딪힌 순간의 빠르기: v = 처음 속도 + 중력 × 시간 (위쪽 성분만 중력이 바꾼다)
        Vector3 impact = flights[i].velocity;
        impact.y += flights[i].gravity * flights[i].elapsed;
        if (MonsterRuleMath.StoneBreaks(impact.magnitude, flights[i].breakImpactSpeed))
        {
            Land(i, point, true); // 깨진다 (Land 안에서 처리)
            return;
        }

        float normalSpeed = Mathf.Max(0f, -Vector3.Dot(impact, hit.normal));
        float loudness = StoneBounceMath.ImpactLoudness(normalSpeed, loudImpactSpeed);
        // 톡: 세게 부딪힐수록 크게, 살살 닿으면 아주 작게. 땅 위 부딪힘만 함정에 알린다 (벽은 해당 없음).
        AudioDirector.PlaySfx(SfxNames.StoneTap, point, 0.12f + 0.5f * loudness);
        if (hit.normal.y > 0.5f)
        {
            StoneTapped?.Invoke(point, loudness);
        }

        Vector3 bounced = StoneBounceMath.Reflect(impact, hit.normal, restitution, bounceFriction);
        stones[i].position = point;
        bool keepBouncing = StoneBounceMath.ShouldKeepBouncing(impact, hit.normal, minBounceSpeed, flights[i].bounces, maxBounces);
        if (keepBouncing)
        {
            // 새 포물선으로 이어서 난다: 여기서 새로 출발하고, 남은 비행 시간은 그만큼 줄인다
            flights[i].bounces++;
            flights[i].origin = point;
            flights[i].velocity = bounced;
            flights[i].maxSeconds = Mathf.Max(0.8f, flights[i].maxSeconds - flights[i].elapsed);
            flights[i].elapsed = 0f;
            return;
        }
        if (hit.normal.y > 0.6f)
        {
            // 평평한 땅: 마지막 튕김 뒤 앞으로 구른다
            flights[i].rolling = true;
            flights[i].rollVelocity = new Vector3(bounced.x, 0f, bounced.z);
            flights[i].rollElapsed = 0f;
            return;
        }
        // 벽이나 가파른 비탈에 느리게 닿았다: 튕김 없이 면을 타고 떨어진다 (횟수 제한이 넘으면 그 자리에 멈춘다)
        if (flights[i].bounces >= maxBounces)
        {
            Land(i, point, false);
            return;
        }
        flights[i].bounces++;
        flights[i].origin = point;
        flights[i].velocity = StoneBounceMath.Reflect(impact, hit.normal, 0f, 0.5f);
        flights[i].maxSeconds = Mathf.Max(0.8f, flights[i].maxSeconds - flights[i].elapsed);
        flights[i].elapsed = 0f;
    }

    // 땅 위를 구르는 중: 마찰로 느려지다 멈춘다. 발밑 땅을 따라가고(비탈·울퉁불퉁), 벽에 닿으면 선다. 가장자리를 넘으면 다시 떨어진다.
    private void Roll(int i, float deltaTime)
    {
        flights[i].rollElapsed += deltaTime;
        flights[i].rollVelocity = StoneBounceMath.Roll(flights[i].rollVelocity, rollDeceleration, deltaTime);
        Vector3 position = stones[i].position;
        if (StoneBounceMath.HasStopped(flights[i].rollVelocity, rollStopSpeed) || flights[i].rollElapsed >= maxRollSeconds)
        {
            flights[i].rolling = false;
            Land(i, position, false);
            return;
        }

        Vector3 step = flights[i].rollVelocity * deltaTime;
        float stepLength = step.magnitude;
        Vector3 waist = position + Vector3.up * 0.1f;
        if (stepLength > 0.0001f && Physics.Raycast(waist, step / stepLength, stepLength + 0.04f, groundMask, QueryTriggerInteraction.Ignore))
        {
            flights[i].rolling = false; // 벽·바위에 부딪혀 선다
            Land(i, position, false);
            return;
        }
        Vector3 next = position + step;
        if (Physics.Raycast(next + Vector3.up * 0.35f, Vector3.down, out RaycastHit ground, 0.9f, groundMask, QueryTriggerInteraction.Ignore))
        {
            stones[i].position = ground.point + ground.normal * 0.038f;
            // 구르는 방향의 직각 축으로 돈다 (속도 ÷ 반지름 = 초당 라디안)
            Vector3 axis = Vector3.Cross(Vector3.up, flights[i].rollVelocity).normalized;
            float degrees = flights[i].rollVelocity.magnitude / 0.038f * Mathf.Rad2Deg * deltaTime;
            stones[i].Rotate(axis, degrees, Space.World);
            return;
        }
        // 땅이 없다: 벼랑 가장자리를 넘었다. 지금 속도로 다시 떨어진다.
        flights[i].rolling = false;
        flights[i].origin = position;
        flights[i].velocity = flights[i].rollVelocity;
        flights[i].elapsed = 0f;
        flights[i].maxSeconds = 1.5f;
    }

    private void Land(int i, Vector3 point, bool struck)
    {
        stones[i].position = point;
        flights[i].flying = false;
        // 부딪힌 순간의 빠르기: v = 처음 속도 + 중력 × 시간 (위쪽 성분만 중력이 바꾼다)
        Vector3 impact = flights[i].velocity;
        impact.y += flights[i].gravity * flights[i].elapsed;
        if (struck && MonsterRuleMath.StoneBreaks(impact.magnitude, flights[i].breakImpactSpeed))
        {
            // 깨졌다: 작은 부스러기와 먼지, 딱 소리. 주울 돌은 남지 않는다.
            AudioDirector.PlaySfx(SfxNames.StoneHit, point, 0.7f);
            if (TrapImpactEffects.Instance != null)
            {
                TrapImpactEffects.Instance.PlayDebris(point, shardColor, 6);
                TrapImpactEffects.Instance.PlayDust(point, 0.25f, 4);
            }
            HideStone(i);
            return;
        }
        // 깨지지 않았다: 바닥에 굴러 멈춘 것처럼 눕혀 두고, 주울 수 있게 남겨 둔다
        stones[i].rotation = Quaternion.Euler(0f, stones[i].eulerAngles.y, 0f);
        flights[i].resting = true;
        flights[i].hideTime = Time.time + restSeconds;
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
