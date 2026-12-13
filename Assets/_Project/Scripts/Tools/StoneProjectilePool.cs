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
// 성능: 날아가는 돌이 있을 때만 Update가 일한다. 땅 검사는 돌마다 프레임당 Raycast 한 번.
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

    [SerializeField, Tooltip("깨질 때 흩어지는 부스러기 개수 (눈에 띄게 많이)")]
    private int breakShardCount = 14;

    [SerializeField, Tooltip("이 값보다 가파른 면(벽·천장)에 맞은 돌은 놓일 수 없어서 사라진다. 땅 면은 위쪽 방향 성분이 1, 수직 벽은 0")]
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

    private void Fly(int i, float deltaTime)
    {
        Vector3 from = stones[i].position;
        flights[i].elapsed += deltaTime;
        Vector3 to = MonsterRuleMath.StonePosition(flights[i].origin, flights[i].velocity, flights[i].gravity, flights[i].elapsed);
        Vector3 segment = to - from;
        float length = segment.magnitude;
        if (length > 0.0001f && Physics.Raycast(from, segment / length, out RaycastHit hit, length, groundMask, QueryTriggerInteraction.Ignore))
        {
            Land(i, hit.point + hit.normal * 0.038f, true, hit.normal.y); // 돌 반지름(약 4cm)만큼 띄워 땅에 닿게 놓는다
            return;
        }
        stones[i].position = to;
        stones[i].Rotate(540f * deltaTime, 0f, 0f, Space.Self); // 빙글빙글
        if (flights[i].elapsed >= flights[i].maxSeconds)
        {
            Land(i, to, false, 1f);
        }
    }

    private void Land(int i, Vector3 point, bool struck, float surfaceNormalY)
    {
        stones[i].position = point;
        flights[i].flying = false;
        // 부딪힌 순간의 빠르기: v = 처음 속도 + 중력 × 시간 (위쪽 성분만 중력이 바꾼다)
        Vector3 impact = flights[i].velocity;
        impact.y += flights[i].gravity * flights[i].elapsed;
        if (struck && MonsterRuleMath.StoneBreaks(impact.magnitude, flights[i].breakImpactSpeed))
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
        // 놓일 수 없는 돌은 그냥 두지 않고 사라진다 (테스트 지적 2026-12-13: 주울 수 없는 돌이 남아 있었다).
        //   - 공중에서 시간이 다 된 돌: 어디에도 안 닿았으니 땅이 없다
        //   - 벽·천장에 낮은 속도로 맞은 돌: 벽에 붙어 떠 있게 되고 줍기도 어렵다
        if (!MonsterRuleMath.StoneCanRest(struck, surfaceNormalY, minRestNormalY))
        {
            AudioDirector.PlaySfx(SfxNames.StoneHit, point, 0.4f);
            if (TrapImpactEffects.Instance != null)
            {
                TrapImpactEffects.Instance.PlayDust(point, 0.2f, 4);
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
