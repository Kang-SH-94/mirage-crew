// =============================================================================
// CaveBranchEnd.cs  (엔진 없는 계산)
// 역할: 동굴 곁굴(막다른 길) 끝에 무엇이 있을지 씨앗으로 고른다.
//       CaveRegionBuilder가 부르고, EditMode 테스트(CaveBranchEndTests)가 "대부분은 무언가 있고, 가끔 빈 막다른 길"을 지킨다.
// 붙이는 곳: 어디에도 붙이지 않는다 (static 함수).
//
// 왜 만들었나 (2026-12-13 사용자: "굴의 끝에는 뭔가 있을 때가 많았으면 좋겠어, 무조건 있지는 않아도 돼"):
//   끝이 늘 보물이면 "곁굴 끝 = 보물"로 외워 버려 고를 맛이 없다. 가끔 빈 끝이 있어야
//   "저 길, 가 볼까?" 하는 의심이 생긴다 (CLAUDE.md 0번: 확인할지 믿을지 고르는 순간).
//   빈 끝에서도 함정은 놓일 수 있다: 아무것도 지키지 않는 함정이 가장 얄밉다.
// =============================================================================
using System;

public enum CaveBranchEndKind
{
    Empty = 0,          // 아무것도 없는 막다른 길
    RoughGem = 1,       // 원석 결정 다발
    CoinsRemains = 2,   // 먼저 왔다 쓰러진 탐험가의 흩어진 배낭과 옛 동전
    PouchRemains = 3,   // 흩어진 소지품 사이의 가죽 주머니
}

public static class CaveBranchEnd
{
    /// <summary>빈 끝이 나올 확률 (0~1). 나머지는 종류별로 고르게 나눈다.</summary>
    public const double EmptyChance = 0.2;

    /// <summary>씨앗과 곁굴 번호로 끝 내용물을 고른다. 같은 값이면 항상 같은 결과 (버그 재현용).</summary>
    public static CaveBranchEndKind Pick(int seed, int branchIndex)
    {
        // 간단한 정수 섞기 (string.GetHashCode는 PC마다 달라서 쓰지 않는다)
        unchecked
        {
            uint h = (uint)seed * 2654435761u + (uint)(branchIndex + 1) * 40503u;
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            double roll = (h % 10000u) / 10000.0;
            if (roll < EmptyChance)
            {
                return CaveBranchEndKind.Empty;
            }
            double rest = (roll - EmptyChance) / (1.0 - EmptyChance); // 0~1로 다시 펼친다
            if (rest < 1.0 / 3.0) return CaveBranchEndKind.RoughGem;
            if (rest < 2.0 / 3.0) return CaveBranchEndKind.CoinsRemains;
            return CaveBranchEndKind.PouchRemains;
        }
    }
}
