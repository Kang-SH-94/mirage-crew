// =============================================================================
// CampRevealDecisionTests.cs  (자동 테스트, 에디터 전용)
// 역할: 야영지 지도 탁자의 판정(CampRevealDecision)이 약속대로 되는지 자동으로 확인한다.
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
//
// 확인하는 것: 한 지역에 한 번만 알려 주고, 가짜가 없어도 그 한 번을 쓴 것으로 치고(환각 여부가 새지 않게),
//              가짜가 여럿이면 번호가 범위 안에서 고르게 뽑힌다.
// =============================================================================
using NUnit.Framework;

public class CampRevealDecisionTests
{
    [Test]
    public void FirstUse_WithPhantoms_Reveals()
    {
        CampRevealOutcome outcome = CampRevealDecision.Decide(false, 3, 7, out int picked);
        Assert.AreEqual(CampRevealOutcome.Revealed, outcome);
        Assert.AreEqual(1, picked, "7 % 3 = 1");
    }

    [Test]
    public void AlreadyUsed_IsRefused_EvenWithPhantoms()
    {
        CampRevealOutcome outcome = CampRevealDecision.Decide(true, 3, 7, out int picked);
        Assert.AreEqual(CampRevealOutcome.AlreadyUsed, outcome);
        Assert.AreEqual(-1, picked);
    }

    [Test]
    public void NoPhantoms_GivesNothingFound_NotAlreadyUsed()
    {
        // 가짜가 없는 사람도 처음에는 NothingFound를 받는다 (그 호출이 "한 번 쓰기"가 된다는 것은 서버 역할이 처리)
        CampRevealOutcome outcome = CampRevealDecision.Decide(false, 0, 5, out int picked);
        Assert.AreEqual(CampRevealOutcome.NothingFound, outcome);
        Assert.AreEqual(-1, picked);
    }

    [Test]
    public void PickedIndex_StaysInRange_ForAnyRandomValue()
    {
        int[] values = { 0, 1, 2, 99, int.MaxValue, -1, -2, -100, int.MinValue };
        for (int count = 1; count <= 8; count++)
        {
            for (int i = 0; i < values.Length; i++)
            {
                CampRevealDecision.Decide(false, count, values[i], out int picked);
                Assert.GreaterOrEqual(picked, 0, "count=" + count + " value=" + values[i]);
                Assert.Less(picked, count, "count=" + count + " value=" + values[i]);
            }
        }
    }

    [Test]
    public void Picks_CoverEveryPhantom()
    {
        bool[] seen = new bool[4];
        for (int value = 0; value < 40; value++)
        {
            CampRevealDecision.Decide(false, 4, value, out int picked);
            seen[picked] = true;
        }
        Assert.IsTrue(seen[0] && seen[1] && seen[2] && seen[3], "모든 가짜가 뽑힐 수 있다");
    }
}
