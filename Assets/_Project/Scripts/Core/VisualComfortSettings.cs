// =============================================================================
// VisualComfortSettings.cs
// 역할: 눈 편안함과 관련된 설정값 모음. 지금은 "환각 흔들림 힌트" 하나.
// 붙이는 곳: 어디에도 붙이지 않는다. static 클래스라서 VisualComfortSettings.HallucinationWobbleEnabled 로 읽고 쓴다.
//
// 값은 PlayerPrefs(컴퓨터에 남는 작은 설정 저장소)에 저장해서 게임을 껐다 켜도 유지된다.
// 옵션 메뉴를 만들면 그 메뉴가 이 값을 바꾼다. 그전까지는 디버그 키(F7)로 바꿔 볼 수 있다.
// (CLAUDE.md 11번: 아지랑이·흔들림 같은 효과는 설정에서 끌 수 있게)
// =============================================================================
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

// [AutoStaticsCleanup] + partial: Play를 누를 때마다 static 값을 처음 상태로 되돌린다. (Localization.cs 설명 참고)
[AutoStaticsCleanup]
public static partial class VisualComfortSettings
{
    private const string WobbleKey = "settings.hallucinationWobble";

    private static bool wobbleLoaded;
    private static bool wobbleEnabled;

    /// <summary>
    /// 환각으로 보이는 가짜 물체가 아지랑이처럼 아주 살짝 흔들리는 힌트. 기본값은 켬.
    /// </summary>
    public static bool HallucinationWobbleEnabled
    {
        get
        {
            // 처음 읽을 때 한 번만 저장소에서 불러온다. 매 프레임 읽어도 bool 하나 확인이라 가볍다.
            if (!wobbleLoaded)
            {
                wobbleEnabled = PlayerPrefs.GetInt(WobbleKey, 1) == 1;
                wobbleLoaded = true;
            }
            return wobbleEnabled;
        }
        set
        {
            wobbleEnabled = value;
            wobbleLoaded = true;
            PlayerPrefs.SetInt(WobbleKey, value ? 1 : 0);
        }
    }
}
