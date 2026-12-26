// =============================================================================
// KeyBindingRow.cs
// 역할: 옵션 메뉴 "조작" 탭의 키 한 줄.  [앞으로 이동]        [ W ]
//       오른쪽 버튼을 누르면 "키를 누르세요"로 바뀌고, 누른 키로 바뀐다. (실제 바꾸기는 ControlsOptionsPage가 한다)
// 붙이는 곳: 조작 탭의 한 줄 오브젝트. OptionsMenuBuilder가 만들고 어떤 입력을 바꿀지 적어 둔다.
// =============================================================================
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class KeyBindingRow : MonoBehaviour
{
    [SerializeField, Tooltip("바꿀 입력 이름. 예: Player/Jump, Voice/PushToTalk")]
    private string actionPath;

    [SerializeField, Tooltip("이동처럼 여러 키가 묶인 입력이면 그중 어느 칸인지 (up, down, left, right). 아니면 비워 둔다")]
    private string compositePart;

    [SerializeField, Tooltip("지금 키를 보여 주고, 누르면 키 바꾸기를 시작하는 버튼")]
    private Button keyButton;

    [SerializeField, Tooltip("버튼 위 키 이름 글자")]
    private Text keyText;

    // 키보드·마우스용 키만 바꾼다 (게임패드는 나중에)
    private const string KeyboardMouseGroup = "Keyboard&Mouse";

    /// <summary>버튼을 눌렀을 때 알린다.</summary>
    public event Action<KeyBindingRow> RebindRequested;

    private InputAction action;
    private int bindingIndex = -1;
    private bool resolved;

    public InputAction Action
    {
        get { Resolve(); return action; }
    }

    /// <summary>action.bindings 안에서 이 줄이 바꾸는 칸의 번호. 못 찾으면 -1.</summary>
    public int BindingIndex
    {
        get { Resolve(); return bindingIndex; }
    }

    private void Awake()
    {
        keyButton.onClick.AddListener(() => RebindRequested?.Invoke(this));
        Resolve();
    }

    // 입력과 칸 번호를 처음 한 번만 찾는다.
    // Awake가 아니라 "처음 쓸 때" 찾는 이유: 탭이 켜질 때 탭(부모)이 이 줄(자식)의 Awake보다 먼저 키 이름을 물어볼 수 있어서.
    private void Resolve()
    {
        if (resolved)
        {
            return;
        }
        resolved = true;
        action = InputSystem.actions != null ? InputSystem.actions.FindAction(actionPath) : null;
        if (action == null)
        {
            Debug.LogWarning("[KeyBindingRow] 입력을 찾지 못했습니다: " + actionPath);
            keyButton.interactable = false;
            return;
        }
        bindingIndex = FindBindingIndex(action, compositePart);
    }

    /// <summary>지금 키 이름을 버튼에 보여 준다. 키가 바뀔 때·메뉴를 열 때만 불린다.</summary>
    public void RefreshKeyName()
    {
        if (Action == null || BindingIndex < 0)
        {
            keyText.text = "-";
            return;
        }
        // GetBindingDisplayString: "leftBracket" 같은 내부 이름 대신 "[" 같은 사람이 읽는 이름을 준다.
        keyText.text = Action.GetBindingDisplayString(BindingIndex);
    }

    public void ShowWaiting()
    {
        keyText.text = Localization.Get("options.key.waiting");
    }

    // 키보드·마우스 칸 중 첫 번째를 찾는다. 이동(WASD)처럼 묶인 입력은 칸 이름(up 등)이 같은 첫 칸.
    // (같은 입력에 화살표 키도 있지만, 바꾸는 것은 첫 번째(W/A/S/D)뿐이다)
    private static int FindBindingIndex(InputAction action, string part)
    {
        bool wantPart = !string.IsNullOrEmpty(part);
        for (int i = 0; i < action.bindings.Count; i++)
        {
            InputBinding binding = action.bindings[i];
            if (binding.isComposite)
            {
                continue;
            }
            bool isKeyboardMouse = binding.groups != null && binding.groups.Contains(KeyboardMouseGroup);
            if (!isKeyboardMouse || binding.isPartOfComposite != wantPart)
            {
                continue;
            }
            if (!wantPart || string.Equals(binding.name, part, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }
        return -1;
    }
}
