// =============================================================================
// SandFoxBrain.cs
// 역할: 모래 도둑 여우의 두뇌. 가만히 있거나 느린 사람(유물을 든 사람, 상자 여는 사람)에게 살금살금 다가가
//       주머니를 털고 달아난다. 돌에 맞거나 붙잡히면 돈 주머니를 떨어뜨린다. 주운 사람이 갖는다.
// 붙이는 곳: 어디에도 붙이지 않는다. MonsterDirector가 만든다.
//
// 흐름:  쉬기(Idle) ⇄ 어슬렁(Wander) → 살금살금(Act) → 덮치기 예고(Alert) → 털기 → 전속력 도망(Flee) ⇄ 헐떡임(Tired)
//        → 굴로 숨기(Gone, 돈도 사라짐) → 잠시 뒤 집 근처 다른 자리에서 다시 나타남
//        어떤 상태도 멍하니 멈춰 있지 않는다: 도망길이 막혀 1초 넘게 못 움직이면 그 자리에서 땅을 파고 숨는다.
//        도망·헐떡임 중 돌에 맞거나 붙잡히면 → 주머니 떨어뜨림 → 어지러움(Stunned) → 굴로 돌아감(Return)
//        털기 전에 누가 맨손으로 뛰어들면(shooRadius 안에서 빠르게 움직임) 놀라서 집으로 물러난다(Return)
//        빈 주머니(골드 0)인 사람은 노리지 않는다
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
    private Vector3 wanderPoint;          // 어슬렁거릴 목표 자리
    private float stuckSeconds;           // 도망길이 막혀 못 움직인 시간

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
                if (State == MonsterState.Idle && StateTime > 4f)
                {
                    // 4초 두리번거리고 나서 집 둘레(4m 안)를 몇 걸음 어슬렁거린다. 가만히 서 있는 인형처럼 안 보이게.
                    float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
                    wanderPoint = home + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Random.Range(1f, 4f);
                    SetState(MonsterState.Wander);
                }
                break;
            case MonsterState.Wander:
                LookForTarget();
                if (State == MonsterState.Wander
                    && (!MoveToward(wanderPoint, Rules.tiredSpeed * 1.4f, deltaTime)
                        || FlatSqrDistance(position, wanderPoint) < 0.04f || StateTime > 5f))
                {
                    SetState(MonsterState.Idle);
                }
                break;
            case MonsterState.Act:
                if (!ScaredOffByRusher())
                {
                    SneakToTarget(deltaTime);
                }
                break;
            case MonsterState.Alert:
                if (!ScaredOffByRusher())
                {
                    Pounce(deltaTime);
                }
                break;
            case MonsterState.Flee:
                // 전력 질주 중에는 잡을 수 없다. 털린 사람이 바로 옆에 있어서, 예전에는 털자마자 "잡힘"이 되어
                // 그 자리에 주머니를 버리는 것처럼 보였다 (테스트 지적). 잡기는 지쳐서 헐떡일 때(Tired)만 된다.
                RunAway(Rules.fleeSpeed, deltaTime);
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
            {
                bool moved = MoveToward(home, Rules.sneakSpeed, deltaTime);
                stuckSeconds = moved ? 0f : stuckSeconds + deltaTime;
                if (moved && FlatSqrDistance(position, home) < 0.25f)
                {
                    yaw = homeYaw;
                    SetState(MonsterState.Idle);
                }
                else if (StateTime > 12f || stuckSeconds > 1f)
                {
                    BurrowAway(); // 길이 막혀 못 돌아가면 그 자리에서 굴을 파고 숨었다가, 나중에 집 근처에서 다시 나타난다
                }
                break;
            }
            case MonsterState.Gone:
                if (StateTime >= Rules.respawnSeconds)
                {
                    // 같은 자리에서 튀어나오면 기다렸다 잡으면 된다: 집 둘레의 다른 자리(걸을 수 있는 땅)에서 나타난다.
                    position = PickRespawnPoint();
                    yaw = Random.Range(0f, 360f);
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
            // 빈 주머니는 노리지 않는다. 신기루 여우도 같은 규칙을 따른다 (다르면 "빈 주머니인데 다가오는 여우 = 가짜"라는 단서가 된다)
            if (!CanTarget(member) || !world.HasPocketMoney(member) || member.slowSinceTime < 0f || world.Now - member.slowSinceTime < Rules.targetSlowSeconds)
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
        // 다가가는 사이 그 사람이 돈을 다 써 버렸으면 그만둔다
        if (target == null || !CanTarget(target) || !world.HasPocketMoney(target) || FlatSqrDistance(position, target.Position) > giveUp * giveUp)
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
        if (target == null || !CanTarget(target) || !world.HasPocketMoney(target))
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
                stuckSeconds = 0f;
                return;
            }
            // 막혔다: 오른쪽·왼쪽 번갈아 점점 크게 꺾는다 (40°, -80°, 120°, -160°…)
            float turn = (attempt % 2 == 0 ? 1f : -1f) * 40f * (attempt + 1);
            fleeDirection = Quaternion.Euler(0f, turn, 0f) * fleeDirection;
        }
        // 사방이 막혔다 (벽·낭떠러지 구석). 1초 넘게 못 움직이면 그 자리에서 땅을 파고 숨는다 — 멍하니 서 있지 않게.
        stuckSeconds += deltaTime;
        if (stuckSeconds > 1f)
        {
            BurrowAway();
        }
    }

    // 다시 나타날 자리: 집 둘레 3~9m에서 걸을 수 있는 땅을 몇 번 찾아보고, 없으면 집.
    private Vector3 PickRespawnPoint()
    {
        for (int attempt = 0; attempt < 6; attempt++)
        {
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            Vector3 candidate = home + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Random.Range(3f, 9f);
            candidate.y = home.y + 2f; // 위에서 찾아 내려온다 (언덕 위 자리도 찾게)
            if (world.TryGetWalkableGround(candidate, out float groundY) && Mathf.Abs(groundY - home.y) < 3f)
            {
                candidate.y = groundY;
                return candidate;
            }
        }
        return home;
    }

    // 맨손으로 쫓기 (테스트 지적: 돌이 없으면 가까이 가도 할 수 있는 게 없다).
    // 털기 전(살금살금·덮칠 준비)에 누군가 여우 쪽으로 뛰어들면(빠르게 움직이며 shooRadius 안) 여우가 놀라 그만두고 집으로 물러난다.
    // 여우는 원래 겁이 많다: 느린 사람만 노리는 것과 같은 이유로, 달려드는 사람은 피한다. 돈은 털리지 않는다.
    private bool ScaredOffByRusher()
    {
        MonsterCrewRoster crew = world.Crew;
        for (int i = 0; i < crew.Count; i++)
        {
            MonsterCrewMember member = crew[i];
            if (CanTarget(member)
                && MonsterRuleMath.FoxScaredByRusher(member.Speed, Rules.targetSlowSpeed, Mathf.Sqrt(FlatSqrDistance(position, member.FeetPosition)), Rules.shooRadius))
            {
                target = null;
                cooldownUntil = world.Now + Rules.cooldownSeconds;
                // 어지러움(Stunned)이 아니라 바로 집으로 물러난다 (Stunned는 "돌에 맞았다" 소리가 나서 헷갈린다)
                SetState(MonsterState.Return);
                return true;
            }
        }
        return false;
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
        stuckSeconds = 0f;
        carriedAmount = 0; // 놓친 돈은 사라진다
        target = null;
        cooldownUntil = world.Now + Rules.cooldownSeconds;
        SetState(MonsterState.Gone);
    }

    /// <summary>털린 사람 (디버그 표시용).</summary>
    public ulong LastVictimId => victimId;
}
