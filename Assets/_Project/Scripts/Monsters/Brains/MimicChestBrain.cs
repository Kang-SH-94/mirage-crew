// =============================================================================
// MimicChestBrain.cs
// 역할: 흉내 상자의 두뇌. 진짜 상자인 척하다가 여는 사람을 붙잡는다.
//       옆의 동료가 E를 누르고 있으면 비틀어 열어 구해 준다 (두 명이면 두 배 빠르게).
//       혼자 있으면 잠깐 갇혔다가 뱉어진다 (조금 아프다). 돌을 맞히면 움찔해서 미리 알아챌 수 있다.
// 붙이는 곳: 어디에도 붙이지 않는다. MonsterDirector가 만든다.
//
// 흐름: 상자인 척(Idle) → 열려는 사람을 물기(Grabbing) → 구출(구한 사람 기여도) 또는 뱉기(피해)
//       → 정체가 드러난 채 깨어 있음(Awake, 이때는 열 수 없다) → 시간이 지나면 다시 상자인 척
//       상자인 척 중 돌에 맞으면 움찔(Flinch) 뒤 다시 상자인 척.
// 움직이지 않는 몬스터라 위치 계산이 없다. 그래서 네트워크로는 상태만 바뀔 때 보낸다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class MimicChestBrain : MonsterBrain
{
    // 물린 사람이 서 있는 자리: 상자 앞 0.75m (상자 입에 상체가 들어간 듯이)
    private const float HoldDistance = 0.75f;

    private ulong victimId;
    private bool hasVictim;
    private float rescueProgress;
    // E를 누르고 있다고 알려 온 사람들. 최대 8명이라 처음부터 8칸.
    private readonly List<ulong> helpersHolding = new List<ulong>(8);
    private readonly List<ulong> countedHelpers = new List<ulong>(8);

    public MimicChestBrain(int id, Vector3 home, float homeYaw, IMonsterWorld world, bool isPhantom, ulong viewerId)
        : base(id, MonsterKind.MimicChest, home, homeYaw, world, isPhantom, viewerId)
    {
    }

    public override float BodyRadius => 0.5f;
    public override float BodyCenterHeight => 0.3f;

    private MimicRules Rules => world.Rules.mimic;

    /// <summary>비틀어 열기 진행도 0~1 (화면의 진행 막대에 쓴다. 공개해도 되는 값).</summary>
    public float RescueProgress => rescueProgress;

    private Vector3 Forward => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

    protected override void Think(float deltaTime)
    {
        switch (State)
        {
            case MonsterState.Grabbing:
                HoldVictim(deltaTime);
                break;
            case MonsterState.Flinch:
                if (StateTime >= Rules.flinchSeconds)
                {
                    SetState(MonsterState.Idle);
                }
                break;
            case MonsterState.Awake:
                if (StateTime >= Rules.awakeSeconds)
                {
                    SetState(MonsterState.Idle); // 다시 상자인 척 (다음 사람을 기다린다)
                }
                break;
        }
    }

    public override void OnOpenRequested(MonsterCrewMember opener)
    {
        // 상자인 척할 때만 문다. 움찔한 뒤(Flinch)에도 아직 상자인 척하는 중이라 문다 (알아챘으면 안 열면 된다).
        bool pretending = State == MonsterState.Idle || State == MonsterState.Flinch;
        if (!pretending || opener == null || !CanTarget(opener) || FlatSqrDistance(position, opener.Position) > 9f)
        {
            return;
        }
        if (DispelIfPhantom())
        {
            return;
        }
        victimId = opener.clientId;
        hasVictim = true;
        rescueProgress = 0f;
        helpersHolding.Clear();
        SetState(MonsterState.Grabbing);
        world.GrabPlayer(opener, id, position + Forward * HoldDistance);
    }

    public override void OnRescueHold(ulong helperId, bool holding)
    {
        helpersHolding.Remove(helperId);
        if (holding && State == MonsterState.Grabbing && helperId != victimId)
        {
            helpersHolding.Add(helperId);
        }
    }

    private void HoldVictim(float deltaTime)
    {
        MonsterCrewMember victim = world.Crew.Find(victimId);
        if (victim == null || !victim.IsValid || victim.IsDowned)
        {
            Release(Vector3.zero); // 나갔거나 다른 일로 쓰러졌다
            SetState(MonsterState.Awake);
            return;
        }

        // 지금 옆에서(손 닿는 거리) E를 누르고 있는 동료 수
        countedHelpers.Clear();
        for (int i = 0; i < helpersHolding.Count; i++)
        {
            MonsterCrewMember helper = world.Crew.Find(helpersHolding[i]);
            if (helper != null && CanTarget(helper)
                && FlatSqrDistance(position, helper.Position) <= Rules.rescueReach * Rules.rescueReach)
            {
                countedHelpers.Add(helper.clientId);
            }
        }
        rescueProgress = MonsterRuleMath.StepRescue(rescueProgress, countedHelpers.Count, deltaTime, Rules.rescueSeconds);

        if (rescueProgress >= 1f)
        {
            // 구했다: 구한 사람마다 기여도. 물렸던 사람은 아프지 않게 풀려난다.
            for (int i = 0; i < countedHelpers.Count; i++)
            {
                world.AddContribution(countedHelpers[i], Rules.rescueContribution);
            }
            Release(Vector3.zero);
            SetState(MonsterState.Awake);
        }
        else if (StateTime >= Rules.spitSeconds)
        {
            // 혼자였다(또는 아무도 못 도왔다): 퉤 뱉어 낸다
            Vector3 push = Forward * Rules.spitKnockback;
            push.y = 3.5f;
            Release(push);
            world.HurtPlayer(victim, kind, Rules.spitDamage, BodyCenter, HitStyle.HardLanding, Vector3.zero);
            SetState(MonsterState.Awake);
        }
    }

    private void Release(Vector3 impulse)
    {
        if (hasVictim)
        {
            world.ReleasePlayer(victimId, impulse);
        }
        hasVictim = false;
        helpersHolding.Clear();
        rescueProgress = 0f;
    }

    public override void OnStoneHit(ulong throwerId)
    {
        if (State == MonsterState.Idle)
        {
            SetState(MonsterState.Flinch); // 뚜껑이 들썩: "어? 저 상자 살아 있네"
        }
    }

    public override void OnPlayerLeft(ulong clientId)
    {
        helpersHolding.Remove(clientId);
        if (hasVictim && clientId == victimId)
        {
            hasVictim = false;
            SetState(MonsterState.Awake);
        }
    }

    /// <summary>지금 물려 있는 사람이 이 사람인지 (서버 역할이 구하기 요청을 거를 때).</summary>
    public bool IsHolding(ulong clientId) => hasVictim && victimId == clientId;
}
