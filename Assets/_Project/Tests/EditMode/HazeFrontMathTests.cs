// =============================================================================
// HazeFrontMathTests.cs
// 역할: 긴박감 장치 "신기루 열기"의 시간·거리 계산(HazeFrontMath)이 맞는지 확인하는 자동 테스트.
// 붙이는 곳: 붙이지 않는다. Unity의 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode에서 돌린다.
// =============================================================================
using NUnit.Framework;

public class HazeFrontMathTests
{
    // ㄱ자 길: (0,0) → (100,0) → (100,50). 전체 150m.
    private static readonly float[] Xs = { 0f, 100f, 100f };
    private static readonly float[] Zs = { 0f, 0f, 50f };

    [Test]
    public void RouteLength_SumsSegments()
    {
        Assert.AreEqual(150f, HazeFrontMath.RouteLength(Xs, Zs), 0.001f);
    }

    [Test]
    public void FrontDistance_NotStartedDuringCalm()
    {
        Assert.AreEqual(HazeFrontMath.NotStarted, HazeFrontMath.FrontDistance(299f, 300f, 600f, 150f));
    }

    [Test]
    public void FrontDistance_MovesLinearlyAndStopsAtEnd()
    {
        Assert.AreEqual(0f, HazeFrontMath.FrontDistance(300f, 300f, 600f, 150f), 0.001f);
        Assert.AreEqual(75f, HazeFrontMath.FrontDistance(600f, 300f, 600f, 150f), 0.001f);
        Assert.AreEqual(150f, HazeFrontMath.FrontDistance(5000f, 300f, 600f, 150f), 0.001f);
    }

    [Test]
    public void FrontDistance_ZeroSweepCoversAllAtOnce()
    {
        Assert.AreEqual(150f, HazeFrontMath.FrontDistance(10f, 0f, 0f, 150f), 0.001f);
    }

    [Test]
    public void ProjectOnRoute_UsesNearestSegment()
    {
        // 첫 조각 옆 (50, 5) → 50m 지점
        Assert.AreEqual(50f, HazeFrontMath.ProjectOnRoute(Xs, Zs, 50f, 5f), 0.001f);
        // 둘째 조각 옆 (103, 20) → 100 + 20 = 120m 지점
        Assert.AreEqual(120f, HazeFrontMath.ProjectOnRoute(Xs, Zs, 103f, 20f), 0.001f);
        // 길 시작보다 뒤 (-10, 0) → 0m
        Assert.AreEqual(0f, HazeFrontMath.ProjectOnRoute(Xs, Zs, -10f, 0f), 0.001f);
    }

    [Test]
    public void IsInside_OnlyBehindStartedFront()
    {
        Assert.IsFalse(HazeFrontMath.IsInside(10f, HazeFrontMath.NotStarted));
        Assert.IsTrue(HazeFrontMath.IsInside(10f, 20f));
        Assert.IsFalse(HazeFrontMath.IsInside(30f, 20f));
    }

    [Test]
    public void PointAt_ReturnsPositionAndDirection()
    {
        HazeFrontMath.PointAt(Xs, Zs, 120f, out float x, out float z, out float dirX, out float dirZ);
        Assert.AreEqual(100f, x, 0.001f);
        Assert.AreEqual(20f, z, 0.001f);
        Assert.AreEqual(0f, dirX, 0.001f);
        Assert.AreEqual(1f, dirZ, 0.001f);
        // 끝보다 멀리 → 마지막 점
        HazeFrontMath.PointAt(Xs, Zs, 999f, out x, out z, out _, out _);
        Assert.AreEqual(100f, x, 0.001f);
        Assert.AreEqual(50f, z, 0.001f);
    }
}
