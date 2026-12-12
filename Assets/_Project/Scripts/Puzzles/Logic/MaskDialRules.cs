// =============================================================================
// MaskDialRules.cs  (유니티 없이 도는 순수 규칙)
// 역할: 유적 "가면 무늬 맞추기" 퍼즐의 규칙. 정답 뽑기, 환각에 걸린 사람에게 보여 줄 틀린 힌트 만들기, 다 맞췄는지 보기.
// 붙이는 곳: 어디에도 붙이지 않는다. MaskDialPuzzle(서버 역할)이 부르고, 자동 테스트(MaskDialRulesTests)가 확인한다.
//
// 퍼즐 흐름:
//   - 석판(힌트)에 무늬 3개가 새겨져 있고, 사당 앞 가면 다이얼 3개를 같은 무늬로 돌리면 사당 문이 열린다.
//   - 환각에 걸린 사람의 석판에는 무늬 2개가 다르게 보인다. 둘이 본 힌트가 다르면 서로 확인해야 한다.
//     (하나만 다르면 "잘못 봤나?" 하고 넘기기 쉽고, 3개 다 다르면 너무 티가 나서 2개로 정했다)
// =============================================================================
using System;

public static class MaskDialRules
{
    /// <summary>다이얼(=힌트 칸) 수</summary>
    public const int SlotCount = 3;

    /// <summary>무늬 종류 수 (해, 두 줄, 십자, 세 점)</summary>
    public const int SymbolCount = 4;

    /// <summary>환각 힌트에서 다르게 보이는 칸 수</summary>
    public const int FalseSlotCount = 2;

    /// <summary>
    /// 정답을 뽑는다. 다이얼은 모두 0번 무늬에서 시작하므로, 정답이 "처음 그대로"인 칸은 최대 1개로 한다
    /// (안 건드려도 맞는 칸이 많으면 퍼즐이 너무 쉽다).
    /// </summary>
    public static int[] PickAnswer(Random random)
    {
        int[] answer = new int[SlotCount];
        int zeroCount = 0;
        for (int i = 0; i < SlotCount; i++)
        {
            int symbol = random.Next(SymbolCount);
            if (symbol == 0)
            {
                zeroCount++;
                if (zeroCount > 1)
                {
                    symbol = 1 + random.Next(SymbolCount - 1); // 1~3 중에서 다시
                }
            }
            answer[i] = symbol;
        }
        return answer;
    }

    /// <summary>
    /// 환각에 걸린 사람이 볼 틀린 힌트. 정답에서 정확히 FalseSlotCount칸을 다른 무늬로 바꾼다.
    /// </summary>
    public static int[] MakeFalseHint(int[] answer, Random random)
    {
        int[] hint = (int[])answer.Clone();

        // 바꿀 칸 고르기: 안 바꿀 칸 하나를 뽑고 나머지를 바꾼다 (칸이 3개, 바꿀 칸 2개일 때)
        int keepSlot = random.Next(SlotCount);
        int changed = 0;
        for (int i = 0; i < SlotCount && changed < FalseSlotCount; i++)
        {
            if (i == keepSlot)
            {
                continue;
            }
            // 정답과 다른 무늬: 1~3칸 앞으로 돌린다 (같은 무늬가 나올 수 없다)
            hint[i] = (answer[i] + 1 + random.Next(SymbolCount - 1)) % SymbolCount;
            changed++;
        }
        return hint;
    }

    /// <summary>다이얼이 모두 정답과 같은지</summary>
    public static bool IsSolved(int[] dials, int[] answer)
    {
        if (dials == null || answer == null || dials.Length != answer.Length)
        {
            return false;
        }
        for (int i = 0; i < answer.Length; i++)
        {
            if (dials[i] != answer[i])
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>다이얼을 한 칸 돌린 뒤의 무늬 번호 (3 다음은 0)</summary>
    public static int NextSymbol(int symbol)
    {
        return (symbol + 1) % SymbolCount;
    }
}
