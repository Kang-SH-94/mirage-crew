// =============================================================================
// MainMenuController.cs
// 역할: 메인화면 버튼(혼자 시작, 친구와 함께, 옵션, 종료)을 맡고, 안내 글자와 버전 글자를 채운다.
// 붙이는 곳: 메인화면 씬(MainMenu.unity)의 MainMenu 오브젝트. MainMenuBuilder가 만들고 연결한다.
//
// 시작 흐름:
//   혼자 시작      → 원정 맵 씬을 불러온다. 네트워크는 켜지 않는다 (혼자 하기).
//   친구와 함께    → 원정 맵 씬을 불러온 뒤 Steam 친구 방을 열고 초대 창을 띄운다 (SteamLobbyService.HostWithFriends).
//                    Steam이 꺼져 있으면 씬을 바꾸지 않고 메인화면에 이유를 보여 준다.
//   초대 수락      → MainMenuInviteListener가 JoinFromInvite를 불러, 원정 맵을 불러온 뒤 그 방에 들어간다.
//   옵션           → 게임 안 Esc 옵션과 같은 창(OptionsMenu)을 연다. 열려 있는 동안 메인화면 버튼은 숨겨진다 (겹침 방지).
//
// 화면 글자는 모두 번역표 키를 쓴다 (LocalizedText 또는 이 스크립트의 메시지·버전 글자).
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    [Header("연결 (MainMenuBuilder가 채움)")]
    [SerializeField] private Button soloButton;
    [SerializeField] private Button friendsButton;
    [SerializeField] private Button optionsButton;
    [SerializeField] private Button quitButton;

    [SerializeField, Tooltip("버튼 아래 안내·오류 글자 (예: Steam이 꺼져 있어요, 불러오는 중)")]
    private Text messageText;

    [SerializeField, Tooltip("오른쪽 아래 게임 버전 글자")]
    private Text versionText;

    [SerializeField, Tooltip("옵션 창. 옵션 버튼이 이 창을 연다")]
    private OptionsMenu optionsMenu;

    [SerializeField, Tooltip("Steam 연결 상태를 알려 주는 스크립트. 친구와 함께하기 전에 Steam이 켜져 있는지 확인한다")]
    private SteamBootstrap steam;

    [Header("설정")]
    [SerializeField, Tooltip("시작할 때 불러올 씬 이름. 빌드 설정(Build Settings)에 들어 있어야 한다")]
    private string gameSceneName = "Expedition";

    // 번역표 키
    private const string LoadingKey = "menu.loading";
    private const string SteamOffKey = "menu.steamOff";
    private const string SceneMissingKey = "menu.sceneMissing";
    private const string JoinHintKey = "menu.joinHint";
    private const string VersionKey = "menu.version";

    private string currentMessageKey;
    private bool isLoading;

    private void Awake()
    {
        soloButton.onClick.AddListener(StartSolo);
        friendsButton.onClick.AddListener(StartWithFriends);
        optionsButton.onClick.AddListener(OpenOptions);
        quitButton.onClick.AddListener(QuitGame);
    }

    private void OnEnable()
    {
        Localization.LanguageChanged += RefreshTexts;
    }

    private void OnDisable()
    {
        Localization.LanguageChanged -= RefreshTexts;
    }

    private void Start()
    {
        // 게임 씬에서 돌아오거나 에디터에서 열 때 마우스가 잠겨 있을 수 있어서 풀어 준다 (버튼을 눌러야 하므로).
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1f;

        // Steam 친구 목록의 "게임 참가"로 게임이 꺼진 상태에서 켜졌다면, 방 참가는 게임 씬의 SteamLobbyService가 이어서 처리한다.
        // 그래서 메인화면에서는 기다리지 않고 바로 게임 씬으로 넘어간다.
        if (steam != null && steam.IsReady && SteamLobbyService.TryGetLobbyIdFromCommandLine(out _))
        {
            BeginLoad(MenuLaunchMode.Solo, 0);
            return;
        }

        ShowMessage(JoinHintKey);
        RefreshTexts();
    }

    // ---------------------------------------------------------------- 버튼

    private void StartSolo()
    {
        BeginLoad(MenuLaunchMode.Solo, 0);
    }

    private void StartWithFriends()
    {
        if (steam == null || !steam.EnsureReady()) // 에디터에서는 여기서 처음 Steam에 연결한다
        {
            ShowMessage(SteamOffKey);
            return;
        }
        BeginLoad(MenuLaunchMode.HostWithFriends, 0);
    }

    /// <summary>메인화면에서 Steam 초대를 수락했을 때 부른다 (MainMenuInviteListener).</summary>
    public void JoinFromInvite(ulong lobbyId)
    {
        BeginLoad(MenuLaunchMode.JoinLobby, lobbyId);
    }

    private void OpenOptions()
    {
        if (!isLoading)
        {
            optionsMenu.Open();
        }
    }

    private void QuitGame()
    {
#if UNITY_EDITOR
        // 에디터에서는 Application.Quit가 아무 일도 하지 않아서 Play를 멈춘다.
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------------------------------------------------------------- 씬 불러오기

    private void BeginLoad(MenuLaunchMode mode, ulong lobbyId)
    {
        if (isLoading)
        {
            return;
        }

        // 어떤 맵을 열까: 맵에서 메인화면으로 왔거나 맵 씬을 직접 열고 Play를 눌렀다면 그 맵(PendingScene), 아니면 기본 맵.
        string sceneToLoad = gameSceneName;
        string pending = GameSceneRequest.PendingScene;
        if (!string.IsNullOrEmpty(pending) && pending != GameSceneRequest.MenuSceneName && Application.CanStreamedLevelBeLoaded(pending))
        {
            sceneToLoad = pending;
        }

        // 빌드 설정에 씬이 없으면 불러올 수 없다. 멈춘 것처럼 보이지 않게 이유를 보여 준다.
        if (!Application.CanStreamedLevelBeLoaded(sceneToLoad))
        {
            Debug.LogError("[MainMenuController] 씬 '" + sceneToLoad + "'이(가) 빌드 설정(Build Settings)에 없습니다. 메뉴 Mirage Crew → Build Expedition Map을 먼저 실행하세요.");
            ShowMessage(SceneMissingKey);
            return;
        }

        isLoading = true;
        soloButton.interactable = false;
        friendsButton.interactable = false;
        optionsButton.interactable = false;
        quitButton.interactable = false;
        ShowMessage(LoadingKey);

        // 씬이 바뀐 뒤에도 남아서 친구 방 열기/참가를 이어서 하는 임시 오브젝트
        GameObject launcherObject = new GameObject("MenuSceneLauncher");
        launcherObject.AddComponent<MenuSceneLauncher>().Begin(sceneToLoad, mode, lobbyId);
    }

    // ---------------------------------------------------------------- 글자

    private void ShowMessage(string key)
    {
        currentMessageKey = key;
        RefreshTexts();
    }

    // 언어가 바뀌면(옵션에서) 코드로 채우는 글자를 다시 채운다. 버튼 글자는 LocalizedText가 알아서 바뀐다.
    private void RefreshTexts()
    {
        if (messageText != null)
        {
            messageText.text = string.IsNullOrEmpty(currentMessageKey) ? string.Empty : Localization.Get(currentMessageKey);
        }
        if (versionText != null)
        {
            versionText.text = string.Format(Localization.Get(VersionKey), Application.version);
        }
    }
}
