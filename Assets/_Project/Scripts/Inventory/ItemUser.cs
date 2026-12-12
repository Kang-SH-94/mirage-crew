// =============================================================================
// ItemUser.cs
// 역할: 아이템을 "쓰는" 일을 한곳에서 맡는다. 가방 창의 [사용] 버튼과 단축키 F(랜턴 기름 넣기)가 여기로 온다.
// 붙이는 곳: 플레이어 오브젝트 (PlayerInventory, LanternFuel과 같이).
//
// 종류별로 하는 일:
//   랜턴 기름: 가방에서 하나 빼서 랜턴 연료를 채운다. 연료가 이미 가득이면 아끼도록 쓰지 않는다.
//   돌: 던지는 도구다. 던지기는 몬스터 기능(StoneThrower)이 맡아서, 여기서는 안내만 한다.
//   나무 조각: 모닥불에서 쉴 때 자동으로 불에 들어간다 (CampfireRest). 여기서는 안내만 한다.
//
// 단축키 F는 입력 설정 파일이 아니라 코드에 적었다 (옵션의 키 바꾸기에는 아직 없음: LATER.md에 적어 둠).
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

public class ItemUser : MonoBehaviour
{
    [Header("연결 (야영지 활동 만들기 도구가 채움)")]
    [SerializeField, Tooltip("내 가방")]
    private PlayerInventory inventory;

    [SerializeField, Tooltip("랜턴 연료")]
    private LanternFuel lanternFuel;

    [SerializeField, Tooltip("쓰러졌는지 보려고 읽는 체력")]
    private PlayerHealth health;

    private void Update()
    {
        // 메뉴가 열려 있으면 플레이어 입력은 꺼져 있지만, 키보드는 직접 읽으므로 여기서도 막는다.
        if (GameplayInputGate.IsMenuOpen)
        {
            return;
        }
        Keyboard keyboard = Keyboard.current; // 이미 만들어진 장치를 돌려줄 뿐이라 매 프레임 불러도 가볍다
        if (keyboard != null && keyboard.fKey.wasPressedThisFrame)
        {
            TryUse(ItemKind.LanternOil);
        }
    }

    /// <summary>아이템을 쓴다. 쓴 일이 있으면 true.</summary>
    public bool TryUse(ItemKind kind)
    {
        if (health != null && health.IsDead)
        {
            return false;
        }

        switch (kind)
        {
            case ItemKind.LanternOil:
                return UseLanternOil();
            case ItemKind.Stone:
                inventory.ShowNotice("item.stoneHint");
                return false;
            case ItemKind.WoodPiece:
                inventory.ShowNotice("item.woodHint");
                return false;
            default:
                return false;
        }
    }

    private bool UseLanternOil()
    {
        if (inventory.Data.GetCount(ItemKind.LanternOil) <= 0)
        {
            inventory.ShowNotice("item.noOil");
            return false;
        }
        if (lanternFuel == null || lanternFuel.IsFull)
        {
            inventory.ShowNotice("item.fuelFull"); // 가득인데 기름을 쓰면 낭비라서 막는다
            return false;
        }
        // 빼기와 채우기가 같이 일어나게 순서를 맞춘다: 채울 수 있다고 확인했으니 먼저 빼도 된다
        if (!inventory.Data.TryRemove(ItemKind.LanternOil, 1))
        {
            return false;
        }
        lanternFuel.TryRefill();
        inventory.ShowNotice("item.oilUsed", lanternFuel.FuelPercent);
        return true;
    }
}
