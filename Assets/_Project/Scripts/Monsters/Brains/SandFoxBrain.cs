// =============================================================================
// SandFoxBrain.cs
// 역할: 모래 도둑 여우의 두뇌. 가만히 있거나 느린 사람(유물을 든 사람, 상자 여는 사람)에게 살금살금 다가가
//       주머니를 털고 달아난다. 돌에 맞거나 붙잡히면 돈 주머니를 떨어뜨린다. 주운 사람이 갖는다.
// 붙이는 곳: 어디에도 붙이지 않는다. MonsterDirector가 만든다.
//
// 흐름:  쉬기(Idle) → 살금살금(Act) → 털기 → 전속력 도망(Flee) ⇄ 헐떡임(Tired) → 굴로 숨기(Gone) → 다시 나타남
//        도망·헐떡임 중 돌에 맞거나 붙잡히면 → 주머니 떨어뜨림 → 어지러움(Stunned) → 굴로 돌아감(Return)
// 도망은 달리기(7)보다 조금 빠르고, 헐떡일 때 따라잡을 수 있다. 끝까지 쫓으면 되찾는 재미, 놓치면 돈이 사라진다.
// =============================================================================
using UnityEngine;

public class SandFoxBrain : MonsterBrain
{
    private MonsterCrewMember target;     // 노리는 사람 (살금살금 중)
    private ulong victimId;               // 털린 사람 (도망 중 그 사람 반대쪽으로 달린다)
    private int carriedAmount;            // 입에 문 돈 (서버만 안다)
    private float cooldownUntil;          // 이 시각까지는 다시 노리지 않는다
    private float stealTime;              // 턴 시각 (굴로 숨는 시간 계산)
    private Vector3 fleeDirection;

    public SandFoxBrain(int id, Vector3 home, float homeYaw, IMonsterWorld world, bool isPhantom, ulong viewerId)
        : base(id, MonsterKind.SandFox, home, homeYaw, world, isPhantom, viewerId)
    {
    }

    public override float BodyRadius => 0.45f;
    public override float BodyCenterHeight => 0.3f;

    private FoxRules Rules => world.Rules.fox;

    protected override void Think(float deltaTime)
    {
        switch (State)
        {
            case MonsterState.Idle:
                LookForTarget();
                break;
            case MonsterState.Act:
                SneakToTarget(deltaTime);
                break;
            case MonsterState.Alert:
                Pounce(deltaTime);
                break;
            case MonsterState.Flee:
                RunAway(Rules.fleeSpeed, deltaTime);
                CheckCaught();
                if (StateTime >= Rules.fleeBurstSeconds)
                {
                    SetState(MonsterState.Tired);
                }
                break;
            case MonsterState.Tired:
                RunAway(Rules.tiredSpeed, deltaTime);
                CheckCaught();
                if (StateTime >= Rules.tiredSeconds)
                {
                    SetState(MonsterState.Flee);
                }
                break;
            case MonsterState.Stunned:
                if (StateTime >= Rules.stunSeconds)
                {
                    SetState(MonsterState.Return);
                }
                break;
            case MonsterState.Return:
                if (MoveToward(home, Rules.sneakSpeed, deltaTime) && FlatSqrDistance(position, home) < 0.25f)
                {
                    yaw = homeYaw;
                    SetState(MonsterState.Idle);
                }
                else if (StateTime > 20f)
                {
                    BurrowAway(); // 길이 막혀 못 돌아가면 굴로 숨었다가 집에서 다시 나타난다
                }
                break;
            case MonsterState.Gone:
                if (StateTime >= Rules.respawnSeconds)
                {
                    position = home;
                    yaw = homeYaw;
                    SetState(MonsterState.Idle);
                }
                break;
        }

        // 도망 중 시간이 너무 지나면 굴로 숨는다 (돈도 같이 사라진다)
        if ((State == MonsterState.Flee || State == MonsterState.Tired) && world.Now - stealTime >= Rules.escapeSeconds)
        {
            BurrowAway();
        }
    }

    private void LookForTarget()
    {
        if (world.Now < cooldownUntil)
        {
            return;
        }
        MonsterCrewRoster crew = world.Crew;
        float bestSqr = Rules.noticeRadius * Rules.noticeRadius;
        target = null;
        for (int i = 0; i < crew.Count; i++)
        {
            MonsterCrewMember member = crew[i];
            // 느린 채로 몇 초 있었던 사람만 노린다 (뛰어다니는 사람은 안 건드린다)
            if (!CanTarget(member) || member.slowSinceTime < 0f || world.Now - member.slowSinceTime < Rules.targetSlowSeconds)
            {
                continue;
            }
            float sqr = FlatSqrDistance(position, member.Position);
            if (sqr <= bestSqr)
            {
                bestSqr = sqr;
                target = member;
            }
        }
        if (target != null)
        {
            SetState(MonsterState.Act);
        }
    }

    private void SneakToTarget(float deltaTime)
    {
        // 놓쳤다: 쓰러졌거나, 나갔거나, 멀리 걸어갔다 (살금살금은 걷기보다 느려서 걸어서 떨칠 수 있다)
        float giveUp = Rules.noticeRadius * 1.3f;
        if (target == null || !CanTarget(target) || FlatSqrDistance(position, target.Position) > giveUp * giveUp)
        {
            target = null;
            SetState(MonsterState.Return);
            return;
        }
        Vector3 feet = target.FeetPosition;
        if (!MoveToward(feet, Rules.sneakSpeed, deltaTime))
        {
            target = null;
            SetState(MonsterState.Return); // 낭떠러지 건너편 등 갈 수 없는 곳
            return;
        }
        if (FlatSqrDistance(position, feet) <= Rules.pounceRadius * Rules.pounceRadius)
        {
            // 바로 털지 않고 멈춰서 예고한다: 몸을 낮추고 꼬리를 흔든 뒤 덮친다 (테스트 지적: 뭘 당했는지 모르겠다)
            SetState(MonsterState.Alert);
        }
    }

    // 예고(몸 낮추기) → 덮치기. 덮치는 동안 닿으면 털고, 못 닿으면 놓치고 돌아간다.
    private void Pounce(float deltaTime)
    {
        if (target == null || !CanTarget(target))
        {
            target = null;
            SetState(MonsterState.Return);
            return;
        }
        Vector3 feet = target.FeetPosition;
        if (StateTime < Rules.pounceWindupSeconds)
        {
            FaceDirection(FlatDirection(position, feet)); // 노려보며 제자리에서 준비
            return;
        }
        MoveToward(feet, Rules.pounceSpeed, deltaTime);
        if (FlatSqrDistance(position, feet) <= Rules.stealReach * Rules.stealReach)
        {
            Steal();
        }
        else if (StateTime >= Rules.pounceWindupSeconds + Rules.pounceSeconds)
        {
            target = null;
            cooldownUntil = world.Now + 4f; // 놓쳤다: 잠깐 쉬었다가 다시 노린다
            SetState(MonsterState.Return);
        }
    }

    private void Steal()
    {
        if (DispelIfPhantom())
        {
            return; // 신기루 여우: 닿는 순간 모래처럼 흩어진다. 돈은 그대로.
        }
        carriedAmount = world.StealFrom(target);
        victimId = target.clientId;
        fleeDirection = FlatDirection(target.Position, position);
        stealTime = world.Now;
        target = null;
        SetState(MonsterState.Flee);
    }

    // 가장 가까운 사람 반대쪽으로 달린다. 앞이 막히면 조금씩 방향을 틀어 본다.
    private void RunAway(float speed, float deltaTime)
    {
        MonsterCrewMember chaser = FindNearestTarget(position, 30f);
        if (chaser != null)
        {
            // 지금 방향과 "쫓는 사람 반대쪽"을 섞는다. 갑자기 홱 꺾이지 않고 자연스럽게 돈다.
            Vector3 away = FlatDirection(chaser.Position, position);
            fleeDirection = Vector3.Slerp(fleeDirection, away, Mathf.Clamp01(deltaTime * 2f)).normalized;
        }
        float step = speed * deltaTime;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            if (StepInDirection(fleeDirection, step))
            {
                FaceDirection(fleeDirection);
                return;
            }
            // 막혔다: 오른쪽·왼쪽 번갈아 점점 크게 꺾는다 (40°, -80°, 120°, -160°…)
            float turn = (attempt % 2 == 0 ? 1f : -1f) * 40f * (attempt + 1);
            fleeDirection = Quaternion.Euler(0f, turn, 0f) * fleeDirection;
        }
    }

    private void CheckCaught()
    {
        MonsterCrewRoster crew = world.Crew;
        float reachSqr = Rules.catchRadius * Rules.catchRadius;
        for (int i = 0; i < crew.Count; i++)
        {
            MonsterCrewMember member = crew[i];
            if (CanTarget(member) && FlatSqrDistance(position, member.FeetPosition) <= reachSqr)
            {
                DropLoot(member.clientId);
                return;
            }
        }
    }

    public override void OnStoneHit(ulong throwerId)
    {
        if (State == MonsterState.Flee || State == MonsterState.Tired)
        {
            DropLoot(throwerId);
        }
        else if (State != MonsterState.Gone)
        {
            // 털기 전에 맞으면 놀라서 굴로 돌아간다 (돈을 지켰다)
            target = null;
            cooldownUntil = world.Now + Rules.cooldownSeconds;
            SetState(MonsterState.Stunned);
        }
    }

    // 돈 주머니를 떨어뜨린다. 되찾게 해 준 사람에게 기여도. 주머니는 누구든 먼저 줍는 사람 것.
    private void DropLoot(ulong heroId)
    {
        if (carriedAmount > 0)
        {
            world.DropStolenMoney(position, carriedAmount);
            world.AddContribution(heroId, Rules.recoverContribution);
        }
        carriedAmount = 0;
        cooldownUntil = world.Now + Rules.cooldownSeconds;
        SetState(MonsterState.Stunned);
    }

    private void BurrowAway()
    {
        carriedAmount = 0; // 놓친 돈은 사라진다
        target = null;
        cooldownUntil = world.Now + Rules.cooldownSeconds;
        SetState(MonsterState.Gone);
    }

    /// <summary>털린 사람 (디버그 표시용).</summary>
    public ulong LastVictimId => victimId;
}
