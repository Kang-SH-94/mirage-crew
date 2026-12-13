// =============================================================================
// RunProgressTests.cs  (자동 테스트, 에디터 전용)
// 역할: 판 진행 규칙(RunProgress)이 약속대로 되는지 자동으로 확인한다.
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
//
// 확인하는 것: 모두 모여야 초를 센다, 한 명이 나가면 멈춘다, 초가 다 되면 다음 지역으로 출발한다,
//              탈출구에서는 판이 끝나고 걸린 시간을 잰다, 끝난 뒤에는 아무 일도 없다.
// =============================================================================
using NUnit.Framework;

public class RunProgressTests
{
    // 모이는 곳 4개 (시작 캠프, 캠프 1, 캠프 2, 탈출구) = 지역 3개. 캠프는 10초, 탈출구는 3초를 센다.
    private static RunProgress CreateRun()
    {
        return new RunProgress(4, 10f, 3f);
    }

    [Test]
    public void Starts_AtStartCamp_BeforeFirstRegion()
    {
        RunProgress run = CreateRun();

        Assert.AreEqual(0, run.TargetWaypoint);
        Assert.AreEqual(-1, run.CurrentRegion);
        Assert.AreEqual(3, run.RegionCount);
        Assert.AreEqual(RunPhase.Exploring, run.Phase);
    }

    [Test]
    public void Countdown_StartsOnlyWhenEveryoneInside()
    {
        RunProgress run = CreateRun();

        Assert.AreEqual(RunStep.None, run.Tick(0f, 1, 3), "3명 중 1명만 왔으면 기다린다");
        Assert.AreEqual(RunStep.None, run.Tick(1f, 2, 3));
        Assert.AreEqual(RunStep.CountdownStarted, run.Tick(2f, 3, 3));
        Assert.AreEqual(RunPhase.Gathering, run.Phase);
        Assert.AreEqual(12f, run.CountdownEndTime, 0.001f);
    }

    [Test]
    public void Countdown_NeverStartsWithZeroPlayers()
    {
        RunProgress run = CreateRun();

        Assert.AreEqual(RunStep.None, run.Tick(0f, 0, 0));
        Assert.AreEqual(RunPhase.Exploring, run.Phase);
    }

    [Test]
    public void Countdown_CancelsWhenSomeoneLeaves_AndRestartsFromFull()
    {
        RunProgress run = CreateRun();
        run.Tick(0f, 2, 2);

        Assert.AreEqual(RunStep.CountdownCancelled, run.Tick(5f, 1, 2));
        Assert.AreEqual(RunPhase.Exploring, run.Phase);

        // 다시 모이면 그때부터 10초를 새로 센다 (남은 시간을 이어서 세지 않는다)
        Assert.AreEqual(RunStep.CountdownStarted, run.Tick(6f, 2, 2));
        Assert.AreEqual(RunStep.None, run.Tick(15.9f, 2, 2));
        Assert.AreEqual(RunStep.Departed, run.Tick(16f, 2, 2));
    }

    [Test]
    public void NewPlayerJoiningDuringCountdown_CancelsIt()
    {
        RunProgress run = CreateRun();
        run.Tick(0f, 1, 1);

        // 초를 세는 중에 친구가 방에 들어왔다 (아직 캠프 밖). 기다려 준다.
        Assert.AreEqual(RunStep.CountdownCancelled, run.Tick(3f, 1, 2));
    }

    [Test]
    public void Depart_MovesToNextRegion_AndStartsClock()
    {
        RunProgress run = CreateRun();
        run.Tick(0f, 1, 1);

        Assert.AreEqual(RunStep.Departed, run.Tick(10f, 1, 1));
        Assert.AreEqual(1, run.TargetWaypoint);
        Assert.AreEqual(0, run.CurrentRegion);
        Assert.AreEqual(RunPhase.Exploring, run.Phase);
        Assert.AreEqual(10f, run.RunStartTime, 0.001f);
        Assert.AreEqual(5f, run.GetElapsedSeconds(15f), 0.001f);
    }

    [Test]
    public void Depart_DoesNotHappenAgainUntilNextCampReached()
    {
        RunProgress run = CreateRun();
        run.Tick(0f, 1, 1);
        run.Tick(10f, 1, 1);

        // 출발 직후에는 아직 캠프 1 밖에 있다 (모이는 곳 안 0명)
        Assert.AreEqual(RunStep.None, run.Tick(11f, 0, 1));
        Assert.AreEqual(1, run.TargetWaypoint);
    }

    [Test]
    public void FullRun_EndsWithEscape_AndMeasuresTime()
    {
        RunProgress run = CreateRun();
        float t = 0f;
        // 시작 캠프, 캠프 1, 캠프 2를 차례로 출발한다
        for (int waypoint = 0; waypoint < 3; waypoint++)
        {
            Assert.AreEqual(RunStep.CountdownStarted, run.Tick(t, 2, 2));
            t += 10f;
            Assert.AreEqual(RunStep.Departed, run.Tick(t, 2, 2));
            t += 100f; // 지역을 탐험하는 시간
        }
        Assert.IsTrue(run.IsHeadingToExit);
        Assert.AreEqual(2, run.CurrentRegion);

        // 탈출구는 3초만 센다
        Assert.AreEqual(RunStep.CountdownStarted, run.Tick(t, 2, 2));
        Assert.AreEqual(RunStep.None, run.Tick(t + 2.9f, 2, 2));
        Assert.AreEqual(RunStep.Escaped, run.Tick(t + 3f, 2, 2));
        Assert.AreEqual(RunPhase.Finished, run.Phase);

        // 출발(10초)부터 탈출(323초)까지
        Assert.AreEqual(t + 3f - 10f, run.GetElapsedSeconds(9999f), 0.001f);
    }

    [Test]
    public void AfterEscape_NothingHappens()
    {
        RunProgress run = new RunProgress(2, 0f, 0f); // 시작 캠프 + 탈출구, 세는 시간 0
        run.Tick(0f, 1, 1);
        run.Tick(0f, 1, 1); // 출발
        run.Tick(1f, 1, 1); // 탈출구 초 세기 시작
        Assert.AreEqual(RunStep.Escaped, run.Tick(1f, 1, 1));

        Assert.AreEqual(RunStep.None, run.Tick(2f, 0, 1));
        Assert.AreEqual(RunStep.None, run.Tick(3f, 1, 1));
        Assert.AreEqual(RunPhase.Finished, run.Phase);
    }

    [Test]
    public void TooFewWaypoints_IsRaisedToTwo()
    {
        RunProgress run = new RunProgress(1, 1f, 1f);

        Assert.AreEqual(1, run.RegionCount);
    }

    [Test]
    public void SkipAhead_FromStartCamp_StartsClockAndTargetsNextCamp()
    {
        RunProgress run = new RunProgress(4, 10f, 3f);

        Assert.IsTrue(run.SkipAhead(5f));
        Assert.AreEqual(1, run.TargetWaypoint);
        Assert.AreEqual(0, run.CurrentRegion);
        Assert.AreEqual(5f, run.RunStartTime);
        // 새 목표(캠프 1)에 모두 있으면 바로 초 세기가 시작된다
        Assert.AreEqual(RunStep.CountdownStarted, run.Tick(5.25f, 1, 1));
    }

    [Test]
    public void SkipAhead_DoesNothing_WhenHeadingToExit()
    {
        RunProgress run = new RunProgress(2, 0f, 0f);
        run.SkipAhead(0f); // 시작 → 탈출구

        Assert.IsFalse(run.SkipAhead(1f));
        Assert.AreEqual(1, run.TargetWaypoint);
    }

    // ---------------------------------------------------------------- 출발 준비 (여럿일 때 캠프 깃발에서 E)

    [Test]
    public void Crew_WaitsUntilEveryoneIsReady_ThenDepartsAtOnce()
    {
        RunProgress run = new RunProgress(4, 0f, 3f); // 원정 맵 기본: 모두 준비하면 0초 뒤 출발

        Assert.AreEqual(RunStep.None, run.Tick(0f, 3, 3, 0), "모두 모였어도 아무도 준비 안 했으면 기다린다");
        Assert.AreEqual(RunStep.None, run.Tick(1f, 3, 3, 2), "3명 중 2명만 준비했으면 기다린다");
        Assert.AreEqual(RunPhase.Exploring, run.Phase);

        Assert.AreEqual(RunStep.CountdownStarted, run.Tick(2f, 3, 3, 3));
        Assert.AreEqual(RunStep.Departed, run.Tick(2.25f, 3, 3, 3), "초를 세지 않고 다음 확인에서 바로 출발한다");
        Assert.AreEqual(1, run.TargetWaypoint);
    }

    [Test]
    public void Crew_SomeoneCancelsReady_StopsDeparture()
    {
        RunProgress run = new RunProgress(4, 2f, 3f); // 준비 뒤 2초를 세는 설정
        run.Tick(0f, 2, 2, 2);

        Assert.AreEqual(RunStep.CountdownCancelled, run.Tick(1f, 2, 2, 1), "한 명이 준비를 취소하면 멈춘다");
        Assert.AreEqual(RunPhase.Exploring, run.Phase);
        Assert.AreEqual(0, run.TargetWaypoint);
    }

    [Test]
    public void Crew_ReadyButNotEveryoneInside_DoesNotDepart()
    {
        RunProgress run = new RunProgress(4, 0f, 3f);

        // 준비 인원은 "캠프 안에서 준비한 사람"만 센다. 두 명이 준비했어도 한 명이 밖이면 출발하지 않는다.
        Assert.AreEqual(RunStep.None, run.Tick(0f, 2, 3, 2));
        Assert.AreEqual(RunPhase.Exploring, run.Phase);
    }

    [Test]
    public void Solo_DoesNotNeedReady()
    {
        RunProgress run = new RunProgress(4, 0f, 3f);

        // 혼자면 깃발을 누르지 않아도 도착하면 출발한다 (매듭은 직접 푼다)
        Assert.AreEqual(RunStep.CountdownStarted, run.Tick(0f, 1, 1, 0));
        Assert.AreEqual(RunStep.Departed, run.Tick(0.25f, 1, 1, 0));
    }

    [Test]
    public void Exit_DoesNotNeedReady_EvenWithCrew()
    {
        RunProgress run = new RunProgress(2, 0f, 3f);
        run.SkipAhead(0f); // 바로 탈출구로

        // 탈출구는 모이기만 하면 탈출까지 센다 (준비 인원 0이어도)
        Assert.AreEqual(RunStep.CountdownStarted, run.Tick(1f, 3, 3, 0));
        Assert.AreEqual(RunStep.Escaped, run.Tick(4f, 3, 3, 0));
    }
}
