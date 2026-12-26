// =============================================================================
// ContractBookTests.cs
// 역할: 비밀 의뢰 장부(ContractBook)와 인원별 모드(CrewModeRules) 자동 테스트.
// 붙이는 곳: 붙이지 않는다. Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode에서 돌린다.
// =============================================================================
using NUnit.Framework;

public class ContractBookTests
{
    private static ContractRules Rules(float conflictChance) =>
        new ContractRules(2, 1, 2, 2, 4, 150, 40, conflictChance);

    private static readonly bool[] FourActive = { true, true, true, true, false, false, false, false };

    // 목표가 줄지 않는 인원 (원래 목표 숫자를 보는 테스트용)
    private static readonly bool[] TwoActive = { true, true, false, false, false, false, false, false };

    // 무엇이든 넉넉한 맵 (의뢰 종류를 거르지 않는 옛 테스트용)
    private static readonly ContractSupply Plenty = new ContractSupply(20, 20, 20, 20);

    [Test]
    public void Mode_ByPlayerCount()
    {
        Assert.AreEqual(CrewMode.Solo, CrewModeRules.ForPlayerCount(1));
        Assert.AreEqual(CrewMode.Coop, CrewModeRules.ForPlayerCount(2));
        Assert.AreEqual(CrewMode.Coop, CrewModeRules.ForPlayerCount(3));
        Assert.AreEqual(CrewMode.Mirage, CrewModeRules.ForPlayerCount(4));
        Assert.AreEqual(CrewMode.Mirage, CrewModeRules.ForPlayerCount(8));
        Assert.IsFalse(CrewModeRules.HasSecretContracts(CrewMode.Solo));
        Assert.IsTrue(CrewModeRules.HasSecretContracts(CrewMode.Coop));
        Assert.IsFalse(CrewModeRules.HasMirageRole(CrewMode.Coop));
        Assert.IsTrue(CrewModeRules.HasExileVote(CrewMode.Mirage));
    }

    [Test]
    public void Assign_SameSeedSameResult_AndKeepsExisting()
    {
        ContractBook a = new ContractBook(8, Rules(0.25f));
        ContractBook b = new ContractBook(8, Rules(0.25f));
        Assert.AreEqual(a.Assign(1, 1234, FourActive, Plenty), b.Assign(1, 1234, FourActive, Plenty));
        ContractKind first = a.GetKind(1);
        Assert.AreEqual(first, a.Assign(1, 999, FourActive, Plenty), "이미 받은 의뢰는 바뀌지 않는다");
    }

    [Test]
    public void Assign_AvoidsDuplicatesWhenPossible()
    {
        ContractBook book = new ContractBook(8, Rules(0f)); // 해가 없는 의뢰 5종에서만
        for (int slot = 0; slot < 4; slot++)
        {
            book.Assign(slot, 42, FourActive, Plenty); // 같은 씨앗이어도 남이 가진 종류는 피한다
        }
        for (int i = 0; i < 4; i++)
        {
            for (int j = i + 1; j < 4; j++)
            {
                Assert.AreNotEqual(book.GetKind(i), book.GetKind(j));
            }
        }
    }

    [Test]
    public void Assign_ConflictChanceOne_GivesConflictKind()
    {
        ContractBook book = new ContractBook(8, Rules(1f));
        ContractKind kind = book.Assign(0, 7, FourActive, Plenty);
        Assert.IsTrue(ContractKindInfo.ConflictsWithTeam(kind));
    }

    [Test]
    public void Record_OnlyMatchingEventsCount()
    {
        ContractBook book = new ContractBook(8, Rules(0f));
        // 원하는 종류가 나올 때까지 씨앗을 바꿔 본다 (테스트를 씨앗 결과에 묶지 않으려고)
        int slot = 0;
        for (int seed = 0; book.GetKind(slot) != ContractKind.OpenChests && seed < 200; seed++)
        {
            book.Clear(slot);
            book.Assign(slot, seed, TwoActive, Plenty);
        }
        Assert.AreEqual(ContractKind.OpenChests, book.GetKind(slot));
        Assert.IsFalse(book.Record(slot, ContractEvent.GemPicked, 1));
        Assert.IsTrue(book.Record(slot, ContractEvent.ChestOpened, 1));
        int[] pockets = new int[8];
        Assert.IsFalse(book.IsComplete(slot, pockets, TwoActive));
        book.Record(slot, ContractEvent.ChestOpened, 1);
        Assert.IsTrue(book.IsComplete(slot, pockets, TwoActive));
    }

    [Test]
    public void EndRichest_StrictlyMostGold()
    {
        ContractBook book = new ContractBook(8, Rules(1f));
        int slot = 2;
        for (int seed = 0; book.GetKind(slot) != ContractKind.EndRichest && seed < 200; seed++)
        {
            book.Clear(slot);
            book.Assign(slot, seed, FourActive, Plenty);
        }
        Assert.AreEqual(ContractKind.EndRichest, book.GetKind(slot));
        int[] pockets = { 50, 80, 100, 99, 500, 0, 0, 0 }; // 4번은 방에 없으니 세지 않는다
        Assert.IsTrue(book.IsComplete(slot, pockets, FourActive));
        pockets[1] = 100; // 같으면 실패
        Assert.IsFalse(book.IsComplete(slot, pockets, FourActive));
    }

    [Test]
    public void KeepGold_UsesTarget()
    {
        ContractBook book = new ContractBook(8, Rules(1f));
        int slot = 0;
        for (int seed = 0; book.GetKind(slot) != ContractKind.KeepGold && seed < 200; seed++)
        {
            book.Clear(slot);
            book.Assign(slot, seed, TwoActive, Plenty);
        }
        Assert.AreEqual(150, book.GetTarget(slot));
        int[] pockets = new int[8];
        pockets[0] = 149;
        Assert.IsFalse(book.IsComplete(slot, pockets, TwoActive));
        pockets[0] = 150;
        Assert.IsTrue(book.IsComplete(slot, pockets, TwoActive));
    }

    [Test]
    public void Clear_RemovesContract()
    {
        ContractBook book = new ContractBook(8, Rules(0f));
        book.Assign(3, 1, FourActive, Plenty);
        book.Clear(3);
        Assert.IsFalse(book.HasContract(3));
        Assert.IsFalse(book.IsComplete(3, new int[8], FourActive));
    }

    // 버그: 우상 조각이 모자란 넓은 맵에서도 "우상 조각 2개 줍기"가 나와 반드시 실패했다.
    [Test]
    public void Assign_NeverGivesContractTheMapCannotSatisfy()
    {
        ContractSupply noIdols = new ContractSupply(3, 2, 8, 0);
        ContractBook book = new ContractBook(8, Rules(0f));
        for (int seed = 0; seed < 500; seed++)
        {
            book.Clear(0);
            Assert.AreNotEqual(ContractKind.CollectIdolFragments, book.Assign(0, seed, FourActive, noIdols));
        }
    }

    [Test]
    public void Assign_LowersTargetSoOneCanBeLostToOthers()
    {
        ContractSupply twoIdols = new ContractSupply(3, 2, 8, 2);
        Assert.AreEqual(1, twoIdols.FitTarget(ContractKind.CollectIdolFragments, 2));
        Assert.AreEqual(2, twoIdols.FitTarget(ContractKind.OpenChests, 2));
        Assert.AreEqual(150, twoIdols.FitTarget(ContractKind.KeepGold, 150), "잔액 의뢰는 맵과 상관없다");
    }

    [Test]
    public void Assign_EmptyMap_FallsBackToGoldContract()
    {
        ContractBook book = new ContractBook(8, Rules(0f));
        ContractKind kind = book.Assign(0, 3, FourActive, new ContractSupply(0, 0, 0, 0));
        Assert.IsTrue(ContractKindInfo.IsJudgedAtEnd(kind));
    }

    [Test]
    public void CountRemaining_SkipsTakenThings()
    {
        LootKind[] kinds = { LootKind.RoughGem, LootKind.RoughGem, LootKind.IdolFragment, LootKind.OldCoins };
        RewardLedger ledger = new RewardLedger(new RewardRules(), 8, kinds, 2, 1, 5);
        ledger.TryClaimPickup(0, 0, out _);
        ledger.TryBeginChestOpen(0, 0, 0f);
        ledger.TryFinishChestOpen(0, 0, 10f, out _);
        ContractSupply left = ledger.CountRemaining();
        Assert.AreEqual(1, left.Gems);
        Assert.AreEqual(1, left.IdolFragments);
        Assert.AreEqual(1, left.Chests);
        Assert.AreEqual(1, left.Relics);
    }

    // 버그: 8명이어도 목표가 2명일 때와 같아, 골드 150 지키기를 100명 중 3명만 이뤘다.
    [TestCase(2, 150, 4, 2)]
    [TestCase(3, 150, 4, 2)]
    [TestCase(4, 110, 3, 1)]
    [TestCase(8, 50, 1, 1)]
    public void Target_FollowsCrewSize(int crew, int gold, int sell, int chests)
    {
        ContractRules rules = Rules(0f);
        Assert.AreEqual(gold, rules.TargetFor(ContractKind.KeepGold, crew));
        Assert.AreEqual(sell, rules.TargetFor(ContractKind.SellLoot, crew));
        Assert.AreEqual(chests, rules.TargetFor(ContractKind.OpenChests, crew));
        Assert.AreEqual(1, rules.TargetFor(ContractKind.DeliverRelics, crew), "0이 되지 않는다");
        Assert.AreEqual(0, rules.TargetFor(ContractKind.EndRichest, crew), "목표 숫자가 없는 의뢰");
    }

    // 방장이 둘일 때 받은 의뢰도, 여덟이 모이면 그 인원에 맞는 목표로 바뀐다. 종류와 진행은 그대로다.
    [Test]
    public void RefitTarget_ChangesOnlyTheTarget()
    {
        bool[] two = { true, true, false, false, false, false, false, false };
        bool[] eight = { true, true, true, true, true, true, true, true };
        ContractBook book = new ContractBook(8, Rules(1f));
        for (int seed = 0; book.GetKind(0) != ContractKind.KeepGold && seed < 200; seed++)
        {
            book.Clear(0);
            book.Assign(0, seed, two, Plenty);
        }
        Assert.AreEqual(150, book.GetTarget(0));
        Assert.IsTrue(book.RefitTarget(0, eight, Plenty));
        Assert.AreEqual(50, book.GetTarget(0));
        Assert.AreEqual(ContractKind.KeepGold, book.GetKind(0));
        Assert.IsFalse(book.RefitTarget(0, eight, Plenty), "바뀐 것이 없으면 알리지 않는다");
        Assert.IsTrue(book.RefitTarget(0, two, Plenty), "사람이 나가면 다시 오른다");
        Assert.AreEqual(150, book.GetTarget(0));
        Assert.IsFalse(book.RefitTarget(5, eight, Plenty), "의뢰가 없는 칸");
    }
}
