// =============================================================================
// RegionGateTracker.cs
// 역할: 사람마다 따로 지역을 넘나드는 원정에서 "캠프 출구 문(매듭 울타리)을 언제 여는가"를 정하는 규칙 덩어리.
//   규칙 1 (한 지역 앞까지만 자유): 지역 g에 들어가는 문은, 가장 느린 대원이 이미 지역 g-1에 들어가 있어야 열린다.
//          그래서 앞서가는 사람은 가장 느린 사람보다 최대 한 지역 앞까지만 간다.
//   규칙 2 (자동 풀림): 닫힌 문 앞에 누군가 기다린 지 정한 초(기본 3분)가 지나면, 느린 사람이 안 와도 문이 열린다.
//          자리를 비운 사람이나 일부러 늦게 오는 신기루 때문에 판 전체가 멈추지 않게 하려는 장치다.
//   규칙 3: 한 번 열린 문은 다시 닫히지 않는다. 문은 번호 순서대로만 열린다.
//   탈출구는 모두 모이면 바로 끝나고, 일부만 모였어도 3분을 기다렸으면 끝난다 (같은 자동 풀림 규칙).
//
// 번호 약속: 지역은 0부터. 문 g는 "지역 g로 들어가는 문"(g = 1 ~ 지역수-1)이고, 지역 0은 시작 캠프가 이미 안에 있어 문이 없다.
//   대원의 진행(progress) = 지금까지 들어간 지역 중 가장 큰 번호. 처음엔 0.
//
// 붙이는 곳: 붙이지 않는다. 방장(혼자 하기 포함) PC의 RegionGateDirector가 하나 만들어 쓴다.
// 왜 유니티 기능을 안 쓰나: 시간과 인원을 밖에서 숫자로 받아서, 자동 테스트로 규칙을 지킨다 (CLAUDE.md 12번).
// 숨은 정보는 없다: 누가 어느 지역에 들어갔는지와 문이 열렸는지는 모두가 눈으로 보는 정보다.
// =============================================================================

/// <summary>탈출구 판정 결과.</summary>
public enum ExitDecision
{
    /// <summary>아직 아무 일도 없다.</summary>
    None = 0,
    /// <summary>살아 있는 대원이 모두 탈출구에 모였다.</summary>
    AllArrived = 1,
    /// <summary>일부만 모였지만 기다린 지 정한 초가 지났다 (뒤처진 사람은 두고 간다).</summary>
    TimedOut = 2,
}

public class RegionGateTracker
{
    private readonly int regionCount;
    private readonly float unlockWaitSeconds;

    // 문 g를 기다리기 시작한 시각 (-1 = 아무도 안 기다림). 배열은 만들 때 한 번만 만든다.
    private readonly float[] waitStartByGate;
    private float exitWaitStart = -1f;

    /// <summary>다음에 열릴 문 번호 (1부터). 열린 문 개수 = NextGate - 1.</summary>
    public int NextGate { get; private set; } = 1;

    /// <summary>지금까지 열린 문 개수. 문은 순서대로 열려서 "가장 큰 열린 문 번호"와 같다.</summary>
    public int OpenedGateCount => NextGate - 1;

    /// <param name="regionCount">지역 수 (문은 지역수-1 개). 2 미만이면 2로 본다</param>
    /// <param name="unlockWaitSeconds">닫힌 문 앞에서 기다리면 저절로 열리는 초. 0 이하면 자동 풀림을 끈다</param>
    public RegionGateTracker(int regionCount, float unlockWaitSeconds)
    {
        this.regionCount = regionCount < 2 ? 2 : regionCount;
        this.unlockWaitSeconds = unlockWaitSeconds;
        waitStartByGate = new float[this.regionCount];
        ResetAll();
    }

    /// <summary>판을 처음부터 다시 할 때: 모든 문을 닫고 기다린 시간을 지운다.</summary>
    public void ResetAll()
    {
        NextGate = 1;
        exitWaitStart = -1f;
        for (int i = 0; i < waitStartByGate.Length; i++)
        {
            waitStartByGate[i] = -1f;
        }
    }

    /// <summary>
    /// 규칙만으로 지역 g에 들어가도 되는지: 가장 느린 대원이 지역 g-1 이상에 들어가 있는가.
    /// 느린 대원이 아무도 없으면(slowest가 -1) 규칙으로는 열지 않는다 (자동 풀림만 가능).
    /// </summary>
    public static bool RuleAllows(int gate, int slowestProgress)
    {
        return slowestProgress >= 0 && slowestProgress >= gate - 1;
    }

    /// <summary>
    /// 가장 느린 대원의 진행. counted[i]가 false인 대원(유령, 추방된 대원, 연결이 끊긴 대원)은 뺀다.
    /// 셀 사람이 아무도 없으면 -1.
    /// </summary>
    /// <param name="progress">대원마다 들어간 가장 큰 지역 번호</param>
    /// <param name="counted">그 대원을 "느린 사람 계산"에 넣을지</param>
    /// <param name="count">앞에서부터 몇 명이 유효한지 (배열이 더 길어도 된다)</param>
    public static int SlowestProgress(int[] progress, bool[] counted, int count)
    {
        int slowest = int.MaxValue;
        for (int i = 0; i < count; i++)
        {
            if (counted[i] && progress[i] < slowest)
            {
                slowest = progress[i];
            }
        }
        return slowest == int.MaxValue ? -1 : slowest;
    }

    /// <summary>
    /// 이 지역을 켜 둬야 하는지 (방장 PC는 누가 있는 지역은 계속 돌려야 한다).
    /// 켜 두는 곳 = 누군가 들어가 있는 지역 + 문이 이미 열려서 곧 들어갈 수 있는 바로 다음 지역.
    /// 유령도 그 지역 안을 떠돌아서 켜 둔다 (그래서 counted가 아니라 모든 대원을 본다).
    /// </summary>
    public bool IsRegionNeeded(int region, int[] progress, int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (progress[i] == region)
            {
                return true;
            }
            if (progress[i] + 1 == region && region <= OpenedGateCount)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 문 상태를 갱신한다. 0.25초마다 같은 방장 PC가 부른다.
    /// 새로 열린 문이 있으면 그 개수를 돌려준다 (없으면 0). 열린 문 번호는 OpenedGateCount로 읽는다.
    /// </summary>
    /// <param name="now">지금 시각 (초)</param>
    /// <param name="slowestProgress">가장 느린 대원의 진행 (SlowestProgress 결과)</param>
    /// <param name="playersWaitingAtGate">문 번호별로 그 문 앞 캠프에 서 있는 살아 있는 대원 수 (배열 길이는 지역 수 이상)</param>
    public int Tick(float now, int slowestProgress, int[] playersWaitingAtGate)
    {
        int newlyOpened = 0;
        // 문은 순서대로만 열린다: 가장 앞에 닫힌 문 하나씩 보고, 열렸으면 다음 문도 바로 본다
        while (NextGate < regionCount)
        {
            int gate = NextGate;
            bool open = RuleAllows(gate, slowestProgress);

            if (!open)
            {
                // 문 앞에서 누가 기다리는지 본다. 한 명이라도 있으면 시간을 센다. 모두 떠나면 처음부터 다시 센다.
                bool someoneWaiting = gate < playersWaitingAtGate.Length && playersWaitingAtGate[gate] > 0;
                if (!someoneWaiting)
                {
                    waitStartByGate[gate] = -1f;
                }
                else
                {
                    if (waitStartByGate[gate] < 0f)
                    {
                        waitStartByGate[gate] = now;
                    }
                    open = unlockWaitSeconds > 0f && now - waitStartByGate[gate] >= unlockWaitSeconds;
                }
            }

            if (!open)
            {
                break;
            }
            NextGate++;
            newlyOpened++;
        }
        return newlyOpened;
    }

    /// <summary>
    /// 이 문 앞에서 기다린 초 (아무도 안 기다리면 0). 화면에 "곧 풀립니다" 같은 표시를 하고 싶을 때 쓴다.
    /// </summary>
    public float WaitedSeconds(int gate, float now)
    {
        if (gate < 1 || gate >= waitStartByGate.Length || waitStartByGate[gate] < 0f)
        {
            return 0f;
        }
        return now - waitStartByGate[gate];
    }

    /// <summary>
    /// 탈출구 판정. 살아 있는 대원이 모두 모였으면 바로 끝나고,
    /// 일부만 모였으면 기다린 지 정한 초가 지났을 때 끝난다 (3분 규칙을 탈출구에도 같게).
    /// </summary>
    /// <param name="playersAtExit">탈출구 범위 안의 살아 있는 대원 수</param>
    /// <param name="playersAlive">살아 있고 추방되지 않은 대원 수</param>
    public ExitDecision TickExit(float now, int playersAtExit, int playersAlive)
    {
        if (playersAtExit <= 0)
        {
            exitWaitStart = -1f;
            return ExitDecision.None;
        }
        if (playersAtExit >= playersAlive)
        {
            return ExitDecision.AllArrived;
        }
        if (exitWaitStart < 0f)
        {
            exitWaitStart = now;
        }
        if (unlockWaitSeconds > 0f && now - exitWaitStart >= unlockWaitSeconds)
        {
            return ExitDecision.TimedOut;
        }
        return ExitDecision.None;
    }
}
