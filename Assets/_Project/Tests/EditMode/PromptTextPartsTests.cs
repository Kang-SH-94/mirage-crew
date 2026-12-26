// =============================================================================
// PromptTextPartsTests.cs
// 역할: 상호작용 안내 글을 "키 그림 + 동작 글"로 나누는 규칙(PromptTextParts)을 네 언어로 지킨다.
// 붙이는 곳: EditMode 테스트 (Unity Test Runner, 자동 검사 Regression check).
// =============================================================================
using NUnit.Framework;

public class PromptTextPartsTests
{
    [TestCase("[{0}] 줍기", false, "줍기")]
    [TestCase("[길게 {0}] 상자 열기", true, "상자 열기")]
    [TestCase("[Hold {0}] Open chest", true, "Open chest")]
    [TestCase("[{0}長押し] 箱を開ける", true, "箱を開ける")]
    [TestCase("[长按{0}] 打开箱子", true, "打开箱子")]
    [TestCase("[{0}] Pick up wood", false, "Pick up wood")]
    public void SplitsKeyAndVerb(string text, bool hold, string verb)
    {
        PromptTextParts.Split(text, out bool hasKey, out bool isHold, out string outVerb);
        Assert.IsTrue(hasKey);
        Assert.AreEqual(hold, isHold);
        Assert.AreEqual(verb, outVerb);
    }

    [Test]
    public void TextWithoutBracket_IsAllVerb()
    {
        PromptTextParts.Split("건너뛰기에 냈다", out bool hasKey, out bool isHold, out string verb);
        Assert.IsFalse(hasKey);
        Assert.IsFalse(isHold);
        Assert.AreEqual("건너뛰기에 냈다", verb);
    }
}
