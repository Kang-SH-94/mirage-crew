// =============================================================================
// CoopCarryStateTests.cs  (자동 테스트, 에디터 전용)
// 역할: 협동 석상 규칙(둘이 잡아야 들림, 한쪽이 놓으면 떨어짐, 나눠 받음)을 확인한다.
// 실행: Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
// =============================================================================
using NUnit.Framework;

public class CoopCarryStateTests
{
    [Test]
    public void OnePerson_CannotLift()
    {
        CoopCarryState state = new CoopCarryState();
        Assert.IsTrue(state.TryGrab(1));
        Assert.IsFalse(state.IsLifted, "한 명만으로는 안 들린다");
    }

    [Test]
    public void TwoPeople_Lift_ThirdCannotJoin()
    {
        CoopCarryState state = new CoopCarryState();
        state.TryGrab(1);
        Assert.IsTrue(state.TryGrab(2));
        Assert.IsTrue(state.IsLifted);
        Assert.IsFalse(state.TryGrab(3), "자리는 두 곳뿐");
    }

    [Test]
    public void SamePerson_CannotGrabTwice()
    {
        CoopCarryState state = new CoopCarryState();
        state.TryGrab(1);
        Assert.IsFalse(state.TryGrab(1));
        Assert.AreEqual(1, state.HolderCount);
    }

    [Test]
    public void OneReleases_WhileLifted_DropsForBoth()
    {
        CoopCarryState state = new CoopCarryState();
        state.TryGrab(1);
        state.TryGrab(2);
        Assert.IsTrue(state.Release(2, out bool wasLifted));
        Assert.IsTrue(wasLifted);
        Assert.AreEqual(0, state.HolderCount, "한쪽만 들고 있을 수 없다");
    }

    [Test]
    public void Release_WhileWaiting_OnlyRemovesThatPerson()
    {
        CoopCarryState state = new CoopCarryState();
        state.TryGrab(1);
        Assert.IsTrue(state.Release(1, out bool wasLifted));
        Assert.IsFalse(wasLifted);
        Assert.IsFalse(state.Release(1, out _), "잡지 않은 사람의 놓기는 무시");
    }

    [Test]
    public void TooFarApart_ShouldDrop_OnlyWhenLifted()
    {
        CoopCarryState state = new CoopCarryState();
        state.TryGrab(1);
        Assert.IsFalse(state.ShouldDrop(99f, 5f), "들리기 전에는 떨어질 것이 없다");
        state.TryGrab(2);
        Assert.IsFalse(state.ShouldDrop(4f, 5f));
        Assert.IsTrue(state.ShouldDrop(6f, 5f));
    }

    [Test]
    public void Deliver_RequiresLift_AndOnlyOnce()
    {
        CoopCarryState state = new CoopCarryState();
        Assert.IsFalse(state.TryDeliver());
        state.TryGrab(1);
        state.TryGrab(2);
        Assert.IsTrue(state.TryDeliver());
        Assert.IsFalse(state.TryDeliver(), "두 번 받을 수 없다");
        Assert.IsFalse(state.TryGrab(1), "도착한 석상은 다시 못 든다");
    }

    [Test]
    public void Share_AlwaysSumsToTotal()
    {
        for (int total = 0; total < 40; total++)
        {
            int sum = CoopCarryState.GetShare(total, 2, 0) + CoopCarryState.GetShare(total, 2, 1);
            Assert.AreEqual(total, sum);
        }
        Assert.AreEqual(0, CoopCarryState.GetShare(100, 0, 0));
    }

    [Test]
    public void Reset_ClearsEverything()
    {
        CoopCarryState state = new CoopCarryState();
        state.TryGrab(1);
        state.TryGrab(2);
        state.TryDeliver();
        state.Reset();
        Assert.IsFalse(state.IsDelivered);
        Assert.AreEqual(0, state.HolderCount);
    }
}
