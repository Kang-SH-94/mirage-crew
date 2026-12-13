// =============================================================================
// ActionFocusMathTests.cs
// 역할: 행동 중 시선 모으기 각도 계산(ActionFocusMath)을 검사한다. (테스트 지적: 매듭 풀 때 시점에 따라 팔 위치가 이상함)
// =============================================================================
using NUnit.Framework;

public class ActionFocusMathTests
{
    [Test]
    public void LookAngles_StraightAheadAndSides()
    {
        ActionFocusMath.LookAngles(0f, 0f, 1f, out float yaw, out float pitch);
        Assert.AreEqual(0f, yaw, 0.01f);
        Assert.AreEqual(0f, pitch, 0.01f);
        ActionFocusMath.LookAngles(1f, 0f, 0f, out yaw, out _);
        Assert.AreEqual(90f, yaw, 0.01f, "오른쪽(+x)은 90도");
        ActionFocusMath.LookAngles(0f, 0f, -1f, out yaw, out _);
        Assert.AreEqual(180f, System.Math.Abs(yaw), 0.01f, "뒤는 180도");
    }

    [Test]
    public void LookAngles_KnotBelowEye_LooksDown()
    {
        // 눈(1.8m)보다 0.6m 낮고 0.6m 앞의 매듭: 45도 내려다본다 (pitch 양수 = 아래)
        ActionFocusMath.LookAngles(0f, -0.6f, 0.6f, out _, out float pitch);
        Assert.AreEqual(45f, pitch, 0.01f);
    }

    [Test]
    public void LookAngles_StraightUp_DoesNotBreak()
    {
        ActionFocusMath.LookAngles(0f, 1f, 0f, out float yaw, out float pitch);
        Assert.AreEqual(0f, yaw, 0.01f);
        Assert.AreEqual(-90f, pitch, 0.01f);
    }

    [Test]
    public void TurnToward_TakesShortWayAcross180()
    {
        // 170도에서 -170도로: 340도를 도는 게 아니라 20도만 돈다
        float half = ActionFocusMath.TurnToward(170f, -170f, 0.5f);
        Assert.AreEqual(180f, System.Math.Abs(half), 0.01f);
        Assert.AreEqual(-170f, ActionFocusMath.TurnToward(170f, -170f, 1f), 0.01f);
        Assert.AreEqual(170f, ActionFocusMath.TurnToward(170f, -170f, 0f), 0.01f);
    }
}
