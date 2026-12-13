// =============================================================================
// LightEatersBrain.cs
// 역할: 빛먹이 무리의 두뇌. 어둠 속 작은 생물 무리가 켜진 랜턴 불빛을 보면 달려들어 불을 덮어 끈다.
//       닿으면 랜턴 유리에 달라붙어 불을 덮고(피해 없음), 불빛 없이 닿으면(맨손) 몸을 조금 문다.
//       빛을 먹은 무리는 배가 불러 한참 쉬고, 그동안 먹은 빛으로 몸이 은은하게 빛난다.
//       켜진 화로 불을 보면 무엇보다 먼저 날아들어 타 버린다 (영원히 사라짐, 다시 나타나지 않는다).
// 붙이는 곳: 어디에도 붙이지 않는다. MonsterDirector가 만든다.
//
// 테스트 지적 (2026-12-13):
//   - "랜턴을 보고 달려드는 애들인데 랜턴을 들면 쫓아낸다는 이상해" → 들어 올리면 오히려 더 멀리서 알아챈다.
//   - "빛을 보면 달려든다는 설정으로 하고 리젠량을 좀 줄이자" → 켜진 랜턴만 노리고, 먹은 뒤 오래 쉰다.
//   - "불을 보면 달려들어서 죽는다는 건 좋은 거 같아" → 화로(FireBrazier)에 불을 붙이면 무리가 날아들어 탄다.
//
// 흐름: 떠돌기(Wander) → 불빛으로 몰려가기(Act) → 닿으면 랜턴 덮음 → 배불러 쉬기(Tired, 빛남) → 떠돌기
//       쫓던 불빛이 꺼지면 → 마지막 불빛 자리 맴돌기(Alert) → 다시 켜지면 덮치고, 아니면 떠돌기
//       다시 노릴 때 켜진 화로와 랜턴 중 가까운 쪽으로 (거리 차이가 크지 않으면 화로 우선) → 화로면 날아들기(Return) → 닿으면 타 버림(Gone)
//       빛을 먹고 쉬는 중(Tired)에는 화로로도 가지 않는다
//       돌에 맞으면 → 잠깐 흩어짐(Flee)
// 심리전: 랜턴을 넣으면 숨을 수 있지만 벽화를 못 본다. 동료가 랜턴을 들고 있으면 그쪽으로 몰려간다.
//         일부러 랜턴을 켜고 동료 곁으로 달려가 무리를 끌고 가는 방해도 된다.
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
    private Vector3 lastLightSpot;   // 쫓던 불빛이 마지막으로 있던 자리 (꺼지면 이곳을 맴돈다)
    private Vector3 firePoint;       // 날아드는 화로 불꽃 자리

    public LightEatersBrain(int id, Vector3 home, float homeYaw, IMonsterWorld world, bool isPhantom, ulong viewerId)
        : base(id, MonsterKind.LightEaters, home, homeYaw, world, isPhantom, viewerId)
    {
        wanderPoint = home;
        SetState(MonsterState.Wander);
    }

    // 떼 전체를 감싸는 크기. 예전 1.1m는 좁은 길목을 꽉 막았다 (테스트 지적: "덩치가 너무 커서 길목을 틀어막는 수준").
    public override float BodyRadius => 0.7f;
    public override float BodyCenterHeight => FlyHeight;

    private LightEaterRules Rules => world.Rules.lightEaters;

    protected override void Think(float deltaTime)
    {
        if (State == MonsterState.Gone)
        {
            return; // 불에 타 버렸다. 다시 나타나지 않는다.
        }

        // 이미 빛을 먹은(Tired) 무리와 흩어진(Flee) 무리는 화로로 가지 않는다 (사용자 지적: 빛을 먹은 애들은 화로에 안 간다).
        // 다시 노릴 때(떠돌기·맴돌기·랜턴 쫓기)만 화로와 랜턴 중 어디로 갈지 고른다 (ChooseFireOrLantern).
        if (State == MonsterState.Wander || State == MonsterState.Alert || State == MonsterState.Act)
        {
            ChooseFireOrLantern();
        }

        switch (State)
        {
            case MonsterState.Wander:
                Drift(deltaTime, Rules.swarmSpeed * 0.35f);
                LookForLight();
                break;
            case MonsterState.Act:
                SwarmToLight(deltaTime);
                break;
            case MonsterState.Alert:
                SearchLastLight(deltaTime);
                break;
            case MonsterState.Tired:
                // 배불러 쉰다: 몸이 빛나는 동안은 집 근처를 천천히 떠돌고, 불빛이 있어도 오지 않는다 ("리젠량 줄이기").
                // 빛이 다 꺼져야 다시 노린다 (사용자 결정: "빛이 안 날 때만 달려드는 걸로").
                Drift(deltaTime, Rules.swarmSpeed * 0.2f);
                if (MonsterRuleMath.LightEatersReadyToHunt(StateTime, Rules.glowSeconds))
                {
                    SetState(MonsterState.Wander);
                }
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
            case MonsterState.Return:
                FlyIntoFire(deltaTime);
                break;
        }
    }

    // 화로가 가까운지 랜턴이 가까운지 보고 간다. 거리 차이가 크지 않으면 화로를 우선한다 (Rules.fireFavorMargin, 난이도 조절).
    private void ChooseFireOrLantern()
    {
        if (!world.TryFindLitFire(position, Rules.fireLureRadius, out Vector3 fire))
        {
            return; // 켜진 화로가 없으면 랜턴 쪽 흐름 그대로
        }
        MonsterCrewMember light = FindNearestLight();
        float lanternDistance = light != null ? Mathf.Sqrt(FlatSqrDistance(position, light.Position)) : -1f;
        float fireDistance = Mathf.Sqrt(FlatSqrDistance(position, fire));
        if (MonsterRuleMath.LightEatersPrefersFire(fireDistance, lanternDistance, Rules.fireFavorMargin))
        {
            firePoint = fire;
            SetState(MonsterState.Return);
        }
    }

    private void Drift(float deltaTime, float speed)
    {
        if (FlatSqrDistance(position, wanderPoint) < 0.25f || Random.value < deltaTime * 0.2f)
        {
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            wanderPoint = home + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Random.Range(0f, Rules.wanderRadius);
        }
        MoveToward(wanderPoint, speed, deltaTime);
    }

    private void LookForLight()
    {
        if (FindNearestLight() != null)
        {
            SetState(MonsterState.Act);
        }
    }

    // 노릴 수 있는 사람 중 켜진 랜턴 불빛이 가장 가까운 사람 (들어 올린 랜턴은 더 멀리서 보인다). 없으면 null.
    private MonsterCrewMember FindNearestLight()
    {
        MonsterCrewMember best = null;
        float bestSqr = float.MaxValue;
        MonsterCrewRoster crew = world.Crew;
        for (int i = 0; i < crew.Count; i++)
        {
            MonsterCrewMember member = crew[i];
            if (!CanTarget(member) || !IsInsideLeash(member.Position, Rules.leashRadius))
            {
                continue;
            }
            float sense = MonsterRuleMath.LightEatersSenseRadius(member.IsLanternLit, member.IsLanternRaised,
                Rules.senseRadius, Rules.raisedSenseMultiplier);
            float sqr = FlatSqrDistance(position, member.Position);
            if (sqr <= sense * sense && sqr < bestSqr)
            {
                bestSqr = sqr;
                best = member;
            }
        }
        return best;
    }

    private void SwarmToLight(float deltaTime)
    {
        MonsterCrewMember target = FindNearestLight();
        if (target == null)
        {
            // 불빛이 꺼졌다(랜턴을 넣었다) 또는 집에서 너무 멀다: 마지막 불빛 자리로 가서 잠깐 맴돈다.
            SetState(MonsterState.Alert);
            return;
        }
        lastLightSpot = target.FeetPosition;
        MoveToward(target.FeetPosition, Rules.swarmSpeed, deltaTime);
        TryTouch(target);
    }

    private void SearchLastLight(float deltaTime)
    {
        if (FindNearestLight() != null)
        {
            SetState(MonsterState.Act); // 다시 켰다: 바로 덮친다
            return;
        }
        // 마지막 불빛 자리 둘레를 맴돈다 (작은 원). 그 자리에 맨손으로 서 있으면 몸에 부딪혀 문다.
        float angle = StateTime * 1.6f;
        Vector3 circle = lastLightSpot + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 1.2f;
        if (IsInsideLeash(circle, Rules.leashRadius))
        {
            MoveToward(circle, Rules.swarmSpeed * 0.6f, deltaTime);
        }
        MonsterCrewMember bumped = FindNearestTarget(position, Rules.contactRadius);
        if (bumped != null)
        {
            TryTouch(bumped);
            return;
        }
        if (StateTime >= Rules.searchSeconds)
        {
            SetState(MonsterState.Wander);
        }
    }

    // 닿았으면 랜턴을 덮거나(켜진 랜턴) 문다(불빛 없음). 그 뒤 배불러 쉰다.
    private void TryTouch(MonsterCrewMember target)
    {
        if (FlatSqrDistance(position, target.FeetPosition) > Rules.contactRadius * Rules.contactRadius)
        {
            return;
        }
        if (DispelIfPhantom())
        {
            return; // 신기루 무리: 닿는 순간 흩어져 사라진다. 랜턴은 그대로.
        }
        // 랜턴 불이 있으면 유리에 달라붙어 불을 덮는다 (피해 없음, 나방이 덮는 모습은 LanternSmotherView).
        // 불빛이 없으면 몸을 문다 (랜턴은 그대로). 두 결과를 나눠 "물어서 꺼졌다"로 읽히지 않게 한다.
        if (MonsterRuleMath.LightEatersSmotherLantern(target.IsLanternLit))
        {
            world.SnuffLantern(target, Rules.snuffSeconds);
            SetState(MonsterState.Tired); // 빛을 먹었다: 배불러 오래 쉬고, 그동안 빛난다 (LightEatersPose)
        }
        else
        {
            world.HurtPlayer(target, kind, Rules.damage, BodyCenter, HitStyle.Sting, Vector3.zero);
            BeginFlee(target.Position, Rules.scatterSeconds); // 빛이 아니라 실망해 흩어진다 (빛나지 않는다)
        }
    }

    private void FlyIntoFire(float deltaTime)
    {
        // 불이 꺼질 일은 없지만(화로는 한 번 붙으면 계속 탄다), 혹시 사라졌으면 떠돌기로 돌아간다.
        if (!world.TryFindLitFire(position, Rules.fireLureRadius * 1.5f, out Vector3 fire))
        {
            SetState(MonsterState.Wander);
            return;
        }
        firePoint = fire;
        // 날아다니는 생물이지만 땅 규칙(MoveToward)을 따른다: 벽을 뚫고 가지 않는다.
        bool moved = MoveToward(firePoint, Rules.fireLureSpeed, deltaTime);
        float distance = Mathf.Sqrt(FlatSqrDistance(position, firePoint));
        // 화로 몸통(충돌체)에 막혀 가운데까지 못 가도, 화로 둘레까지 오면 불꽃에 닿은 것으로 본다.
        if (MonsterRuleMath.LightEatersBurnedByFire(distance, Rules.burnRadius) || (!moved && distance <= Rules.burnRadius + 1f))
        {
            if (DispelIfPhantom())
            {
                return; // 가짜 무리도 불에 닿으면 사라진다
            }
            SetState(MonsterState.Gone); // 타 버렸다. 영원히 사라진다 (MonsterView가 불티 효과를 낸다)
        }
    }

    private void BeginFlee(Vector3 from, float seconds)
    {
        fleeFrom = from;
        fleeSeconds = seconds;
        SetState(MonsterState.Flee);
    }

    public override void OnStoneHit(ulong throwerId)
    {
        if (State == MonsterState.Gone || State == MonsterState.Return)
        {
            return; // 불로 날아드는 중에는 돌에 흩어지지 않는다
        }
        BeginFlee(position + Random.insideUnitSphere, Rules.scatterSeconds * 0.6f); // 돌에 맞으면 잠깐 흩어진다
    }
}
