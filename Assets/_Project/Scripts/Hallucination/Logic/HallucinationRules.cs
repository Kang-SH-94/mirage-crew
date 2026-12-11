// =============================================================================
// HallucinationRules.cs
// 역할: 환각 배정에 쓰는 숫자 모음 (확률, 숨길 함정 비율, 가짜 개수).
// 붙이는 곳: 직접 붙이지 않는다. HallucinationAuthority의 Inspector 안에 묶음으로 보인다.
//
// [System.Serializable]: 이 클래스를 다른 컴포넌트 안에 넣으면 Inspector에 칸이 펼쳐져 보이게 해 준다.
// 숫자를 바꾸면 다음 지역(또는 디버그 F8)부터 적용된다.
// =============================================================================
using System;
using UnityEngine;

[Serializable]
public class HallucinationRules
{
    [SerializeField, Range(0f, 1f), Tooltip("이번 지역에서 환각에 걸릴 확률. 0.5 = 50%")]
    private float hallucinationChance = 0.5f;

    [SerializeField, Range(0f, 1f), Tooltip("환각에 걸렸을 때 눈에서 사라지는 진짜 함정의 비율. 0.25 = 4개 중 1개 (안 보여도 밟으면 아프다)")]
    private float hiddenRealTrapRatio = 0.25f;

    [SerializeField, Min(0), Tooltip("환각자에게 보이는 가짜 함정 최소 개수")]
    private int minFakeTraps = 1;

    [SerializeField, Min(0), Tooltip("환각자에게 보이는 가짜 함정 최대 개수")]
    private int maxFakeTraps = 2;

    [SerializeField, Min(0), Tooltip("환각자에게 보이는 가짜 보물 최소 개수")]
    private int minFakeTreasures = 1;

    [SerializeField, Min(0), Tooltip("환각자에게 보이는 가짜 보물 최대 개수")]
    private int maxFakeTreasures = 2;

    public float HallucinationChance => hallucinationChance;
    public float HiddenRealTrapRatio => hiddenRealTrapRatio;
    public int MinFakeTraps => minFakeTraps;
    public int MaxFakeTraps => maxFakeTraps;
    public int MinFakeTreasures => minFakeTreasures;
    public int MaxFakeTreasures => maxFakeTreasures;

    // Unity가 Inspector 값을 채울 때 쓰는 빈 생성자. 위의 기본값이 그대로 들어간다.
    public HallucinationRules()
    {
    }

    // 자동 테스트에서 숫자를 정해서 만들 때 쓴다.
    public HallucinationRules(float hallucinationChance, float hiddenRealTrapRatio,
        int minFakeTraps, int maxFakeTraps, int minFakeTreasures, int maxFakeTreasures)
    {
        this.hallucinationChance = hallucinationChance;
        this.hiddenRealTrapRatio = hiddenRealTrapRatio;
        this.minFakeTraps = minFakeTraps;
        this.maxFakeTraps = maxFakeTraps;
        this.minFakeTreasures = minFakeTreasures;
        this.maxFakeTreasures = maxFakeTreasures;
    }
}
