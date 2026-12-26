// =============================================================================
// HotbarToolSlotsTests.cs  (자동 테스트, 에디터 전용)
// 역할: 손 칸 2~5번(HotbarToolSlots)이 가진 도구만 정해 둔 순서대로 2번 칸부터 채우고, 칸 수를 넘기지 않는지 확인한다.
// =============================================================================
using NUnit.Framework;

public class HotbarToolSlotsTests
{
    private static InventoryData NewData()
    {
        return new InventoryData(new ItemRules(5, 5, 5));
    }

    [Test]
    public void OwnedToolsFillFromFirstToolSlot_InOrder()
    {
        InventoryData data = NewData();
        data.TryAdd(ItemKind.TruthPowder, 1, out _);
        data.TryAdd(ItemKind.Bandage, 1, out _);
        ItemKind[] slots = new ItemKind[HotbarToolSlots.ToolSlotCount];

        int filled = HotbarToolSlots.Fill(data, slots);

        Assert.AreEqual(2, filled);
        Assert.AreEqual(ItemKind.Bandage, slots[0], "순서는 붕대가 진실의 가루보다 앞");
        Assert.AreEqual(ItemKind.TruthPowder, slots[1]);
        Assert.AreEqual(ItemKind.None, slots[2]);
        Assert.AreEqual(ItemKind.None, slots[3]);
    }

    [Test]
    public void NothingOwned_LeavesAllSlotsEmpty()
    {
        ItemKind[] slots = { ItemKind.Flare, ItemKind.Flare, ItemKind.Flare, ItemKind.Flare };

        int filled = HotbarToolSlots.Fill(NewData(), slots);

        Assert.AreEqual(0, filled);
        Assert.AreEqual(ItemKind.None, slots[0], "이전 값이 남지 않고 비워진다");
    }

    [Test]
    public void StoneAndWoodNeverTakeToolSlots()
    {
        InventoryData data = NewData();
        data.TryAdd(ItemKind.Stone, 2, out _);
        data.TryAdd(ItemKind.WoodPiece, 2, out _);
        ItemKind[] slots = new ItemKind[HotbarToolSlots.ToolSlotCount];

        Assert.AreEqual(0, HotbarToolSlots.Fill(data, slots), "돌은 1번 칸 고정, 나무 조각은 도구가 아니다");
    }

    [Test]
    public void FifthTool_DoesNotOverflowFourSlots()
    {
        InventoryData data = NewData();
        foreach (ItemKind kind in HotbarToolSlots.Order)
        {
            data.TryAdd(kind, 1, out _);
        }
        ItemKind[] slots = new ItemKind[HotbarToolSlots.ToolSlotCount];

        Assert.AreEqual(HotbarToolSlots.ToolSlotCount, HotbarToolSlots.Fill(data, slots));
    }
}
