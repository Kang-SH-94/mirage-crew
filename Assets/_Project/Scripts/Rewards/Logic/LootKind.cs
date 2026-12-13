// =============================================================================
// LootKind.cs
// 역할: 땅에서 줍는 보물의 종류. 종류마다 모양과 금액이 다르다.
// 붙이는 곳: 붙이지 않는다. 맵 빌더(모양), RewardRules(금액)가 이 값을 본다.
//
// 금액 순서 (싼 것 → 비싼 것): 옛 동전 < 탐험가 주머니 < 원석 < 금빛 우상 조각
// =============================================================================
public enum LootKind
{
    OldCoins = 0,       // 죽은 모험가의 무너진 배낭에서 쏟아진 옛 동전 (유품 A)
    ExplorerPouch = 1,  // 먼저 왔다가 죽은 탐험가의 흩어진 짐 사이 모래에 묻힌 가죽 주머니 (유품 B)
    RoughGem = 2,       // 땅 위에 놓인 원석 결정 다발
    IdolFragment = 3,   // 땅에 반쯤 묻힌 금빛 우상 조각
}

// LootKind(땅에 놓인 보물)와 ItemKind(가방 속 보물)를 서로 바꿔 주는 도우미.
// 두 종류의 번호 순서를 같게 맞춰 두어서, 시작 번호만큼 더하고 빼면 된다.
public static class LootKindInfo
{
    /// <summary>
    /// 줍는 순간 바로 골드가 되는 종류인지 (옛 동전, 탐험가 주머니: "떨어진 돈").
    /// 아니면(원석, 우상 조각) "보물"이라 가방에 넣고 야영지 상자에서 팔아야 골드가 된다.
    /// </summary>
    public static bool PaysGoldImmediately(LootKind kind)
    {
        return kind == LootKind.OldCoins || kind == LootKind.ExplorerPouch;
    }

    public static ItemKind ToItemKind(LootKind kind)
    {
        return (ItemKind)((int)kind + ItemKindInfo.FirstLoot);
    }

    public static bool TryFromItemKind(ItemKind item, out LootKind kind)
    {
        kind = LootKind.OldCoins;
        if (!ItemKindInfo.IsLoot(item))
        {
            return false;
        }
        kind = (LootKind)((int)item - ItemKindInfo.FirstLoot);
        return true;
    }
}
