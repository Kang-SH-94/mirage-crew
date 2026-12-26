// =============================================================================
// InventoryDebugTools.cs
// 역할: 개발용 키. F12를 누르면 가방을 모든 아이템 최대치로 채운다 (나무 조각, 기름, 돌을 바로 써 보려고).
// 붙이는 곳: 플레이어 오브젝트 (야영지 활동 만들기 도구가 붙인다). 정식 빌드에서는 DevTools.Enabled가 막는다.
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

public class InventoryDebugTools : MonoBehaviour
{
    [SerializeField, Tooltip("가득 채울 내 가방")]
    private PlayerInventory inventory;

    private void Update()
    {
        if (!DevTools.Enabled)
        {
            return;
        }
        Keyboard keyboard = Keyboard.current; // 이미 만들어진 장치를 돌려줄 뿐이라 매 프레임 불러도 가볍다
        if (keyboard == null || !keyboard.f12Key.wasPressedThisFrame || inventory == null)
        {
            return;
        }
        inventory.TryAdd(ItemKind.LanternOil, inventory.Data.GetFreeSpace(ItemKind.LanternOil), out _);
        inventory.TryAdd(ItemKind.Stone, inventory.Data.GetFreeSpace(ItemKind.Stone), out _);
        inventory.TryAdd(ItemKind.WoodPiece, inventory.Data.GetFreeSpace(ItemKind.WoodPiece), out _);
        inventory.TryAdd(ItemKind.Bandage, inventory.Data.GetFreeSpace(ItemKind.Bandage), out _);
        inventory.TryAdd(ItemKind.OilCan, inventory.Data.GetFreeSpace(ItemKind.OilCan), out _);
        Debug.Log("[InventoryDebugTools] F12: 가방을 가득 채웠습니다 (개발용).");
    }
}
