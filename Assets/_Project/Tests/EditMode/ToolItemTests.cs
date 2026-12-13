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

    [Test]
    public void DeceptionItems_HaveLimitsAndPrices_AndAreNotLoot()
    {
        InventoryData data = new InventoryData(ItemRules.CreateDefault());
        Assert.AreEqual(2, data.GetMax(ItemKind.Flare));
        Assert.AreEqual(2, data.GetMax(ItemKind.ForgedMarker));
        Assert.AreEqual(1, data.GetMax(ItemKind.TruthPowder));
        RewardRules rules = new RewardRules();
        Assert.Greater(rules.GetSupplyPrice(ItemKind.TruthPowder), rules.GetSupplyPrice(ItemKind.ForgedMarker), "확인 도구가 위조보다 비싸다");
        Assert.IsFalse(ItemKindInfo.IsLoot(ItemKind.Flare));
    }

    [Test]
    public void SignalCooldown_BlocksRapidUse_PerSlot()
    {
        SignalCooldown cooldown = new SignalCooldown(4);
        Assert.IsTrue(cooldown.TryUse(1, 10f, 4f));
        Assert.IsFalse(cooldown.TryUse(1, 12f, 4f), "4초 안에는 다시 못 쓴다");
        Assert.IsTrue(cooldown.TryUse(2, 12f, 4f), "다른 사람의 쿨다운과 섞이지 않는다");
        Assert.IsTrue(cooldown.TryUse(1, 14.1f, 4f));
        Assert.IsFalse(cooldown.TryUse(9, 99f, 4f), "범위 밖 자리는 거절");
        cooldown.Reset();
        Assert.IsTrue(cooldown.TryUse(1, 0f, 4f));
    }

    [Test]
    public void HeldLantern_DimsWhenFuelRunsOut()
    {
        // 테스트 지적: "랜턴의 연료가 0이 되었는데 여전히 밝아". 손 랜턴 불빛도 연료 배율을 따라야 한다.
        float empty = LanternFuelState.BrightnessFactor(0f, 0.2f, 0.12f);
        Assert.AreEqual(0.12f, empty, 0.001f, "연료 0이면 불씨 밝기");
        Assert.AreEqual(1f, LanternFuelState.BrightnessFactor(0.5f, 0.2f, 0.12f), 0.001f, "넉넉하면 그대로");
        float full = LanternFuelState.HeldLightIntensity(1.6f, 2.4f, 0f, true, 1f);
        float dry = LanternFuelState.HeldLightIntensity(1.6f, 2.4f, 0f, true, empty);
        Assert.AreEqual(1.6f, full, 0.001f);
        Assert.Less(dry, full * 0.2f, "연료가 없으면 손 랜턴도 거의 꺼진다");
        Assert.AreEqual(0f, LanternFuelState.HeldLightIntensity(1.6f, 2.4f, 1f, false, 1f), 0.001f, "꺼진 불은 0");
    }
}
