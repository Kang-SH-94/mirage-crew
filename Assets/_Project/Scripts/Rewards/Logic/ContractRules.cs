// =============================================================================
// ContractRules.cs
// 역할: 비밀 의뢰의 숫자 모음 (의뢰마다 목표 개수, 성공하면 받는 기여도, 엇갈리는 의뢰가 섞일 확률).
// 붙이는 곳: 직접 붙이지 않는다. ContractAuthority의 Inspector 안에 묶음으로 보인다.
// =============================================================================
using System;
using UnityEngine;

[Serializable]
public class ContractRules
{
    [SerializeField, Min(1), Tooltip("상자 열기 의뢰: 몇 개")]
    private int openChestsTarget = 2;

    [SerializeField, Min(1), Tooltip("유물 운반 의뢰: 몇 개를 야영지까지")]
    private int deliverRelicsTarget = 1;

    [SerializeField, Min(1), Tooltip("원석 줍기 의뢰: 몇 개")]
    private int collectGemsTarget = 2;

    [SerializeField, Min(1), Tooltip("우상 조각 줍기 의뢰: 몇 개")]
    private int collectIdolFragmentsTarget = 2;

    [SerializeField, Min(1), Tooltip("보물 팔기 의뢰: 야영지에서 몇 개")]
    private int sellLootTarget = 4;

    [SerializeField, Min(1), Tooltip("골드 지키기 의뢰: 탈출할 때 이 골드 이상")]
    private int keepGoldTarget = 150;

    [SerializeField, Min(1), Tooltip("위 목표를 그대로 쓰는 최대 인원. 사람이 이보다 많으면 한 사람 몫이 줄어드는 만큼 목표도 낮춘다")]
    private int fullTargetCrewSize = 3;

    [SerializeField, Min(0), Tooltip("의뢰에 성공하면 판 끝에 더해 주는 기여도. 순위는 기여도가 먼저라 꽤 크다 (상자 하나 = 10)")]
    private int successContribution = 40;

    [SerializeField, Range(0f, 1f), Tooltip("팀과 이해가 엇갈리는 의뢰(골드 1등, 골드 지키기)가 나올 확률. 기획서: '가끔'")]
    private float conflictChance = 0.25f;

    public int SuccessContribution => successContribution;
    public float ConflictChance => conflictChance;

    public ContractRules()
    {
    }

    // 자동 테스트용
    public ContractRules(int openChestsTarget, int deliverRelicsTarget, int collectGemsTarget, int collectIdolFragmentsTarget,
        int sellLootTarget, int keepGoldTarget, int successContribution, float conflictChance)
    {
        this.openChestsTarget = openChestsTarget;
        this.deliverRelicsTarget = deliverRelicsTarget;
        this.collectGemsTarget = collectGemsTarget;
        this.collectIdolFragmentsTarget = collectIdolFragmentsTarget;
        this.sellLootTarget = sellLootTarget;
        this.keepGoldTarget = keepGoldTarget;
        this.successContribution = successContribution;
        this.conflictChance = conflictChance;
    }

    // 골드 목표는 이 단위로 끊는다 ("골드 56 이상"보다 "골드 50 이상"이 외우기 쉽다)
    private const int GoldStep = 10;

    /// <summary>
    /// 인원에 맞춘 목표. 보물 수는 몇 명이 하든 같아서, 사람이 늘면 한 사람 몫이 줄어든다.
    /// 그대로 두면 8명일 때 골드 150 지키기를 100명 중 3명만 이뤘다 (EconomySimulationTests).
    /// 정수 나눗셈이라 소수점 아래는 버린다 (쉬운 쪽으로). 0이 되지는 않는다.
    /// </summary>
    public int TargetFor(ContractKind kind, int crewSize)
    {
        int full = TargetFor(kind);
        if (full <= 0 || crewSize <= fullTargetCrewSize)
        {
            return full;
        }
        int scaled = full * fullTargetCrewSize / crewSize;
        if (kind == ContractKind.KeepGold)
        {
            return Math.Max(GoldStep, scaled / GoldStep * GoldStep);
        }
        return Math.Max(1, scaled);
    }

    /// <summary>의뢰 종류별 목표 숫자 (인원을 따지지 않은 원래 값). 골드 1등은 목표 숫자가 없어서 0.</summary>
    public int TargetFor(ContractKind kind)
    {
        switch (kind)
        {
            case ContractKind.OpenChests: return openChestsTarget;
            case ContractKind.DeliverRelics: return deliverRelicsTarget;
            case ContractKind.CollectGems: return collectGemsTarget;
            case ContractKind.CollectIdolFragments: return collectIdolFragmentsTarget;
            case ContractKind.SellLoot: return sellLootTarget;
            case ContractKind.KeepGold: return keepGoldTarget;
            default: return 0;
        }
    }
}
