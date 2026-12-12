// =============================================================================
// LootKind.cs
// 역할: 땅에서 줍는 보물의 종류. 종류마다 모양과 금액이 다르다.
// 붙이는 곳: 붙이지 않는다. 맵 빌더(모양), RewardRules(금액)가 이 값을 본다.
//
// 금액 순서 (싼 것 → 비싼 것): 옛 동전 < 탐험가 주머니 < 원석 < 금빛 우상 조각
// =============================================================================
public enum LootKind
{
    OldCoins = 0,       // 흙더미에 반쯤 묻힌 옛 동전 몇 닢
    ExplorerPouch = 1,  // 먼저 왔던 탐험가가 떨어뜨린 가죽 주머니 (부러진 지팡이 옆)
    RoughGem = 2,       // 바위 틈에 박힌 원석
    IdolFragment = 3,   // 땅에 반쯤 묻힌 금빛 우상 조각
}

// LootKind(땅에 놓인 보물)와 ItemKind(가방 속 보물)를 서로 바꿔 주는 도우미.
// 두 종류의 번호 순서를 같게 맞춰 두어서, 시작 번호만큼 더하고 빼면 된다.
public static class LootKindInfo
{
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
