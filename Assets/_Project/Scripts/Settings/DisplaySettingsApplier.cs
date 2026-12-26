// =============================================================================
// DisplaySettingsApplier.cs
// 역할: 화면 설정(창 모드, 해상도, 프레임 제한, 수직동기화)을 실제 게임 창에 반영한다.
// 붙이는 곳: 어디에도 붙이지 않는다. GameSettingsApplier가 설정이 바뀔 때마다 Apply를 부른다.
//
// 에디터의 Game 창에서는 창 모드와 해상도가 바뀌지 않는다 (유니티가 무시함). 빌드한 게임에서 확인한다.
// 프레임 제한과 수직동기화는 에디터에서도 바로 확인할 수 있다 (Game 창 → Stats).
// =============================================================================
using UnityEngine;

public static class DisplaySettingsApplier
{
    public static void Apply(GameSettingsData settings)
    {
        ApplyFrameRate(settings);
        ApplyWindow(settings);
    }

    private static void ApplyFrameRate(GameSettingsData settings)
    {
        if (settings.vSync)
        {
            // 수직동기화: 모니터가 한 번 새로 그릴 때 한 장씩 그린다. 이때 targetFrameRate는 무시되므로 -1(제한 없음)로 둔다.
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = -1;
        }
        else
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = settings.frameRateCap;
        }
    }

    private static void ApplyWindow(GameSettingsData settings)
    {
        FullScreenMode mode = ToFullScreenMode(settings.windowMode);

        int width = settings.resolutionWidth;
        int height = settings.resolutionHeight;
        if (width <= 0 || height <= 0)
        {
            // 0 = 모니터 기본 해상도
            width = Display.main.systemWidth;
            height = Display.main.systemHeight;
        }

        // 이미 같은 상태면 다시 바꾸지 않는다. 같은 값이라도 SetResolution을 부르면 화면이 한 번 깜빡일 수 있어서.
        if (Screen.fullScreenMode == mode && Screen.width == width && Screen.height == height)
        {
            return;
        }
        Screen.SetResolution(width, height, mode);
    }

    private static FullScreenMode ToFullScreenMode(WindowModeOption option)
    {
        switch (option)
        {
            case WindowModeOption.FullScreen: return FullScreenMode.ExclusiveFullScreen; // Mac에서는 유니티가 알아서 비슷한 모드로 바꾼다
            case WindowModeOption.Windowed: return FullScreenMode.Windowed;
            default: return FullScreenMode.FullScreenWindow; // 테두리 없는 창
        }
    }
}
