// =============================================================================
// CampRevealDecision.cs
// 역할: 야영지 지도 탁자에서 "지나온 길의 가짜 하나 알려 주기"를 해도 되는지, 무엇을 알려 줄지 정한다. 순수 계산이다.
// 붙이는 곳: 붙이지 않는다. HallucinationAuthority(서버 역할)가 부른다. 자동 테스트(CampRevealDecisionTests)가 확인한다.
//
// 규칙:
//   - 한 사람이 한 지역에 한 번만 쓴다. 이미 썼으면 AlreadyUsed.
//   - 알려 줄 가짜(신기루)가 하나도 남아 있지 않으면 NothingFound. 이때도 "썼다"로 친다.
//     (안 그러면 "없다"는 답을 반복해서 받아 보며 내가 환각에 걸렸는지 알아낼 수 있다)
//   - 가짜가 여럿이면 무작위 하나. 번호는 호출한 쪽이 뽑아서 넘긴다 (테스트에서 값을 고정할 수 있게).
// =============================================================================

public enum CampRevealOutcome
{
    AlreadyUsed = 0,  // 이 지역에서는 이미 썼다
    NothingFound = 1, // 비교해 봤지만 다른 곳이 없었다
    Revealed = 2,     // 가짜 하나를 알았다
}

public static class CampRevealDecision
{
    /// <summary>
    /// alreadyUsed: 이 지역에서 이미 썼는지, phantomCount: 남은 가짜 개수, randomValue: 0 이상의 아무 정수.
    /// Revealed이면 pickedIndex(0 ~ phantomCount-1)번째 가짜를 알려 주면 된다.
    /// </summary>
    public static CampRevealOutcome Decide(bool alreadyUsed, int phantomCount, int randomValue, out int pickedIndex)
    {
        pickedIndex = -1;
        if (alreadyUsed)
        {
            return CampRevealOutcome.AlreadyUsed;
        }
        if (phantomCount <= 0)
        {
            return CampRevealOutcome.NothingFound;
        }
        // 음수가 와도 안전하게 0 이상으로 맞춘다
        int positive = randomValue < 0 ? -(randomValue + 1) : randomValue;
        pickedIndex = positive % phantomCount;
        return CampRevealOutcome.Revealed;
    }
}
