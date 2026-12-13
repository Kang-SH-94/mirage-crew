// =============================================================================
// InventoryWindow.cs
// 역할: 가방 창(아이템 창). Tab 키로 열고 닫는다. 아이템마다 이름, 개수(들고 있는 수 / 최대), 설명, [사용] 버튼이 한 줄씩 있다.
// 붙이는 곳: 가방 창 캔버스 오브젝트 (야영지 활동 만들기 도구가 만든다). 칸 연결은 도구가 채운다.
//
// 열려 있는 동안은 캐릭터가 움직이지 않고 마우스 커서가 풀린다 (옵션 메뉴와 같은 방식, 게임 시간은 멈추지 않는다).
// [사용]은 랜턴 기름·큰 기름통·붕대·심리전 도구(신호탄·위조 표식·진실의 가루)에 있다. 돌은 던지는 도구, 나무 조각은 모닥불에서 쓰는 것이라 줄에 설명만 있다.
// 줄마다 코드로 그린 아이템 그림이 왼쪽에 있고, 아래쪽에 랜턴 켜기·끄기 버튼이 있다 (랜턴 키, 기본 R).
//
// 성능: 가방 개수나 언어가 바뀔 때, 또 창을 열 때만 글자를 고친다.
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class InventoryWindow : GameplayPanel
{
    // 한 줄의 화면 칸 묶음. [System.Serializable]이 있어야 Inspector에 보이고 씬에 저장된다.
    [System.Serializable]
    public class ItemRow
    {
        [Tooltip("이 줄이 보여 줄 아이템 종류")]
        public ItemKind kind;
        [Tooltip("아이템 그림 (ItemIconLibrary가 코드로 그린 그림이 들어간다)")]
        public Image iconImage;
        [Tooltip("아이템 이름 글자")]
        public Text nameText;
        [Tooltip("개수 글자 (예: 1 / 2)")]
        public Text countText;
        [Tooltip("설명 글자")]
        public Text descriptionText;
        [Tooltip("사용 버튼. 쓸 수 없는 종류는 비워 둔다")]
        public Button useButton;
    }

    [Header("연결 (야영지 활동 만들기 도구가 채움)")]
    [SerializeField, Tooltip("내 가방")]
    private PlayerInventory inventory;

    [SerializeField, Tooltip("아이템을 쓰는 스크립트")]
    private ItemUser itemUser;

    [SerializeField, Tooltip("랜턴 연료 (연료 글자와 사용 가능 여부에 쓴다)")]
    private LanternFuel lanternFuel;

    [SerializeField, Tooltip("붕대를 쓸 수 있는지(체력이 가득이 아닌지) 보려고 읽는 체력")]
    private PlayerHealth health;

    [SerializeField, Tooltip("랜턴 켜기·끄기 버튼 (랜턴 키와 같다)")]
    private Button lanternToggleButton;

    [SerializeField, Tooltip("랜턴 켜기·끄기 버튼 글자")]
    private Text lanternToggleText;

    [SerializeField, Tooltip("아이템 한 줄씩")]
    private ItemRow[] rows;

    [SerializeField, Tooltip("주운 보물 줄 글자 (예: 보물 3/6: 옛 동전 x2, 원석 x1 - 야영지 상자에서 팔 수 있어요)")]
    private Text lootText;

    [SerializeField, Tooltip("랜턴 연료 퍼센트 글자")]
    private Text fuelText;

    [SerializeField, Tooltip("닫기 버튼")]
    private Button closeButton;

    protected override void Awake()
    {
        base.Awake();
        for (int i = 0; i < rows.Length; i++)
        {
            ItemRow row = rows[i];
            if (row.useButton != null)
            {
                ItemKind kind = row.kind; // 버튼마다 자기 종류를 기억 (반복문 변수를 그대로 쓰지 않는 C# 함정 피하기)
                row.useButton.onClick.AddListener(() => OnUseClicked(kind));
            }
        }
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(Close);
        }
        if (lanternToggleButton != null)
        {
            lanternToggleButton.onClick.AddListener(OnLanternToggleClicked);
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        Localization.LanguageChanged += Refresh;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        Localization.LanguageChanged -= Refresh;
    }

    private void Start()
    {
        if (inventory != null && inventory.Data != null)
        {
            inventory.Data.Changed += Refresh;
        }
        if (lanternFuel != null)
        {
            lanternFuel.FuelPercentChanged += OnFuelChanged;
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (inventory != null && inventory.Data != null)
        {
            inventory.Data.Changed -= Refresh;
        }
        if (lanternFuel != null)
        {
            lanternFuel.FuelPercentChanged -= OnFuelChanged;
        }
    }

    protected override void Update()
    {
        base.Update();
        Keyboard keyboard = Keyboard.current; // 이미 만들어진 장치를 돌려줄 뿐이라 매 프레임 불러도 가볍다
        if (keyboard == null || !keyboard.tabKey.wasPressedThisFrame)
        {
            return;
        }
        if (IsOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    protected override void OnOpened()
    {
        Refresh();
    }

    private void OnFuelChanged(int percent)
    {
        if (IsOpen)
        {
            Refresh();
        }
    }

    private void OnLanternToggleClicked()
    {
        if (itemUser != null)
        {
            itemUser.ToggleLantern();
            Refresh();
        }
    }

    private void OnUseClicked(ItemKind kind)
    {
        if (itemUser != null)
        {
            itemUser.TryUse(kind); // 개수가 바뀌면 Data.Changed가 화면을 다시 그린다
        }
    }

    // 보물은 종류가 많고 평소엔 비어 있어서, 줄마다 칸을 두지 않고 한 줄 글자로 요약한다.
    private void RefreshLoot(InventoryData data)
    {
        string list = string.Empty;
        for (int i = ItemKindInfo.FirstLoot; i <= ItemKindInfo.LastLoot; i++)
        {
            ItemKind kind = (ItemKind)i;
            int count = data.GetCount(kind);
            if (count > 0)
            {
                list += (list.Length > 0 ? ", " : string.Empty) + PlayerInventory.GetItemName(kind) + " x" + count;
            }
        }
        // 작은 유물도 보물 칸을 차지하므로 같이 적는다 (이름 옆 개수만. 바치는 법은 아래 유물 줄의 [사용]).
        for (int i = ItemKindInfo.FirstRelic; i <= ItemKindInfo.LastRelic; i++)
        {
            ItemKind kind = (ItemKind)i;
            int count = data.GetCount(kind);
            if (count > 0)
            {
                list += (list.Length > 0 ? ", " : string.Empty) + PlayerInventory.GetItemName(kind) + " x" + count;
            }
        }
        lootText.text = list.Length > 0
            ? string.Format(Localization.Get("loot.bagFormat"), data.GetSackTotal(), data.LootCapacity, list)
            : string.Format(Localization.Get("loot.bagEmpty"), data.LootCapacity);
    }

    private void Refresh()
    {
        if (!IsOpen || inventory == null || inventory.Data == null)
        {
            return;
        }
        InventoryData data = inventory.Data;
        for (int i = 0; i < rows.Length; i++)
        {
            ItemRow row = rows[i];
            int count = data.GetCount(row.kind);
            if (row.iconImage != null)
            {
                row.iconImage.sprite = ItemIconLibrary.Get(row.kind);
                row.iconImage.color = count > 0 ? Color.white : new Color(1f, 1f, 1f, 0.35f); // 없는 물건은 흐리게
            }
            row.nameText.text = PlayerInventory.GetItemName(row.kind);
            row.countText.text = string.Format(Localization.Get("inventory.count"), count, data.GetMax(row.kind));
            row.descriptionText.text = Localization.Get("item." + (int)row.kind + ".desc");
            if (row.useButton != null)
            {
                // 없거나, 쓸 필요가 없으면(연료·체력이 가득) 누를 수 없다 (아끼게)
                bool needed;
                switch (row.kind)
                {
                    case ItemKind.Bandage:
                        needed = health != null && health.CurrentHealth < health.MaxHealth;
                        break;
                    case ItemKind.LanternOil:
                    case ItemKind.OilCan:
                        needed = lanternFuel == null || !lanternFuel.IsFull;
                        break;
                    case ItemKind.RelicMask:
                    case ItemKind.RelicStarDisc:
                        needed = true; // 야영지 밖이면 눌렀을 때 안내가 뜬다 (ItemUser)
                        break;
                    default: // 심리전 도구는 언제든 쓸 수 있다 (쓸지 말지가 판단이다)
                        needed = true;
                        break;
                }
                row.useButton.interactable = count > 0 && needed;
            }
        }
        if (lootText != null)
        {
            RefreshLoot(data);
        }
        if (lanternToggleText != null && itemUser != null)
        {
            lanternToggleText.text = string.Format(Localization.Get(itemUser.IsLanternOn() ? "lantern.toggle.turnOff" : "lantern.toggle.turnOn"), LanternKey.DisplayName());
        }
        if (fuelText != null && lanternFuel != null)
        {
            fuelText.text = string.Format(Localization.Get("inventory.fuel"), lanternFuel.FuelPercent);
        }
    }
}
