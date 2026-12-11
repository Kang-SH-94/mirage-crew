// =============================================================================
// RewardRules.cs
// 역할: 보상에 쓰는 숫자 모음 (보석 값, 상자 금액 범위, 유물 값, 행동별 기여도, 상자 여는 시간).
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
    [SerializeField, Min(0), Tooltip("떠 있는 보석 하나를 주웠을 때 얻는 돈")]
    private int pickupValue = 10;

    [SerializeField, Min(0), Tooltip("상자 안 금액의 최솟값")]
    private int chestMinValue = 25;

    [SerializeField, Min(0), Tooltip("상자 안 금액의 최댓값. 상자마다 최솟값~최댓값 사이에서 무작위로 정해진다")]
    private int chestMaxValue = 70;

    [SerializeField, Min(0), Tooltip("무거운 유물을 캠프에 내려놓았을 때 나른 사람이 받는 돈")]
    private int relicValue = 60;

    [Header("기여도 (행동 점수)")]
    [SerializeField, Min(0), Tooltip("상자를 끝까지 열었을 때 얻는 기여도. 무방비로 버틴 위험의 대가")]
    private int chestOpenContribution = 10;

    [SerializeField, Min(0), Tooltip("유물을 캠프까지 날랐을 때 얻는 기여도. 느리고 위험한 일이라 크게")]
    private int relicDeliveryContribution = 30;

    [Header("시간")]
    [SerializeField, Min(0.1f), Tooltip("상자를 열 때 E를 누르고 있어야 하는 시간 (초). 그동안은 무방비다")]
    private float chestOpenSeconds = 2.5f;

    public int PickupValue => pickupValue;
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
    public RewardRules(int pickupValue, int chestMinValue, int chestMaxValue, int relicValue,
        int chestOpenContribution, int relicDeliveryContribution, float chestOpenSeconds)
    {
        this.pickupValue = pickupValue;
        this.chestMinValue = chestMinValue;
        this.chestMaxValue = chestMaxValue;
        this.relicValue = relicValue;
        this.chestOpenContribution = chestOpenContribution;
        this.relicDeliveryContribution = relicDeliveryContribution;
        this.chestOpenSeconds = chestOpenSeconds;
    }
}
