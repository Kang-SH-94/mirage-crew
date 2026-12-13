// =============================================================================
// InventoryStripView.cs
// 역할: 화면 왼쪽 아래 "가방 카드"의 글자와 연료 막대를 채운다.
//       줄마다 그림(기름, 돌, 나무, 보물)이 붙어 있고, 글자는 "랜턴 기름  1/2" 같은 모양이다.
//       그 아래에 랜턴 연료 막대(불꽃 그림 + 길이 + 퍼센트)와 Tab 키 안내 한 줄이 있다.
// 붙이는 곳: HUD 캔버스 오브젝트. 가방, 랜턴 연료, 줄 글자들, 연료 막대를 연결한다 (InventoryUiBuilder가 만든다).
//
// 성능: 가방 개수나 연료 퍼센트나 언어가 바뀔 때만 글자를 새로 만든다 (이벤트). 매 프레임 일은 없다.
// 연료 막대 길이는 Image의 Filled 대신 RectTransform의 오른쪽 끝(anchorMax.x)을 바꾼다 (체력 막대와 같은 방식, 그림 없이도 동작).
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class InventoryStripView : MonoBehaviour
{
    [SerializeField, Tooltip("내 가방")]
    private PlayerInventory inventory;

    [SerializeField, Tooltip("랜턴 연료 (없으면 연료 막대는 비어 보인다)")]
    private LanternFuel lanternFuel;

    [Header("줄 글자 (위에서부터: 랜턴 기름, 돌, 나무 조각, 보물)")]
    [SerializeField] private Text oilText;
    [SerializeField] private Text stoneText;
    [SerializeField] private Text woodText;
    [SerializeField] private Text lootText;

    [Header("연료 막대")]
    [SerializeField, Tooltip("연료만큼 길어지는 막대 (오른쪽 끝을 움직인다)")]
    private Image fuelFill;

    [SerializeField, Tooltip("막대 위 퍼센트 글자 (예: 랜턴 연료 80%)")]
    private Text fuelText;

    [SerializeField, Tooltip("맨 아래 키 안내 글자")]
    private Text hintText;

    [Header("연료 색 (채도 낮게)")]
    [SerializeField, Tooltip("연료가 넉넉할 때 막대 색")]
    private Color fuelColor = new Color(0.92f, 0.72f, 0.42f);

    [SerializeField, Tooltip("연료가 적을 때 막대 색")]
    private Color fuelLowColor = new Color(0.80f, 0.46f, 0.34f);

    [SerializeField, Tooltip("이 퍼센트 이하이면 '적음' 색 (0~100)")]
    private int fuelLowPercent = 25;

    private RectTransform fuelFillRect;

    private void Awake()
    {
        if (fuelFill != null)
        {
            fuelFillRect = fuelFill.rectTransform;
        }
    }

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
        if (inventory == null || inventory.Data == null)
        {
            return;
        }
        ShowItem(oilText, ItemKind.LanternOil);
        ShowItem(stoneText, ItemKind.Stone);
        ShowItem(woodText, ItemKind.WoodPiece);
        // 보물은 종류와 상관없이 합쳐서 센다 (자세한 목록은 가방 창)
        if (lootText != null)
        {
            lootText.text = string.Format(Localization.Get("hud.lootLine"), inventory.Data.GetSackTotal(), inventory.Data.LootCapacity);
        }
        ShowFuel();
        if (hintText != null)
        {
            hintText.text = string.Format(Localization.Get("hud.bagHint"), LanternKey.DisplayName()); // 바뀌었을 때만 불린다
        }
    }

    private void ShowItem(Text label, ItemKind kind)
    {
        if (label == null)
        {
            return;
        }
        InventoryData data = inventory.Data;
        label.text = string.Format(Localization.Get("hud.itemLine"), PlayerInventory.GetItemName(kind), data.GetCount(kind), data.GetMax(kind));
    }

    private void ShowFuel()
    {
        if (lanternFuel == null)
        {
            return;
        }
        int percent = Mathf.Clamp(lanternFuel.FuelPercent, 0, 100);
        if (fuelFillRect != null)
        {
            Vector2 anchorMax = fuelFillRect.anchorMax;
            anchorMax.x = percent / 100f;
            fuelFillRect.anchorMax = anchorMax;
            fuelFill.color = percent <= fuelLowPercent ? fuelLowColor : fuelColor;
        }
        if (fuelText != null)
        {
            fuelText.text = string.Format(Localization.Get("hud.fuel"), percent);
        }
    }
}
