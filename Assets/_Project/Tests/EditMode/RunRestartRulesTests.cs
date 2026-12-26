// =============================================================================
// RunRestartRulesTests.cs
// 역할: 혼자 하기에서 원정이 실패하면 씬을 통째로 다시 불러와 "완전 처음 상태"가 되는지 지킨다.
//       2026-12-13 사용자: "죽었을 때는 완전 처음 상태로 되돌려" (태운 빛먹이·켠 화로가 그대로 남던 문제).
// =============================================================================
using NUnit.Framework;

public class RunRestartRulesTests
{
    [Test]
    public void Solo_ReloadsWholeScene()
    {
        Assert.IsTrue(RunRestartRules.ReloadSceneOnFailure(false));
    }

    [Test]
    public void InRoom_DoesNotReloadAlone()
    {
        Assert.IsFalse(RunRestartRules.ReloadSceneOnFailure(true));
    }
}
