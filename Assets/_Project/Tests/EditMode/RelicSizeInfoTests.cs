// =============================================================================
// RelicSizeInfoTests.cs  (자동 테스트, 에디터 전용)
// 역할: 작은 유물은 가방에 들어가고 큰 유물은 안 들어간다는 약속, 가방 칸 계산이 맞는지 확인한다.
// 실행: Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
// =============================================================================
using NUnit.Framework;

public class RelicSizeInfoTests
{
    [Test]
    public void SmallRelics_HaveBagItem_BigRelicsDoNot()
    {
        foreach (RelicKind kind in System.Enum.GetValues(typeof(RelicKind)))
        {
            bool hasItem = RelicSizeInfo.TryGetItemKind(kind, out ItemKind item);
            Assert.AreEqual(RelicSizeInfo.IsSmall(kind), hasItem, kind + ": 작으면 가방 아이템이 있고, 크면 없어야 한다");
            if (hasItem)
            {
                Assert.IsTrue(ItemKindInfo.IsRelic(item));
                Assert.IsTrue(RelicSizeInfo.TryGetRelicKind(item, out RelicKind back));
                Assert.AreEqual(kind, back, "아이템 → 유물 종류가 왕복해서 같아야 한다");
            }
        }
    }

    [Test]
    public void Split_IsTwoSmallAndTwoBig()
    {
        Assert.IsTrue(RelicSizeInfo.IsSmall(RelicKind.CrackedMask));
        Assert.IsTrue(RelicSizeInfo.IsSmall(RelicKind.StarDisc));
        Assert.IsFalse(RelicSizeInfo.IsSmall(RelicKind.InscribedTablet));
        Assert.IsFalse(RelicSizeInfo.IsSmall(RelicKind.IdolHead));
    }

    [Test]
    public void BigRelics_AreClearlyBiggerThanSmallOnes()
    {
        foreach (RelicKind big in new[] { RelicKind.InscribedTablet, RelicKind.IdolHead })
        {
            foreach (RelicKind small in new[] { RelicKind.CrackedMask, RelicKind.StarDisc })
            {
                Assert.GreaterOrEqual(RelicSizeInfo.GetWorldScale(big), RelicSizeInfo.GetWorldScale(small) * 1.5f,
                    big + "는 " + small + "보다 눈에 띄게 커야 한다");
            }
        }
    }

    [Test]
    public void NonRelicItems_AreNotRelics()
    {
        Assert.IsFalse(RelicSizeInfo.TryGetRelicKind(ItemKind.RoughGem, out _));
        Assert.IsFalse(ItemKindInfo.IsRelic(ItemKind.IdolFragment));
        Assert.IsFalse(ItemKindInfo.IsLoot(ItemKind.RelicMask), "작은 유물은 팔 수 있는 보물이 아니다");
        Assert.IsTrue(ItemKindInfo.IsValid((int)ItemKind.RelicStarDisc));
    }

    [Test]
    public void SmallRelic_TakesLootSlot_ButIsNotSold()
    {
        InventoryData data = new InventoryData(ItemRules.CreateDefault()); // 보물 칸 6
        Assert.IsTrue(data.TryAdd(ItemKind.RelicMask, 1, out _));
        Assert.IsTrue(data.TryAdd(ItemKind.RoughGem, 2, out _));
        Assert.AreEqual(3, data.GetSackTotal());
        Assert.AreEqual(2, data.GetLootTotal(), "팔 보물 수에는 유물이 안 들어간다");
        Assert.AreEqual(3, data.GetLootFreeSpace());

        data.ClearLoot(); // 상자에 팔기
        Assert.AreEqual(1, data.GetCount(ItemKind.RelicMask), "팔아도 유물은 가방에 남는다");
        Assert.AreEqual(5, data.GetLootFreeSpace());
    }

    [Test]
    public void FullBag_RejectsSmallRelic()
    {
        InventoryData data = new InventoryData(ItemRules.CreateDefault());
        Assert.IsTrue(data.TryAdd(ItemKind.RoughGem, 6, out _));
        Assert.IsFalse(data.TryAdd(ItemKind.RelicStarDisc, 1, out _), "보물 칸이 가득이면 작은 유물도 못 넣는다");
        Assert.AreEqual(0, data.GetLootFreeSpace());
    }

    [Test]
    public void BagWindowSlots_ShowRelicsAfterTreasure()
    {
        InventoryData data = new InventoryData(ItemRules.CreateDefault());
        data.TryAdd(ItemKind.RelicStarDisc, 1, out _);
        data.TryAdd(ItemKind.RoughGem, 1, out _);
        data.TryAdd(ItemKind.Bandage, 1, out _); // 도구는 보물 칸에 들어가지 않는다
        ItemKind[] slots = new ItemKind[6];

        int hidden = BagLootSlots.Fill(data, slots);

        Assert.AreEqual(0, hidden);
        Assert.AreEqual(ItemKind.RoughGem, slots[0]);
        Assert.AreEqual(ItemKind.RelicStarDisc, slots[1]);
        Assert.AreEqual(ItemKind.None, slots[2]);
    }
}
