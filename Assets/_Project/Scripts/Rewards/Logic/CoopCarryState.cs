// =============================================================================
// CoopCarryState.cs
// 역할: "둘이 양쪽을 잡아야 들리는 큰 석상" 하나의 상태 장부. 누가 잡았는지, 들렸는지, 캠프에 도착했는지,
//       값어치를 몇 사람에게 어떻게 나누는지를 정한다.
// 붙이는 곳: 붙이지 않는다. 방장 PC(또는 혼자 하기)의 CoopCarryDirector가 석상마다 하나씩 만들어 쓴다.
//
// 왜 화면 코드(MonoBehaviour)와 따로 두나: "두 명이 잡아야 들린다", "한 명이 놓으면 떨어진다", "값어치를 나눈다" 같은
// 핵심 규칙을 Unity 없이 자동 테스트(CoopCarryStateTests)로 확인하려고. (CLAUDE.md 1번: 핵심 규칙은 테스트)
// 판정은 방장 PC만 한다 (CLAUDE.md 7번). 참가자 PC는 방장이 알려 준 결과만 화면에 보여 준다.
// =============================================================================
using System.Collections.Generic;

public class CoopCarryState
{
    /// <summary>들리려면 필요한 사람 수 (석상은 양쪽 두 자리)</summary>
    public const int RequiredHolders = 2;

    private readonly List<ulong> holders = new List<ulong>(RequiredHolders);

    public bool IsDelivered { get; private set; }

    /// <summary>지금 잡고 있는 사람들 (들어온 순서). 첫 사람이 0번 자리, 둘째가 1번 자리.</summary>
    public IReadOnlyList<ulong> Holders => holders;

    public int HolderCount => holders.Count;

    /// <summary>두 사람이 다 잡아 들려 있는지</summary>
    public bool IsLifted => holders.Count >= RequiredHolders;

    /// <summary>이 사람이 한쪽을 잡았는지</summary>
    public bool IsHolding(ulong clientId)
    {
        return holders.Contains(clientId);
    }

    /// <summary>한쪽을 잡는다. 이미 잡았거나, 자리가 없거나, 캠프에 도착했으면 false.</summary>
    public bool TryGrab(ulong clientId)
    {
        if (IsDelivered || holders.Count >= RequiredHolders || holders.Contains(clientId))
        {
            return false;
        }
        holders.Add(clientId);
        return true;
    }

    /// <summary>
    /// 놓는다 (또는 맞음·나감·너무 멀어짐). 잡고 있던 사람이면 true.
    /// 들려 있던 석상이면 누가 놓든 둘 다 놓은 것으로 하고 모두 비운다 (한쪽만 들고 있을 수 없다).
    /// wasLifted: 놓기 전에 들려 있었는지 (땅에 떨어뜨리는 연출이 필요한지)
    /// </summary>
    public bool Release(ulong clientId, out bool wasLifted)
    {
        wasLifted = IsLifted;
        if (!holders.Remove(clientId))
        {
            return false;
        }
        if (wasLifted)
        {
            holders.Clear();
        }
        return true;
    }

    /// <summary>
    /// 두 사람이 너무 멀어졌는가 (석상 길이보다 멀면 들 수 없다). 들려 있을 때만 의미가 있다.
    /// </summary>
    public bool ShouldDrop(float distanceBetweenHolders, float maxApart)
    {
        return IsLifted && distanceBetweenHolders > maxApart;
    }

    /// <summary>캠프에 내려놓았다. 들려 있을 때만 인정한다. 이후 더는 못 든다.</summary>
    public bool TryDeliver()
    {
        if (!IsLifted || IsDelivered)
        {
            return false;
        }
        IsDelivered = true;
        holders.Clear();
        return true;
    }

    /// <summary>새 판: 처음 상태로.</summary>
    public void Reset()
    {
        holders.Clear();
        IsDelivered = false;
    }

    /// <summary>
    /// 값어치를 나눈다. total을 사람 수로 나누고, 남는 1~2골드는 앞사람부터 한 개씩 더 받는다 (합계가 항상 total).
    /// index번째 사람이 받을 몫.
    /// </summary>
    public static int GetShare(int total, int holderCount, int index)
    {
        if (holderCount <= 0 || index < 0 || index >= holderCount || total <= 0)
        {
            return 0;
        }
        int basic = total / holderCount;
        int remainder = total % holderCount;
        return basic + (index < remainder ? 1 : 0);
    }
}
