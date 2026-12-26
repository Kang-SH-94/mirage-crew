// =============================================================================
// ContractSupply.cs
// 역할: "지금 맵에 남아 있는 것"의 개수 묶음. 비밀 의뢰를 나눠 줄 때 이룰 수 없는 의뢰를 거르고 목표를 맵에 맞춘다.
// 붙이는 곳: 어디에도 붙이지 않는다. RewardLedger가 세고, ContractBook.Assign이 읽는다.
//
// 왜 필요한가: 넓은 지역 맵에는 우상 조각이 없거나 하나뿐인데도 "우상 조각 2개 줍기"가 나올 수 있었다.
//   받은 사람은 이유도 모른 채 반드시 실패하고, 기여도 40점(상자 네 개 몫)을 잃는다.
// 숨겨진 정보다: 이 숫자는 서버만 쓰고 참가자에게 보내지 않는다.
// =============================================================================
using System;

// struct(구조체): 숫자 몇 개를 한 묶음으로 넘기는 가벼운 상자. class와 달리 만들 때 쓰레기 메모리가 생기지 않는다.
public readonly struct ContractSupply
{
    // 목표를 채우고도 맵에 남아 있어야 하는 여유. 1이면 남이 하나를 먼저 가져가도 아직 이룰 수 있다.
    private const int SpareNeeded = 1;

    public readonly int Chests;
    public readonly int Relics;
    public readonly int Gems;
    public readonly int IdolFragments;

    public ContractSupply(int chests, int relics, int gems, int idolFragments)
    {
        Chests = chests;
        Relics = relics;
        Gems = gems;
        IdolFragments = idolFragments;
    }

    /// <summary>
    /// 이 의뢰의 목표를 맵에 맞춘 숫자. 넉넉하면 원래 목표 그대로, 빠듯하면 줄인다.
    /// 0이면 이 맵에서는 줄 수 없는 의뢰다 (판 끝 잔액으로 판정하는 의뢰는 맵과 상관없어 원래 목표를 돌려준다).
    /// </summary>
    public int FitTarget(ContractKind kind, int wantedTarget)
    {
        if (ContractKindInfo.IsJudgedAtEnd(kind))
        {
            return wantedTarget;
        }
        return Math.Max(0, Math.Min(wantedTarget, CountFor(kind) - SpareNeeded));
    }

    /// <summary>이 의뢰를 줄 수 있는지</summary>
    public bool CanOffer(ContractKind kind, int wantedTarget)
    {
        return ContractKindInfo.IsJudgedAtEnd(kind) || FitTarget(kind, wantedTarget) > 0;
    }

    private int CountFor(ContractKind kind)
    {
        switch (kind)
        {
            case ContractKind.OpenChests: return Chests;
            case ContractKind.DeliverRelics: return Relics;
            case ContractKind.CollectGems: return Gems;
            case ContractKind.CollectIdolFragments: return IdolFragments;
            case ContractKind.SellLoot: return Gems + IdolFragments; // 동전·주머니는 줍는 순간 돈이 되어 팔 수 없다
            default: return 0;
        }
    }
}
