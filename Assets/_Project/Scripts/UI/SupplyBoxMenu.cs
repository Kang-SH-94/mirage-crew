// =============================================================================
// SupplyBoxMenu.cs
// 역할: 야영지 보급 상자의 창. 가방 창과 같은 모양(바느질한 칸 + 종이 설명 쪽지)으로,
//       왼쪽에 상자 안 물건 칸(값 꼬리표), 아래에 내 골드, 오른쪽에 고른 물건 설명과 [구입]이 있다.
// 붙이는 곳: 보급 상자 창 캔버스 오브젝트 (ShopWindowBuilder가 만들고 연결을 채운다). CampSupplyBox가 Open()을 부른다.
//
// 보물 팔기는 이 창에 없다 (2026-12-13 사용자: "보급상자에서 보물을 파는 건 이상하다").
// 보물은 야영지의 저울지기(TraderNpc → TraderSellMenu)에게 판다.
//
// 조작: 칸을 한 번 누르면 설명 쪽지에 그 물건이 나오고, 두 번 누르면 바로 산다 ([구입]과 같다).
// 돈 계산은 이 창이 하지 않는다. [구입]을 누르면 서버 역할(RewardAuthority)에 "이거 하나 살게요"만 보낸다.
// 서버가 잔액을 확인해 빼고 결과를 알려 주면 가방에 들어간다. 이 창은 값 표시와 "가방이 가득 찼는지" 같은
// 미리 보는 안내만 한다 (잔액이 모자라면 서버가 거절하고 안내가 뜬다).
//
// 성능: 가방·잔액·언어가 바뀔 때, 또 창을 열 때만 글자를 고친다. 매 프레임 하는 일은 없다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class SupplyBoxMenu : GameplayPanel
{
    [Header("연결 (상점 창 만들기 도구가 채움)")]
    [SerializeField, Tooltip("보상 서버 역할 (값과 구매 요청)")]
    private RewardAuthority rewards;

    [SerializeField, Tooltip("내 가방")]
    private PlayerInventory inventory;

    [SerializeField, Tooltip("내 지갑 (잔액 표시용)")]
    private PlayerWallet wallet;

    [Header("상자 안 물건")]
    [SerializeField, Tooltip("물건 칸들 (goodsKinds와 같은 순서)")]
    private BagItemSlot[] goodsSlots;

    [SerializeField, Tooltip("칸마다 파는 물건 종류")]
    private ItemKind[] goodsKinds;

    [Header("설명 쪽지")]
    [SerializeField] private Image detailIcon;
    [SerializeField] private Text detailName;
    [SerializeField, Tooltip("가진 수 글자 (예: 가진 수 1 / 2)")] private Text detailCount;
    [SerializeField, Tooltip("값 글자 (예: 30 골드)")] private Text detailPrice;
    [SerializeField] private Text detailDescription;
    [SerializeField, Tooltip("[구입] 버튼")] private Button buyButton;

    [Header("그 밖")]
    [SerializeField, Tooltip("내 골드 숫자 (나만 보는 잔액)")]
    private Text moneyText;

    [SerializeField, Tooltip("닫기 버튼")]
    private Button closeButton;

    private ItemKind selectedKind = ItemKind.None;

    protected override void Awake()
    {
        base.Awake();
        if (goodsSlots != null)
        {
            for (int i = 0; i < goodsSlots.Length; i++)
            {
                goodsSlots[i].Clicked += OnSlotClicked;
                goodsSlots[i].DoubleClicked += OnSlotDoubleClicked;
            }
        }
        if (buyButton != null)
        {
            buyButton.onClick.AddListener(OnBuyClicked);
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
        // 열 때마다 첫 칸을 골라 둔다 (지난번 고른 물건이 남아 있으면 그대로 둔다)
        if (selectedKind == ItemKind.None && goodsKinds != null && goodsKinds.Length > 0)
        {
            selectedKind = goodsKinds[0];
        }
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

    // 두 번 누르기 = 바로 사기 ([구입]과 같은 확인을 거친다)
    private void OnSlotDoubleClicked(BagItemSlot slot)
    {
        TryBuy(slot.Kind);
    }

    private void OnBuyClicked()
    {
        TryBuy(selectedKind);
    }

    private void TryBuy(ItemKind kind)
    {
        if (kind == ItemKind.None || rewards == null || inventory == null || inventory.Data == null || wallet == null)
        {
            return;
        }
        int price = rewards.GetSupplyPrice(kind);
        if (inventory.Data.GetFreeSpace(kind) <= 0)
        {
            inventory.ShowNotice("item.bagFull", PlayerInventory.GetItemName(kind));
            return;
        }
        if (wallet.Money < price)
        {
            inventory.ShowNotice("supply.noMoney");
            return;
        }
        // 결과(산 것 / 거절)는 서버 역할이 알려 주고, PlayerInventory가 가방에 넣고 안내를 띄운다.
        rewards.TryBuySupply(0, kind, 1);
    }

    private void Refresh()
    {
        if (!IsOpen || rewards == null || inventory == null || inventory.Data == null)
        {
            return;
        }
        InventoryData data = inventory.Data;
        string priceFormat = Localization.Get("supply.price");
        for (int i = 0; i < goodsSlots.Length && i < goodsKinds.Length; i++)
        {
            ItemKind kind = goodsKinds[i];
            // 더 담을 수 없는 물건(가득 참)은 그림을 흐리게 해서 "지금은 못 산다"를 미리 보여 준다
            bool canHoldMore = data.GetFreeSpace(kind) > 0;
            goodsSlots[i].SetContent(kind, ItemIconLibrary.Get(kind), canHoldMore, null);
            goodsSlots[i].SetKeyBadge(null);
            goodsSlots[i].SetPriceTag(string.Format(priceFormat, rewards.GetSupplyPrice(kind)));
            goodsSlots[i].SetSelected(kind == selectedKind);
        }
        RefreshDetail(data);
        if (moneyText != null && wallet != null)
        {
            moneyText.text = wallet.Money.ToString();
        }
    }

    private void RefreshDetail(InventoryData data)
    {
        ItemKind kind = selectedKind;
        bool hasSelection = kind != ItemKind.None;
        if (detailIcon != null)
        {
            detailIcon.enabled = hasSelection;
            detailIcon.sprite = hasSelection ? ItemIconLibrary.Get(kind) : null;
        }
        if (!hasSelection)
        {
            detailName.text = string.Empty;
            detailCount.text = string.Empty;
            detailPrice.text = string.Empty;
            detailDescription.text = string.Empty;
            buyButton.interactable = false;
            return;
        }
        int price = rewards.GetSupplyPrice(kind);
        detailName.text = PlayerInventory.GetItemName(kind);
        detailCount.text = string.Format(Localization.Get("inventory.carrying"), data.GetCount(kind), data.GetMax(kind));
        detailPrice.text = string.Format(Localization.Get("supply.price"), price);
        detailDescription.text = Localization.Get("item." + (int)kind + ".desc");
        // 가득 차거나 돈이 모자라면 누를 수 없다 (눌러도 안내만 뜨지만, 미리 흐리게 보여 준다)
        buyButton.interactable = data.GetFreeSpace(kind) > 0 && wallet != null && wallet.Money >= price;
    }
}
