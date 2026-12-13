// =============================================================================
// GameplayPanel.cs
// 역할: 게임 중에 열고 닫는 창(가방 창, 보급 상자 창)의 공통 틀. 열면 캐릭터 조작을 막고 마우스를 풀어 주고,
//       닫으면 원래대로 돌린다 (GameplayInputGate: 옵션 메뉴와 같은 방식).
// 붙이는 곳: 직접 붙이지 않는다. InventoryWindow, SupplyBoxMenu, TraderSellMenu 등 창들이 물려받는다.
//
// Esc를 누르면 이 창이 먼저 닫히고 옵션 메뉴(OptionsMenu)는 열리지 않는다 (사용자 요청: 가방 닫기 우선).
// 닫으면서 "이번 프레임 Esc는 썼다"고 남기고(GameplayInputGate.MarkEscapeUsedThisFrame), 옵션 메뉴는
// EscapeKeyRouting 규칙으로 이를 보고 열지 않는다. 옵션 메뉴를 열려면 Esc를 한 번 더 누른다.
// =============================================================================
using System;
using UnityEngine;
using UnityEngine.InputSystem;

public abstract class GameplayPanel : MonoBehaviour
{
    [SerializeField, Tooltip("열고 닫을 창 오브젝트 (이 스크립트가 붙은 오브젝트와 달라야 한다. 꺼 두면 Update가 안 돌기 때문)")]
    private GameObject panelRoot;

    public bool IsOpen { get; private set; }

    /// <summary>창이 닫혔을 때 (Esc, 닫기 버튼, 밖에서 잠금이 풀림 모두). 보급 상자 뚜껑이 닫히는 연출 등에 쓴다.</summary>
    public event Action Closed;

    protected virtual void Awake()
    {
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    protected virtual void OnEnable()
    {
        GameplayInputGate.MenuOpenChanged += OnMenuOpenChanged;
    }

    protected virtual void OnDisable()
    {
        GameplayInputGate.MenuOpenChanged -= OnMenuOpenChanged;
    }

    protected virtual void OnDestroy()
    {
        if (IsOpen)
        {
            GameplayInputGate.SetMenuOpen(false);
        }
    }

    protected virtual void Update()
    {
        if (!IsOpen)
        {
            return;
        }
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            // 이 창만 닫는다. 같은 Esc로 옵션 메뉴가 열리지 않게 표시를 남긴다.
            GameplayInputGate.MarkEscapeUsedThisFrame();
            Close();
        }
    }

    /// <summary>창을 연다. 다른 메뉴가 이미 열려 있으면 열지 않는다.</summary>
    public bool Open()
    {
        if (IsOpen || GameplayInputGate.IsMenuOpen)
        {
            return false;
        }
        IsOpen = true;
        GameplayInputGate.SetMenuOpen(true);
        panelRoot.SetActive(true);
        OnOpened();
        return true;
    }

    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }
        HideOnly();
        GameplayInputGate.SetMenuOpen(false);
    }

    private void HideOnly()
    {
        IsOpen = false;
        panelRoot.SetActive(false);
        OnClosed();
        Closed?.Invoke();
    }

    // 잠금이 밖에서 풀렸다 (옵션 메뉴가 닫혔다): 이 창이 아직 열려 있다고 믿고 있으면 정리한다.
    private void OnMenuOpenChanged(bool isOpen)
    {
        if (!isOpen && IsOpen)
        {
            HideOnly();
        }
    }

    protected virtual void OnOpened()
    {
    }

    protected virtual void OnClosed()
    {
    }
}
