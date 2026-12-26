// =============================================================================
// HotbarToolSlots.cs
// 역할: 아래 손 칸 2~5번(도구 칸)에 무엇을 넣을지 정한다. 가진 도구만, 정해 둔 순서대로 2번 칸부터 채운다. 1번 칸은 던지는 돌 고정이다.
//       자동 테스트(HotbarToolSlotsTests)가 확인한다.
// 붙이는 곳: 붙이지 않는다. HotbarView(칸 그림)와 ItemUser(숫자 키로 쓰기)가 부른다.
//
// 왜 (2026-12-13 사용자 요청: "인벤토리에 5번까지 사용칸을 만들어줘"): 가방 도구 주머니와 같은 규칙(가진 것만 앞 칸부터)이라
//   가방 창과 칸 순서가 어긋나지 않는다. 도구는 원래 키(F, H, G, T, V)로도 쓸 수 있고, 숫자 키는 같은 도구를 한 번 더 쓰는 길이다.
// 성능: 받은 배열에 채우기만 하고 새 메모리를 만들지 않는다.
// =============================================================================
public static class HotbarToolSlots
{
    /// <summary>도구 칸(2~5번) 개수.</summary>
    public const int ToolSlotCount = 4;

    /// <summary>칸에 넣는 순서 (가방 창의 빠른 키 도구 순서와 같다). 새 도구는 끝에만 더한다.</summary>
    public static readonly ItemKind[] Order =
    {
        ItemKind.LanternOil, ItemKind.Bandage, ItemKind.Flare, ItemKind.ForgedMarker, ItemKind.TruthPowder,
    };

    /// <summary>slotKinds(길이 ToolSlotCount)를 채운다. 못 채운 칸은 ItemKind.None. 채운 칸 수를 돌려준다.</summary>
    public static int Fill(InventoryData data, ItemKind[] slotKinds)
    {
        return BagToolSlots.Fill(data, Order, slotKinds);
    }
}
