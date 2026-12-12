// =============================================================================
// InteractionPromptView.cs
// 역할: 화면 아래 가운데에 "[E] 줍기" 같은 안내(E는 옵션에서 바꾼 키 이름)와, 길게 누르는 행동의 진행 막대를 보여 준다.
// 붙이는 곳: HUD 캔버스 오브젝트. 플레이어의 PlayerInteractor와 글자, 막대 이미지를 연결한다 (맵 빌더가 만든다).
//
// 성능: 안내 글자는 고른 물체나 안내 종류가 바뀔 때만 새로 넣는다. 막대는 가로 크기 숫자만 바꿔서 가볍다.
// 눈 피로: 막대는 차분한 색이고 깜빡이지 않는다.
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class InteractionPromptView : MonoBehaviour
{
    [SerializeField, Tooltip("안내를 띄울 플레이어")]
    private PlayerInteractor interactor;

    [SerializeField, Tooltip("안내 글자")]
    private Text promptText;

    [SerializeField, Tooltip("진행 막대 바탕 (보일 때만 켠다)")]
    private GameObject progressRoot;

    [SerializeField, Tooltip("진행 막대 채우기. 왼쪽이 기준점(Pivot x = 0)이라 가로 크기(Scale X)를 0→1로 늘리면 채워진다")]
    private RectTransform progressFill;

    private string shownKey;

    // 상호작용 키 이름 (기본 "E"). 옵션에서 키를 바꾸면 안내 글자의 {0} 자리에 새 키 이름이 들어간다.
    private InputAction interactAction;
    private string interactKeyName;

    private void Awake()
    {
        interactAction = InputSystem.actions != null ? InputSystem.actions.FindAction("Player/Interact") : null;
    }

    private void OnEnable()
    {
        Localization.LanguageChanged += ForceRefresh;
        GameSettingsStore.Changed += ForceRefresh; // 키를 바꾸고 적용했을 때
        ForceRefresh();
    }

    private void OnDisable()
    {
        Localization.LanguageChanged -= ForceRefresh;
        GameSettingsStore.Changed -= ForceRefresh;
    }

    private void ForceRefresh()
    {
        shownKey = null;
        // 키보드·마우스 쪽 키 이름만 보여 준다 (게임패드 키는 나중에)
        interactKeyName = interactAction != null
            ? interactAction.GetBindingDisplayString(InputBinding.MaskByGroup("Keyboard&Mouse"))
            : "E";
    }

    private void LateUpdate()
    {
        if (interactor == null)
        {
            return;
        }

        Interactable active = interactor.Active;
        Interactable focused = interactor.Focused;

        // 행동 중에는 안내 대신 진행 막대만 (막대가 없는 행동이면 아무것도 안 보인다)
        string key = null;
        if (active == null && focused != null && focused.CanInteract(interactor))
        {
            key = focused.GetPromptKey(interactor);
        }
        // 보물을 손에 들고 있으면 조작 안내를 항상 보여 준다 (E 가방에 넣기 / 클릭 던지기 / Q 내려놓기)
        if (active == null && interactor.HeldLoot != null && interactor.HeldLoot.IsHolding)
        {
            key = "interact.held";
        }
        SetPrompt(key);

        float progress = active != null ? active.Progress01 : -1f;
        bool showBar = progress >= 0f;
        if (progressRoot.activeSelf != showBar)
        {
            progressRoot.SetActive(showBar);
        }
        if (showBar)
        {
            // Vector3는 struct라 new를 써도 가비지가 생기지 않는다
            progressFill.localScale = new Vector3(progress, 1f, 1f);
        }
    }

    private void SetPrompt(string key)
    {
        // 문자열 비교는 같은 상수 문자열이면 바로 같다고 나와서 가볍다. 바뀔 때만 번역표를 찾는다.
        if (key == shownKey)
        {
            return;
        }
        shownKey = key;
        bool show = key != null;
        promptText.enabled = show;
        if (show)
        {
            // 번역표 글자의 {0} 자리에 지금 상호작용 키 이름을 넣는다 (예: "[{0}] 줍기" → "[E] 줍기")
            promptText.text = string.Format(Localization.Get(key), interactKeyName);
        }
    }
}
