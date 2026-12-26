// =============================================================================
// DropMathTests.cs
// 역할: 공중에 생긴 물건이 중력으로 땅까지 떨어져 눕는 규칙(DropMath)을 숫자로 지킨다.
// 2026-12-13 테스트 지적: "나무 조각이 생겼을 때 공중에 떠 있어, 세로로 서 있는 것도 이상해",
//   "아이템이 공중에 떠 있는 건 여전해", "오브젝트에 중력을 넣으면 좋겠어".
//   예전 나무 조각은 시간표 애니메이션이 첫 장면(울타리 높이, 반 바퀴 돈 세로 자세)에서 멈춰 허공에 남았다.
// =============================================================================
using NUnit.Framework;

public class DropMathTests
{
    private const float Gravity = 20f;        // GravityDrop.gravity 기본값
    private const float FrameSeconds = 1f / 60f;

    [Test]
    public void ItemLetGoInTheAir_ReachesGroundWithinASecond()
    {
        // 울타리 손잡이 높이(0.8m)에서 위로 튀어 오른 나무 조각
        float height = 0.8f;
        float speed = 2.5f;
        bool landed = false;
        int frames = 0;
        while (!landed && frames < 60)
        {
            landed = DropMath.StepFall(ref height, ref speed, 0f, Gravity, FrameSeconds);
            frames++;
        }
        Assert.IsTrue(landed, "1초 안에 땅에 닿아야 한다 (공중에 남으면 안 된다)");
        Assert.AreEqual(0f, height, 0.0001f, "땅에 닿으면 밑바닥이 땅 높이에 딱 맞는다 (뜨거나 묻히지 않게)");
        Assert.AreEqual(0f, speed, 0.0001f);
    }

    [Test]
    public void ItemMovingUp_IsNotTreatedAsLanded()
    {
        // 땅에서 막 튀어 오르는 순간(밑바닥이 아직 땅 높이 근처)에 "닿았다"로 멈추면 안 된다
        float height = 0f;
        float speed = 3f;
        bool landed = DropMath.StepFall(ref height, ref speed, 0f, Gravity, FrameSeconds);
        Assert.IsFalse(landed);
        Assert.Greater(height, 0f);
    }

    [Test]
    public void FlightTime_MatchesFrameByFrameFall()
    {
        float predicted = DropMath.FlightTime(0.8f, 2.5f, Gravity);
        float height = 0.8f;
        float speed = 2.5f;
        float elapsed = 0f;
        while (!DropMath.StepFall(ref height, ref speed, 0f, Gravity, FrameSeconds))
        {
            elapsed += FrameSeconds;
        }
        Assert.AreEqual(predicted, elapsed, 0.05f, "예측한 날아가는 시간과 실제로 떨어진 시간이 같아야 놓일 자리 근처에 떨어진다");
    }

    [Test]
    public void FlatGround_LiesFlatOnIt()
    {
        Assert.AreEqual(1f, DropMath.RestTiltFraction(1f, DropMath.MaxRestTiltDegrees), 0.0001f);
    }

    [Test]
    public void GentleSlope_FollowsTheGround()
    {
        float normalY = (float)System.Math.Cos(15.0 * System.Math.PI / 180.0); // 15도 비탈
        Assert.AreEqual(1f, DropMath.RestTiltFraction(normalY, DropMath.MaxRestTiltDegrees), 0.0001f);
    }

    [Test]
    public void SteepWall_NeverStandsUpright()
    {
        // 벽(90도)에 닿아도 최대 기울기(25도)까지만 기운다 = 세로로 서지 않는다
        float fraction = DropMath.RestTiltFraction(0f, DropMath.MaxRestTiltDegrees);
        Assert.AreEqual(DropMath.MaxRestTiltDegrees, fraction * 90f, 0.01f);
    }
}
