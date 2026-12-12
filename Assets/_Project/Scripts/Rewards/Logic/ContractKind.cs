// =============================================================================
// ContractKind.cs
// 역할: 비밀 의뢰의 종류와, 의뢰 진행에 쓰는 "무슨 일이 있었나" 종류.
// 붙이는 곳: 어디에도 붙이지 않는다. ContractBook(계산)과 ContractAuthority(서버 역할)가 쓴다.
//
// 번호는 네트워크와 번역표 키(contract.kind.N)에 그대로 쓰니 바꾸지 않는다. 새 의뢰는 끝에 붙인다.
// =============================================================================
public enum ContractKind : byte
{
    None = 0,
    // ---- 팀에 해가 없는 의뢰 ----
    OpenChests = 1,          // 상자 N개 열기
    DeliverRelics = 2,       // 유물 N개를 야영지까지 운반
    CollectGems = 3,         // 원석 N개 줍기
    CollectIdolFragments = 4,// 우상 조각 N개 줍기
    SellLoot = 5,            // 야영지에서 보물 N개 팔기
    // ---- 팀과 이해가 엇갈리는 의뢰 (가끔 섞여서 은근한 견제가 생긴다) ----
    EndRichest = 6,          // 탈출할 때 골드 1등 (남보다 많이 챙겨야 한다)
    KeepGold = 7,            // 골드 N 이상 지닌 채 탈출 (보급품에 돈을 덜 쓰게 된다)
}

/// <summary>의뢰 진행에 반영되는 일. 보상 서버 역할(RewardAuthority)이 판정을 마친 뒤 알린다.</summary>
public enum ContractEvent : byte
{
    ChestOpened = 0,
    RelicDelivered = 1,
    GemPicked = 2,
    IdolFragmentPicked = 3,
    LootSold = 4,
}

public static class ContractKindInfo
{
    /// <summary>탈출할 때 잔액으로 판정하는 의뢰인지 (진행 칸 수가 없다)</summary>
    public static bool IsJudgedAtEnd(ContractKind kind) => kind == ContractKind.EndRichest || kind == ContractKind.KeepGold;

    /// <summary>팀과 이해가 엇갈리는 의뢰인지</summary>
    public static bool ConflictsWithTeam(ContractKind kind) => kind == ContractKind.EndRichest || kind == ContractKind.KeepGold;

    /// <summary>이 일이 이 의뢰의 진행이 되는지</summary>
    public static bool Counts(ContractKind kind, ContractEvent happened)
    {
        switch (kind)
        {
            case ContractKind.OpenChests: return happened == ContractEvent.ChestOpened;
            case ContractKind.DeliverRelics: return happened == ContractEvent.RelicDelivered;
            case ContractKind.CollectGems: return happened == ContractEvent.GemPicked;
            case ContractKind.CollectIdolFragments: return happened == ContractEvent.IdolFragmentPicked;
            case ContractKind.SellLoot: return happened == ContractEvent.LootSold;
            default: return false;
        }
    }
}
