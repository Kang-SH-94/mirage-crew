// =============================================================================
// KeyPromptChip.cs
// 역할: 조작 안내 한 칸. 키 모양 그림(키 이름) 또는 마우스 그림 + 짧은 동작 글. 길게 누르는 행동이면
//       키 둘레에 고리가 보이고, 누르는 동안 고리가 시계 방향으로 찬다.
// 붙이는 곳: HUD의 안내 줄(PromptRow) 아래 칸마다 (맵 빌더 RewardSystemBuilder가 만든다). InteractionPromptView가 채운다.
//
// 왜 (2026-12-13 테스트 지적: "조작에 대해서도 너무 텍스트 기반이야"): "[Hold E] 가방에 넣기 · 클릭 던지기 · Q 내려놓기"
//   같은 긴 글 한 줄 대신, 키 그림을 보면 무엇을 누를지 바로 알게 한다 (게임들이 쓰는 "누를 곳 옆 버튼 그림" 방식).
// 성능: 보여 줄 내용이 바뀔 때만 글자를 넣는다. 고리 채우기는 숫자 하나(fillAmount)만 바꾼다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class KeyPromptChip : MonoBehaviour
{
    [SerializeField, Tooltip("키 모양 판 (키 이름을 쓸 때 켠다)")]
    private GameObject keyCap;

    [SerializeField, Tooltip("키 판 위의 키 이름 글자 (E, Q 등)")]
    private Text keyLabel;

    [SerializeField, Tooltip("마우스 왼쪽 버튼 그림 (클릭 행동일 때 켠다)")]
    private GameObject mouseIcon;

    [SerializeField, Tooltip("길게 누르는 행동 표시 고리 (Image 종류 Filled, 원형). 누르는 동안 찬다")]
    private Image holdRing;

    [SerializeField, Tooltip("마우스 그림 아래의 금빛 띠. 마우스를 \"길게 누르는\" 행동일 때만 켠다 (짧은 클릭과 그림이 달라 보이게)")]
    private GameObject mouseHoldMark;

    [SerializeField, Tooltip("마우스 그림 옆의 던지는 호 그림 칸. 돌 던지기 안내에만 쓴다 (짧게 / 멀리가 한눈에 다르게)")]
    private Image throwArc;

    [SerializeField, Tooltip("동작 글 (예: 줍기)")]
    private Text verbText;

    /// <summary>길게 누르기 고리가 보이는지 (진행을 고리로 보여 줄 수 있는지).</summary>
    public bool ShowsHoldRing => gameObject.activeSelf && holdRing.gameObject.activeSelf;

    /// <summary>키 칸을 보인다. mouse가 true면 키 이름 대신 마우스 그림.</summary>
    public void Show(string keyName, bool mouse, bool hold, string verb)
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }
        keyCap.SetActive(!mouse);
        mouseIcon.SetActive(mouse);
        if (!mouse)
        {
            keyLabel.text = keyName;
        }
        if (mouseHoldMark != null)
        {
            // 테스트 지적: "길게 던지기와 그냥 던지기의 아이콘이 똑같아". 길게 누르기는 마우스 밑에 띠를 더 그린다.
            mouseHoldMark.SetActive(mouse && hold);
        }
        holdRing.gameObject.SetActive(hold);
        holdRing.fillAmount = 1f; // 기다리는 동안은 고리 전체가 옅게 보인다 ("길게 누르는 것"이라는 표시)
        verbText.text = verb;
    }

    /// <summary>마우스 그림 옆에 던지는 호 그림을 보인다. null이면 숨긴다.</summary>
    public void SetThrowArc(Sprite sprite)
    {
        if (throwArc == null)
        {
            return;
        }
        throwArc.gameObject.SetActive(sprite != null);
        throwArc.sprite = sprite;
    }

    /// <summary>길게 누르는 중의 진행 0~1. 음수면 다 찬 고리(기본 모양)로 둔다.</summary>
    public void SetHoldProgress(float progress)
    {
        if (holdRing.gameObject.activeSelf)
        {
            holdRing.fillAmount = progress >= 0f ? progress : 1f;
        }
    }

    /// <summary>키·마우스 그림 없이 글만 보이게 한다 (대괄호 없는 상태 알림용).</summary>
    public void HideKey()
    {
        keyCap.SetActive(false);
        mouseIcon.SetActive(false);
        holdRing.gameObject.SetActive(false);
    }

    public void Hide()
    {
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }
}
