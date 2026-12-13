// =============================================================================
// HotbarKeys.cs
// 역할: 아래쪽 단축키 칸의 키(입력 설정 "Player/Hotbar1", "Player/Hotbar2")를 찾고 화면에 보일 키 이름을 돌려준다.
// 붙이는 곳: 어디에도 붙이지 않는다. StoneThrower, ItemUser, HotbarView가 쓴다.
//
// 칸 1 = 랜턴 들기·넣기 (R과 같음), 칸 2 = 던지는 돌 들기·넣기. 키는 코드에 직접 적지 않고 입력 설정에서 읽는다 (옵션에서 바꿀 수 있다).
// =============================================================================
using UnityEngine.InputSystem;

public static class HotbarKeys
{
    public const string LanternActionPath = "Player/Hotbar1";
    public const string StoneActionPath = "Player/Hotbar2";

    /// <summary>입력을 찾는다. 없으면 null. 부르는 쪽이 한 번 찾아 저장해 둔다.</summary>
    public static InputAction Find(string path)
    {
        InputActionAsset actions = InputSystem.actions;
        return actions != null ? actions.FindAction(path, false) : null;
    }

    /// <summary>지금 설정된 키 이름 (예: "2"). 글자를 새로 만들므로 매 프레임 부르지 않는다.</summary>
    public static string DisplayName(string path, string fallback)
    {
        InputAction action = Find(path);
        if (action == null)
        {
            return fallback;
        }
        string name = action.GetBindingDisplayString(InputBinding.MaskByGroup("Keyboard&Mouse"),
            InputBinding.DisplayStringOptions.DontIncludeInteractions);
        return string.IsNullOrEmpty(name) ? fallback : name;
    }
}
