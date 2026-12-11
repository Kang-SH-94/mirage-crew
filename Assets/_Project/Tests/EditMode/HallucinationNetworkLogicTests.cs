// =============================================================================
// HallucinationNetworkLogicTests.cs  (자동 테스트, 에디터 전용)
// 역할: 멀티용 환각 도움 계산이 약속대로 동작하는지 확인한다.
//   - 플레이어마다 다른 씨앗 (HallucinationSeeds)
//   - 숨은 값 섞기/되돌리기 (HiddenValueMask)
// 실행: Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode → Run All(모두 실행)
// =============================================================================
using System.Collections.Generic;
using NUnit.Framework;

public class HallucinationNetworkLogicTests
{
    [Test]
    public void PlayerSeed_IsStableForSameInputs()
    {
        Assert.AreEqual(HallucinationSeeds.ForPlayer(1234, 3), HallucinationSeeds.ForPlayer(1234, 3));
    }

    [Test]
    public void PlayerSeed_DiffersBetweenPlayers()
    {
        // 8명 모두 서로 다른 씨앗이어야 환각이 사람마다 따로 굴러간다.
        HashSet<int> seeds = new HashSet<int>();
        for (ulong player = 0; player < 8; player++)
        {
            seeds.Add(HallucinationSeeds.ForPlayer(98765, player));
        }
        Assert.AreEqual(8, seeds.Count);
    }

    [Test]
    public void PlayerSeed_IsNeverZeroOrNegative()
    {
        for (int region = -50; region < 50; region++)
        {
            for (ulong player = 0; player < 8; player++)
            {
                Assert.Greater(HallucinationSeeds.ForPlayer(region, player), 0);
            }
        }
    }

    [Test]
    public void PlayerSeeds_GiveDifferentHallucinationRolls()
    {
        // 50% 확률이면 8명이 100개 지역에서 "모두 같은 결과"만 나올 리 없다.
        HallucinationRules rules = new HallucinationRules(0.5f, 0.25f, 1, 2, 1, 2);
        int regionsWithMixedResults = 0;
        for (int region = 1; region <= 100; region++)
        {
            int hallucinating = 0;
            for (ulong player = 0; player < 8; player++)
            {
                HallucinationPlan plan = HallucinationPlanner.CreatePlan(HallucinationSeeds.ForPlayer(region, player),
                    rules, HallucinationForceMode.Random, 4, 5, 4);
                if (plan.IsHallucinating)
                {
                    hallucinating++;
                }
            }
            if (hallucinating > 0 && hallucinating < 8)
            {
                regionsWithMixedResults++;
            }
        }
        Assert.Greater(regionsWithMixedResults, 80);
    }

    [Test]
    public void Mask_RoundTrips()
    {
        HiddenValueMask mask = new HiddenValueMask(42);
        for (int id = 0; id < 100; id++)
        {
            for (int value = 0; value < 4; value++)
            {
                Assert.AreEqual(value, mask.Unmask(mask.Mask(value, id), id));
            }
        }
    }

    [Test]
    public void Mask_HidesSmallValues()
    {
        // 섞인 값이 원래 작은 값(0~3) 그대로 보이면 안 된다.
        HiddenValueMask mask = new HiddenValueMask(7);
        int plainLooking = 0;
        for (int id = 1; id <= 100; id++)
        {
            int masked = mask.Mask(1, id);
            if (masked >= 0 && masked <= 3)
            {
                plainLooking++;
            }
        }
        Assert.Less(plainLooking, 3);
    }

    [Test]
    public void Mask_ChangesWithNewSeed()
    {
        HiddenValueMask mask = new HiddenValueMask(1);
        int first = mask.Mask(1, 10);
        mask.Reseed(2);
        Assert.AreNotEqual(first, mask.Mask(1, 10));
    }
}
