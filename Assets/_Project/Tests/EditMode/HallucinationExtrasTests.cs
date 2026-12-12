// =============================================================================
// HallucinationExtrasTests.cs
// 역할: "환각자 눈에만 보이는 진짜 숨은 보물"과 "정상인의 착시" 자리 고르기 자동 테스트.
// 붙이는 곳: 붙이지 않는다. Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode에서 돌린다.
// =============================================================================
using NUnit.Framework;

public class HallucinationExtrasTests
{
    [Test]
    public void SecretTreasure_NeverOnUsedSpot()
    {
        int[] used = { 0, 2 };
        for (int seed = 1; seed < 300; seed++)
        {
            int spot = HallucinationPlanner.PickSecretTreasureSpot(seed, 4, used, 1f);
            Assert.IsTrue(spot == 1 || spot == 3, "가짜 보물 자리와 겹치면 안 된다: " + spot);
        }
    }

    [Test]
    public void SecretTreasure_NoneWhenChanceZeroOrNoFreeSpot()
    {
        Assert.AreEqual(-1, HallucinationPlanner.PickSecretTreasureSpot(5, 4, new int[0], 0f));
        Assert.AreEqual(-1, HallucinationPlanner.PickSecretTreasureSpot(5, 2, new[] { 0, 1 }, 1f));
        Assert.AreEqual(-1, HallucinationPlanner.PickSecretTreasureSpot(5, 0, null, 1f));
    }

    [Test]
    public void SecretTreasure_SameSeedSameSpot()
    {
        int[] used = { 1 };
        Assert.AreEqual(HallucinationPlanner.PickSecretTreasureSpot(77, 6, used, 0.5f),
            HallucinationPlanner.PickSecretTreasureSpot(77, 6, used, 0.5f));
    }

    [Test]
    public void Misperception_InRangeAndRespectsChance()
    {
        int hits = 0;
        for (int seed = 1; seed <= 1000; seed++)
        {
            int spot = HallucinationPlanner.PickMisperceptionSpot(seed, 5, 0.2f);
            if (spot >= 0)
            {
                hits++;
                Assert.Less(spot, 5);
            }
        }
        // 20% 근처 (씨앗 1000개, 넉넉한 범위)
        Assert.That(hits, Is.InRange(120, 280));
        Assert.AreEqual(-1, HallucinationPlanner.PickMisperceptionSpot(3, 5, 0f));
        Assert.AreEqual(-1, HallucinationPlanner.PickMisperceptionSpot(3, 0, 1f));
    }
}
