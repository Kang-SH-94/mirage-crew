// =============================================================================
// InventoryWindow.cs
// 역할: 가방 창(아이템 창). Tab 키로 열고 닫는다. 배낭을 열어 본 모습으로,
//       왼쪽에 내 대원 모습, 오른쪽 위에 고른 아이템 설명 쪽지, 아래에 도구 주머니 9칸과 보물 자루 칸이 있다.
// 붙이는 곳: 가방 창 캔버스 오브젝트 (가방 창 만들기 도구 BagWindowBuilder가 만든다). 칸 연결은 도구가 채운다.
//
// 도구 칸에는 가진 도구만 정해 둔 순서대로 앞에서부터 들어간다. 없는 도구는 칸에 나오지 않는다 (BagToolSlots).
// 조작: 칸을 한 번 누르면 설명 쪽지에 그 아이템이 나오고, 두 번 누르면 바로 쓴다 (쓸 수 있는 물건만).
//   쪽지의 [사용] 버튼도 같다. [사용]은 랜턴 기름·큰 기름통·붕대·심리전 도구(신호탄·위조 표식·진실의 가루)에만 있다.
//   돌은 던지는 도구, 나무 조각은 모닥불에서, 소매치기 장갑은 동료 등 뒤에서 쓰는 것이라 쪽지에 설명만 나온다.
// 열려 있는 동안은 캐릭터가 움직이지 않고 마우스 커서가 풀린다 (옵션 메뉴와 같은 방식, 게임 시간은 멈추지 않는다).
//
// 성능: 가방 개수·연료·언어가 바뀔 때, 또 창을 열 때만 글자를 고친다. 매 프레임 하는 일은 Tab 키 확인뿐이다.
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class InventoryWindow : GameplayPanel
{
    [Header("연결 (가방 창 만들기 도구가 채움)")]
    [SerializeField, Tooltip("내 가방")]
    private PlayerInventory inventory;

    [SerializeField, Tooltip("아이템을 쓰는 스크립트")]
    private ItemUser itemUser;

    [SerializeField, Tooltip("랜턴 연료 (연료 막대와 사용 가능 여부에 쓴다)")]
    private LanternFuel lanternFuel;

    [SerializeField, Tooltip("붕대를 쓸 수 있는지(체력이 가득이 아닌지) 보려고 읽는 체력")]
    private PlayerHealth health;

    [Header("도구 주머니")]
    [SerializeField, Tooltip("도구 칸들 (칸마다 정해진 아이템이 들어간다)")]
    private BagItemSlot[] toolSlots;

    [SerializeField, Tooltip("도구를 칸에 넣는 순서. 가진 것만 이 순서로 앞 칸부터 채운다")]
    private ItemKind[] toolKinds;

    [SerializeField, Tooltip("단축키가 있는 아이템 (딱지·쪽지에 키를 보여 준다)")]
    private ItemKind[] quickKeyKinds;

    [SerializeField, Tooltip("quickKeyKinds와 같은 순서의 키 이름 (키보드 글자라 언어와 상관없다)")]
    private string[] quickKeyLabels;

    [Header("보물 자루")]
    [SerializeField, Tooltip("보물 칸들 (주운 보물이 한 칸에 하나씩)")]
    private BagItemSlot[] lootSlots;

    [SerializeField, Tooltip("보물 제목 옆 글자 (예: 3 / 6 · 야영지 상자에서 팔 수 있어요)")]
    private Text lootSummaryText;

    [Header("설명 쪽지")]
    [SerializeField] private Image detailIcon;
    [SerializeField] private Text detailName;
    [SerializeField, Tooltip("가진 수 글자")] private Text detailCount;
    [SerializeField, Tooltip("단축키 줄 묶음 (키가 없는 아이템은 끈다)")] private GameObject detailKeyRow;
    [SerializeField, Tooltip("단축키 줄의 키 글자")] private Text detailKeyText;
    [SerializeField] private Text detailDescription;
    [SerializeField, Tooltip("[사용]이 없는 아이템에 나오는 한 줄 (어디서 쓰는지)")] private Text detailNote;
    [SerializeField] private Button detailUseButton;

    [Header("손 / 랜턴")]
    [SerializeField, Tooltip("손 칸의 랜턴 그림 (넣어 두면 흐리게)")]
    private Image handIcon;

    [SerializeField, Tooltip("손 칸 버튼 (누르면 설명 쪽지에 랜턴 정보가 나온다)")]
    private Button handButton;

    [SerializeField, Tooltip("손 칸을 골랐을 때 켜지는 금빛 테두리")]
    private Image handSelectedFrame;

    [SerializeField, Tooltip("손 칸 아래 글자 (손: 랜턴 / 손: 비어 있음)")]
    private Text handLabel;

    [SerializeField, Tooltip("랜턴 들기·넣기 버튼 (랜턴 키와 같다, 기본 R)")]
    private Button lanternToggleButton;

    [SerializeField] private Text lanternToggleText;

    [SerializeField, Tooltip("랜턴 연료 글자 (예: 랜턴 연료 72%)")]
    private Text fuelText;

    [SerializeField, Tooltip("연료 막대 채움 (오른쪽 끝을 연료 비율로 옮긴다)")]
    private RectTransform fuelFill;

    [Header("그 밖")]
    [SerializeField, Tooltip("내 대원 모습")]
    private BagCharacterPreview characterPreview;

    [SerializeField, Tooltip("닫기 버튼")]
    private Button closeButton;

    [Header("모양")]
    [SerializeField, Tooltip("손에 랜턴이 없을 때 손 칸 그림 투명도")]
    [Range(0f, 1f)]
    private float stowedLanternAlpha = 0.35f;

    private ItemKind selectedKind = ItemKind.None;
    // 랜턴은 가방 아이템(ItemKind)이 아니라 늘 가진 장비라, 손 칸을 골랐는지는 따로 기억한다
    private bool lanternSelected;
    private ItemKind[] toolSlotKinds; // 도구 칸마다 지금 든 종류 (BagToolSlots가 채운다). 한 번 만들고 다시 쓴다
    private ItemKind[] lootSlotKinds; // 보물 칸마다 지금 든 종류 (BagLootSlots가 채운다)

    protected override void Awake()
    {
        base.Awake();
        toolSlotKinds = new ItemKind[toolSlots != null ? toolSlots.Length : 0];
        lootSlotKinds = new ItemKind[lootSlots != null ? lootSlots.Length : 0];
        if (toolSlots != null)
        {
            for (int i = 0; i < toolSlots.Length; i++)
            {
                toolSlots[i].Clicked += OnSlotClicked;
                toolSlots[i].DoubleClicked += OnSlotDoubleClicked;
            }
        }
        if (lootSlots != null)
        {
            for (int i = 0; i < lootSlots.Length; i++)
            {
                lootSlots[i].Clicked += OnSlotClicked;
            }
        }
        if (detailUseButton != null)
        {
            detailUseButton.onClick.AddListener(OnUseClicked);
        }
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(Close);
        }
        if (lanternToggleButton != null)
        {
            lanternToggleButton.onClick.AddListener(OnLanternToggleClicked);
        }
        if (handButton != null)
        {
            handButton.onClick.AddListener(OnHandClicked);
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
        if (characterPreview != null)
        {
            characterPreview.SetShown(true);
        }
        Refresh();
    }

    protected override void OnClosed()
    {
        if (characterPreview != null)
        {
            characterPreview.SetShown(false);
        }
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

    private void OnSlotClicked(BagItemSlot slot)
    {
        selectedKind = slot.Kind;
        lanternSelected = false;
        Refresh();
    }

    // 손 칸 = 랜턴 설명 보기
    private void OnHandClicked()
    {
        lanternSelected = true;
        selectedKind = ItemKind.None;
        Refresh();
    }

    // 두 번 누르기 = 바로 쓰기. 쓸 수 없는 물건(돌·나무·장갑·보물)은 설명만 보여 준 채 아무 일도 하지 않는다.
    private void OnSlotDoubleClicked(BagItemSlot slot)
    {
        if (CanUse(slot.Kind))
        {
            itemUser.TryUse(slot.Kind); // 개수가 바뀌면 Data.Changed가 화면을 다시 그린다
        }
    }

    private void OnUseClicked()
    {
        if (CanUse(selectedKind))
        {
            itemUser.TryUse(selectedKind);
        }
    }

    // 가방 창에서 [사용]으로 바로 쓰는 물건인지 (예전 줄 목록에서 [사용] 버튼이 있던 종류와 같다)
    private static bool IsUsableFromBag(ItemKind kind)
    {
        switch (kind)
        {
            case ItemKind.LanternOil:
            case ItemKind.OilCan:
            case ItemKind.Bandage:
            case ItemKind.Flare:
            case ItemKind.ForgedMarker:
            case ItemKind.TruthPowder:
            case ItemKind.RelicMask:      // 작은 유물: [사용] = 야영지에서 꺼내 바친다
            case ItemKind.RelicStarDisc:
                return true;
            default:
                return false;
        }
    }

    // 지금 눌러서 쓸 수 있는지: 가진 것이 있고, 쓸 필요가 있을 때 (연료·체력이 가득이면 아끼게 막는다)
    private bool CanUse(ItemKind kind)
    {
        if (itemUser == null || inventory == null || inventory.Data == null || !IsUsableFromBag(kind))
        {
            return false;
        }
        if (inventory.Data.GetCount(kind) <= 0)
        {
            return false;
        }
        switch (kind)
        {
            case ItemKind.Bandage:
                return health != null && health.CurrentHealth < health.MaxHealth;
            case ItemKind.LanternOil:
            case ItemKind.OilCan:
                return lanternFuel == null || !lanternFuel.IsFull;
            default: // 심리전 도구는 언제든 쓸 수 있다 (쓸지 말지가 판단이다)
                return true;
        }
    }

    // 단축키 글자. 없으면 null.
    private string GetQuickKey(ItemKind kind)
    {
        if (quickKeyKinds == null || quickKeyLabels == null)
        {
            return null;
        }
        for (int i = 0; i < quickKeyKinds.Length && i < quickKeyLabels.Length; i++)
        {
            if (quickKeyKinds[i] == kind)
            {
                return quickKeyLabels[i];
            }
        }
        return null;
    }

    private void Refresh()
    {
        if (!IsOpen || inventory == null || inventory.Data == null)
        {
            return;
        }
        InventoryData data = inventory.Data;
        // 칸 내용을 먼저 정하고, 고른 아이템이 칸에서 사라졌으면(다 썼거나 팔았으면) 다른 칸을 고른다
        BagToolSlots.Fill(data, toolKinds, toolSlotKinds);
        int hiddenLoot = BagLootSlots.Fill(data, lootSlotKinds);
        if (!lanternSelected && !IsShownInSlots(selectedKind))
        {
            selectedKind = FirstShownKind();
            // 가방에 아무것도 없으면 늘 가진 랜턴을 보여 준다 ("빈 가방"보다 쓸모 있는 정보)
            lanternSelected = selectedKind == ItemKind.None && handButton != null;
        }
        RefreshTools(data);
        RefreshLoot(data, hiddenLoot);
        RefreshDetail(data);
        RefreshLantern();
    }

    private bool IsShownInSlots(ItemKind kind)
    {
        if (kind == ItemKind.None)
        {
            return false;
        }
        for (int i = 0; i < toolSlotKinds.Length; i++)
        {
            if (toolSlotKinds[i] == kind) return true;
        }
        for (int i = 0; i < lootSlotKinds.Length; i++)
        {
            if (lootSlotKinds[i] == kind) return true;
        }
        return false;
    }

    // 첫 도구 칸 → 첫 보물 칸 → 아무것도 없으면 None (쪽지에 "빈 가방"이 나온다)
    private ItemKind FirstShownKind()
    {
        if (toolSlotKinds.Length > 0 && toolSlotKinds[0] != ItemKind.None)
        {
            return toolSlotKinds[0];
        }
        if (lootSlotKinds.Length > 0 && lootSlotKinds[0] != ItemKind.None)
        {
            return lootSlotKinds[0];
        }
        return ItemKind.None;
    }

    private void RefreshTools(InventoryData data)
    {
        string countFormat = Localization.Get("inventory.count.short");
        for (int i = 0; i < toolSlots.Length; i++)
        {
            ItemKind kind = toolSlotKinds[i];
            if (kind == ItemKind.None)
            {
                toolSlots[i].SetContent(ItemKind.None, null, false, null); // 빈 주머니
                toolSlots[i].SetKeyBadge(null);
                toolSlots[i].SetSelected(false);
                continue;
            }
            toolSlots[i].SetContent(kind, ItemIconLibrary.Get(kind), true, string.Format(countFormat, data.GetCount(kind), data.GetMax(kind)));
            toolSlots[i].SetKeyBadge(GetQuickKey(kind));
            toolSlots[i].SetSelected(kind == selectedKind);
        }
    }

    private void RefreshLoot(InventoryData data, int hiddenLoot)
    {
        // 칸 채우기 규칙(한 칸에 하나, 넘치면 마지막 칸에 +N)은 BagLootSlots가 정한다 (자동 테스트가 지킨다)
        for (int i = 0; i < lootSlots.Length; i++)
        {
            ItemKind kind = lootSlotKinds[i];
            bool isLast = i == lootSlots.Length - 1;
            string overflow = isLast && hiddenLoot > 0 ? string.Format(Localization.Get("inventory.lootOverflow"), hiddenLoot) : null;
            lootSlots[i].SetContent(kind, kind != ItemKind.None ? ItemIconLibrary.Get(kind) : null, true, overflow);
            lootSlots[i].SetKeyBadge(null);
            lootSlots[i].SetSelected(kind != ItemKind.None && kind == selectedKind);
        }
        if (lootSummaryText != null)
        {
            lootSummaryText.text = string.Format(Localization.Get("inventory.lootSummary"), data.GetSackTotal(), data.LootCapacity); // 작은 유물도 칸을 쓴다
        }
    }

    private void RefreshDetail(InventoryData data)
    {
        if (handSelectedFrame != null)
        {
            handSelectedFrame.enabled = lanternSelected;
        }
        if (lanternSelected)
        {
            ShowLanternDetail();
            return;
        }
        ItemKind kind = selectedKind;
        if (kind == ItemKind.None)
        {
            ShowEmptyDetail();
            return;
        }
        int count = data.GetCount(kind);
        if (detailIcon != null)
        {
            detailIcon.enabled = true;
            detailIcon.sprite = ItemIconLibrary.Get(kind);
        }
        detailCount.gameObject.SetActive(true);
        detailName.text = PlayerInventory.GetItemName(kind);
        detailCount.text = ItemKindInfo.UsesLootSlot(kind)
            ? string.Format(Localization.Get("inventory.lootCount"), count)
            : string.Format(Localization.Get("inventory.carrying"), count, data.GetMax(kind));
        detailDescription.text = Localization.Get("item." + (int)kind + ".desc");

        string quickKey = GetQuickKey(kind);
        if (detailKeyRow != null)
        {
            detailKeyRow.SetActive(quickKey != null);
        }
        if (quickKey != null && detailKeyText != null)
        {
            detailKeyText.text = quickKey;
        }

        bool usable = IsUsableFromBag(kind);
        detailUseButton.gameObject.SetActive(usable);
        detailUseButton.interactable = CanUse(kind);
        if (detailNote != null)
        {
            // [사용]이 없는 물건은 어디서 쓰는지 한 줄로 알려 준다 (버튼이 없는 이유가 보이게)
            detailNote.gameObject.SetActive(!usable);
            if (!usable)
            {
                detailNote.text = Localization.Get(ItemKindInfo.IsLoot(kind) ? "inventory.note.loot" : "inventory.note." + (int)kind);
            }
        }
    }

    // 랜턴 쪽지: 그림(손 칸과 같은 랜턴), 이름, 연료, 설명, 들기·넣기 키 한 줄. 들기·넣기는 아래 랜턴 버튼이 한다.
    private void ShowLanternDetail()
    {
        if (detailIcon != null)
        {
            detailIcon.enabled = true;
            detailIcon.sprite = handIcon != null ? handIcon.sprite : null;
        }
        detailName.text = Localization.Get("inventory.lantern.name");
        detailCount.gameObject.SetActive(lanternFuel != null);
        if (lanternFuel != null)
        {
            detailCount.text = string.Format(Localization.Get("inventory.fuel"), lanternFuel.FuelPercent);
        }
        if (detailKeyRow != null)
        {
            detailKeyRow.SetActive(false);
        }
        detailDescription.text = Localization.Get("inventory.lantern.desc");
        detailUseButton.gameObject.SetActive(false);
        if (detailNote != null)
        {
            detailNote.gameObject.SetActive(true);
            detailNote.text = string.Format(Localization.Get("inventory.lantern.note"), LanternKey.DisplayName());
        }
    }

    // 가방에 아무것도 없을 때 쪽지: 그림·개수·버튼 없이 "빈 가방" 안내만
    private void ShowEmptyDetail()
    {
        if (detailIcon != null)
        {
            detailIcon.enabled = false;
        }
        detailName.text = Localization.Get("inventory.empty.title");
        detailCount.gameObject.SetActive(false);
        if (detailKeyRow != null)
        {
            detailKeyRow.SetActive(false);
        }
        detailDescription.text = Localization.Get("inventory.empty.desc");
        detailUseButton.gameObject.SetActive(false);
        if (detailNote != null)
        {
            detailNote.gameObject.SetActive(false);
        }
    }

    private void RefreshLantern()
    {
        bool held = itemUser != null && itemUser.IsLanternOn();
        if (lanternToggleText != null)
        {
            // 버튼 글자에 지금 정해진 랜턴 키 이름을 넣는다 (옵션에서 키를 바꿀 수 있다).
            lanternToggleText.text = string.Format(Localization.Get(held ? "lantern.toggle.turnOff" : "lantern.toggle.turnOn"), LanternKey.DisplayName());
        }
        if (handIcon != null)
        {
            handIcon.color = held ? Color.white : new Color(1f, 1f, 1f, stowedLanternAlpha);
        }
        if (handLabel != null)
        {
            handLabel.text = Localization.Get(held ? "inventory.hand.lantern" : "inventory.hand.empty");
        }
        if (lanternFuel != null)
        {
            int percent = lanternFuel.FuelPercent;
            if (fuelText != null)
            {
                fuelText.text = string.Format(Localization.Get("inventory.fuel"), percent);
            }
            if (fuelFill != null)
            {
                fuelFill.anchorMax = new Vector2(Mathf.Clamp01(percent / 100f), 1f);
            }
        }
    }
}
