// =============================================================================
// MenuSceneLauncher.cs
// 역할: 메인화면에서 게임 씬(원정 맵)을 불러오고, 불러온 뒤에 "친구 방 만들기/참가"를 이어서 실행한다.
// 붙이는 곳: 따로 붙이지 않는다. MainMenuController가 시작 버튼을 눌렀을 때 임시 오브젝트를 만들어 붙인다.
//
// 왜 따로 있나:
//   메인화면 씬이 사라지면 메인화면의 스크립트도 같이 사라진다. 그래서 "씬이 바뀐 뒤에 할 일"
//   (친구 방 열기, 초대받은 방 들어가기)을 맡을 오브젝트가 씬이 바뀌어도 남아 있어야 한다 (DontDestroyOnLoad).
//   일을 마치면 스스로 사라진다.
//
// 코루틴(IEnumerator): 여러 프레임에 걸쳐 조금씩 진행하는 함수. yield return null = "다음 프레임에 이어서".
// =============================================================================
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>메인화면에서 고른 시작 방법</summary>
public enum MenuLaunchMode
{
    Solo,            // 혼자 시작
    HostWithFriends, // 친구 방을 열고 초대 창을 띄운다
    JoinLobby,       // 초대받은 Steam 방에 들어간다
}

public class MenuSceneLauncher : MonoBehaviour
{
    [SerializeField, Min(1), Tooltip("새 씬이 열린 뒤 몇 프레임을 기다렸다가 방 만들기·참가를 실행할지. 새 씬의 Awake와 Start(Steam 연결, 방 담당 준비)가 끝나기를 기다리는 시간이다")]
    private int waitFramesAfterLoad = 2;

    /// <summary>씬을 불러오기 시작한다. 씬이 바뀌어도 이 오브젝트는 남는다.</summary>
    public void Begin(string sceneName, MenuLaunchMode mode, ulong lobbyId)
    {
        DontDestroyOnLoad(gameObject);
        GameSceneRequest.CameFromMenu = true; // 메인화면을 거쳤다: 맵 씬의 MainMenuGate가 다시 메인화면으로 보내지 않는다
        StartCoroutine(LoadAndLaunch(sceneName, mode, lobbyId));
    }

    private IEnumerator LoadAndLaunch(string sceneName, MenuLaunchMode mode, ulong lobbyId)
    {
        // 비동기로 불러온다: 큰 씬을 불러오는 동안에도 메인화면이 멈추지 않고 "불러오는 중"이 보인다.
        AsyncOperation load = SceneManager.LoadSceneAsync(sceneName);
        if (load == null)
        {
            Debug.LogError("[MenuSceneLauncher] 씬을 불러오지 못했습니다: " + sceneName);
            Destroy(gameObject);
            yield break;
        }
        while (!load.isDone)
        {
            yield return null;
        }

        if (mode != MenuLaunchMode.Solo)
        {
            for (int i = 0; i < waitFramesAfterLoad; i++)
            {
                yield return null;
            }
            RunNetworkStart(mode, lobbyId);
        }
        Destroy(gameObject);
    }

    // 새 씬에 있는 방 담당(SteamLobbyService)에게 일을 시킨다. 한 번만 찾으므로 비용은 신경 쓰지 않아도 된다.
    private static void RunNetworkStart(MenuLaunchMode mode, ulong lobbyId)
    {
        SteamLobbyService lobbyService = FindAnyObjectByType<SteamLobbyService>();
        if (lobbyService == null)
        {
            Debug.LogWarning("[MenuSceneLauncher] 새 씬에 SteamLobbyService가 없어 방을 열지 못했습니다. 혼자 하기로 시작합니다.");
            return;
        }

        if (mode == MenuLaunchMode.HostWithFriends)
        {
            lobbyService.HostWithFriends();
        }
        else
        {
            lobbyService.JoinLobby(lobbyId);
        }
    }
}
