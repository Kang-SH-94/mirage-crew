// =============================================================================
// RegionGateTrackerTests.cs  (자동 테스트, 에디터 전용)
// 역할: 사람마다 따로 지역을 넘나드는 규칙(RegionGateTracker)이 약속대로 되는지 확인한다.
// 확인하는 것: 한 지역 앞까지만 열린다, 느린 사람 계산에서 유령·추방자가 빠진다, 3분 기다리면 저절로 열린다,
//              기다리던 사람이 떠나면 시간이 처음부터다, 열린 문은 다시 안 닫힌다, 문은 순서대로 열린다,
//              탈출구는 모두 모이거나 3분 기다리면 끝난다, 판을 다시 시작하면 문이 닫힌다.
// =============================================================================
using NUnit.Framework;

public class RegionGateTrackerTests
{
    private const float Wait = 180f; // 3분

    // 지역 4개 (문 1, 2, 3). 문 앞에 아무도 없는 배열
    private static int[] Nobody() { return new int[4]; }

    private static int[] WaitingAt(int gate)
    {
        int[] waiting = new int[4];
        waiting[gate] = 1;
        return waiting;
    }

    [Test]
    public void Gate_OpensWhenSlowestHasEnteredPreviousRegion()
    {
        RegionGateTracker gates = new RegionGateTracker(4, Wait);

        // 모두 지역 0에 있다: 문 1(지역 1로)은 열린다 (느린 사람 0 >= 1 - 1)
        int opened = gates.Tick(0f, 0, Nobody());

        Assert.AreEqual(1, opened);
        Assert.AreEqual(1, gates.OpenedGateCount);
    }

    [Test]
    public void Gate_StaysClosed_WhenSlowestIsTwoRegionsBehind()
    {
        RegionGateTracker gates = new RegionGateTracker(4, Wait);
        gates.Tick(0f, 0, Nobody()); // 문 1 열림

        // 느린 사람이 아직 지역 0이면 문 2(지역 2로)는 닫혀 있다: 앞선 사람은 한 지역 앞까지만 간다
        int opened = gates.Tick(1f, 0, Nobody());

        Assert.AreEqual(0, opened);
        Assert.AreEqual(1, gates.OpenedGateCount);
    }

    [Test]
    public void Gate_Opens_WhenSlowestCatchesUp()
    {
        RegionGateTracker gates = new RegionGateTracker(4, Wait);
        gates.Tick(0f, 0, Nobody());

        int opened = gates.Tick(10f, 1, Nobody()); // 느린 사람이 지역 1에 들어갔다

        Assert.AreEqual(1, opened);
        Assert.AreEqual(2, gates.OpenedGateCount);
    }

    [Test]
    public void Gate_NeverCloses_EvenIfSlowestProgressDrops()
    {
        RegionGateTracker gates = new RegionGateTracker(4, Wait);
        gates.Tick(0f, 0, Nobody());
        gates.Tick(1f, 1, Nobody()); // 문 2까지 열림

        // 느린 사람이 새로 들어와 진행이 0이 돼도 열린 문은 그대로다
        gates.Tick(2f, 0, Nobody());

        Assert.AreEqual(2, gates.OpenedGateCount);
    }

    [Test]
    public void Gate_AutoUnlocks_AfterWaitingThreeMinutes()
    {
        RegionGateTracker gates = new RegionGateTracker(4, Wait);
        gates.Tick(0f, 0, Nobody()); // 문 1 열림, 이제 문 2가 닫힌 문

        gates.Tick(100f, 0, WaitingAt(2)); // 기다리기 시작
        Assert.AreEqual(0, gates.Tick(279f, 0, WaitingAt(2)), "179초째: 아직 닫혀 있다");
        int opened = gates.Tick(280f, 0, WaitingAt(2)); // 180초째

        Assert.AreEqual(1, opened);
        Assert.AreEqual(2, gates.OpenedGateCount);
    }

    [Test]
    public void Gate_WaitRestarts_WhenNobodyWaitsAnymore()
    {
        RegionGateTracker gates = new RegionGateTracker(4, Wait);
        gates.Tick(0f, 0, Nobody());

        gates.Tick(100f, 0, WaitingAt(2));
        gates.Tick(200f, 0, Nobody());      // 기다리던 사람이 떠났다: 시간을 지운다
        gates.Tick(210f, 0, WaitingAt(2));  // 다시 기다리기 시작
        int opened = gates.Tick(300f, 0, WaitingAt(2)); // 처음부터 따지면 200초지만 다시 센 뒤로는 90초

        Assert.AreEqual(0, opened);
        Assert.AreEqual(1, gates.OpenedGateCount);
    }

    [Test]
    public void Gate_AutoUnlockOff_WhenWaitSecondsIsZero()
    {
        RegionGateTracker gates = new RegionGateTracker(4, 0f);
        gates.Tick(0f, 0, Nobody());

        gates.Tick(100f, 0, WaitingAt(2));
        int opened = gates.Tick(100000f, 0, WaitingAt(2));

        Assert.AreEqual(0, opened);
    }

    [Test]
    public void Gates_OpenInOrder_InOneTick()
    {
        RegionGateTracker gates = new RegionGateTracker(4, Wait);

        // 모두가 지역 2에 와 있는 상태로 처음 계산해도 문은 1, 2, 3 순서로 모두 열린다
        int opened = gates.Tick(0f, 2, Nobody());

        Assert.AreEqual(3, opened);
        Assert.AreEqual(3, gates.OpenedGateCount);
    }

    [Test]
    public void Gate_DoesNotOpenByRule_WhenNobodyIsCounted()
    {
        RegionGateTracker gates = new RegionGateTracker(4, Wait);

        int opened = gates.Tick(0f, -1, Nobody()); // 셀 사람이 없다 (모두 유령 등)

        Assert.AreEqual(0, opened);
    }

    [Test]
    public void SlowestProgress_IgnoresGhostsAndExiled()
    {
        int[] progress = { 3, 1, 0, 2 };
        bool[] counted = { true, true, false, true }; // 지역 0의 대원은 유령

        Assert.AreEqual(1, RegionGateTracker.SlowestProgress(progress, counted, 4));
    }

    [Test]
    public void SlowestProgress_ReturnsMinusOne_WhenNobodyCounts()
    {
        int[] progress = { 0, 0 };
        bool[] counted = { false, false };

        Assert.AreEqual(-1, RegionGateTracker.SlowestProgress(progress, counted, 2));
    }

    [Test]
    public void SlowestProgress_OnlyLooksAtFirstCount()
    {
        int[] progress = { 2, 2, 0 }; // 세 번째 칸은 지난 판의 찌꺼기
        bool[] counted = { true, true, true };

        Assert.AreEqual(2, RegionGateTracker.SlowestProgress(progress, counted, 2));
    }

    [Test]
    public void RegionNeeded_WhereSomeoneIs_AndNextRegionBehindOpenGate()
    {
        RegionGateTracker gates = new RegionGateTracker(4, Wait);
        gates.Tick(0f, 0, Nobody()); // 문 1 열림
        int[] progress = { 0, 0 };

        Assert.IsTrue(gates.IsRegionNeeded(0, progress, 2), "사람이 있는 지역");
        Assert.IsTrue(gates.IsRegionNeeded(1, progress, 2), "문이 열렸으니 곧 들어갈 다음 지역");
        Assert.IsFalse(gates.IsRegionNeeded(2, progress, 2), "문이 닫혀 있고 아무도 없다");
        Assert.IsFalse(gates.IsRegionNeeded(3, progress, 2));
    }

    [Test]
    public void RegionNeeded_PastRegionNobodyLeft_CanTurnOff()
    {
        RegionGateTracker gates = new RegionGateTracker(4, Wait);
        gates.Tick(0f, 2, Nobody()); // 문 1~3 열림
        int[] progress = { 2, 3 };

        Assert.IsFalse(gates.IsRegionNeeded(0, progress, 2));
        Assert.IsFalse(gates.IsRegionNeeded(1, progress, 2));
        Assert.IsTrue(gates.IsRegionNeeded(2, progress, 2));
        Assert.IsTrue(gates.IsRegionNeeded(3, progress, 2));
    }

    [Test]
    public void Exit_EndsImmediately_WhenEveryoneArrived()
    {
        RegionGateTracker gates = new RegionGateTracker(4, Wait);

        Assert.AreEqual(ExitDecision.AllArrived, gates.TickExit(0f, 3, 3));
    }

    [Test]
    public void Exit_WaitsThreeMinutes_WhenOnlySomeArrived()
    {
        RegionGateTracker gates = new RegionGateTracker(4, Wait);

        Assert.AreEqual(ExitDecision.None, gates.TickExit(10f, 1, 3));
        Assert.AreEqual(ExitDecision.None, gates.TickExit(189f, 1, 3));
        Assert.AreEqual(ExitDecision.TimedOut, gates.TickExit(190f, 1, 3));
    }

    [Test]
    public void Exit_NothingHappens_WhenNobodyIsThere()
    {
        RegionGateTracker gates = new RegionGateTracker(4, Wait);

        Assert.AreEqual(ExitDecision.None, gates.TickExit(0f, 0, 3));
        Assert.AreEqual(ExitDecision.None, gates.TickExit(100000f, 0, 0));
    }

    [Test]
    public void ResetAll_ClosesGatesAndClearsWaiting()
    {
        RegionGateTracker gates = new RegionGateTracker(4, Wait);
        gates.Tick(0f, 2, Nobody());
        gates.TickExit(0f, 1, 3);

        gates.ResetAll();

        Assert.AreEqual(0, gates.OpenedGateCount);
        Assert.AreEqual(ExitDecision.None, gates.TickExit(1000f, 1, 3), "기다림도 처음부터");
    }
}
