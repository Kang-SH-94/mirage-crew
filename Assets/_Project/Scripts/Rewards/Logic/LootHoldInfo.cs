// =============================================================================
// LootHoldInfo.cs
// 역할: 보물 종류마다 "맵에서 보이는 크기", "손에 들었을 때 크기", "들었을 때 느려지는 정도", "던지는 힘"을 정해 둔 표.
//       (예전엔 보물이 20~40cm라 멀리서 안 보였다. 종류에 따라 크기와 무게를 다르게 해서 한눈에 구분되게 한다.)
// 붙이는 곳: 붙이지 않는다. 맵 빌더(크기), HeldLoot·ThrownLoot(들기·던지기)가 읽는다.
//
// 왜 한 곳에 모으나: 숫자를 고칠 때 이 파일만 열면 되고, 자동 테스트(LootHoldInfoTests)로 "무거울수록 느리다" 같은
// 약속을 지키는지 확인할 수 있다. 화면 코드(MonoBehaviour)가 없어 Unity 없이도 테스트된다.
// =============================================================================
public static class LootHoldInfo
{
    /// <summary>손에 들고 관찰·던질 수 있는 종류인지. 떨어진 돈(동전, 주머니)은 줍자마자 골드가 되므로 들지 않는다.</summary>
    public static bool IsHoldable(LootKind kind)
    {
        return !LootKindInfo.PaysGoldImmediately(kind);
    }

    /// <summary>
    /// 맵에 놓인 보물을 원래 모양보다 몇 배로 키울지 (맵 빌더가 쓴다).
    /// 원래 크기는 동전 항아리 22cm, 주머니 12cm, 원석 27cm, 우상 40cm 정도였다.
    /// </summary>
    public static float GetWorldScale(LootKind kind)
    {
        switch (kind)
        {
            case LootKind.OldCoins: return 2.2f;       // 항아리 약 50cm
            case LootKind.ExplorerPouch: return 2.4f;  // 주머니 약 55cm
            case LootKind.RoughGem: return 2.6f;       // 결정 다발 약 70cm
            default: return 2.4f;                      // 우상 약 96cm: 가장 크고 값비싸 보인다
        }
    }

    /// <summary>손에 들었을 때 맵 크기의 몇 배로 보일지 (화면을 가리지 않게 줄인다). 큰 우상은 더 많이 줄인다.</summary>
    public static float GetHeldScale(LootKind kind)
    {
        switch (kind)
        {
            case LootKind.RoughGem: return 0.55f;
            case LootKind.IdolFragment: return 0.42f;
            default: return 0.5f;
        }
    }

    /// <summary>들고 있을 때 이동 속도 배율 (1 = 그대로). 무거운 것일수록 작다.</summary>
    public static float GetCarrySpeedMultiplier(LootKind kind)
    {
        switch (kind)
        {
            case LootKind.RoughGem: return 0.92f;
            case LootKind.IdolFragment: return 0.75f; // 두 손으로 드는 큰 우상: 눈에 띄게 느리다
            default: return 1f;
        }
    }

    /// <summary>던지는 속도 배율 (1 = 기본). 무거울수록 짧게 날아간다.</summary>
    public static float GetThrowPower(LootKind kind)
    {
        switch (kind)
        {
            case LootKind.RoughGem: return 0.85f;
            case LootKind.IdolFragment: return 0.6f;
            default: return 1f;
        }
    }

    /// <summary>
    /// 땅에 떨어져 옆으로 누웠을 때, 기준점(원래 선 자리 바닥)을 땅에서 얼마나 띄울지 (미터).
    /// 누운 몸통 반지름만큼 올려야 땅에 박히지 않는다 (맵 크기 기준).
    /// </summary>
    /// <summary>
    /// 던지거나 떨어뜨린 뒤 옆으로 눕는지. 원석 결정 다발은 밑이 넓은 덩어리에서 결정이 위로 솟은 모양이라
    /// 옆으로 눕히면 결정 몇 개가 허공에 뜬 것처럼 보였다 (테스트 지적) → 밑동으로 바로 앉는다.
    /// </summary>
    public static bool LiesOnSideWhenDropped(LootKind kind)
    {
        return kind != LootKind.RoughGem;
    }

    public static float GetRestLift(LootKind kind)
    {
        switch (kind)
        {
            case LootKind.RoughGem: return 0.13f;
            case LootKind.IdolFragment: return 0.2f;
            default: return 0.1f;
        }
    }
}
