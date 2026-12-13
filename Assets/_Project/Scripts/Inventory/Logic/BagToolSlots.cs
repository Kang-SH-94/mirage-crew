// =============================================================================
// BagToolSlots.cs
// 역할: 가방 창 "도구 주머니" 칸에 무엇을 넣을지 정한다. 가진 도구만, 정해 둔 순서대로 앞 칸부터 채운다.
//       가지고 있지 않은 도구는 칸에 나오지 않는다 (2026-12-13 사용자 요청: "없는 도구는 표시 안 되게").
// 붙이는 곳: 붙이지 않는다. InventoryWindow가 창을 다시 그릴 때 부른다. 자동 테스트(BagToolSlotsTests)가 확인한다.
// 성능: 받은 배열에 채우기만 하고 새 메모리를 만들지 않는다.
// =============================================================================

public static class BagToolSlots
{
    /// <summary>
    /// order 순서대로 보면서 1개 이상 가진 도구만 slotKinds 앞 칸부터 넣는다. 남은 칸은 ItemKind.None(빈 주머니).
    /// 돌려주는 값: 채운 칸 수.
    /// </summary>
    public static int Fill(InventoryData data, ItemKind[] order, ItemKind[] slotKinds)
    {
        int slot = 0;
        for (int i = 0; i < order.Length && slot < slotKinds.Length; i++)
        {
            if (data.GetCount(order[i]) > 0)
            {
                slotKinds[slot] = order[i];
                slot++;
            }
        }
        int filled = slot;
        for (; slot < slotKinds.Length; slot++)
        {
            slotKinds[slot] = ItemKind.None;
        }
        return filled;
    }
}
