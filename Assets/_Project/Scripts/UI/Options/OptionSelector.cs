// =============================================================================
// OptionSelector.cs
// 역할: 옵션 메뉴의 "고르기" 한 줄.  [항목 이름]      <   지금 값   >
//       화살표를 누르면 다음/이전 값으로 넘어간다. 켬/끔, 창 모드, 해상도처럼 정해진 몇 개 중 하나를 고를 때 쓴다.
// 붙이는 곳: 옵션 메뉴의 한 줄 오브젝트. OptionsMenuBuilder가 만들고 연결한다.
//
// 왜 드롭다운 대신 화살표인가:
//   드롭다운은 펼침 목록 오브젝트가 많이 필요하고, 나중에 게임패드로 고르기도 번거롭다.
//   화살표 방식은 단순하고 가볍고, 게임패드 좌우 버튼에 그대로 대응한다.
// =============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class OptionSelector : MonoBehaviour
{
    [SerializeField, Tooltip("이전 값으로 가는 버튼 (<)")]
    private Button previousButton;

    [SerializeField, Tooltip("다음 값으로 가는 버튼 (>)")]
    private Button nextButton;

    [SerializeField, Tooltip("지금 고른 값을 보여 줄 글자")]
    private Text valueText;

    /// <summary>사람이 화살표로 값을 바꿨을 때만 불린다. (코드로 SetChoices 할 때는 안 불림)</summary>
    public event Action<int> IndexChanged;

    // 보여 줄 값 이름들. 페이지가 번역된 글자로 채워 준다.
    private readonly List<string> choices = new List<string>();
    private int currentIndex;
    private string placeholder = "";

    public int CurrentIndex => currentIndex;

    private void Awake()
    {
        previousButton.onClick.AddListener(SelectPrevious);
        nextButton.onClick.AddListener(SelectNext);
    }

    /// <summary>
    /// 고를 수 있는 값 목록과 지금 값을 정한다. index가 -1이면 목록에 없는 값이라는 뜻이고 placeholderLabel을 보여 준다.
    /// (예: 그래픽 프리셋이 "사용자 지정"일 때. 사용자 지정은 화살표로 고르는 값이 아니라 세부 항목을 바꾸면 저절로 되는 값이다)
    /// </summary>
    public void SetChoices(IReadOnlyList<string> labels, int index, string placeholderLabel = "")
    {
        choices.Clear();
        for (int i = 0; i < labels.Count; i++)
        {
            choices.Add(labels[i]);
        }
        placeholder = placeholderLabel;
        currentIndex = Mathf.Clamp(index, -1, choices.Count - 1);
        RefreshText();
    }

    /// <summary>화살표를 누를 수 있는지 (예: 수직동기화가 켜지면 프레임 제한을 못 바꾸게)</summary>
    public void SetInteractable(bool isInteractable)
    {
        previousButton.interactable = isInteractable;
        nextButton.interactable = isInteractable;
        // 못 바꾸는 줄은 글자를 흐리게 해서 바로 알아보게 한다.
        valueText.canvasRenderer.SetAlpha(isInteractable ? 1f : 0.4f);
    }

    private void SelectPrevious()
    {
        if (choices.Count == 0)
        {
            return;
        }
        // 맨 앞에서 누르면 맨 끝으로 돌아간다. (-1에서 누르면 맨 끝)
        currentIndex = currentIndex <= 0 ? choices.Count - 1 : currentIndex - 1;
        RefreshText();
        IndexChanged?.Invoke(currentIndex);
    }

    private void SelectNext()
    {
        if (choices.Count == 0)
        {
            return;
        }
        currentIndex = (currentIndex + 1) % choices.Count;
        RefreshText();
        IndexChanged?.Invoke(currentIndex);
    }

    private void RefreshText()
    {
        valueText.text = currentIndex >= 0 && currentIndex < choices.Count ? choices[currentIndex] : placeholder;
    }
}
