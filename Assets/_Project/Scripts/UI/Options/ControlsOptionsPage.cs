// =============================================================================
// ControlsOptionsPage.cs
// 역할: 옵션 메뉴 "조작" 탭. 마우스 감도, Y축 반전, 키 바꾸기(이동, 점프, 달리기, 상호작용, 음성 키).
// 붙이는 곳: 옵션 메뉴의 Controls 탭 오브젝트. OptionsMenuBuilder가 만들고 각 줄을 연결한다.
//
// 키 바꾸기 흐름:
//   1) 키 버튼을 누른다 → "키를 누르세요"
//   2) 아무 키나 마우스 버튼(왼쪽 버튼 제외)을 누르면 그 키로 바뀐다. Esc는 "취소".
//   3) 다른 줄이 이미 그 키를 쓰고 있으면 두 줄의 키를 서로 맞바꾼다 (한 키가 두 일을 하지 않게).
//   바뀐 키는 바로 입력 설정에 입혀져서 메뉴를 닫기 전까지 미리 써 볼 수 있다.
//   "적용"을 눌러야 저장되고, 적용 없이 닫으면 저장된 키로 되돌아간다 (KeyBindingApplier.RevertToSaved).
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

public class ControlsOptionsPage : OptionsPage
{
    [SerializeField] private OptionSlider mouseSensitivityRow;
    [SerializeField] private OptionSelector invertYRow;

    [SerializeField, Tooltip("키 바꾸기 줄들")]
    private KeyBindingRow[] keyRows;

    // 진행 중인 키 바꾸기. 없으면 null.
    private InputActionRebindingExtensions.RebindingOperation rebinding;
    private KeyBindingRow rebindingRow;
    private bool rebindingActionWasEnabled;

    // Esc로 취소한 그 프레임에 메뉴까지 닫히지 않게, 한 프레임 뒤에 Esc 막기를 푼다.
    private int releaseEscapeAfterFrame = -1;

    private void Awake()
    {
        // 감도 배율 10% ~ 300%, 5%씩
        mouseSensitivityRow.Setup(Mathf.RoundToInt(SettingsRules.MinMouseSensitivity * 100f),
            Mathf.RoundToInt(SettingsRules.MaxMouseSensitivity * 100f), 5, OptionSlider.ValueFormat.Percent);
        mouseSensitivityRow.ValueChanged += value => Draft.mouseSensitivity = value / 100f;

        invertYRow.IndexChanged += index => Draft.invertY = index == 1;

        for (int i = 0; i < keyRows.Length; i++)
        {
            keyRows[i].RebindRequested += StartRebinding;
        }
    }

    private void Update()
    {
        if (releaseEscapeAfterFrame >= 0 && Time.frameCount > releaseEscapeAfterFrame)
        {
            releaseEscapeAfterFrame = -1;
            GameplayInputGate.EscapeKeyBlocked = false;
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        // 키를 기다리는 중에 탭을 바꾸거나 메뉴가 닫히면 취소한다.
        rebinding?.Cancel(); // ?. : 진행 중일 때만
        releaseEscapeAfterFrame = -1;
        GameplayInputGate.EscapeKeyBlocked = false;
    }

    public override void Refresh()
    {
        GameSettingsData draft = Draft;
        mouseSensitivityRow.SetValue(Mathf.RoundToInt(draft.mouseSensitivity * 100f));
        invertYRow.SetChoices(OnOffLabels(), ToIndex(draft.invertY));
        RefreshKeyNames();
    }

    public override void ResetSection(GameSettingsData draft, GameSettingsData defaults)
    {
        draft.mouseSensitivity = defaults.mouseSensitivity;
        draft.invertY = defaults.invertY;
        draft.keyBindingOverrides = defaults.keyBindingOverrides;
        // 키는 미리 써 볼 수 있게 입력 설정에도 바로 입힌다 (적용 없이 닫으면 되돌아감)
        KeyBindingApplier.ApplyJson(draft.keyBindingOverrides, true);
    }

    private void RefreshKeyNames()
    {
        for (int i = 0; i < keyRows.Length; i++)
        {
            keyRows[i].RefreshKeyName();
        }
    }

    private void StartRebinding(KeyBindingRow row)
    {
        if (rebinding != null || row.Action == null || row.BindingIndex < 0)
        {
            return;
        }

        // 켜져 있는 입력은 바꿀 수 없어서 잠시 끈다. (Player 입력은 메뉴가 열려 이미 꺼져 있고, Voice 입력은 켜져 있다)
        rebindingRow = row;
        rebindingActionWasEnabled = row.Action.enabled;
        row.Action.Disable();

        GameplayInputGate.EscapeKeyBlocked = true;
        row.ShowWaiting();

        string oldPath = row.Action.bindings[row.BindingIndex].effectivePath;

        // PerformInteractiveRebinding: "다음에 누르는 키를 기다렸다가 그 키로 바꿔 줘"라는 Input System 기능.
        rebinding = row.Action.PerformInteractiveRebinding(row.BindingIndex)
            .WithControlsHavingToMatchPath("<Keyboard>")
            .WithControlsHavingToMatchPath("<Mouse>")
            .WithControlsExcluding("<Mouse>/leftButton") // 왼쪽 클릭은 메뉴 버튼 누르기라 키로 쓰지 않는다
            .WithCancelingThrough("<Keyboard>/escape")
            .OnMatchWaitForAnother(0.1f) // 아주 짧게 기다려 더 알맞은 키가 함께 눌렸는지 본다 (예: Shift)
            .OnComplete(operation =>
            {
                SwapIfUsedElsewhere(row, oldPath);
                FinishRebinding(true);
            })
            .OnCancel(operation => FinishRebinding(false))
            .Start();
    }

    private void FinishRebinding(bool changed)
    {
        rebinding.Dispose(); // 키 기다리기에 쓴 메모리를 돌려준다
        rebinding = null;

        if (rebindingActionWasEnabled)
        {
            rebindingRow.Action.Enable();
        }
        rebindingRow = null;
        releaseEscapeAfterFrame = Time.frameCount;

        if (changed)
        {
            // 바뀐 키 목록 전체를 사본(Draft)에 적어 둔다. "적용"을 누르면 이 글자가 저장된다.
            Draft.keyBindingOverrides = InputSystem.actions.SaveBindingOverridesAsJson();
        }
        RefreshKeyNames();
    }

    // 새 키를 이미 다른 줄이 쓰고 있으면, 그 줄에는 이 줄의 옛 키를 준다 (맞바꾸기).
    private void SwapIfUsedElsewhere(KeyBindingRow changedRow, string oldPath)
    {
        string newPath = changedRow.Action.bindings[changedRow.BindingIndex].effectivePath;
        for (int i = 0; i < keyRows.Length; i++)
        {
            KeyBindingRow other = keyRows[i];
            if (other == changedRow || other.Action == null || other.BindingIndex < 0)
            {
                continue;
            }
            if (other.Action.bindings[other.BindingIndex].effectivePath == newPath)
            {
                other.Action.ApplyBindingOverride(other.BindingIndex, oldPath);
            }
        }
    }
}
