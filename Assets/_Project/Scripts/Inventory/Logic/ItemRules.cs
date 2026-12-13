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
    private readonly int maxBandages;
    private readonly int maxOilCans;
    private readonly int maxFlares;
    private readonly int maxMarkers;
    private readonly int maxPowders;
    private readonly int maxGloves;

    // 보물은 종류와 상관없이 "합쳐서" 이만큼만 들 수 있다 (무엇을 들고 갈지 고르는 재미).
    private readonly int lootCapacity;

    public ItemRules(int maxLanternOil, int maxStones, int maxWoodPieces, int lootCapacity = 6, int maxBandages = 2, int maxOilCans = 1,
        int maxFlares = 2, int maxMarkers = 2, int maxPowders = 1, int maxGloves = 2)
    {
        this.maxGloves = maxGloves < 0 ? 0 : maxGloves;
        this.maxFlares = maxFlares < 0 ? 0 : maxFlares;
        this.maxMarkers = maxMarkers < 0 ? 0 : maxMarkers;
        this.maxPowders = maxPowders < 0 ? 0 : maxPowders;
        this.maxBandages = maxBandages < 0 ? 0 : maxBandages;
        this.maxOilCans = maxOilCans < 0 ? 0 : maxOilCans;
        this.lootCapacity = lootCapacity < 0 ? 0 : lootCapacity;
        this.maxLanternOil = maxLanternOil < 0 ? 0 : maxLanternOil;
        this.maxStones = maxStones < 0 ? 0 : maxStones;
        this.maxWoodPieces = maxWoodPieces < 0 ? 0 : maxWoodPieces;
    }

    /// <summary>처음 값: 기름 2, 돌 3 (몬스터 규칙과 같다), 나무 조각 4, 보물 합쳐서 6.</summary>
    public static ItemRules CreateDefault()
    {
        return new ItemRules(2, 3, 4, 6);
    }

    /// <summary>보물을 종류 상관없이 합쳐서 들 수 있는 최대 개수.</summary>
    public int LootCapacity => lootCapacity;

    /// <summary>이 종류를 한 번에 들 수 있는 최대 개수. 모르는 종류는 0.</summary>
    public int GetMaxCount(ItemKind kind)
    {
        switch (kind)
        {
            case ItemKind.LanternOil: return maxLanternOil;
            case ItemKind.Stone: return maxStones;
            case ItemKind.WoodPiece: return maxWoodPieces;
            case ItemKind.Bandage: return maxBandages;
            case ItemKind.OilCan: return maxOilCans;
            case ItemKind.Flare: return maxFlares;
            case ItemKind.ForgedMarker: return maxMarkers;
            case ItemKind.TruthPowder: return maxPowders;
            case ItemKind.PickpocketGloves: return maxGloves;
            default: return ItemKindInfo.UsesLootSlot(kind) ? lootCapacity : 0; // 보물·작은 유물: 한 종류가 전부 차지할 수도 있다
        }
    }
}
