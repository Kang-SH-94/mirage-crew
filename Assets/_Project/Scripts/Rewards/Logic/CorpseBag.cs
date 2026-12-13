// =============================================================================
// CorpseBag.cs
// 역할: 쓰러진 대원이 몸과 함께 땅에 남긴 도구 가방의 개수표 (종류별 개수). 가져가면 줄어든다.
// 붙이는 곳: 어디에도 붙이지 않는다. 방장·혼자 PC의 CorpseLootAuthority가 시체마다 하나씩 들고 있다.
//            Unity 없이 도는 순수 C#라 자동 검사가 지킨다.
//
// 보물은 여기 없다: 보물은 서버 장부(RewardLedger)가 사람마다 세고 있어서, 가져갈 때 장부에서 옮긴다.
// 숨겨진 정보: 이 표는 방장만 들고 있다. 뒤지기를 끝낸 사람에게만 내용(스냅샷)이 간다.
// =============================================================================
using System;

public class CorpseBag
{
    private readonly int[] counts = new int[ItemKindInfo.Count];

    /// <summary>쓰러진 대원의 가방 개수표(종류 번호 순서)로 채운다. 도구가 아닌 칸은 무시한다.</summary>
    public CorpseBag(int[] toolCounts)
    {
        if (toolCounts == null)
        {
            return;
        }
        int length = Math.Min(toolCounts.Length, counts.Length);
        for (int i = 0; i < length; i++)
        {
            if (CorpseSearchRules.IsToolKind((ItemKind)i) && toolCounts[i] > 0)
            {
                counts[i] = toolCounts[i];
            }
        }
    }

    public int GetCount(ItemKind kind)
    {
        int index = (int)kind;
        return index >= 0 && index < counts.Length ? counts[index] : 0;
    }

    /// <summary>남은 것이 하나도 없는지 (도구 기준).</summary>
    public bool IsEmpty
    {
        get
        {
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] > 0)
                {
                    return false;
                }
            }
            return true;
        }
    }

    /// <summary>
    /// 최대 maxAmount개를 가져간다 (가져가는 사람의 가방에 남은 자리만큼). 실제로 가져간 개수를 돌려준다.
    /// 없는 종류이거나 maxAmount가 0 이하이면 0. 가져간 만큼 시체에서 줄어든다.
    /// </summary>
    public int Take(ItemKind kind, int maxAmount)
    {
        int index = (int)kind;
        if (index < 0 || index >= counts.Length || maxAmount <= 0 || counts[index] <= 0)
        {
            return 0;
        }
        int taken = Math.Min(counts[index], maxAmount);
        counts[index] -= taken;
        return taken;
    }

    /// <summary>개수표를 target(길이 ItemKindInfo.Count)에 복사한다. 새 배열을 만들지 않으려고 받아서 채운다.</summary>
    public void CopyTo(int[] target)
    {
        Array.Copy(counts, target, Math.Min(counts.Length, target.Length));
    }
}
