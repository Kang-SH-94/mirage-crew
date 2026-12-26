// =============================================================================
// PickupCardView.cs
// 역할: 무언가를 얻었을 때 화면 가운데 아래에 "획득 카드"를 잠깐 띄운다.
//       가방 창과 같은 천·가죽 판 + 바늘땀. 왼쪽 주머니 칸에 물건 그림, 이름(큰 글자), 한 줄 설명, 아래 색 띠(물건 종류 색).
//       유물이면 설명에 효과가 한 줄 들어간다. (2026-12-13 테스트: 나무 조각 카드 그림이 빈 네모로 보이고 가방 창과 모양이 달랐다)
//       (CLAUDE.md 11번: 얻으면 반드시 알린다 — 이름, 설명, 짧은 소리. 소리는 PlayerInventory가 낸다.)
// 붙이는 곳: HUD 캔버스 오브젝트. 가방(PlayerInventory)과 카드 부품을 연결한다 (InventoryUiBuilder가 만든다).
//
// 눈 피로: 깜빡이지 않고 천천히 사라진다. 새 카드가 오면 이전 것을 덮어쓴다 (겹치지 않게 카드는 항상 하나).
// 글자 겹침: 이름·설명은 칸 안에서 글자 크기가 자동으로 줄어든다 (빌더가 resizeTextForBestFit를 켜 둔다).
// 성능: 카드가 떠 있는 동안만 Update가 돈다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class PickupCardView : MonoBehaviour
{
    [SerializeField, Tooltip("안내를 받을 내 가방")]
    private PlayerInventory inventory;

    [SerializeField, Tooltip("카드 전체 (바탕). 안 쓸 때는 꺼 둔다")]
    private GameObject cardRoot;

    [SerializeField, Tooltip("카드 전체 투명도 (사라질 때 바탕·그림·글자를 한꺼번에 줄인다)")]
    private CanvasGroup canvasGroup;

    [SerializeField, Tooltip("물건 그림 칸. 그림이 없는 물건이면 종류 색으로 채운다")]
    private Image iconImage;

    [SerializeField, Tooltip("카드 아래 물건 종류 색 띠")]
    private Image colorBand;

    [SerializeField, Tooltip("물건 이름 글자")]
    private Text titleText;

    [SerializeField, Tooltip("한 줄 설명 글자")]
    private Text descriptionText;

    [SerializeField, Min(0.5f), Tooltip("카드가 떠 있는 시간 (초). 유물은 읽을 말이 길어서 넉넉하게")]
    private float showSeconds = 4f;

    [SerializeField, Min(0.1f), Tooltip("사라지는 데 걸리는 시간 (초)")]
    private float fadeSeconds = 0.8f;

    private float hideTime;

    private void Awake()
    {
        cardRoot.SetActive(false);
    }

    // 꺼진 컴포넌트도 알림은 받아야 해서 Start/OnDestroy에서 짝을 맞춘다 (ItemNoticeView와 같은 방식)
    private void Start()
    {
        // Update는 필요할 때만 돈다. 꺼 두는 일은 Awake가 아니라 여기서 한다:
        // Awake에서 끄면 Unity가 Start를 켜질 때까지 부르지 않아, 아래 알림 등록·번호 등록이 영영 안 됐다 (2026-12-13 테스트: 획득 카드·상자 금액 안 뜸).
        enabled = false;
        if (inventory != null)
        {
            inventory.PickupCardWithKindRaised += Show;
        }
    }

    private void OnDestroy()
    {
        if (inventory != null)
        {
            inventory.PickupCardWithKindRaised -= Show;
        }
    }

    private void Show(string title, string description, Color iconColor, ItemKind iconKind)
    {
        titleText.text = title;
        descriptionText.text = description;
        colorBand.color = iconColor;
        if (iconKind != ItemKind.None)
        {
            // 가방 창과 같은 그림(캐시됨)이라 새 메모리를 만들지 않는다
            iconImage.sprite = ItemIconLibrary.Get(iconKind);
            iconImage.color = Color.white;
        }
        else
        {
            iconImage.sprite = null;
            iconImage.color = iconColor; // 그림이 없는 물건(유물 등)은 색 칸
        }
        canvasGroup.alpha = 1f;
        cardRoot.SetActive(true);
        hideTime = Time.unscaledTime + showSeconds;
        enabled = true;
    }

    private void Update()
    {
        float remaining = hideTime - Time.unscaledTime;
        if (remaining <= 0f)
        {
            cardRoot.SetActive(false);
            enabled = false;
            return;
        }
        if (remaining < fadeSeconds)
        {
            SetAlpha(remaining / fadeSeconds);
        }
    }

    private void SetAlpha(float factor)
    {
        canvasGroup.alpha = factor;
    }
}
