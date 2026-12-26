// =============================================================================
// NetworkStatusView.cs
// 역할: 화면 위쪽 가운데에 네트워크 상태를 한 줄로 보여 준다. 예: "방장 · 3/8명", "접속 중…"
// 붙이는 곳: HUD 캔버스 안의 글자(Text) 오브젝트 "NetworkStatusText" (맵 빌더가 만든다).
//
// 상태나 인원이 "바뀔 때만" 글자를 고친다. 매 프레임 글자를 만들면 메모리가 쌓여 끊김(GC)이 생긴다.
// 글자는 번역표(Strings.csv)의 net.* 키에서 가져온다.
// 이 화면은 받은 상태만 보여 준다. 숨겨진 정보(환각, 잔액)는 여기로 오지 않는다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Text))]
public class NetworkStatusView : MonoBehaviour
{
    [SerializeField, Tooltip("상태를 읽어 올 연결 관리자 (씬의 NetworkManager 오브젝트)")]
    private NetworkSessionLauncher launcher;

    [SerializeField, Tooltip("혼자 하기일 때 개발용 키 안내(F2/F3)를 보여 줄지. 정식 메뉴가 생기면 끈다")]
    private bool showDevHintWhenOffline = true;

    // 번역표 키
    private const string OfflineHintKey = "net.offlineHint";
    private const string ConnectingKey = "net.connecting";
    private const string HostKey = "net.host";
    private const string ClientKey = "net.client";
    private const string RoomFullKey = "net.roomFull";
    private const string DisconnectedKey = "net.disconnected";
    private const string SteamUnavailableKey = "net.steamUnavailable";
    private const string VersionMismatchKey = "net.versionMismatch";

    private Text label;

    private void Awake()
    {
        label = GetComponent<Text>();
    }

    private void OnEnable()
    {
        Localization.LanguageChanged += Refresh;
        if (launcher != null)
        {
            launcher.StateChanged += HandleStateChanged;
            launcher.PlayerCountChanged += HandleCountChanged;
        }
        Refresh();
    }

    private void OnDisable()
    {
        Localization.LanguageChanged -= Refresh;
        if (launcher != null)
        {
            launcher.StateChanged -= HandleStateChanged;
            launcher.PlayerCountChanged -= HandleCountChanged;
        }
    }

    private void HandleStateChanged(NetworkSessionLauncher.SessionState state)
    {
        Refresh();
    }

    private void HandleCountChanged(int count)
    {
        Refresh();
    }

    private void Refresh()
    {
        if (launcher == null)
        {
            label.text = string.Empty;
            return;
        }

        switch (launcher.State)
        {
            case NetworkSessionLauncher.SessionState.Connecting:
                label.text = Localization.Get(ConnectingKey);
                break;
            case NetworkSessionLauncher.SessionState.Host:
                label.text = string.Format(Localization.Get(HostKey), launcher.PlayerCount, launcher.MaxPlayers);
                break;
            case NetworkSessionLauncher.SessionState.Client:
                label.text = string.Format(Localization.Get(ClientKey), launcher.PlayerCount, launcher.MaxPlayers);
                break;
            default:
                label.text = GetOfflineText();
                break;
        }
    }

    private string GetOfflineText()
    {
        // 방금 접속이 끊겼거나 거절됐다면 그 이유를 먼저 보여 준다.
        string reason = launcher.LastFailReason;
        if (reason == NetworkSessionLauncher.RoomFullReason)
        {
            return Localization.Get(RoomFullKey);
        }
        if (reason == NetworkSessionLauncher.SteamUnavailableReason)
        {
            return Localization.Get(SteamUnavailableKey);
        }
        if (reason == NetworkSessionLauncher.VersionMismatchReason)
        {
            return Localization.Get(VersionMismatchKey);
        }
        if (!string.IsNullOrEmpty(reason))
        {
            return Localization.Get(DisconnectedKey);
        }
        return showDevHintWhenOffline && DevTools.Enabled ? Localization.Get(OfflineHintKey) : string.Empty;
    }
}
