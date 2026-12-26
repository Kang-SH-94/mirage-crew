// =============================================================================
// RewardRules.cs
// 역할: 보상에 쓰는 숫자 모음 (줍는 보물 종류별 값, 상자 금액 범위, 유물 값, 행동별 기여도, 상자 여는 시간).
// 붙이는 곳: 직접 붙이지 않는다. RewardAuthority의 Inspector 안에 묶음으로 보인다.
//
// 돈과 기여도는 따로 쌓인다:
//   돈(골드)  = 각자 주머니. 판 도중에는 본인만 안다.
//   기여도    = 팀을 위해 한 행동의 점수 (유물 운반, 상자 열기 등). 이것도 판 도중에는 본인만 안다.
//   둘 다 탈출한 뒤 결과 화면에서 처음 공개된다.
// 이 숫자들은 "서버만" 쓴다. 특히 상자 금액은 화면 쪽 코드가 알면 안 된다 (CLAUDE.md 7번).
// =============================================================================
using System;
using UnityEngine;

[Serializable]
public class RewardRules
{
    [Header("돈 (주머니로 들어감)")]
    [SerializeField, Min(0), Tooltip("흙더미의 옛 동전을 주웠을 때 얻는 돈")]
    private int oldCoinsValue = 8;

    [SerializeField, Min(0), Tooltip("탐험가가 떨어뜨린 가죽 주머니를 주웠을 때 얻는 돈")]
    private int explorerPouchValue = 15;

    [SerializeField, Min(0), Tooltip("바위 틈의 원석을 캤을 때 얻는 돈")]
    private int roughGemValue = 22;

    [SerializeField, Min(0), Tooltip("반쯤 묻힌 금빛 우상 조각을 주웠을 때 얻는 돈")]
    private int idolFragmentValue = 35;

    [SerializeField, Min(0), Tooltip("상자 안 금액의 최솟값")]
    private int chestMinValue = 25;

    [SerializeField, Min(0), Tooltip("상자 안 금액의 최댓값. 상자마다 최솟값~최댓값 사이에서 무작위로 정해진다")]
    private int chestMaxValue = 70;

    [SerializeField, Min(0), Tooltip("무거운 유물을 캠프에 내려놓았을 때 나른 사람이 바로 받는 돈. 유물은 보물과 달라야 해서 기본 0 " +
                                     "(유물만의 야영지 보상은 따로 정한다). 기여도는 그대로 받는다")]
    private int relicValue = 0;

    [Header("기여도 (행동 점수)")]
    [SerializeField, Min(0), Tooltip("상자를 끝까지 열었을 때 얻는 기여도. 무방비로 버틴 위험의 대가")]
    private int chestOpenContribution = 10;

    [SerializeField, Min(0), Tooltip("유물을 캠프까지 날랐을 때 얻는 기여도. 느리고 위험한 일이라 크게")]
    private int relicDeliveryContribution = 30;

    [Header("시간")]
    [SerializeField, Min(0.1f), Tooltip("상자를 열 때 E를 누르고 있어야 하는 시간 (초). 그동안은 무방비다")]
    private float chestOpenSeconds = 2.5f;

    [Header("보물 가방")]
    [SerializeField, Min(1), Tooltip("보물(동전, 주머니, 원석, 우상 조각)을 종류 상관없이 합쳐서 들 수 있는 개수. 가득이면 더 못 줍는다")]
    private int lootBagCapacity = 6;

    [Header("야영지 보급 상자 (돈을 내고 사는 값)")]
    [SerializeField, Min(0), Tooltip("랜턴 기름 한 병의 값. 0이면 팔지 않는다")]
    private int lanternOilPrice = 20;

    [SerializeField, Min(0), Tooltip("던질 돌 하나의 값. 0이면 팔지 않는다")]
    private int stonePrice = 6;

    [SerializeField, Min(0), Tooltip("붕대 하나의 값. 0이면 팔지 않는다")]
    private int bandagePrice = 25;

    [SerializeField, Min(0), Tooltip("신호탄 하나의 값. 0이면 팔지 않는다")]
    private int flarePrice = 30;

    [SerializeField, Min(0), Tooltip("위조 표식 하나의 값. 0이면 팔지 않는다")]
    private int forgedMarkerPrice = 20;

    [SerializeField, Min(0), Tooltip("진실의 가루 하나의 값. 0이면 팔지 않는다 (환각 여부를 확인해 주는 귀한 물건이라 비싸게)")]
    private int truthPowderPrice = 45;

    [SerializeField, Min(0), Tooltip("큰 기름통 하나의 값. 0이면 팔지 않는다 (기름 병 두 개보다 약간 싸다)")]
    private int oilCanPrice = 35;

    [SerializeField, Min(0), Tooltip("소매치기 장갑 하나의 값. 0이면 팔지 않는다. 한 번에 훔치는 최대(PickpocketRules, 40)보다 싸야 살 이유가 있다")]
    private int pickpocketGlovesPrice = 20;

    /// <summary>
    /// 보급 상자에서 파는 아이템 한 개의 값. 팔지 않는 것(나무 조각 등)은 0이다.
    /// 값은 서버만 믿는다: 참가자가 보낸 값이 아니라 방장 PC의 이 숫자로 계산한다.
    /// </summary>
    public int GetSupplyPrice(ItemKind kind)
    {
        switch (kind)
        {
            case ItemKind.LanternOil: return lanternOilPrice;
            case ItemKind.Stone: return stonePrice;
            case ItemKind.Bandage: return bandagePrice;
            case ItemKind.OilCan: return oilCanPrice;
            case ItemKind.Flare: return flarePrice;
            case ItemKind.ForgedMarker: return forgedMarkerPrice;
            case ItemKind.TruthPowder: return truthPowderPrice;
            case ItemKind.PickpocketGloves: return pickpocketGlovesPrice;
            default: return 0;
        }
    }

    /// <summary>줍는 보물 종류별 금액. 줍는 순간이 아니라 야영지 상자에 "팔 때" 주머니에 들어간다.</summary>
    public int GetLootValue(LootKind kind)
    {
        switch (kind)
        {
            case LootKind.OldCoins: return oldCoinsValue;
            case LootKind.ExplorerPouch: return explorerPouchValue;
            case LootKind.RoughGem: return roughGemValue;
            case LootKind.IdolFragment: return idolFragmentValue;
            default: return 0;
        }
    }
    public int LootBagCapacity => lootBagCapacity;
    public int ChestMinValue => chestMinValue;
    public int ChestMaxValue => chestMaxValue;
    public int RelicValue => relicValue;
    public int ChestOpenContribution => chestOpenContribution;
    public int RelicDeliveryContribution => relicDeliveryContribution;
    public float ChestOpenSeconds => chestOpenSeconds;

    // Unity가 Inspector 값을 채울 때 쓰는 빈 생성자. 위의 기본값이 그대로 들어간다.
    public RewardRules()
    {
    }

    // 자동 테스트에서 숫자를 바로 넣을 때 쓴다.
    // 줍는 보물 네 종류는 모두 pickupValue 하나로 채운다 (테스트를 단순하게).
    public RewardRules(int pickupValue, int chestMinValue, int chestMaxValue, int relicValue,
        int chestOpenContribution, int relicDeliveryContribution, float chestOpenSeconds)
    {
        oldCoinsValue = pickupValue;
        explorerPouchValue = pickupValue;
        roughGemValue = pickupValue;
        idolFragmentValue = pickupValue;
        this.chestMinValue = chestMinValue;
        this.chestMaxValue = chestMaxValue;
        this.relicValue = relicValue;
        this.chestOpenContribution = chestOpenContribution;
        this.relicDeliveryContribution = relicDeliveryContribution;
        this.chestOpenSeconds = chestOpenSeconds;
    }
}
