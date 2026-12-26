// =============================================================================
// NetworkSessionLauncher.cs
// 역할: 방 만들기(방장), 방 참가, 나가기를 맡는다. 몇 명이 들어와 있는지 세고, 8명이 차면 더 받지 않는다.
// 붙이는 곳: 씬의 "NetworkManager" 오브젝트 (NetworkManager, UnityTransport와 같이). 맵 빌더가 만든다.
//
// 방식: 방장 PC가 서버를 겸한다 (리슨 서버). 따로 빌리는 서버가 없어서 서버비가 0원이다.
//   통로(transport)는 두 가지:
//   - 친구와 할 때: Steam 중계 (SteamRelayTransport). 방 만들기·초대·참가는 SteamLobbyService가 이 스크립트를 부른다.
//   - 개발 시험용: 주소(IP) 직접 접속 (UnityTransport). PC 한 대에서 창 여러 개로 시험할 때 쓴다.
//
// 개발용 키 (Play 중):
//   F2 = IP 방 만들기 (내가 방장)
//   F3 = IP 방 참가 (Inspector의 Join Address 주소로. 같은 PC면 127.0.0.1)
//   F4 = 나가기
//   (F5 = Steam 친구 방 만들기/초대는 SteamLobbyService에 있다)
//
// 혼자 할 때는 아무 키도 안 누르면 된다. 네트워크를 켜지 않으면 예전과 똑같이 혼자 하기로 돈다.
// =============================================================================
using System;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(NetworkManager))]
[RequireComponent(typeof(UnityTransport))]
public class NetworkSessionLauncher : MonoBehaviour
{
    /// <summary>지금 네트워크 상태</summary>
    public enum SessionState
    {
        Offline,     // 혼자 하기 (네트워크 꺼짐)
        Connecting,  // 방에 들어가는 중
        Host,        // 내가 방장
        Client,      // 남의 방에 들어가 있음
    }

    [Header("접속")]
    [SerializeField, Tooltip("F3으로 참가할 방장 주소. 같은 PC에서 창 여러 개로 시험할 때는 127.0.0.1")]
    private string joinAddress = "127.0.0.1";

    [SerializeField, Tooltip("통신에 쓰는 번호(포트). 방장과 참가자가 같아야 한다")]
    private ushort port = 7777;

    [SerializeField, Range(1, 8), Tooltip("한 방에 들어올 수 있는 최대 인원 (방장 포함)")]
    private int maxPlayers = 8;

    [Header("개발용")]
    [SerializeField, Tooltip("F2 방 만들기 / F3 참가 / F4 나가기 키를 쓸지. 정식 메뉴가 생기면 끈다")]
    private bool enableDevKeys = true;

    /// <summary>상태가 바뀔 때 (화면 글자를 고치라고 알려 준다)</summary>
    public event Action<SessionState> StateChanged;

    /// <summary>방 안 인원이 바뀔 때</summary>
    public event Action<int> PlayerCountChanged;

    public SessionState State { get; private set; } = SessionState.Offline;
    public int PlayerCount { get; private set; }
    public int MaxPlayers => maxPlayers;

    /// <summary>마지막 접속 실패 이유 (예: 방이 꽉 참). 없으면 빈 글자</summary>
    public string LastFailReason { get; private set; } = string.Empty;

    // 방장이 "방이 꽉 찼다"고 거절할 때 보내는 표시. 참가자 쪽 화면은 이 표시를 보고 번역된 문장을 고른다.
    // (거절 이유를 문장으로 보내면 번역이 안 되므로 짧은 표시만 보낸다)
    public const string RoomFullReason = "room_full";
    // 그 밖의 이유로 끊겼을 때 (방장이 방을 닫음, 주소에 방이 없음 등)
    public const string DisconnectedReason = "disconnected";
    // Steam이 꺼져 있어서 친구 방을 만들거나 참가하지 못했을 때
    public const string SteamUnavailableReason = "steam_unavailable";
    // 방장과 게임 버전이 달라서 참가하지 않았을 때
    public const string VersionMismatchReason = "version_mismatch";

    private NetworkManager networkManager;
    private UnityTransport ipTransport; // 개발용 IP 접속 통로

    // 내가 F4로 나간 것인지. 스스로 나간 것은 "접속 실패"로 보이면 안 된다.
    private bool isLeavingOnPurpose;

    private void Awake()
    {
        networkManager = GetComponent<NetworkManager>();
        ipTransport = GetComponent<UnityTransport>();
    }

    private void OnEnable()
    {
        networkManager.OnClientConnectedCallback += HandleClientConnected;
        networkManager.OnClientDisconnectCallback += HandleClientDisconnected;
        // 들어오려는 사람을 받을지 방장이 정하는 함수. NetworkConfig.ConnectionApproval이 켜져 있어야 불린다 (맵 빌더가 켠다).
        networkManager.ConnectionApprovalCallback = ApproveConnection;
    }

    private void OnDisable()
    {
        // NetworkManager가 먼저 사라지는 경우(Play 종료)도 있어서 확인하고 푼다.
        if (networkManager != null)
        {
            networkManager.OnClientConnectedCallback -= HandleClientConnected;
            networkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            networkManager.ConnectionApprovalCallback = null;
        }
    }

    private void Update()
    {
        if (!enableDevKeys || !DevTools.Enabled)
        {
            return;
        }
        // Keyboard.current는 새 메모리를 만들지 않아서 매 프레임 읽어도 괜찮다.
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }
        if (keyboard.f2Key.wasPressedThisFrame)
        {
            StartHosting();
        }
        else if (keyboard.f3Key.wasPressedThisFrame)
        {
            JoinRoom(joinAddress);
        }
        else if (keyboard.f4Key.wasPressedThisFrame)
        {
            Leave();
        }
    }

    // ---------------------------------------------------------------- 밖에서 부르는 함수

    /// <summary>방이 비어 있어서(접속도, 끝내는 중도 아님) 새 방을 만들거나 참가할 수 있으면 true</summary>
    public bool CanStartSession => !networkManager.IsListening && !networkManager.ShutdownInProgress;

    /// <summary>개발용: IP 방을 만든다. 같은 PC·같은 공유기 안에서 시험할 때 쓴다.</summary>
    public void StartHosting()
    {
        // 세 번째 값 0.0.0.0 = "이 PC의 모든 네트워크 카드로 들어오는 접속을 받는다". 그래야 같은 공유기의 다른 PC도 들어올 수 있다.
        ipTransport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
        if (!StartHostWith(ipTransport) && LastFailReason.Length == 0)
        {
            Debug.LogWarning("[NetworkSessionLauncher] 방을 만들지 못했습니다. 같은 포트(" + port + ")를 다른 프로그램이 쓰고 있는지 확인하세요.");
        }
    }

    /// <summary>개발용: 주소(IP)로 방에 참가한다. 친구와 할 때는 Steam 방(SteamLobbyService)을 쓴다.</summary>
    public void JoinRoom(string address)
    {
        ipTransport.SetConnectionData(address, port);
        StartClientWith(ipTransport);
    }

    /// <summary>
    /// 정해진 통로(transport)로 방을 연다. 이 PC가 방장(서버 겸 플레이어)이 된다.
    /// 통로: 개발용 IP는 UnityTransport, 친구와 할 때는 SteamRelayTransport.
    /// </summary>
    public bool StartHostWith(NetworkTransport sessionTransport)
    {
        if (!CanStartSession)
        {
            return false; // 이미 방에 있거나, 나가는 중이다
        }
        LastFailReason = string.Empty;
        isLeavingOnPurpose = false;
        networkManager.NetworkConfig.NetworkTransport = sessionTransport;
        if (!networkManager.StartHost())
        {
            return false;
        }
        SetState(SessionState.Host);
        return true;
    }

    /// <summary>정해진 통로(transport)로 방장에게 참가한다.</summary>
    public bool StartClientWith(NetworkTransport sessionTransport)
    {
        if (!CanStartSession)
        {
            return false;
        }
        LastFailReason = string.Empty;
        isLeavingOnPurpose = false;
        networkManager.NetworkConfig.NetworkTransport = sessionTransport;
        // 다시 들어왔을 때 방장이 알아보도록 이 PC의 고유 열쇠를 같이 보낸다 (옛 방장은 그냥 무시한다)
        networkManager.NetworkConfig.ConnectionData = PlayerKeyPayload.Encode(GetOrCreateLocalPlayerKey());
        if (!networkManager.StartClient())
        {
            return false;
        }
        // 실제로 들어간 것은 방장이 받아 줬을 때(HandleClientConnected)다. 그 전까지는 "접속 중".
        SetState(SessionState.Connecting);
        return true;
    }

    /// <summary>방 밖의 이유(예: Steam이 꺼져 있음)로 시작하지 못했을 때, 화면에 이유를 보여 주려고 부른다.</summary>
    public void ReportFailure(string reason)
    {
        LastFailReason = reason;
        // 상태가 그대로 Offline이어도 화면이 이유를 다시 그리도록 알린다.
        StateChanged?.Invoke(State);
    }

    /// <summary>방에서 나간다. 방장이 나가면 방이 닫히고 모두 혼자 하기로 돌아간다.</summary>
    public void Leave()
    {
        if (!networkManager.IsListening)
        {
            return;
        }
        isLeavingOnPurpose = true;
        networkManager.Shutdown();
        SetPlayerCount(0);
        SetState(SessionState.Offline);
    }

    // ---------------------------------------------------------------- 인원 세기

    // NetworkCrewAvatar가 생기고 사라질 때 부른다. 방장·참가자 모두 같은 방식으로 세므로
    // 참가자 화면에도 인원이 맞게 나온다. (참가자는 "접속한 사람 목록"을 받지 못해서 이렇게 센다)
    public void RegisterAvatar()
    {
        SetPlayerCount(PlayerCount + 1);
    }

    public void UnregisterAvatar()
    {
        SetPlayerCount(Mathf.Max(0, PlayerCount - 1));
    }

    // ---------------------------------------------------------------- 네트워크 알림

    // 방장 PC만 쓰는 표: 접속 번호 → 그 사람의 고유 열쇠. 다시 들어온 사람의 마지막 지역을 찾는 데 쓴다.
    private readonly System.Collections.Generic.Dictionary<ulong, string> playerKeysByClient =
        new System.Collections.Generic.Dictionary<ulong, string>(8);

    /// <summary>방장 PC: 이 접속 번호 사람의 고유 열쇠. 열쇠를 안 보낸 사람이면 false.</summary>
    public bool TryGetPlayerKey(ulong clientId, out string playerKey)
    {
        return playerKeysByClient.TryGetValue(clientId, out playerKey);
    }

    // 이 PC의 고유 열쇠. 처음 한 번만 임의로 만들어 저장한다. 이름·계정과 무관한 임의의 글자다.
    // (같은 PC에서 창을 여러 개 띄우면 열쇠가 같아서, 방장은 이미 접속 중인 열쇠는 복귀 대상으로 보지 않는다)
    private static string GetOrCreateLocalPlayerKey()
    {
        const string PrefsName = "mirage.playerKey";
        string key = PlayerPrefs.GetString(PrefsName, string.Empty);
        if (string.IsNullOrEmpty(key))
        {
            key = Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(PrefsName, key);
        }
        return key;
    }

    // 방장에서만 불린다: 새 사람이 들어오려 할 때 받을지 정한다.
    private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        // ConnectedClientsIds에는 방장 자신도 들어 있다.
        bool hasRoom = networkManager.ConnectedClientsIds.Count < maxPlayers;
        if (hasRoom && PlayerKeyPayload.TryDecode(request.Payload, out string playerKey))
        {
            playerKeysByClient[request.ClientNetworkId] = playerKey; // 열쇠를 안 보낸 옛 참가자는 기록하지 않는다
        }
        response.Approved = hasRoom;
        response.CreatePlayerObject = hasRoom; // 받으면 그 사람 캐릭터(NetworkCrewAvatar)를 만든다
        if (!hasRoom)
        {
            response.Reason = RoomFullReason;
        }
    }

    private void HandleClientConnected(ulong clientId)
    {
        // 참가자 입장에서 "내가 들어갔다"는 알림일 때만 상태를 바꾼다.
        if (!networkManager.IsServer && clientId == networkManager.LocalClientId)
        {
            SetState(SessionState.Client);
        }
    }

    private void HandleClientDisconnected(ulong clientId)
    {
        // 방장에게는 "누가 나갔다"는 알림이라 상태는 그대로다 (인원은 캐릭터가 사라질 때 줄어든다).
        if (networkManager.IsServer)
        {
            return;
        }
        // 참가자: 접속 실패, 방장이 방을 닫음, 꽉 차서 거절됨 모두 여기로 온다.
        if (isLeavingOnPurpose)
        {
            LastFailReason = string.Empty;
        }
        else
        {
            // 이유가 비어 있어도(방장을 못 찾음 등) "끊겼다"는 것은 알려야 해서 기본 표시를 넣는다.
            string reason = networkManager.DisconnectReason;
            LastFailReason = string.IsNullOrEmpty(reason) ? DisconnectedReason : reason;
        }
        SetPlayerCount(0);
        SetState(SessionState.Offline);
    }

    // ---------------------------------------------------------------- 도움 함수

    private void SetState(SessionState newState)
    {
        if (State == newState)
        {
            return;
        }
        State = newState;
        // 방에 있는 동안은 창이 뒤로 가도(다른 창을 눌러도) 게임을 계속 돌린다.
        // 안 그러면 멈춘 창이 신호를 못 보내서 "끊김"으로 처리된다. 혼자 할 때는 꺼서 뒤에 있을 때 PC를 쉬게 한다.
        Application.runInBackground = newState != SessionState.Offline;
        StateChanged?.Invoke(State);
    }

    private void SetPlayerCount(int count)
    {
        if (PlayerCount == count)
        {
            return;
        }
        PlayerCount = count;
        PlayerCountChanged?.Invoke(PlayerCount);
    }
}
