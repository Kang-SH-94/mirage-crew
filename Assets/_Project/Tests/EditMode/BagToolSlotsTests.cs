// =============================================================================
// BagToolSlotsTests.cs  (자동 테스트, 에디터 전용)
// 역할: 가방 창 도구 칸 채우기(BagToolSlots)가 가진 도구만 순서대로 앞에서부터 채우고, 없는 도구는 빼는지 확인한다.
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
// =============================================================================
using NUnit.Framework;

public class BagToolSlotsTests
{
    private static readonly ItemKind[] Order =
    {
        ItemKind.LanternOil, ItemKind.OilCan, ItemKind.Bandage, ItemKind.Stone, ItemKind.WoodPiece,
    };

    [Test]
    public void OnlyOwnedTools_AreShown_InOrder()
    {
        InventoryData data = new InventoryData(new ItemRules(2, 3, 4));
        data.TryAdd(ItemKind.Stone, 2, out _);
        data.TryAdd(ItemKind.LanternOil, 1, out _);
        ItemKind[] slots = new ItemKind[5];

        int filled = BagToolSlots.Fill(data, Order, slots);

        Assert.AreEqual(2, filled);
        Assert.AreEqual(ItemKind.LanternOil, slots[0], "정해 둔 순서(기름 먼저)를 따른다");
        Assert.AreEqual(ItemKind.Stone, slots[1], "없는 큰 기름통·붕대는 건너뛴다");
        Assert.AreEqual(ItemKind.None, slots[2]);
        Assert.AreEqual(ItemKind.None, slots[4]);
    }

    [Test]
    public void UsedUpTool_Disappears_AndOthersMoveForward()
    {
        InventoryData data = new InventoryData(new ItemRules(2, 3, 4));
        data.TryAdd(ItemKind.LanternOil, 1, out _);
        data.TryAdd(ItemKind.WoodPiece, 1, out _);
        ItemKind[] slots = new ItemKind[5];
        BagToolSlots.Fill(data, Order, slots);

        data.TryRemove(ItemKind.LanternOil, 1); // 기름을 다 썼다
        int filled = BagToolSlots.Fill(data, Order, slots);

        Assert.AreEqual(1, filled);
        Assert.AreEqual(ItemKind.WoodPiece, slots[0], "남은 도구가 앞 칸으로 온다");
        Assert.AreEqual(ItemKind.None, slots[1]);
    }

    [Test]
    public void EmptyBag_LeavesAllSlotsEmpty()
    {
        InventoryData data = new InventoryData(new ItemRules(2, 3, 4));
        ItemKind[] slots = new ItemKind[5];

        Assert.AreEqual(0, BagToolSlots.Fill(data, Order, slots));
        for (int i = 0; i < slots.Length; i++)
        {
            Assert.AreEqual(ItemKind.None, slots[i]);
        }
    }
}
