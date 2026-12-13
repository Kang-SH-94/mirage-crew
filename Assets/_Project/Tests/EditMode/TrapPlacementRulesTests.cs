// =============================================================================
// TrapPlacementRulesTests.cs
// 역할: 함정 배치 규칙(TrapPlacementRules)을 확인한다: 열린 땅에는 줄 함정을 놓지 않고,
//       길목이나 미끼 앞에만 놓고, 입구 바위 줄이 길 폭을 줄 길이까지 좁히는지.
// 실행: Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode → Run All(모두 실행)
// =============================================================================
using NUnit.Framework;

public class TrapPlacementRulesTests
{
    [Test]
    public void Tripwire_InWideOpenGround_IsRejected()
    {
        // 스크린샷 상황: 길 양옆이 10m씩 열린 곳에 줄 함정
        Assert.IsFalse(TrapPlacementRules.IsPlacementOk(TrapSiteRole.Tripwire, 20f, 999f, out string reason));
        Assert.IsNotNull(reason);
    }

    [Test]
    public void Tripwire_AtNarrowChokepoint_IsAccepted()
    {
        Assert.IsTrue(TrapPlacementRules.IsPlacementOk(TrapSiteRole.Tripwire, 3.2f, 999f, out _));
    }

    [Test]
    public void Tripwire_BaitDoesNotExcuseWideGap()
    {
        // 줄은 길 폭을 다 덮어야 하므로 미끼가 가까워도 넓으면 안 된다
        Assert.IsFalse(TrapPlacementRules.IsPlacementOk(TrapSiteRole.Tripwire, 12f, 1f, out _));
    }

    [Test]
    public void Plate_InOpenGroundWithoutBait_IsRejected()
    {
        Assert.IsFalse(TrapPlacementRules.IsPlacementOk(TrapSiteRole.Plate, 24f, 999f, out _));
    }

    [Test]
    public void Plate_NearBait_IsAcceptedEvenInOpenGround()
    {
        Assert.IsTrue(TrapPlacementRules.IsPlacementOk(TrapSiteRole.Plate, 24f, 1.5f, out _));
        Assert.IsTrue(TrapPlacementRules.IsPlacementOk(TrapSiteRole.Bait, 24f, 2.0f, out _));
    }

    [Test]
    public void Plate_FarFromBait_InOpenGround_IsRejected()
    {
        Assert.IsFalse(TrapPlacementRules.IsPlacementOk(TrapSiteRole.Plate, 24f, 8f, out _));
    }

    [Test]
    public void Gate_InOpenGround_NarrowsToTargetWidth()
    {
        TrapPlacementRules.ComputeGate(12f, 12f, 3.4f, 7f, out GateSide left, out GateSide right);
        Assert.AreEqual(1.7f, left.start, 0.001f);
        Assert.AreEqual(7f, left.length, 0.001f);
        Assert.AreEqual(7f, right.length, 0.001f);
        Assert.IsFalse(left.sealedByBlocker); // 끝이 열려 있어 돌아갈 수는 있다 (그래서 줄은 7m)
    }

    [Test]
    public void Gate_ShortensWhenWallIsNear()
    {
        // 왼쪽 4m에 벽: 입구 가장자리(1.7m)에서 벽까지 2.3m만 막으면 완전히 막힌다
        TrapPlacementRules.ComputeGate(4f, 12f, 3.4f, 7f, out GateSide left, out _);
        Assert.AreEqual(2.3f, left.length, 0.001f);
        Assert.IsTrue(left.sealedByBlocker);
    }

    [Test]
    public void Gate_NotNeededWhenAlreadyNarrow()
    {
        TrapPlacementRules.ComputeGate(1.6f, 1.7f, 3.4f, 7f, out GateSide left, out GateSide right);
        Assert.AreEqual(0f, left.length, 0.001f);
        Assert.AreEqual(0f, right.length, 0.001f);
    }

    [Test]
    public void BoulderStrike_CoversWalkwayOnlyAfterGate()
    {
        // 열린 땅(반 폭 12m)은 맞는 구역(1.8m)이 못 덮는다. 입구로 좁힌 길(반 폭 1.7m)은 덮는다.
        Assert.IsFalse(TrapPlacementRules.StrikeCoversWalkway(12f, TrapPlacementRules.BoulderStrikeHalfWidth));
        Assert.IsTrue(TrapPlacementRules.StrikeCoversWalkway(TrapPlacementRules.MaxTripwireGap * 0.5f, TrapPlacementRules.BoulderStrikeHalfWidth));
    }

    [Test]
    public void DistanceToNearest_ReturnsLargeWhenNoBait()
    {
        Assert.AreEqual(999f, TrapPlacementRules.DistanceToNearest(0f, 0f, null));
        Assert.AreEqual(5f, TrapPlacementRules.DistanceToNearest(0f, 0f, new[] { 3f, 4f, 30f, 40f }), 0.001f);
    }
}
