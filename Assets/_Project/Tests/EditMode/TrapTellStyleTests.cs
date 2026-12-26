// =============================================================================
// TrapTellStyleTests.cs
// 역할: 지역 이름에서 랜턴 단서 모양을 고르는 규칙(TrapTellStyleRules)을 지킨다.
//       동굴에 풀·자갈 단서가 나오면 안 된다는 테스트 지적(2026-12-13) 때문에 만든 규칙이다.
// =============================================================================
using NUnit.Framework;

public class TrapTellStyleTests
{
    [TestCase("Region_WideCave", false, TrapTellStyle.Cave)]
    [TestCase("Region_Cave", true, TrapTellStyle.Cave)]
    [TestCase("Region_WideDungeon", true, TrapTellStyle.Stone)]
    [TestCase("Region_Ruins", false, TrapTellStyle.Stone)]
    [TestCase("Region_SaltFlats", false, TrapTellStyle.Salt)]
    [TestCase("Region_SporeBog", false, TrapTellStyle.Bog)]
    [TestCase("Region_Mine", true, TrapTellStyle.Mine)]
    [TestCase("Region_WideCanyon", false, TrapTellStyle.Grass)]
    public void RegionName_PicksThemeStyle(string name, bool indoor, TrapTellStyle expected)
    {
        Assert.AreEqual(expected, TrapTellStyleRules.FromRegionName(name, indoor));
    }

    [Test]
    public void UnknownNameIndoors_NeverUsesGrass()
    {
        Assert.AreEqual(TrapTellStyle.Stone, TrapTellStyleRules.FromRegionName("Whatever", true));
        Assert.AreEqual(TrapTellStyle.Stone, TrapTellStyleRules.FromRegionName(null, true));
    }

    [Test]
    public void UnknownNameOutdoors_UsesGrass()
    {
        Assert.AreEqual(TrapTellStyle.Grass, TrapTellStyleRules.FromRegionName("TrapGallery", false));
    }
}
