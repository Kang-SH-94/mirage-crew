// =============================================================================
// RewardLedgerTests.cs  (자동 테스트, 에디터 전용)
// 역할: 보상 장부(RewardLedger)의 돈 계산이 약속대로 되는지 자동으로 확인한다.
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
//
// 확인하는 것: 보석은 한 번만, 상자는 시간을 채워야 열리고 연 사람만 나눌 수 있다,
//              금고/주머니 합이 상자 금액과 같다, 유물은 캠프 안에서만 금고에 들어간다.
// =============================================================================
using NUnit.Framework;

public class RewardLedgerTests
{
    private const int PlayerA = 0;
    private const int PlayerB = 1;

    // 보석 10, 상자 30~30(테스트에서 금액을 알 수 있게 고정), 유물 60, 여는 시간 2초
    private static RewardLedger CreateLedger()
    {
        RewardRules rules = new RewardRules(10, 30, 30, 60, 2f);
        return new RewardLedger(rules, playerCount: 2, pickupCount: 3, chestCount: 2, relicCount: 1, seed: 7);
    }

    // ---------------------------------------------------------------- 보석

    [Test]
    public void Pickup_GoesToPocket_Once()
    {
        RewardLedger ledger = CreateLedger();

        Assert.IsTrue(ledger.TryClaimPickup(PlayerA, 0, out int amount));
        Assert.AreEqual(10, amount);
        Assert.AreEqual(10, ledger.GetPocket(PlayerA));
        Assert.AreEqual(0, ledger.TeamVault, "보석은 금고가 아니라 주머니로");

        Assert.IsFalse(ledger.TryClaimPickup(PlayerB, 0, out _), "이미 주운 보석은 다시 못 줍는다");
        Assert.AreEqual(0, ledger.GetPocket(PlayerB));
    }

    [Test]
    public void Pickup_InvalidIds_AreRejected()
    {
        RewardLedger ledger = CreateLedger();
        Assert.IsFalse(ledger.TryClaimPickup(PlayerA, -1, out _));
        Assert.IsFalse(ledger.TryClaimPickup(PlayerA, 99, out _));
        Assert.IsFalse(ledger.TryClaimPickup(5, 0, out _));
    }

    // ---------------------------------------------------------------- 상자

    [Test]
    public void Chest_TooFast_IsRejected()
    {
        RewardLedger ledger = CreateLedger();
        Assert.IsTrue(ledger.TryBeginChestOpen(PlayerA, 0, 10f));
        Assert.IsFalse(ledger.TryFinishChestOpen(PlayerA, 0, 10.5f, out int contents), "2초를 채우지 않았다");
        Assert.AreEqual(0, contents);
        Assert.IsTrue(ledger.TryFinishChestOpen(PlayerA, 0, 12f, out contents));
        Assert.AreEqual(30, contents);
    }

    [Test]
    public void Chest_OnlyOnePersonCanOpen()
    {
        RewardLedger ledger = CreateLedger();
        Assert.IsTrue(ledger.TryBeginChestOpen(PlayerA, 0, 0f));
        Assert.IsFalse(ledger.TryBeginChestOpen(PlayerB, 0, 0f), "남이 여는 중인 상자");
        Assert.IsFalse(ledger.TryFinishChestOpen(PlayerB, 0, 5f, out _), "시작하지 않은 사람은 끝낼 수 없다");
    }

    [Test]
    public void Chest_Cancel_LetsOthersOpen()
    {
        RewardLedger ledger = CreateLedger();
        Assert.IsTrue(ledger.TryBeginChestOpen(PlayerA, 0, 0f));
        ledger.CancelChestOpen(PlayerA, 0);
        Assert.IsTrue(ledger.IsChestClosed(0));
        Assert.IsTrue(ledger.TryBeginChestOpen(PlayerB, 0, 1f));
    }

    [Test]
    public void Chest_Split_AddsUpToContents()
    {
        RewardLedger ledger = CreateLedger();
        ledger.TryBeginChestOpen(PlayerA, 0, 0f);
        ledger.TryFinishChestOpen(PlayerA, 0, 2f, out int contents);

        Assert.IsTrue(ledger.TryConfirmChestSplit(PlayerA, 0, 12, out int pocketAmount));
        Assert.AreEqual(contents - 12, pocketAmount);
        Assert.AreEqual(12, ledger.TeamVault);
        Assert.AreEqual(12, ledger.GetContribution(PlayerA), "금고에 넣은 만큼만 기여도");
        Assert.AreEqual(contents - 12, ledger.GetPocket(PlayerA));
        Assert.IsFalse(ledger.IsChestClosed(0));
    }

    [Test]
    public void Chest_Split_RejectsBadAmountsAndOtherPlayers()
    {
        RewardLedger ledger = CreateLedger();
        ledger.TryBeginChestOpen(PlayerA, 0, 0f);
        ledger.TryFinishChestOpen(PlayerA, 0, 2f, out int contents);

        Assert.IsFalse(ledger.TryConfirmChestSplit(PlayerA, 0, contents + 1, out _), "상자보다 많이");
        Assert.IsFalse(ledger.TryConfirmChestSplit(PlayerA, 0, -1, out _), "음수");
        Assert.IsFalse(ledger.TryConfirmChestSplit(PlayerB, 0, 0, out _), "연 사람이 아님");
        Assert.AreEqual(0, ledger.TeamVault);

        Assert.IsTrue(ledger.TryConfirmChestSplit(PlayerA, 0, contents, out int pocketAmount));
        Assert.AreEqual(0, pocketAmount);
        Assert.IsFalse(ledger.TryConfirmChestSplit(PlayerA, 0, 0, out _), "두 번 나눌 수 없다");
        Assert.AreEqual(contents, ledger.TeamVault);
    }

    [Test]
    public void Chest_SameSeed_SameContents()
    {
        RewardRules rules = new RewardRules(10, 20, 80, 60, 1f);
        for (int seed = 1; seed < 30; seed++)
        {
            int a = OpenFirstChest(new RewardLedger(rules, 1, 0, 1, 0, seed));
            int b = OpenFirstChest(new RewardLedger(rules, 1, 0, 1, 0, seed));
            Assert.AreEqual(a, b, "seed " + seed);
            Assert.That(a, Is.InRange(20, 80));
        }
    }

    private static int OpenFirstChest(RewardLedger ledger)
    {
        ledger.TryBeginChestOpen(0, 0, 0f);
        ledger.TryFinishChestOpen(0, 0, 10f, out int contents);
        return contents;
    }

    // ---------------------------------------------------------------- 유물

    [Test]
    public void Relic_OnlyCarrierCanDeliver_InsideCamp()
    {
        RewardLedger ledger = CreateLedger();
        Assert.IsTrue(ledger.TryTakeRelic(PlayerA, 0));
        Assert.IsFalse(ledger.TryTakeRelic(PlayerB, 0), "이미 누가 들고 있다");

        Assert.IsFalse(ledger.TryDeliverRelic(PlayerA, 0, isInsideCamp: false, out _), "캠프 밖");
        Assert.IsFalse(ledger.TryDeliverRelic(PlayerB, 0, isInsideCamp: true, out _), "든 사람이 아님");

        Assert.IsTrue(ledger.TryDeliverRelic(PlayerA, 0, isInsideCamp: true, out int amount));
        Assert.AreEqual(60, amount);
        Assert.AreEqual(60, ledger.TeamVault);
        Assert.AreEqual(60, ledger.GetContribution(PlayerA));
        Assert.AreEqual(0, ledger.GetPocket(PlayerA), "유물은 주머니가 아니라 금고로");
        Assert.IsFalse(ledger.TryTakeRelic(PlayerB, 0), "도착한 유물은 다시 못 든다");
    }

    [Test]
    public void Relic_Released_CanBeStolenByOthers()
    {
        RewardLedger ledger = CreateLedger();
        ledger.TryTakeRelic(PlayerA, 0);
        ledger.ReleaseRelic(PlayerA, 0);
        Assert.AreEqual(RewardLedger.NoPlayer, ledger.GetRelicCarrier(0));

        Assert.IsTrue(ledger.TryTakeRelic(PlayerB, 0));
        Assert.IsTrue(ledger.TryDeliverRelic(PlayerB, 0, true, out _));
        Assert.AreEqual(0, ledger.GetContribution(PlayerA));
        Assert.AreEqual(60, ledger.GetContribution(PlayerB), "마지막에 캠프로 나른 사람이 기여도를 받는다");
    }
}
