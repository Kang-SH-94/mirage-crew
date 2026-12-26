// =============================================================================
// HallucinationPlanner.cs
// 역할: "이번 지역에서 환각에 걸리는가, 걸리면 무엇이 가짜인가"를 정하는 순수 계산.
// 붙이는 곳: 어디에도 붙이지 않는다. HallucinationAuthority(서버 역할)가 지역을 시작할 때 부른다.
//
// 왜 MonoBehaviour와 따로 떼었나:
//   - 게임 규칙의 핵심이라 자동 테스트(Tests/EditMode/HallucinationPlannerTests.cs)를 붙여야 한다.
//     씬이나 오브젝트 없이 숫자만 넣고 결과를 확인할 수 있다.
//   - 나중에 멀티플레이 서버에서도 이 코드를 그대로 쓴다.
//
// 같은 seed(씨앗 숫자)를 넣으면 항상 같은 결과가 나온다.
// 버그가 생겼을 때 같은 seed로 똑같은 상황을 다시 만들 수 있다.
//
// 지역을 시작할 때 한 번만 불리므로, 여기서 배열을 새로 만드는 것은 성능에 문제가 없다.
// =============================================================================
using System;

public static class HallucinationPlanner
{
    /// <summary>
    /// 정답표를 만든다.
    /// realTrapCount: 이 지역의 진짜 함정 수
    /// fakeTrapSpotCount / fakeTreasureSpotCount: 가짜를 놓을 수 있는 후보 자리 수
    /// </summary>
    public static HallucinationPlan CreatePlan(int seed, HallucinationRules rules, HallucinationForceMode forceMode,
        int realTrapCount, int fakeTrapSpotCount, int fakeTreasureSpotCount)
    {
        // System.Random: seed가 같으면 같은 순서로 숫자를 뽑는다.
        // (UnityEngine.Random은 게임 전체가 같이 쓰는 하나라서, 다른 코드가 먼저 뽑으면 결과가 바뀐다)
        Random random = new Random(seed);

        // 확률 주사위는 모드와 상관없이 항상 먼저 한 번 굴린다.
        // 이렇게 해야 모드만 바꿨을 때 뒤의 "무엇이 가짜인가" 결과가 달라지지 않는다.
        bool rolledHallucination = random.NextDouble() < rules.HallucinationChance;
        bool isHallucinating = forceMode == HallucinationForceMode.AlwaysOn
            || (forceMode == HallucinationForceMode.Random && rolledHallucination);

        if (!isHallucinating)
        {
            return HallucinationPlan.None;
        }

        int hiddenCount = GetHiddenTrapCount(realTrapCount, rules.HiddenRealTrapRatio);
        int fakeTrapCount = PickCount(random, rules.MinFakeTraps, rules.MaxFakeTraps, fakeTrapSpotCount);
        int fakeTreasureCount = PickCount(random, rules.MinFakeTreasures, rules.MaxFakeTreasures, fakeTreasureSpotCount);

        int[] hidden = PickDistinct(random, realTrapCount, hiddenCount);
        int[] fakeTraps = PickDistinct(random, fakeTrapSpotCount, fakeTrapCount);
        int[] fakeTreasures = PickDistinct(random, fakeTreasureSpotCount, fakeTreasureCount);
        return new HallucinationPlan(true, hidden, fakeTraps, fakeTreasures);
    }

    /// <summary>
    /// 환각자에게만 보이는 가짜 울타리 자리를 고른다. 환각에 걸린 사람만 부른다.
    /// chance 확률로 후보 중 하나를 고르고, 안 나오면 빈 배열.
    /// 왜 CreatePlan과 따로인가: CreatePlan의 주사위 순서를 바꾸면 같은 seed의 예전 결과(자동 테스트, 버그 재현)가 달라진다.
    /// 그래서 seed를 조금 바꿔(+7919) 따로 굴린다.
    /// </summary>
    public static int[] PickFakeFenceSpots(int seed, int fenceSpotCount, float chance)
    {
        if (fenceSpotCount <= 0 || chance <= 0f)
        {
            return new int[0];
        }
        Random random = new Random(unchecked(seed + 7919));
        if (random.NextDouble() >= chance)
        {
            return new int[0];
        }
        return new[] { random.Next(0, fenceSpotCount) };
    }

    /// <summary>
    /// 환각자 눈에만 보이는 "진짜 숨은 보물" 자리를 고른다. 환각에 걸린 사람만 부른다 (기획서 "환각자가 쓸모 있다").
    /// 가짜 보물이 쓰지 않은 후보 자리 중에서 chance 확률로 하나. 없으면 -1.
    /// usedSpots: 이미 가짜 보물이 서는 후보 번호 (같은 자리에 둘이 겹치지 않게)
    /// 씨앗을 따로 바꿔(+15485863) 굴린다: CreatePlan의 예전 결과가 달라지지 않게.
    /// </summary>
    public static int PickSecretTreasureSpot(int seed, int treasureSpotCount, System.Collections.Generic.IReadOnlyList<int> usedSpots, float chance)
    {
        if (treasureSpotCount <= 0 || chance <= 0f)
        {
            return -1;
        }
        Random random = new Random(unchecked(seed + 15485863));
        if (random.NextDouble() >= chance)
        {
            return -1;
        }
        int freeCount = treasureSpotCount - (usedSpots != null ? usedSpots.Count : 0);
        if (freeCount <= 0)
        {
            return -1;
        }
        // 빈 자리 중 몇 번째를 쓸지 뽑고, 앞에서부터 빈 자리를 세어 그 자리를 찾는다
        int pick = random.Next(0, freeCount);
        for (int spot = 0; spot < treasureSpotCount; spot++)
        {
            if (Contains(usedSpots, spot))
            {
                continue;
            }
            if (pick-- == 0)
            {
                return spot;
            }
        }
        return -1;
    }

    /// <summary>
    /// 환각에 걸리지 않은 사람의 "착시": chance 확률로 가짜 함정 하나만 보인다 (만지면 그냥 사라지는 무해한 가짜).
    /// 기획서 "정상인 사람도 안개나 착시로 가끔 잘못 본다. 실수 하나로는 확정할 수 없다". 없으면 -1.
    /// </summary>
    public static int PickMisperceptionSpot(int seed, int trapSpotCount, float chance)
    {
        if (trapSpotCount <= 0 || chance <= 0f)
        {
            return -1;
        }
        Random random = new Random(unchecked(seed + 32452843));
        if (random.NextDouble() >= chance)
        {
            return -1;
        }
        return random.Next(0, trapSpotCount);
    }

    private static bool Contains(System.Collections.Generic.IReadOnlyList<int> list, int value)
    {
        if (list == null)
        {
            return false;
        }
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == value)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 숨길 진짜 함정 수. 비율에 함정 수를 곱해 반올림한다 (4개 × 0.25 = 1개).
    /// 비율이 0보다 크고 함정이 있으면 최소 1개는 숨긴다. 함정 수보다 많이 숨기지는 않는다.
    /// </summary>
    public static int GetHiddenTrapCount(int realTrapCount, float ratio)
    {
        if (realTrapCount <= 0 || ratio <= 0f)
        {
            return 0;
        }
        // Math.Floor(x + 0.5) = 보통의 반올림 (2.5 → 3). Math.Round는 2.5를 2로 만들어서 헷갈린다.
        int count = (int)Math.Floor(realTrapCount * ratio + 0.5);
        if (count < 1)
        {
            count = 1;
        }
        return Math.Min(count, realTrapCount);
    }

    // min ~ max 사이에서 하나 고른다. 후보 자리 수보다 많을 수는 없다.
    private static int PickCount(Random random, int min, int max, int available)
    {
        if (max < min)
        {
            max = min; // Inspector에서 최소를 최대보다 크게 넣는 실수를 해도 깨지지 않게
        }
        int count = random.Next(min, max + 1); // Next(a, b)는 a 이상 b 미만이라 +1
        return Math.Max(0, Math.Min(count, available));
    }

    /// <summary>
    /// 0 ~ (total-1) 중에서 겹치지 않게 count개를 뽑아 작은 순서로 돌려준다.
    /// 방법: 번호 카드를 섞는 것과 같다 (Fisher-Yates 섞기). 앞에서 count장만 섞고 그만큼 가져간다.
    /// </summary>
    private static int[] PickDistinct(Random random, int total, int count)
    {
        count = Math.Max(0, Math.Min(count, total));
        int[] deck = new int[total];
        for (int i = 0; i < total; i++)
        {
            deck[i] = i;
        }
        for (int i = 0; i < count; i++)
        {
            int swapWith = random.Next(i, total); // i번째 자리에 아직 안 뽑은 카드 중 하나를 가져온다
            int temp = deck[i];
            deck[i] = deck[swapWith];
            deck[swapWith] = temp;
        }

        int[] picked = new int[count];
        Array.Copy(deck, picked, count);
        Array.Sort(picked); // 사람이 디버그 화면에서 읽기 쉽게 정렬
        return picked;
    }
}
