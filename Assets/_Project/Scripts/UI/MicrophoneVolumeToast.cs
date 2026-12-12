// =============================================================================
// MicrophoneVolumeToast.cs
// 역할: 플레이 중 [ ] 키로 마이크 볼륨을 바꾸면 화면 구석에 "마이크 75%"를 잠깐 보여 준다.
// 붙이는 곳: HUD 안의 MicrophoneVolumeToast 오브젝트 (OptionsMenuBuilder가 만든다). 글자(Text)를 연결한다.
//
// 이 오브젝트는 늘 켜 두고 글자(Text)만 켜고 끈다. 오브젝트를 끄면 키 알림을 못 듣기 때문.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class MicrophoneVolumeToast : MonoBehaviour
{
    [SerializeField, Tooltip("볼륨을 보여 줄 글자")]
    private Text volumeText;

    [SerializeField, Min(0.2f), Tooltip("글자를 보여 주는 시간 (초)")]
    private float showSeconds = 1.5f;

    private float hideTime;
    private string format;

    private void Awake()
    {
        volumeText.enabled = false;
    }

    private void OnEnable()
    {
        VoiceChatState.MicrophoneVolumeNudged += Show;
        Localization.LanguageChanged += ClearFormat;
    }

    private void OnDisable()
    {
        VoiceChatState.MicrophoneVolumeNudged -= Show;
        Localization.LanguageChanged -= ClearFormat;
    }

    private void Update()
    {
        // 보이는 동안만 시간을 잰다. 안 보일 때는 bool 하나만 확인하고 끝난다.
        if (volumeText.enabled && Time.unscaledTime >= hideTime)
        {
            volumeText.enabled = false;
        }
    }

    // 키를 누를 때만 불리므로 글자를 새로 만들어도 괜찮다.
    private void Show(float volume)
    {
        format ??= Localization.Get("hud.micVolume"); // ??= : 아직 없을 때만 번역표에서 가져온다
        volumeText.text = string.Format(format, Mathf.RoundToInt(volume * 100f));
        volumeText.enabled = true;
        hideTime = Time.unscaledTime + showSeconds;
    }

    private void ClearFormat()
    {
        format = null;
    }
}
