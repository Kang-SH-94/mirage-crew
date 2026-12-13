// =============================================================================
// DropMath.cs  (엔진 없는 계산)
// 역할: 공중에 생긴 물건(부서진 울타리 나무 조각, 떨어뜨린 돈주머니, 맵의 보물)이 중력으로 떨어져 땅에 눕는 계산.
//       GravityDrop(화면·물리 쪽)이 이 함수들을 부르고, EditMode 테스트(DropMathTests)가 규칙을 지킨다 (CLAUDE.md 12번).
// 붙이는 곳: 어디에도 붙이지 않는다 (static 함수 모음).
//
// 왜 만들었나 (2026-12-13 테스트 지적: "나무 조각이 공중에 떠 있고 세로로 서 있다", "아이템이 공중에 떠 있다",
//   "오브젝트에 중력을 넣으면 좋겠다"): 정해 둔 자리·시간표(포물선 애니메이션)로 옮기면, 그 애니메이션이 멈추거나
//   자리가 땅과 어긋날 때 물건이 허공에 남는다. 그래서 "땅에 닿을 때까지 중력으로 떨어진다"를 규칙으로 둔다.
// =============================================================================
using System;

public static class DropMath
{
    /// <summary>땅에 놓인 물건이 비탈을 따라 기울 수 있는 최대 각도(도). 이보다 가파른 곳에서도 이 각도까지만 기운다 (세로로 서지 않게).</summary>
    public const float MaxRestTiltDegrees = 25f;

    /// <summary>
    /// 한 프레임 동안 떨어진다: 속도에 중력을 더하고 높이를 옮긴다. 내려오다 땅 높이를 지나면 땅에 멈추고 true(닿음).
    /// verticalSpeed는 위가 +. height·groundHeight는 물건 밑바닥과 땅의 높이(미터).
    /// </summary>
    public static bool StepFall(ref float height, ref float verticalSpeed, float groundHeight, float gravity, float deltaTime)
    {
        verticalSpeed -= gravity * deltaTime;
        height += verticalSpeed * deltaTime;
        // 올라가는 중(튀어 오르는 처음)에는 땅에 닿은 것으로 보지 않는다. 내려오다가 땅을 지나면 땅에 멈춘다.
        if (verticalSpeed <= 0f && height <= groundHeight)
        {
            height = groundHeight;
            verticalSpeed = 0f;
            return true;
        }
        return false;
    }

    /// <summary>
    /// 위로 upSpeed로 튀어 오른 물건이 dropHeight(출발점이 땅보다 높은 만큼, 미터) 아래 땅에 닿기까지 걸리는 초.
    /// 나무 조각이 정해 둔 자리 근처에 떨어지게 옆 속도를 정할 때 쓴다 (옆 속도 = 옆 거리 / 이 시간).
    /// 식: dropHeight + upSpeed·t − g·t²/2 = 0 의 양의 근.
    /// </summary>
    public static float FlightTime(float dropHeight, float upSpeed, float gravity)
    {
        if (gravity <= 0f)
        {
            return 0f;
        }
        float inside = upSpeed * upSpeed + 2f * gravity * Math.Max(0f, dropHeight);
        return (upSpeed + (float)Math.Sqrt(inside)) / gravity;
    }

    /// <summary>
    /// 땅에 누울 때 "똑바로 위(0) → 땅 면의 방향(1)" 중 얼마만큼 땅 면을 따를지.
    /// 완만한 땅(최대 각도 안)은 1 = 땅에 딱 붙고, 가파른 곳은 최대 각도까지만 기울게 줄인다.
    /// groundNormalY = 땅 면 방향의 위쪽 성분 (평지 1, 벽 0).
    /// </summary>
    public static float RestTiltFraction(float groundNormalY, float maxTiltDegrees)
    {
        float clamped = Math.Max(-1f, Math.Min(1f, groundNormalY));
        float slopeDegrees = (float)(Math.Acos(clamped) * 180.0 / Math.PI);
        if (slopeDegrees <= maxTiltDegrees || slopeDegrees < 0.001f)
        {
            return 1f;
        }
        return maxTiltDegrees / slopeDegrees;
    }
}
