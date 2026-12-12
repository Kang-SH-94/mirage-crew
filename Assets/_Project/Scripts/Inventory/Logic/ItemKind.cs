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
}

public static class ItemKindInfo
{
    /// <summary>종류 개수 (None 포함). 배열 크기로 쓴다.</summary>
    public const int Count = 4;

    /// <summary>번호가 올바른 종류인지. 네트워크로 받은 값을 믿기 전에 확인한다.</summary>
    public static bool IsValid(int kindValue)
    {
        return kindValue > (int)ItemKind.None && kindValue < Count;
    }
}
