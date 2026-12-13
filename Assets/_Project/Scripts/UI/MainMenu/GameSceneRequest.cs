// =============================================================================
// GameSceneRequest.cs
// 역할: "메인화면 ↔ 게임 맵" 사이의 약속을 한곳에 모은다.
//       - 어떤 맵을 시작할지 기억한다 (메인화면의 시작 버튼이 그 맵을 불러온다).
//       - 게임 맵에서 메인화면으로 돌아가는 함수를 준다 (Esc 옵션 메뉴의 "메인화면으로" 버튼이 쓴다).
// 붙이는 곳: 붙이지 않는다 (static 도구 클래스). 쓰는 곳: MainMenuGate, MainMenuController, MenuSceneLauncher, OptionsMenu.
//
// 모든 시작은 메인화면부터: 에디터에서 맵 씬을 열고 Play를 눌러도 MainMenuGate가 먼저 메인화면으로 보냈다가
//   고른 맵으로 돌아오게 한다. 맵을 다시 시작(씬 다시 불러오기)할 때는 메인화면을 거치지 않는다 (CameFromMenu가 true로 남는다).
// =============================================================================
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GameSceneRequest
{
    /// <summary>메인화면 씬 이름 (빌드 설정에 들어 있어야 한다)</summary>
    public const string MenuSceneName = "MainMenu";

    /// <summary>메인화면에서 시작할 맵 씬 이름. 비어 있으면 메인화면의 기본 맵(Expedition)을 쓴다.</summary>
    public static string PendingScene { get; set; }

    /// <summary>이번 플레이에서 메인화면을 거쳤는지. 거쳤으면 맵 씬의 MainMenuGate가 가만히 있는다.</summary>
    public static bool CameFromMenu { get; set; }

    // 에디터에서 "도메인 다시 불러오기"를 꺼 두어도 Play를 누를 때마다 처음 상태로 시작하게 한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        PendingScene = null;
        CameFromMenu = false;
    }

    /// <summary>메인화면 씬을 불러올 수 있는지 (빌드 설정에 있는지).</summary>
    public static bool CanLoadMenu()
    {
        return Application.CanStreamedLevelBeLoaded(MenuSceneName);
    }

    /// <summary>
    /// 지금 맵에서 메인화면으로 돌아간다. 방에 들어와 있으면 먼저 방을 나간다.
    /// 지금 맵은 PendingScene에 기억해 둔다 (메인화면에서 시작하면 같은 맵이 열린다).
    /// </summary>
    public static void ReturnToMainMenu()
    {
        if (!CanLoadMenu())
        {
            Debug.LogWarning("[GameSceneRequest] 메인화면 씬이 빌드 설정에 없습니다. 메뉴 Mirage Crew의 메인화면 만들기를 먼저 실행하세요.");
            return;
        }
        PendingScene = SceneManager.GetActiveScene().name;
        NetworkSessionLauncher launcher = Object.FindAnyObjectByType<NetworkSessionLauncher>();
        if (launcher != null)
        {
            launcher.Leave(); // 방을 나간다 (혼자 하기면 아무 일도 없다)
        }
        Time.timeScale = 1f;
        SceneManager.LoadScene(MenuSceneName);
    }
}
