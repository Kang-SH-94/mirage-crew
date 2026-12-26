// =============================================================================
// MirageRoleRulesTests.cs
// 역할: 신기루 역할 고르기와 승리 판정 자동 테스트 (Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode).
// =============================================================================
using NUnit.Framework;

public class MirageRoleRulesTests
{
    private static bool[] Active(int count)
    {
        bool[] active = new bool[8];
        for (int i = 0; i < count; i++)
        {
            active[i] = true;
        }
        return active;
    }

    [Test]
    public void ZeroChanceNeverPicks()
    {
        MirageRoleRules rules = new MirageRoleRules(0f, 60, 2, 60);
        for (int seed = 1; seed < 50; seed++)
        {
            Assert.AreEqual(MirageRoleRules.NoMirage, rules.PickMirage(seed, Active(5), out MirageWinCondition condition));
            Assert.AreEqual(MirageWinCondition.None, condition);
        }
    }

    [Test]
    public void FullChancePicksActiveSlotWithCondition()
    {
        MirageRoleRules rules = new MirageRoleRules(1f, 60, 2, 60);
        bool[] active = new bool[8];
        active[1] = true;
        active[3] = true;
        active[6] = true;
        active[7] = true;
        for (int seed = 1; seed < 200; seed++)
        {
            int slot = rules.PickMirage(seed, active, out MirageWinCondition condition);
            Assert.IsTrue(slot >= 0 && active[slot], "방에 있는 칸만 고른다");
            Assert.IsTrue(condition >= MirageWinCondition.FewEscape && condition <= MirageWinCondition.MirageRichest);
        }
    }

    [Test]
    public void SameSeedSameResult()
    {
        MirageRoleRules rules = new MirageRoleRules(0.6f, 60, 2, 60);
        int a = rules.PickMirage(1234, Active(6), out MirageWinCondition ca);
        int b = rules.PickMirage(1234, Active(6), out MirageWinCondition cb);
        Assert.AreEqual(a, b);
        Assert.AreEqual(ca, cb);
    }

    [Test]
    public void FewEscapeCountsOnlyOthers()
    {
        MirageRoleRules rules = new MirageRoleRules(1f, 60, 2, 60);
        bool[] active = Active(5);
        int[] pockets = new int[8];
        // 신기루 = 0번. 나머지 4명 중 2명 탈출 → 절반 이하 → 승리
        bool[] escaped = { true, true, true, false, false, false, false, false };
        Assert.IsTrue(rules.HasMirageWon(MirageWinCondition.FewEscape, 0, active, escaped, pockets, 0));
        escaped[3] = true; // 3명 탈출 → 패배
        Assert.IsFalse(rules.HasMirageWon(MirageWinCondition.FewEscape, 0, active, escaped, pockets, 0));
    }

    [Test]
    public void TeamGoldLowUsesPerPersonTarget()
    {
        MirageRoleRules rules = new MirageRoleRules(1f, 60, 2, 60);
        bool[] active = Active(4);
        bool[] escaped = Active(4);
        int[] pockets = { 999, 50, 60, 69, 0, 0, 0, 0 }; // 신기루(0번) 골드는 세지 않는다. 나머지 합 179 < 180
        Assert.IsTrue(rules.HasMirageWon(MirageWinCondition.TeamGoldLow, 0, active, escaped, pockets, 0));
        pockets[3] = 70; // 합 180 → 패배
        Assert.IsFalse(rules.HasMirageWon(MirageWinCondition.TeamGoldLow, 0, active, escaped, pockets, 0));
    }

    [Test]
    public void FewRelicsAndRichest()
    {
        MirageRoleRules rules = new MirageRoleRules(1f, 60, 2, 60);
        bool[] active = Active(4);
        bool[] escaped = Active(4);
        int[] pockets = { 100, 100, 20, 30, 0, 0, 0, 0 };
        Assert.IsTrue(rules.HasMirageWon(MirageWinCondition.FewRelics, 2, active, escaped, pockets, 1));
        Assert.IsFalse(rules.HasMirageWon(MirageWinCondition.FewRelics, 2, active, escaped, pockets, 2));
        Assert.IsFalse(rules.HasMirageWon(MirageWinCondition.MirageRichest, 0, active, escaped, pockets, 0), "같으면 1등 아님");
        pockets[0] = 101;
        Assert.IsTrue(rules.HasMirageWon(MirageWinCondition.MirageRichest, 0, active, escaped, pockets, 0));
    }

    [Test]
    public void MirageNotInRoomNeverWins()
    {
        MirageRoleRules rules = new MirageRoleRules(1f, 60, 2, 60);
        bool[] active = Active(4);
        Assert.IsFalse(rules.HasMirageWon(MirageWinCondition.FewRelics, 5, active, Active(4), new int[8], 0));
        Assert.IsFalse(rules.HasMirageWon(MirageWinCondition.FewRelics, MirageRoleRules.NoMirage, active, Active(4), new int[8], 0));
    }
}
