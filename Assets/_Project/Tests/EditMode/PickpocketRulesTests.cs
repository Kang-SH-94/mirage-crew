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
        // 2026-12-13: 공짜(지역마다 1번)에서 사는 장갑으로 바뀌며 25%, 10~40으로 올렸다 (장갑 값 20보다 크게)
        PickpocketRules rules = new PickpocketRules();
        Assert.AreEqual(0, rules.StealAmount(0), "빈 주머니");
        Assert.AreEqual(6, rules.StealAmount(6), "최소보다 적으면 있는 만큼");
        Assert.AreEqual(10, rules.StealAmount(20), "25% = 5 → 최소 10");
        Assert.AreEqual(25, rules.StealAmount(100), "25%");
        Assert.AreEqual(40, rules.StealAmount(400), "최대 40");
    }

    [Test]
    public void Gloves_CannotExceedHeldLimit()
    {
        PickpocketRules rules = new PickpocketRules();
        Assert.IsTrue(rules.CanHoldMore(0, 1));
        Assert.IsTrue(rules.CanHoldMore(1, 1));
        Assert.IsFalse(rules.CanHoldMore(2, 1), "한도 2개");
        Assert.IsFalse(rules.CanHoldMore(0, 3));
        Assert.IsFalse(rules.CanHoldMore(0, 0));
    }

    [Test]
    public void Gloves_PriceBelowBestSteal()
    {
        // 장갑 값이 한 번에 훔칠 수 있는 최대보다 비싸면 아무도 사지 않는다
        RewardRules prices = new RewardRules();
        PickpocketRules rules = new PickpocketRules();
        int price = prices.GetSupplyPrice(ItemKind.PickpocketGloves);
        Assert.Greater(price, 0, "보급 상자에서 판다");
        Assert.Less(price, rules.MaxSteal);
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
