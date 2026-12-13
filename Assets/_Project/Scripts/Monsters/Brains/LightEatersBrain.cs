// =============================================================================
// LightEatersBrain.cs
// 역할: 빛먹이 떼의 두뇌. 어둠 속 작은 생물 무리가 랜턴 불빛 쪽으로 몰려와 불을 꺼뜨린다.
//       닿으면 랜턴 유리에 달라붙어 불을 덮어 끈다 (맨손이면 대신 몸을 조금 문다).
//       누군가 랜턴을 들어 올리면(우클릭) 그 불빛을 피해 물러난다. 한 명이 비춰 주는 동안 다른 사람이 지나가는 협력.
// 붙이는 곳: 어디에도 붙이지 않는다. MonsterDirector가 만든다.
//
// 흐름: 떠돌기(Wander) → 몰려가기(Act) → 닿으면 랜턴 끔 + 흩어짐(Flee) / 들어 올린 랜턴을 만나면 물러남(Flee)
// 떼 전체를 점 하나(가운데)로 계산한다. 작은 생물 하나하나의 날갯짓은 화면 쪽(LightEatersPose)이 그린다.
// 그래서 서버 계산과 네트워크는 몬스터 한 마리와 같다 (생물 수가 늘어도 통신량이 늘지 않는다).
// =============================================================================
using UnityEngine;

public class LightEatersBrain : MonsterBrain
{
    // 떼는 땅에서 이만큼 떠서 난다 (가슴 높이). 공중에 떠 있어도 되는 생물이다.
    private const float FlyHeight = 1.3f;

    private Vector3 wanderPoint;
    private Vector3 fleeFrom;
    private float fleeSeconds;

    public LightEatersBrain(int id, Vector3 home, float homeYaw, IMonsterWorld world, bool isPhantom, ulong viewerId)
        : base(id, MonsterKind.LightEaters, home, homeYaw, world, isPhantom, viewerId)
    {
        wanderPoint = home;
        SetState(MonsterState.Wander);
    }

    public override float BodyRadius => 1.1f;   // 떼 전체를 감싸는 크기
    public override float BodyCenterHeight => FlyHeight;

    private LightEaterRules Rules => world.Rules.lightEaters;

    protected override void Think(float deltaTime)
    {
        // 어느 상태든 들어 올린 랜턴이 가까우면 먼저 물러난다 (가장 중요한 규칙이라 맨 앞에 둔다)
        if (State != MonsterState.Flee && TryFindRaisedLantern(out Vector3 lanternPosition))
        {
            BeginFlee(lanternPosition, 1.5f);
        }

        switch (State)
        {
            case MonsterState.Wander:
                Drift(deltaTime);
                LookForLight();
                break;
            case MonsterState.Act:
                SwarmToLight(deltaTime);
                break;
            case MonsterState.Flee:
                Vector3 away = FlatDirection(fleeFrom, position);
                Vector3 target = position + away * 3f;
                if (!IsInsideLeash(target, Rules.leashRadius))
                {
                    target = home; // 너무 멀리 가면 집 쪽으로 물러난다
                }
                MoveToward(target, Rules.fleeSpeed, deltaTime);
                if (StateTime >= fleeSeconds)
                {
                    SetState(MonsterState.Wander);
                }
                break;
        }
    }

    private void Drift(float deltaTime)
    {
        if (FlatSqrDistance(position, wanderPoint) < 0.25f || StateTime > 5f)
        {
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            wanderPoint = home + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Random.Range(0f, Rules.wanderRadius);
            SetState(MonsterState.Wander);
        }
        MoveToward(wanderPoint, Rules.swarmSpeed * 0.35f, deltaTime);
    }

    private void LookForLight()
    {
        // 랜턴은 모두 늘 들고 있으므로 "가까운 사람 = 가까운 불빛"이다.
        if (FindNearestTarget(position, Rules.senseRadius) != null)
        {
            SetState(MonsterState.Act);
        }
    }

    private void SwarmToLight(float deltaTime)
    {
        MonsterCrewMember target = FindNearestTarget(position, Rules.senseRadius * 1.2f);
        if (target == null || !IsInsideLeash(target.Position, Rules.leashRadius))
        {
            SetState(MonsterState.Wander);
            return;
        }
        MoveToward(target.FeetPosition, Rules.swarmSpeed, deltaTime);
        if (FlatSqrDistance(position, target.FeetPosition) <= Rules.contactRadius * Rules.contactRadius)
        {
            if (DispelIfPhantom())
            {
                return; // 신기루 떼: 닿는 순간 흩어져 사라진다. 랜턴은 그대로.
            }
            // 랜턴을 들었으면 유리에 달라붙어 불을 덮는다 (피해 없음, 나방이 덮는 모습은 LanternSmotherView).
            // 맨손이면 노릴 불빛이 없어 몸을 문다 (랜턴은 그대로). 두 결과를 나눠 "물어서 꺼졌다"로 읽히지 않게 한다.
            if (MonsterRuleMath.LightEatersSmotherLantern(target.IsLanternHeld))
            {
                world.SnuffLantern(target, Rules.snuffSeconds);
            }
            else
            {
                world.HurtPlayer(target, kind, Rules.damage, BodyCenter, HitStyle.Sting, Vector3.zero);
            }
            BeginFlee(target.Position, Rules.scatterSeconds); // 배불러서 흩어진다
        }
    }

    // 노릴 수 있는 사람 중 랜턴을 들어 올린 사람이 물러나는 거리 안에 있는지.
    private bool TryFindRaisedLantern(out Vector3 lanternPosition)
    {
        lanternPosition = Vector3.zero;
        MonsterCrewRoster crew = world.Crew;
        float repelSqr = Rules.repelRadius * Rules.repelRadius;
        for (int i = 0; i < crew.Count; i++)
        {
            MonsterCrewMember member = crew[i];
            if (CanTarget(member) && member.IsLanternRaised && FlatSqrDistance(position, member.Position) <= repelSqr)
            {
                lanternPosition = member.Position;
                return true;
            }
        }
        return false;
    }

    private void BeginFlee(Vector3 from, float seconds)
    {
        fleeFrom = from;
        fleeSeconds = seconds;
        SetState(MonsterState.Flee);
    }

    public override void OnStoneHit(ulong throwerId)
    {
        BeginFlee(position + Random.insideUnitSphere, Rules.scatterSeconds * 0.6f); // 돌에 맞으면 잠깐 흩어진다
    }
}
