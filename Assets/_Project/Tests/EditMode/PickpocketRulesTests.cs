// =============================================================================
// PickpocketRulesTests.cs
// 역할: 방해 행동 "몰래 주머니 뒤지기" 규칙(PickpocketRules)이 바뀌지 않게 지키는 테스트.
// =============================================================================
using NUnit.Framework;

public class PickpocketRulesTests
{
    [Test]
    public void Behind_OnlyFromBack()
    {
        PickpocketRules rules = new PickpocketRules();
        // 상대는 +z를 본다
        Assert.IsTrue(rules.IsBehind(0f, 1f, 0f, -1f), "바로 뒤");
        Assert.IsTrue(rules.IsBehind(0f, 1f, 0.6f, -1f), "비스듬한 뒤 (약 149도)");
        Assert.IsFalse(rules.IsBehind(0f, 1f, 1f, 0f), "옆 (90도)");
        Assert.IsFalse(rules.IsBehind(0f, 1f, 0f, 1f), "정면");
        Assert.IsFalse(rules.IsBehind(0f, 1f, 0f, 0f), "같은 자리");
    }

    [Test]
    public void Reach_UsesFlatDistance()
    {
        PickpocketRules rules = new PickpocketRules();
        Assert.IsTrue(rules.IsInReach(1.5f, 1.5f));
        Assert.IsFalse(rules.IsInReach(2f, 1.5f));
    }

    [Test]
    public void StealAmount_ClampsToRange()
    {
        PickpocketRules rules = new PickpocketRules();
        Assert.AreEqual(0, rules.StealAmount(0), "빈 주머니");
        Assert.AreEqual(3, rules.StealAmount(3), "최소보다 적으면 있는 만큼");
        Assert.AreEqual(5, rules.StealAmount(10), "20% = 2 → 최소 5");
        Assert.AreEqual(12, rules.StealAmount(60), "20%");
        Assert.AreEqual(25, rules.StealAmount(400), "최대 25");
    }

    [Test]
    public void ServerSlack_AllowsJustTurned()
    {
        PickpocketRules rules = new PickpocketRules();
        // 약 104도: 화면 기준(110도)으로는 옆이지만, 방장이 20도 봐주면 뒤로 친다
        Assert.IsFalse(rules.IsBehind(0f, 1f, 1f, -0.25f));
        Assert.IsTrue(rules.IsBehind(0f, 1f, 1f, -0.25f, 20f));
        Assert.IsTrue(rules.IsInReach(2f, 1.5f, 0.6f));
    }
}
