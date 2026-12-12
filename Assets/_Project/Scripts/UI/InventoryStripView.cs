// =============================================================================
// InventoryStripView.cs
// 역할: 화면 왼쪽 아래에 가방 요약을 한 줄씩 보여 준다: "랜턴 기름 1/2", "돌 3/3", "나무 조각 0/4", "랜턴 연료 80%".
//       Tab 키로 가방 창이 열린다는 힌트도 맨 아래에 작게 있다.
// 붙이는 곳: HUD 캔버스 오브젝트. 가방, 랜턴 연료, 글자 하나를 연결한다 (야영지 활동 만들기 도구가 만든다).
//
// 성능: 가방 개수나 연료 퍼센트나 언어가 바뀔 때만 글자를 새로 만든다 (이벤트). 매 프레임 일은 없다.
// 글자 하나에 줄바꿈으로 묶어서 글자 오브젝트 수를 줄였다 (UI 다시 그리기 비용).
// =============================================================================
using System.Text;
using UnityEngine;
using UnityEngine.UI;

public class InventoryStripView : MonoBehaviour
{
    [SerializeField, Tooltip("내 가방")]
    private PlayerInventory inventory;

    [SerializeField, Tooltip("랜턴 연료 (없으면 연료 줄은 안 보인다)")]
    private LanternFuel lanternFuel;

    [SerializeField, Tooltip("요약을 보여 줄 글자 (여러 줄)")]
    private Text stripText;

    // 글자를 만들 때마다 새 문자열 조각을 만들지 않게 재사용한다. 바뀔 때만 쓰므로 부담은 작다.
    private readonly StringBuilder builder = new StringBuilder(128);

    private void OnEnable()
    {
        Localization.LanguageChanged += Refresh;
        if (inventory != null && inventory.Data != null)
        {
            inventory.Data.Changed += Refresh;
        }
        if (lanternFuel != null)
        {
            lanternFuel.FuelPercentChanged += OnFuelChanged;
        }
        Refresh();
    }

    // 가방 데이터는 플레이어의 Awake에서 만들어진다. OnEnable이 먼저 불렸다면 데이터가 아직 없어서 여기서 다시 잇는다.
    private void Start()
    {
        if (inventory != null && inventory.Data != null)
        {
            inventory.Data.Changed -= Refresh; // 중복 구독 방지 (없던 구독을 빼도 문제없다)
            inventory.Data.Changed += Refresh;
        }
        Refresh();
    }

    private void OnDisable()
    {
        Localization.LanguageChanged -= Refresh;
        if (inventory != null && inventory.Data != null)
        {
            inventory.Data.Changed -= Refresh;
        }
        if (lanternFuel != null)
        {
            lanternFuel.FuelPercentChanged -= OnFuelChanged;
        }
    }

    private void OnFuelChanged(int percent)
    {
        Refresh();
    }

    private void Refresh()
    {
        if (stripText == null || inventory == null || inventory.Data == null)
        {
            return;
        }
        builder.Length = 0;
        AppendItemLine(ItemKind.LanternOil);
        AppendItemLine(ItemKind.Stone);
        AppendItemLine(ItemKind.WoodPiece);
        // 보물은 종류와 상관없이 합쳐서 센다 (자세한 목록은 가방 창)
        builder.Append(string.Format(Localization.Get("hud.lootLine"), inventory.Data.GetLootTotal(), inventory.Data.LootCapacity)).Append('\n');
        if (lanternFuel != null)
        {
            builder.Append(string.Format(Localization.Get("hud.fuel"), lanternFuel.FuelPercent)).Append('\n');
        }
        builder.Append(Localization.Get("hud.bagHint"));
        stripText.text = builder.ToString();
    }

    private void AppendItemLine(ItemKind kind)
    {
        InventoryData data = inventory.Data;
        builder.Append(string.Format(Localization.Get("hud.itemLine"), PlayerInventory.GetItemName(kind), data.GetCount(kind), data.GetMax(kind)))
            .Append('\n');
    }
}
