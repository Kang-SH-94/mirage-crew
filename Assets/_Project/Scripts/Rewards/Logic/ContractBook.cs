// =============================================================================
// ContractBook.cs
// 역할: 비밀 의뢰 장부. 사람(장부 칸)마다 어떤 의뢰를 받았는지, 얼마나 했는지 적고, 판 끝에 성공인지 판정한다.
// 붙이는 곳: 어디에도 붙이지 않는다. ContractAuthority(서버 역할)만 들고 있다.
//
// 숨겨진 정보다 (CLAUDE.md 7번): 이 장부는 혼자 하기·방장 PC에만 있다. 참가자 PC에는 "내 의뢰와 내 진행"만 간다.
// 남의 의뢰는 판이 끝날 때 결과 화면에서 처음 공개된다.
//
// 자동 테스트: Tests/EditMode/ContractBookTests.cs
// 의뢰를 나눠 줄 때만 Random을 만든다 (판에 몇 번 없는 일). 진행 기록은 새 메모리를 만들지 않는다.
// =============================================================================
using System;

public class ContractBook
{
    // 팀에 해가 없는 의뢰들과 엇갈리는 의뢰들. 나눠 줄 때 이 안에서 고른다.
    private static readonly ContractKind[] HarmlessKinds =
    {
        ContractKind.OpenChests, ContractKind.DeliverRelics, ContractKind.CollectGems,
        ContractKind.CollectIdolFragments, ContractKind.SellLoot,
    };
    private static readonly ContractKind[] ConflictKinds = { ContractKind.EndRichest, ContractKind.KeepGold };

    private readonly ContractRules rules;
    private readonly ContractKind[] kindBySlot;
    private readonly int[] targetBySlot;
    private readonly int[] progressBySlot;

    public ContractBook(int slotCount, ContractRules rules)
    {
        this.rules = rules;
        kindBySlot = new ContractKind[slotCount];
        targetBySlot = new int[slotCount];
        progressBySlot = new int[slotCount];
    }

    public int SlotCount => kindBySlot.Length;
    public ContractKind GetKind(int slot) => IsValid(slot) ? kindBySlot[slot] : ContractKind.None;
    public int GetTarget(int slot) => IsValid(slot) ? targetBySlot[slot] : 0;
    public int GetProgress(int slot) => IsValid(slot) ? progressBySlot[slot] : 0;
    public bool HasContract(int slot) => GetKind(slot) != ContractKind.None;

    /// <summary>
    /// 이 칸에 새 의뢰를 준다. 이미 있으면 그대로 둔다 (방장이 방을 만든 뒤 사람이 늘어도 의뢰가 바뀌지 않게).
    /// activeSlots: 지금 방에 있는 칸. 남이 이미 받은 종류는 되도록 피해서 서로 겹치지 않게 한다.
    /// supply: 지금 맵에 남은 것. 이 맵에서 이룰 수 없는 종류는 고르지 않고, 빠듯하면 목표를 줄인다.
    /// 목표는 지금 방 인원에 맞춘다.
    /// </summary>
    public ContractKind Assign(int slot, int seed, bool[] activeSlots, ContractSupply supply)
    {
        if (!IsValid(slot))
        {
            return ContractKind.None;
        }
        if (kindBySlot[slot] != ContractKind.None)
        {
            return kindBySlot[slot];
        }
        Random random = new Random(seed);
        ContractKind[] pool = random.NextDouble() < rules.ConflictChance ? ConflictKinds : HarmlessKinds;

        // 시작 자리를 무작위로 잡고 차례로 본다 (PickFrom).
        int start = random.Next(0, pool.Length);
        ContractKind picked = PickFrom(pool, start, slot, activeSlots, supply);
        if (picked == ContractKind.None)
        {
            // 해가 없는 의뢰를 하나도 줄 수 없는 맵(또는 거의 다 털린 뒤 들어온 사람): 맵과 상관없는 골드 의뢰를 준다
            picked = PickFrom(ConflictKinds, start % ConflictKinds.Length, slot, activeSlots, supply);
        }
        kindBySlot[slot] = picked;
        targetBySlot[slot] = supply.FitTarget(picked, rules.TargetFor(picked, CountActive(activeSlots)));
        progressBySlot[slot] = 0;
        return picked;
    }

    /// <summary>
    /// 이미 준 의뢰의 목표를 지금 인원에 다시 맞춘다. 종류는 바꾸지 않는다. 목표가 바뀌었으면 true (그 사람에게 알릴 때).
    /// 출발 전에만 부른다: 사람이 한 명씩 들어와서, 먼저 온 사람의 목표는 적은 인원에 맞춰져 있다.
    /// 원정 중에 부르면 하던 의뢰의 목표가 갑자기 바뀐다.
    /// </summary>
    public bool RefitTarget(int slot, bool[] activeSlots, ContractSupply supply)
    {
        if (!HasContract(slot))
        {
            return false;
        }
        int wanted = rules.TargetFor(kindBySlot[slot], CountActive(activeSlots));
        // 출발 전에 남은 것이 빠듯해졌더라도 이미 받은 의뢰의 목표가 0(공짜 성공)이 되지는 않게 한다
        int target = ContractKindInfo.IsJudgedAtEnd(kindBySlot[slot]) ? wanted : Math.Max(1, supply.FitTarget(kindBySlot[slot], wanted));
        if (target == targetBySlot[slot])
        {
            return false;
        }
        targetBySlot[slot] = target;
        return true;
    }

    private static int CountActive(bool[] activeSlots)
    {
        int count = 0;
        for (int i = 0; activeSlots != null && i < activeSlots.Length; i++)
        {
            count += activeSlots[i] ? 1 : 0;
        }
        return count;
    }

    // pool에서 start 자리부터 차례로 보며, 이 맵에서 이룰 수 있고 아무도 안 받은 첫 종류를 고른다.
    // 다 겹치면 이룰 수 있는 첫 종류, 이룰 수 있는 것이 없으면 None.
    private ContractKind PickFrom(ContractKind[] pool, int start, int slot, bool[] activeSlots, ContractSupply supply)
    {
        ContractKind firstPossible = ContractKind.None;
        for (int i = 0; i < pool.Length; i++)
        {
            ContractKind candidate = pool[(start + i) % pool.Length];
            if (!supply.CanOffer(candidate, rules.TargetFor(candidate)))
            {
                continue;
            }
            if (!IsTakenByOther(slot, candidate, activeSlots))
            {
                return candidate;
            }
            if (firstPossible == ContractKind.None)
            {
                firstPossible = candidate;
            }
        }
        return firstPossible;
    }

    /// <summary>이 칸의 의뢰를 지운다 (사람이 나갔거나 판을 처음부터 다시 할 때).</summary>
    public void Clear(int slot)
    {
        if (!IsValid(slot))
        {
            return;
        }
        kindBySlot[slot] = ContractKind.None;
        targetBySlot[slot] = 0;
        progressBySlot[slot] = 0;
    }

    public void ClearAll()
    {
        for (int i = 0; i < kindBySlot.Length; i++)
        {
            Clear(i);
        }
    }

    /// <summary>
    /// 일이 있었다. 이 사람의 의뢰에 해당하면 진행을 올린다. 진행이 바뀌었으면 true (그 사람에게 알릴 때).
    /// 목표를 넘어도 계속 센다 (화면은 목표까지만 보여 준다).
    /// </summary>
    public bool Record(int slot, ContractEvent happened, int amount)
    {
        if (!IsValid(slot) || amount <= 0 || !ContractKindInfo.Counts(kindBySlot[slot], happened))
        {
            return false;
        }
        progressBySlot[slot] += amount;
        return true;
    }

    /// <summary>
    /// 판 끝 판정. pockets: 칸별 잔액, activeSlots: 지금 방에 있는 칸.
    /// 골드 1등은 방에 있는 다른 누구보다 많아야 한다 (같으면 실패: 1등을 나눠 가질 수는 없다).
    /// </summary>
    public bool IsComplete(int slot, int[] pockets, bool[] activeSlots)
    {
        ContractKind kind = GetKind(slot);
        switch (kind)
        {
            case ContractKind.None:
                return false;
            case ContractKind.EndRichest:
                for (int i = 0; i < pockets.Length && i < activeSlots.Length; i++)
                {
                    if (i != slot && activeSlots[i] && pockets[i] >= pockets[slot])
                    {
                        return false;
                    }
                }
                return true;
            case ContractKind.KeepGold:
                return pockets[slot] >= targetBySlot[slot];
            default:
                return progressBySlot[slot] >= targetBySlot[slot];
        }
    }

    private bool IsTakenByOther(int slot, ContractKind kind, bool[] activeSlots)
    {
        for (int i = 0; i < kindBySlot.Length; i++)
        {
            bool active = activeSlots == null || (i < activeSlots.Length && activeSlots[i]);
            if (i != slot && active && kindBySlot[i] == kind)
            {
                return true;
            }
        }
        return false;
    }

    private bool IsValid(int slot) => slot >= 0 && slot < kindBySlot.Length;
}
