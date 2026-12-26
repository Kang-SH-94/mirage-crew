// =============================================================================
// CampMapWindow.cs
// 역할: 야영지 지도 탁자를 누르면 화면에 펼쳐지는 원정 지도 창. 세 지역 그림, 지나온 길과 남은 길,
//       "지금 여기"(이 야영지) 표시, 다음에 갈 길 표시를 보여 준다. Esc 또는 E, 닫기 버튼으로 닫는다.
//       예전에는 탁자를 눌러도 안내 글 한 줄뿐이라 "상호작용해도 아무것도 없다"고 보였다 (테스트 지적).
// 붙이는 곳: HUD 아래 지도 창 Canvas (InventoryUiBuilder가 만든다). 탁자(CampMapTable)가 ShowFor를 부른다.
//
// 지도에는 누구나 아는 정보(길·지역 순서)만 있다. 숨겨진 정보(신기루 정체)는 이 창에 넣지 않는다 (CLAUDE.md 7번).
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class CampMapWindow : GameplayPanel
{
    [Header("연결 (InventoryUiBuilder가 채움)")]
    [SerializeField, Tooltip("지도 그림 칸. 아래 표시들의 자리는 이 칸 안의 비율(0~1)로 잡는다")]
    private RectTransform mapArea;

    [SerializeField, Tooltip("'지금 여기' 표시 (고리 + 글자)")]
    private RectTransform hereMarker;

    [SerializeField, Tooltip("'다음 길' 표시 (화살 + 글자). 이 야영지에서 다음 모이는 곳으로 가는 길 가운데에 놓인다")]
    private RectTransform nextMarker;

    [SerializeField, Tooltip("닫기 버튼")]
    private Button closeButton;

    [SerializeField, Tooltip("지도 위 모이는 곳 자리 (0~1). 순서: 시작 캠프, 캠프 1, 캠프 2, 탈출구. 지도 그림(CampRouteMapTexture)과 같은 값")]
    private Vector2[] waypointPoints;

    private float openedTime;

    protected override void Awake()
    {
        base.Awake();
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(Close);
        }
    }

    /// <summary>waypointIndex = 지금 있는 모이는 곳 번호 (1 = 중간 캠프 1). 창을 열고 표시를 그 자리로 옮긴다.</summary>
    public void ShowFor(int waypointIndex)
    {
        if (waypointPoints == null || waypointPoints.Length == 0 || mapArea == null)
        {
            return;
        }
        int here = Mathf.Clamp(waypointIndex, 0, waypointPoints.Length - 1);
        PlaceAt(hereMarker, waypointPoints[here]);
        if (nextMarker != null)
        {
            bool hasNext = here + 1 < waypointPoints.Length;
            nextMarker.gameObject.SetActive(hasNext);
            if (hasNext)
            {
                PlaceAt(nextMarker, Vector2.Lerp(waypointPoints[here], waypointPoints[here + 1], 0.5f));
            }
        }
        if (Open())
        {
            openedTime = Time.unscaledTime;
        }
    }

    protected override void Update()
    {
        base.Update();
        if (!IsOpen)
        {
            return;
        }
        // E로도 닫는다 (연 키와 같은 키). 연 순간의 같은 입력으로 바로 닫히지 않게 0.3초는 기다린다.
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.eKey.wasPressedThisFrame && Time.unscaledTime - openedTime > 0.3f)
        {
            Close();
        }
    }

    // 지도 칸 안의 비율 자리(0~1)에 표시를 놓는다
    private void PlaceAt(RectTransform marker, Vector2 normalized)
    {
        if (marker == null)
        {
            return;
        }
        Vector2 size = mapArea.rect.size;
        marker.anchoredPosition = new Vector2((normalized.x - 0.5f) * size.x, (normalized.y - 0.5f) * size.y);
    }
}
