// =============================================================================
// StoneEquipRulesTests.cs  (자동 테스트, 에디터 전용)
// 역할: 돌은 손에 들었을 때만 던질 수 있다는 규칙(StoneEquipRules)을 확인한다.
// =============================================================================
using NUnit.Framework;

public class StoneEquipRulesTests
{
    [Test]
    public void CannotEquipWithoutStones()
    {
        Assert.IsFalse(StoneEquipRules.CanEquip(0));
        Assert.IsTrue(StoneEquipRules.CanEquip(1));
    }

    [Test]
    public void CannotThrowUnlessEquipped()
    {
        Assert.IsFalse(StoneEquipRules.CanThrow(false, 3), "돌이 있어도 안 들었으면 못 던진다");
        Assert.IsTrue(StoneEquipRules.CanThrow(true, 3));
    }

    [Test]
    public void CannotThrowWhenOutOfStones()
    {
        Assert.IsFalse(StoneEquipRules.CanThrow(true, 0), "들고 있어도 돌이 없으면 못 던진다");
    }
}
