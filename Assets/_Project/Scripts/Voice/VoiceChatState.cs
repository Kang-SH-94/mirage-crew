// =============================================================================
// VoiceChatState.cs
// 역할: 음성 채팅이 "지금 내 목소리를 보내야 하는지", 어떤 마이크·스피커를 쓰는지 한곳에서 알려 주는 창구.
// 붙이는 곳: 어디에도 붙이지 않는다. static 클래스.
//
// 음성 채팅 자체(목소리를 다른 사람에게 보내는 부분)는 아직 없다. 나중에 음성 도구(Vivox, Steam 음성 등)를
// 붙일 때 그 코드가 여기 값만 읽으면 되도록 미리 연결 고리를 만들어 둔 것이다.
//   - ShouldTransmit: true일 때만 마이크 소리를 보낸다.
//   - MicrophoneVolume: 보내기 전에 곱할 크기 (0 ~ 2, 1 = 그대로)
//   - MicrophoneDevice / OutputDevice: 빈 글자("")면 시스템 기본 장치
// =============================================================================
using System;
using Unity.Scripting.LifecycleManagement;

// [AutoStaticsCleanup] + partial: Play를 누를 때마다 static 값을 처음 상태로 되돌린다. (Localization.cs 설명 참고)
[AutoStaticsCleanup]
public static partial class VoiceChatState
{
    /// <summary>
    /// 누르고 말하기 키를 지금 누르고 있는지. VoiceInputController가 매 프레임 적는다.
    /// internal set: 같은 게임 코드 안에서만 바꿀 수 있다는 뜻 (음성 도구 같은 바깥 코드는 읽기만).
    /// </summary>
    public static bool IsTalkKeyHeld { get; internal set; }

    /// <summary>플레이 중 키로 마이크 볼륨을 바꿨을 때 알려 준다 (새 볼륨 0 ~ 2). 화면 구석 표시가 듣는다.</summary>
    public static event Action<float> MicrophoneVolumeNudged;

    internal static void NotifyMicrophoneVolumeNudged(float newVolume)
    {
        MicrophoneVolumeNudged?.Invoke(newVolume);
    }

    private static GameSettingsData Settings => GameSettingsStore.Current;

    public static bool VoiceChatEnabled => Settings.voiceChatEnabled;
    public static VoiceModeOption Mode => Settings.voiceMode;
    public static string MicrophoneDevice => Settings.microphoneDevice;
    public static string OutputDevice => Settings.outputDevice;
    public static float MicrophoneVolume => Settings.microphoneVolume;

    /// <summary>
    /// 지금 내 목소리를 보내야 하는가.
    /// 음성 채팅이 켜져 있고, "항상 켜기"이거나 "누르고 말하기" 키를 누르고 있을 때.
    /// </summary>
    public static bool ShouldTransmit =>
        Settings.voiceChatEnabled
        && (Settings.voiceMode == VoiceModeOption.AlwaysOn || IsTalkKeyHeld);
}
