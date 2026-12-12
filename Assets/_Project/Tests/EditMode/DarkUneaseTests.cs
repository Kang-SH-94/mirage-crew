// 어둠 불안 계산 테스트: 불이 없으면 차오르고, 불을 들면 가라앉고, 희미한 불은 천천히 차오른다.
using NUnit.Framework;

public class DarkUneaseTests
{
    [Test]
    public void UnlitDark_FillsInConfiguredSeconds()
    {
        var state = new DarkUneaseState(45f, 10f, 0.4f);
        for (int i = 0; i < 45; i++) { state.Step(1f, true, false, false); }
        Assert.AreEqual(1f, state.Value, 0.001f);
    }

    [Test]
    public void LitLantern_CalmsDown()
    {
        var state = new DarkUneaseState(45f, 10f, 0.4f);
        for (int i = 0; i < 45; i++) { state.Step(1f, true, false, false); }
        for (int i = 0; i < 10; i++) { state.Step(1f, true, true, false); }
        Assert.AreEqual(0f, state.Value, 0.001f);
    }

    [Test]
    public void DimLight_FillsSlowerThanDarkness()
    {
        var dim = new DarkUneaseState(45f, 10f, 0.4f);
        var dark = new DarkUneaseState(45f, 10f, 0.4f);
        dim.Step(20f, true, true, true);
        dark.Step(20f, true, false, false);
        Assert.Less(dim.Value, dark.Value);
        Assert.Greater(dim.Value, 0f);
    }

    [Test]
    public void BrightRegion_NeverRises_AndValueStaysInRange()
    {
        var state = new DarkUneaseState(45f, 10f, 0.4f);
        state.Step(1000f, false, false, false);
        Assert.AreEqual(0f, state.Value);
        state.Step(1000f, true, false, false);
        Assert.AreEqual(1f, state.Value);
    }
}
