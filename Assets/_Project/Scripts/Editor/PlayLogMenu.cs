// =============================================================================
// PlayLogMenu.cs
// 역할: 에디터 메뉴에서 플레이 기록 폴더를 연다. 폴더가 깊숙이 있어서 손으로 찾기 어렵다.
// 붙이는 곳: 붙이지 않는다. 메뉴 Mirage Crew → Open Play Logs(플레이 기록 폴더 열기).
// =============================================================================
using System.IO;
using UnityEditor;

public static class PlayLogMenu
{
    // Play 중에도 눌러도 된다: 씬을 만들지 않고 탐색기만 연다.
    [MenuItem("Mirage Crew/Open Play Logs (플레이 기록 폴더 열기)", priority = 900)]
    private static void OpenFolder()
    {
        Directory.CreateDirectory(PlayLogRecorder.FolderPath); // 아직 한 번도 플레이하지 않았어도 열리게
        EditorUtility.RevealInFinder(PlayLogRecorder.FolderPath);
    }
}
