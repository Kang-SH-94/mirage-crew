// =============================================================================
// RelicProgressTests.cs  (자동 테스트, 에디터 전용)
// 역할: 유물 종류별 보상 규칙과 진행(RelicProgress)이 약속대로 되는지 자동으로 확인한다.
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
// =============================================================================
using NUnit.Framework;

public class RelicProgressTests
{
    private static RelicProgress Create()
    {
        return new RelicProgress(new[] { RelicKind.CrackedMask, RelicKind.StarDisc, RelicKind.IdolHead });
    }

    [Test]
    public void KindsDiffer_InRouteAndWhisper()
    {
        Assert.AreEqual(2, RelicRules.GetRouteSegments(RelicKind.StarDisc), "별자리 원반은 길잡이를 두 칸 밝힌다");
        Assert.AreEqual(1, RelicRules.GetRouteSegments(RelicKind.IdolHead));
        Assert.AreEqual(WhisperKind.WhoIsHallucinating, RelicRules.GetWhisper(RelicKind.CrackedMask));
        Assert.AreEqual(WhisperKind.FakeBreakdown, RelicRules.GetWhisper(RelicKind.IdolHead));
        Assert.AreEqual(WhisperKind.FakeCount, RelicRules.GetWhisper(RelicKind.InscribedTablet));
    }

    [Test]
    public void KindForIndex_CyclesThroughAllKinds()
    {
        for (int i = 0; i < RelicRules.KindCount; i++)
        {
            Assert.AreEqual((RelicKind)i, RelicRules.KindForIndex(i));
            Assert.AreEqual((RelicKind)i, RelicRules.KindForIndex(i + RelicRules.KindCount), "번호가 늘어도 종류가 돌아온다");
        }
        Assert.AreEqual(RelicKind.CrackedMask, RelicRules.KindForIndex(-3), "이상한 번호도 멈추지 않는다");
    }

    [Test]
    public void Deliver_AccumulatesPendingSegments_UntilRegionBegins()
    {
        RelicProgress progress = Create();
        Assert.IsTrue(progress.TryDeliver(0, out RelicDeliveryOutcome first));
        Assert.AreEqual(1, first.routeSegmentsAdded);
        Assert.IsTrue(progress.TryDeliver(1, out RelicDeliveryOutcome second));
        Assert.AreEqual(2, second.routeSegmentsAdded);

        Assert.AreEqual(3, progress.PendingSegments);
        Assert.AreEqual(0, progress.ActiveSegments, "지금 지역의 길잡이는 바뀌지 않는다");

        progress.BeginRegion();
        Assert.AreEqual(3, progress.ActiveSegments, "다음 지역에서 밝아진다");
        Assert.AreEqual(0, progress.PendingSegments);

        progress.BeginRegion();
        Assert.AreEqual(0, progress.ActiveSegments, "바치지 않은 지역은 밝지 않다");
    }

    [Test]
    public void Deliver_SamePieceTwice_IsRejected()
    {
        RelicProgress progress = Create();
        Assert.IsTrue(progress.TryDeliver(0, out _));
        Assert.IsFalse(progress.TryDeliver(0, out _));
        Assert.AreEqual(1, progress.DeliveredCount);
        Assert.IsFalse(progress.TryDeliver(-1, out _));
        Assert.IsFalse(progress.TryDeliver(9, out _));
    }

    [Test]
    public void AllCollected_OpensVaultOnlyOnLastPiece()
    {
        RelicProgress progress = Create();
        progress.TryDeliver(0, out RelicDeliveryOutcome a);
        progress.TryDeliver(2, out RelicDeliveryOutcome b);
        Assert.IsFalse(a.completedAll);
        Assert.IsFalse(b.completedAll);
        Assert.IsFalse(progress.AllCollected);

        progress.TryDeliver(1, out RelicDeliveryOutcome last);
        Assert.IsTrue(last.completedAll);
        Assert.IsTrue(progress.AllCollected);
    }

    [Test]
    public void Reset_StartsOver()
    {
        RelicProgress progress = Create();
        progress.TryDeliver(0, out _);
        progress.BeginRegion();
        progress.Reset();
        Assert.AreEqual(0, progress.DeliveredCount);
        Assert.AreEqual(0, progress.ActiveSegments);
        Assert.IsTrue(progress.TryDeliver(0, out _), "새 판에서는 다시 바칠 수 있다");
    }

    [Test]
    public void EmptyProgress_NeverReportsAllCollected()
    {
        RelicProgress progress = new RelicProgress(null);
        Assert.IsFalse(progress.AllCollected, "유물이 없는 지역에서 보물방이 열리면 안 된다");
    }
}
