// =============================================================================
// LootHoldInfoTests.cs  (자동 테스트, 에디터 전용)
// 역할: 보물 크기·무게 표(LootHoldInfo)가 약속대로인지 확인한다.
// 실행: Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
// =============================================================================
using NUnit.Framework;

public class LootHoldInfoTests
{
    [Test]
    public void OnlyBagTreasures_AreHoldable()
    {
        Assert.IsFalse(LootHoldInfo.IsHoldable(LootKind.OldCoins), "동전은 줍자마자 골드");
        Assert.IsFalse(LootHoldInfo.IsHoldable(LootKind.ExplorerPouch));
        Assert.IsTrue(LootHoldInfo.IsHoldable(LootKind.RoughGem));
        Assert.IsTrue(LootHoldInfo.IsHoldable(LootKind.IdolFragment));
    }

    [Test]
    public void EveryKind_IsBiggerThanBefore()
    {
        foreach (LootKind kind in System.Enum.GetValues(typeof(LootKind)))
        {
            Assert.GreaterOrEqual(LootHoldInfo.GetWorldScale(kind), 2f, kind + " 크기를 키워야 멀리서 보인다");
        }
    }

    [Test]
    public void HeavierTreasure_IsSlowerAndThrowsShorter()
    {
        Assert.Less(LootHoldInfo.GetCarrySpeedMultiplier(LootKind.IdolFragment), LootHoldInfo.GetCarrySpeedMultiplier(LootKind.RoughGem));
        Assert.Less(LootHoldInfo.GetThrowPower(LootKind.IdolFragment), LootHoldInfo.GetThrowPower(LootKind.RoughGem));
        foreach (LootKind kind in System.Enum.GetValues(typeof(LootKind)))
        {
            float speed = LootHoldInfo.GetCarrySpeedMultiplier(kind);
            Assert.That(speed, Is.GreaterThan(0.3f).And.LessThanOrEqualTo(1f), "너무 느리면 답답하다");
        }
    }

    [Test]
    public void GemCluster_SitsOnItsBase_WhenDropped()
    {
        // 원석 다발을 옆으로 눕히면 결정이 허공에 떠 보였다 (2026-12-13 테스트 지적)
        Assert.IsFalse(LootHoldInfo.LiesOnSideWhenDropped(LootKind.RoughGem));
        Assert.IsTrue(LootHoldInfo.LiesOnSideWhenDropped(LootKind.IdolFragment));
    }
}
