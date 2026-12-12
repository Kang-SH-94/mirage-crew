// =============================================================================
// RunResultsView.cs
// 역할: 판이 끝났을 때(탈출 후) 모두의 돈과 기여도를 처음 공개하는 결과 화면. 지금은 간단한 임시판.
//         1위  플레이어 1   기여도 40   골드 130
// 붙이는 곳: HUD 캔버스 오브젝트. 창 묶음(panel)과 제목, 순위 글자를 연결한다 (맵 빌더가 만든다).
//
// 이 화면은 순위를 계산하지 않는다. 서버 역할(RewardAuthority.EndRun)이 보낸 숫자만 보여 준다 (CLAUDE.md 7번).
// 판 도중에는 서로의 돈과 기여도를 모르다가 여기서 "너 그렇게 많이 챙겼어?" 하는 반전이 생긴다.
// =============================================================================
using System.Text;
using UnityEngine;
using UnityEngine.UI;

public class RunResultsView : MonoBehaviour
{
    [SerializeField, Tooltip("창 전체 묶음. 보일 때만 켠다")]
    private GameObject panel;

    [SerializeField, Tooltip("\"탐험 결과\" 제목")]
    private Text titleText;

    [SerializeField, Tooltip("순위 줄들을 한 번에 보여 줄 글자")]
    private Text rowsText;

    // 판이 끝날 때 한 번 쓰지만, 다시 열어도 새로 만들지 않게 재사용한다.
    private readonly StringBuilder builder = new StringBuilder(256);

    // 줄 끝에 붙일 글자 (비밀 의뢰 결과 "· 의뢰 성공"). 플레이어 번호 순서. 없으면 아무것도 안 붙인다.
    // 결과와 의뢰 결과가 네트워크로 따로 와서 순서가 바뀔 수 있으니, 둘 중 늦게 온 쪽이 화면을 다시 그린다.
    private string[] rowSuffixes;
    // 두 번째 줄 끝 글자 (신기루 정체 공개 "· 신기루 승리"). 의뢰 결과 뒤에 붙는다.
    private string[] roleSuffixes;
    // 세 번째 줄 끝 글자 (추방 결과 "· 추방됨", "· 길 잃은 자 탈출 +40").
    private string[] exileSuffixes;
    private int[] lastRanking;
    private int[] lastMoney;
    private int[] lastContribution;

    public bool IsShown => panel != null && panel.activeSelf;

    // 결과 화면이 뜰 때마다 알린다 (판 사이에 남는 재화 기록 ExpeditionProgressRecorder가 듣는다)
    public event System.Action Shown;

    private void Awake()
    {
        Hide();
    }

    /// <summary>
    /// 결과를 보여 준다. ranking: 1등부터 플레이어 번호. money/contribution: 플레이어 번호별 값.
    /// </summary>
    public void Show(int[] ranking, int[] money, int[] contribution)
    {
        lastRanking = ranking;
        lastMoney = money;
        lastContribution = contribution;
        string rowFormat = Localization.Get("results.row");
        builder.Clear();
        for (int rank = 0; rank < ranking.Length; rank++)
        {
            int player = ranking[rank];
            if (rank > 0)
            {
                builder.Append('\n');
            }
            // {0} 순위, {1} 플레이어 번호(1부터), {2} 기여도, {3} 골드
            builder.AppendFormat(rowFormat, rank + 1, player + 1, contribution[player], money[player]);
            if (rowSuffixes != null && player < rowSuffixes.Length && !string.IsNullOrEmpty(rowSuffixes[player]))
            {
                builder.Append(rowSuffixes[player]);
            }
            if (roleSuffixes != null && player < roleSuffixes.Length && !string.IsNullOrEmpty(roleSuffixes[player]))
            {
                builder.Append(roleSuffixes[player]);
            }
            if (exileSuffixes != null && player < exileSuffixes.Length && !string.IsNullOrEmpty(exileSuffixes[player]))
            {
                builder.Append(exileSuffixes[player]);
            }
        }
        titleText.text = Localization.Get("results.title");
        rowsText.text = builder.ToString();
        panel.SetActive(true);
        Shown?.Invoke();
    }

    /// <summary>
    /// 줄 끝 글자를 정한다 (비밀 의뢰 결과). 결과가 이미 떠 있으면 다시 그린다.
    /// 화면은 계산하지 않고 받은 글자만 붙인다 (CLAUDE.md 7번).
    /// </summary>
    public void SetRowSuffixes(string[] suffixByPlayer)
    {
        rowSuffixes = suffixByPlayer;
        if (IsShown && lastRanking != null)
        {
            Show(lastRanking, lastMoney, lastContribution);
        }
    }

    /// <summary>
    /// 신기루 정체 공개 글자를 정한다. 결과가 이미 떠 있으면 다시 그린다.
    /// </summary>
    public void SetRoleSuffixes(string[] suffixByPlayer)
    {
        roleSuffixes = suffixByPlayer;
        if (IsShown && lastRanking != null)
        {
            Show(lastRanking, lastMoney, lastContribution);
        }
    }

    /// <summary>추방 결과 글자를 정한다. 결과가 이미 떠 있으면 다시 그린다.</summary>
    public void SetExileSuffixes(string[] suffixByPlayer)
    {
        exileSuffixes = suffixByPlayer;
        if (IsShown && lastRanking != null)
        {
            Show(lastRanking, lastMoney, lastContribution);
        }
    }

    public void Hide()
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }
    }
}
