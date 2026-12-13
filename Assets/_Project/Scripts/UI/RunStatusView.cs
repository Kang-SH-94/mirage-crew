// =============================================================================
// RunStatusView.cs
// 역할: 화면 위쪽 가운데에 판 진행 안내를 한 줄로 보여 준다.
//         탐험 중:   "목표: 중간 캠프 1   03:12"
//         모이는 중: "캠프에 모이세요 (2/3)"
//         모두 모임: "출발 준비 1/3" (여럿일 때. 각자 캠프 깃발에서 E를 누르면 늘고, 모두 준비하면 바로 출발)
//         초 세기:   "탈출까지 2초" (캠프 출발은 초를 세지 않는다. 초를 넣으면 "출발까지 7초")
//         탈출:      "탈출 성공! 걸린 시간 14:20"
// 붙이는 곳: HUD 캔버스 안의 글자 오브젝트 (원정 맵 빌더가 만든다). RunDirector와 글자(Text)를 연결한다.
//
// 이 스크립트는 판정하지 않는다. RunDirector가 정한(참가자는 방장이 보낸) 값만 보여 준다 (CLAUDE.md 7번).
// 글자는 "보여 줄 숫자가 바뀔 때만" 새로 만든다. 매 프레임 새 글자를 만들면 메모리가 쌓여 끊긴다 (CLAUDE.md 1번).
// 시계는 1초에 한 번만 글자가 바뀐다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class RunStatusView : MonoBehaviour
{
    [SerializeField, Tooltip("판 진행. 이 값을 읽어서 보여 준다")]
    private RunDirector director;

    [SerializeField, Tooltip("안내 한 줄을 보여 줄 글자")]
    private Text statusText;

    // 번역표 키 (오타를 한곳에서만 고치도록 상수로 둔다)
    private const string GoalKey = "run.goal";                 // "목표: {0}   {1}"
    private const string GatherKey = "run.gather";             // "{0}에 모이세요 ({1}/{2})"
    private const string ReadyKey = "run.ready";               // "출발 준비 {0}/{1}"
    private const string DepartCountdownKey = "run.countdown.depart"; // "출발까지 {0}초"
    private const string EscapeCountdownKey = "run.countdown.escape"; // "탈출까지 {0}초"
    private const string FailedKey = "run.failed";             // "원정 실패… {0}초 뒤 처음부터"
    private const string EscapedKey = "run.escaped";           // "탈출 성공! 걸린 시간 {0}"

    // 지난번에 보여 준 값. 같으면 글자를 다시 만들지 않는다.
    private RunPhase shownPhase = (RunPhase)(-1);
    private int shownTarget = -1;
    private int shownInside = -1;
    private int shownTotal = -1;
    private int shownReady = -1;
    private int shownSeconds = -1;
    private bool dirty = true;

    private void OnEnable()
    {
        Localization.LanguageChanged += MarkDirty;
        if (director != null)
        {
            director.StateChanged += MarkDirty;
        }
        MarkDirty();
    }

    private void OnDisable()
    {
        Localization.LanguageChanged -= MarkDirty;
        if (director != null)
        {
            director.StateChanged -= MarkDirty;
        }
    }

    private void MarkDirty()
    {
        dirty = true;
    }

    private void Update()
    {
        if (director == null || statusText == null)
        {
            return;
        }

        // 초 단위로 바뀌는 숫자 하나만 고른다: 초 세기 중이면 남은 초, 아니면 걸린 시간.
        int seconds = director.Phase == RunPhase.Gathering || director.Phase == RunPhase.Failed
            ? Mathf.CeilToInt(Mathf.Max(0f, director.CountdownEndTime - Time.time))
            : Mathf.FloorToInt(director.ElapsedSeconds);

        if (!dirty
            && director.Phase == shownPhase
            && director.TargetWaypoint == shownTarget
            && director.PlayersInside == shownInside
            && director.PlayersTotal == shownTotal
            && director.PlayersReady == shownReady
            && seconds == shownSeconds)
        {
            return; // 바뀐 게 없다 (대부분의 프레임)
        }
        dirty = false;
        shownPhase = director.Phase;
        shownTarget = director.TargetWaypoint;
        shownInside = director.PlayersInside;
        shownTotal = director.PlayersTotal;
        shownReady = director.PlayersReady;
        shownSeconds = seconds;

        statusText.text = BuildText(seconds);
    }

    // 1초에 한 번 정도만 불린다. 이때 생기는 작은 글자 메모리는 괜찮다.
    private string BuildText(int seconds)
    {
        string placeName = Localization.Get(director.TargetNameKey);
        switch (director.Phase)
        {
            case RunPhase.Failed:
                return string.Format(Localization.Get(FailedKey), seconds);
            case RunPhase.Finished:
                return string.Format(Localization.Get(EscapedKey), FormatClock(seconds));
            case RunPhase.Gathering:
                if (!director.IsHeadingToExit && seconds <= 0)
                {
                    // 캠프 출발은 초를 세지 않아 이 상태가 0.25초쯤만 지난다: "출발까지 0초" 대신 준비 인원을 그대로 둔다
                    return director.IsReadyNeeded
                        ? string.Format(Localization.Get(ReadyKey), director.PlayersReady, director.PlayersTotal)
                        : string.Format(Localization.Get(GoalKey), placeName, FormatClock(Mathf.FloorToInt(director.ElapsedSeconds)));
                }
                return string.Format(Localization.Get(director.IsHeadingToExit ? EscapeCountdownKey : DepartCountdownKey), seconds);
            default:
                // 여럿이 모두 캠프에 모였으면 "출발 준비 1/3": 이제 깃발에서 준비만 하면 된다
                if (director.IsReadyNeeded && director.PlayersInside >= director.PlayersTotal)
                {
                    return string.Format(Localization.Get(ReadyKey), director.PlayersReady, director.PlayersTotal);
                }
                // 누군가 모이는 곳에 들어와 있으면 "모이세요 (2/3)"로 다른 사람을 부른다.
                if (director.PlayersInside > 0 && director.PlayersTotal > 1)
                {
                    return string.Format(Localization.Get(GatherKey), placeName, director.PlayersInside, director.PlayersTotal);
                }
                return string.Format(Localization.Get(GoalKey), placeName, FormatClock(seconds));
        }
    }

    // 초 → "분:초" (예: 754초 → "12:34")
    private static string FormatClock(int totalSeconds)
    {
        int minutes = totalSeconds / 60;
        int secs = totalSeconds % 60;
        return minutes.ToString("00") + ":" + secs.ToString("00");
    }
}
