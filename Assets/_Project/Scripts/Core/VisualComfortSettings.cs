// =============================================================================
// VisualComfortSettings.cs
// 역할: 눈 편안함과 관련된 설정값 모음. "환각 흔들림 힌트", "함정 화면 흔들림".
// 붙이는 곳: 어디에도 붙이지 않는다. static 클래스라서 VisualComfortSettings.HallucinationWobbleEnabled 로 읽고 쓴다.
//
// 실제 값은 설정 파일(GameSettingsStore)에 들어 있다. 이 클래스는 효과 스크립트들이 쓰기 편하게 이름만 붙여 준 창구다.
// 옵션 메뉴의 "화면 흔들림", "환각 흔들림" 항목과 디버그 키(F7)가 같은 값을 바꾼다.
// (CLAUDE.md 11번: 아지랑이·흔들림 같은 효과는 설정에서 끌 수 있게)
// =============================================================================

public static class VisualComfortSettings
{
    /// <summary>
    /// 환각으로 보이는 가짜 물체가 아지랑이처럼 아주 살짝 흔들리는 힌트. 기본값은 켬.
    /// </summary>
    public static bool HallucinationWobbleEnabled
    {
        // 매 프레임 읽어도 이미 불러온 상자의 bool 하나를 보는 것이라 가볍다.
        get => GameSettingsStore.Current.hallucinationWobble;
        set
        {
            GameSettingsData changed = GameSettingsStore.Current.Clone();
            changed.hallucinationWobble = value;
            GameSettingsStore.Apply(changed);
        }
    }

    /// <summary>
    /// 함정이 가까이서 터질 때 화면이 살짝 흔들리는 효과. 기본값은 켬. 멀미나 눈 피로가 있으면 끈다.
    /// (CameraShake, CameraHitKick, DamageVignette가 이 값을 본다)
    /// </summary>
    public static bool CameraShakeEnabled
    {
        get => GameSettingsStore.Current.cameraShake;
        set
        {
            GameSettingsData changed = GameSettingsStore.Current.Clone();
            changed.cameraShake = value;
            GameSettingsStore.Apply(changed);
        }
    }
}
