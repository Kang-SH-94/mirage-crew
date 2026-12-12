// =============================================================================
// StoneProjectilePool.cs
// 역할: 날아가는 돌의 "모양"을 미리 몇 개 만들어 두고 돌려 쓴다 (오브젝트 풀, CLAUDE.md 1번).
//       포물선으로 날아가다 땅·벽에 닿으면 멈추고, 잠시 땅에 놓여 있다가 사라진다.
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

    [SerializeField, Tooltip("땅에 떨어진 뒤 남아 있는 시간 (초)")]
    private float restSeconds = 4f;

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
        }
        enabled = false;
    }

    /// <summary>돌 하나를 날린다. 모두 쓰는 중이면 가장 오래된 돌을 다시 쓴다.</summary>
    public void Launch(Vector3 origin, Vector3 velocity, float gravity, float maxSeconds)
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
        Vector3 from = stones[i].position;
        flights[i].elapsed += deltaTime;
        Vector3 to = MonsterRuleMath.StonePosition(flights[i].origin, flights[i].velocity, flights[i].gravity, flights[i].elapsed);
        Vector3 segment = to - from;
        float length = segment.magnitude;
        if (length > 0.0001f && Physics.Raycast(from, segment / length, out RaycastHit hit, length, groundMask, QueryTriggerInteraction.Ignore))
        {
            Land(i, hit.point + hit.normal * 0.06f);
            return;
        }
        stones[i].position = to;
        stones[i].Rotate(540f * deltaTime, 0f, 0f, Space.Self); // 빙글빙글
        if (flights[i].elapsed >= flights[i].maxSeconds)
        {
            Land(i, to);
        }
    }

    private void Land(int i, Vector3 point)
    {
        stones[i].position = point;
        flights[i].flying = false;
        flights[i].resting = true;
        flights[i].hideTime = Time.time + restSeconds;
    }
}
