// =============================================================================
// GaitMathTests.cs
// 역할: 걸음 계산(GaitMath) 자동 테스트. "땅에 닿은 발은 미끄러지지 않는다"가 깨지면 빨간불이 켜진다.
// 실행: Unity의 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode, 또는 PR 자동 검사.
// =============================================================================
using NUnit.Framework;

public class GaitMathTests
{
    // 대원 치수와 속도 (CrewLegGait, PlayerMovement 기본값)
    private const float WalkSpeed = 4f;
    private const float RunSpeed = 7f;
    private const float MaxDuty = 0.6f;
    private const float LegLength = 0.4f;
    private const float MaxTravel = 0.47f; // 2 × 0.4m × sin(36도)

    [TestCase(0.5f)]
    [TestCase(2f)]
    [TestCase(4f)]
    [TestCase(7f)]
    public void PlantedFoot_StaysAtSameWorldPosition(float speed)
    {
        float cadence = GaitMath.Cadence(speed, WalkSpeed, RunSpeed, 1.2f, 2f, 2.2f);
        float travel = GaitMath.StanceTravel(speed, cadence, MaxTravel, MaxDuty);
        float duty = GaitMath.DutyFactor(speed, cadence, travel, MaxDuty);
        float firstWorld = 0f;
        int plantedSamples = 0;
        for (int i = 0; i < 1000; i++)
        {
            float cycle = i / 1000f;
            GaitMath.FootPosition(cycle, duty, out float along, out float lift);
            if (lift > 0f)
            {
                continue;
            }
            float world = speed * cycle / cadence + along * travel; // 몸이 나아간 거리 + 몸 기준 발 자리
            if (plantedSamples == 0)
            {
                firstWorld = world;
            }
            plantedSamples++;
            Assert.AreEqual(firstWorld, world, 0.001f, "발이 땅에서 미끄러졌다");
        }
        Assert.Greater(plantedSamples, 50, "발이 땅에 거의 닿지 않는다");
    }

    [Test]
    public void FootPosition_DoesNotJump()
    {
        const float duty = 0.25f;
        GaitMath.FootPosition(0.9999f, duty, out float last, out float lastLift);
        for (int i = 0; i <= 1000; i++)
        {
            GaitMath.FootPosition(i / 1000f, duty, out float along, out float lift);
            Assert.AreEqual(last, along, 0.01f);
            Assert.AreEqual(lastLift, lift, 0.01f);
            last = along;
            lastLift = lift;
        }
    }

    [Test]
    public void LegReachesFootSpot_AndDropKeepsItOnGround()
    {
        const float along = 0.2f;
        float angle = GaitMath.LegAngleDegrees(along, LegLength);
        double radians = angle * System.Math.PI / 180.0;
        Assert.AreEqual(along, LegLength * System.Math.Sin(radians), 0.0001);
        // 내린 엉덩이 높이 - 기운 다리의 세로 길이 = 0 이면 발이 땅에 있다
        double hipHeight = LegLength - GaitMath.LegRise(angle, LegLength);
        Assert.AreEqual(0.0, hipHeight - LegLength * System.Math.Cos(radians), 0.0001);
    }

    [Test]
    public void LeftFoot_IsUnderBody_WhenPhaseIsHalf_AndRightFootIsOpposite()
    {
        const float duty = 0.3f;
        GaitMath.FootPosition(GaitMath.CycleFromPhase((float)System.Math.PI, duty, false), duty, out float left, out float leftLift);
        GaitMath.FootPosition(GaitMath.CycleFromPhase((float)System.Math.PI, duty, true), duty, out _, out float rightLift);
        Assert.AreEqual(0f, left, 0.001f);
        Assert.AreEqual(0f, leftLift);
        Assert.Greater(rightLift, 0.9f, "왼발이 디딜 때 오른발은 들려 있어야 한다");
    }

    [Test]
    public void StandingStill_HasNoStride()
    {
        Assert.AreEqual(0f, GaitMath.StanceTravel(0f, 1.2f, MaxTravel, MaxDuty));
        Assert.AreEqual(MaxDuty, GaitMath.DutyFactor(0f, 1.2f, 0f, MaxDuty));
    }

    [Test]
    public void FourLegs_WalkTouchesDownInRealAnimalOrder()
    {
        // 뒤왼 → 앞왼 → 뒤오 → 앞오
        float backLeft = GaitMath.FourLegOffset(2, 0f, 0f);
        float frontLeft = GaitMath.FourLegOffset(0, 0f, 0f);
        float backRight = GaitMath.FourLegOffset(3, 0f, 0f);
        float frontRight = GaitMath.FourLegOffset(1, 0f, 0f);
        Assert.Less(backLeft, frontLeft);
        Assert.Less(frontLeft, backRight);
        Assert.Less(backRight, frontRight);
    }

    [Test]
    public void FourLegs_TrotPairsDiagonals_GallopPairsHindLegs()
    {
        Assert.AreEqual(GaitMath.FourLegOffset(0, 1f, 0f), GaitMath.FourLegOffset(3, 1f, 0f), 0.001f);
        Assert.AreEqual(GaitMath.FourLegOffset(1, 1f, 0f), GaitMath.FourLegOffset(2, 1f, 0f), 0.001f);
        Assert.AreEqual(GaitMath.FourLegOffset(2, 1f, 1f), GaitMath.FourLegOffset(3, 1f, 1f), 0.15f);
    }
}
