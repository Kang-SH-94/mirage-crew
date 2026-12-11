// =============================================================================
// GraphicsOptionsPage.cs
// 역할: 옵션 메뉴 "그래픽" 탭. 품질 프리셋(낮음/중간/높음)과 세부 항목.
// 붙이는 곳: 옵션 메뉴의 Graphics 탭 오브젝트. OptionsMenuBuilder가 만들고 각 줄을 연결한다.
//
// 프리셋을 고르면 세부 항목이 한꺼번에 바뀐다. 세부 항목을 하나라도 바꾸면 프리셋이 "사용자 지정"으로 보인다.
// 각 프리셋이 무엇을 바꾸는지는 GraphicsPresets.cs에 있다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class GraphicsOptionsPage : OptionsPage
{
    [SerializeField] private OptionSelector presetRow;
    [SerializeField] private OptionSelector shadowRow;
    [SerializeField] private OptionSelector fogRow;
    [SerializeField] private OptionSelector viewDistanceRow;
    [SerializeField] private OptionSelector ambientOcclusionRow;
    [SerializeField] private OptionSelector antiAliasingRow;
    [SerializeField] private OptionSlider renderScaleRow;

    private readonly List<string> labels = new List<string>();

    private void Awake()
    {
        // 프리셋 줄의 번호 0, 1, 2 = 낮음, 중간, 높음 (GraphicsPreset 숫자와 같다)
        presetRow.IndexChanged += index =>
        {
            GraphicsPresets.Apply(Draft, (GraphicsPreset)index);
            Refresh(); // 세부 항목 줄들이 새 값을 보여 주게
        };

        shadowRow.IndexChanged += index => ChangeDetail(() => Draft.shadowQuality = (ShadowQualityOption)index);
        fogRow.IndexChanged += index => ChangeDetail(() => Draft.fog = index == 1);
        viewDistanceRow.IndexChanged += index => ChangeDetail(() => Draft.viewDistance = (ViewDistanceOption)index);
        ambientOcclusionRow.IndexChanged += index => ChangeDetail(() => Draft.ambientOcclusion = index == 1);
        antiAliasingRow.IndexChanged += index => ChangeDetail(() => Draft.antiAliasing = (AntiAliasingOption)index);

        // 렌더 배율은 50% ~ 100%, 5%씩. 프리셋과 따로 움직인다.
        renderScaleRow.Setup(Mathf.RoundToInt(SettingsRules.MinRenderScale * 100f), 100, 5, OptionSlider.ValueFormat.Percent);
        renderScaleRow.ValueChanged += value => Draft.renderScale = value / 100f;
    }

    // 세부 항목을 바꾼 뒤 "지금 어느 프리셋과 같은지" 다시 확인해서 프리셋 줄을 고친다.
    // System.Action change: "할 일 하나"를 값처럼 넘겨받는다. 위에서 () => ... 로 적은 부분이 그 할 일이다.
    private void ChangeDetail(System.Action change)
    {
        change();
        Draft.graphicsPreset = GraphicsPresets.Detect(Draft);
        RefreshPresetRow();
    }

    public override void Refresh()
    {
        GameSettingsData draft = Draft;
        RefreshPresetRow();

        SetLabels("options.quality.off", "options.quality.low", "options.quality.medium", "options.quality.high");
        shadowRow.SetChoices(labels, (int)draft.shadowQuality);

        fogRow.SetChoices(OnOffLabels(), ToIndex(draft.fog));

        SetLabels("options.viewDistance.near", "options.viewDistance.normal", "options.viewDistance.far");
        viewDistanceRow.SetChoices(labels, (int)draft.viewDistance);

        ambientOcclusionRow.SetChoices(OnOffLabels(), ToIndex(draft.ambientOcclusion));

        SetLabels("common.off", "options.aa.fxaa", "options.aa.smaa");
        antiAliasingRow.SetChoices(labels, (int)draft.antiAliasing);

        renderScaleRow.SetValue(Mathf.RoundToInt(draft.renderScale * 100f));
    }

    public override void ResetSection(GameSettingsData draft, GameSettingsData defaults)
    {
        GraphicsPresets.Apply(draft, defaults.graphicsPreset);
        draft.renderScale = defaults.renderScale;
    }

    private void RefreshPresetRow()
    {
        SetLabels("options.quality.low", "options.quality.medium", "options.quality.high");
        int index = Draft.graphicsPreset == GraphicsPreset.Custom ? -1 : (int)Draft.graphicsPreset;
        presetRow.SetChoices(labels, index, Localization.Get("options.quality.custom"));
    }

    // params: 글자 키를 몇 개든 쉼표로 이어서 넘길 수 있게 하는 표시.
    private void SetLabels(params string[] keys)
    {
        labels.Clear();
        for (int i = 0; i < keys.Length; i++)
        {
            labels.Add(Localization.Get(keys[i]));
        }
    }
}
