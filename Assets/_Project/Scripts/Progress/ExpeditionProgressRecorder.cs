// =============================================================================
// ExpeditionProgressRecorder.cs
// 역할: 판이 끝나 결과 화면이 뜨면, 내 골드의 일부를 "기억 조각"(판 사이에 남는 재화)으로 저장하고
//       결과 화면 아래에 "기억 조각 +9 (모은 것 27)" 한 줄을 보여 준다. 혼자 하기면 최고 탈출 시간도 적는다.
// 붙이는 곳: 씬의 RewardSystem 오브젝트 (보상 시스템 만들기 도구가 붙인다).
//
// 내 골드는 서버가 나에게만 보낸 값(PlayerWallet)이다. 남의 골드는 보지 않는다.
// 이 저장은 내 PC에만 있다 (해금은 캐릭터를 강하게 하지 않으므로 서버가 지킬 필요가 적다. 기획서 "판 사이에 남는 재화").
// 판마다 한 번만 기록한다: 결과 화면이 다시 그려져도(의뢰 결과 도착) 두 번 더하지 않는다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class ExpeditionProgressRecorder : MonoBehaviour
{
    [SerializeField, Range(0f, 1f), Tooltip("탈출할 때 내 골드 중 기억 조각으로 남는 비율. 0.1 = 10%. 해금 가격과 함께 정할 값 (기획서 '정할 것')")]
    private float carryRatio = 0.1f;

    [Header("연결 (보상 시스템 만들기 도구가 채운다)")]
    [SerializeField, Tooltip("판 끝 결과 화면 (뜰 때 기록한다)")]
    private RunResultsView resultsView;

    [SerializeField, Tooltip("이 PC의 내 지갑 (서버가 보낸 내 잔액)")]
    private PlayerWallet wallet;

    [SerializeField, Tooltip("결과 화면 아래 한 줄 글자")]
    private Text carryText;

    private RunDirector director;
    private NetworkSessionLauncher launcher;
    private bool recordedThisRun;

    private void Awake()
    {
        director = FindAnyObjectByType<RunDirector>();
        launcher = FindAnyObjectByType<NetworkSessionLauncher>();
        if (carryText != null)
        {
            carryText.text = string.Empty;
        }
    }

    private void OnEnable()
    {
        if (resultsView != null)
        {
            resultsView.Shown += HandleResultsShown;
        }
        if (director != null)
        {
            director.StateChanged += HandleRunStateChanged;
        }
    }

    private void OnDisable()
    {
        if (resultsView != null)
        {
            resultsView.Shown -= HandleResultsShown;
        }
        if (director != null)
        {
            director.StateChanged -= HandleRunStateChanged;
        }
    }

    // 판이 다시 시작되면(실패 뒤, 새 판) 다음 결과를 다시 기록할 수 있게 한다.
    private void HandleRunStateChanged()
    {
        if (director.Phase != RunPhase.Finished)
        {
            recordedThisRun = false;
        }
    }

    private void HandleResultsShown()
    {
        if (recordedThisRun || wallet == null)
        {
            return;
        }
        recordedThisRun = true;

        bool isSolo = launcher == null || launcher.State == NetworkSessionLauncher.SessionState.Offline;
        float seconds = director != null ? director.ElapsedSeconds : 0f;
        ExpeditionProgressSave progress = ExpeditionProgressStore.Current;
        float previousBest = progress.bestSoloEscapeSeconds;
        int carried = progress.RecordEscape(wallet.Money, carryRatio, isSolo, seconds);
        ExpeditionProgressStore.Save();

        if (carryText == null)
        {
            return;
        }
        // 판 끝 한 번이라 글자를 합쳐도 괜찮다
        string line = string.Format(Localization.Get("progress.carry"), carried, progress.memoryShards);
        bool newRecord = isSolo && seconds > 0f && progress.bestSoloEscapeSeconds == seconds
                         && (previousBest <= 0f || seconds < previousBest);
        if (newRecord)
        {
            int total = Mathf.RoundToInt(seconds);
            line += string.Format(Localization.Get("progress.soloBest"), total / 60, total % 60);
        }
        carryText.text = line;
    }
}
