// =============================================================================
// RelicSizeInfo.cs
// 역할: 유물 네 종류 중 어느 것이 "작아서 가방에 들어가는지", 어느 것이 "커서 두 팔로 안고 가야 하는지"를 정하고,
//       종류마다 맵에서 보이는 크기를 정한다. 작은 유물은 가방 아이템(ItemKind)으로 바뀐다.
// 붙이는 곳: 붙이지 않는다. HeavyRelic(줍기·안내 글자), 맵 빌더(크기), ItemUser(꺼내 바치기)가 읽는다.
//
// 왜 한 곳에 모으나: "작다/크다"가 코드 여기저기에 흩어지면 고칠 때 서로 어긋난다 (줍는 동작은 가방인데 안내는 들기 등).
//   Unity 없이 자동 테스트(RelicSizeInfoTests)로 "작은 것은 가방 아이템이 있고 큰 것은 없다"를 확인한다.
// 정한 기준 (2026-12-13): 얼굴 판·원반처럼 한 팔에 쥐어지는 것 = 작다. 석비와 우상 머리는 안고 가야 한다.
// =============================================================================
public static class RelicSizeInfo
{
    /// <summary>가방에 넣을 수 있는 작은 유물인지. false면 두 팔로 안고 가야 하는 큰 유물이다.</summary>
    public static bool IsSmall(RelicKind kind)
    {
        return kind == RelicKind.CrackedMask || kind == RelicKind.StarDisc;
    }

    /// <summary>
    /// 맵에 놓인 유물을 원래 모양의 몇 배로 만들지 (맵 빌더가 쓴다).
    /// 작은 것은 더 작게, 큰 것은 더 크게 해서 멀리서도 "가방에 들어가는 것 / 안고 가는 것"이 한눈에 구분되게 한다.
    /// 원래 크기는 모두 높이 약 0.5m였다.
    /// </summary>
    public static float GetWorldScale(RelicKind kind)
    {
        switch (kind)
        {
            case RelicKind.CrackedMask: return 0.75f;     // 한 팔에 쥐는 얼굴 판
            case RelicKind.StarDisc: return 0.8f;         // 손바닥 둘레의 천문 고리
            case RelicKind.InscribedTablet: return 1.25f; // 가슴께까지 오는 석비
            default: return 1.3f;                         // 우상 머리: 가장 크고 무겁다 (더 키우면 안았을 때 시야를 가린다)
        }
    }

    /// <summary>작은 유물이 가방에서 쓰는 아이템 종류. 큰 유물은 가방에 안 들어가므로 false.</summary>
    public static bool TryGetItemKind(RelicKind kind, out ItemKind item)
    {
        switch (kind)
        {
            case RelicKind.CrackedMask: item = ItemKind.RelicMask; return true;
            case RelicKind.StarDisc: item = ItemKind.RelicStarDisc; return true;
            default: item = ItemKind.None; return false;
        }
    }

    /// <summary>가방 아이템에서 유물 종류를 거꾸로 찾는다. 작은 유물 아이템이 아니면 false.</summary>
    public static bool TryGetRelicKind(ItemKind item, out RelicKind kind)
    {
        switch (item)
        {
            case ItemKind.RelicMask: kind = RelicKind.CrackedMask; return true;
            case ItemKind.RelicStarDisc: kind = RelicKind.StarDisc; return true;
            default: kind = RelicKind.CrackedMask; return false;
        }
    }
}
