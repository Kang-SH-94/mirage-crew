// =============================================================================
// DisplayOptionsPage.cs
// 역할: 옵션 메뉴 "화면" 탭. 창 모드, 해상도, 프레임 제한, 수직동기화, 밝기, 시야각, 화면 흔들림, 환각 흔들림.
// 붙이는 곳: 옵션 메뉴의 Display 탭 오브젝트. OptionsMenuBuilder가 만들고 각 줄을 연결한다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class DisplayOptionsPage : OptionsPage
{
    [SerializeField] private OptionSelector windowModeRow;
    [SerializeField] private OptionSelector resolutionRow;
    [SerializeField] private OptionSelector frameRateRow;
    [SerializeField] private OptionSelector vSyncRow;
    [SerializeField] private OptionSlider brightnessRow;
    [SerializeField] private OptionSlider fieldOfViewRow;
    [SerializeField] private OptionSelector cameraShakeRow;
    [SerializeField] private OptionSelector wobbleRow;

    // 창 모드 목록 순서. 고르기 줄의 번호(0, 1, 2) ↔ 설정 값.
    private static readonly WindowModeOption[] WindowModes =
    {
        WindowModeOption.FullScreen, WindowModeOption.Borderless, WindowModeOption.Windowed,
    };

    // 해상도 목록. 0번은 "모니터 기본"(0 x 0)이고 1번부터 모니터가 지원하는 크기 (작은 것부터).
    private readonly List<Vector2Int> resolutions = new List<Vector2Int>();
    private readonly List<string> labels = new List<string>();

    private void Awake()
    {
        windowModeRow.IndexChanged += index => Draft.windowMode = WindowModes[index];
        resolutionRow.IndexChanged += index =>
        {
            Draft.resolutionWidth = resolutions[index].x;
            Draft.resolutionHeight = resolutions[index].y;
        };
        frameRateRow.IndexChanged += index => Draft.frameRateCap = SettingsRules.FrameRateCaps[index];
        vSyncRow.IndexChanged += index =>
        {
            Draft.vSync = index == 1;
            // 수직동기화를 켜면 프레임 제한은 쓰이지 않으므로 흐리게 바꾼다.
            frameRateRow.SetInteractable(!Draft.vSync);
        };

        // 밀대는 -10 ~ +10칸(한 칸 = 0.1). 설정 값은 -1 ~ +1.
        brightnessRow.Setup(-10, 10, 1, OptionSlider.ValueFormat.Signed);
        brightnessRow.ValueChanged += value => Draft.brightness = value / 10f;

        fieldOfViewRow.Setup((int)SettingsRules.MinFieldOfView, (int)SettingsRules.MaxFieldOfView, 1, OptionSlider.ValueFormat.Plain);
        fieldOfViewRow.ValueChanged += value => Draft.fieldOfView = value;

        cameraShakeRow.IndexChanged += index => Draft.cameraShake = index == 1;
        if (wobbleRow != null)
        {
            // 흔들림 기능은 게임에서 뺐다 (보존만). 예전 씬에 줄이 남아 있어도 숨긴다.
            wobbleRow.gameObject.SetActive(HallucinationWobble.FeatureEnabled);
            wobbleRow.IndexChanged += index => Draft.hallucinationWobble = index == 1;
        }
    }

    public override void Refresh()
    {
        GameSettingsData draft = Draft;

        labels.Clear();
        labels.Add(Localization.Get("options.windowMode.fullscreen"));
        labels.Add(Localization.Get("options.windowMode.borderless"));
        labels.Add(Localization.Get("options.windowMode.windowed"));
        windowModeRow.SetChoices(labels, System.Array.IndexOf(WindowModes, draft.windowMode));

        RefreshResolutions(draft);

        labels.Clear();
        string fpsFormat = Localization.Get("options.frameRate.value");
        for (int i = 0; i < SettingsRules.FrameRateCaps.Length; i++)
        {
            labels.Add(string.Format(fpsFormat, SettingsRules.FrameRateCaps[i]));
        }
        frameRateRow.SetChoices(labels, System.Array.IndexOf(SettingsRules.FrameRateCaps, draft.frameRateCap));
        frameRateRow.SetInteractable(!draft.vSync);

        vSyncRow.SetChoices(OnOffLabels(), ToIndex(draft.vSync));
        brightnessRow.SetValue(Mathf.RoundToInt(draft.brightness * 10f));
        fieldOfViewRow.SetValue(Mathf.RoundToInt(draft.fieldOfView));
        cameraShakeRow.SetChoices(OnOffLabels(), ToIndex(draft.cameraShake));
        if (wobbleRow != null)
        {
            wobbleRow.SetChoices(OnOffLabels(), ToIndex(draft.hallucinationWobble));
        }
    }

    public override void ResetSection(GameSettingsData draft, GameSettingsData defaults)
    {
        draft.windowMode = defaults.windowMode;
        draft.resolutionWidth = defaults.resolutionWidth;
        draft.resolutionHeight = defaults.resolutionHeight;
        draft.frameRateCap = defaults.frameRateCap;
        draft.vSync = defaults.vSync;
        draft.brightness = defaults.brightness;
        draft.fieldOfView = defaults.fieldOfView;
        draft.cameraShake = defaults.cameraShake;
        draft.hallucinationWobble = defaults.hallucinationWobble;
    }

    // 모니터가 지원하는 해상도 목록을 만든다. 메뉴를 열 때만 불리므로 목록을 새로 채워도 괜찮다.
    private void RefreshResolutions(GameSettingsData draft)
    {
        resolutions.Clear();
        labels.Clear();

        resolutions.Add(Vector2Int.zero);
        labels.Add(string.Format(Localization.Get("options.resolution.native"), Display.main.systemWidth, Display.main.systemHeight));

        // Screen.resolutions에는 같은 크기가 주사율(60Hz, 144Hz...)마다 따로 들어 있어서 크기가 같은 것은 한 번만 넣는다.
        Resolution[] available = Screen.resolutions;
        string sizeFormat = Localization.Get("options.resolution.value");
        for (int i = 0; i < available.Length; i++)
        {
            Vector2Int size = new Vector2Int(available[i].width, available[i].height);
            if (size.x < 1024 || resolutions.Contains(size))
            {
                continue; // 너무 작은 해상도는 글자가 깨져서 뺀다
            }
            resolutions.Add(size);
            labels.Add(string.Format(sizeFormat, size.x, size.y));
        }

        Vector2Int saved = new Vector2Int(draft.resolutionWidth, draft.resolutionHeight);
        int index = resolutions.IndexOf(saved);
        if (index < 0)
        {
            // 저장된 해상도가 지금 모니터 목록에 없으면(모니터를 바꿈) 그대로 보여 주되 목록 끝에 붙인다.
            resolutions.Add(saved);
            labels.Add(string.Format(sizeFormat, saved.x, saved.y));
            index = resolutions.Count - 1;
        }
        resolutionRow.SetChoices(labels, index);
    }
}
