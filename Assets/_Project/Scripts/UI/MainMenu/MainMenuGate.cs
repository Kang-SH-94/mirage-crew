// =============================================================================
// MainMenuGate.cs
// 역할: 맵 씬을 메인화면을 거치지 않고 바로 시작했으면(에디터에서 맵을 열고 Play) 메인화면으로 먼저 보낸다.
//       메인화면에서 "시작"을 누르면 이 맵이 다시 열린다 (GameSceneRequest.PendingScene).
// 붙이는 곳: 원정 맵(Expedition)과 15분 큰 맵의 빈 오브젝트 "MainMenuGate" (WideSceneSetup·ExpeditionMapBuilder가 만든다).
//            함정 전시장 같은 테스트 전용 맵에는 붙이지 않는다 (거기서는 Play를 누르면 바로 시작한다).
// =============================================================================
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuGate : MonoBehaviour
{
    private void Awake()
    {
        if (GameSceneRequest.CameFromMenu)
        {
            return; // 메인화면에서 왔거나, 맵을 다시 시작한 것이다
        }
        if (!GameSceneRequest.CanLoadMenu())
        {
            // 빌드 설정에 메인화면이 없으면 보낼 수 없다. 맵을 그대로 시작한다.
            Debug.LogWarning("[MainMenuGate] 메인화면 씬이 빌드 설정에 없어 맵을 바로 시작합니다.");
            GameSceneRequest.CameFromMenu = true;
            return;
        }
        GameSceneRequest.PendingScene = SceneManager.GetActiveScene().name;
        SceneManager.LoadScene(GameSceneRequest.MenuSceneName);
    }
}
