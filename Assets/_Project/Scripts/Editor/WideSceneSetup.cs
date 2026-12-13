// =============================================================================
// WideSceneSetup.cs  (에디터 전용)
// 역할: 15분 큰 맵(넓은 협곡·넓은 테마·넓은 실내) 씬 빌더들이 공통으로 쓰는 마무리 도구.
//       - 플레이어에 혼자 하기 재시작(SoloDeathRestart)을 붙인다.
//       - "메인화면부터 시작" 문지기(MainMenuGate)를 만든다.
//       - 씬을 빌드 설정(Build Settings)에 넣는다. 씬 다시 불러오기(재시작)에는 목록에 있어야 한다.
// 쓰는 곳: WideCanyonSceneBuilder, WideThemeSceneBuilder, WideInteriorSceneBuilder (씬을 만들 때 한 번씩).
// =============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class WideSceneSetup
{
    /// <summary>플레이어에 재시작 스크립트를 붙인다 (이미 있으면 그대로).</summary>
    public static void AddSoloRestart(GameObject player)
    {
        if (player.GetComponent<SoloDeathRestart>() == null)
        {
            player.AddComponent<SoloDeathRestart>();
        }
    }

    /// <summary>"메인화면부터 시작" 문지기를 만든다 (이미 있으면 그대로). 원정 맵과 큰 맵에 쓴다. 테스트 전용 맵에는 쓰지 않는다.</summary>
    public static void AddMainMenuGate()
    {
        if (Object.FindFirstObjectByType<MainMenuGate>() == null)
        {
            new GameObject("MainMenuGate").AddComponent<MainMenuGate>();
        }
    }

    /// <summary>씬을 빌드 설정 목록 끝에 넣는다 (이미 있으면 그대로). SaveScene 뒤에 부른다.</summary>
    public static void RegisterInBuildSettings(string scenePath)
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (scenes.Exists(scene => scene.path == scenePath))
        {
            return;
        }
        scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
