// =============================================================================
// GameSettingsData.cs
// 역할: 옵션 메뉴의 모든 설정값을 한 덩어리로 담는 상자. 이 상자가 그대로 설정 파일(settings.json)이 된다.
// 붙이는 곳: 어디에도 붙이지 않는다. GameSettingsStore가 이 상자 하나를 들고 있고, 메뉴와 적용 코드가 읽고 쓴다.
//
// 왜 필드를 public으로 두나:
//   이 클래스는 "값만 담는 상자"라서 숨길 동작이 없다. JsonUtility(유니티 기본 JSON 변환기)는
//   public 필드를 그대로 파일에 적고 읽는다. 값의 범위 검사는 SettingsRules.Sanitize가 한 곳에서 한다.
//
// 필드를 추가하거나 뜻을 바꿀 때 (CLAUDE.md 10번):
//   1) SettingsRules.CurrentVersion을 1 올린다.
//   2) SettingsRules.Migrate에 "옛 버전 → 새 버전" 옮기는 코드를 적는다.
//   필드를 "추가"만 하면 옛 파일에는 그 칸이 없으므로 아래 적힌 기본값이 그대로 쓰인다.
// =============================================================================
using System;

/// <summary>창 모드. 숫자는 파일에 저장되므로 순서를 바꾸지 않는다.</summary>
public enum WindowModeOption
{
    FullScreen = 0,   // 전체 화면 (모니터를 혼자 씀, 가장 빠름)
    Windowed = 1,     // 창
    Borderless = 2,   // 테두리 없는 창 (전체 화면처럼 보이지만 Alt+Tab이 빠름)
}

/// <summary>그래픽 프리셋. Custom = 세부 항목을 손으로 바꿔서 어느 프리셋과도 같지 않음.</summary>
public enum GraphicsPreset
{
    Low = 0,
    Medium = 1,
    High = 2,
    Custom = 3,
}

/// <summary>그림자 품질. Off는 해 그림자를 아예 그리지 않는다.</summary>
public enum ShadowQualityOption
{
    Off = 0,
    Low = 1,
    Medium = 2,
    High = 3,
}

/// <summary>볼 수 있는 거리. 안개가 끝나는 거리와 카메라가 그리는 거리를 함께 바꾼다.</summary>
public enum ViewDistanceOption
{
    Near = 0,
    Normal = 1,
    Far = 2,
}

/// <summary>계단 현상 줄이기. FXAA는 가장 가볍고, SMAA는 조금 더 무겁지만 더 깔끔하다.</summary>
public enum AntiAliasingOption
{
    Off = 0,
    Fxaa = 1,
    Smaa = 2,
}

/// <summary>음성 채팅 방식.</summary>
public enum VoiceModeOption
{
    AlwaysOn = 0,     // 항상 켜기 (말하면 바로 들림)
    PushToTalk = 1,   // 누르고 말하기 (키를 누르는 동안만 들림)
}

[Serializable]
public class GameSettingsData
{
    // 이 파일이 몇 번째 형식으로 저장됐는지. 불러올 때 이 숫자를 보고 옛 형식을 새 형식으로 옮긴다.
    public int version = SettingsRules.CurrentVersion;

    // ------------------------------------------------------------ 화면
    public WindowModeOption windowMode = WindowModeOption.Borderless;

    // 0이면 "모니터 기본 해상도"를 쓴다. (처음 켤 때 모니터에 맞추기 위해)
    public int resolutionWidth = 0;
    public int resolutionHeight = 0;

    // 프레임 제한. SettingsRules.FrameRateCaps 안의 값만 쓴다 (30/60/120/144/165).
    public int frameRateCap = 60;

    // 수직동기화. 켜면 모니터 주사율에 맞춰 그려서 화면 찢어짐이 없어지고, 프레임 제한은 무시된다.
    public bool vSync = false;

    // 밝기. -1(어둡게) ~ 0(기본) ~ +1(밝게).
    public float brightness = 0f;

    // 시야각(FOV, 도). 넓을수록 많이 보이지만 가장자리가 늘어나 보인다.
    public float fieldOfView = 60f;

    // 눈 편안함 (VisualComfortSettings가 이 값을 읽는다)
    public bool cameraShake = true;
    public bool hallucinationWobble = true;

    // ------------------------------------------------------------ 그래픽
    public GraphicsPreset graphicsPreset = GraphicsPreset.Medium;
    public ShadowQualityOption shadowQuality = ShadowQualityOption.High;  // 기본 = 중간 프리셋 (GraphicsPresets와 맞춘다)
    public bool fog = true;
    public ViewDistanceOption viewDistance = ViewDistanceOption.Normal;
    public bool ambientOcclusion = true;
    public AntiAliasingOption antiAliasing = AntiAliasingOption.Smaa;

    // 렌더 배율. 1 = 화면 해상도 그대로, 0.7 = 70% 크기로 그린 뒤 늘림 (흐려지지만 빨라짐).
    public float renderScale = 1f;

    // ------------------------------------------------------------ 소리 (0 ~ 1)
    public float masterVolume = 1f;
    public float sfxVolume = 1f;
    public float musicVolume = 0.8f;

    // 장치 이름. 빈 글자("")면 "시스템 기본값".
    public string microphoneDevice = "";
    public string outputDevice = "";

    public bool voiceChatEnabled = true;
    public VoiceModeOption voiceMode = VoiceModeOption.AlwaysOn;

    // 마이크 볼륨. 0 ~ 2 (1 = 100%). 목소리가 작은 마이크를 키울 수 있게 200%까지.
    public float microphoneVolume = 1f;

    // ------------------------------------------------------------ 조작
    // 마우스 감도 배율. 1 = 기본. 카메라 스크립트의 기본 감도에 곱한다.
    public float mouseSensitivity = 1f;
    public bool invertY = false;

    // 키 바꾸기 결과. Input System이 만들어 주는 JSON 글자를 그대로 담는다. 빈 글자면 기본 키.
    public string keyBindingOverrides = "";

    // ------------------------------------------------------------ 언어
    // GameLanguage 번호 (0 한국어, 1 영어, 2 일본어, 3 중국어 간체). -1이면 "컴퓨터 언어를 따라감".
    // (GameLanguage는 다른 어셈블리에 있어서 여기서는 숫자로 저장한다)
    public int language = -1;

    /// <summary>값을 모두 복사한 새 상자를 만든다. 메뉴에서 "적용" 전까지 고치는 임시 사본에 쓴다.</summary>
    public GameSettingsData Clone()
    {
        // MemberwiseClone: 필드를 한 칸씩 그대로 복사한다. 여기 필드는 숫자·글자뿐이라 이걸로 충분하다.
        return (GameSettingsData)MemberwiseClone();
    }
}
