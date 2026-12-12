// =============================================================================
// RewardPlayerSlots.cs
// 역할: 네트워크 접속 번호(clientId)와 보상 장부의 칸 번호(0~7)를 짝지어 기억한다.
//       장부는 사람마다 칸 번호로 돈과 기여도를 쌓는데, 네트워크 번호는 들어올 때마다 계속 커지는 큰 수라서
//       바로 칸 번호로 쓸 수 없다. 그래서 들어온 사람에게 비어 있는 칸을 하나씩 나눠 준다.
// 붙이는 곳: 붙이지 않는다. RewardAuthority(서버 역할)가 하나 만들어서 쓴다.
//
// 0번 칸은 언제나 "이 PC의 나"(혼자 하기 또는 방장)다. 참가자는 1번부터 빈 칸을 받는다.
// 유니티 기능을 쓰지 않는 순수 계산이라 자동 테스트로 확인한다.
// =============================================================================

public class RewardPlayerSlots
{
    public const int NoSlot = -1;
    public const int LocalSlot = 0;

    private readonly ulong[] clientIdBySlot;
    private readonly bool[] activeBySlot;

    public RewardPlayerSlots(int slotCount, ulong localClientId)
    {
        clientIdBySlot = new ulong[slotCount];
        activeBySlot = new bool[slotCount];
        clientIdBySlot[LocalSlot] = localClientId;
        activeBySlot[LocalSlot] = true;
    }

    public int SlotCount => activeBySlot.Length;

    /// <summary>칸마다 "지금 방에 있는 사람인지". 판 끝 순위에서 빈 칸을 빼는 데 쓴다 (읽기만 할 것).</summary>
    public bool[] ActiveFlags => activeBySlot;

    public bool IsActive(int slot)
    {
        return slot >= 0 && slot < activeBySlot.Length && activeBySlot[slot];
    }

    public ulong GetClientId(int slot)
    {
        return slot >= 0 && slot < clientIdBySlot.Length ? clientIdBySlot[slot] : 0;
    }

    /// <summary>이 접속 번호의 칸. 없으면 NoSlot.</summary>
    public int FindSlot(ulong clientId)
    {
        for (int i = 0; i < activeBySlot.Length; i++)
        {
            if (activeBySlot[i] && clientIdBySlot[i] == clientId)
            {
                return i;
            }
        }
        return NoSlot;
    }

    /// <summary>
    /// 이 접속 번호에 칸을 준다. 이미 있으면 그 칸, 처음이면 가장 작은 빈 칸. 꽉 차면 NoSlot.
    /// isNew: 새로 받은 칸이면 true (서버가 그 칸의 돈·기여도를 0으로 비워야 한다).
    /// </summary>
    public int AssignSlot(ulong clientId, out bool isNew)
    {
        isNew = false;
        int existing = FindSlot(clientId);
        if (existing != NoSlot)
        {
            return existing;
        }
        for (int i = LocalSlot + 1; i < activeBySlot.Length; i++)
        {
            if (!activeBySlot[i])
            {
                activeBySlot[i] = true;
                clientIdBySlot[i] = clientId;
                isNew = true;
                return i;
            }
        }
        return NoSlot;
    }

    /// <summary>이 사람이 나갔다. 칸을 비운다 (나의 0번 칸은 비우지 않는다). 비운 칸 번호, 없으면 NoSlot.</summary>
    public int Release(ulong clientId)
    {
        int slot = FindSlot(clientId);
        if (slot == NoSlot || slot == LocalSlot)
        {
            return NoSlot;
        }
        activeBySlot[slot] = false;
        return slot;
    }

    /// <summary>참가자 칸을 모두 비운다 (방이 닫혔을 때). 0번 칸(나)만 남긴다.</summary>
    public void ReleaseAllRemote()
    {
        for (int i = LocalSlot + 1; i < activeBySlot.Length; i++)
        {
            activeBySlot[i] = false;
        }
    }
}
