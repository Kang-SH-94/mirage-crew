// =============================================================================
// SandFoxBrain.cs
// 역할: 모래 도둑 여우의 두뇌. 가만히 있거나 느린 사람(유물을 든 사람, 상자 여는 사람)에게 살금살금 다가가
//       주머니를 털고 달아난다. 돌에 맞거나 붙잡히면 돈 주머니를 떨어뜨린다. 주운 사람이 갖는다.
// 붙이는 곳: 어디에도 붙이지 않는다. MonsterDirector가 만든다.
//
// 흐름:  쉬기(Idle) ⇄ 어슬렁(Wander) → 살금살금(Act) → 덮치기 예고(Alert) → 털기 → 전속력 도망(Flee) ⇄ 헐떡임(Tired)
//        → 굴로 숨기(Gone, 돈도 사라짐) → 1분 반~2분 반 뒤 근처의 다른 여우 굴(FoxDen) 앞에서 다시 나타남
//        어떤 상태도 멍하니 멈춰 있지 않는다: 도망길이 막혀 1초 넘게 못 움직이면 그 자리에서 땅을 파고 숨는다.
//        도망·헐떡임 중 돌에 맞거나 붙잡히면 → 주머니 떨어뜨림 → 어지러움(Stunned) → 굴로 돌아감(Return)
//        털기 전에 누가 맨손으로 뛰어들면(shooRadius 안에서 빠르게 움직임) 놀라서 집으로 물러난다(Return)
//        빈 주머니(골드 0)인 사람은 노리지 않는다
// 도망은 처음 한 번만 달리기(7)보다 빠르고, 곧 달리기보다 느려진다(trotSpeed). 헐떡일 때 붙잡을 수 있다.
// 도망 방향은 가끔(0.25초마다) 여러 후보를 땅 검사로 비교해 탁 트인 쪽을 고른다 (벽에 붙어 달리지 않게).
// 끝까지 쫓으면 되찾는 재미, 놓치면 돈이 사라진다.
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
    private Vector3 fleeGoalDirection;    // 마지막으로 고른 도망 방향 (fleeDirection이 이쪽으로 부드럽게 돈다)
    private float replanAt;               // 이 시각에 도망 방향을 다시 고른다
    private Vector3 den;                  // 지금 사는 굴 앞 자리 (집). 다시 나타날 때마다 바뀐다
    private int denIndex = -1;            // world의 몇 번 굴인지 (-1 = 굴 없음, 처음 집 자리)
    private float respawnWait;            // 이번에 굴 속에서 기다릴 시간

    private const float DenSearchRadius = 30f; // 이 거리 안의 굴만 내 동네로 본다 (다른 지역 굴로 순간이동하지 않게)
    private const int FleeCandidateCount = 9;  // 도망 방향 후보: 쫓는 사람 반대쪽 기준 -120° ~ +120°, 30° 간격

    public SandFoxBrain(int id, Vector3 home, float homeYaw, IMonsterWorld world, bool isPhantom, ulong viewerId)
        : base(id, MonsterKind.SandFox, home, homeYaw, world, isPhantom, viewerId)
    {
        den = home;
        denIndex = NearestDen(home);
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
                    wanderPoint = den + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Random.Range(1f, 4f);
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
                // 처음 한 번만 전속력, 그 뒤로는 달리기보다 느리게 (테스트 지적: 도망이 계속 빨랐다).
                RunAway(MonsterRuleMath.FoxFleeSpeed(world.Now - stealTime, Rules.fleeBurstSeconds, Rules.fleeSpeed, Rules.trotSpeed, Rules.slowdownSeconds), deltaTime);
                if (StateTime >= Rules.fleeBurstSeconds + Rules.slowdownSeconds)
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
                bool moved = MoveToward(den, Rules.sneakSpeed, deltaTime);
                stuckSeconds = moved ? 0f : stuckSeconds + deltaTime;
                if (moved && FlatSqrDistance(position, den) < 0.25f)
                {
                    SetState(MonsterState.Idle);
                }
                else if (StateTime > 12f || stuckSeconds > 1f)
                {
                    BurrowAway(); // 길이 막혀 못 돌아가면 그 자리에서 굴을 파고 숨었다가, 나중에 집 근처에서 다시 나타난다
                }
                break;
            }
            case MonsterState.Gone:
                if (StateTime >= respawnWait)
                {
                    // 같은 자리에서 튀어나오면 기다렸다 잡으면 된다: 다른 굴(없으면 집 둘레 다른 자리)에서 나타난다.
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
        fleeGoalDirection = fleeDirection;
        replanAt = 0f; // 털자마자 바로 트인 쪽을 고른다
        stealTime = world.Now;
        target = null;
        SetState(MonsterState.Flee);
    }

    // 쫓는 사람 반대쪽 + 탁 트인 땅으로 달린다. 앞이 막히면 조금씩 방향을 틀어 본다.
    private void RunAway(float speed, float deltaTime)
    {
        if (world.Now >= replanAt)
        {
            replanAt = world.Now + Rules.fleeReplanSeconds;
            fleeGoalDirection = ChooseFleeDirection();
        }
        // 고른 방향으로 부드럽게 돈다 (0.25초마다 홱 꺾이지 않게)
        fleeDirection = Vector3.Slerp(fleeDirection, fleeGoalDirection, Mathf.Clamp01(deltaTime * 6f)).normalized;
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
            replanAt = 0f; // 다음 프레임에 방향을 새로 고른다
        }
        // 사방이 막혔다 (벽·낭떠러지 구석). 1초 넘게 못 움직이면 그 자리에서 땅을 파고 숨는다 — 멍하니 서 있지 않게.
        stuckSeconds += deltaTime;
        if (stuckSeconds > 1f)
        {
            BurrowAway();
        }
    }

    // 도망 방향 고르기 (테스트 지적: 벽 쪽으로만 달리고 벽을 탔다).
    // 예전에는 "쫓는 사람 반대쪽"으로만 달려서, 반대쪽이 벽이면 벽에 붙어 벽을 따라 달렸다.
    // 이제 후보 9개마다 앞쪽 4.5m가 걸을 수 있는 땅인지, 그 끝 양옆이 트였는지(벽 옆이 아닌지) 보고 점수(MonsterRuleMath.FoxFleeScore)를 매긴다.
    // 광선 검사: 후보 하나에 앞 3번 + 양옆 2번 = 최대 45번, 0.25초마다 한 번 (여우 하나 기준 초당 약 180번, 가벼운 편).
    private Vector3 ChooseFleeDirection()
    {
        MonsterCrewMember chaser = FindNearestTarget(position, 30f);
        Vector3 away = chaser != null ? FlatDirection(chaser.Position, position) : fleeDirection;
        if (away.sqrMagnitude < 0.0001f)
        {
            away = fleeDirection;
        }
        float probe = Rules.fleeProbeDistance;
        float segment = probe / 3f;
        Vector3 best = fleeDirection;
        float bestScore = float.MinValue;
        for (int i = 0; i < FleeCandidateCount; i++)
        {
            float angle = -120f + i * (240f / (FleeCandidateCount - 1));
            Vector3 direction = Quaternion.Euler(0f, angle, 0f) * away;
            float clear = ProbeWalkableDistance(position, direction, probe, segment, out Vector3 end) / probe;
            float sideOpen = 0f;
            if (clear > 0f)
            {
                // 끝 자리 양옆 1.5m가 걸을 수 있는 땅이면 트인 곳, 한쪽이 벽이면 벽에 붙은 길
                Vector3 side = new Vector3(direction.z, 0f, -direction.x);
                sideOpen += ProbeWalkableDistance(end, side, segment, segment, out _) >= segment ? 0.5f : 0f;
                sideOpen += ProbeWalkableDistance(end, -side, segment, segment, out _) >= segment ? 0.5f : 0f;
            }
            float score = MonsterRuleMath.FoxFleeScore(Vector3.Dot(direction, away), clear, sideOpen, Vector3.Dot(direction, fleeDirection));
            if (score > bestScore)
            {
                bestScore = score;
                best = direction;
            }
        }
        return best;
    }

    // 다시 나타날 자리: 근처 다른 여우 굴 앞. 굴이 없으면 집 둘레 3~9m에서 걸을 수 있는 땅을 몇 번 찾아보고, 없으면 집.
    private Vector3 PickRespawnPoint()
    {
        int nearbyCount = CountNearbyDens();
        if (nearbyCount > 0)
        {
            int current = NearbyOrderOf(denIndex);
            int pick = MonsterRuleMath.PickNextDen(nearbyCount, current, Random.value);
            denIndex = NearbyDenAt(pick);
            Vector3 mouth = world.GetFoxDen(denIndex);
            den = mouth;
            Vector3 probe = mouth + Vector3.up * 1.5f; // 위에서 찾아 내려온다
            if (world.TryGetWalkableGround(probe, out float denGroundY))
            {
                den.y = denGroundY;
            }
            return den;
        }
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

    // ---- 내 동네(집에서 DenSearchRadius 안) 굴 목록 도우미. 굴은 몇 개뿐이라 리스트를 만들지 않고 매번 센다 (할당 없음).

    private bool IsNearbyDen(int index)
    {
        return FlatSqrDistance(world.GetFoxDen(index), home) <= DenSearchRadius * DenSearchRadius;
    }

    private int CountNearbyDens()
    {
        int count = 0;
        for (int i = 0; i < world.FoxDenCount; i++)
        {
            if (IsNearbyDen(i))
            {
                count++;
            }
        }
        return count;
    }

    // world 굴 번호 → 내 동네 굴 중 몇 번째인지 (없으면 -1)
    private int NearbyOrderOf(int worldIndex)
    {
        int order = 0;
        for (int i = 0; i < world.FoxDenCount; i++)
        {
            if (!IsNearbyDen(i))
            {
                continue;
            }
            if (i == worldIndex)
            {
                return order;
            }
            order++;
        }
        return -1;
    }

    // 내 동네 굴 중 order번째 → world 굴 번호
    private int NearbyDenAt(int order)
    {
        for (int i = 0; i < world.FoxDenCount; i++)
        {
            if (IsNearbyDen(i) && order-- == 0)
            {
                return i;
            }
        }
        return -1;
    }

    private int NearestDen(Vector3 point)
    {
        int best = -1;
        float bestSqr = DenSearchRadius * DenSearchRadius;
        for (int i = 0; i < world.FoxDenCount; i++)
        {
            float sqr = FlatSqrDistance(world.GetFoxDen(i), point);
            if (sqr <= bestSqr)
            {
                bestSqr = sqr;
                best = i;
            }
        }
        return best;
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
        // 매번 같은 박자로 나오지 않게 기다리는 시간을 조금씩 다르게 (테스트 지적: 다시 나타나는 게 너무 빠르다)
        respawnWait = MonsterRuleMath.FoxRespawnSeconds(Rules.respawnSeconds, Rules.respawnSpreadSeconds, Random.value);
        SetState(MonsterState.Gone);
    }

    /// <summary>털린 사람 (디버그 표시용).</summary>
    public ulong LastVictimId => victimId;
}
