// =============================================================================
// OptionsMenu.cs
// 역할: Esc로 여닫는 옵션 메뉴. 탭 바꾸기, 적용·기본값·닫기 버튼을 맡는다.
// 붙이는 곳: 씬의 OptionsMenu 오브젝트 (HUD와 따로 있는 메뉴 전용 Canvas. OptionsMenuBuilder가 만든다). 이 오브젝트는 늘 켜져 있고,
//            안의 Panel(메뉴 창)만 켜고 끈다. (꺼진 오브젝트는 Update가 안 돌아서 Esc를 못 듣기 때문)
//
// 고치는 방식:
//   메뉴를 열면 지금 설정의 사본(Draft)을 만든다. 각 줄을 바꾸면 사본만 바뀐다.
//   "적용"을 눌러야 진짜 설정이 바뀌고 저장된다. 적용하지 않고 닫으면 바꾼 것은 버려진다.
//   (해상도를 잘못 골라 화면이 이상해지는 일을 막고, 여러 개를 한 번에 바꿔 볼 수 있게)
//
// 메뉴가 열려 있어도 게임 시간은 흐른다. 캐릭터 조작만 막는다 (GameplayInputGate).
// 겹침 방지: 메뉴가 열리면 HUD Canvas를 숨기고, 개발용 글자(OnGUI)도 GameplayInputGate.IsMenuOpen을 보고 그리지 않는다.
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class OptionsMenu : MonoBehaviour
{
    [Header("연결")]
    [SerializeField, Tooltip("메뉴 창 전체. 닫으면 이 오브젝트를 끈다")]
    private GameObject panel;

    [SerializeField, Tooltip("위쪽 탭 버튼들. pages와 같은 순서")]
    private Button[] tabButtons;

    [SerializeField, Tooltip("탭마다 보여 줄 내용. tabButtons와 같은 순서")]
    private OptionsPage[] pages;

    [SerializeField, Tooltip("적용 버튼")]
    private Button applyButton;

    [SerializeField, Tooltip("기본값 버튼 (지금 보이는 탭만 되돌림)")]
    private Button defaultsButton;

    [SerializeField, Tooltip("닫기 버튼")]
    private Button closeButton;

    [SerializeField, Tooltip("메인화면으로 돌아가는 버튼. 메인화면 씬에서는 숨긴다. 비워 두면 없는 것으로 친다")]
    private Button mainMenuButton;

    [SerializeField, Tooltip("메뉴가 열려 있는 동안 숨길 HUD Canvas (체력, 골드, 목표 등). 비워 두면 숨기지 않는다")]
    private Canvas hudCanvas;

    [Header("모양")]
    [SerializeField, Tooltip("지금 고른 탭 버튼 색")]
    private Color selectedTabColor = new Color(0.42f, 0.40f, 0.48f, 1f);

    [SerializeField, Tooltip("고르지 않은 탭 버튼 색")]
    private Color normalTabColor = new Color(0.22f, 0.21f, 0.26f, 1f);

    private int currentTab;

    /// <summary>아직 적용하지 않은 설정 사본. 메뉴가 열려 있을 때만 있다.</summary>
    public GameSettingsData Draft { get; private set; }

    public bool IsOpen => panel.activeSelf;

    private void Awake()
    {
        for (int i = 0; i < tabButtons.Length; i++)
        {
            // 버튼마다 자기 번호를 기억하게 한다.
            // (반복문 변수 i를 그대로 쓰면 모든 버튼이 마지막 i 값을 보게 되는 C# 함정이 있어서 따로 복사한다)
            int tabIndex = i;
            tabButtons[i].onClick.AddListener(() => ShowTab(tabIndex));
        }
        applyButton.onClick.AddListener(ApplyDraft);
        defaultsButton.onClick.AddListener(ResetCurrentTab);
        closeButton.onClick.AddListener(Close);
        if (mainMenuButton != null)
        {
            // 메인화면에서 연 옵션 창에는 "메인화면으로"가 필요 없다
            bool inMainMenu = SceneManager.GetActiveScene().name == GameSceneRequest.MenuSceneName;
            mainMenuButton.gameObject.SetActive(!inMainMenu);
            mainMenuButton.onClick.AddListener(GameSceneRequest.ReturnToMainMenu);
        }

        panel.SetActive(false);
    }

    private void Update()
    {
        // Keyboard.current는 이미 만들어진 장치를 돌려줄 뿐이라 매 프레임 불러도 가볍다.
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
        {
            return;
        }
        // 가방·보급 상자 같은 창이 열려 있거나 이번 Esc로 막 닫혔으면 그 창이 Esc를 가져간다 (EscapeKeyRouting 설명 참고).
        bool otherWindowOpen = !IsOpen && GameplayInputGate.IsMenuOpen;
        if (!EscapeKeyRouting.OptionsMenuMayToggle(IsOpen, otherWindowOpen, GameplayInputGate.WasEscapeUsedThisFrame, GameplayInputGate.EscapeKeyBlocked))
        {
            return;
        }

        if (IsOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    private void OnDestroy()
    {
        // 메뉴가 열린 채로 씬이 바뀌어도 조작이 막힌 채 남지 않게 한다.
        GameplayInputGate.SetMenuOpen(false);
    }

    public void Open()
    {
        Draft = GameSettingsStore.Current.Clone();
        GameplayInputGate.SetMenuOpen(true);
        SetHudVisible(false);
        panel.SetActive(true);
        ShowTab(currentTab);
    }

    public void Close()
    {
        panel.SetActive(false);
        Draft = null;
        // 조작 탭에서 키를 바꿔 보고 적용하지 않았으면 저장된 키로 되돌린다.
        KeyBindingApplier.RevertToSaved();
        SetHudVisible(true);
        GameplayInputGate.SetMenuOpen(false);
    }

    // Canvas 컴포넌트만 끄면 HUD 스크립트는 계속 돌고(값 갱신) 그리기만 멈춘다. 다시 켜면 바로 최신 값이 보인다.
    private void SetHudVisible(bool isVisible)
    {
        if (hudCanvas != null)
        {
            hudCanvas.enabled = isVisible;
        }
    }

    private void ShowTab(int index)
    {
        currentTab = Mathf.Clamp(index, 0, pages.Length - 1);
        for (int i = 0; i < pages.Length; i++)
        {
            // 켜지는 탭은 OnEnable에서 Draft를 읽어 스스로 화면을 채운다.
            pages[i].gameObject.SetActive(i == currentTab);
            tabButtons[i].image.color = i == currentTab ? selectedTabColor : normalTabColor;
        }
    }

    private void ApplyDraft()
    {
        GameSettingsStore.Apply(Draft);
        // 적용하면서 범위 고치기(Sanitize)로 값이 바뀌었을 수 있으니 저장된 값으로 다시 사본을 만든다.
        Draft = GameSettingsStore.Current.Clone();
        pages[currentTab].Refresh();
    }

    private void ResetCurrentTab()
    {
        pages[currentTab].ResetSection(Draft, SettingsRules.CreateDefault());
        pages[currentTab].Refresh();
    }
}
