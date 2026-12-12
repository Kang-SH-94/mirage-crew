// =============================================================================
// ContractCardView.cs
// 역할: 오른쪽 위(골드 아래)에 내 비밀 의뢰를 한 줄로 보여 준다. 예: "비밀 의뢰: 상자 2개 열기 (1/2)"
// 붙이는 곳: HUD 캔버스 아래 "ContractCard" 글자 오브젝트 (보상 시스템 만들기 도구가 만든다).
//
// 이 화면은 의뢰를 정하거나 판정하지 않는다. 서버 역할(ContractAuthority)이 나에게만 보낸 값을 그대로 보여 준다 (CLAUDE.md 7번).
// 내 화면에만 보이고, 남의 화면에는 내 의뢰가 아예 오지 않는다. 디스코드로 말할지는 내 선택이다.
// 글자는 값이 바뀔 때와 언어를 바꿀 때만 고친다 (Update 없음).
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class ContractCardView : MonoBehaviour
{
    [SerializeField, Tooltip("의뢰 한 줄 글자")]
    private Text cardText;

    [SerializeField, Tooltip("의뢰 조건을 채웠을 때 글자 색 (차분한 연두)")]
    private Color doneColor = new Color(0.74f, 0.86f, 0.62f, 1f);

    private Color normalColor;
    private ContractKind kind = ContractKind.None;
    private int target;
    private int progress;

    private void Awake()
    {
        normalColor = cardText.color;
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

    public void ShowContract(ContractKind newKind, int newTarget, int newProgress)
    {
        kind = newKind;
        target = newTarget;
        progress = newProgress;
        Refresh();
    }

    public void Clear()
    {
        kind = ContractKind.None;
        Refresh();
    }

    private void Refresh()
    {
        if (cardText == null)
        {
            return;
        }
        if (kind == ContractKind.None)
        {
            cardText.enabled = false;
            return;
        }
        // 번역표 키: contract.kind.1 ~ 7 ({0} = 목표 숫자). 의뢰를 받거나 진행이 바뀔 때만 만드는 글자라 괜찮다.
        string name = string.Format(Localization.Get("contract.kind." + (int)kind), target);
        bool judgedAtEnd = ContractKindInfo.IsJudgedAtEnd(kind);
        bool done = !judgedAtEnd && progress >= target;
        if (judgedAtEnd)
        {
            cardText.text = string.Format(Localization.Get("contract.card.atEnd"), name);
        }
        else
        {
            cardText.text = string.Format(Localization.Get("contract.card"), name, Mathf.Min(progress, target), target);
        }
        cardText.color = done ? doneColor : normalColor;
        cardText.enabled = true;
    }
}
