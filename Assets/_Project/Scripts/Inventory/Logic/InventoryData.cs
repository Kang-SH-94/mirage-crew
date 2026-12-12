// =============================================================================
// InventoryData.cs
// 역할: 가방 안의 아이템 개수를 세고, 넣기·빼기가 한도를 넘지 않게 지킨다. 화면이나 Unity와 상관없는 순수 계산이다.
// 붙이는 곳: 붙이지 않는다. PlayerInventory가 하나 들고 있다. 자동 테스트(InventoryDataTests)가 이 규칙을 확인한다.
//
// 칸 구조: 종류마다 칸 하나, 칸에는 개수만 있다 (같은 종류가 여러 칸에 나뉘지 않는다).
//   - 종류가 몇 개 안 되고 서로 다른 일을 해서, 칸을 옮기고 쌓는 조작(귀찮고 복잡함)이 필요 없다.
// 성능: 배열 하나뿐이고 넣고 뺄 때만 계산한다. 메모리를 새로 만들지 않는다.
// =============================================================================
using System;

public class InventoryData
{
    private readonly int[] counts = new int[ItemKindInfo.Count];
    private readonly ItemRules rules;

    /// <summary>개수가 바뀌었을 때 (넣기·빼기·비우기). 화면이 듣는다.</summary>
    public event Action Changed;

    public InventoryData(ItemRules rules)
    {
        this.rules = rules;
    }

    public int GetCount(ItemKind kind)
    {
        return IsKnown(kind) ? counts[(int)kind] : 0;
    }

    public int GetMax(ItemKind kind)
    {
        return rules.GetMaxCount(kind);
    }

    /// <summary>더 들 수 있는 개수.</summary>
    public int GetFreeSpace(ItemKind kind)
    {
        return IsKnown(kind) ? Math.Max(0, rules.GetMaxCount(kind) - counts[(int)kind]) : 0;
    }

    /// <summary>
    /// 아이템을 넣는다. 한도를 넘는 만큼은 못 넣고, 실제로 들어간 개수를 added로 돌려준다.
    /// 하나라도 들어갔으면 true.
    /// </summary>
    public bool TryAdd(ItemKind kind, int amount, out int added)
    {
        added = 0;
        if (!IsKnown(kind) || amount <= 0)
        {
            return false;
        }
        added = Math.Min(amount, GetFreeSpace(kind));
        if (added <= 0)
        {
            added = 0;
            return false;
        }
        counts[(int)kind] += added;
        Changed?.Invoke();
        return true;
    }

    /// <summary>정확히 amount개를 뺀다. 모자라면 아무것도 빼지 않고 false.</summary>
    public bool TryRemove(ItemKind kind, int amount)
    {
        if (!IsKnown(kind) || amount <= 0 || counts[(int)kind] < amount)
        {
            return false;
        }
        counts[(int)kind] -= amount;
        Changed?.Invoke();
        return true;
    }

    /// <summary>모두 비운다 (새 판 시작).</summary>
    public void Clear()
    {
        Array.Clear(counts, 0, counts.Length);
        Changed?.Invoke();
    }

    private static bool IsKnown(ItemKind kind)
    {
        return ItemKindInfo.IsValid((int)kind);
    }
}
