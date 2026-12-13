// =============================================================================
// LootSaleTests.cs  (자동 테스트, 에디터 전용)
// 역할: "보물은 가방에 들어가고, 야영지에서 팔아야 골드가 된다" 규칙을 자동으로 확인한다.
//       서버 장부(RewardLedger)의 줍기·가방 한도·판매, 그리고 가방(InventoryData)의 보물 칸 수 규칙.
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
// =============================================================================
using NUnit.Framework;

// 다른 테스트가 "돈이 있는 상태"를 만들 때 쓰는 도우미: 보물을 줍고 바로 판다.
public static class LedgerTestHelper
{
    public static void Earn(RewardLedger ledger, int playerId, int pickupId)
    {
        ledger.TryClaimPickup(playerId, pickupId, out _);
        ledger.TrySellAllLoot(playerId, out _, out _);
    }
}

public class LootSaleTests
{
    // 보물 8개 모두 우상 조각(가방에 들어가는 보물, 값 10), 가방 칸 수는 기본 6
    private static RewardLedger CreateLedger(int playerCount = 2)
    {
        RewardRules rules = new RewardRules(10, 30, 30, 60, 10, 30, 2f);
        LootKind[] kinds = new LootKind[8];
        for (int i = 0; i < kinds.Length; i++)
        {
            kinds[i] = LootKind.IdolFragment;
        }
        return new RewardLedger(rules, playerCount, kinds, 0, 0, 1);
    }

    [Test]
    public void FieldMoney_IgnoresFullBag()
    {
        RewardRules rules = new RewardRules(10, 30, 30, 60, 10, 30, 2f);
        LootKind[] kinds = { LootKind.IdolFragment, LootKind.IdolFragment, LootKind.IdolFragment, LootKind.IdolFragment,
            LootKind.IdolFragment, LootKind.IdolFragment, LootKind.OldCoins, LootKind.ExplorerPouch };
        RewardLedger ledger = new RewardLedger(rules, 1, kinds, 0, 0, 1);
        for (int i = 0; i < 6; i++)
        {
            Assert.IsTrue(ledger.TryClaimPickup(0, i, out _));
        }
        Assert.IsTrue(ledger.TryClaimPickup(0, 6, out _), "가방이 가득이어도 떨어진 돈은 줍는다");
        Assert.IsTrue(ledger.TryClaimPickup(0, 7, out _));
        Assert.AreEqual(20, ledger.GetPocket(0));
        Assert.AreEqual(6, ledger.GetLootHeldTotal(0));
    }

    [Test]
    public void Bag_WhenFull_RefusesPickup_AndLeavesTreasureOnGround()
    {
        RewardLedger ledger = CreateLedger();
        for (int i = 0; i < 6; i++)
        {
            Assert.IsTrue(ledger.TryClaimPickup(0, i, out _));
        }
        Assert.IsFalse(ledger.TryClaimPickup(0, 6, out _), "가방이 가득이면 못 줍는다");
        Assert.IsFalse(ledger.IsPickupTaken(6), "못 주운 보물은 그대로 남는다");
        Assert.IsTrue(ledger.TryClaimPickup(1, 6, out _), "다른 사람은 주울 수 있다");
    }

    [Test]
    public void Sell_PaysOnlyThatPlayer_AndEmptiesBag()
    {
        RewardLedger ledger = CreateLedger();
        ledger.TryClaimPickup(0, 0, out _);
        ledger.TryClaimPickup(0, 1, out _);
        ledger.TryClaimPickup(1, 2, out _);

        Assert.IsTrue(ledger.TrySellAllLoot(0, out int count, out int gold));
        Assert.AreEqual(2, count);
        Assert.AreEqual(20, gold);
        Assert.AreEqual(20, ledger.GetPocket(0), "팔기 전에는 0이었다가 판 만큼 들어온다");
        Assert.AreEqual(0, ledger.GetPocket(1), "남의 주머니는 그대로");
        Assert.AreEqual(0, ledger.GetLootHeldTotal(0));
        Assert.AreEqual(1, ledger.GetLootHeldTotal(1));
        Assert.AreEqual(0, ledger.GetContribution(0), "팔기는 기여도가 아니다");
    }

    [Test]
    public void Sell_WithNothing_ChangesNothing_AndCannotBeRepeated()
    {
        RewardLedger ledger = CreateLedger();
        Assert.IsFalse(ledger.TrySellAllLoot(0, out int count, out int gold));
        Assert.AreEqual(0, count);
        Assert.AreEqual(0, gold);

        ledger.TryClaimPickup(0, 0, out _);
        Assert.AreEqual(0, ledger.GetPocket(0), "보물은 줍는 순간 골드가 아니다");
        Assert.IsTrue(ledger.TrySellAllLoot(0, out _, out _));
        Assert.IsFalse(ledger.TrySellAllLoot(0, out _, out _), "두 번 팔아도 돈이 늘지 않는다");
        Assert.AreEqual(10, ledger.GetPocket(0));
    }

    [Test]
    public void Sell_RejectsBadPlayerId()
    {
        RewardLedger ledger = CreateLedger();
        Assert.IsFalse(ledger.TrySellAllLoot(-1, out _, out _));
        Assert.IsFalse(ledger.TrySellAllLoot(9, out _, out _));
    }

    [Test]
    public void ResetPlayer_DropsUnsoldLoot()
    {
        RewardLedger ledger = CreateLedger();
        ledger.TryClaimPickup(1, 0, out _);
        ledger.ResetPlayer(1);
        Assert.AreEqual(0, ledger.GetLootHeldTotal(1), "나간 사람의 안 판 보물이 새로 온 사람에게 넘어가지 않는다");
    }

    [Test]
    public void LootKindMapping_RoundTrips()
    {
        foreach (LootKind kind in new[] { LootKind.OldCoins, LootKind.ExplorerPouch, LootKind.RoughGem, LootKind.IdolFragment })
        {
            ItemKind item = LootKindInfo.ToItemKind(kind);
            Assert.IsTrue(ItemKindInfo.IsLoot(item));
            Assert.IsTrue(LootKindInfo.TryFromItemKind(item, out LootKind back));
            Assert.AreEqual(kind, back);
        }
        Assert.IsFalse(ItemKindInfo.IsLoot(ItemKind.Stone));
        Assert.IsFalse(LootKindInfo.TryFromItemKind(ItemKind.WoodPiece, out _));
        Assert.IsTrue(LootKindInfo.PaysGoldImmediately(LootKind.OldCoins));
        Assert.IsTrue(LootKindInfo.PaysGoldImmediately(LootKind.ExplorerPouch));
        Assert.IsFalse(LootKindInfo.PaysGoldImmediately(LootKind.RoughGem));
        Assert.IsFalse(LootKindInfo.PaysGoldImmediately(LootKind.IdolFragment));
    }

    // ---------------------------------------------------------------- 가방(InventoryData)의 보물 칸

    private static InventoryData CreateBag()
    {
        return new InventoryData(new ItemRules(2, 3, 4, 6));
    }

    [Test]
    public void Bag_LootKinds_ShareOneCapacity()
    {
        InventoryData data = CreateBag();
        Assert.IsTrue(data.TryAdd(ItemKind.OldCoins, 4, out int added));
        Assert.AreEqual(4, added);
        Assert.IsTrue(data.TryAdd(ItemKind.RoughGem, 5, out added));
        Assert.AreEqual(2, added, "합쳐서 6칸까지만");
        Assert.AreEqual(6, data.GetLootTotal());
        Assert.AreEqual(0, data.GetFreeSpace(ItemKind.IdolFragment));
        Assert.IsFalse(data.TryAdd(ItemKind.IdolFragment, 1, out _));
    }

    [Test]
    public void Bag_LootDoesNotUseSuppliesSpace()
    {
        InventoryData data = CreateBag();
        data.TryAdd(ItemKind.OldCoins, 6, out _);
        Assert.AreEqual(2, data.GetFreeSpace(ItemKind.LanternOil), "보물이 가득이어도 기름 칸은 따로다");
    }

    [Test]
    public void Bag_ClearLoot_KeepsSupplies()
    {
        InventoryData data = CreateBag();
        data.TryAdd(ItemKind.LanternOil, 1, out _);
        data.TryAdd(ItemKind.RoughGem, 2, out _);
        data.TryAdd(ItemKind.IdolFragment, 1, out _);

        Assert.AreEqual(3, data.ClearLoot());
        Assert.AreEqual(0, data.GetLootTotal());
        Assert.AreEqual(1, data.GetCount(ItemKind.LanternOil));
        Assert.AreEqual(0, data.ClearLoot(), "비었으면 0");
    }
}
