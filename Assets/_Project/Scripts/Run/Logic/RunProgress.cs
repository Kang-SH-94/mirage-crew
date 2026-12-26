// =============================================================================
// RunProgress.cs
// 역할: 한 판(원정)의 진행을 계산하는 "규칙 덩어리". 지금 어디로 모여야 하는지, 초 세기, 출발, 탈출을 정한다.
// 붙이는 곳: 붙이지 않는다. RunDirector(혼자 하기·방장 PC)가 하나 만들어서 쓴다.
//
// 모이는 곳(waypoint) 번호와 지역 번호의 관계 (15분 맵 기준, 모이는 곳 4개 · 지역 3개):
//   모이는 곳 0 = 시작 캠프 출발점   → 출발하면 지역 0(노을 협곡)
//   모이는 곳 1 = 중간 캠프 1        → 출발하면 지역 1(동굴)
//   모이는 곳 2 = 중간 캠프 2        → 출발하면 지역 2(유적)
//   모이는 곳 3 = 탈출구 (마지막)    → 모두 모이면 탈출, 판 끝
//   즉 "모이는 곳 i에서 출발하면 지역 i로 들어간다". 지역 수 = 모이는 곳 수 - 1.
//
// 왜 유니티 기능을 안 쓰나: 시간도 밖에서 숫자로 받는다. 그래서 자동 테스트로 규칙을 확인할 수 있다 (CLAUDE.md 1번).
// 숨은 정보는 없다: 누가 캠프에 있는지는 모두 눈으로 보이는 정보다.
// =============================================================================

public class RunProgress
{
    private readonly int waypointCount;
    private readonly float gatherSeconds;
    private readonly float escapeSeconds;

    /// <summary>지금 향하고 있는(또는 모여 있는) 모이는 곳 번호.</summary>
    public int TargetWaypoint { get; private set; }

    /// <summary>지금 상태 (탐험 중 / 초 세는 중 / 끝).</summary>
    public RunPhase Phase { get; private set; } = RunPhase.Exploring;

    /// <summary>
    /// 지금 탐험 중인 지역 번호. 시작 캠프에서 아직 출발하지 않았으면 -1.
    /// (모이는 곳 i에서 출발하면 지역 i이므로, "지나온 모이는 곳 번호" = TargetWaypoint - 1)
    /// </summary>
    public int CurrentRegion => TargetWaypoint - 1;

    /// <summary>지역 개수.</summary>
    public int RegionCount => waypointCount - 1;

    /// <summary>지금 향하는 곳이 탈출구(마지막 모이는 곳)인지.</summary>
    public bool IsHeadingToExit => TargetWaypoint == waypointCount - 1;

    /// <summary>초 세기가 끝나는 시각 (Phase가 Gathering일 때만 뜻이 있다).</summary>
    public float CountdownEndTime { get; private set; }

    /// <summary>시작 캠프를 출발한 시각. 아직 출발 전이면 -1.</summary>
    public float RunStartTime { get; private set; } = -1f;

    /// <summary>탈출한 시각. 아직이면 -1.</summary>
    public float RunEndTime { get; private set; } = -1f;

    /// <param name="waypointCount">모이는 곳 수 (시작 캠프 + 중간 캠프들 + 탈출구). 2 이상</param>
    /// <param name="gatherSeconds">캠프에 모두 모이고(여럿이면 모두 준비하고) 출발까지 세는 초. 원정 맵은 0 (바로 출발)</param>
    /// <param name="escapeSeconds">탈출구에 모두 모인 뒤 판이 끝날 때까지 세는 초</param>
    public RunProgress(int waypointCount, float gatherSeconds, float escapeSeconds)
    {
        // 모이는 곳이 1개뿐이면 지역이 없어서 판이 안 된다. 실수로 잘못 넣어도 망가지지 않게 2로 올린다.
        this.waypointCount = waypointCount < 2 ? 2 : waypointCount;
        this.gatherSeconds = gatherSeconds < 0f ? 0f : gatherSeconds;
        this.escapeSeconds = escapeSeconds < 0f ? 0f : escapeSeconds;
    }

    /// <summary>
    /// 매번(예: 0.25초마다) 부른다. 지금 모이는 곳 안에 몇 명이 있는지와 방 안 전체 인원을 넘긴다.
    /// 무슨 일이 일어났는지 돌려준다. 한 번에 한 가지 일만 일어난다.
    /// </summary>
    /// <param name="now">지금 시각 (초)</param>
    /// <param name="playersInside">모이는 곳 안에 있는 사람 수</param>
    /// <param name="playersTotal">방 안의 전체 사람 수 (혼자 하기 = 1)</param>
    public RunStep Tick(float now, int playersInside, int playersTotal)
    {
        // 준비 인원을 따로 세지 않는 쪽(예전 호출, 테스트)은 "모두 준비됨"으로 본다
        return Tick(now, playersInside, playersTotal, playersTotal);
    }

    /// <summary>
    /// 출발 준비 인원까지 넘기는 판정. 여럿이 할 때 캠프에서 출발하려면
    /// "모두 캠프 안에 있고 + 모두 출발 준비(깃발에서 E)"를 해야 한다 (2026-12-13 사용자: 10초 기다리기보다 상호작용).
    /// 혼자 하기(전체 1명)와 탈출구는 준비를 보지 않는다: 혼자면 도착이 곧 준비이고, 탈출구는 모이면 끝이다.
    /// </summary>
    /// <param name="playersReady">모이는 곳 안에 있으면서 출발 준비를 한 사람 수</param>
    public RunStep Tick(float now, int playersInside, int playersTotal, int playersReady)
    {
        if (Phase == RunPhase.Finished)
        {
            return RunStep.None;
        }

        // 0명이면 "모두 모였다"가 아니다 (혹시 인원 세기가 잠깐 0이 돼도 출발하지 않게).
        bool everyoneInside = playersTotal > 0 && playersInside >= playersTotal;
        bool readyNeeded = !IsHeadingToExit && playersTotal > 1;
        if (readyNeeded && playersReady < playersTotal)
        {
            // 준비 안 한 사람이 있으면 "아직 다 안 모였다"와 똑같이 친다 (세던 초도 멈춘다)
            everyoneInside = false;
        }

        if (Phase == RunPhase.Exploring)
        {
            if (!everyoneInside)
            {
                return RunStep.None;
            }
            Phase = RunPhase.Gathering;
            CountdownEndTime = now + (IsHeadingToExit ? escapeSeconds : gatherSeconds);
            return RunStep.CountdownStarted;
        }

        // 여기부터는 Phase == Gathering
        if (!everyoneInside)
        {
            // 한 명이라도 나가면 다시 기다린다. 다시 모두 모이면 처음부터 센다.
            Phase = RunPhase.Exploring;
            return RunStep.CountdownCancelled;
        }
        if (now < CountdownEndTime)
        {
            return RunStep.None;
        }

        if (IsHeadingToExit)
        {
            Phase = RunPhase.Finished;
            RunEndTime = now;
            return RunStep.Escaped;
        }

        if (TargetWaypoint == 0)
        {
            RunStartTime = now; // 시작 캠프를 떠나는 순간부터 판 시간을 잰다
        }
        TargetWaypoint++;
        Phase = RunPhase.Exploring;
        return RunStep.Departed;
    }

    /// <summary>
    /// 모두가 지금 목표를 건너뛰고 "다음" 모이는 곳에 이미 와 있을 때 부른다 (예: 시작 깃발에서 기다리지 않고 바로 길을 떠남).
    /// 지금 목표에서 출발한 것으로 치고 목표를 하나 넘긴다. 탈출구로 가는 중이거나 끝났으면 아무것도 안 한다.
    /// 이게 없으면 뒤 캠프의 문이 영영 안 열려 길이 막힌다 (첫 테스트에서 실제로 막혔다).
    /// </summary>
    public bool SkipAhead(float now)
    {
        if (Phase == RunPhase.Finished || IsHeadingToExit)
        {
            return false;
        }
        if (TargetWaypoint == 0)
        {
            RunStartTime = now;
        }
        TargetWaypoint++;
        Phase = RunPhase.Exploring;
        return true;
    }

    /// <summary>출발부터 지금(끝났으면 탈출)까지 걸린 초. 출발 전이면 0.</summary>
    public float GetElapsedSeconds(float now)
    {
        if (RunStartTime < 0f)
        {
            return 0f;
        }
        float end = RunEndTime >= 0f ? RunEndTime : now;
        return end - RunStartTime;
    }
}
