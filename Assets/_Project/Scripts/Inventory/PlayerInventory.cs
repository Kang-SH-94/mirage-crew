// =============================================================================
// PlayerInventory.cs
// 역할: 내 가방. 랜턴 기름·돌·나무 조각의 개수를 들고 있고, 넣고 빼기와 화면 알림(토스트)을 맡는다.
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

    [Header("연결 (야영지 활동 만들기 도구가 채움)")]
    [SerializeField, Tooltip("보급 상자 구매 결과를 받는 보상 서버 역할")]
    private RewardAuthority rewards;

    /// <summary>화면에 잠깐 띄울 안내 글자(이미 번역된 글자)가 생겼을 때. ItemNoticeView가 듣는다.</summary>
    public event Action<string> NoticeRaised;

    public InventoryData Data { get; private set; }

    /// <summary>
    /// 이 PC의 내 가방 (한 PC에 플레이어는 한 명이다). 야영지 물체들이 "누가 쓰는지"를 매번 찾지(GetComponent)
    /// 않고 바로 읽으려고 둔다. 켜질 때 등록하고 꺼질 때 비운다.
    /// </summary>
    public static PlayerInventory Local { get; private set; }

    private void Awake()
    {
        Data = new InventoryData(new ItemRules(maxLanternOil, maxStones, maxWoodPieces));
    }

    private void OnEnable()
    {
        Local = this;
        if (rewards != null)
        {
            rewards.SupplyPurchased += OnSupplyPurchased;
            rewards.SupplyDenied += OnSupplyDenied;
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
        }
    }

    /// <summary>아이템을 넣는다. 한도 때문에 못 넣은 만큼은 버려진다. 하나라도 들어가면 true.</summary>
    public bool TryAdd(ItemKind kind, int amount, out int added)
    {
        return Data.TryAdd(kind, amount, out added);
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

    /// <summary>종류의 이름 글자 (번역표 키 item.{번호}.name).</summary>
    public static string GetItemName(ItemKind kind)
    {
        return Localization.Get("item." + (int)kind + ".name");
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
}
