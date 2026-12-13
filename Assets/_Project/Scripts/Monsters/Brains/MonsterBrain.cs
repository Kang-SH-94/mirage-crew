// =============================================================================
// MonsterBrain.cs
// 역할: 몬스터 한 마리의 "두뇌" 공통 틀. 위치, 방향, 상태(대기·경계·행동·쉬기…)를 들고,
//       매 프레임 Tick으로 다음에 할 일을 정한다. 여우·산양·빛먹이·석상·흉내 상자가 이걸 물려받는다.
// 붙이는 곳: 어디에도 붙이지 않는다. 보통 C# 클래스다. MonsterDirector(서버 역할)가 만들고 돌린다.
//            그래서 참가자 PC에는 두뇌가 없다. 참가자는 받은 위치·상태만 보여 준다 (CLAUDE.md 7번).
//
// 진짜와 가짜(환각):
//   isPhantom = true인 두뇌는 환각에 걸린 한 사람(viewerId)의 화면에만 있는 가짜다.
//   가짜는 그 사람만 노리고 그 사람의 시선만 따진다. 해를 끼칠 순간이 오면 대신 "사라진다"(Dispel).
//   어느 쪽인지는 서버 역할만 알고, 화면 쪽에는 이 표시가 가지 않는다.
//
// 상태 기계(state machine): "지금 상태"와 "그 상태에 들어온 지 몇 초"만 보고 다음 상태를 고르는 단순한 방식.
// 몬스터마다 switch 문 하나로 읽을 수 있게 만들었다.
// =============================================================================
using UnityEngine;

public abstract class MonsterBrain
{
    public readonly int id;
    public readonly MonsterKind kind;
    public readonly bool isPhantom;
    public readonly ulong viewerId; // 가짜일 때만 뜻이 있다: 이 가짜를 보는 사람

    // 집: 처음 서 있던 자리와 방향. 몬스터는 집에서 정해진 거리까지만 다닌다 (맵 밖으로 새지 않게).
    public readonly Vector3 home;
    public readonly float homeYaw;

    public Vector3 position;
    public float yaw;
    public MonsterState State { get; private set; }

    /// <summary>지금 상태에 들어온 뒤 지난 시간 (초).</summary>
    public float StateTime { get; private set; }

    /// <summary>가짜가 사라졌으면 false. 서버 역할이 목록에서 정리한다.</summary>
    public bool IsAlive { get; private set; } = true;

    protected readonly IMonsterWorld world;

    protected MonsterBrain(int id, MonsterKind kind, Vector3 home, float homeYaw, IMonsterWorld world, bool isPhantom, ulong viewerId)
    {
        this.id = id;
        this.kind = kind;
        this.home = home;
        this.homeYaw = homeYaw;
        this.world = world;
        this.isPhantom = isPhantom;
        this.viewerId = viewerId;
        position = home;
        yaw = homeYaw;
        State = MonsterState.Idle;
    }

    /// <summary>돌이 맞는지 볼 때 쓰는 몸의 반지름 (공 모양으로 친다).</summary>
    public abstract float BodyRadius { get; }

    /// <summary>몸 가운데 높이 (발에서). 돌 맞히기 검사에 쓴다.</summary>
    public abstract float BodyCenterHeight { get; }

    public Vector3 BodyCenter => position + new Vector3(0f, BodyCenterHeight, 0f);

    /// <summary>매 프레임 서버 역할이 부른다.</summary>
    public void Tick(float deltaTime)
    {
        StateTime += deltaTime;
        Think(deltaTime);
    }

    /// <summary>몬스터마다 다른 "생각". 상태를 보고 움직이거나 다음 상태로 넘어간다.</summary>
    protected abstract void Think(float deltaTime);

    /// <summary>진짜 몬스터가 돌에 맞았다 (가짜는 돌이 그냥 지나가서 불리지 않는다).</summary>
    public virtual void OnStoneHit(ulong throwerId)
    {
    }

    /// <summary>돌이 땅에 떨어졌다 (소리). 산양 유인에 쓴다.</summary>
    public virtual void OnStoneLanded(Vector3 landing)
    {
    }

    /// <summary>누가 흉내 상자를 열려고 했다. 흉내 상자만 뜻이 있다.</summary>
    public virtual void OnOpenRequested(MonsterCrewMember opener)
    {
    }

    /// <summary>누가 흉내 상자 앞에서 E를 누르기 시작하거나(true) 뗐다(false).</summary>
    public virtual void OnRescueHold(ulong helperId, bool holding)
    {
    }

    /// <summary>이 사람이 나갔다. 붙잡고 있던 사람이면 놓는다.</summary>
    public virtual void OnPlayerLeft(ulong clientId)
    {
    }

    // ---------------------------------------------------------------- 물려받는 쪽이 쓰는 도우미

    protected void SetState(MonsterState next)
    {
        State = next;
        StateTime = 0f;
    }

    /// <summary>가짜가 해를 끼칠 순간: 대신 사라진다. 진짜면 false를 돌려주고 아무 일도 안 한다.</summary>
    protected bool DispelIfPhantom()
    {
        if (!isPhantom)
        {
            return false;
        }
        IsAlive = false;
        SetState(MonsterState.Gone);
        return true;
    }

    /// <summary>이 몬스터가 이 사람을 노릴 수 있는지. 가짜는 자기를 보는 사람만 노린다.</summary>
    protected bool CanTarget(MonsterCrewMember member)
    {
        return member.IsValid && !member.IsDowned && (!isPhantom || member.clientId == viewerId);
    }

    /// <summary>from에서 radius 안의 노릴 수 있는 가장 가까운 사람. 없으면 null.</summary>
    protected MonsterCrewMember FindNearestTarget(Vector3 from, float radius)
    {
        MonsterCrewMember best = null;
        float bestSqr = radius * radius;
        MonsterCrewRoster crew = world.Crew;
        for (int i = 0; i < crew.Count; i++)
        {
            MonsterCrewMember member = crew[i];
            if (!CanTarget(member))
            {
                continue;
            }
            float sqr = FlatSqrDistance(from, member.Position);
            if (sqr <= bestSqr)
            {
                bestSqr = sqr;
                best = member;
            }
        }
        return best;
    }

    /// <summary>
    /// target 쪽으로 speed로 걷는다 (높이는 땅을 따라간다). 땅이 없는 곳(낭떠러지)으로는 가지 않고 false.
    /// </summary>
    protected bool MoveToward(Vector3 target, float speed, float deltaTime)
    {
        Vector3 offset = target - position;
        offset.y = 0f;
        float distance = offset.magnitude;
        if (distance < 0.01f)
        {
            return true;
        }
        Vector3 direction = offset / distance;
        FaceDirection(direction);
        return StepInDirection(direction, Mathf.Min(distance, speed * deltaTime));
    }

    /// <summary>direction으로 step 미터 간다. 땅이 없거나 높이 차이가 크면 가지 않고 false.</summary>
    protected bool StepInDirection(Vector3 direction, float step)
    {
        Vector3 next = position + direction * step;
        // 벽·기둥·큰 바위 옆구리에 막히면 가지 않는다. 땅 찾기(아래로 쏘는 광선)만으로는 얇은 벽을 못 막는다:
        // 벽 속에서 아래로 쏜 광선은 벽을 무시하고 벽 밑 땅을 맞혀서, 몬스터가 유적 벽을 뚫고 지나갔다
        // (테스트 지적: "수호 석상이 벽을 뚫고 공격해"). 턱(0.5m)보다 높은 무릎 높이에서 앞으로 쏜다.
        // 사람·몬스터 몸은 Ignore Raycast 레이어라 여기에 걸리지 않는다 (사람에게 다가가는 것은 막지 않는다).
        if (world.IsBlocked(position + new Vector3(0f, WallProbeHeight, 0f), direction, step + WallProbeReach, WallProbeRadius))
        {
            return false;
        }
        // 플레이어와 같은 규칙: 0.5m 넘는 턱, 50도 넘는 비탈(벽)은 못 오르고, 1m 넘는 낭떠러지로는 내려가지 않는다.
        // (예전에는 한 걸음마다 1.2m까지 허용해서, 작은 걸음을 여러 번 하면 벽을 타고 올라갔다)
        if (!world.TryGetWalkableGround(next, out float groundY) || position.y - groundY > 1f)
        {
            return false;
        }
        // 오르막은 걸음 길이에 맞는 높이만 오른다 (50도 비탈까지). 한 걸음마다 0.5m씩 허용하면
        // 한 프레임 13cm 걸음으로 50cm씩 올라가 협곡 벽을 탔다 (테스트 지적: "벽도 타고").
        // 그보다 높으면 진짜 턱(위가 평평한 바위 턱)일 때만 오른다: 턱 위 조금 앞 땅이 거의 평평해야 한다. 벽이면 위가 계속 솟아 있어 막힌다.
        float rise = groundY - position.y;
        if (!MonsterRuleMath.IsGentleRise(rise, step, MaxSlopeTan) && !IsFlatLedgeTop(next, direction, groundY))
        {
            return false;
        }
        next.y = groundY;
        position = next;
        return true;
    }

    /// <summary>
    /// 이 사람에게 손(뿔·이빨)이 닿는지: 거리 안이고 둘 사이에 벽이 없어야 한다 (MonsterRuleMath.CanStrike).
    /// 거리가 먼저 맞을 때만 시선 광선을 쏘아서 물리 검사를 아낀다.
    /// 시선은 사람 눈에서 몬스터 몸 쪽으로 쏜다 (사람 몸 안에서 시작한 광선은 자기 몸을 무시한다).
    /// </summary>
    protected bool CanReach(MonsterCrewMember member, Vector3 reachFrom, float radius)
    {
        float sqr = FlatSqrDistance(reachFrom, member.FeetPosition);
        if (sqr > radius * radius)
        {
            return false;
        }
        return MonsterRuleMath.CanStrike(Mathf.Sqrt(sqr), radius, world.HasLineOfSight(member.EyePosition, BodyCenter));
    }

    private const float WallProbeHeight = 0.7f;  // 벽 검사 높이: 오를 수 있는 턱(0.5m)보다 위
    private const float WallProbeReach = 0.3f;   // 걸음 앞으로 더 볼 거리 (몸이 벽에 파묻히지 않게)
    private const float WallProbeRadius = 0.2f;  // 벽 검사 구 반지름 (좁은 틈의 작은 돌에는 걸리지 않게 작게)

    /// <summary>50도 비탈의 기울기 (높이 / 수평 거리). 플레이어 CharacterController의 slopeLimit와 같다.</summary>
    protected const float MaxSlopeTan = 1.19f;

    private const float LedgeTopProbe = 0.4f; // 턱 위 평평함을 볼 거리 (여우 몸 반 길이쯤)

    // 턱을 오른 자리(ledgeFoot, 높이 ledgeY)에서 조금 더 앞의 땅이 평평한지: 위가 평평하면 오를 수 있는 바위 턱, 아니면 벽.
    private bool IsFlatLedgeTop(Vector3 ledgeFoot, Vector3 direction, float ledgeY)
    {
        Vector3 beyond = ledgeFoot + direction * LedgeTopProbe;
        beyond.y = ledgeY;
        return world.TryGetWalkableGround(beyond, out float topY)
               && MonsterRuleMath.IsGentleRise(topY - ledgeY, LedgeTopProbe, MaxSlopeTan);
    }

    /// <summary>
    /// from에서 direction으로 distance까지 몇 m를 걸어갈 수 있는지 미리 본다 (실제로 움직이지는 않는다).
    /// segment 간격으로 땅을 찍어 보고, 땅이 없거나(낭떠러지) 0.5m 넘게 높으면(벽 — 땅 찾기가 못 찾는다) 거기서 멈춘다.
    /// 광선 검사를 하므로 매 프레임이 아니라 가끔(도망 방향 고를 때)만 부른다.
    /// </summary>
    protected float ProbeWalkableDistance(Vector3 from, Vector3 direction, float distance, float segment, out Vector3 end)
    {
        Vector3 point = from;
        float walked = 0f;
        while (walked + segment <= distance + 0.001f)
        {
            Vector3 next = point + direction * segment;
            if (!world.TryGetWalkableGround(next, out float groundY)
                || point.y - groundY > 1f)
            {
                break;
            }
            next.y = groundY;
            point = next;
            walked += segment;
        }
        end = point;
        return walked;
    }

    protected void FaceDirection(Vector3 direction)
    {
        if (direction.x * direction.x + direction.z * direction.z > 0.0001f)
        {
            yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        }
    }

    protected bool IsInsideLeash(Vector3 point, float leashRadius)
    {
        return FlatSqrDistance(point, home) <= leashRadius * leashRadius;
    }

    /// <summary>높이를 빼고 잰 거리의 제곱. 제곱근(느림)을 안 써도 비교는 된다.</summary>
    protected static float FlatSqrDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    protected static Vector3 FlatDirection(Vector3 from, Vector3 to)
    {
        Vector3 offset = to - from;
        offset.y = 0f;
        return offset.sqrMagnitude > 0.0001f ? offset.normalized : Vector3.forward;
    }
}
