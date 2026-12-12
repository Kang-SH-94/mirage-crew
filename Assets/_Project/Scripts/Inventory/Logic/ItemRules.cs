// =============================================================================
// ItemRules.cs
// 역할: 아이템 종류마다 "한 번에 몇 개까지 들 수 있는지" 한도를 정한다.
// 붙이는 곳: 붙이지 않는다. PlayerInventory가 Inspector 숫자로 만들어 가방(InventoryData)에 넘긴다.
//
// 한도를 두는 이유: 돈으로 기름과 돌을 무한정 사 두면 "준비 없이 들어가면 위험하다"는 긴장이 사라진다.
// 한도는 가방이 작은 느낌(원정대 배낭)과도 맞는다.
// =============================================================================

public class ItemRules
{
    private readonly int maxLanternOil;
    private readonly int maxStones;
    private readonly int maxWoodPieces;

    public ItemRules(int maxLanternOil, int maxStones, int maxWoodPieces)
    {
        this.maxLanternOil = maxLanternOil < 0 ? 0 : maxLanternOil;
        this.maxStones = maxStones < 0 ? 0 : maxStones;
        this.maxWoodPieces = maxWoodPieces < 0 ? 0 : maxWoodPieces;
    }

    /// <summary>처음 값: 기름 2, 돌 3 (몬스터 규칙과 같다), 나무 조각 4.</summary>
    public static ItemRules CreateDefault()
    {
        return new ItemRules(2, 3, 4);
    }

    /// <summary>이 종류를 한 번에 들 수 있는 최대 개수. 모르는 종류는 0.</summary>
    public int GetMaxCount(ItemKind kind)
    {
        switch (kind)
        {
            case ItemKind.LanternOil: return maxLanternOil;
            case ItemKind.Stone: return maxStones;
            case ItemKind.WoodPiece: return maxWoodPieces;
            default: return 0;
        }
    }
}
