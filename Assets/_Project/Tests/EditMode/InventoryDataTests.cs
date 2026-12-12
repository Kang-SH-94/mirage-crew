// =============================================================================
// InventoryDataTests.cs  (자동 테스트, 에디터 전용)
// 역할: 가방(InventoryData)의 넣기·빼기 한도, 랜턴 연료(LanternFuelState) 계산이 약속대로 되는지 자동으로 확인한다.
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
// =============================================================================
using NUnit.Framework;

public class InventoryDataTests
{
    private static InventoryData Create()
    {
        return new InventoryData(new ItemRules(2, 3, 4)); // 기름 2, 돌 3, 나무 4
    }

    [Test]
    public void Add_StopsAtLimit_AndReportsHowManyWentIn()
    {
        InventoryData data = Create();

        Assert.IsTrue(data.TryAdd(ItemKind.LanternOil, 5, out int added));
        Assert.AreEqual(2, added, "한도(2)까지만 들어간다");
        Assert.AreEqual(2, data.GetCount(ItemKind.LanternOil));
        Assert.AreEqual(0, data.GetFreeSpace(ItemKind.LanternOil));

        Assert.IsFalse(data.TryAdd(ItemKind.LanternOil, 1, out added), "가득이면 못 넣는다");
        Assert.AreEqual(0, added);
    }

    [Test]
    public void Kinds_AreCountedSeparately()
    {
        InventoryData data = Create();
        data.TryAdd(ItemKind.Stone, 3, out _);
        data.TryAdd(ItemKind.WoodPiece, 1, out _);

        Assert.AreEqual(3, data.GetCount(ItemKind.Stone));
        Assert.AreEqual(1, data.GetCount(ItemKind.WoodPiece));
        Assert.AreEqual(0, data.GetCount(ItemKind.LanternOil));
        Assert.AreEqual(3, data.GetFreeSpace(ItemKind.WoodPiece));
    }

    [Test]
    public void Remove_NeverGoesBelowZero_AndIsAllOrNothing()
    {
        InventoryData data = Create();
        data.TryAdd(ItemKind.Stone, 2, out _);

        Assert.IsFalse(data.TryRemove(ItemKind.Stone, 3), "모자라면 아무것도 빼지 않는다");
        Assert.AreEqual(2, data.GetCount(ItemKind.Stone));
        Assert.IsTrue(data.TryRemove(ItemKind.Stone, 2));
        Assert.AreEqual(0, data.GetCount(ItemKind.Stone));
        Assert.IsFalse(data.TryRemove(ItemKind.Stone, 1));
    }

    [Test]
    public void InvalidInput_IsRejected()
    {
        InventoryData data = Create();

        Assert.IsFalse(data.TryAdd(ItemKind.None, 1, out _));
        Assert.IsFalse(data.TryAdd((ItemKind)99, 1, out _), "모르는 종류는 거절 (네트워크로 온 값 대비)");
        Assert.IsFalse(data.TryAdd(ItemKind.Stone, 0, out _));
        Assert.IsFalse(data.TryAdd(ItemKind.Stone, -2, out _));
        Assert.IsFalse(data.TryRemove(ItemKind.Stone, 0));
        Assert.AreEqual(0, data.GetCount((ItemKind)99));
        Assert.IsFalse(ItemKindInfo.IsValid(0));
        Assert.IsFalse(ItemKindInfo.IsValid(ItemKindInfo.Count));
        Assert.IsTrue(ItemKindInfo.IsValid((int)ItemKind.WoodPiece));
    }

    [Test]
    public void Changed_IsRaisedOnlyWhenSomethingChanged()
    {
        InventoryData data = Create();
        int raised = 0;
        data.Changed += () => raised++;

        data.TryAdd(ItemKind.Stone, 1, out _);
        Assert.AreEqual(1, raised);
        data.TryRemove(ItemKind.Stone, 5); // 실패: 알림 없음
        data.TryAdd(ItemKind.None, 1, out _); // 실패: 알림 없음
        Assert.AreEqual(1, raised);
        data.Clear();
        Assert.AreEqual(2, raised);
        Assert.AreEqual(0, data.GetCount(ItemKind.Stone));
    }

    // ---------------------------------------------------------------- 랜턴 연료

    [Test]
    public void Fuel_DrainsAndRefills_WithinBounds()
    {
        LanternFuelState fuel = new LanternFuelState(100f);
        Assert.IsTrue(fuel.IsFull);

        fuel.Drain(30f);
        Assert.AreEqual(70f, fuel.CurrentSeconds, 0.001f);
        Assert.AreEqual(0.7f, fuel.Fraction01, 0.001f);
        Assert.IsFalse(fuel.IsFull);

        fuel.Drain(500f);
        Assert.IsTrue(fuel.IsEmpty);
        Assert.AreEqual(0f, fuel.CurrentSeconds, 0.001f, "0 밑으로 내려가지 않는다");

        float filled = fuel.Refill(40f);
        Assert.AreEqual(40f, filled, 0.001f);
        float filledMore = fuel.Refill(500f);
        Assert.AreEqual(60f, filledMore, 0.001f, "가득을 넘는 만큼은 채우지 않는다");
        Assert.IsTrue(fuel.IsFull);
    }

    [Test]
    public void Fuel_IgnoresNegativeAmounts()
    {
        LanternFuelState fuel = new LanternFuelState(100f);
        fuel.Drain(-10f);
        Assert.IsTrue(fuel.IsFull);
        fuel.Drain(20f);
        Assert.AreEqual(0f, fuel.Refill(-5f), 0.001f);
        Assert.AreEqual(80f, fuel.CurrentSeconds, 0.001f);
    }
}
