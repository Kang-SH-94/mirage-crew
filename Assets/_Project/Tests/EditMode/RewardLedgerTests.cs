// =============================================================================
// RewardLedgerTests.cs  (자동 테스트, 에디터 전용)
// 역할: 보상 장부(RewardLedger)의 돈·기여도 계산이 약속대로 되는지 자동으로 확인한다.
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
//
// 확인하는 것: 보물은 종류별 금액으로 한 번만, 상자는 시간을 채워야 열리고 연 사람 주머니로만 간다,
//              유물은 캠프 안에서만 돈과 기여도가 된다, 판 끝 순위가 기여도 → 돈 순서로 매겨진다.
// =============================================================================
using NUnit.Framework;

public class RewardLedgerTests
{
    private const int PlayerA = 0;
    private const int PlayerB = 1;

    // 보물 10(모든 종류), 상자 30~30(금액을 알 수 있게 고정), 유물 60, 상자 기여도 10, 유물 기여도 30, 여는 시간 2초
    private static RewardLedger CreateLedger()
    {
        RewardRules rules = new RewardRules(10, 30, 30, 60, 10, 30, 2f);
        return new RewardLedger(rules, playerCount: 2, pickupKinds: new LootKind[3], chestCount: 2, relicCount: 1, seed: 7);
    }

    // ---------------------------------------------------------------- 줍는 보물

    [Test]
    public void FieldMoney_GoesStraightToPocket_Once()
    {
        RewardLedger ledger = CreateLedger(); // 보물 종류가 모두 옛 동전 = 떨어진 돈

        Assert.IsTrue(ledger.TryClaimPickup(PlayerA, 0, out LootKind kind));
        Assert.AreEqual(LootKind.OldCoins, kind);
        Assert.AreEqual(10, ledger.GetPocket(PlayerA), "떨어진 돈은 줍는 순간 골드가 된다");
        Assert.AreEqual(0, ledger.GetLootHeldTotal(PlayerA), "가방 자리를 쓰지 않는다");
        Assert.AreEqual(0, ledger.GetContribution(PlayerA), "줍기는 기여도가 아니다");

        Assert.IsFalse(ledger.TryClaimPickup(PlayerB, 0, out _), "이미 주운 것은 다시 못 줍는다");
        Assert.AreEqual(0, ledger.GetPocket(PlayerB));
    }

    [Test]
    public void SellOne_SellsOnlyThatKind_AndPaysItsValue()
    {
        RewardRules rules = new RewardRules();
        LootKind[] kinds = { LootKind.RoughGem, LootKind.RoughGem, LootKind.IdolFragment };
        RewardLedger ledger = new RewardLedger(rules, 2, kinds, 0, 0, 1);
        for (int i = 0; i < kinds.Length; i++)
        {
            Assert.IsTrue(ledger.TryClaimPickup(PlayerA, i, out _));
        }

        Assert.IsTrue(ledger.TrySellOneLoot(PlayerA, LootKind.RoughGem, out int gold));
        Assert.AreEqual(rules.GetLootValue(LootKind.RoughGem), gold);
        Assert.AreEqual(gold, ledger.GetPocket(PlayerA), "판 값은 판 사람 주머니로만");
        Assert.AreEqual(1, ledger.GetLootHeld(PlayerA, LootKind.RoughGem), "원석은 하나만 줄어든다");
        Assert.AreEqual(1, ledger.GetLootHeld(PlayerA, LootKind.IdolFragment), "다른 종류는 그대로");
        Assert.AreEqual(0, ledger.GetPocket(PlayerB));
    }

    [Test]
    public void SellOne_WithoutThatKind_ChangesNothing()
    {
        RewardRules rules = new RewardRules();
        RewardLedger ledger = new RewardLedger(rules, 2, new[] { LootKind.RoughGem }, 0, 0, 1);
        Assert.IsTrue(ledger.TryClaimPickup(PlayerA, 0, out _));

        // 가방에 없는 종류를 팔겠다는 요청 (이상한 클라이언트) → 거절, 돈 그대로
        Assert.IsFalse(ledger.TrySellOneLoot(PlayerA, LootKind.IdolFragment, out int gold));
        Assert.AreEqual(0, gold);
        Assert.AreEqual(0, ledger.GetPocket(PlayerA));
        // 남의 보물은 팔 수 없다
        Assert.IsFalse(ledger.TrySellOneLoot(PlayerB, LootKind.RoughGem, out _));
        Assert.AreEqual(1, ledger.GetLootHeld(PlayerA, LootKind.RoughGem));
    }

    [Test]
    public void Treasure_GoesToBag_AndPaysOnlyWhenSold()
    {
        RewardRules rules = new RewardRules();   // 기본값: 동전 8, 주머니 15, 원석 22, 우상 조각 35
        LootKind[] kinds = { LootKind.OldCoins, LootKind.ExplorerPouch, LootKind.RoughGem, LootKind.IdolFragment };
        RewardLedger ledger = new RewardLedger(rules, 1, kinds, 0, 0, 1);

        for (int i = 0; i < kinds.Length; i++)
        {
            Assert.IsTrue(ledger.TryClaimPickup(0, i, out _));
        }
        int moneyNow = rules.GetLootValue(LootKind.OldCoins) + rules.GetLootValue(LootKind.ExplorerPouch);
        Assert.AreEqual(moneyNow, ledger.GetPocket(0), "동전과 주머니만 바로 골드");
        Assert.AreEqual(2, ledger.GetLootHeldTotal(0), "원석과 우상 조각은 가방에");

        Assert.IsTrue(ledger.TrySellAllLoot(0, out int soldCount, out int gold));
        Assert.AreEqual(2, soldCount);
        Assert.AreEqual(rules.GetLootValue(LootKind.RoughGem) + rules.GetLootValue(LootKind.IdolFragment), gold);
        Assert.AreEqual(moneyNow + gold, ledger.GetPocket(0));
        Assert.Less(rules.GetLootValue(LootKind.RoughGem), rules.GetLootValue(LootKind.IdolFragment), "원석이 우상 조각보다 싸다");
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
        Assert.AreEqual(0, ledger.GetPocket(PlayerA));
        Assert.IsTrue(ledger.TryFinishChestOpen(PlayerA, 0, 12f, out contents));
        Assert.AreEqual(30, contents);
    }

    [Test]
    public void Chest_GoesToOpenersPocket_WithContribution()
    {
        RewardLedger ledger = CreateLedger();
        ledger.TryBeginChestOpen(PlayerA, 0, 0f);
        Assert.IsTrue(ledger.TryFinishChestOpen(PlayerA, 0, 2f, out int contents));

        Assert.AreEqual(contents, ledger.GetPocket(PlayerA), "상자 금액은 전부 연 사람 주머니로");
        Assert.AreEqual(10, ledger.GetContribution(PlayerA));
        Assert.AreEqual(0, ledger.GetPocket(PlayerB));
        Assert.IsFalse(ledger.IsChestClosed(0));
        Assert.IsFalse(ledger.TryBeginChestOpen(PlayerB, 0, 3f), "빈 상자는 다시 못 연다");
        Assert.IsFalse(ledger.TryFinishChestOpen(PlayerA, 0, 9f, out _), "두 번 받을 수 없다");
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
    public void Chest_SameSeed_SameContents()
    {
        RewardRules rules = new RewardRules(10, 20, 80, 60, 10, 30, 1f);
        for (int seed = 1; seed < 30; seed++)
        {
            int a = OpenFirstChest(new RewardLedger(rules, 1, new LootKind[0], 1, 0, seed));
            int b = OpenFirstChest(new RewardLedger(rules, 1, new LootKind[0], 1, 0, seed));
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
        Assert.AreEqual(60, ledger.GetPocket(PlayerA), "유물 값은 나른 사람 주머니로");
        Assert.AreEqual(30, ledger.GetContribution(PlayerA));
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
        Assert.AreEqual(0, ledger.GetPocket(PlayerA));
        Assert.AreEqual(30, ledger.GetContribution(PlayerB), "마지막에 캠프로 나른 사람이 받는다");
    }

    // ---------------------------------------------------------------- 판 끝 순위

    [Test]
    public void Ranking_ContributionFirst_ThenMoney()
    {
        RewardRules rules = new RewardRules(10, 30, 30, 60, 10, 30, 1f);
        RewardLedger ledger = new RewardLedger(rules, playerCount: 3, pickupKinds: new LootKind[5], chestCount: 0, relicCount: 0, seed: 1);

        // 0번: 기여도 5, 돈 0 / 1번: 기여도 5, 돈 20 / 2번: 기여도 0, 돈 30
        ledger.AddContribution(0, 5);
        ledger.AddContribution(1, 5);
        LedgerTestHelper.Earn(ledger, 1, 0);
        LedgerTestHelper.Earn(ledger, 1, 1);
        LedgerTestHelper.Earn(ledger, 2, 2);
        LedgerTestHelper.Earn(ledger, 2, 3);
        LedgerTestHelper.Earn(ledger, 2, 4);

        int[] ranking = new int[3];
        ledger.FillRanking(ranking);
        CollectionAssert.AreEqual(new[] { 1, 0, 2 }, ranking, "기여도가 같으면 돈이 많은 쪽이 위");
    }

    [Test]
    public void AddContribution_IgnoresBadInput()
    {
        RewardLedger ledger = CreateLedger();
        ledger.AddContribution(PlayerA, -5);
        ledger.AddContribution(9, 5);
        Assert.AreEqual(0, ledger.GetContribution(PlayerA));
    }

    // ---------------------------------------------------------------- 멀티용 기능

    [Test]
    public void Ranking_OnlyActivePlayers()
    {
        RewardRules rules = new RewardRules(10, 30, 30, 60, 10, 30, 1f);
        RewardLedger ledger = new RewardLedger(rules, playerCount: 4, pickupKinds: new LootKind[2], chestCount: 0, relicCount: 0, seed: 1);
        LedgerTestHelper.Earn(ledger, 3, 0);
        LedgerTestHelper.Earn(ledger, 3, 1);

        int[] ranking = new int[4];
        bool[] active = { true, false, false, true };
        int count = ledger.FillRanking(ranking, active);

        Assert.AreEqual(2, count, "방에 있는 사람만 센다");
        Assert.AreEqual(3, ranking[0]);
        Assert.AreEqual(0, ranking[1]);
    }

    [Test]
    public void LeavingPlayer_ReleasesRelicsAndChests()
    {
        RewardLedger ledger = CreateLedger();
        Assert.IsTrue(ledger.TryTakeRelic(PlayerB, 0));
        Assert.IsTrue(ledger.TryBeginChestOpen(PlayerB, 1, 0f));

        int[] released = new int[4];
        Assert.AreEqual(1, ledger.ReleaseAllRelicsOf(PlayerB, released));
        Assert.AreEqual(0, released[0]);
        ledger.CancelAllChestsOf(PlayerB);

        Assert.IsTrue(ledger.TryTakeRelic(PlayerA, 0), "나간 사람이 들던 유물은 다른 사람이 들 수 있다");
        Assert.IsTrue(ledger.IsChestClosed(1), "나간 사람이 열던 상자는 다시 닫힌다");
    }

    [Test]
    public void ChestEmptied_IsReported()
    {
        RewardLedger ledger = CreateLedger();
        Assert.IsFalse(ledger.IsChestEmptied(0));
        ledger.TryBeginChestOpen(PlayerA, 0, 0f);
        ledger.TryFinishChestOpen(PlayerA, 0, 2f, out _);
        Assert.IsTrue(ledger.IsChestEmptied(0));
    }

    [Test]
    public void ResetPlayer_ClearsMoneyAndContribution()
    {
        RewardLedger ledger = CreateLedger();
        LedgerTestHelper.Earn(ledger, PlayerB, 0);
        ledger.AddContribution(PlayerB, 5);
        ledger.ResetPlayer(PlayerB);
        Assert.AreEqual(0, ledger.GetPocket(PlayerB), "새로 들어온 사람은 앞사람 돈을 물려받지 않는다");
        Assert.AreEqual(0, ledger.GetContribution(PlayerB));
    }

    // ---------------------------------------------------------------- 칸 번호 나누기 (RewardPlayerSlots)

    [Test]
    public void Slots_LocalIsZero_RemoteGetsLowestFree()
    {
        RewardPlayerSlots slots = new RewardPlayerSlots(3, localClientId: 0);
        Assert.AreEqual(0, slots.FindSlot(0));

        Assert.AreEqual(1, slots.AssignSlot(5, out bool isNew));
        Assert.IsTrue(isNew);
        Assert.AreEqual(1, slots.AssignSlot(5, out isNew), "같은 사람은 같은 칸");
        Assert.IsFalse(isNew);
        Assert.AreEqual(2, slots.AssignSlot(9, out _));
        Assert.AreEqual(RewardPlayerSlots.NoSlot, slots.AssignSlot(11, out _), "꽉 차면 칸이 없다");

        Assert.AreEqual(1, slots.Release(5));
        Assert.AreEqual(1, slots.AssignSlot(11, out isNew), "빈 칸을 다시 쓴다");
        Assert.IsTrue(isNew);
    }

    [Test]
    public void Slots_LocalCannotBeReleased()
    {
        RewardPlayerSlots slots = new RewardPlayerSlots(4, localClientId: 0);
        slots.AssignSlot(3, out _);
        Assert.AreEqual(RewardPlayerSlots.NoSlot, slots.Release(0));
        slots.ReleaseAllRemote();
        Assert.IsTrue(slots.IsActive(0));
        Assert.IsFalse(slots.IsActive(1));
    }

    // ---------------------------------------------------------------- 몬스터: 여우에게 털림, 돈 주머니 줍기

    [Test]
    public void TakeFromPocket_NeverGoesNegative()
    {
        RewardLedger ledger = CreateLedger();
        ledger.TryClaimPickup(PlayerA, 0, out _); // 주머니 10

        Assert.AreEqual(4, ledger.TakeFromPocket(PlayerA, 4));
        Assert.AreEqual(6, ledger.GetPocket(PlayerA));
        Assert.AreEqual(6, ledger.TakeFromPocket(PlayerA, 50), "있는 만큼만 가져간다");
        Assert.AreEqual(0, ledger.GetPocket(PlayerA));
        Assert.AreEqual(0, ledger.TakeFromPocket(PlayerA, 5), "빈 주머니에서는 0");
        Assert.AreEqual(0, ledger.TakeFromPocket(PlayerB, -3), "음수 요청은 무시");
    }

    [Test]
    public void AddToPocket_GoesOnlyToThatPlayer()
    {
        RewardLedger ledger = CreateLedger();
        ledger.AddToPocket(PlayerB, 12);
        ledger.AddToPocket(PlayerB, 0);
        ledger.AddToPocket(PlayerB, -5);
        Assert.AreEqual(12, ledger.GetPocket(PlayerB));
        Assert.AreEqual(0, ledger.GetPocket(PlayerA));
        Assert.AreEqual(0, ledger.GetContribution(PlayerB), "주운 돈은 기여도가 아니다");
    }
}
