// =============================================================================
// TripwireWireRulesTests.cs
// 역할: 줄 함정의 줄 맞추기·검사(TripwireWireRules)를 확인한다: 오르막에서 줄이 파묻히거나 뜨지 않는지.
// 실행: Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode → Run All(모두 실행)
// =============================================================================
using NUnit.Framework;

public class TripwireWireRulesTests
{
    // 줄을 따라 5곳의 땅 높이
    private static float[] Slope(float start, float end)
    {
        float[] ground = new float[5];
        for (int i = 0; i < 5; i++)
        {
            ground[i] = start + (end - start) * i / 4f;
        }
        return ground;
    }

    [Test]
    public void Fit_OnFlatGround_KeepsRestHeight()
    {
        TripwireWireRules.FitWire(Slope(1f, 1f), out float a, out float b);
        Assert.AreEqual(1f + TripwireWireRules.RestHeight, a, 0.001f);
        Assert.AreEqual(1f + TripwireWireRules.RestHeight, b, 0.001f);
    }

    [Test]
    public void Fit_OnCrossSlope_FollowsGroundAtBothEnds()
    {
        // 한쪽이 0.2m 높은 비탈: 예전 방식(가운데 기준 고정 높이)이면 높은 쪽 끝이 묻혔다
        float[] ground = Slope(0f, 0.2f);
        TripwireWireRules.FitWire(ground, out float a, out float b);
        Assert.AreEqual(TripwireWireRules.RestHeight, a, 0.001f);
        Assert.AreEqual(0.2f + TripwireWireRules.RestHeight, b, 0.001f);
        Assert.IsTrue(TripwireWireRules.IsWireOk(ground, a, b, out _));
    }

    [Test]
    public void Fit_OverBump_LiftsWholeWireAboveGround()
    {
        float[] ground = { 0f, 0.05f, 0.3f, 0.05f, 0f }; // 가운데가 볼록
        TripwireWireRules.FitWire(ground, out float a, out float b);
        // 줄 가운데가 가운데 땅(0.3m)보다 최소 간격만큼 위에 있어야 한다
        float middle = (a + b) * 0.5f;
        Assert.GreaterOrEqual(middle - 0.3f, TripwireWireRules.MinClearance - 0.0001f);
    }

    [Test]
    public void Check_FixedHeightWireOnSlope_IsRejected()
    {
        // 스크린샷 상황: 가운데 기준 9cm 고정 줄(양 끝 높이 같음)이 비탈에서 한쪽은 묻히고 한쪽은 뜬다
        float[] ground = Slope(-0.1f, 0.1f);
        Assert.IsFalse(TripwireWireRules.IsWireOk(ground, 0.09f, 0.09f, out string reason));
        Assert.IsNotNull(reason);
    }

    [Test]
    public void Check_TooSteepCrossSlope_IsRejected()
    {
        float[] ground = Slope(0f, 0.8f);
        TripwireWireRules.FitWire(ground, out float a, out float b);
        Assert.IsFalse(TripwireWireRules.IsWireOk(ground, a, b, out _));
    }
}
