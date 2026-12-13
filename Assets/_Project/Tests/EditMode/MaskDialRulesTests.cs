// =============================================================================
// MaskDialRulesTests.cs  (자동 테스트, 에디터 전용)
// 역할: 유적 가면 무늬 퍼즐 규칙(MaskDialRules)이 약속대로 되는지 확인한다.
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
// =============================================================================
using System;
using NUnit.Framework;

public class MaskDialRulesTests
{
    [Test]
    public void Answer_HasThreeValidSymbols_AndAtMostOneStartingSymbol()
    {
        for (int seed = 1; seed <= 300; seed++)
        {
            int[] answer = MaskDialRules.PickAnswer(new Random(seed));
            Assert.AreEqual(MaskDialRules.SlotCount, answer.Length);
            int zeros = 0;
            foreach (int symbol in answer)
            {
                Assert.That(symbol, Is.InRange(0, MaskDialRules.SymbolCount - 1));
                if (symbol == 0)
                {
                    zeros++;
                }
            }
            Assert.LessOrEqual(zeros, 1, "처음 무늬 그대로인 칸이 2개 이상이면 너무 쉽다");
        }
    }

    [Test]
    public void FalseHint_DiffersInExactlyTwoSlots()
    {
        for (int seed = 1; seed <= 300; seed++)
        {
            Random random = new Random(seed);
            int[] answer = MaskDialRules.PickAnswer(random);
            int[] hint = MaskDialRules.MakeFalseHint(answer, random);
            int different = 0;
            for (int i = 0; i < answer.Length; i++)
            {
                Assert.That(hint[i], Is.InRange(0, MaskDialRules.SymbolCount - 1));
                if (hint[i] != answer[i])
                {
                    different++;
                }
            }
            Assert.AreEqual(MaskDialRules.FalseSlotCount, different);
        }
    }

    [Test]
    public void FalseHint_DoesNotChangeAnswer()
    {
        int[] answer = { 1, 2, 3 };
        MaskDialRules.MakeFalseHint(answer, new Random(5));
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, answer);
    }

    [Test]
    public void IsSolved_OnlyWhenAllMatch()
    {
        int[] answer = { 1, 0, 3 };
        Assert.IsTrue(MaskDialRules.IsSolved(new[] { 1, 0, 3 }, answer));
        Assert.IsFalse(MaskDialRules.IsSolved(new[] { 1, 0, 2 }, answer));
        Assert.IsFalse(MaskDialRules.IsSolved(new[] { 1, 0 }, answer));
        Assert.IsFalse(MaskDialRules.IsSolved(null, answer));
    }

    [Test]
    public void NextSymbol_WrapsAround()
    {
        Assert.AreEqual(1, MaskDialRules.NextSymbol(0));
        Assert.AreEqual(0, MaskDialRules.NextSymbol(MaskDialRules.SymbolCount - 1));
    }
}
