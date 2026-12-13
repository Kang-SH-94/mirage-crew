// =============================================================================
// HoldPromptKeyRuleTests.cs
// 역할: 길게 누르는 행동 중 진행 고리 칸의 안내 키 고르기(HoldPromptKeyRule)를 검사한다.
// (테스트 지적: 달리다가 매듭 풀기를 하면 원 모양 진행 고리가 안 보임)
// =============================================================================
using NUnit.Framework;

public class HoldPromptKeyRuleTests
{
    [Test]
    public void ActiveKeyWins_EvenWhenShownKeyIsMissingOrOther()
    {
        Assert.AreEqual("knot", HoldPromptKeyRule.Choose("knot", null));
        Assert.AreEqual("knot", HoldPromptKeyRule.Choose("knot", "stone"));
    }

    [Test]
    public void FallsBackToShownKey_WhenActiveHasNone()
    {
        Assert.AreEqual("stone", HoldPromptKeyRule.Choose(null, "stone"));
        Assert.AreEqual("stone", HoldPromptKeyRule.Choose("", "stone"));
    }
}
