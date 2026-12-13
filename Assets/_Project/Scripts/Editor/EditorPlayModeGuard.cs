// =============================================================================
// EditorPlayModeGuard.cs  (에디터 전용)
// 역할: 맵·씬을 만드는 메뉴(Mirage Crew/...)를 Play 중에 누르면 만들지 않고 안내만 띄운다.
// 붙이는 곳: 어디에도 붙이지 않는다. 각 메뉴 함수 맨 앞에서 RefuseWhilePlaying()을 부른다.
//
// 왜 필요한가 (2026-12-13 테스트): Play 중에 "U Wide Ruins" 메뉴를 누르면
//   EditorSceneManager.NewScene이 "This cannot be used during play mode" 오류를 내고 반쯤 멈췄다.
//   씬을 새로 만드는 일은 Play를 멈춘 뒤에만 할 수 있으므로, 오류 대신 무엇을 하면 되는지 알려 준다.
//   Play를 자동으로 멈추지는 않는다: 테스트 중인 판이 말없이 끝나면 더 헷갈린다.
// =============================================================================
using UnityEditor;
using UnityEngine;

public static class EditorPlayModeGuard
{
    private const string Message = "Play 중에는 맵을 만들 수 없습니다. Play(재생) 버튼을 눌러 멈춘 뒤 메뉴를 다시 눌러 주세요.";

    /// <summary>Play 중(또는 Play로 넘어가는 중)이면 안내를 띄우고 true를 돌려준다. 메뉴는 true면 바로 return 한다.</summary>
    public static bool RefuseWhilePlaying()
    {
        // isPlayingOrWillChangePlaymode: Play를 누른 직후(아직 넘어가는 중)도 막는다
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return false;
        }

        Debug.LogWarning("[맵 만들기] " + Message);
        // Game·Scene 창 위에 잠깐 뜨는 알림 (창을 막는 대화 상자 대신: 테스트 흐름을 끊지 않게)
        GUIContent note = new GUIContent(Message);
        foreach (SceneView view in SceneView.sceneViews)
        {
            view.ShowNotification(note, 4f);
        }
        EditorWindow focused = EditorWindow.focusedWindow;
        if (focused != null)
        {
            focused.ShowNotification(note, 4f);
        }
        return true;
    }
}
