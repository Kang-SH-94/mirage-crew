// =============================================================================
// HornGoatBrain.cs
// 역할: 뿔바위 산양의 두뇌. 가까이 오면 앞발을 구르다(예고) 그 순간 사람이 있던 쪽으로 일직선 돌진한다.
//       옆으로 비키면 지나쳐 바위·벽에 부딪혀 어지러워하고, 그 사이 지나갈 수 있다.
//       돌이 근처에 떨어지면 그 소리 쪽으로 돌진한다 (유인).
// 붙이는 곳: 어디에도 붙이지 않는다. MonsterDirector가 만든다.
//
// 흐름: 풀 뜯기(Idle)·어슬렁(Wander) → 앞발 구르기(Alert) → 돌진(Act) → 부딪힘(Stunned) 또는 숨 고르기(Idle)
//       → 집에서 멀면 돌아가기(Return)
// 돌진 방향은 예고가 끝나는 순간 고정된다. 그래서 예고를 보고 옆으로 비키면 피할 수 있다 (공정한 피하기).
// =============================================================================
using UnityEngine;

public class HornGoatBrain : MonsterBrain
{
    private Vector3 aimPoint;          // 돌진할 곳 (예고 중 계속 바뀌다가 돌진 순간 고정)
    private MonsterCrewMember aimTarget;
    private Vector3 chargeDirection;
    private float chargedDistance;
    private float stunSeconds;
    private bool restingAfterCharge;
    private Vector3 wanderPoint;
    // 이번 돌진에 이미 들이받은 사람 (한 번 돌진에 같은 사람을 두 번 치지 않게). 최대 8명이라 작은 배열.
    private readonly ulong[] hitThisCharge = new ulong[8];
    private int hitCount;

    public HornGoatBrain(int id, Vector3 home, float homeYaw, IMonsterWorld world, bool isPhantom, ulong viewerId)
        : base(id, MonsterKind.HornGoat, home, homeYaw, world, isPhantom, viewerId)
    {
        wanderPoint = home;
    }

    public override float BodyRadius => 0.7f;
    public override float BodyCenterHeight => 0.8f;

    private GoatRules Rules => world.Rules.goat;

    protected override void Think(float deltaTime)
    {
        switch (State)
        {
            case MonsterState.Idle:
            case MonsterState.Wander:
                Graze(deltaTime);
                LookForTarget();
                break;
            case MonsterState.Alert:
                Telegraph();
                break;
            case MonsterState.Act:
                Charge(deltaTime);
                break;
            case MonsterState.Stunned:
                if (StateTime >= stunSeconds)
                {
                    BeginRest();
                }
                break;
            case MonsterState.Return:
                if (MoveToward(home, Rules.walkSpeed * 1.5f, deltaTime) && FlatSqrDistance(position, home) < 1f)
                {
                    SetState(MonsterState.Idle);
                }
                else
                {
                    LookForTarget(); // 돌아가는 길에도 가까이 오면 다시 겨눈다
                }
                break;
        }
    }

    // 집 근처를 천천히 어슬렁거리거나 서서 풀을 뜯는다.
    private void Graze(float deltaTime)
    {
        if (restingAfterCharge)
        {
            if (StateTime < Rules.restSeconds)
            {
                return; // 숨 고르는 중에는 다시 돌진하지 않는다
            }
            restingAfterCharge = false;
            if (FlatSqrDistance(position, home) > 4f)
            {
                SetState(MonsterState.Return);
                return;
            }
        }
        if (State == MonsterState.Idle && StateTime > 4f)
        {
            // 4초 풀 뜯고 나서 근처 아무 곳(집 둘레 3m)으로 몇 걸음
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            wanderPoint = home + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Random.Range(0.5f, 3f);
            SetState(MonsterState.Wander);
        }
        else if (State == MonsterState.Wander)
        {
            bool moved = MoveToward(wanderPoint, Rules.walkSpeed, deltaTime);
            if (!moved || FlatSqrDistance(position, wanderPoint) < 0.04f || StateTime > 6f)
            {
                SetState(MonsterState.Idle);
            }
        }
    }

    private void LookForTarget()
    {
        if (restingAfterCharge)
        {
            return;
        }
        MonsterCrewMember found = FindNearestTarget(position, Rules.alertRadius);
        if (found != null)
        {
            aimTarget = found;
            aimPoint = found.FeetPosition;
            SetState(MonsterState.Alert);
        }
    }

    // 앞발 구르기: 노리는 사람을 계속 바라보다가, 예고 시간이 끝나는 순간의 방향으로 돌진한다.
    private void Telegraph()
    {
        if (aimTarget != null && CanTarget(aimTarget))
        {
            aimPoint = aimTarget.FeetPosition;
        }
        FaceDirection(FlatDirection(position, aimPoint));
        if (StateTime >= Rules.telegraphSeconds)
        {
            chargeDirection = FlatDirection(position, aimPoint);
            chargedDistance = 0f;
            hitCount = 0;
            SetState(MonsterState.Act);
        }
    }

    private void Charge(float deltaTime)
    {
        float step = Rules.chargeSpeed * deltaTime;
        // 앞이 바위·벽이면 쾅: 어지러워한다 (그 사이 지나가라는 틈)
        if (world.IsBlocked(position + new Vector3(0f, BodyCenterHeight, 0f), chargeDirection, step + 0.4f, 0.45f))
        {
            Stun(Rules.dazeSeconds);
            return;
        }
        // 낭떠러지 끝이면 급정거 (협곡으로 떨어지지 않는다). 짧게 숨 고른다.
        if (!StepInDirection(chargeDirection, step))
        {
            BeginRest();
            return;
        }
        chargedDistance += step;
        HitPlayersInPath();
        if (State != MonsterState.Act)
        {
            return; // 가짜가 사람에게 닿아 사라졌다
        }
        if (chargedDistance >= Rules.chargeDistance || !IsInsideLeash(position, Rules.leashRadius))
        {
            BeginRest();
        }
    }

    private void HitPlayersInPath()
    {
        MonsterCrewRoster crew = world.Crew;
        float reachSqr = Rules.hitRadius * Rules.hitRadius;
        for (int i = 0; i < crew.Count; i++)
        {
            MonsterCrewMember member = crew[i];
            if (!CanTarget(member) || AlreadyHit(member.clientId)
                || FlatSqrDistance(position, member.FeetPosition) > reachSqr)
            {
                continue;
            }
            if (DispelIfPhantom())
            {
                return; // 신기루 산양: 몸에 닿는 순간 흩어진다. 아프지 않다.
            }
            // 돌진 방향 + 옆으로 밀어낸다 (뿔로 떠받는 느낌). 위로 살짝 튀어 오른다.
            Vector3 side = FlatDirection(position, member.Position);
            Vector3 push = (chargeDirection + side).normalized * Rules.knockback;
            push.y = Rules.knockUp;
            world.HurtPlayer(member, kind, Rules.damage, position, HitStyle.HeavySwing, push);
            if (hitCount < hitThisCharge.Length)
            {
                hitThisCharge[hitCount++] = member.clientId;
            }
        }
    }

    private bool AlreadyHit(ulong clientId)
    {
        for (int i = 0; i < hitCount; i++)
        {
            if (hitThisCharge[i] == clientId)
            {
                return true;
            }
        }
        return false;
    }

    private void Stun(float seconds)
    {
        stunSeconds = seconds;
        SetState(MonsterState.Stunned);
    }

    private void BeginRest()
    {
        restingAfterCharge = true;
        aimTarget = null;
        SetState(MonsterState.Idle);
    }

    public override void OnStoneHit(ulong throwerId)
    {
        if (State == MonsterState.Act || State == MonsterState.Stunned)
        {
            return; // 돌진 중에는 돌 한 방으로 멈추지 않는다
        }
        Stun(0.8f); // 움찔
    }

    public override void OnStoneLanded(Vector3 landing)
    {
        bool calm = State == MonsterState.Idle || State == MonsterState.Wander || State == MonsterState.Return;
        if (!calm || restingAfterCharge || FlatSqrDistance(position, landing) > Rules.lureRadius * Rules.lureRadius)
        {
            return;
        }
        // 돌 떨어진 소리 쪽을 노려본다: 그쪽으로 앞발을 구르고 돌진한다 (유인)
        aimTarget = null;
        aimPoint = landing;
        SetState(MonsterState.Alert);
    }
}
