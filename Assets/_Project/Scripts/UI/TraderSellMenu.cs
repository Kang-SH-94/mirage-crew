// =============================================================================
// TraderSellMenu.cs
// 역할: 야영지 저울지기(보물 상인)의 팔기 창. 가방 창과 같은 모양으로, 왼쪽에 내 보물 자루 칸(칸마다 매입가 꼬리표),
//       아래에 내 골드, 오른쪽에 고른 보물 설명과 [팔기], 아래에 "모두 팔면 N 골드"와 [모두 팔기]가 있다.
// 붙이는 곳: 저울지기 창 캔버스 오브젝트 (ShopWindowBuilder가 만들고 연결을 채운다). TraderNpc가 Open()을 부른다.
//
// 조작: 칸을 한 번 누르면 설명 쪽지에 그 보물이 나오고, 두 번 누르면 그 보물 하나를 판다 ([팔기]와 같다).
// 돈 계산은 이 창이 하지 않는다. 서버 역할(RewardAuthority)에 "이거 하나 팔게요 / 모두 팔게요"만 보낸다.
// 서버가 "서버 장부에 기록된 보물"을 값대로 계산해 주머니에 넣고 결과를 알려 주면, PlayerInventory가 가방에서 빼고 안내를 띄운다.
// 이 창의 "모두 팔면 N 골드"는 가방 화면 기준의 미리 보기일 뿐이다.
//
// 성능: 가방·잔액·언어가 바뀔 때, 또 창을 열 때만 글자를 고친다. 매 프레임 하는 일은 없다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class TraderSellMenu : GameplayPanel
{
    [Header("연결 (상점 창 만들기 도구가 채움)")]
    [SerializeField, Tooltip("보상 서버 역할 (매입가와 팔기 요청)")]
    private RewardAuthority rewards;

    [SerializeField, Tooltip("내 가방")]
    private PlayerInventory inventory;

    [SerializeField, Tooltip("내 지갑 (잔액 표시용)")]
    private PlayerWallet wallet;

    [Header("보물 자루")]
    [SerializeField, Tooltip("보물 칸들 (주운 보물이 한 칸에 하나씩, 가방 창과 같은 규칙 BagLootSlots)")]
    private BagItemSlot[] lootSlots;

    [SerializeField, Tooltip("자루 제목 글자 (예: 내 보물 자루 5 / 6)")]
    private Text sackTitleText;

    [Header("설명 쪽지")]
    [SerializeField] private Image detailIcon;
    [SerializeField] private Text detailName;
    [SerializeField, Tooltip("\"매입가\" 이름표 (빈 자루일 때 숨긴다)")] private GameObject detailPriceRow;
    [SerializeField, Tooltip("매입가 글자 (예: 30 골드)")] private Text detailPrice;
    [SerializeField] private Text detailDescription;
    [SerializeField, Tooltip("[팔기] 버튼")] private Button sellButton;

    [Header("모두 팔기")]
    [SerializeField, Tooltip("모두 팔면 받을 골드 글자")]
    private Text totalText;

    [SerializeField, Tooltip("[모두 팔기] 버튼")]
    private Button sellAllButton;

    [Header("그 밖")]
    [SerializeField, Tooltip("내 골드 숫자 (나만 보는 잔액)")]
    private Text moneyText;

    [SerializeField, Tooltip("닫기 버튼")]
    private Button closeButton;

    private ItemKind selectedKind = ItemKind.None;
    private ItemKind[] lootSlotKinds; // 칸마다 지금 든 보물 종류 (BagLootSlots가 채운다). 한 번 만들고 다시 쓴다

    protected override void Awake()
    {
        base.Awake();
        lootSlotKinds = new ItemKind[lootSlots != null ? lootSlots.Length : 0];
        if (lootSlots != null)
        {
            for (int i = 0; i < lootSlots.Length; i++)
            {
                lootSlots[i].Clicked += OnSlotClicked;
                lootSlots[i].DoubleClicked += OnSlotDoubleClicked;
            }
        }
        if (sellButton != null)
        {
            sellButton.onClick.AddListener(OnSellClicked);
        }
        if (sellAllButton != null)
        {
            sellAllButton.onClick.AddListener(OnSellAllClicked);
        }
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(Close);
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
        if (wallet != null)
        {
            wallet.MoneyChanged += OnMoneyChanged;
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (inventory != null && inventory.Data != null)
        {
            inventory.Data.Changed -= Refresh;
        }
        if (wallet != null)
        {
            wallet.MoneyChanged -= OnMoneyChanged;
        }
    }

    protected override void OnOpened()
    {
        Refresh();
    }

    private void OnMoneyChanged(int money)
    {
        Refresh();
    }

    private void OnSlotClicked(BagItemSlot slot)
    {
        selectedKind = slot.Kind;
        Refresh();
    }

    // 두 번 누르기 = 그 보물 하나 팔기 ([팔기]와 같다)
    private void OnSlotDoubleClicked(BagItemSlot slot)
    {
        SellOne(slot.Kind);
    }

    private void OnSellClicked()
    {
        SellOne(selectedKind);
    }

    private void SellOne(ItemKind kind)
    {
        if (rewards == null || !ItemKindInfo.IsLoot(kind) || inventory.Data.GetCount(kind) <= 0)
        {
            return;
        }
        // 결과(받은 골드)는 서버 역할이 알려 주고, PlayerInventory가 그 보물 하나를 빼고 안내를 띄운다.
        rewards.TrySellOneLoot(0, kind);
    }

    private void OnSellAllClicked()
    {
        if (inventory.Data.GetLootTotal() <= 0)
        {
            inventory.ShowNotice("loot.nothingToSell");
            return;
        }
        rewards.TrySellAllLoot(0);
    }

    // 보물 한 개의 매입가 (서버와 같은 값표를 읽는다. 표시용)
    private int GetPrice(ItemKind kind)
    {
        return LootKindInfo.TryFromItemKind(kind, out LootKind lootKind) ? rewards.GetLootValue(lootKind) : 0;
    }

    private void Refresh()
    {
        if (!IsOpen || rewards == null || inventory == null || inventory.Data == null)
        {
            return;
        }
        InventoryData data = inventory.Data;
        // 칸 채우기 규칙(한 칸에 하나, 넘치면 마지막 칸에 +N)은 가방 창과 같다 (BagLootSlots, 자동 테스트가 지킨다)
        int hiddenLoot = BagLootSlots.Fill(data, lootSlotKinds);
        if (!IsShown(selectedKind))
        {
            selectedKind = lootSlotKinds.Length > 0 ? lootSlotKinds[0] : ItemKind.None;
        }

        string priceFormat = Localization.Get("supply.price");
        int total = 0;
        for (int i = 0; i < lootSlots.Length; i++)
        {
            ItemKind kind = lootSlotKinds[i];
            bool isLast = i == lootSlots.Length - 1;
            string overflow = isLast && hiddenLoot > 0 ? string.Format(Localization.Get("inventory.lootOverflow"), hiddenLoot) : null;
            bool filled = kind != ItemKind.None;
            lootSlots[i].SetContent(kind, filled ? ItemIconLibrary.Get(kind) : null, true, overflow);
            lootSlots[i].SetKeyBadge(null);
            lootSlots[i].SetPriceTag(filled ? string.Format(priceFormat, GetPrice(kind)) : null);
            lootSlots[i].SetSelected(filled && kind == selectedKind);
        }
        // 모두 팔면 받을 값: 칸에 안 보이는(넘친) 보물까지 모두 센다
        for (int value = ItemKindInfo.FirstLoot; value <= ItemKindInfo.LastLoot; value++)
        {
            ItemKind kind = (ItemKind)value;
            total += data.GetCount(kind) * GetPrice(kind);
        }

        if (sackTitleText != null)
        {
            sackTitleText.text = string.Format(Localization.Get("trader.sack"), data.GetLootTotal(), data.LootCapacity);
        }
        if (totalText != null)
        {
            totalText.text = string.Format(Localization.Get("trader.total"), total);
        }
        if (sellAllButton != null)
        {
            sellAllButton.interactable = data.GetLootTotal() > 0;
        }
        if (moneyText != null && wallet != null)
        {
            moneyText.text = wallet.Money.ToString();
        }
        RefreshDetail();
    }

    private bool IsShown(ItemKind kind)
    {
        if (kind == ItemKind.None)
        {
            return false;
        }
        for (int i = 0; i < lootSlotKinds.Length; i++)
        {
            if (lootSlotKinds[i] == kind) return true;
        }
        return false;
    }

    private void RefreshDetail()
    {
        ItemKind kind = selectedKind;
        bool hasSelection = kind != ItemKind.None;
        if (detailIcon != null)
        {
            detailIcon.enabled = hasSelection;
            detailIcon.sprite = hasSelection ? ItemIconLibrary.Get(kind) : null;
        }
        if (detailPriceRow != null)
        {
            detailPriceRow.SetActive(hasSelection);
        }
        sellButton.gameObject.SetActive(hasSelection);
        if (!hasSelection)
        {
            // 빈 자루: 그림·값·버튼 없이 "팔 보물이 없다" 안내만
            detailName.text = Localization.Get("trader.empty.title");
            detailDescription.text = Localization.Get("trader.empty.desc");
            return;
        }
        detailName.text = PlayerInventory.GetItemName(kind);
        detailPrice.text = string.Format(Localization.Get("supply.price"), GetPrice(kind));
        detailDescription.text = Localization.Get("trader.desc." + (int)kind);
    }
}
