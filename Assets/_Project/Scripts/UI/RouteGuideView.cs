// =============================================================================
// RouteGuideView.cs
// 역할: 유물 길잡이. 야영지에 바친 유물 조각이 "이 지역에서 가야 할 길"을 밝혀 주는 화살표다.
//       바친 칸 수가 1이면 화살표만, 2 이상이면 목표까지의 거리(m)도 보인다. 바친 것이 없으면 아무것도 안 보인다.
// 붙이는 곳: HUD 캔버스 아래 오브젝트 (원정 맵 빌더가 만든다). 화살표 이미지와 거리 글자를 연결한다.
//
// 어디를 가리키나: 판 진행(RunDirector)의 "지금 향하는 곳"(다음 캠프나 탈출구). 모두가 아는 목표라 숨길 정보가 아니고,
//   칸 수는 서버 역할(RewardAuthority)이 정해서 모두에게 알려 준다.
// 화살표는 내 카메라가 보는 방향 기준으로 돈다 (위쪽 = 정면). 높이는 보지 않는다.
//
// 성능: 길잡이가 켜져 있을 때만 Update를 돈다. 거리 글자는 미터 숫자가 바뀔 때만 새로 만든다 (가비지 최소).
// 눈 피로: 반투명한 은은한 색, 깜빡임이 없다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class RouteGuideView : MonoBehaviour
{
    [Header("연결 (원정 맵 빌더가 채움)")]
    [SerializeField, Tooltip("유물 상태를 알려 주는 보상 서버 역할")]
    private RewardAuthority rewards;

    [SerializeField, Tooltip("지금 향하는 곳을 아는 판 진행")]
    private RunDirector director;

    [SerializeField, Tooltip("돌아가는 화살표 이미지 (이 스크립트가 삼각형 그림을 만들어 넣는다)")]
    private Image arrowImage;

    [SerializeField, Tooltip("거리 글자 (칸 수가 2 이상일 때만 보임)")]
    private Text distanceText;

    [Header("규칙")]
    [SerializeField, Min(1), Tooltip("이 칸 수부터 거리(m)도 보인다")]
    private int distanceFromSegments = 2;

    private Transform viewTransform;
    private Sprite arrowSprite;
    private Texture2D arrowTexture;
    private int activeSegments;
    private int lastShownMeters = -1;

    private void Awake()
    {
        BuildArrowSprite();
        SetVisible(false);
    }

    private void OnEnable()
    {
        if (rewards != null)
        {
            rewards.RelicStatusChanged += OnRelicStatusChanged;
            // 이미 밝아진 상태에서 켜지는 경우를 위해 현재 값을 한 번 읽는다.
            OnRelicStatusChanged(rewards.RelicDeliveredCount, rewards.RelicTotalCount, rewards.RelicPendingSegments, rewards.RelicActiveSegments);
        }
    }

    private void OnDisable()
    {
        if (rewards != null)
        {
            rewards.RelicStatusChanged -= OnRelicStatusChanged;
        }
    }

    private void OnDestroy()
    {
        // 직접 만든 그림은 우리가 지운다 (남기면 메모리가 샌다).
        if (arrowSprite != null)
        {
            Destroy(arrowSprite);
        }
        if (arrowTexture != null)
        {
            Destroy(arrowTexture);
        }
    }

    private void OnRelicStatusChanged(int delivered, int total, int pending, int active)
    {
        activeSegments = active;
        lastShownMeters = -1;
        SetVisible(active > 0);
    }

    private void Update()
    {
        if (activeSegments <= 0 || director == null)
        {
            return;
        }
        if (viewTransform == null)
        {
            // 카메라는 처음 필요할 때 한 번만 찾아 둔다 (매 프레임 Camera.main을 부르지 않는다).
            Camera main = Camera.main;
            if (main == null)
            {
                return;
            }
            viewTransform = main.transform;
        }

        Vector3 toTarget = director.TargetPosition - viewTransform.position;
        toTarget.y = 0f;
        Vector3 forward = viewTransform.forward;
        forward.y = 0f;
        if (toTarget.sqrMagnitude < 0.01f || forward.sqrMagnitude < 0.0001f)
        {
            return;
        }
        // 정면에서 목표까지 시계 방향으로 몇 도인지. UI 회전은 반시계가 +라서 부호를 뒤집는다.
        float angle = Vector3.SignedAngle(forward, toTarget, Vector3.up);
        arrowImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -angle);

        if (activeSegments >= distanceFromSegments && distanceText != null)
        {
            int meters = Mathf.RoundToInt(toTarget.magnitude);
            if (meters != lastShownMeters)
            {
                lastShownMeters = meters;
                distanceText.text = string.Format(Localization.Get("relic.guide.distance"), meters);
            }
        }
    }

    private void SetVisible(bool visible)
    {
        if (arrowImage != null)
        {
            arrowImage.gameObject.SetActive(visible);
        }
        if (distanceText != null)
        {
            distanceText.gameObject.SetActive(visible && activeSegments >= distanceFromSegments);
        }
    }

    // 위쪽을 가리키는 삼각형 그림 (64x64)을 만든다. 파일 에셋을 따로 두지 않으려고 코드로 그린다.
    private void BuildArrowSprite()
    {
        const int size = 64;
        arrowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        arrowTexture.filterMode = FilterMode.Bilinear;
        Color32 clear = new Color32(255, 255, 255, 0);
        Color32 solid = new Color32(255, 255, 255, 255);
        for (int y = 0; y < size; y++)
        {
            // 위로 갈수록 좁아지는 삼각형: 맨 아래 폭 100%, 맨 위 폭 0%
            float halfWidth = (1f - y / (float)(size - 1)) * (size * 0.45f);
            for (int x = 0; x < size; x++)
            {
                bool inside = Mathf.Abs(x - (size - 1) * 0.5f) <= halfWidth;
                arrowTexture.SetPixel(x, size - 1 - y, inside ? solid : clear);
            }
        }
        arrowTexture.Apply();
        arrowSprite = Sprite.Create(arrowTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
        if (arrowImage != null)
        {
            arrowImage.sprite = arrowSprite;
        }
    }
}
