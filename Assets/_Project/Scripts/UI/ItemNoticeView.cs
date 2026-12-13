// =============================================================================
// ItemNoticeView.cs
// 역할: 화면 아래쪽에 한 줄 안내를 잠깐 띄운다. ("랜턴 기름을 넣었어요", "나무 조각 +1", "구입했어요" 등)
// 붙이는 곳: HUD 캔버스 오브젝트. 가방(PlayerInventory)과 글자 하나를 연결한다 (야영지 활동 만들기 도구가 만든다).
//
// 눈 피로: 깜빡이지 않고 천천히 사라진다. 새 안내가 오면 이전 것을 바로 덮어쓴다 (글자가 겹치지 않게).
// 성능: 글자가 떠 있는 동안만 Update가 돈다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class ItemNoticeView : MonoBehaviour
{
    [SerializeField, Tooltip("안내를 받을 내 가방")]
    private PlayerInventory inventory;

    [SerializeField, Tooltip("안내 글자")]
    private Text noticeText;

    [SerializeField, Min(0.5f), Tooltip("안내가 떠 있는 시간 (초)")]
    private float showSeconds = 3f;

    [SerializeField, Min(0.1f), Tooltip("사라지는 데 걸리는 시간 (초). 갑자기 꺼지지 않게")]
    private float fadeSeconds = 0.6f;

    private float hideTime;
    private Color baseColor;

    private void Awake()
    {
        baseColor = noticeText.color;
        noticeText.enabled = false;
    }

    // 꺼진 컴포넌트도 알림은 받아야 해서 Start/OnDestroy에서 짝을 맞춘다 (ChestLootPopup과 같은 방식)
    private void Start()
    {
        // Update는 필요할 때만 돈다. 꺼 두는 일은 Awake가 아니라 여기서 한다:
        // Awake에서 끄면 Unity가 Start를 켜질 때까지 부르지 않아, 아래 알림 등록·번호 등록이 영영 안 됐다 (2026-12-13 테스트: 획득 카드·상자 금액 안 뜸).
        enabled = false;
        if (inventory != null)
        {
            inventory.NoticeRaised += Show;
        }
    }

    private void OnDestroy()
    {
        if (inventory != null)
        {
            inventory.NoticeRaised -= Show;
        }
    }

    private void Show(string message)
    {
        noticeText.text = message;
        noticeText.color = baseColor;
        noticeText.enabled = true;
        hideTime = Time.unscaledTime + showSeconds;
        enabled = true;
    }

    private void Update()
    {
        float remaining = hideTime - Time.unscaledTime;
        if (remaining <= 0f)
        {
            noticeText.enabled = false;
            enabled = false;
            return;
        }
        if (remaining < fadeSeconds)
        {
            Color color = baseColor;
            color.a = baseColor.a * (remaining / fadeSeconds);
            noticeText.color = color;
        }
    }
}
