// =============================================================================
// EscapeKeyRoutingTests.cs
// 역할: Esc 키 순서 규칙(EscapeKeyRouting)을 확인한다. 가방 창이 열린 채 Esc를 누르면 가방만 닫히고 옵션 메뉴는 안 열려야 한다.
// 실행: Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode → Run All(모두 실행)
// =============================================================================
using NUnit.Framework;

public class EscapeKeyRoutingTests
{
    [Test]
    public void BagOpen_EscDoesNotOpenOptions()
    {
        // 옵션 메뉴가 가방보다 먼저 Esc를 본 경우: 가방이 아직 열려 있다.
        Assert.IsFalse(EscapeKeyRouting.OptionsMenuMayToggle(false, true, false, false));
    }

    [Test]
    public void BagClosedByEscThisFrame_EscDoesNotOpenOptions()
    {
        // 가방이 먼저 Esc로 닫힌 경우: 이제 열린 창은 없지만 이번 Esc는 이미 쓰였다 (예전 버그).
        Assert.IsFalse(EscapeKeyRouting.OptionsMenuMayToggle(false, false, true, false));
    }

    [Test]
    public void NothingOpen_EscOpensOptions()
    {
        Assert.IsTrue(EscapeKeyRouting.OptionsMenuMayToggle(false, false, false, false));
    }

    [Test]
    public void OptionsOpen_EscClosesOptions()
    {
        Assert.IsTrue(EscapeKeyRouting.OptionsMenuMayToggle(true, true, false, false));
    }

    [Test]
    public void Rebinding_EscIsBlocked()
    {
        Assert.IsFalse(EscapeKeyRouting.OptionsMenuMayToggle(true, false, false, true));
    }
}
