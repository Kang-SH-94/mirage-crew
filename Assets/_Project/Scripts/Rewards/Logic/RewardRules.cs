// =============================================================================
// RewardRules.cs
// 역할: 보상에 쓰는 숫자 모음 (보석 값, 상자 금액 범위, 유물 값, 상자 여는 시간).
// 붙이는 곳: 직접 붙이지 않는다. RewardAuthority의 Inspector 안에 묶음으로 보인다.
//
// 이 숫자들은 "서버만" 쓴다. 특히 상자 금액은 화면 쪽 코드가 알면 안 된다 (CLAUDE.md 7번).
// =============================================================================
using System;
using UnityEngine;

[Serializable]
public class RewardRules
{
    [SerializeField, Min(0), Tooltip("떠 있는 보석 하나를 주웠을 때 얻는 돈. 주운 사람의 주머니(비공개 잔액)로 들어간다")]
    private int pickupValue = 10;

    [SerializeField, Min(0), Tooltip("상자 안 금액의 최솟값")]
    private int chestMinValue = 25;

    [SerializeField, Min(0), Tooltip("상자 안 금액의 최댓값. 상자마다 최솟값~최댓값 사이에서 무작위로 정해진다")]
    private int chestMaxValue = 70;

    [SerializeField, Min(0), Tooltip("무거운 유물을 캠프에 내려놓았을 때 팀 금고에 들어가는 돈")]
    private int relicValue = 60;

    [SerializeField, Min(0.1f), Tooltip("상자를 열 때 E를 누르고 있어야 하는 시간 (초). 그동안은 무방비다")]
    private float chestOpenSeconds = 2.5f;

    public int PickupValue => pickupValue;
    public int ChestMinValue => chestMinValue;
    public int ChestMaxValue => chestMaxValue;
    public int RelicValue => relicValue;
    public float ChestOpenSeconds => chestOpenSeconds;

    // Unity가 Inspector 값을 채울 때 쓰는 빈 생성자. 위의 기본값이 그대로 들어간다.
    public RewardRules()
    {
    }

    // 자동 테스트에서 숫자를 바로 넣을 때 쓴다.
    public RewardRules(int pickupValue, int chestMinValue, int chestMaxValue, int relicValue, float chestOpenSeconds)
    {
        this.pickupValue = pickupValue;
        this.chestMinValue = chestMinValue;
        this.chestMaxValue = chestMaxValue;
        this.relicValue = relicValue;
        this.chestOpenSeconds = chestOpenSeconds;
    }
}
