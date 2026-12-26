// =============================================================================
// DeadEndPolicyTests.cs
// 역할: 막다른 길은 이유(보물, 숨을 곳, 분필 표시)가 있어야 한다는 규칙(DeadEndPolicy)을 지킨다.
//       2026-12-13 테스트 지적: "길이 막힐 이유가 없으면 막히면 안 돼".
// =============================================================================
using NUnit.Framework;

public class DeadEndPolicyTests
{
    [Test]
    public void DeadEndWithoutReason_IsReported()
    {
        var names = new[] { "창고 방", "돌로 막힌 구멍" };
        var reasons = new[] { DeadEndReason.Treasure, DeadEndReason.None };
        var bad = DeadEndPolicy.FindUnexplained(names, reasons);
        Assert.AreEqual(1, bad.Count);
        Assert.AreEqual("돌로 막힌 구멍", bad[0]);
    }

    [Test]
    public void MissingReason_CountsAsUnexplained()
    {
        var bad = DeadEndPolicy.FindUnexplained(new[] { "a", "b" }, new[] { DeadEndReason.HidingPlace });
        Assert.AreEqual(1, bad.Count);
        Assert.AreEqual("b", bad[0]);
    }

    [Test]
    public void AllExplained_ReportsNothing()
    {
        var bad = DeadEndPolicy.FindUnexplained(new[] { "a", "b", "c" },
            new[] { DeadEndReason.Treasure, DeadEndReason.HidingPlace, DeadEndReason.ChalkMarked });
        Assert.AreEqual(0, bad.Count);
    }
}
