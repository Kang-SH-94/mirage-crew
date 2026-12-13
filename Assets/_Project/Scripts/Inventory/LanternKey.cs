// =============================================================================
// LanternKey.cs
// 역할: 랜턴 꺼내기·넣기 키(입력 설정 "Player/Lantern")를 찾고, 화면 안내에 쓸 키 이름을 돌려준다.
// 붙이는 곳: 어디에도 붙이지 않는다. ItemUser(키 읽기), 안내 글(가방 칸, 어둠 안내, 가방 창 버튼), 옵션 메뉴(키 바꾸기)가 쓴다.
//
// 왜 입력 설정으로 옮겼나 (2026-12-13 테스트 지적: "랜턴 키가 너무 멀어 자주 쓸 거 같은데"):
//   예전에는 L 키를 코드에 직접 적어서 WASD에 손을 둔 채로 누를 수 없었고, 옵션에서 바꿀 수도 없었다.
//   이제 기본은 R(WASD 바로 위, 다른 기능과 겹치지 않음)이고, 옵션 → 조작에서 바꿀 수 있다.
//   안내 글은 "L"을 적어 두지 않고 지금 설정된 키 이름을 넣는다 (키를 바꾸면 안내도 따라 바뀐다).
// =============================================================================
using UnityEngine.InputSystem;

public static class LanternKey
{
    public const string ActionPath = "Player/Lantern";

    // 입력 설정을 못 찾을 때 보여 줄 기본 키 이름
    private const string DefaultKeyName = "R";

    /// <summary>랜턴 입력을 찾는다. 없으면 null. 부르는 쪽이 한 번 찾아 저장해 둔다.</summary>
    public static InputAction FindAction()
    {
        InputActionAsset actions = InputSystem.actions;
        return actions != null ? actions.FindAction(ActionPath, false) : null;
    }

    /// <summary>
    /// 지금 설정된 랜턴 키 이름 (예: "R"). 안내 글을 만들 때만 부른다 (매 프레임 부르지 않는다: 글자를 새로 만든다).
    /// 키 이름에 "Hold" 같은 설정 이름이 붙지 않게 DontIncludeInteractions로 읽는다.
    /// </summary>
    public static string DisplayName()
    {
        InputAction action = FindAction();
        if (action == null)
        {
            return DefaultKeyName;
        }
        string name = action.GetBindingDisplayString(InputBinding.MaskByGroup("Keyboard&Mouse"),
            InputBinding.DisplayStringOptions.DontIncludeInteractions);
        return string.IsNullOrEmpty(name) ? DefaultKeyName : name;
    }
}
