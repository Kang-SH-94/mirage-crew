// =============================================================================
// OptionSlider.cs
// 역할: 옵션 메뉴의 "밀대" 한 줄.  [항목 이름]   ━━━━●━━━━   75%
//       볼륨, 밝기, 시야각, 감도처럼 연속된 숫자를 고를 때 쓴다.
// 붙이는 곳: 옵션 메뉴의 한 줄 오브젝트. OptionsMenuBuilder가 만들고 연결한다.
//
// 밀대 값은 "화면에 보이는 정수"로 다룬다 (예: 볼륨 0~100, 시야각 50~90).
// 설정 파일 값(0~1 같은 소수)으로 바꾸는 일은 각 페이지가 한다. 그래야 한 칸이 딱 1%처럼 깔끔하게 움직인다.
// =============================================================================
using System;
using UnityEngine;
using UnityEngine.UI;

public class OptionSlider : MonoBehaviour
{
    public enum ValueFormat
    {
        Plain,    // 60
        Percent,  // 60%
        Signed,   // +20, 0, -20
    }

    [SerializeField, Tooltip("밀대")]
    private Slider slider;

    [SerializeField, Tooltip("지금 값을 숫자로 보여 줄 글자")]
    private Text valueText;

    [SerializeField, Tooltip("숫자 표시 방식")]
    private ValueFormat format = ValueFormat.Percent;

    [SerializeField, Min(1), Tooltip("한 번에 움직이는 칸 크기. 5면 0, 5, 10... 으로만 멈춘다")]
    private int step = 1;

    /// <summary>사람이 밀대를 움직였을 때만 불린다. 값은 화면에 보이는 정수.</summary>
    public event Action<int> ValueChanged;

    private void Awake()
    {
        slider.wholeNumbers = true;
        slider.onValueChanged.AddListener(HandleSliderMoved);
    }

    public void Setup(int min, int max, int stepSize, ValueFormat valueFormat)
    {
        slider.minValue = min;
        slider.maxValue = max;
        step = Mathf.Max(1, stepSize);
        format = valueFormat;
    }

    /// <summary>코드에서 값을 넣는다. ValueChanged는 불리지 않는다 (설정을 읽어 보여 줄 때 쓰므로).</summary>
    public void SetValue(int value)
    {
        slider.SetValueWithoutNotify(value);
        RefreshText(value);
    }

    private void HandleSliderMoved(float rawValue)
    {
        // 칸 크기(step)에 맞춰 반올림한다. 예: step 5에서 73 → 75
        int value = Mathf.RoundToInt(rawValue / step) * step;
        value = Mathf.Clamp(value, (int)slider.minValue, (int)slider.maxValue);
        if (!Mathf.Approximately(value, rawValue))
        {
            slider.SetValueWithoutNotify(value);
        }
        RefreshText(value);
        ValueChanged?.Invoke(value);
    }

    // 숫자 글자는 밀대를 움직일 때만 새로 만든다 (매 프레임 아님). 그래서 문자열을 만들어도 괜찮다.
    private void RefreshText(int value)
    {
        switch (format)
        {
            case ValueFormat.Percent:
                valueText.text = value + "%";
                break;
            case ValueFormat.Signed:
                valueText.text = value > 0 ? "+" + value : value.ToString();
                break;
            default:
                valueText.text = value.ToString();
                break;
        }
    }
}
