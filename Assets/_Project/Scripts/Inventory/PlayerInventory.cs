// =============================================================================
// PlayerInventory.cs
// 역할: 내 가방. 랜턴 기름·돌·나무 조각과 주운 보물의 개수를 들고 있고, 넣고 빼기와 화면 알림(토스트)을 맡는다.
//       보급 상자에서 산 것이 인정되면(서버 역할의 결과) 여기로 들어온다.
// 붙이는 곳: 플레이어 오브젝트 (야영지 활동 만들기 도구가 붙인다).
//
// 가방은 각자 PC에 있다. 개수는 숨길 정보가 아니고(속여 봐야 자기 가방이 늘 뿐), 돈은 서버 장부에만 있어서
// 돈이 드는 일(보급 상자 구매)만 서버 역할이 판정한다 (CLAUDE.md 7번).
//
// 쓰러졌다 일어나도 가방은 그대로다. 새 판(씬을 다시 시작)이면 가방도 새로 시작한다.
// =============================================================================
using System;
using UnityEngine;

public class PlayerInventory : MonoBehaviour
{
    [Header("한도 (한 번에 들 수 있는 개수)")]
    [SerializeField, Min(0), Tooltip("랜턴 기름을 한 번에 들 수 있는 개수")]
    private int maxLanternOil = 2;

    [SerializeField, Min(0), Tooltip("던질 돌을 한 번에 들 수 있는 개수 (몬스터 규칙과 같은 3개)")]
    private int maxStones = 3;

    [SerializeField, Min(0), Tooltip("나무 조각을 한 번에 들 수 있는 개수")]
    private int maxWoodPieces = 4;

    [SerializeField, Min(0), Tooltip("붕대를 한 번에 들 수 있는 개수")]
    private int maxBandages = 2;

    [SerializeField, Min(0), Tooltip("큰 기름통을 한 번에 들 수 있는 개수")]
    private int maxOilCans = 1;

    [SerializeField, Min(0), Tooltip("신호탄을 한 번에 들 수 있는 개수")]
    private int maxFlares = 2;

    [SerializeField, Min(0), Tooltip("위조 표식을 한 번에 들 수 있는 개수")]
    private int maxMarkers = 2;

    [SerializeField, Min(0), Tooltip("진실의 가루를 한 번에 들 수 있는 개수")]
    private int maxPowders = 1;

    [SerializeField, Min(0), Tooltip("소매치기 장갑을 한 번에 들 수 있는 개수 (방장 규칙 PickpocketRules의 최대와 같게 둔다)")]
    private int maxGloves = 2;

    [Header("시작 아이템 (테스트 맵용)")]
    [SerializeField, Min(0), Tooltip("판을 시작할 때 들고 있는 랜턴 기름 개수. 테스트 맵에서만 올린다 (실제 원정은 0: 보급 상자에서 사야 한다). 한도(maxLanternOil)를 넘지 않는다")]
    private int startLanternOil;

    [Header("연결 (야영지 활동 만들기 도구가 채움)")]
    [SerializeField, Tooltip("보급 상자 구매 결과를 받는 보상 서버 역할")]
    private RewardAuthority rewards;

    /// <summary>화면에 잠깐 띄울 안내 글자(이미 번역된 글자)가 생겼을 때. ItemNoticeView가 듣는다.</summary>
    public event Action<string> NoticeRaised;

    /// <summary>획득 카드(이름, 한 줄 설명, 종류 색)를 띄울 때. PickupCardView가 듣는다.</summary>
    public event Action<string, string, Color> PickupCardRaised;

    /// <summary>
    /// 획득 카드 + 물건 그림. 카드 화면(PickupCardView)이 받는다.
    /// 기존 PickupCardRaised(그림 없음)는 FirstTimeHints가 받고 있어서 그대로 두고, 그림이 필요한 쪽만 이 알림을 쓴다.
    /// </summary>
    public event Action<string, string, Color, ItemKind> PickupCardWithKindRaised;

    public InventoryData Data { get; private set; }

    /// <summary>
    /// 이 PC의 내 가방 (한 PC에 플레이어는 한 명이다). 야영지 물체들이 "누가 쓰는지"를 매번 찾지(GetComponent)
    /// 않고 바로 읽으려고 둔다. 켜질 때 등록하고 꺼질 때 비운다.
    /// </summary>
    public static PlayerInventory Local { get; private set; }

    private void Awake()
    {
        // 보물 가방 칸 수는 서버 규칙(RewardRules)이 정한다. 여기서 따로 정하면 서버와 어긋날 수 있어서 그대로 가져온다.
        int lootCapacity = rewards != null ? rewards.LootBagCapacity : 6;
        Data = new InventoryData(new ItemRules(maxLanternOil, maxStones, maxWoodPieces, lootCapacity, maxBandages, maxOilCans, maxFlares, maxMarkers, maxPowders, maxGloves));
    }

    private void Start()
    {
        // Awake가 아니라 Start에서 준다: 가방 데이터는 Awake에서 만들어지고, 알림 구독(HUD 요약)은 켜질 때 끝나 있어야 숫자가 화면에 뜬다
        GrantStartingItems();
    }

    private void OnEnable()
    {
        Local = this;
        if (rewards != null)
        {
            rewards.SupplyPurchased += OnSupplyPurchased;
            rewards.SupplyDenied += OnSupplyDenied;
            rewards.LootGranted += OnLootGranted;
            rewards.LootSold += OnLootSold;
            rewards.LootSoldOne += OnLootSoldOne;
            rewards.RelicWhisper += OnRelicWhisper;
        }
    }

    private void OnDisable()
    {
        if (Local == this)
        {
            Local = null;
        }
        if (rewards != null)
        {
            rewards.SupplyPurchased -= OnSupplyPurchased;
            rewards.SupplyDenied -= OnSupplyDenied;
            rewards.LootGranted -= OnLootGranted;
            rewards.LootSold -= OnLootSold;
            rewards.LootSoldOne -= OnLootSoldOne;
            rewards.RelicWhisper -= OnRelicWhisper;
        }
    }

    /// <summary>아이템을 넣는다. 한도 때문에 못 넣은 만큼은 버려진다. 하나라도 들어가면 true.</summary>
    public bool TryAdd(ItemKind kind, int amount, out int added)
    {
        return Data.TryAdd(kind, amount, out added);
    }

    /// <summary>새 판 시작(혼자 하기 재시작): 가방을 통째로 비운다. 기름·돌·나무 조각·보물·도구 모두.</summary>
    public void ResetForNewRun()
    {
        Data.Clear();
        // 테스트 맵은 다시 시작해도 기름을 들고 시작한다
        GrantStartingItems();
    }

    private void GrantStartingItems()
    {
        if (startLanternOil > 0 && Data != null)
        {
            Data.TryAdd(ItemKind.LanternOil, startLanternOil, out _);
        }
    }

    /// <summary>번역표 키로 안내를 띄운다. 키의 글자에 {0}, {1}이 있으면 인자로 채운다.</summary>
    public void ShowNotice(string key, object argument0 = null, object argument1 = null)
    {
        string text = Localization.Get(key);
        if (argument0 != null)
        {
            text = string.Format(text, argument0, argument1);
        }
        NoticeRaised?.Invoke(text);
    }

    /// <summary>
    /// 획득 카드를 띄우고 짧은 소리를 낸다. 이미 번역된 이름·설명을 받는다.
    /// 줍는 물건마다 따로 소리를 내지 않고 여기서 한 번에 내서, 알림과 소리가 늘 같이 나오게 한다.
    /// </summary>
    public void ShowPickupCard(string title, string description, Color iconColor)
    {
        ShowPickupCard(title, description, iconColor, ItemKind.None);
    }

    /// <summary>획득 카드 + 물건 그림(ItemKind). None이면 색 칸만 보인다 (그림이 없는 유물 등).</summary>
    public void ShowPickupCard(string title, string description, Color iconColor, ItemKind iconKind)
    {
        PickupCardRaised?.Invoke(title, description, iconColor);
        PickupCardWithKindRaised?.Invoke(title, description, iconColor, iconKind);
        AudioDirector.PlaySfx2D(SfxNames.Pickup, 0.8f);
    }

    /// <summary>물건 종류별 카드 색: 돈은 금빛, 보물은 청록, 소모품은 흙빛 (채도 낮게).</summary>
    public static Color GetItemColor(ItemKind kind)
    {
        switch (kind)
        {
            case ItemKind.OldCoins:
            case ItemKind.ExplorerPouch: return new Color(0.80f, 0.66f, 0.30f);
            case ItemKind.RoughGem: return new Color(0.35f, 0.62f, 0.62f);
            case ItemKind.IdolFragment: return new Color(0.78f, 0.58f, 0.30f);
            case ItemKind.LanternOil: return new Color(0.80f, 0.52f, 0.26f);
            case ItemKind.RelicMask:
            case ItemKind.RelicStarDisc: return new Color(0.82f, 0.62f, 0.30f); // 유물 카드와 같은 금빛
            default: return new Color(0.55f, 0.50f, 0.44f);
        }
    }

    /// <summary>종류의 이름 글자 (번역표 키 item.{번호}.name).</summary>
    public static string GetItemName(ItemKind kind)
    {
        return Localization.Get("item." + (int)kind + ".name");
    }

    /// <summary>
    /// 이 종류의 개수를 방장이 알려 준 값에 맞춘다 (소매치기 장갑처럼 방장이 개수를 쥐는 물건).
    /// 가방 숫자는 보여 주기용이고, 실제로 쓸 수 있는지는 방장이 센 값으로 정한다.
    /// </summary>
    public void SyncCount(ItemKind kind, int serverCount)
    {
        int difference = serverCount - Data.GetCount(kind);
        if (difference > 0)
        {
            Data.TryAdd(kind, difference, out int _);
        }
        else if (difference < 0)
        {
            Data.TryRemove(kind, -difference);
        }
    }

    private void OnSupplyPurchased(ItemKind kind, int quantity)
    {
        if (Data.TryAdd(kind, quantity, out int added))
        {
            ShowNotice("item.bought", GetItemName(kind), added);
        }
        else
        {
            // 서버는 돈을 받았지만 가방이 가득 찼다 (구매 화면이 미리 막지만 그 사이에 찼을 수 있다)
            ShowNotice("item.bagFull", GetItemName(kind));
        }
    }

    private void OnSupplyDenied(ItemKind kind)
    {
        ShowNotice("item.buyFailed", GetItemName(kind));
    }

    // 서버가 "이 보물 네 거야"라고 인정했다. 줍기 전에 화면이 가방 자리를 미리 확인하므로 보통 들어간다.
    private void OnLootGranted(ItemKind kind)
    {
        if (Data.TryAdd(kind, 1, out int added))
        {
            // 이름 + 한 줄 설명 카드 ("원석 +1 / 야영지에서 팔면 골드가 돼요")
            ShowPickupCard(GetItemName(kind) + " +" + added, Localization.Get("item." + (int)kind + ".desc"), GetItemColor(kind), kind);
        }
        else
        {
            ShowNotice("item.bagFull", GetItemName(kind));
        }
    }

    // 서버가 보물을 팔았다고 알렸다. 판 개수가 0이면 팔 것이 없었다.
    private void OnLootSold(int soldCount, int gold)
    {
        if (soldCount <= 0)
        {
            ShowNotice("loot.nothingToSell");
            return;
        }
        Data.ClearLoot();
        ShowNotice("loot.sold", soldCount, gold);
    }

    // 서버가 보물 하나를 팔았다고 알렸다 (골드 0 = 거절: 캠프 밖이거나 장부에 없다).
    private void OnLootSoldOne(ItemKind kind, int gold)
    {
        if (gold <= 0)
        {
            ShowNotice("loot.nothingToSell");
            return;
        }
        Data.TryRemove(kind, 1);
        ShowNotice("loot.soldOne", GetItemName(kind), gold);
    }

    // 유물을 바친 내게만 오는 속삭임. 서버가 정한 사실을 숫자로 받아 번역된 문장으로 바꿔 보여 준다.
    private void OnRelicWhisper(WhisperKind kind, int a, int b)
    {
        switch (kind)
        {
            case WhisperKind.FakeCount:
                ShowNotice("relic.whisper.count", a);
                break;
            case WhisperKind.FakeBreakdown:
                ShowNotice("relic.whisper.breakdown", a, b);
                break;
            case WhisperKind.SelfCheck: // 진실의 가루: b = 1이면 지금 환각 중
                ShowNotice(b == 1 ? "powder.yes" : "powder.no");
                break;
            default: // WhoIsHallucinating: a = 0이면 나 자신, 아니면 (대원 번호)
                if (a == 0)
                {
                    ShowNotice(b == 1 ? "relic.whisper.self.yes" : "relic.whisper.self.no");
                }
                else
                {
                    ShowNotice(b == 1 ? "relic.whisper.other.yes" : "relic.whisper.other.no", a);
                }
                break;
        }
    }
}
