// =============================================================================
// ToolItemTests.cs  (자동 테스트, 에디터 전용)
// 역할: 새 도구 아이템(붕대, 큰 기름통)의 한도·보급 값, 랜턴 연료 가득 채우기가 약속대로인지 확인한다.
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
// =============================================================================
using NUnit.Framework;

public class ToolItemTests
{
    [Test]
    public void ToolItems_HaveDefaultLimits_AndAreNotLoot()
    {
        InventoryData data = new InventoryData(ItemRules.CreateDefault());
        Assert.AreEqual(2, data.GetMax(ItemKind.Bandage));
        Assert.AreEqual(1, data.GetMax(ItemKind.OilCan));
        Assert.IsFalse(ItemKindInfo.IsLoot(ItemKind.Bandage), "붕대는 보물이 아니다 (보물 칸을 쓰지 않는다)");
        Assert.IsFalse(ItemKindInfo.IsLoot(ItemKind.OilCan));
        Assert.IsTrue(ItemKindInfo.IsValid((int)ItemKind.OilCan), "새 번호도 올바른 종류로 인정된다");
        Assert.IsFalse(ItemKindInfo.IsValid(ItemKindInfo.Count), "범위 밖 번호는 거부된다");
    }

    [Test]
    public void ToolItems_StopAtLimit_AndDoNotUseLootBag()
    {
        InventoryData data = new InventoryData(ItemRules.CreateDefault());
        data.TryAdd(ItemKind.Bandage, 5, out int added);
        Assert.AreEqual(2, added);
        Assert.AreEqual(data.LootCapacity, data.GetLootFreeSpace(), "도구는 보물 가방 칸을 차지하지 않는다");
    }

    [Test]
    public void Supply_SellsToolItems()
    {
        RewardRules rules = new RewardRules();
        Assert.Greater(rules.GetSupplyPrice(ItemKind.Bandage), 0);
        Assert.Greater(rules.GetSupplyPrice(ItemKind.OilCan), 0);
    }

    [Test]
    public void LanternFuel_FullRefill_FillsUpToMax()
    {
        LanternFuelState state = new LanternFuelState(100f);
        state.Drain(70f);
        state.Refill(state.MaxSeconds); // 큰 기름통: 최대치만큼 넣어도 가득을 넘지 않는다
        Assert.IsTrue(state.IsFull);
        Assert.AreEqual(100f, state.CurrentSeconds, 0.001f);
    }
}
