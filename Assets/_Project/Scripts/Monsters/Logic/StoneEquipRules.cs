// =============================================================================
// StoneEquipRules.cs
// 역할: 던지는 돌을 "손에 들었을 때만" 던지게 하는 규칙. 자동 테스트(StoneEquipRulesTests)가 붙어 있다.
// 붙이는 곳: 어디에도 붙이지 않는다. StoneThrower가 부른다.
//
// 왜 (2026-12-13 테스트 지적): 돌만 주우면 늘 "돌 던지기" 안내가 화면에 떠서 거슬렸다. 마인크래프트처럼 단축키 칸에서
//   돌을 골라 들었을 때만 던지고 안내도 그때만 보여 준다. 판단을 여기 모아 둬서 엔진 없이 테스트한다.
// =============================================================================
public static class StoneEquipRules
{
    /// <summary>돌을 들 수 있나: 가진 돌이 1개 이상이어야 한다.</summary>
    public static bool CanEquip(int stoneCount)
    {
        return stoneCount > 0;
    }

    /// <summary>던질 수 있나: 돌을 손에 들고 있고, 돌이 남아 있어야 한다.</summary>
    public static bool CanThrow(bool equipped, int stoneCount)
    {
        return equipped && stoneCount > 0;
    }
}
