// =============================================================================
// LingerPressureMathTests.cs
// 역할: "오래 머물면 손해" 시간 계산 자동 테스트 (Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode).
// =============================================================================
using NUnit.Framework;

public class LingerPressureMathTests
{
    [Test]
    public void DeepenStaysZeroDuringCalm()
    {
        Assert.AreEqual(0, LingerPressureMath.DeepenLevelAt(0f, 300f, 180f, 3));
        Assert.AreEqual(0, LingerPressureMath.DeepenLevelAt(299.9f, 300f, 180f, 3));
    }

    [Test]
    public void DeepenStepsAndCaps()
    {
        Assert.AreEqual(1, LingerPressureMath.DeepenLevelAt(300f, 300f, 180f, 3));
        Assert.AreEqual(1, LingerPressureMath.DeepenLevelAt(479f, 300f, 180f, 3));
        Assert.AreEqual(2, LingerPressureMath.DeepenLevelAt(480f, 300f, 180f, 3));
        Assert.AreEqual(3, LingerPressureMath.DeepenLevelAt(660f, 300f, 180f, 3));
        Assert.AreEqual(3, LingerPressureMath.DeepenLevelAt(5000f, 300f, 180f, 3));
    }

    [Test]
    public void DeepenOffWhenMaxZero()
    {
        Assert.AreEqual(0, LingerPressureMath.DeepenLevelAt(9999f, 300f, 180f, 0));
    }

    [Test]
    public void FadeCountStepsAndCaps()
    {
        Assert.AreEqual(0, LingerPressureMath.FadeCountAt(419f, 420f, 90f, 5));
        Assert.AreEqual(1, LingerPressureMath.FadeCountAt(420f, 420f, 90f, 5));
        Assert.AreEqual(2, LingerPressureMath.FadeCountAt(510f, 420f, 90f, 5));
        Assert.AreEqual(5, LingerPressureMath.FadeCountAt(99999f, 420f, 90f, 5));
    }
}
