// =============================================================================
// LadderClimbMathTests.cs
// 역할: 사다리를 내려갈 때 몸이 뒤로 빠져 떨어지지 않는지 숫자로 지킨다 (LadderClimbMath).
// 2026-12-13 테스트 지적: "사다리를 내려갈 때 몸이 아래로 내려가는 게 아니라 뒤로 빠지면서 공중에 떠 버려".
// 숫자 출처: 망루 사다리 구역 깊이 1.0m (LookoutTowerBuilder), PlayerMovement.ladderEdgeMargin 0.3, ladderPullSpeed 2.
// =============================================================================
using NUnit.Framework;

public class LadderClimbMathTests
{
    private const float HalfDepth = 0.5f;
    private const float Margin = 0.3f;
    private const float PullSpeed = 2f;

    [Test]
    public void Descending_DoesNotWalkBackward()
    {
        // S(뒤, -1)를 눌러 내려갈 때 걷기 입력은 0이어야 한다. 예전에는 -1 그대로 뒤로 걸어 사다리에서 빠졌다.
        Assert.AreEqual(0f, LadderClimbMath.WalkForwardInputOnLadder(-1f));
        Assert.AreEqual(0f, LadderClimbMath.WalkForwardInputOnLadder(-0.3f));
    }

    [Test]
    public void Climbing_KeepsForwardInput_ForSteppingOntoDeck()
    {
        // 꼭대기에서 W로 앞으로 걸어 발판에 올라서야 하니 앞 입력은 그대로 둔다
        Assert.AreEqual(1f, LadderClimbMath.WalkForwardInputOnLadder(1f));
        Assert.AreEqual(0f, LadderClimbMath.WalkForwardInputOnLadder(0f));
    }

    [Test]
    public void NoPull_InMiddleOfZone()
    {
        Assert.AreEqual(0f, LadderClimbMath.KeepInsideVelocity(0f, HalfDepth, Margin, PullSpeed));
        Assert.AreEqual(0f, LadderClimbMath.KeepInsideVelocity(0.15f, HalfDepth, Margin, PullSpeed));
        Assert.AreEqual(0f, LadderClimbMath.KeepInsideVelocity(-0.15f, HalfDepth, Margin, PullSpeed));
    }

    [Test]
    public void PullsBackTowardMiddle_NearEdges()
    {
        // 앞 가장자리 쪽(+)에 있으면 뒤(-)로, 뒤 가장자리 쪽(-)에 있으면 앞(+)으로 되돌린다
        Assert.Less(LadderClimbMath.KeepInsideVelocity(0.4f, HalfDepth, Margin, PullSpeed), 0f);
        Assert.Greater(LadderClimbMath.KeepInsideVelocity(-0.4f, HalfDepth, Margin, PullSpeed), 0f);
        // 가장자리에 닿으면 최대 빠르기, 그 밖으로 나가도 더 커지지 않는다
        Assert.AreEqual(-PullSpeed, LadderClimbMath.KeepInsideVelocity(0.5f, HalfDepth, Margin, PullSpeed), 0.0001f);
        Assert.AreEqual(PullSpeed, LadderClimbMath.KeepInsideVelocity(-0.9f, HalfDepth, Margin, PullSpeed), 0.0001f);
    }

    [Test]
    public void PullIsStrongerThanOldBackwardDrift()
    {
        // 예전에 몸을 빼던 속도: 걷기 4m/s × 사다리 위 배율 0.5 = 2m/s. 가장자리에서는 이 이상으로 되돌려야 빠지지 않는다.
        float oldDrift = 4f * 0.5f;
        Assert.GreaterOrEqual(-LadderClimbMath.KeepInsideVelocity(HalfDepth, HalfDepth, Margin, PullSpeed), oldDrift);
    }

    [Test]
    public void ClimbOver_StartsAtStartAndEndsAtTarget()
    {
        LadderClimbMath.ClimbOverPosition(1f, 2f, 3f, 1.4f, 3.1f, 4f, 0f, 0.55f, out float x0, out float y0, out float z0);
        Assert.AreEqual(new[] { 1f, 2f, 3f }, new[] { x0, y0, z0 });
        LadderClimbMath.ClimbOverPosition(1f, 2f, 3f, 1.4f, 3.1f, 4f, 1f, 0.55f, out float x1, out float y1, out float z1);
        Assert.AreEqual(1.4f, x1, 0.0001f);
        Assert.AreEqual(3.1f, y1, 0.0001f);
        Assert.AreEqual(4f, z1, 0.0001f);
    }

    [Test]
    public void ClimbOver_RisesFirstThenWalksIn()
    {
        // 끌어올리는 부분이 끝나는 순간: 높이는 목표, 옆으로는 아직 한 걸음도 안 갔다
        LadderClimbMath.ClimbOverPosition(0f, 0f, 0f, 1f, 1f, 1f, 0.55f, 0.55f, out float x, out float y, out float z);
        Assert.AreEqual(1f, y, 0.0001f);
        Assert.AreEqual(0f, x, 0.0001f);
        Assert.AreEqual(0f, z, 0.0001f);
    }

    [Test]
    public void LateralHalfWidth_UsesNarrowerOfZoneAndLadder()
    {
        // 구역 상자가 사다리보다 넓어도 사다리 폭을 따른다 (옆 허공에서 오르던 버그)
        Assert.AreEqual(0.45f, LadderClimbMath.LateralHalfWidth(1.5f, 0.45f), 0.0001f);
        Assert.AreEqual(0.3f, LadderClimbMath.LateralHalfWidth(0.3f, 0.45f), 0.0001f);
    }

    [Test]
    public void IsBesideLadder_OnlyPastWidthPlusTolerance()
    {
        Assert.IsFalse(LadderClimbMath.IsBesideLadder(0.5f, 0.45f, 0.3f));
        Assert.IsTrue(LadderClimbMath.IsBesideLadder(0.8f, 0.45f, 0.3f));
        Assert.IsTrue(LadderClimbMath.IsBesideLadder(-0.8f, 0.45f, 0.3f));
    }
}
