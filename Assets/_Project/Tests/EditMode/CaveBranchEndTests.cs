// =============================================================================
// CaveBranchEndTests.cs
// 역할: 곁굴 끝 내용물 뽑기(CaveBranchEnd)가 같은 씨앗이면 같은 결과이고,
//       대부분 무언가 있되 가끔 빈 끝이 나오는지 지킨다 (2026-12-13 사용자 요청).
// =============================================================================
using NUnit.Framework;

public class CaveBranchEndTests
{
    [Test]
    public void SameSeed_GivesSameResult()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            Assert.AreEqual(CaveBranchEnd.Pick(seed, 0), CaveBranchEnd.Pick(seed, 0));
        }
    }

    [Test]
    public void MostEndsHaveSomething_ButSomeAreEmpty()
    {
        int empty = 0, total = 4000;
        int[] counts = new int[4];
        for (int seed = 0; seed < total; seed++)
        {
            CaveBranchEndKind kind = CaveBranchEnd.Pick(seed, seed % 3);
            counts[(int)kind]++;
            if (kind == CaveBranchEndKind.Empty) empty++;
        }
        double ratio = empty / (double)total;
        Assert.Greater(ratio, 0.1, "빈 끝이 거의 없다");
        Assert.Less(ratio, 0.3, "빈 끝이 너무 많다 (대부분은 무언가 있어야 한다)");
        for (int k = 1; k < 4; k++)
        {
            Assert.Greater(counts[k], total / 10, "종류 " + k + "가 거의 안 나온다");
        }
    }
}
