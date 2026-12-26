// =============================================================================
// SteamLobbyService.cs
// 역할: Steam "방(로비)"으로 친구를 부르고 친구 방에 들어간다. 친구가 할 일을 최대한 줄이는 게 목표다.
//   - 방장: F5 한 번 → 방이 열리고 Steam 친구 초대 창이 바로 뜬다. 방에 있을 때 F5를 다시 누르면 초대 창만 다시 뜬다.
//   - 친구: Steam 초대 알림에서 "수락", 또는 Steam 친구 목록에서 방장 이름 → "게임 참가(Join Game)".
//           게임이 켜져 있으면 바로 들어오고, 꺼져 있으면 Steam이 게임을 켜면서 들어온다.
//   주소(IP)나 방 번호를 입력할 일이 없다.
// 붙이는 곳: 씬의 "NetworkManager" 오브젝트 (맵 빌더가 붙인다). SteamBootstrap, NetworkSessionLauncher, SteamRelayTransport와 같이.
//
// 방은 "친구만 보기"로 연다. 모르는 사람은 찾을 수 없다.
// 방 정보에는 게임 버전만 적는다. 숨겨진 정보(환각, 잔액 등)는 Steam 방에 절대 적지 않는다 (방 정보는 방 안 모두가 읽을 수 있다).
//
// async/await: Steam에 "방 만들어 줘"처럼 시간이 걸리는 부탁을 하고, 답이 올 때까지 게임을 멈추지 않고 기다리는 문법.
//   await 줄에서 잠깐 쉬었다가, 답이 오면 그 다음 줄부터 이어서 실행된다.
// =============================================================================
using System;
using System.Collections;
using System.Threading.Tasks;
using Steamworks;
using Steamworks.Data;
using UnityEngine;
using UnityEngine.InputSystem;

public class SteamLobbyService : MonoBehaviour
{
    [Header("연결 (맵 빌더가 자동으로 채움)")]
    [SerializeField] private SteamBootstrap steam;
    [SerializeField] private NetworkSessionLauncher launcher;
    [SerializeField] private SteamRelayTransport relayTransport;

    [Header("개발용")]
    [SerializeField, Tooltip("F5로 친구 방 만들기/초대 창 열기. 정식 메뉴(버튼)가 생기면 끈다")]
    private bool enableDevKey = true;

    // 방 정보에 적는 칸 이름. 방장과 참가자의 게임 버전이 다르면 들어가지 않는다 (서로 다른 규칙으로 돌면 버그가 난다).
    private const string BuildVersionKey = "build";

    // Steam이 꺼져 있는 게임을 켜면서 친구 방에 넣을 때 붙여 주는 실행 옵션: "+connect_lobby 방번호"
    private const string ConnectLobbyArgument = "+connect_lobby";

    // 지금 들어가 있는 Steam 방. 없으면 null. (Lobby? = "Lobby가 있거나 없음(null)"이라는 뜻)
    private Lobby? currentLobby;

    // 방 만들기·참가를 기다리는 중에 키를 또 눌러서 두 번 실행되지 않게 막는다.
    private bool isBusy;

    private void OnEnable()
    {
        // 게임이 켜져 있을 때 친구의 초대를 수락하거나 친구 목록에서 "게임 참가"를 누르면 Steam이 알려 준다.
        SteamFriends.OnGameLobbyJoinRequested += HandleLobbyJoinRequested;
        launcher.StateChanged += HandleSessionStateChanged;
    }

    private void OnDisable()
    {
        SteamFriends.OnGameLobbyJoinRequested -= HandleLobbyJoinRequested;
        if (launcher != null)
        {
            launcher.StateChanged -= HandleSessionStateChanged;
        }
        LeaveLobby();
    }

    // Start: SteamBootstrap.Awake(Steam 연결)가 끝난 뒤에 불린다.
    private void Start()
    {
        // 게임이 꺼진 상태에서 친구 방에 "게임 참가"를 누르면, Steam이 방 번호를 붙여서 게임을 켠다.
        if (steam.IsReady && TryGetLobbyIdFromCommandLine(out ulong lobbyId))
        {
            JoinLobby(lobbyId);
        }
    }

    private void Update()
    {
        if (!enableDevKey || !DevTools.Enabled)
        {
            return;
        }
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f5Key.wasPressedThisFrame)
        {
            HostWithFriends();
        }
    }

    // ---------------------------------------------------------------- 방장

    /// <summary>
    /// 친구와 할 방을 연다. 이미 내가 방장이면 초대 창만 다시 연다.
    /// 나중에 메뉴의 "친구와 하기" 버튼도 이 함수를 부르면 된다.
    /// </summary>
    public async void HostWithFriends()
    {
        if (!steam.EnsureReady()) // 에디터에서는 여기서 처음 Steam에 연결한다
        {
            launcher.ReportFailure(NetworkSessionLauncher.SteamUnavailableReason);
            return;
        }
        if (launcher.State == NetworkSessionLauncher.SessionState.Host && currentLobby.HasValue)
        {
            SteamFriends.OpenGameInviteOverlay(currentLobby.Value.Id);
            return;
        }
        if (isBusy || !launcher.CanStartSession)
        {
            return;
        }

        isBusy = true;
        try
        {
            // 최대 인원은 연결 관리자와 같게 (8명). Steam이 방을 만들어 줄 때까지 기다린다.
            Lobby? created = await SteamMatchmaking.CreateLobbyAsync(launcher.MaxPlayers);
            if (!created.HasValue)
            {
                launcher.ReportFailure(NetworkSessionLauncher.DisconnectedReason);
                return;
            }

            Lobby lobby = created.Value;
            lobby.SetFriendsOnly();   // 친구만 찾을 수 있다
            lobby.SetJoinable(true);  // 친구 목록에 "게임 참가"가 보이게 한다
            lobby.SetData(BuildVersionKey, Application.version);
            currentLobby = lobby;

            // Steam 중계로 방장(서버 겸 플레이어)을 시작한다. 참가자는 방 주인(=나)의 Steam 번호로 찾아온다.
            if (!launcher.StartHostWith(relayTransport))
            {
                LeaveLobby();
                return;
            }
            SteamFriends.OpenGameInviteOverlay(lobby.Id);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[SteamLobbyService] 방을 만들지 못했습니다: " + exception.Message);
            LeaveLobby();
        }
        finally
        {
            // finally: 위에서 return으로 빠져나가도 꼭 실행된다. 기다림 표시를 항상 풀어 준다.
            isBusy = false;
        }
    }

    // ---------------------------------------------------------------- 참가자

    private void HandleLobbyJoinRequested(Lobby lobby, SteamId friendId)
    {
        JoinLobby(lobby.Id);
    }

    /// <summary>Steam 방 번호로 친구 방에 들어간다. 다른 방에 있으면 먼저 나온다.</summary>
    public void JoinLobby(ulong lobbyId)
    {
        if (!steam.EnsureReady()) // 에디터에서는 여기서 처음 Steam에 연결한다
        {
            launcher.ReportFailure(NetworkSessionLauncher.SteamUnavailableReason);
            return;
        }
        if (isBusy)
        {
            return;
        }
        StartCoroutine(JoinLobbyRoutine(lobbyId));
    }

    // 코루틴(IEnumerator): 여러 프레임에 걸쳐 조금씩 진행하는 함수. yield return null = "다음 프레임에 이어서".
    private IEnumerator JoinLobbyRoutine(ulong lobbyId)
    {
        isBusy = true;

        // 혼자 하던 중이 아니라 다른 방에 있었다면 먼저 나온다. 나가는 데 몇 프레임 걸려서 끝날 때까지 기다린다.
        if (launcher.State != NetworkSessionLauncher.SessionState.Offline)
        {
            launcher.Leave();
        }
        LeaveLobby();
        while (!launcher.CanStartSession)
        {
            yield return null;
        }

        // Steam에 방 입장을 부탁하고, 답이 올 때까지 매 프레임 확인한다.
        Task<Lobby?> joinTask = SteamMatchmaking.JoinLobbyAsync(lobbyId);
        while (!joinTask.IsCompleted)
        {
            yield return null;
        }

        isBusy = false;
        Lobby? joined = joinTask.Status == TaskStatus.RanToCompletion ? joinTask.Result : null;
        if (!joined.HasValue)
        {
            launcher.ReportFailure(NetworkSessionLauncher.DisconnectedReason);
            yield break;
        }

        Lobby lobby = joined.Value;
        currentLobby = lobby;

        // 버전이 다르면 들어가지 않는다 (예: 한 사람만 업데이트를 받았을 때).
        if (lobby.GetData(BuildVersionKey) != Application.version)
        {
            LeaveLobby();
            launcher.ReportFailure(NetworkSessionLauncher.VersionMismatchReason);
            yield break;
        }

        // 방 주인 = 방장. 그 사람의 Steam 번호로 중계 연결을 건다.
        relayTransport.TargetSteamId = lobby.Owner.Id;
        if (!launcher.StartClientWith(relayTransport))
        {
            LeaveLobby();
        }
    }

    // ---------------------------------------------------------------- 정리

    // 네트워크 방에서 나오면(직접 나감, 방장이 방을 닫음, 끊김) Steam 방에서도 나온다.
    // 그래야 친구 목록에 "게임 참가"가 남아서 다른 친구가 빈 방에 들어오는 일이 없다.
    private void HandleSessionStateChanged(NetworkSessionLauncher.SessionState state)
    {
        if (state == NetworkSessionLauncher.SessionState.Offline && !isBusy)
        {
            LeaveLobby();
        }
    }

    private void LeaveLobby()
    {
        if (currentLobby.HasValue)
        {
            currentLobby.Value.Leave();
            currentLobby = null;
        }
    }

    // 실행 옵션에서 "+connect_lobby 123456" 을 찾는다. 게임을 켤 때 한 번만 부르므로 새 메모리를 써도 괜찮다.
    // public: 메인화면(MainMenuController)도 "친구 방에서 켜졌는지" 확인해야 해서 열어 둔다.
    public static bool TryGetLobbyIdFromCommandLine(out ulong lobbyId)
    {
        lobbyId = 0;
        string[] arguments = Environment.GetCommandLineArgs();
        for (int i = 0; i < arguments.Length - 1; i++)
        {
            if (arguments[i] == ConnectLobbyArgument)
            {
                return ulong.TryParse(arguments[i + 1], out lobbyId);
            }
        }
        return false;
    }
}
