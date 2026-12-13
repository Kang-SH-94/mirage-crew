// =============================================================================
// ExileVoteView.cs
// 역할: 야영지 추방 투표의 화면 안내.
//   - 투표 띠 (화면 위 가운데): "추방 투표 · 21초 · 3/5명 냄" + 어떻게 내는지 한 줄
//   - 결과 (같은 띠에 몇 초): "대원 3 추방 (4표)" / "아무도 추방되지 않았다 (가장 많은 표 2, 필요 3)"
//   - 내가 추방됐으면 오른쪽 위에 계속 남는 한 줄: "길 잃은 자 · 야영지를 쓸 수 없다 · 탈출구에 닿으면 기여도"
// 붙이는 곳: HUD 캔버스의 ExileVoteBanner 오브젝트 (추방 투표 만들기 도구가 만든다).
//
// 화면 자리 (CLAUDE.md 9번 "글자가 겹치지 않게"):
//   띠: 가운데 기준 위 326~454px (= 화면 위에서 86~214px), 폭 560, 세 줄 (제목 / 안내 / 받은 표 수). 위쪽 띠(목표·네트워크, 위에서 8~76px)보다 아래,
//       신기루 열기 안내(가운데 위 290, 위에서 222~278px)보다 위. 오른쪽 위 골드·의뢰·신기루 줄과 가로로 떨어져 있다
//       (16:9에서 x 680~1240 vs 1370~, 16:10에서 584~1144 vs 1178~). 탐험가 기록 종이(위에서 200~)는 투표 중에 열리지 않는다(ExplorerJournal).
//   길 잃은 자 줄: 오른쪽 위에서 196~228px, 폭 520. 신기루 두 줄(128~192px) 바로 아래, 길잡이 화살표(가운데 높이)보다 위.
// 표시만 한다. 판정은 ExileVoteAuthority가 하고 받은 값만 보여 준다 (CLAUDE.md 7번).
// 성능: 초가 바뀔 때만(1초에 한 번) 글자를 새로 만든다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class ExileVoteView : MonoBehaviour
{
    [SerializeField, Tooltip("추방 투표 서버 역할 (상태를 읽는다)")]
    private ExileVoteAuthority authority;

    [SerializeField, Tooltip("투표 띠 전체 (판 + 글자). 투표 중·결과 동안만 켠다")]
    private GameObject banner;

    [SerializeField, Tooltip("띠 첫 줄: 투표 이름, 남은 초, 낸 사람 수 / 결과")]
    private Text titleText;

    [SerializeField, Tooltip("띠 둘째 줄: 어떻게 내는지 / 결과 설명")]
    private Text detailText;

    [SerializeField, Tooltip("띠 셋째 줄: 나에게 들어온 표 수와 건너뛰기 수 (투표 중에만)")]
    private Text countsText;

    [SerializeField, Tooltip("내가 추방됐을 때 오른쪽 위에 남는 한 줄")]
    private Text lostStatusText;

    [SerializeField, Min(1f), Tooltip("결과를 띠에 보여 주는 시간 (초)")]
    private float resultSeconds = 7f;

    [SerializeField, Min(1f), Tooltip("짧은 안내(못 열었음 등)를 띠에 보여 주는 시간 (초)")]
    private float noticeSeconds = 3.5f;

    private float hideTime;
    private bool showingVote;
    private int shownSeconds = -1;
    private int shownCast = -1;
    private bool shownVoted;
    private int shownMine = -1;
    private int shownSkips = -1;

    private void Awake()
    {
        SetBanner(false);
        if (lostStatusText != null)
        {
            lostStatusText.gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        if (authority != null)
        {
            authority.StateChanged += HandleStateChanged;
            authority.CountsChanged += HandleStateChanged;
        }
    }

    private void OnDisable()
    {
        if (authority != null)
        {
            authority.StateChanged -= HandleStateChanged;
            authority.CountsChanged -= HandleStateChanged;
        }
    }

    private void HandleStateChanged()
    {
        if (showingVote && !authority.IsVoteOpen)
        {
            showingVote = false; // 투표가 닫혔다 (결과는 ShowResult가 곧 띠를 채운다)
        }
        if (showingVote)
        {
            RefreshVote(true);
        }
    }

    private void Update()
    {
        if (showingVote)
        {
            RefreshVote(false);
            return;
        }
        if (banner != null && banner.activeSelf && Time.time >= hideTime)
        {
            SetBanner(false);
        }
    }

    // ---------------------------------------------------------------- 서버 역할이 부른다

    public void ShowOpened()
    {
        showingVote = true;
        shownSeconds = -1;
        SetBanner(true);
        RefreshVote(true);
    }

    public void ShowCastResult(bool accepted, bool skip)
    {
        if (!accepted && PlayerInventory.Local != null)
        {
            PlayerInventory.Local.ShowNotice("exile.cast.denied");
        }
        if (showingVote)
        {
            RefreshVote(true);
        }
    }

    public void ShowResult(int exiledSlot, int topVotes, int votesNeeded)
    {
        showingVote = false;
        SetCounts(string.Empty); // 결과에는 받은 표 수 줄을 쓰지 않는다
        if (exiledSlot >= 0)
        {
            // 대원 번호 = 결과 화면과 같은 번호 (1부터). 정체는 말하지 않는다.
            SetTexts(string.Format(Localization.Get("exile.result.title"), exiledSlot + 1, topVotes),
                Localization.Get("exile.result.detail"));
        }
        else
        {
            SetTexts(Localization.Get("exile.result.none"),
                string.Format(Localization.Get("exile.result.noneDetail"), topVotes, votesNeeded));
        }
        SetBanner(true);
        hideTime = Time.time + resultSeconds;
    }

    public void ShowOpenDenied(ExileOpenResult reason)
    {
        string key;
        switch (reason)
        {
            case ExileOpenResult.AlreadyUsedHere: key = "exile.deny.used"; break;
            case ExileOpenResult.AlreadyOpen: key = "exile.deny.open"; break;
            case ExileOpenResult.CannotVote: key = "exile.deny.cannot"; break;
            case ExileOpenResult.TooFewVoters: key = "exile.deny.few"; break;
            case ExileOpenResult.NotMirageMode: key = "exile.deny.mode"; break;
            case ExileOpenResult.NotEnoughHere: key = "exile.deny.majority"; break;
            default: key = "exile.deny.camp"; break;
        }
        if (PlayerInventory.Local != null)
        {
            PlayerInventory.Local.ShowNotice(key);
        }
    }

    public void SetLocalExiled(bool exiled)
    {
        if (lostStatusText == null)
        {
            return;
        }
        lostStatusText.gameObject.SetActive(exiled);
        if (exiled)
        {
            lostStatusText.text = Localization.Get("exile.lost.status");
            if (PlayerInventory.Local != null)
            {
                PlayerInventory.Local.ShowNotice("exile.lost.notice");
            }
        }
    }

    // ---------------------------------------------------------------- 그리기

    // force가 아니면 남은 초·낸 사람 수·내 표가 바뀔 때만 글자를 다시 만든다 (1초에 한 번 정도)
    private void RefreshVote(bool force)
    {
        int seconds = Mathf.Max(0, Mathf.CeilToInt(authority.VoteEndTime - Time.time));
        bool voted = authority.LocalHasVoted || authority.IsLocalExiled;
        int mine = authority.LocalVotesAgainst;
        int skips = authority.SkipVotes;
        if (!force && seconds == shownSeconds && authority.CastCount == shownCast && voted == shownVoted
            && mine == shownMine && skips == shownSkips)
        {
            return;
        }
        shownSeconds = seconds;
        shownCast = authority.CastCount;
        shownVoted = voted;
        shownMine = mine;
        shownSkips = skips;
        bool allVoted = authority.VoterCount > 0 && authority.CastCount >= authority.VoterCount;
        string detailKey = authority.IsLocalExiled ? "exile.vote.howExiled"
            : allVoted ? "exile.vote.final"
            : authority.LocalHasVoted ? "exile.vote.howDone" : "exile.vote.how";
        SetTexts(string.Format(Localization.Get("exile.vote.title"), seconds, authority.CastCount, authority.VoterCount),
            Localization.Get(detailKey));
        SetCounts(string.Format(Localization.Get("exile.vote.counts"), mine, skips));
    }

    private void SetCounts(string text)
    {
        if (countsText != null)
        {
            countsText.text = text;
        }
    }

    private void SetTexts(string title, string detail)
    {
        if (titleText != null)
        {
            titleText.text = title;
        }
        if (detailText != null)
        {
            detailText.text = detail;
        }
    }

    private void SetBanner(bool visible)
    {
        if (banner != null && banner.activeSelf != visible)
        {
            banner.SetActive(visible);
        }
    }
}
