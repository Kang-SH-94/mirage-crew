// =============================================================================
// GateSwingMathTests.cs
// 역할: 매듭 울타리 문이 열렸을 때 옆 벽에 박히지 않고, 대원이 지나갈 틈이 남는지 숫자로 지킨다.
// 2026-12-13 테스트 지적: "울타리를 열고 난 후 나무가 벽에 들어가 버려" (예전 100도 열림).
// 치수는 캠프 출발 문(ExpeditionCampSiteBuilder.BuildGate)과 FenceBuilder.BuildKnot에 맞춘다.
// =============================================================================
using NUnit.Framework;

public class GateSwingMathTests
{
    private const float TrailHalfWidth = 2f;                 // 캠프 북쪽 길 절반 폭
    private const float GateWidth = TrailHalfWidth * 2f - 0.8f; // 기둥을 벽에서 0.4m 떨어뜨린 폭
    private const float Half = GateWidth * 0.5f;
    private const float HingeX = -Half + 0.12f;
    private const float PanelLength = GateWidth - 0.24f;
    private const float OpenSwing = 75f;                     // FenceBuilder.OpenSwing
    private const float PostRadius = 0.11f;

    [Test]
    public void OpenGate_StaysInsideTrail_NotInWall()
    {
        float leftmost = GateSwingMath.OpenLeftmostX(HingeX, PanelLength, OpenSwing);
        Assert.Greater(leftmost, -TrailHalfWidth + 0.3f, "열린 문짝은 길 가장자리(벽 발치)에서 0.3m 넘게 안쪽에 있어야 한다");
    }

    [Test]
    public void OldHundredDegreeSwing_WouldHitWall()
    {
        // 예전 값이 왜 틀렸는지 남겨 둔다: 100도면 문 끝이 경첩보다 바깥(벽 쪽)으로 넘어간다
        float tip = GateSwingMath.OpenTipX(HingeX, PanelLength, 100f);
        Assert.Less(tip, HingeX);
    }

    [Test]
    public void OpenGate_LeavesRoomForCrewBody()
    {
        float width = GateSwingMath.OpenPassageWidth(HingeX, PanelLength, OpenSwing, Half - PostRadius);
        Assert.GreaterOrEqual(width, CrewBody.Radius * 2f + 0.8f, "열린 뒤 틈은 몸 폭(1m)보다 넉넉해야 한다");
    }

    [Test]
    public void GapBesidePost_IsTooNarrowToSqueezeThrough()
    {
        // 기둥 바깥과 벽 발치 사이 틈은 몸 폭보다 좁아야 한다 (안 그러면 매듭을 안 풀고 옆으로 지나간다)
        float gap = TrailHalfWidth - (Half + PostRadius);
        Assert.Less(gap, CrewBody.Radius * 2f);
    }
}
