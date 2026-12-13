// =============================================================================
// BagLootSlots.cs
// 역할: 가방 창 "보물 자루" 칸에 무엇을 넣을지 정한다. 주운 보물을 한 칸에 하나씩, 종류 번호 순서대로 채운다.
// 붙이는 곳: 붙이지 않는다. InventoryWindow가 창을 다시 그릴 때 부른다. 자동 테스트(BagLootSlotsTests)가 확인한다.
//
// 왜 따로 두나: 칸 수(화면)와 보물 한도(규칙)가 다를 수 있다. 한도가 칸보다 크면 마지막 칸에 "+N"을 붙여야 하는데,
//   이 셈을 화면 코드에 섞으면 테스트를 못 한다 (CLAUDE.md 12번: 판단은 Logic, 화면은 보여 주기만).
// 성능: 받은 배열에 채우기만 하고 새 메모리를 만들지 않는다.
// =============================================================================

public static class BagLootSlots
{
    /// <summary>
    /// slotKinds의 칸마다 보물 종류를 채운다 (빈 칸은 ItemKind.None).
    /// 돌려주는 값: 칸이 모자라 보이지 못한 보물 개수 (마지막 칸에 "+N"으로 보여 줄 수).
    /// </summary>
    public static int Fill(InventoryData data, ItemKind[] slotKinds)
    {
        int slot = 0;
        int hidden = 0;
        // 보물(4~7) 다음에 작은 유물(14~15)을 이어 채운다. 유물도 보물 칸을 차지하지만 팔 수는 없다
        for (int value = ItemKindInfo.FirstLoot; value <= ItemKindInfo.LastRelic; value++)
        {
            if (value > ItemKindInfo.LastLoot && value < ItemKindInfo.FirstRelic)
            {
                value = ItemKindInfo.FirstRelic; // 8~13은 도구라 건너뛴다
            }
            ItemKind kind = (ItemKind)value;
            int count = data.GetCount(kind);
            for (int i = 0; i < count; i++)
            {
                if (slot < slotKinds.Length)
                {
                    slotKinds[slot] = kind;
                    slot++;
                }
                else
                {
                    hidden++;
                }
            }
        }
        for (; slot < slotKinds.Length; slot++)
        {
            slotKinds[slot] = ItemKind.None;
        }
        return hidden;
    }
}
