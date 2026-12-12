// =============================================================================
// SupplyPurchaseTests.cs  (자동 테스트, 에디터 전용)
// 역할: 야영지 보급 상자의 돈 규칙을 자동으로 확인한다. 값표(RewardRules.GetSupplyPrice)와 주머니에서 돈 쓰기(RewardLedger.TrySpend).
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
//
// 확인하는 것: 파는 물건만 값이 있고(나무 조각은 안 판다), 잔액이 모자라면 한 푼도 빠지지 않고,
//              쓰면 그 사람 주머니만 줄어들며, 기여도(행동 점수)는 오르지 않는다.
// =============================================================================
using NUnit.Framework;

public class SupplyPurchaseTests
{
    private static RewardLedger CreateLedger()
    {
        RewardRules rules = new RewardRules(10, 30, 30, 60, 10, 30, 2f);
        return new RewardLedger(rules, playerCount: 2, pickupKinds: new LootKind[3], chestCount: 0, relicCount: 0, seed: 1);
    }

    [Test]
    public void Prices_OnlyForSoldItems()
    {
        RewardRules rules = new RewardRules();
        Assert.Greater(rules.GetSupplyPrice(ItemKind.LanternOil), 0);
        Assert.Greater(rules.GetSupplyPrice(ItemKind.Stone), 0);
        Assert.AreEqual(0, rules.GetSupplyPrice(ItemKind.WoodPiece), "나무 조각은 팔지 않는다");
        Assert.AreEqual(0, rules.GetSupplyPrice(ItemKind.None));
        Assert.AreEqual(0, rules.GetSupplyPrice((ItemKind)99));
    }

    [Test]
    public void Spend_TakesFromThatPlayerOnly()
    {
        RewardLedger ledger = CreateLedger();
        LedgerTestHelper.Earn(ledger, 0, 0); // 0번 +10
        LedgerTestHelper.Earn(ledger, 1, 1); // 1번 +10

        Assert.IsTrue(ledger.TrySpend(0, 4));
        Assert.AreEqual(6, ledger.GetPocket(0));
        Assert.AreEqual(10, ledger.GetPocket(1), "남의 주머니는 그대로");
    }

    [Test]
    public void Spend_WithTooLittleMoney_TakesNothing()
    {
        RewardLedger ledger = CreateLedger();
        LedgerTestHelper.Earn(ledger, 0, 0); // 10

        Assert.IsFalse(ledger.TrySpend(0, 11));
        Assert.AreEqual(10, ledger.GetPocket(0), "모자라면 한 푼도 빠지지 않는다");
        Assert.IsTrue(ledger.TrySpend(0, 10), "딱 맞으면 쓸 수 있다");
        Assert.AreEqual(0, ledger.GetPocket(0));
        Assert.IsFalse(ledger.TrySpend(0, 1), "잔액이 음수가 되지 않는다");
    }

    [Test]
    public void Spend_RejectsBadInput()
    {
        RewardLedger ledger = CreateLedger();
        LedgerTestHelper.Earn(ledger, 0, 0);

        Assert.IsFalse(ledger.TrySpend(0, 0));
        Assert.IsFalse(ledger.TrySpend(0, -5), "음수로 돈을 늘리는 일은 없다");
        Assert.IsFalse(ledger.TrySpend(-1, 1));
        Assert.IsFalse(ledger.TrySpend(2, 1), "없는 사람 번호");
        Assert.AreEqual(10, ledger.GetPocket(0));
    }

    [Test]
    public void Spend_DoesNotChangeContribution()
    {
        RewardLedger ledger = CreateLedger();
        LedgerTestHelper.Earn(ledger, 0, 0);
        ledger.AddContribution(0, 5);

        ledger.TrySpend(0, 3);
        Assert.AreEqual(5, ledger.GetContribution(0), "돈을 쓰는 것은 행동 점수가 아니다");
    }
}
