// =============================================================================
// InteractAimMathTests.cs
// 역할: 상호작용 조준 고르기(InteractAimMath)가 "보고 있는 물체"를 바르게 재는지 지킨다.
// 붙이는 곳: EditMode 테스트 (Unity Test Runner, 자동 검사 Regression check).
// 지킨 버그 (2026-12-13): 몸 방향만 봐서 정면으로 내려다본 나무 조각에 손 아이콘이 안 뜨던 일.
// =============================================================================
using NUnit.Framework;

public class InteractAimMathTests
{
    private const float Eye = 1.8f;

    private static float Miss(float lookX, float lookY, float lookZ, float x, float z, float bottom, float top, out float along)
    {
        float length = (float)System.Math.Sqrt(lookX * lookX + lookY * lookY + lookZ * lookZ);
        return InteractAimMath.RayToVerticalSegment(0f, Eye, 0f, lookX / length, lookY / length, lookZ / length,
            x, bottom, top, z, out along);
    }

    [Test]
    public void LookingDownAtPieceOnGround_HitsIt()
    {
        // 1.5m 앞 땅의 나무 조각(높이 0~0.1)을 내려다본다: 시선이 조각을 지난다
        float miss = Miss(0f, -Eye, 1.5f, 0f, 1.5f, 0f, 0.1f, out float along);
        Assert.Less(miss, 0.05f);
        Assert.Greater(along, 0f);
    }

    [Test]
    public void LookingStraightAheadOverPiece_MissesIt()
    {
        // 수평으로 먼 곳을 보면 발 앞 땅의 조각은 골라지지 않는다 (예전에는 몸 방향만 봐서 골라졌다)
        float miss = Miss(0f, 0f, 1f, 0f, 1.5f, 0f, 0.1f, out _);
        Assert.Greater(miss, 1.5f);
    }

    [Test]
    public void ObjectBehind_HasNegativeAlong()
    {
        Miss(0f, 0f, 1f, 0f, -1.5f, 0f, 1f, out float along);
        Assert.Less(along, 0f);
    }

    [Test]
    public void LookingAtSideOfPersonChest_HitsSegment()
    {
        // 2m 앞 사람(땅 0~2.2m)을 눈높이로 본다: 기둥 위를 지나므로 거리 0
        float miss = Miss(0f, 0f, 1f, 0f, 2f, 0f, 2.2f, out float along);
        Assert.Less(miss, 0.001f);
        Assert.AreEqual(2f, along, 0.001f);
    }

    [Test]
    public void LookingStraightDown_DoesNotBreak()
    {
        // 수직으로 내려다봐도(분모 0) 숫자가 깨지지 않는다
        float miss = Miss(0f, -1f, 0f, 0.4f, 0f, 0f, 0.2f, out _);
        Assert.AreEqual(0.4f, miss, 0.001f);
    }
}
