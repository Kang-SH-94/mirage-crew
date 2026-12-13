// =============================================================================
// HandUseRulesTests.cs
// 역할: HandUseRules(한 손 / 두 손 동작 구분)가 정한 대로 도는지 확인한다.
// =============================================================================
using NUnit.Framework;

public class HandUseRulesTests
{
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(6)]
    public void TwoHandPoses_AreTwoHanded(int pose)
    {
        Assert.IsTrue(HandUseRules.IsTwoHandPose(pose));
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(7)]
    [TestCase(8)]
    public void OneHandPoses_AreNotTwoHanded(int pose)
    {
        Assert.IsFalse(HandUseRules.IsTwoHandPose(pose));
    }

    [Test]
    public void PoseNumberIsIgnoredWhenNoPoseIsActive()
    {
        Assert.IsFalse(HandUseRules.AreBothHandsBusy(false, 4, false, false));
    }

    [Test]
    public void LadderAndCarryBusyBothHands()
    {
        Assert.IsTrue(HandUseRules.AreBothHandsBusy(false, 0, true, false));
        Assert.IsTrue(HandUseRules.AreBothHandsBusy(false, 0, false, true));
    }

    [Test]
    public void ThrowingStoneKeepsHandsFree()
    {
        Assert.IsFalse(HandUseRules.AreBothHandsBusy(true, 8, false, false));
    }
}
