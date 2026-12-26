// =============================================================================
// IMonsterWorld.cs
// 역할: 몬스터 두뇌(Brains)가 바깥 세상에 할 수 있는 일의 "약속 목록".
//       대원 목록 읽기, 땅 높이 찾기, 앞이 막혔는지 보기, 사람을 다치게 하기, 돈 훔치기 등.
// 붙이는 곳: 어디에도 붙이지 않는다. MonsterDirector(서버 역할)가 이 약속을 지키는(구현하는) 쪽이다.
//
// interface(인터페이스)란: "이런 함수가 있다"는 약속만 적은 목록. VBA의 Implements와 같다.
// 두뇌는 이 약속만 보고 일하므로, 효과가 내 PC로 가는지 네트워크로 가는지 몰라도 된다.
// 결과(피해, 붙잡기 등)는 서버 역할이 "알아야 하는 사람"에게만 보낸다.
// =============================================================================
using UnityEngine;

public interface IMonsterWorld
{
    MonsterRules Rules { get; }
    MonsterCrewRoster Crew { get; }

    /// <summary>지금 시각 (초). 쿨타임 계산에 쓴다.</summary>
    float Now { get; }

    /// <summary>
    /// 몬스터가 position에서 한 걸음 간 자리의 땅 높이를 찾는다. 걸어서 설 수 있는 땅만 true:
    /// 지금 높이보다 0.5m 넘게 높은 곳(벽·큰 바위 위), 50도 넘는 비탈 면, 땅이 없는 곳(낭떠러지)은 false.
    /// </summary>
    bool TryGetWalkableGround(Vector3 position, out float groundY);

    /// <summary>from에서 direction으로 distance만큼 가는 길이 벽·바위에 막히는지 (몸 반지름 radius).</summary>
    bool IsBlocked(Vector3 from, Vector3 direction, float distance, float radius);

    /// <summary>두 점 사이에 벽·바위가 없어 서로 보이는지.</summary>
    bool HasLineOfSight(Vector3 from, Vector3 to);

    /// <summary>사람을 다치게 하고 밀어낸다. impulse = 밀려나는 힘 (위 성분 포함).</summary>
    void HurtPlayer(MonsterCrewMember victim, MonsterKind attacker, int damage, Vector3 source, HitStyle style, Vector3 impulse);

    /// <summary>
    /// 그 사람 주머니에 훔칠 골드가 있는지 (서버만 안다). 빈 주머니인 사람은 여우가 노리지 않는다
    /// (테스트 지적: 골드가 없는데 자꾸 훔쳐 가는 동작과 소리가 났다).
    /// </summary>
    bool HasPocketMoney(MonsterCrewMember member);

    /// <summary>
    /// 주머니를 턴다. 얼마를 가져갈지는 서버 역할이 규칙(MonsterRuleMath.StealAmount)과 그 사람 잔액으로 정한다.
    /// 실제로 가져간 금액을 돌려준다. 금액은 털린 사람에게만 알린다.
    /// </summary>
    int StealFrom(MonsterCrewMember victim);

    /// <summary>그 사람 랜턴을 seconds초 동안 꺼뜨린다.</summary>
    void SnuffLantern(MonsterCrewMember victim, float seconds);

    /// <summary>흉내 상자가 그 사람을 붙잡는다 (holdPoint 자리에 선 채로 못 움직인다).</summary>
    void GrabPlayer(MonsterCrewMember victim, int monsterId, Vector3 holdPoint);

    /// <summary>붙잡은 사람을 놓는다. impulse = 뱉어질 때 밀려나는 힘 (구해 주면 zero).</summary>
    void ReleasePlayer(ulong victimClientId, Vector3 impulse);

    /// <summary>훔친 돈 주머니를 땅에 떨어뜨린다. 누구든 주우면 그 사람 것.</summary>
    void DropStolenMoney(Vector3 position, int amount);

    /// <summary>기여도를 준다 (여우 잡기, 동료 구하기).</summary>
    void AddContribution(ulong clientId, int points);

    /// <summary>맵에 있는 여우 굴 수 (FoxDen). 0이면 여우는 집 둘레에서 다시 나타난다.</summary>
    int FoxDenCount { get; }

    /// <summary>index번 여우 굴 입구 앞 자리.</summary>
    Vector3 GetFoxDen(int index);

    /// <summary>
    /// from에서 radius 안의 불붙은 화로(FireBrazier) 중 가장 가까운 불꽃 자리. 없으면 false.
    /// 빛먹이 무리는 이 불로 날아들어 타 버린다.
    /// </summary>
    bool TryFindLitFire(Vector3 from, float radius, out Vector3 firePosition);
}
