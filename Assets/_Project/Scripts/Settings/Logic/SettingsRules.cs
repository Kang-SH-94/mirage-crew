// =============================================================================
// SettingsRules.cs
// 역할: 설정값의 규칙 모음. 허용 범위, 파일 버전, 파일 글자(JSON) ↔ 설정 상자 변환, 옛 버전 옮기기.
// 붙이는 곳: 어디에도 붙이지 않는다. static 클래스라서 SettingsRules.FromJson(...)처럼 부른다.
//
// 이 파일은 화면·소리 같은 유니티 기능을 건드리지 않는 "순수 규칙"만 담는다.
// 그래서 자동 테스트(Tests/EditMode/GameSettingsTests.cs)로 확인할 수 있다.
//
// 설정 파일이 깨지거나 누가 손으로 이상한 값을 넣어도 게임이 안 켜지는 일은 없어야 한다:
//   - 글자가 JSON이 아니면 → 기본값으로 시작
//   - 숫자가 범위를 벗어나면 → 가장 가까운 허용 값으로 고침 (Sanitize)
// =============================================================================
using System;
using UnityEngine;

public static class SettingsRules
{
    // 설정 파일 형식 번호. GameSettingsData의 필드 뜻이 바뀌면 1 올리고 Migrate에 옮기는 코드를 적는다.
    public const int CurrentVersion = 1;

    // 옵션 메뉴의 프레임 제한 선택지 (CLAUDE.md 1번 목표 수치)
    public static readonly int[] FrameRateCaps = { 30, 60, 120, 144, 165 };

    public const float MinFieldOfView = 50f;
    public const float MaxFieldOfView = 90f;

    public const float MinRenderScale = 0.5f;
    public const float MaxRenderScale = 1f;

    public const float MaxMicrophoneVolume = 2f;

    public const float MinMouseSensitivity = 0.1f;
    public const float MaxMouseSensitivity = 3f;

    // 언어 개수 (한국어, 영어, 일본어, 중국어 간체). -1은 "컴퓨터 언어 따라가기".
    public const int LanguageCount = 4;
    public const int AutoLanguage = -1;

    public static GameSettingsData CreateDefault()
    {
        return new GameSettingsData();
    }

    /// <summary>
    /// 파일에서 읽은 글자를 설정 상자로 바꾼다. 글자가 비었거나 깨졌으면 기본값을 돌려준다.
    /// 옛 버전이면 새 버전으로 옮기고, 범위를 벗어난 값은 고친다.
    /// </summary>
    public static GameSettingsData FromJson(string json)
    {
        GameSettingsData data = CreateDefault();
        if (string.IsNullOrWhiteSpace(json))
        {
            return data;
        }

        // 버전 칸만 먼저 읽는다. 기본값 상자의 version은 "현재 버전"이라,
        // 옛 파일에 version 칸이 없을 때 현재 버전으로 착각하지 않게 따로 확인한다.
        int savedVersion;
        try
        {
            VersionOnly versionOnly = JsonUtility.FromJson<VersionOnly>(json);
            savedVersion = versionOnly != null ? versionOnly.version : 0;

            // FromJsonOverwrite: 파일에 "있는" 칸만 덮어쓴다. 파일에 없는 칸(새로 생긴 설정)은 기본값이 남는다.
            JsonUtility.FromJsonOverwrite(json, data);
        }
        catch (ArgumentException)
        {
            // JSON 형식이 아니다(파일이 깨짐). 기본값으로 시작하고 다음 저장 때 새 파일로 덮어쓴다.
            Debug.LogWarning("[SettingsRules] 설정 파일을 읽지 못해 기본값으로 시작합니다.");
            return CreateDefault();
        }

        Migrate(data, savedVersion);
        Sanitize(data);
        return data;
    }

    public static string ToJson(GameSettingsData data)
    {
        // true = 사람이 읽기 좋게 줄바꿈과 들여쓰기를 넣는다. 설정 파일은 작아서 크기 차이가 거의 없다.
        return JsonUtility.ToJson(data, true);
    }

    /// <summary>
    /// 옛 버전 파일을 현재 버전으로 옮긴다. 버전마다 한 단계씩 차례로 옮긴다.
    /// (예: 1 → 2 → 3. 이렇게 하면 아주 옛 파일도 모든 단계를 거쳐 안전하게 올라온다)
    /// </summary>
    public static void Migrate(GameSettingsData data, int savedVersion)
    {
        // 버전 0 = 버전 칸이 없는 파일. 지금 형식(1)과 필드가 같으므로 옮길 것이 없다.
        // 나중에 형식이 바뀌면 여기에 이어서 적는다:
        //   if (savedVersion < 2) { ... 1 → 2로 옮기는 코드 ... }

        // 새 버전 게임에서 저장한 파일을 옛 게임이 읽는 경우(savedVersion > CurrentVersion)에는
        // 아는 칸만 읽고 버전은 현재 것으로 적는다. 모르는 칸은 다음 저장 때 사라진다.
        data.version = CurrentVersion;
    }

    /// <summary>범위를 벗어난 값을 가장 가까운 허용 값으로 고친다. 깨진 값으로 게임이 이상해지는 것을 막는다.</summary>
    public static void Sanitize(GameSettingsData data)
    {
        data.windowMode = ClampEnum(data.windowMode, WindowModeOption.FullScreen, WindowModeOption.Borderless, WindowModeOption.Borderless);

        // 해상도: 둘 다 양수이거나, 둘 다 0(모니터 기본)이어야 한다.
        if (data.resolutionWidth <= 0 || data.resolutionHeight <= 0)
        {
            data.resolutionWidth = 0;
            data.resolutionHeight = 0;
        }

        data.frameRateCap = NearestFrameRateCap(data.frameRateCap);
        data.brightness = ClampFinite(data.brightness, -1f, 1f, 0f);
        data.fieldOfView = ClampFinite(data.fieldOfView, MinFieldOfView, MaxFieldOfView, 60f);

        data.graphicsPreset = ClampEnum(data.graphicsPreset, GraphicsPreset.Low, GraphicsPreset.Custom, GraphicsPreset.Medium);
        data.shadowQuality = ClampEnum(data.shadowQuality, ShadowQualityOption.Off, ShadowQualityOption.High, ShadowQualityOption.Medium);
        data.viewDistance = ClampEnum(data.viewDistance, ViewDistanceOption.Near, ViewDistanceOption.Far, ViewDistanceOption.Normal);
        data.antiAliasing = ClampEnum(data.antiAliasing, AntiAliasingOption.Off, AntiAliasingOption.Smaa, AntiAliasingOption.Fxaa);
        data.renderScale = ClampFinite(data.renderScale, MinRenderScale, MaxRenderScale, 1f);

        // 프리셋 이름과 세부 항목이 서로 안 맞으면(파일을 손으로 고친 경우) 세부 항목을 믿는다.
        data.graphicsPreset = GraphicsPresets.Detect(data);

        data.masterVolume = ClampFinite(data.masterVolume, 0f, 1f, 1f);
        data.sfxVolume = ClampFinite(data.sfxVolume, 0f, 1f, 1f);
        data.musicVolume = ClampFinite(data.musicVolume, 0f, 1f, 0.8f);
        data.microphoneVolume = ClampFinite(data.microphoneVolume, 0f, MaxMicrophoneVolume, 1f);
        data.voiceMode = ClampEnum(data.voiceMode, VoiceModeOption.AlwaysOn, VoiceModeOption.PushToTalk, VoiceModeOption.AlwaysOn);

        // JSON에 null이 들어 있으면 글자 비교에서 오류가 나므로 빈 글자로 바꾼다.
        data.microphoneDevice ??= "";   // ??= : 왼쪽이 null일 때만 오른쪽 값을 넣는다
        data.outputDevice ??= "";
        data.keyBindingOverrides ??= "";

        data.mouseSensitivity = ClampFinite(data.mouseSensitivity, MinMouseSensitivity, MaxMouseSensitivity, 1f);

        if (data.language < AutoLanguage || data.language >= LanguageCount)
        {
            data.language = AutoLanguage;
        }
    }

    /// <summary>허용된 프레임 제한 중 가장 가까운 값. (예: 75 → 60, 150 → 144)</summary>
    public static int NearestFrameRateCap(int value)
    {
        int best = FrameRateCaps[0];
        int bestGap = int.MaxValue;
        for (int i = 0; i < FrameRateCaps.Length; i++)
        {
            int gap = Math.Abs(FrameRateCaps[i] - value);
            if (gap < bestGap)
            {
                best = FrameRateCaps[i];
                bestGap = gap;
            }
        }
        return best;
    }

    // 숫자가 NaN(숫자가 아님)이나 무한대면 기본값, 아니면 범위 안으로 자른다.
    private static float ClampFinite(float value, float min, float max, float fallback)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            return fallback;
        }
        return Mathf.Clamp(value, min, max);
    }

    // 파일에 없는 번호(예: 창 모드 7)가 들어오면 기본값으로 바꾼다.
    // <T> 문법: 여러 enum 종류에 같은 함수를 쓰기 위한 것. "T는 어떤 enum이든 된다"는 뜻.
    private static T ClampEnum<T>(T value, T min, T max, T fallback) where T : Enum
    {
        int number = Convert.ToInt32(value);
        if (number < Convert.ToInt32(min) || number > Convert.ToInt32(max))
        {
            return fallback;
        }
        return value;
    }

    // 버전 칸만 읽기 위한 작은 상자. (FromJson 설명 참고)
    [Serializable]
    private class VersionOnly
    {
        public int version;
    }
}
