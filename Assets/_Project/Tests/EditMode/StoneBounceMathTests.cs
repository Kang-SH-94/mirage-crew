// =============================================================================
// StoneBounceMathTests.cs
// 역할: 던진 돌이 튕기고 구르는 계산(StoneBounceMath)을 숫자로 지킨다.
//       튕김이 없어 돌로 함정을 맞히기 어렵다는 테스트 지적(2026-12-13) 때문에 만든 규칙이다.
// =============================================================================
using NUnit.Framework;
using UnityEngine;

public class StoneBounceMathTests
{
    [Test]
    public void FallingOnFlatGround_BouncesUpAtRestitutionFraction()
    {
        Vector3 after = StoneBounceMath.Reflect(new Vector3(0f, -10f, 0f), Vector3.up, 0.4f, 0.25f);
        Assert.AreEqual(4f, after.y, 0.001f); // 속도 10의 40%로 되튄다
    }

    [Test]
    public void ForwardSpeed_LosesFrictionFraction()
    {
        Vector3 after = StoneBounceMath.Reflect(new Vector3(8f, -5f, 0f), Vector3.up, 0.4f, 0.25f);
        Assert.AreEqual(6f, after.x, 0.001f);
    }

    [Test]
    public void MovingAwayFromSurface_IsUnchanged()
    {
        Vector3 v = new Vector3(1f, 2f, 3f);
        Assert.AreEqual(v, StoneBounceMath.Reflect(v, Vector3.up, 0.4f, 0.25f));
    }

    [Test]
    public void HittingAWall_BouncesBackAgainstIt()
    {
        // 벽 면이 -X를 보고 있고 돌이 +X로 날아와 부딪힌다 → 되튀며 -X로 향한다
        Vector3 after = StoneBounceMath.Reflect(new Vector3(10f, 0f, 0f), Vector3.left, 0.4f, 0f);
        Assert.AreEqual(-4f, after.x, 0.001f);
    }

    [Test]
    public void SlowImpact_StopsBouncingAndStartsRolling()
    {
        Assert.IsFalse(StoneBounceMath.ShouldKeepBouncing(new Vector3(3f, -1f, 0f), Vector3.up, 1.5f, 0, 4));
        Assert.IsTrue(StoneBounceMath.ShouldKeepBouncing(new Vector3(3f, -6f, 0f), Vector3.up, 1.5f, 0, 4));
    }

    [Test]
    public void BounceCountLimit_EndsBouncing()
    {
        Assert.IsFalse(StoneBounceMath.ShouldKeepBouncing(new Vector3(0f, -20f, 0f), Vector3.up, 1.5f, 4, 4));
    }

    [Test]
    public void Rolling_SlowsDownAndStopsWithoutReversing()
    {
        Vector3 v = new Vector3(2f, 0f, 0f);
        v = StoneBounceMath.Roll(v, 4f, 0.25f);
        Assert.AreEqual(1f, v.x, 0.001f);
        v = StoneBounceMath.Roll(v, 4f, 1f); // 한참 지나도 반대로 굴러가지 않는다
        Assert.AreEqual(0f, v.x, 0.001f);
        Assert.IsTrue(StoneBounceMath.HasStopped(v, 0.2f));
    }

    [Test]
    public void Loudness_GrowsWithSpeedAndStaysInRange()
    {
        Assert.AreEqual(0.5f, StoneBounceMath.ImpactLoudness(5f, 10f), 0.001f);
        Assert.AreEqual(1f, StoneBounceMath.ImpactLoudness(50f, 10f), 0.001f);
        Assert.AreEqual(0f, StoneBounceMath.ImpactLoudness(0f, 10f), 0.001f);
    }
}
