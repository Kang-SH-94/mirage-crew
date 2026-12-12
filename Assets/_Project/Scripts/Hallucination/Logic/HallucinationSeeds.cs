// =============================================================================
// HallucinationSeeds.cs
// 역할: 지역 씨앗(seed) 하나에서 "플레이어마다 다른 씨앗"을 만든다.
// 붙이는 곳: 어디에도 붙이지 않는다. HallucinationAuthority(서버 역할)가 플레이어마다 정답표를 만들 때 부른다.
//
// 왜 필요한가:
//   멀티에서는 환각을 사람마다 따로 굴린다. 모두 같은 씨앗을 쓰면 모두 똑같이 걸리거나 똑같이 안 걸린다.
//   같은 지역 씨앗 + 같은 플레이어 번호면 항상 같은 씨앗이 나와서, 버그를 똑같이 다시 볼 수 있다.
// =============================================================================
public static class HallucinationSeeds
{
    /// <summary>지역 씨앗과 플레이어 번호를 섞어 그 플레이어의 씨앗을 만든다. 0은 나오지 않는다.</summary>
    public static int ForPlayer(int regionSeed, ulong playerKey)
    {
        // unchecked: 곱하다가 int 범위를 넘으면 오류 대신 그냥 한 바퀴 돌게 한다 (섞는 계산이라 그게 맞다).
        // 큰 홀수(소수)를 곱하고 비트를 섞으면 번호가 1만 달라도 씨앗이 크게 달라진다.
        unchecked
        {
            uint mixed = (uint)regionSeed * 2654435761u;
            mixed ^= (uint)playerKey * 2246822519u + (uint)(playerKey >> 32);
            mixed ^= mixed >> 15;
            mixed *= 2246822507u;
            mixed ^= mixed >> 13;
            int seed = (int)(mixed & 0x7FFFFFFF);
            return seed == 0 ? 1 : seed;
        }
    }
}
