// =============================================================================
// WatcherStatueBrain.cs
// 역할: 수호 석상의 두뇌. 아무도 보고 있지 않을 때만 가장 가까운 사람에게 다가온다.
//       누군가 쳐다보면 그 자리에 굳는다. 닿으면 밀쳐 내고 잠깐 멈춘다.
//       "나 보고 있어, 빨리 지나가!" 같은 외침이 나오게 하는 몬스터.
// 붙이는 곳: 어디에도 붙이지 않는다. MonsterDirector가 만든다.
//
// "보고 있다" = 쓰러지지 않은 사람이, 몸(=카메라) 방향 좌우 일정 각도 안에, 일정 거리 안에서,
//                사이에 벽이 없이 석상을 향하고 있다. (위아래 고개는 네트워크로 오지 않아서 좌우만 본다)
// 가짜 석상은 그것을 보는 한 사람의 시선만 따진다 (다른 사람 눈에는 없으니까).
//
// 성능: 시선 검사(Linecast)는 사람 수만큼만 하고, 방향·거리 계산으로 먼저 걸러서 대부분 물리 검사 없이 끝난다.
// =============================================================================
using UnityEngine;

public class WatcherStatueBrain : MonsterBrain
{
    // 석상 머리 높이 (시선이 닿는 곳). 키 2.2m 석상의 얼굴 근처.
    private const float HeadHeight = 1.8f;

    private float cooldownUntil;

    public WatcherStatueBrain(int id, Vector3 home, float homeYaw, IMonsterWorld world, bool isPhantom, ulong viewerId)
        : base(id, MonsterKind.WatcherStatue, home, homeYaw, world, isPhantom, viewerId)
    {
    }

    public override float BodyRadius => 0.6f;
    public override float BodyCenterHeight => 1.1f;

    private StatueRules Rules => world.Rules.statue;

    protected override void Think(float deltaTime)
    {
        if (world.Now < cooldownUntil || IsAnyoneWatching())
        {
            // 굳어 있다. Act로 움직이던 중이었다면 Idle로 바꿔서 화면 쪽 "드르륵" 소리·흔들림이 멈추게 한다.
            if (State != MonsterState.Idle)
            {
                SetState(MonsterState.Idle);
            }
            return;
        }

        MonsterCrewMember target = FindNearestTarget(position, Rules.wakeRadius);
        if (target != null && IsInsideLeash(target.Position, Rules.leashRadius))
        {
            if (State != MonsterState.Act)
            {
                SetState(MonsterState.Act);
            }
            MoveToward(target.FeetPosition, Rules.moveSpeed, deltaTime);
            // 손이 닿는 거리여도 사이에 벽이 있으면 밀치지 않는다 (테스트 지적: "수호 석상이 벽을 뚫고 공격해").
            // 시선 검사는 사람 눈에서 석상 몸 쪽으로 쏜다: 사람 몸 안에서 시작한 광선은 자기 몸을 무시한다.
            if (CanReach(target, position, Rules.hitRadius))
            {
                Shove(target);
            }
        }
        else if (FlatSqrDistance(position, home) > 0.25f)
        {
            // 노릴 사람이 없으면 받침돌로 돌아간다 (이때도 보는 사람이 있으면 굳는다)
            if (State != MonsterState.Return)
            {
                SetState(MonsterState.Return);
            }
            MoveToward(home, Rules.moveSpeed, deltaTime);
        }
        else
        {
            yaw = homeYaw;
            if (State != MonsterState.Idle)
            {
                SetState(MonsterState.Idle);
            }
        }
    }

    private bool IsAnyoneWatching()
    {
        Vector3 head = position + new Vector3(0f, HeadHeight, 0f);
        MonsterCrewRoster crew = world.Crew;
        for (int i = 0; i < crew.Count; i++)
        {
            MonsterCrewMember member = crew[i];
            // 쓰러진 사람은 볼 수 없다. 가짜 석상은 그것을 보는 사람만 따진다 (CanTarget과 같은 조건).
            if (!CanTarget(member))
            {
                continue;
            }
            // 싼 계산(방향·거리)으로 먼저 거르고, 통과한 사람만 비싼 물리 검사(가림)를 한다
            if (MonsterRuleMath.IsWatching(member.Position, member.Yaw, position, Rules.watchHalfAngle, Rules.watchMaxDistance)
                && world.HasLineOfSight(member.EyePosition, head))
            {
                return true;
            }
        }
        return false;
    }

    private void Shove(MonsterCrewMember target)
    {
        if (DispelIfPhantom())
        {
            return; // 신기루 석상: 손이 닿는 순간 모래로 무너진다
        }
        Vector3 push = FlatDirection(position, target.Position) * Rules.knockback;
        push.y = 3f;
        world.HurtPlayer(target, kind, Rules.damage, BodyCenter, HitStyle.Push, push);
        cooldownUntil = world.Now + Rules.cooldownSeconds;
        SetState(MonsterState.Idle);
    }
}
