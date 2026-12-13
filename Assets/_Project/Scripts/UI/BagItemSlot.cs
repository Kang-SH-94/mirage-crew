// =============================================================================
// BagItemSlot.cs
// 역할: 가방 창의 칸 하나(바느질한 주머니 모양). 아이템 그림, 개수(1/2), 단축키 딱지(보급 상자·저울지기 창에서는 값 꼬리표)를 보여 주고,
//       한 번 누르면 "골랐다", 두 번 누르면 "쓴다"를 가방 창(InventoryWindow)에 알린다.
// 붙이는 곳: 가방 창의 칸 오브젝트 (가방 창 만들기 도구 BagWindowBuilder가 만들고 칸 연결을 채운다).
//
// 칸에 무엇이 들어 있는지(종류·개수)는 이 스크립트가 정하지 않는다. 가방 창이 SetContent로 넣어 준다 (보여 주기만).
// 성능: 글자는 SetContent가 불릴 때(개수가 바뀌거나 창을 열 때)만 바꾼다. 매 프레임 하는 일은 없다.
// =============================================================================
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class BagItemSlot : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [Header("연결 (가방 창 만들기 도구가 채움)")]
    [SerializeField, Tooltip("아이템 그림")]
    private Image iconImage;

    [SerializeField, Tooltip("개수 글자 (예: 1/2). 보물 칸은 넘친 개수(+2)를 쓴다")]
    private Text countText;

    [SerializeField, Tooltip("단축키 딱지 묶음 (단축키가 없는 아이템은 꺼 둔다)")]
    private GameObject keyBadge;

    [SerializeField, Tooltip("단축키 딱지 글자 (칸에 드는 도구가 바뀌면 키도 바뀐다)")]
    private Text keyText;

    [SerializeField, Tooltip("골랐을 때 켜지는 금빛 테두리")]
    private Image selectedFrame;

    [SerializeField, Tooltip("마우스를 올렸을 때 켜지는 옅은 밝힘")]
    private Image hoverGlow;

    [SerializeField, Tooltip("칸 아래에 매단 값 꼬리표 묶음 (보급 상자·저울지기 창에서만 쓴다. 가방 창은 비워 둔다)")]
    private GameObject priceTag;

    [SerializeField, Tooltip("값 꼬리표 글자 (예: 20 골드, 못 팔아요)")]
    private Text priceText;

    [Header("모양")]
    [SerializeField, Tooltip("가진 것이 0개일 때 그림 투명도 (흐리게 보여서 '비었음'을 알린다)")]
    [Range(0f, 1f)]
    private float emptyIconAlpha = 0.32f;

    /// <summary>이 칸에 지금 든 아이템 종류 (빈 칸은 None)</summary>
    public ItemKind Kind { get; private set; }

    /// <summary>한 번 눌렀을 때 (칸 골라서 설명 보기)</summary>
    public event Action<BagItemSlot> Clicked;

    /// <summary>두 번 눌렀을 때 (바로 쓰기)</summary>
    public event Action<BagItemSlot> DoubleClicked;

    private void Awake()
    {
        SetSelected(false);
        if (hoverGlow != null)
        {
            hoverGlow.enabled = false;
        }
    }

    /// <summary>칸 내용을 바꾼다. kind가 None이면 빈 칸. countLabel이 null이면 개수 글자를 숨긴다.</summary>
    public void SetContent(ItemKind kind, Sprite icon, bool hasAny, string countLabel)
    {
        Kind = kind;
        if (iconImage != null)
        {
            iconImage.enabled = kind != ItemKind.None;
            iconImage.sprite = icon;
            iconImage.color = hasAny ? Color.white : new Color(1f, 1f, 1f, emptyIconAlpha);
        }
        if (countText != null)
        {
            countText.enabled = countLabel != null;
            if (countLabel != null)
            {
                countText.text = countLabel;
            }
        }
    }

    /// <summary>단축키 딱지. key가 null이면 딱지를 숨긴다.</summary>
    public void SetKeyBadge(string key)
    {
        if (keyBadge != null)
        {
            keyBadge.SetActive(key != null);
        }
        if (key != null && keyText != null)
        {
            keyText.text = key;
        }
    }

    /// <summary>값 꼬리표. label이 null이면 꼬리표를 숨긴다 (빈 칸, 가방 창).</summary>
    public void SetPriceTag(string label)
    {
        if (priceTag != null)
        {
            priceTag.SetActive(label != null);
        }
        if (label != null && priceText != null)
        {
            priceText.text = label;
        }
    }

    public void SetSelected(bool selected)
    {
        if (selectedFrame != null)
        {
            selectedFrame.enabled = selected;
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || Kind == ItemKind.None)
        {
            return;
        }
        // clickCount: 같은 자리를 짧은 간격으로 누른 횟수 (EventSystem이 세어 준다). 2번째 누름이 "두 번 누르기"다.
        Clicked?.Invoke(this);
        if (eventData.clickCount == 2)
        {
            DoubleClicked?.Invoke(this);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (hoverGlow != null)
        {
            hoverGlow.enabled = Kind != ItemKind.None;
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (hoverGlow != null)
        {
            hoverGlow.enabled = false;
        }
    }
}
