// =============================================================================
// ExileVoteTests.cs
// 역할: 야영지 추방 투표 규칙(ExileBallot, ExileVoteRules)이 바뀌지 않게 지키는 테스트.
// 실행: Unity Test Runner(EditMode) 또는 자동 검사(Tools/LogicTests).
// =============================================================================
using NUnit.Framework;

public class ExileVoteTests
{
    private static bool[] Eligible(int count)
    {
        bool[] eligible = new bool[8];
        for (int i = 0; i < count; i++)
        {
            eligible[i] = true;
        }
        return eligible;
    }

    [Test]
    public void Majority_IsHalfPlusOne()
    {
        Assert.AreEqual(3, ExileBallot.MajorityOf(4));
        Assert.AreEqual(3, ExileBallot.MajorityOf(5));
        Assert.AreEqual(4, ExileBallot.MajorityOf(6));
        Assert.AreEqual(5, ExileBallot.MajorityOf(8));
    }

    [Test]
    public void Majority_ExilesTarget()
    {
        ExileBallot ballot = new ExileBallot(8);
        ballot.Open(Eligible(4));
        Assert.IsTrue(ballot.Cast(0, 2));
        Assert.IsTrue(ballot.Cast(1, 2));
        Assert.IsTrue(ballot.Cast(3, 2));
        Assert.AreEqual(2, ballot.Close(out int top));
        Assert.AreEqual(3, top);
        Assert.IsFalse(ballot.IsOpen);
    }

    [Test]
    public void NotEnoughVotes_NobodyExiled()
    {
        ExileBallot ballot = new ExileBallot(8);
        ballot.Open(Eligible(5));
        ballot.Cast(0, 4);
        ballot.Cast(1, 4);
        ballot.Cast(2, ExileBallot.SkipVote);
        // 3번, 4번은 표를 안 냈다 → 쫓아내지 말자 쪽
        Assert.AreEqual(ExileBallot.NobodyExiled, ballot.Close(out int top));
        Assert.AreEqual(2, top);
    }

    [Test]
    public void SelfVote_AndIneligibleTarget_AreRejected()
    {
        // 2026-12-13: 두 번째 표는 "거절"에서 "바꾸기"로 바뀌었다 (사용자 결정) → ChangeVote 테스트로 옮김
        ExileBallot ballot = new ExileBallot(8);
        bool[] eligible = Eligible(4);
        eligible[3] = false; // 쓰러진 사람
        eligible[5] = true;
        ballot.Open(eligible);
        Assert.IsFalse(ballot.Cast(0, 0), "자기 자신");
        Assert.IsFalse(ballot.Cast(0, 3), "자격 없는 사람");
        Assert.IsFalse(ballot.Cast(3, 0), "쓰러진 사람은 표를 못 낸다");
        Assert.IsTrue(ballot.Cast(0, 1));
        Assert.AreEqual(1, ballot.CastCount);
        Assert.AreEqual(4, ballot.VoterCount);
    }

    [Test]
    public void ChangeVote_MovesTheVote_CountStaysSame()
    {
        ExileBallot ballot = new ExileBallot(8);
        ballot.Open(Eligible(4));
        Assert.IsTrue(ballot.Cast(0, 1));
        Assert.IsTrue(ballot.Cast(2, 1));
        Assert.AreEqual(2, ballot.GetVotesFor(1));
        Assert.IsTrue(ballot.Cast(0, 2), "다른 사람으로 바꾸기");
        Assert.AreEqual(1, ballot.GetVotesFor(1));
        Assert.AreEqual(1, ballot.GetVotesFor(2));
        Assert.AreEqual(2, ballot.CastCount, "낸 사람 수는 그대로");
        Assert.IsTrue(ballot.Cast(0, ExileBallot.SkipVote), "건너뛰기로 바꾸기");
        Assert.AreEqual(0, ballot.GetVotesFor(2));
        Assert.AreEqual(1, ballot.SkipCount);
        Assert.IsTrue(ballot.Cast(0, ExileBallot.SkipVote), "같은 곳에 다시 내도 괜찮다");
        Assert.AreEqual(1, ballot.SkipCount);
        Assert.IsFalse(ballot.Cast(0, 0), "바꿀 때도 자기 자신은 안 된다");
        Assert.AreEqual(1, ballot.SkipCount, "거절된 바꾸기는 옛 표를 그대로 둔다");
    }

    [Test]
    public void ChangeVote_DecidesResult()
    {
        // 처음엔 1번에게 과반(3/4)이었지만, 닫기 전에 한 사람이 옮기면 아무도 쫓겨나지 않는다
        ExileBallot ballot = new ExileBallot(8);
        ballot.Open(Eligible(4));
        ballot.Cast(0, 1);
        ballot.Cast(2, 1);
        ballot.Cast(3, 1);
        ballot.Cast(3, 2);
        Assert.AreEqual(ExileBallot.NobodyExiled, ballot.Close(out int top));
        Assert.AreEqual(2, top);
    }

    [Test]
    public void AllVoted_LeavesShortFinalChangeTime()
    {
        Assert.AreEqual(15f, ExileVoteRules.EndTimeWhenAllVoted(10f, 40f), 0.001f, "남은 30초 → 5초로 줄인다");
        Assert.AreEqual(12f, ExileVoteRules.EndTimeWhenAllVoted(10f, 12f), 0.001f, "이미 5초보다 짧으면 그대로");
    }

    [Test]
    public void AllVoted_IncludesSkips()
    {
        ExileBallot ballot = new ExileBallot(8);
        ballot.Open(Eligible(4));
        ballot.Cast(0, ExileBallot.SkipVote);
        ballot.Cast(1, ExileBallot.SkipVote);
        ballot.Cast(2, 0);
        Assert.IsFalse(ballot.AllVoted);
        ballot.Cast(3, ExileBallot.SkipVote);
        Assert.IsTrue(ballot.AllVoted);
        Assert.AreEqual(ExileBallot.NobodyExiled, ballot.Close(out _));
    }

    [Test]
    public void LeavingPlayer_LosesVotesBothWays()
    {
        ExileBallot ballot = new ExileBallot(8);
        ballot.Open(Eligible(5));
        ballot.Cast(0, 1);
        ballot.Cast(2, 1);
        ballot.Cast(1, 3);
        ballot.Remove(1); // 찍힌 사람이 나갔다: 1번이 받은 표와 1번이 낸 표가 사라진다
        Assert.AreEqual(4, ballot.VoterCount);
        Assert.AreEqual(2, ballot.CastCount, "0번·2번 표는 낸 것으로 남는다 (건너뛰기로 바뀜)");
        Assert.IsFalse(ballot.CanBeTargeted(1));
        ballot.Cast(3, 4);
        ballot.Cast(4, ExileBallot.SkipVote);
        Assert.IsTrue(ballot.AllVoted);
        Assert.AreEqual(ExileBallot.NobodyExiled, ballot.Close(out int top));
        Assert.AreEqual(1, top);
    }

    [Test]
    public void Reopen_ClearsOldVotes()
    {
        ExileBallot ballot = new ExileBallot(8);
        ballot.Open(Eligible(4));
        ballot.Cast(0, 1);
        ballot.Close(out _);
        ballot.Open(Eligible(4));
        Assert.AreEqual(0, ballot.CastCount);
        Assert.IsTrue(ballot.CanCast(0));
        Assert.AreEqual(ExileBallot.NoVote, ballot.GetVote(0));
    }

    [Test]
    public void VoteCamp_OnlyMiddleCamps()
    {
        Assert.IsFalse(ExileVoteRules.IsVoteCamp(0, 4), "시작 캠프");
        Assert.IsTrue(ExileVoteRules.IsVoteCamp(1, 4));
        Assert.IsTrue(ExileVoteRules.IsVoteCamp(2, 4));
        Assert.IsFalse(ExileVoteRules.IsVoteCamp(3, 4), "탈출구");
    }

    [Test]
    public void CanOpen_ChecksEachRule()
    {
        Assert.AreEqual(ExileOpenResult.NotMirageMode, ExileVoteRules.CanOpen(3, 1, 4, true, -1, false, true, 3));
        Assert.AreEqual(ExileOpenResult.NotVoteCamp, ExileVoteRules.CanOpen(4, 0, 4, true, -1, false, true, 4));
        Assert.AreEqual(ExileOpenResult.NotVoteCamp, ExileVoteRules.CanOpen(4, 1, 4, false, -1, false, true, 4));
        Assert.AreEqual(ExileOpenResult.AlreadyOpen, ExileVoteRules.CanOpen(4, 1, 4, true, -1, true, true, 4));
        Assert.AreEqual(ExileOpenResult.AlreadyUsedHere, ExileVoteRules.CanOpen(4, 1, 4, true, 1, false, true, 4));
        Assert.AreEqual(ExileOpenResult.CannotVote, ExileVoteRules.CanOpen(4, 2, 4, true, 1, false, false, 4));
        Assert.AreEqual(ExileOpenResult.TooFewVoters, ExileVoteRules.CanOpen(4, 2, 4, true, 1, false, true, 2));
        Assert.AreEqual(ExileOpenResult.Opened, ExileVoteRules.CanOpen(5, 2, 4, true, 1, false, true, 4));
    }

    // ---- 사람마다 따로 지역을 넘나드는 원정: 캠프에 산 대원의 과반이 있어야 연다 ----

    [Test]
    public void HasCampMajority_NeedsMoreThanHalfOfLiving()
    {
        Assert.IsTrue(ExileVoteRules.HasCampMajority(3, 5));
        Assert.IsFalse(ExileVoteRules.HasCampMajority(2, 4), "딱 절반은 과반이 아니다");
        Assert.IsFalse(ExileVoteRules.HasCampMajority(0, 0));
        Assert.IsTrue(ExileVoteRules.HasCampMajority(1, 1));
    }

    [Test]
    public void CanOpenAtCamp_RefusesWhenMajorityIsElsewhere()
    {
        // 6명 중 3명만 이 캠프에 있다: 앞서온 3명이 뒤처진 3명을 쫓아낼 수 없다
        Assert.AreEqual(ExileOpenResult.NotEnoughHere,
            ExileVoteRules.CanOpenAtCamp(6, 1, 4, false, false, true, 3, 6));
        Assert.AreEqual(ExileOpenResult.Opened,
            ExileVoteRules.CanOpenAtCamp(6, 1, 4, false, false, true, 4, 6));
    }

    [Test]
    public void CanOpenAtCamp_KeepsBasicRules()
    {
        Assert.AreEqual(ExileOpenResult.NotVoteCamp, ExileVoteRules.CanOpenAtCamp(6, -1, 4, false, false, true, 5, 6), "캠프 밖");
        Assert.AreEqual(ExileOpenResult.NotVoteCamp, ExileVoteRules.CanOpenAtCamp(6, 3, 4, false, false, true, 5, 6), "탈출구");
        Assert.AreEqual(ExileOpenResult.AlreadyUsedHere, ExileVoteRules.CanOpenAtCamp(6, 2, 4, true, false, true, 5, 6));
        Assert.AreEqual(ExileOpenResult.NotMirageMode, ExileVoteRules.CanOpenAtCamp(3, 1, 4, false, false, true, 3, 3));
        Assert.AreEqual(ExileOpenResult.TooFewVoters, ExileVoteRules.CanOpenAtCamp(4, 1, 4, false, false, true, 2, 3));
    }
}
