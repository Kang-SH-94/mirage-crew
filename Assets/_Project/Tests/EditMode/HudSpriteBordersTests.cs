// =============================================================================
// HudSpriteBordersTests.cs
// 역할: 늘려 쓰는 HUD·가방 창 그림이 9칸 나누기 경계를 갖는지 확인한다 (HudSpriteBorders).
// 버그 (2026-12-13): 가방 창 큰 판·바늘땀의 경계가 0으로 읽혀 창 테두리가 흐린 타원과 바둑판 무늬가 됐다.
// =============================================================================
using NUnit.Framework;

public class HudSpriteBordersTests
{
    [TestCase(HudSpriteBorders.BagPanel)]
    [TestCase(HudSpriteBorders.BagStitch)]
    [TestCase(HudSpriteBorders.BagSlotShade)]
    [TestCase(HudSpriteBorders.Panel)]
    [TestCase(HudSpriteBorders.PanelFrame)]
    [TestCase(HudSpriteBorders.Bar)]
    public void StretchedSprites_HaveNineSliceBorder(string name)
    {
        Assert.That(HudSpriteBorders.BorderPixels(name), Is.GreaterThan(0));
    }

    [Test]
    public void BagPanelBorder_IsItsCornerRadius()
    {
        // 경계가 모서리보다 작으면 둥근 모서리 일부가 늘어나 찌그러진다
        Assert.That(HudSpriteBorders.BorderPixels(HudSpriteBorders.BagPanel), Is.EqualTo(HudSpriteBorders.BagPanelRadius));
    }

    [Test]
    public void Icons_HaveNoBorder()
    {
        Assert.That(HudSpriteBorders.BorderPixels("hud_coin"), Is.EqualTo(0));
        Assert.That(HudSpriteBorders.BorderPixels("bag_weave"), Is.EqualTo(0));
    }
}
