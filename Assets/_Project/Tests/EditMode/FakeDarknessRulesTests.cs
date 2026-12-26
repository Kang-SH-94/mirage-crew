// =============================================================================
// FakeDarknessRulesTests.cs
// 역할: "어둠을 판·칠로 흉내 내지 않는다" 점검 기준(FakeDarknessRules)을 지킨다.
//       2026-12-13 사용자 규칙: "어둡게 보이려고 판을 세우거나 하는건 하지 말아줘 빛으로 해".
// =============================================================================
using NUnit.Framework;

public class FakeDarknessRulesTests
{
    [Test]
    public void UnlitNearBlack_IsFake_EvenWhenSmall()
    {
        // 예전 굴 안쪽 어둠 판 색 (0.035, 0.028, 0.024)
        float l = FakeDarknessRules.Luminance(0.035f, 0.028f, 0.024f);
        Assert.IsTrue(FakeDarknessRules.IsFakeDarkness(l, true, 0.1f, 0.1f, 0f));
    }

    [Test]
    public void LitNearBlackLargePanel_IsFake()
    {
        // 예전 갱도 뒤 검은 상자 (2.6m × 2.9m × 1.6m, #0E0E12 정도)
        float l = FakeDarknessRules.Luminance(0.055f, 0.055f, 0.07f);
        Assert.IsTrue(FakeDarknessRules.IsFakeDarkness(l, false, 2.6f, 2.9f, 1.6f));
    }

    [Test]
    public void LitNearBlackSmallDetail_IsFine()
    {
        // 가면 눈, 판자 틈, 3cm 독침 구멍
        float l = FakeDarknessRules.Luminance(0.055f, 0.055f, 0.07f);
        Assert.IsFalse(FakeDarknessRules.IsFakeDarkness(l, false, 0.03f, 0.032f, 0.032f));
        Assert.IsFalse(FakeDarknessRules.IsFakeDarkness(l, false, 0.78f, 0.008f, 0.002f));
    }

    [Test]
    public void OrdinaryRockColor_IsFine()
    {
        float l = FakeDarknessRules.Luminance(0.45f, 0.4f, 0.36f);
        Assert.IsFalse(FakeDarknessRules.IsFakeDarkness(l, false, 3f, 3f, 3f));
        Assert.IsFalse(FakeDarknessRules.IsFakeDarkness(l, true, 3f, 3f, 3f));
    }

    [Test]
    public void FlatPanel_UsesItsTwoSides()
    {
        Assert.AreEqual(2f, FakeDarknessRules.LargestFaceArea(1f, 0f, 2f), 1e-4f);
        Assert.AreEqual(6f, FakeDarknessRules.LargestFaceArea(1f, 2f, 3f), 1e-4f);
    }
}
