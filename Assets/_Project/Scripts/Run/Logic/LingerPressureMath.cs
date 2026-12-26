// =============================================================================
// LingerPressureMath.cs
// 역할: "한 지역에 오래 머물면 손해" 압박의 시간 계산. 지역에 들어온 뒤 몇 초가 지났는지로
//       신기루가 몇 단계 짙어졌는지, 보물이 몇 개까지 가라앉았어야 하는지를 센다.
// 붙이는 곳: 어디에도 붙이지 않는다. RegionLingerPressure가 쓴다.
//
// 왜 시간 제한이 아니라 "단계"인가 (2026-12 사용자): 벽이 밀려오는 식의 급한 압박은 추리·심리전·퍼즐 시간을 빼앗는다.
//   여기서는 아무도 죽지 않고 길도 막히지 않는다. 오래 있을수록 눈에 보이는 것을 덜 믿게 되고(가짜가 늘어남),
//   남은 보물이 줄어들 뿐이다. 그래서 "빨리 정할까, 더 확인할까"를 고르는 순간이 생긴다 (CLAUDE.md 0번).
// 자동 테스트: Tests/EditMode/LingerPressureMathTests.cs
// =============================================================================
public static class LingerPressureMath
{
    /// <summary>
    /// 신기루가 짙어진 단계. 처음 calmSeconds 동안은 0, 그 뒤 stepSeconds마다 1씩 올라 maxLevel에서 멈춘다.
    /// </summary>
    public static int DeepenLevelAt(float secondsInRegion, float calmSeconds, float stepSeconds, int maxLevel)
    {
        if (maxLevel <= 0 || secondsInRegion < calmSeconds)
        {
            return 0;
        }
        if (stepSeconds <= 0f)
        {
            return maxLevel;
        }
        int level = 1 + (int)((secondsInRegion - calmSeconds) / stepSeconds);
        return level < maxLevel ? level : maxLevel;
    }

    /// <summary>
    /// 지금까지 가라앉았어야 하는 보물 수. fadeStartSeconds에 첫 개, 그 뒤 intervalSeconds마다 하나씩, maxFades에서 멈춘다.
    /// </summary>
    public static int FadeCountAt(float secondsInRegion, float fadeStartSeconds, float intervalSeconds, int maxFades)
    {
        if (maxFades <= 0 || secondsInRegion < fadeStartSeconds)
        {
            return 0;
        }
        if (intervalSeconds <= 0f)
        {
            return maxFades;
        }
        int count = 1 + (int)((secondsInRegion - fadeStartSeconds) / intervalSeconds);
        return count < maxFades ? count : maxFades;
    }
}
