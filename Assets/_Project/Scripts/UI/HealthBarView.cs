// =============================================================================
// HealthBarView.cs
// 역할: 화면 왼쪽 위 체력 막대. 맞으면 채움이 바로 줄고, 깎인 부분은 연한 "잔상"으로 남았다가 천천히 따라 줄어든다.
//       얼마나 깎였는지 한눈에 보이게 하려는 것이다. 막대 위에 "체력 75 / 100" 숫자도 같이 보여 준다.
// 붙이는 곳: HUD Canvas 안의 체력 막대 오브젝트. 플레이어 체력, 채움(fill), 잔상(trail) 이미지, 숫자 글자를 연결한다.
//
// 숫자 글자 모양("체력 {0} / {1}")은 번역표(Localization)의 hud.health 키에서 가져온다.
//
// 막대 길이는 Image의 Filled 기능 대신 RectTransform의 오른쪽 끝(anchorMax.x)을 바꿔서 줄인다.
// 이유: Filled는 스프라이트 그림이 있어야 동작하는데, 이 막대는 그림 없이 색 네모만 써서 용량을 아낀다.
//
// 값이 바뀔 때만 다시 그리고, 잔상이 움직이는 동안에만 Update가 일한다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class HealthBarView : MonoBehaviour
{
    [Header("연결")]
    [SerializeField, Tooltip("체력을 읽어 올 플레이어")]
    private PlayerHealth playerHealth;

    [SerializeField, Tooltip("현재 체력만큼 채워지는 막대")]
    private Image fill;

    [SerializeField, Tooltip("깎인 부분을 잠깐 보여 주는 잔상 막대 (fill 뒤에 깔린다)")]
    private Image trail;

    [SerializeField, Tooltip("막대 위에 겹쳐 보이는 숫자 글자 (예: 체력 75 / 100). 비워 두면 숫자 없이 막대만")]
    private Text valueText;

    private const string ValueFormatKey = "hud.health";
    private string valueFormat; // 번역된 글자 틀을 기억해 둔다 (숫자가 바뀔 때마다 번역표를 찾지 않으려고)

    [Header("잔상")]
    [SerializeField, Tooltip("맞은 뒤 잔상이 줄어들기 시작하기까지 기다리는 시간 (초)")]
    private float trailDelay = 0.45f;

    [SerializeField, Tooltip("잔상이 줄어드는 빠르기 (초당 막대 전체 길이 비율)")]
    private float trailShrinkSpeed = 0.6f;

    [Header("색 (채도 낮게, 눈 피로 없게)")]
    [SerializeField, Tooltip("체력이 넉넉할 때 막대 색")]
    private Color healthyColor = new Color(0.58f, 0.68f, 0.48f); // 바랜 이끼 초록

    [SerializeField, Tooltip("체력이 적을 때 막대 색")]
    private Color lowColor = new Color(0.80f, 0.46f, 0.34f);     // 바랜 녹 빛 (빨강이지만 눈이 덜 피곤하게)

    [SerializeField, Tooltip("이 비율보다 적으면 '체력 적음' 색으로 바뀐다 (0.3 = 30%)")]
    private float lowHealthRatio = 0.3f;

    private RectTransform fillRect;
    private RectTransform trailRect;
    private float trailRatio = 1f;
    private float fillRatio = 1f;
    private float trailWaitUntil;

    private void Awake()
    {
        if (fill != null)
        {
            fillRect = fill.rectTransform;
        }
        if (trail != null)
        {
            trailRect = trail.rectTransform;
        }
    }

    private void OnEnable()
    {
        if (playerHealth == null || fillRect == null || trailRect == null)
        {
            Debug.LogWarning("[HealthBarView] 연결 칸이 비어 있습니다. Mirage Crew → Build Test Map으로 다시 만들어 보세요.");
            enabled = false;
            return;
        }

        playerHealth.HealthChanged += OnHealthChanged;
        Localization.LanguageChanged += OnLanguageChanged;
        valueFormat = Localization.Get(ValueFormatKey);
        RedrawNow();
    }

    // 게임 시작 때 이 OnEnable이 PlayerHealth.Awake(체력을 최대로 채우는 곳)보다 먼저 불릴 수 있다.
    // 그러면 체력이 0으로 읽혀 막대가 빈 채로 시작한다. 모든 Awake가 끝난 뒤인 Start에서 한 번 더 그린다.
    private void Start()
    {
        RedrawNow();
    }

    // 지금 체력으로 막대와 잔상을 잔상 효과 없이 바로 맞춘다.
    private void RedrawNow()
    {
        fillRatio = GetRatio(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        trailRatio = fillRatio;
        ApplyFill();
        SetWidth(trailRect, trailRatio);
        ShowValue(playerHealth.CurrentHealth, playerHealth.MaxHealth);
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.HealthChanged -= OnHealthChanged;
        }
        Localization.LanguageChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged()
    {
        valueFormat = Localization.Get(ValueFormatKey);
        ShowValue(playerHealth.CurrentHealth, playerHealth.MaxHealth);
    }

    private void ShowValue(int current, int max)
    {
        if (valueText != null)
        {
            // 체력이 바뀔 때만 불리므로 문자열을 만들어도 괜찮다 (매 프레임이 아님).
            valueText.text = string.Format(valueFormat, current, max);
        }
    }

    private void OnHealthChanged(int current, int max)
    {
        float newRatio = GetRatio(current, max);

        if (newRatio < fillRatio)
        {
            // 줄었으면: 잔상은 그 자리에 잠깐 남겨 둔다.
            trailWaitUntil = Time.time + trailDelay;
        }
        else
        {
            // 늘었으면(부활, 회복): 잔상도 같이 바로 맞춘다.
            trailRatio = newRatio;
            SetWidth(trailRect, trailRatio);
        }

        fillRatio = newRatio;
        ApplyFill();
        ShowValue(current, max);
    }

    private void Update()
    {
        // 잔상이 이미 따라잡았으면 할 일이 없다. (값 비교 하나라서 매 프레임 해도 가볍다)
        if (trailRatio <= fillRatio || Time.time < trailWaitUntil)
        {
            return;
        }

        trailRatio = Mathf.MoveTowards(trailRatio, fillRatio, trailShrinkSpeed * Time.deltaTime);
        SetWidth(trailRect, trailRatio);
    }

    private void ApplyFill()
    {
        SetWidth(fillRect, fillRatio);
        fill.color = fillRatio <= lowHealthRatio ? lowColor : healthyColor;
    }

    private static float GetRatio(int current, int max)
    {
        return max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
    }

    // 막대의 오른쪽 끝을 ratio 위치로 옮긴다. 왼쪽 끝(anchorMin.x = 0)은 고정.
    private static void SetWidth(RectTransform rect, float ratio)
    {
        Vector2 anchorMax = rect.anchorMax;
        anchorMax.x = ratio;
        rect.anchorMax = anchorMax;
    }
}
