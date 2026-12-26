// =============================================================================
// ItemKind.cs
// 역할: 가방에 넣을 수 있는 아이템 종류의 이름표. 번호는 네트워크로 보낼 때도 그대로 쓴다 (byte).
// 붙이는 곳: 붙이지 않는다. 가방(InventoryData), 보급 상자 값(RewardRules), 화면이 같이 쓴다.
//
// 돈(골드)은 아이템이 아니다. 돈은 서버 장부(RewardLedger)의 "주머니"가 따로 들고 있다 (남에게 비공개).
// 새 아이템을 만들 때는 맨 뒤에 번호를 추가한다. 중간에 끼워 넣으면 번호가 밀려 저장·통신이 어긋난다.
// =============================================================================

public enum ItemKind
{
    None = 0,
    LanternOil = 1,   // 랜턴 기름: 쓰면 랜턴 연료가 찬다
    Stone = 2,        // 던질 돌: 몬스터를 쫓거나 유인한다 (던지기는 몬스터 기능과 합쳐질 때 이 가방과 이어진다)
    WoodPiece = 3,    // 나무 조각: 모닥불에 넣으면 불이 세져서 쉬는 동안 체력이 더 빨리 찬다

    // ---- 보물 (4~7): 줍으면 가방에 들어가고, 야영지 보급·매입 상자에서 팔아야 골드가 된다 ----
    // 번호 순서는 LootKind(옛 동전, 주머니, 원석, 우상 조각)와 같다. LootKindInfo가 서로 바꿔 준다.
    OldCoins = 4,        // 옛 동전
    ExplorerPouch = 5,   // 탐험가 주머니
    RoughGem = 6,        // 원석
    IdolFragment = 7,    // 금빛 우상 조각

    // ---- 도구 (8~): 쓰면 바로 효과가 나는 것. 보물 번호(4~7) 뒤에 이어 붙인다 ----
    Bandage = 8,         // 붕대: 쓰면 체력이 찬다 (H 키)
    OilCan = 9,          // 큰 기름통: 쓰면 랜턴 연료가 가득 찬다 (기름 한 병은 일부만 채운다)

    // ---- 심리전 도구 (10~): 게임의 본질(속이기·확인)을 위한 것. 쓴 사람은 남에게 드러나지 않는다 ----
    Flare = 10,          // 신호탄: 겨냥한 곳에 모두가 보는 신호 기둥을 세운다. 누가 쐈는지는 아무도 모른다 (진짜 구조 신호일 수도, 유인일 수도)
    ForgedMarker = 11,   // 위조 표식: 발치에 길표식 화살을 세운다. 누가 세웠는지 모른다 (믿고 따라갈지는 각자 판단)
    TruthPowder = 12,    // 진실의 가루: 지금 내가 환각 중인지 서버에 한 번 물어본다. 답은 나에게만 온다
    PickpocketGloves = 13, // 소매치기 장갑: 있으면 동료 등 뒤에서 배낭을 몰래 뒤질 수 있다. 한 번 뒤지면 하나 닳는다 (누가 샀는지 모른다)

    // ---- 작은 유물 (14~15): 가방에 넣어 다닐 수 있는 유물. 야영지에서 꺼내 바치면 길잡이·속삭임 보상이 된다 (팔 수는 없다) ----
    // 큰 유물(석판, 우상 머리)은 가방에 안 들어가서 여기 없다. 어떤 유물이 작은지는 RelicSizeInfo가 정한다.
    RelicMask = 14,      // 금이 간 가면 조각
    RelicStarDisc = 15,  // 별자리 원반
}

public static class ItemKindInfo
{
    /// <summary>종류 개수 (None 포함). 배열 크기로 쓴다.</summary>
    public const int Count = 16;

    /// <summary>보물 종류 번호의 시작과 끝 (ItemKind.OldCoins ~ ItemKind.IdolFragment).</summary>
    public const int FirstLoot = 4;
    public const int LastLoot = 7;

    /// <summary>팔아서 골드로 바꾸는 "보물" 종류인지.</summary>
    public static bool IsLoot(ItemKind kind)
    {
        int value = (int)kind;
        return value >= FirstLoot && value <= LastLoot;
    }

    /// <summary>작은 유물 종류 번호의 시작과 끝 (ItemKind.RelicMask ~ ItemKind.RelicStarDisc).</summary>
    public const int FirstRelic = 14;
    public const int LastRelic = 15;

    /// <summary>가방에 든 작은 유물인지. 보물 칸(보물 가방)을 같이 쓰지만 팔 수는 없다.</summary>
    public static bool IsRelic(ItemKind kind)
    {
        int value = (int)kind;
        return value >= FirstRelic && value <= LastRelic;
    }

    /// <summary>보물 칸(보물 가방)을 차지하는 종류인지: 보물 + 작은 유물.</summary>
    public static bool UsesLootSlot(ItemKind kind)
    {
        return IsLoot(kind) || IsRelic(kind);
    }

    /// <summary>번호가 올바른 종류인지. 네트워크로 받은 값을 믿기 전에 확인한다.</summary>
    public static bool IsValid(int kindValue)
    {
        return kindValue > (int)ItemKind.None && kindValue < Count;
    }
}
