// =============================================================================
// ExileBallot.cs
// 역할: 야영지 추방 투표 한 번의 표를 세는 규칙. 누가 표를 낼 수 있는지, 누구를 찍을 수 있는지,
//       몇 표가 모이면 쫓겨나는지를 정한다. Unity 없이 도는 순수 C#라 자동 검사(EditMode 테스트)가 지킨다.
// 붙이는 곳: 어디에도 붙이지 않는다. 방장·혼자 PC의 ExileVoteAuthority가 투표를 열 때 하나 쓴다.
//
// 규칙 (추천 값, 테스트 뒤 다듬는다):
//   - 표를 낼 수 있는 사람 = 투표를 열 때 살아 있고 아직 추방되지 않은 대원. 찍힐 수 있는 사람도 같다.
//   - 한 사람에 한 표. 투표가 닫히기 전까지는 다른 사람이나 건너뛰기로 바꿀 수 있다 (2026-12-13 사용자, Feign처럼).
//     받은 표 수가 실시간으로 보이니 "누가 표를 옮기나"가 눈치 싸움이 된다.
//   - 자기 자신은 찍을 수 없다. "건너뛰기"도 한 표로 친다 (모두 내면 일찍 끝난다).
//   - 산 대원의 과반(절반 + 1)이 한 사람을 찍어야 쫓겨난다. 4명이면 3표, 5명이면 3표, 8명이면 5표.
//     표를 안 내거나 건너뛰면 "쫓아내지 말자" 쪽으로 센다. 그래서 잘못 쫓아내기가 쉽지 않다 (기획서: 잘못 쫓아내면 팀 손해가 크다).
//   - 과반은 한 사람만 넘을 수 있어서 동점으로 둘이 쫓겨나는 일은 없다.
//
// 숨겨진 정보: 누가 누구를 찍었는지는 이 장부(방장 PC)만 안다. 화면에는 "몇 명이 냈는지"와
//   "사람마다 받은 표 수"(마피아 게임처럼)만 간다.
// =============================================================================
public class ExileBallot
{
    /// <summary>아직 표를 안 냈다</summary>
    public const int NoVote = -1;

    /// <summary>건너뛰기(아무도 쫓아내지 말자)에 냈다</summary>
    public const int SkipVote = -2;

    /// <summary>아무도 쫓겨나지 않았다</summary>
    public const int NobodyExiled = -1;

    private readonly bool[] canVote;
    private readonly int[] voteBySlot;
    private readonly int[] votesForSlot;

    public ExileBallot(int slotCount)
    {
        canVote = new bool[slotCount];
        voteBySlot = new int[slotCount];
        votesForSlot = new int[slotCount];
        Clear();
    }

    /// <summary>지금 투표가 열려 있는지</summary>
    public bool IsOpen { get; private set; }

    /// <summary>표를 낼 수 있는 사람 수 (과반을 정하는 기준)</summary>
    public int VoterCount { get; private set; }

    /// <summary>지금까지 낸 표 수 (건너뛰기 포함)</summary>
    public int CastCount { get; private set; }

    /// <summary>쫓아내는 데 필요한 표 수 (산 대원의 과반)</summary>
    public int VotesNeeded => MajorityOf(VoterCount);

    /// <summary>모두 표를 냈는지. 그러면 시간이 남아도 바로 결과를 낸다</summary>
    public bool AllVoted => IsOpen && VoterCount > 0 && CastCount >= VoterCount;

    /// <summary>과반: 절반 + 1 (4명 → 3, 5명 → 3, 8명 → 5)</summary>
    public static int MajorityOf(int voters) => voters / 2 + 1;

    /// <summary>
    /// 투표를 연다. eligible: 칸마다 "살아 있고 추방되지 않은 대원"인지 (표를 내는 사람 = 찍힐 수 있는 사람).
    /// </summary>
    public void Open(bool[] eligible)
    {
        Clear();
        int count = 0;
        for (int slot = 0; slot < canVote.Length; slot++)
        {
            canVote[slot] = eligible != null && slot < eligible.Length && eligible[slot];
            if (canVote[slot])
            {
                count++;
            }
        }
        VoterCount = count;
        IsOpen = true;
    }

    /// <summary>이 칸 사람이 지금 표를 내거나 바꿀 수 있는지 (투표 중 + 자격 있음)</summary>
    public bool CanCast(int voter)
    {
        return IsOpen && IsSlot(voter) && canVote[voter];
    }

    /// <summary>이 칸 사람이 받은 표 수 (건너뛰기는 들어가지 않는다)</summary>
    public int GetVotesFor(int slot) => IsSlot(slot) ? votesForSlot[slot] : 0;

    /// <summary>건너뛰기에 낸 표 수</summary>
    public int SkipCount { get; private set; }

    /// <summary>이 칸 사람을 찍을 수 있는지 (자격 있는 대원만)</summary>
    public bool CanBeTargeted(int target)
    {
        return IsSlot(target) && canVote[target];
    }

    /// <summary>
    /// 표를 내거나 바꾼다. target = 찍을 칸 번호, 또는 SkipVote(건너뛰기). 받아들였으면 true.
    /// 자기 자신, 자격 없는 사람은 받지 않는다. 이미 냈으면 옛 표를 빼고 새 표로 바꾼다 (낸 사람 수는 그대로).
    /// </summary>
    public bool Cast(int voter, int target)
    {
        if (!CanCast(voter))
        {
            return false;
        }
        if (target != SkipVote && (target == voter || !CanBeTargeted(target)))
        {
            return false;
        }
        int previous = voteBySlot[voter];
        if (previous == target)
        {
            return true; // 같은 곳에 다시 냈다: 바뀌는 것이 없다
        }
        if (previous == NoVote)
        {
            CastCount++;
        }
        else
        {
            RemoveVoteFrom(previous);
        }
        voteBySlot[voter] = target;
        AddVoteTo(target);
        return true;
    }

    private void AddVoteTo(int target)
    {
        if (target == SkipVote)
        {
            SkipCount++;
        }
        else
        {
            votesForSlot[target]++;
        }
    }

    private void RemoveVoteFrom(int target)
    {
        if (target == SkipVote)
        {
            SkipCount--;
        }
        else if (IsSlot(target))
        {
            votesForSlot[target]--;
        }
    }

    /// <summary>
    /// 투표 중에 사람이 나갔다. 그 사람의 표와 그 사람이 받은 표를 지우고, 과반 기준에서도 뺀다.
    /// (나간 사람을 쫓아낼 수는 없고, 나간 사람 표로 남을 쫓아내도 안 된다)
    /// </summary>
    public void Remove(int slot)
    {
        if (!IsOpen || !IsSlot(slot) || !canVote[slot])
        {
            return;
        }
        int ownVote = voteBySlot[slot];
        if (ownVote != NoVote)
        {
            CastCount--;
            RemoveVoteFrom(ownVote);
        }
        // 이 사람을 찍었던 표는 건너뛰기로 바꾼다 (낸 사람은 이미 한 표를 썼다. 남은 시간에 다른 사람으로 바꿀 수 있다)
        for (int voter = 0; voter < voteBySlot.Length; voter++)
        {
            if (voteBySlot[voter] == slot)
            {
                voteBySlot[voter] = SkipVote;
                SkipCount++;
            }
        }
        votesForSlot[slot] = 0;
        voteBySlot[slot] = NoVote;
        canVote[slot] = false;
        VoterCount--;
    }

    /// <summary>
    /// 투표를 닫고 결과를 낸다. 과반을 받은 사람의 칸 번호, 없으면 NobodyExiled.
    /// topVotes: 가장 많이 받은 표 수 (결과 안내 "가장 많은 표 2 / 필요 3"에 쓴다).
    /// </summary>
    public int Close(out int topVotes)
    {
        topVotes = 0;
        int exiled = NobodyExiled;
        if (IsOpen)
        {
            int needed = VotesNeeded;
            for (int slot = 0; slot < votesForSlot.Length; slot++)
            {
                if (votesForSlot[slot] > topVotes)
                {
                    topVotes = votesForSlot[slot];
                }
                if (votesForSlot[slot] >= needed)
                {
                    exiled = slot;
                }
            }
        }
        IsOpen = false;
        return exiled;
    }

    /// <summary>이 칸 사람이 낸 표 (NoVote, SkipVote, 또는 찍은 칸). 판 끝 공개용</summary>
    public int GetVote(int voter) => IsSlot(voter) ? voteBySlot[voter] : NoVote;

    private void Clear()
    {
        for (int i = 0; i < canVote.Length; i++)
        {
            canVote[i] = false;
            voteBySlot[i] = NoVote;
            votesForSlot[i] = 0;
        }
        VoterCount = 0;
        CastCount = 0;
        SkipCount = 0;
        IsOpen = false;
    }

    private bool IsSlot(int slot) => slot >= 0 && slot < canVote.Length;
}
