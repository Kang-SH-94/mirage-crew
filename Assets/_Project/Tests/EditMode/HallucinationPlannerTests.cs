// =============================================================================
// HallucinationPlannerTests.cs  (자동 테스트, 에디터 전용)
// 역할: 환각 배정 규칙(HallucinationPlanner)이 약속대로 동작하는지 자동으로 확인한다.
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
//
// 테스트는 게임 빌드에 들어가지 않는다 (용량 0).
// 규칙을 바꾸다 실수하면 여기서 빨간 불이 켜진다. (CLAUDE.md 1번: 핵심 규칙에는 자동 테스트)
// =============================================================================
using System.Collections.Generic;
using NUnit.Framework;

public class HallucinationPlannerTests
{
    // 테스트 맵과 같은 크기: 진짜 함정 4개, 가짜 함정 후보 5곳, 가짜 보물 후보 4곳
    private const int RealTraps = 4;
    private const int TrapSpots = 5;
    private const int TreasureSpots = 4;

    private static HallucinationRules DefaultRules()
    {
        return new HallucinationRules(0.5f, 0.25f, 1, 2, 1, 2);
    }

    [Test]
    public void SameSeed_GivesSamePlan()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            HallucinationPlan a = HallucinationPlanner.CreatePlan(seed, DefaultRules(), HallucinationForceMode.Random, RealTraps, TrapSpots, TreasureSpots);
            HallucinationPlan b = HallucinationPlanner.CreatePlan(seed, DefaultRules(), HallucinationForceMode.Random, RealTraps, TrapSpots, TreasureSpots);

            Assert.AreEqual(a.IsHallucinating, b.IsHallucinating, "seed " + seed);
            CollectionAssert.AreEqual(a.HiddenRealTrapIndices, b.HiddenRealTrapIndices, "seed " + seed);
            CollectionAssert.AreEqual(a.FakeTrapSpotIndices, b.FakeTrapSpotIndices, "seed " + seed);
            CollectionAssert.AreEqual(a.FakeTreasureSpotIndices, b.FakeTreasureSpotIndices, "seed " + seed);
        }
    }

    [Test]
    public void AlwaysOff_NeverHallucinates()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            HallucinationPlan plan = HallucinationPlanner.CreatePlan(seed, DefaultRules(), HallucinationForceMode.AlwaysOff, RealTraps, TrapSpots, TreasureSpots);
            Assert.IsFalse(plan.IsHallucinating);
            Assert.AreEqual(0, plan.HiddenRealTrapIndices.Count);
            Assert.AreEqual(0, plan.FakeTrapSpotIndices.Count);
            Assert.AreEqual(0, plan.FakeTreasureSpotIndices.Count);
        }
    }

    [Test]
    public void AlwaysOn_HallucinatesWithCountsInRange()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            HallucinationPlan plan = HallucinationPlanner.CreatePlan(seed, DefaultRules(), HallucinationForceMode.AlwaysOn, RealTraps, TrapSpots, TreasureSpots);
            Assert.IsTrue(plan.IsHallucinating);
            Assert.AreEqual(1, plan.HiddenRealTrapIndices.Count, "함정 4개 × 0.25 = 1개 숨김");
            Assert.That(plan.FakeTrapSpotIndices.Count, Is.InRange(1, 2));
            Assert.That(plan.FakeTreasureSpotIndices.Count, Is.InRange(1, 2));
        }
    }

    [Test]
    public void PickedIndices_AreUniqueAndInRange()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            HallucinationPlan plan = HallucinationPlanner.CreatePlan(seed, new HallucinationRules(1f, 0.75f, 3, 5, 2, 4),
                HallucinationForceMode.Random, RealTraps, TrapSpots, TreasureSpots);
            AssertUniqueInRange(plan.HiddenRealTrapIndices, RealTraps);
            AssertUniqueInRange(plan.FakeTrapSpotIndices, TrapSpots);
            AssertUniqueInRange(plan.FakeTreasureSpotIndices, TreasureSpots);
        }
    }

    [Test]
    public void Chance_IsRoughlyFiftyPercent()
    {
        // 1000번 굴리면 50% 근처(40~60%)에 있어야 한다. 정확히 50%일 필요는 없다.
        int hallucinated = 0;
        for (int seed = 0; seed < 1000; seed++)
        {
            if (HallucinationPlanner.CreatePlan(seed, DefaultRules(), HallucinationForceMode.Random, RealTraps, TrapSpots, TreasureSpots).IsHallucinating)
            {
                hallucinated++;
            }
        }
        Assert.That(hallucinated, Is.InRange(400, 600));
    }

    [Test]
    public void FakeCounts_NeverExceedAvailableSpots()
    {
        // 후보 자리가 1곳뿐이면 최대 5개를 원해도 1개만 나온다.
        HallucinationPlan plan = HallucinationPlanner.CreatePlan(7, new HallucinationRules(1f, 0.25f, 5, 5, 5, 5),
            HallucinationForceMode.AlwaysOn, RealTraps, 1, 1);
        Assert.AreEqual(1, plan.FakeTrapSpotIndices.Count);
        Assert.AreEqual(1, plan.FakeTreasureSpotIndices.Count);
    }

    [Test]
    public void NoTrapsOrSpots_DoesNotBreak()
    {
        HallucinationPlan plan = HallucinationPlanner.CreatePlan(3, DefaultRules(), HallucinationForceMode.AlwaysOn, 0, 0, 0);
        Assert.IsTrue(plan.IsHallucinating);
        Assert.AreEqual(0, plan.HiddenRealTrapIndices.Count);
        Assert.AreEqual(0, plan.FakeTrapSpotIndices.Count);
        Assert.AreEqual(0, plan.FakeTreasureSpotIndices.Count);
    }

    [TestCase(4, 0.25f, 1)]
    [TestCase(4, 0f, 0)]
    [TestCase(2, 0.1f, 1)]  // 0.2개지만 비율이 0보다 크면 최소 1개
    [TestCase(10, 0.25f, 3)] // 2.5개 → 반올림 3개
    [TestCase(3, 1f, 3)]
    [TestCase(0, 0.5f, 0)]
    public void HiddenTrapCount_FollowsRatio(int traps, float ratio, int expected)
    {
        Assert.AreEqual(expected, HallucinationPlanner.GetHiddenTrapCount(traps, ratio));
    }

    private static void AssertUniqueInRange(IReadOnlyList<int> indices, int total)
    {
        HashSet<int> seen = new HashSet<int>();
        for (int i = 0; i < indices.Count; i++)
        {
            Assert.That(indices[i], Is.InRange(0, total - 1));
            Assert.IsTrue(seen.Add(indices[i]), "같은 번호가 두 번 뽑혔다: " + indices[i]);
        }
    }

    [Test]
    public void FakeFence_SameSeed_SameResult_AndInRange()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            int[] a = HallucinationPlanner.PickFakeFenceSpots(seed, 3, 0.6f);
            int[] b = HallucinationPlanner.PickFakeFenceSpots(seed, 3, 0.6f);
            CollectionAssert.AreEqual(a, b);
            Assert.LessOrEqual(a.Length, 1);
            if (a.Length == 1)
            {
                Assert.That(a[0], Is.InRange(0, 2));
            }
        }
    }

    [Test]
    public void FakeFence_NoSpotsOrZeroChance_GivesNothing()
    {
        Assert.AreEqual(0, HallucinationPlanner.PickFakeFenceSpots(5, 0, 1f).Length);
        Assert.AreEqual(0, HallucinationPlanner.PickFakeFenceSpots(5, 4, 0f).Length);
        Assert.AreEqual(1, HallucinationPlanner.PickFakeFenceSpots(5, 4, 1f).Length);
    }
}
