// =============================================================================
// CorpseLootLogicTests.cs  (자동 테스트)
// 역할: "쓰러진 대원의 배낭 뒤지기" 규칙을 지킨다: 시체 도구 개수표(CorpseBag), 뒤지기 규칙(CorpseSearchRules),
//       보물 옮기기(RewardLedger.TryMoveLoot, 가져가는 사람의 가방 한도).
// =============================================================================
using NUnit.Framework;

public class CorpseLootLogicTests
{
    private static int[] Counts(int oil, int stone, int gloves, int gem)
    {
        int[] counts = new int[ItemKindInfo.Count];
        counts[(int)ItemKind.LanternOil] = oil;
        counts[(int)ItemKind.Stone] = stone;
        counts[(int)ItemKind.PickpocketGloves] = gloves;
        counts[(int)ItemKind.RoughGem] = gem;
        return counts;
    }

    [Test]
    public void Bag_KeepsOnlyTools()
    {
        CorpseBag bag = new CorpseBag(Counts(2, 3, 2, 1));
        Assert.AreEqual(2, bag.GetCount(ItemKind.LanternOil));
        Assert.AreEqual(3, bag.GetCount(ItemKind.Stone));
        Assert.AreEqual(0, bag.GetCount(ItemKind.PickpocketGloves), "장갑은 시체에 남지 않는다 (장갑 수는 방장이 센다)");
        Assert.AreEqual(0, bag.GetCount(ItemKind.RoughGem), "보물은 서버 장부가 센다. 시체 도구표에는 없다");
    }

    [Test]
    public void Bag_TakeIsLimitedByFreeSpaceAndStock()
    {
        CorpseBag bag = new CorpseBag(Counts(0, 3, 0, 0));
        Assert.AreEqual(2, bag.Take(ItemKind.Stone, 2), "가방에 2칸만 남았으면 2개만");
        Assert.AreEqual(1, bag.GetCount(ItemKind.Stone));
        Assert.AreEqual(1, bag.Take(ItemKind.Stone, 5), "남은 것보다 많이 못 가져간다");
        Assert.AreEqual(0, bag.Take(ItemKind.Stone, 5), "이미 비었다");
        Assert.AreEqual(0, bag.Take(ItemKind.Stone, 0), "자리가 없으면 0");
        Assert.IsTrue(bag.IsEmpty);
    }

    [Test]
    public void Bag_InvalidInputIsSafe()
    {
        CorpseBag bag = new CorpseBag(null);
        Assert.IsTrue(bag.IsEmpty);
        Assert.AreEqual(0, bag.Take(ItemKind.None, 3));
        Assert.AreEqual(0, bag.GetCount((ItemKind)99));
    }

    [Test]
    public void Rules_ReachUsesFlatDistanceAndSlack()
    {
        CorpseSearchRules rules = new CorpseSearchRules();
        Assert.IsTrue(rules.IsInReach(1.5f, 1.5f));
        Assert.IsFalse(rules.IsInReach(2f, 1.5f));
        Assert.IsTrue(rules.IsInReach(2f, 1.5f, 0.8f), "방장은 네트워크 오차만큼 봐준다");
    }

    [Test]
    public void Rules_SearchTakesAboutThreeSeconds()
    {
        // 2026-12-13 사용자: "시간만 더 늘리고" → 기본 3초
        Assert.AreEqual(3f, new CorpseSearchRules().SearchSeconds, 0.001f);
    }

    [Test]
    public void Rules_LootableKinds()
    {
        Assert.IsTrue(CorpseSearchRules.IsLootableKind(ItemKind.Bandage));
        Assert.IsTrue(CorpseSearchRules.IsLootableKind(ItemKind.RoughGem));
        Assert.IsFalse(CorpseSearchRules.IsLootableKind(ItemKind.PickpocketGloves));
        Assert.IsFalse(CorpseSearchRules.IsLootableKind(ItemKind.RelicMask));
        Assert.IsFalse(CorpseSearchRules.IsLootableKind(ItemKind.None));
    }

    private static RewardLedger CreateLedger()
    {
        RewardRules rules = new RewardRules(10, 30, 30, 60, 10, 30, 2f);
        LootKind[] kinds = { LootKind.RoughGem, LootKind.RoughGem, LootKind.RoughGem, LootKind.RoughGem,
            LootKind.RoughGem, LootKind.RoughGem, LootKind.RoughGem, LootKind.RoughGem };
        return new RewardLedger(rules, 2, kinds, 0, 0, 1);
    }

    [Test]
    public void MoveLoot_MovesOneAndKeepsMoney()
    {
        RewardLedger ledger = CreateLedger();
        ledger.TryClaimPickup(0, 0, out _);
        Assert.IsTrue(ledger.TryMoveLoot(0, 1, LootKind.RoughGem));
        Assert.AreEqual(0, ledger.GetLootHeld(0, LootKind.RoughGem));
        Assert.AreEqual(1, ledger.GetLootHeld(1, LootKind.RoughGem));
        Assert.AreEqual(0, ledger.GetPocket(1), "보물을 옮겨도 돈은 생기지 않는다 (팔아야 돈이 된다)");
        Assert.IsFalse(ledger.TryMoveLoot(0, 1, LootKind.RoughGem), "더 없다");
    }

    [Test]
    public void MoveLoot_RespectsTakerBagLimit()
    {
        RewardLedger ledger = CreateLedger();
        for (int i = 0; i < 7; i++)
        {
            ledger.TryClaimPickup(1, i, out _); // 가져가는 사람(1)이 먼저 가방을 가득 채운다 (한도 6)
        }
        ledger.TryClaimPickup(0, 7, out _);
        Assert.IsFalse(ledger.TryMoveLoot(0, 1, LootKind.RoughGem), "가방이 가득이면 못 가져간다");
        Assert.AreEqual(1, ledger.GetLootHeld(0, LootKind.RoughGem), "실패하면 시체의 보물은 그대로");
    }

    [Test]
    public void MoveLoot_RejectsSelfAndBadIds()
    {
        RewardLedger ledger = CreateLedger();
        ledger.TryClaimPickup(0, 0, out _);
        Assert.IsFalse(ledger.TryMoveLoot(0, 0, LootKind.RoughGem), "자기 자신 것은 옮기지 않는다");
        Assert.IsFalse(ledger.TryMoveLoot(0, 5, LootKind.RoughGem), "없는 사람");
        Assert.IsFalse(ledger.TryMoveLoot(-1, 1, LootKind.RoughGem));
    }
}
