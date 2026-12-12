// =============================================================================
// MirageRoleCardView.cs
// 역할: 내가 신기루일 때만 오른쪽 위(비밀 의뢰 아래)에 한 줄로 보여 준다.
//       예: "당신은 신기루 · 승리: 절반 이하만 탈출"
//           "[B] 가짜 함정 심기 2/2"  (둘째 줄: 이번 지역에 남은 방해 횟수)
// 붙이는 곳: HUD 캔버스 아래 "MirageRoleCard" 글자 오브젝트 (보상 시스템 만들기 도구가 만든다).
//
// 이 화면은 정하거나 판정하지 않는다. 서버 역할(MirageRoleAuthority)이 나에게만 보낸 값을 보여 준다 (CLAUDE.md 7번).
// 신기루가 아니면 아무것도 보이지 않는다 (남이 화면을 훔쳐봐도 "없음"과 "아직 안 정함"이 같아 보이게).
// 글자는 값이 바뀔 때와 언어를 바꿀 때만 고친다 (Update 없음).
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class MirageRoleCardView : MonoBehaviour
{
    [SerializeField, Tooltip("신기루 역할 한 줄 글자")]
    private Text cardText;

    private MirageWinCondition condition = MirageWinCondition.None;
    private int target;
    private int plantsLeft = -1; // -1 = 아직 모름 (둘째 줄을 안 보인다)
    private int plantsMax;

    private void Awake()
    {
        cardText.enabled = false;
    }

    private void OnEnable()
    {
        Localization.LanguageChanged += Refresh;
    }

    private void OnDisable()
    {
        Localization.LanguageChanged -= Refresh;
    }

    public void ShowRole(MirageWinCondition newCondition, int newTarget)
    {
        condition = newCondition;
        target = newTarget;
        Refresh();
    }

    public void Clear()
    {
        condition = MirageWinCondition.None;
        plantsLeft = -1;
        Refresh();
    }

    /// <summary>이번 지역에 남은 "가짜 함정 심기" 횟수 (서버가 나에게만 보낸 값).</summary>
    public void SetPlantsLeft(int left, int max)
    {
        plantsLeft = left;
        plantsMax = max;
        Refresh();
    }

    private void Refresh()
    {
        if (cardText == null)
        {
            return;
        }
        if (condition == MirageWinCondition.None)
        {
            cardText.enabled = false;
            return;
        }
        // 번역표 키: mirage.win.1 ~ 4 ({0} = 목표 숫자). 역할을 받을 때만 만드는 글자라 괜찮다.
        string goal = string.Format(Localization.Get("mirage.win." + (int)condition), target);
        string roleLine = string.Format(Localization.Get("mirage.card"), goal);
        cardText.text = plantsLeft >= 0
            ? roleLine + "\n" + string.Format(Localization.Get("mirage.plant.card"), plantsLeft, plantsMax)
            : roleLine;
        cardText.enabled = true;
    }
}
