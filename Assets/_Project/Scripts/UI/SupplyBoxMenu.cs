// =============================================================================
// SupplyBoxMenu.cs
// 역할: 야영지 보급 상자의 구매 창. 랜턴 기름과 던질 돌의 값과 내 보유량이 한 줄씩 있고, [구입]을 누르면 산다.
// 붙이는 곳: 구매 창 캔버스 오브젝트 (야영지 활동 만들기 도구가 만든다). CampSupplyBox가 Open()을 부른다.
//
// 돈 계산은 이 창이 하지 않는다. [구입]을 누르면 서버 역할(RewardAuthority)에 "이거 하나 살게요"만 보낸다.
// 서버가 잔액을 확인해 빼고 결과를 알려 주면 가방에 들어간다. 이 창은 값 표시와 "가방이 가득 찼는지" 같은
// 미리 보는 안내만 한다 (잔액이 모자라면 서버가 거절하고 안내가 뜬다).
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class SupplyBoxMenu : GameplayPanel
{
    [System.Serializable]
    public class SupplyRow
    {
        [Tooltip("파는 아이템 종류")]
        public ItemKind kind;
        [Tooltip("이름 글자")]
        public Text nameText;
        [Tooltip("값 글자 (예: 20 골드)")]
        public Text priceText;
        [Tooltip("보유량 글자 (예: 보유 1 / 2)")]
        public Text stockText;
        [Tooltip("구입 버튼")]
        public Button buyButton;
    }

    [Header("연결 (야영지 활동 만들기 도구가 채움)")]
    [SerializeField, Tooltip("보상 서버 역할 (값과 구매 요청)")]
    private RewardAuthority rewards;

    [SerializeField, Tooltip("내 가방")]
    private PlayerInventory inventory;

    [SerializeField, Tooltip("내 지갑 (잔액 표시용)")]
    private PlayerWallet wallet;

    [SerializeField, Tooltip("파는 물건 한 줄씩")]
    private SupplyRow[] rows;

    [SerializeField, Tooltip("내 잔액 글자")]
    private Text moneyText;

    [SerializeField, Tooltip("닫기 버튼")]
    private Button closeButton;

    protected override void Awake()
    {
        base.Awake();
        for (int i = 0; i < rows.Length; i++)
        {
            ItemKind kind = rows[i].kind;
            rows[i].buyButton.onClick.AddListener(() => OnBuyClicked(kind));
        }
        closeButton.onClick.AddListener(Close);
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

    private void OnBuyClicked(ItemKind kind)
    {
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
        for (int i = 0; i < rows.Length; i++)
        {
            SupplyRow row = rows[i];
            int price = rewards.GetSupplyPrice(row.kind);
            row.nameText.text = PlayerInventory.GetItemName(row.kind);
            row.priceText.text = string.Format(Localization.Get("supply.price"), price);
            row.stockText.text = string.Format(Localization.Get("supply.stock"), data.GetCount(row.kind), data.GetMax(row.kind));
            // 가득 차거나 돈이 모자라면 누를 수 없다 (눌러도 안내만 뜨지만, 미리 흐리게 보여 준다)
            row.buyButton.interactable = data.GetFreeSpace(row.kind) > 0 && wallet != null && wallet.Money >= price;
        }
        if (moneyText != null && wallet != null)
        {
            moneyText.text = string.Format(Localization.Get("hud.money"), wallet.Money);
        }
    }
}
