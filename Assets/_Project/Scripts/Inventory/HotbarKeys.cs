// =============================================================================
// HotbarKeys.cs
// 역할: 아래쪽 단축키 칸의 키(입력 설정 "Player/Hotbar1")를 찾고 화면에 보일 키 이름을 돌려준다.
// 붙이는 곳: 어디에도 붙이지 않는다. StoneThrower, ItemUser, HotbarView가 쓴다.
//
// 칸 1 = 던지는 돌 들기·넣기, 칸 2~5 = 가진 도구 쓰기 (HotbarToolSlots). 랜턴은 단축키 칸이 아니라 따로 "R" 칸이다 (2026-12-13 사용자: 랜턴은 1번 고정이니 창을 분리하고 R로 적어 달라).
// 도구가 늘면 칸 2, 3…이 이어진다. 키는 코드에 직접 적지 않고 입력 설정에서 읽는다 (옵션에서 바꿀 수 있다).
// =============================================================================
using UnityEngine.InputSystem;

public static class HotbarKeys
{
    public const string StoneActionPath = "Player/Hotbar1";

    /// <summary>칸 1~5의 입력 이름 (0번 = 칸 1 = 돌, 1~4번 = 칸 2~5 = 도구). 도구는 가방 순서대로 2번 칸부터 채워진다 (HotbarToolSlots).</summary>
    public static readonly string[] SlotActionPaths =
    {
        "Player/Hotbar1", "Player/Hotbar2", "Player/Hotbar3", "Player/Hotbar4", "Player/Hotbar5",
    };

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
