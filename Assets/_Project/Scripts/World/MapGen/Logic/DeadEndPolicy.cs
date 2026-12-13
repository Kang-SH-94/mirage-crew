// =============================================================================
// DeadEndPolicy.cs  (엔진 없는 계산)
// 역할: 던전·동굴의 막다른 길이 "이유가 있는 막다른 길"인지 가린다.
//       지역 빌더가 막다른 길을 만들 때 이유를 함께 적고(RegionDeadEnds), RegionSanityCheck가 이유 없는 곳을 센다.
//       EditMode 테스트(DeadEndPolicyTests)가 이 규칙을 지킨다.
// 붙이는 곳: 어디에도 붙이지 않는다 (static 함수).
//
// 왜 만들었나 (2026-12-13 테스트 지적: "여기는 길이 막힐 이유가 없어. 길이 막히는 이벤트가 없거나
//   내려와서 올라가는 길이 없는 경우 등 이유가 없으면 길이 막히면 안 돼"):
//   던전 입구 바닥 구멍을 무너진 돌로 메우고 사다리를 벽에 세웠더니 이유 없이 막힌 길로 읽혔다.
//   막다른 길은 (1) 끝에 보상, (2) 숨을 곳, (3) 앞선 탐험가의 분필 표시처럼 눈에 보이는 이유가 있을 때만 둔다.
// =============================================================================
using System.Collections.Generic;

public enum DeadEndReason
{
    None = 0,         // 이유 없음 (이런 막다른 길은 만들면 안 된다)
    Treasure = 1,     // 끝에 보물·상자가 있다 (가 볼 만하다)
    HidingPlace = 2,  // 숨을 곳이다 (몬스터를 피하는 쓰임)
    ChalkMarked = 3,  // 앞선 탐험가가 "막다른 길"이라고 분필로 표시했다 (의심할지 믿을지 고르게 한다)
}

public static class DeadEndPolicy
{
    /// <summary>이유가 없는 막다른 길의 이름들. 비어 있어야 한다.</summary>
    public static List<string> FindUnexplained(IList<string> names, IList<DeadEndReason> reasons)
    {
        List<string> unexplained = new List<string>();
        for (int i = 0; i < names.Count; i++)
        {
            if (i >= reasons.Count || reasons[i] == DeadEndReason.None)
            {
                unexplained.Add(names[i]);
            }
        }
        return unexplained;
    }
}
