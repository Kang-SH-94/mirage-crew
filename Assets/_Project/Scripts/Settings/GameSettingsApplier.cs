// =============================================================================
// GameSettingsApplier.cs
// 역할: 게임이 켜질 때 저장된 설정을 불러와 반영하고, 설정이 바뀌거나 씬이 바뀔 때마다 다시 반영한다.
//       (화면, 그래픽, 언어, 전체 볼륨, 바꾼 키. 마우스 감도처럼 한 스크립트만 쓰는 값은 그 스크립트가 직접 읽는다)
//       음성 키(누르고 말하기, 마이크 볼륨)를 듣는 VoiceInputController도 같은 오브젝트에 붙인다.
// 붙이는 곳: 씬에 붙일 필요 없다. 게임이 시작되면 스스로 "GameSettings" 오브젝트를 만들어 붙는다.
//
// 왜 스스로 만들어지나:
//   어느 씬에서 Play를 눌러도 설정이 반영되어야 하는데, 씬마다 손으로 붙이면 빠뜨리기 쉽다.
//   [RuntimeInitializeOnLoadMethod]는 "첫 씬을 열기 전에 이 함수를 한 번 불러 달라"는 유니티 표시다.
// =============================================================================
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameSettingsApplier : MonoBehaviour
{
    private GraphicsSettingsApplier graphicsApplier;

    // 게임에 하나뿐인 설정 담당. 지역 분위기 바꾸기(SetSceneFog)에서 찾아 쓴다.
    private static GameSettingsApplier instance;

    /// <summary>
    /// 지역 분위기가 바뀌어 안개 거리가 달라졌을 때 부른다. 그래픽 설정(그리는 거리 배율, 안개 켜기/끄기)을 지키며 새 안개를 입힌다.
    /// </summary>
    public static void SetSceneFog(float start, float end)
    {
        if (instance == null)
        {
            // 설정 담당이 없으면(테스트 등) 그냥 그대로 입힌다
            RenderSettings.fogStartDistance = start;
            RenderSettings.fogEndDistance = end;
            return;
        }
        instance.graphicsApplier.SetSceneFog(start, end);
        instance.graphicsApplier.Apply(GameSettingsStore.Current);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateOnGameStart()
    {
        GameObject settingsObject = new GameObject("GameSettings");
        // 씬이 바뀌어도 사라지지 않게 한다 (지역 이동 때 씬을 바꿔도 설정 담당은 하나로 유지).
        DontDestroyOnLoad(settingsObject);
        settingsObject.AddComponent<GameSettingsApplier>();
        settingsObject.AddComponent<VoiceInputController>();
    }

    private void Awake()
    {
        instance = this;
        graphicsApplier = new GraphicsSettingsApplier(transform);

        // 언어와 화면은 씬과 상관없으므로 바로 반영한다 (첫 화면 글자부터 고른 언어로 나오게).
        GameSettingsData settings = GameSettingsStore.Current;
        ApplyLanguage(settings);
        DisplaySettingsApplier.Apply(settings);
        AudioVolume.ApplyMaster(settings);
        KeyBindingApplier.Apply(settings);
    }

    private void OnEnable()
    {
        GameSettingsStore.Changed += HandleSettingsChanged;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        GameSettingsStore.Changed -= HandleSettingsChanged;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    // 씬이 열리면 그 씬의 안개·카메라를 기준값으로 기억한 뒤 그래픽 설정을 입힌다.
    // (첫 씬도 이 이벤트로 들어온다)
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        graphicsApplier.CaptureSceneDefaults();
        graphicsApplier.Apply(GameSettingsStore.Current);
        // 게임 시작 직후에는 입력 설정이 아직 준비 안 됐을 수 있어서 씬이 열릴 때 한 번 더 입힌다 (같으면 건너뜀).
        KeyBindingApplier.Apply(GameSettingsStore.Current);
    }

    private void HandleSettingsChanged()
    {
        GameSettingsData settings = GameSettingsStore.Current;
        ApplyLanguage(settings);
        DisplaySettingsApplier.Apply(settings);
        AudioVolume.ApplyMaster(settings);
        KeyBindingApplier.Apply(settings);
        graphicsApplier.Apply(settings);
    }

    private static void ApplyLanguage(GameSettingsData settings)
    {
        // -1 = 컴퓨터 언어를 따라감 (Localization이 처음 켤 때 알아서 정함)
        if (settings.language >= 0)
        {
            Localization.SetLanguage((GameLanguage)settings.language);
        }
    }
}
