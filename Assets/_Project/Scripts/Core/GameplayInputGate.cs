// =============================================================================
// GameplayInputGate.cs
// 역할: 메뉴가 열려 있는지 기억하고, 열려 있는 동안 캐릭터 조작(이동, 점프, 시점, 상호작용)을 막는다.
// 붙이는 곳: 어디에도 붙이지 않는다. static 클래스라서 GameplayInputGate.IsMenuOpen 으로 읽는다.
//
// 왜 입력 묶음(Action Map)을 통째로 끄나:
//   이동·점프·시점 스크립트마다 "메뉴 열렸으면 무시" 코드를 넣으면 빠뜨리기 쉽다.
//   "Player" 묶음을 끄면 그 안의 모든 입력이 0(안 누름)으로 읽혀서 한 곳에서 해결된다.
//   키 바꾸기(리바인딩)도 입력이 꺼져 있어야 할 수 있어서 같이 맞아떨어진다.
//
// 메뉴가 열려도 게임 시간은 멈추지 않는다 (여럿이 할 때와 같게 하기로 정함).
// =============================================================================
using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;

// [AutoStaticsCleanup] + partial: Play를 누를 때마다 static 값을 처음 상태로 되돌린다. (Localization.cs 설명 참고)
[AutoStaticsCleanup]
public static partial class GameplayInputGate
{
    private const string PlayerActionMapName = "Player";

    /// <summary>메뉴가 열리거나 닫힐 때 알려 준다. (true = 열림)</summary>
    public static event Action<bool> MenuOpenChanged;

    public static bool IsMenuOpen { get; private set; }

    /// <summary>
    /// 다른 스크립트가 Esc 키를 잠시 가져가야 할 때 true로 둔다. true인 동안 Esc로 메뉴가 열리거나 닫히지 않는다.
    /// (예: 키 바꾸기에서 Esc = "취소"이므로 그동안 메뉴가 닫히면 안 된다)
    /// </summary>
    public static bool EscapeKeyBlocked { get; set; }

    // Esc로 다른 창(가방·보급 상자·지도)을 닫은 프레임 번호. 같은 프레임에 옵션 메뉴가 열리지 않게 한다 (-1 = 없음).
    private static int escapeUsedFrame = -1;

    /// <summary>이번 프레임의 Esc를 창 닫기에 썼다고 남긴다 (GameplayPanel이 부른다).</summary>
    public static void MarkEscapeUsedThisFrame()
    {
        escapeUsedFrame = Time.frameCount;
    }

    /// <summary>이번 프레임의 Esc를 다른 창이 이미 썼나.</summary>
    public static bool WasEscapeUsedThisFrame => escapeUsedFrame == Time.frameCount;

    public static void SetMenuOpen(bool isOpen)
    {
        if (IsMenuOpen == isOpen)
        {
            return;
        }
        IsMenuOpen = isOpen;

        InputActionMap playerMap = InputSystem.actions != null ? InputSystem.actions.FindActionMap(PlayerActionMapName) : null;
        if (playerMap != null)
        {
            if (isOpen)
            {
                playerMap.Disable();
            }
            else
            {
                playerMap.Enable();
            }
        }

        MenuOpenChanged?.Invoke(isOpen);
    }
}
