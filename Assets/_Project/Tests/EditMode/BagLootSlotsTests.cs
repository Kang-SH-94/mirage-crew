// =============================================================================
// BagLootSlotsTests.cs  (자동 테스트, 에디터 전용)
// 역할: 가방 창 보물 칸 채우기(BagLootSlots)가 한 칸에 하나씩, 넘치면 "+N" 개수를 맞게 세는지 확인한다.
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
// =============================================================================
using NUnit.Framework;

public class BagLootSlotsTests
{
    private static InventoryData Create(int lootCapacity)
    {
        return new InventoryData(new ItemRules(2, 3, 4, lootCapacity));
    }

    [Test]
    public void EachTreasure_TakesOneSlot_InKindOrder()
    {
        InventoryData data = Create(6);
        data.TryAdd(ItemKind.RoughGem, 1, out _);
        data.TryAdd(ItemKind.OldCoins, 2, out _);
        ItemKind[] slots = new ItemKind[6];

        int hidden = BagLootSlots.Fill(data, slots);

        Assert.AreEqual(0, hidden);
        Assert.AreEqual(ItemKind.OldCoins, slots[0]);
        Assert.AreEqual(ItemKind.OldCoins, slots[1]);
        Assert.AreEqual(ItemKind.RoughGem, slots[2]);
        Assert.AreEqual(ItemKind.None, slots[3], "나머지 칸은 비어 있다");
        Assert.AreEqual(ItemKind.None, slots[5]);
    }

    [Test]
    public void MoreTreasureThanSlots_ReportsHiddenCount()
    {
        InventoryData data = Create(10);
        data.TryAdd(ItemKind.OldCoins, 5, out _);
        data.TryAdd(ItemKind.IdolFragment, 3, out _);
        ItemKind[] slots = new ItemKind[6];

        int hidden = BagLootSlots.Fill(data, slots);

        Assert.AreEqual(2, hidden, "8개 중 6칸만 보이고 2개는 +2로");
        Assert.AreEqual(ItemKind.IdolFragment, slots[5]);
    }

    [Test]
    public void OldContent_IsClearedWhenTreasureIsSold()
    {
        InventoryData data = Create(6);
        data.TryAdd(ItemKind.OldCoins, 3, out _);
        ItemKind[] slots = new ItemKind[6];
        BagLootSlots.Fill(data, slots);

        data.TryRemove(ItemKind.OldCoins, 3);
        BagLootSlots.Fill(data, slots);

        for (int i = 0; i < slots.Length; i++)
        {
            Assert.AreEqual(ItemKind.None, slots[i], "판 뒤에는 모든 칸이 빈다");
        }
    }
}
