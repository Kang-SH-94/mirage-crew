// =============================================================================
// KeyBindingApplier.cs
// 역할: 설정 파일에 저장된 "바꾼 키" 목록을 실제 입력 설정(InputSystem.actions)에 입힌다.
// 붙이는 곳: 어디에도 붙이지 않는다. GameSettingsApplier가 게임 시작 때와 설정이 바뀔 때 부른다.
//            옵션 메뉴를 적용 없이 닫을 때도 불러서, 메뉴에서 눌러 본 키를 저장된 상태로 되돌린다.
//
// 저장 형식: Input System이 만들어 주는 JSON 글자(SaveBindingOverridesAsJson). "기본에서 바뀐 키"만 들어 있다.
//   그래서 나중에 기본 키가 바뀌어도, 사용자가 손대지 않은 키는 새 기본 키를 따른다.
// =============================================================================
using Unity.Scripting.LifecycleManagement;
using UnityEngine.InputSystem;

// [AutoStaticsCleanup] + partial: Play를 누를 때마다 static 값을 처음 상태로 되돌린다. (Localization.cs 설명 참고)
[AutoStaticsCleanup]
public static partial class KeyBindingApplier
{
    // 마지막으로 입힌 글자. 같은 글자면 다시 입히지 않는다 (마이크 볼륨처럼 다른 설정만 바뀔 때 헛일을 안 하게).
    private static string lastAppliedJson;

    public static void Apply(GameSettingsData settings)
    {
        ApplyJson(settings.keyBindingOverrides, false);
    }

    /// <summary>
    /// 저장된 상태로 되돌린다. 옵션 메뉴에서 키를 눌러 보고 적용하지 않은 채 닫을 때 쓴다.
    /// (메뉴에서 바꾼 키는 입력 설정에 바로 입혀지므로, 같은 글자인지 비교하지 않고 무조건 다시 입힌다)
    /// </summary>
    public static void RevertToSaved()
    {
        ApplyJson(GameSettingsStore.Current.keyBindingOverrides, true);
    }

    /// <summary>옵션 메뉴가 키를 바꾸는 도중에 미리 입혀 볼 때 쓴다.</summary>
    public static void ApplyJson(string json, bool force)
    {
        InputActionAsset actions = InputSystem.actions;
        if (actions == null || (!force && json == lastAppliedJson))
        {
            return;
        }
        lastAppliedJson = json;

        // 먼저 바꾼 키를 모두 지우고(기본 키로) 저장된 것만 다시 입힌다.
        actions.RemoveAllBindingOverrides();
        if (!string.IsNullOrEmpty(json))
        {
            actions.LoadBindingOverridesFromJson(json);
        }
    }
}
