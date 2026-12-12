// =============================================================================
// AudioOptionsPage.cs
// 역할: 옵션 메뉴 "소리" 탭. 전체·효과음·음악 볼륨, 마이크·스피커 장치, 음성 채팅 켜기, 말하기 방식, 마이크 볼륨.
// 붙이는 곳: 옵션 메뉴의 Audio 탭 오브젝트. OptionsMenuBuilder가 만들고 각 줄을 연결한다.
//
// 장치 이름: "기본값"(설정 값 "")일 때 "시스템 기본값" 대신 Windows가 지금 쓰는 실제 장치 이름을 보여 준다
//   (SystemAudioDevices). 이름을 알 수 없으면(Windows가 아닐 때 등) "시스템 기본값"으로 보인다.
// 스피커: Unity는 소리를 늘 Windows 기본 스피커로 내보내고, 게임 안에서 다른 스피커로 보내는 기능이 없다.
//   그래서 지금 쓰는 스피커 이름만 보여 주고 화살표는 흐리게 둔다 (바꾸려면 Windows 소리 설정에서).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class AudioOptionsPage : OptionsPage
{
    [SerializeField] private OptionSlider masterVolumeRow;
    [SerializeField] private OptionSlider sfxVolumeRow;
    [SerializeField] private OptionSlider musicVolumeRow;
    [SerializeField] private OptionSelector microphoneRow;
    [SerializeField] private OptionSelector outputRow;
    [SerializeField] private OptionSelector voiceChatRow;
    [SerializeField] private OptionSelector voiceModeRow;
    [SerializeField] private OptionSlider microphoneVolumeRow;

    // 마이크 목록. 0번은 ""(시스템 기본값), 1번부터 컴퓨터에 연결된 마이크 이름.
    private readonly List<string> microphoneNames = new List<string>();
    private readonly List<string> labels = new List<string>();

    private void Awake()
    {
        masterVolumeRow.Setup(0, 100, 1, OptionSlider.ValueFormat.Percent);
        masterVolumeRow.ValueChanged += value => Draft.masterVolume = value / 100f;
        sfxVolumeRow.Setup(0, 100, 1, OptionSlider.ValueFormat.Percent);
        sfxVolumeRow.ValueChanged += value => Draft.sfxVolume = value / 100f;
        musicVolumeRow.Setup(0, 100, 1, OptionSlider.ValueFormat.Percent);
        musicVolumeRow.ValueChanged += value => Draft.musicVolume = value / 100f;

        microphoneRow.IndexChanged += index => Draft.microphoneDevice = microphoneNames[index];

        voiceChatRow.IndexChanged += index =>
        {
            Draft.voiceChatEnabled = index == 1;
            RefreshVoiceRowsInteractable();
        };
        voiceModeRow.IndexChanged += index => Draft.voiceMode = (VoiceModeOption)index;

        // 마이크 볼륨은 0% ~ 200%, 5%씩. 플레이 중에는 [ ] 키로도 바꿀 수 있다.
        microphoneVolumeRow.Setup(0, Mathf.RoundToInt(SettingsRules.MaxMicrophoneVolume * 100f), 5, OptionSlider.ValueFormat.Percent);
        microphoneVolumeRow.ValueChanged += value => Draft.microphoneVolume = value / 100f;
    }

    public override void Refresh()
    {
        GameSettingsData draft = Draft;
        masterVolumeRow.SetValue(Mathf.RoundToInt(draft.masterVolume * 100f));
        sfxVolumeRow.SetValue(Mathf.RoundToInt(draft.sfxVolume * 100f));
        musicVolumeRow.SetValue(Mathf.RoundToInt(draft.musicVolume * 100f));

        RefreshMicrophones(draft);

        // 스피커: 지금 Windows 기본 스피커 이름 하나만 보여 주고 바꿀 수 없게 한다 (위 설명 참고).
        labels.Clear();
        labels.Add(DefaultDeviceLabel(SystemAudioDevices.GetDefaultSpeakerName()));
        outputRow.SetChoices(labels, 0);
        outputRow.SetInteractable(false);

        voiceChatRow.SetChoices(OnOffLabels(), ToIndex(draft.voiceChatEnabled));

        labels.Clear();
        labels.Add(Localization.Get("options.voiceMode.alwaysOn"));
        labels.Add(Localization.Get("options.voiceMode.pushToTalk"));
        voiceModeRow.SetChoices(labels, (int)draft.voiceMode);

        microphoneVolumeRow.SetValue(Mathf.RoundToInt(draft.microphoneVolume * 100f));
        RefreshVoiceRowsInteractable();
    }

    public override void ResetSection(GameSettingsData draft, GameSettingsData defaults)
    {
        draft.masterVolume = defaults.masterVolume;
        draft.sfxVolume = defaults.sfxVolume;
        draft.musicVolume = defaults.musicVolume;
        draft.microphoneDevice = defaults.microphoneDevice;
        draft.outputDevice = defaults.outputDevice;
        draft.voiceChatEnabled = defaults.voiceChatEnabled;
        draft.voiceMode = defaults.voiceMode;
        draft.microphoneVolume = defaults.microphoneVolume;
    }

    // 음성 채팅을 끄면 말하기 방식은 의미가 없으므로 흐리게 보여 준다.
    private void RefreshVoiceRowsInteractable()
    {
        voiceModeRow.SetInteractable(Draft.voiceChatEnabled);
    }

    // 메뉴를 열 때만 불린다. Microphone.devices는 부를 때마다 새 배열을 만들어서 매 프레임 부르면 안 된다.
    // 목록: 컴퓨터에 연결된 마이크들. 설정 값이 ""(기본값)이면 Windows 기본 마이크와 이름이 같은 줄을 고른 것으로 보여 준다.
    //   그래서 "기본값"을 눌러도 화면에는 지금 실제로 쓰는 마이크 이름이 나온다.
    private void RefreshMicrophones(GameSettingsData draft)
    {
        microphoneNames.Clear();
        labels.Clear();

        string defaultName = SystemAudioDevices.GetDefaultMicrophoneName();
        string[] devices = Microphone.devices;
        int defaultIndex = -1;
        for (int i = 0; i < devices.Length; i++)
        {
            microphoneNames.Add(devices[i]);
            labels.Add(devices[i]); // 장치 이름은 컴퓨터가 정한 글자라 번역하지 않는다
            if (defaultIndex < 0 && devices[i] == defaultName)
            {
                defaultIndex = i;
            }
        }

        if (defaultIndex >= 0)
        {
            // 기본 마이크 줄은 ""(기본값 따라가기)로 저장한다.
            // Windows에서 기본 마이크를 바꾸면 게임도 따라가게 하려는 것 (이름을 박아 두면 안 따라간다).
            microphoneNames[defaultIndex] = "";
        }
        else
        {
            // 기본 마이크 이름을 모르거나 목록에 없으면 맨 앞에 "시스템 기본값" 줄을 둔다.
            microphoneNames.Insert(0, "");
            labels.Insert(0, DefaultDeviceLabel(defaultName));
            defaultIndex = 0;
        }

        int index = draft.microphoneDevice.Length == 0 ? defaultIndex : microphoneNames.IndexOf(draft.microphoneDevice);
        if (index < 0)
        {
            // 저장된 마이크가 지금 빠져 있으면 이름 옆에 "(연결 안 됨)"을 붙여 보여 준다. 다시 꽂으면 그대로 쓰인다.
            microphoneNames.Add(draft.microphoneDevice);
            labels.Add(string.Format(Localization.Get("options.device.missing"), draft.microphoneDevice));
            index = microphoneNames.Count - 1;
        }
        microphoneRow.SetChoices(labels, index);
    }

    // 기본 장치 이름을 알면 그 이름, 모르면 "시스템 기본값"
    private static string DefaultDeviceLabel(string defaultName)
    {
        return string.IsNullOrEmpty(defaultName) ? Localization.Get("options.device.default") : defaultName;
    }
}
