// =============================================================================
// StoneBounceMath.cs
// 역할: 던진 돌이 땅·벽에 부딪혔을 때 "어디로 얼마나 튕기는가"와, 다 튕긴 뒤 "얼마나 구르다 멈추는가" 계산.
//       (테스트 지적 2026-12-13: 돌이 튕기지 않아 함정 위에 맞히기 어렵다 → 현실의 돌처럼 튕기고 구르게 한다)
// 붙이는 곳: 어디에도 붙이지 않는다. StoneProjectilePool이 부른다. 자동 테스트(StoneBounceMathTests)가 있다.
//
// 왜 따로 떼었나: 물리 엔진(Rigidbody) 대신 직접 계산한다. 돌은 최대 몇 개뿐이고 화면용이라, 엔진의 충돌 계산보다
//   숫자 몇 개로 끝내는 쪽이 가볍고(저사양 PC), 모든 PC에서 같은 모양으로 튕긴다 (멀티플레이에서 돌이 PC마다 다른 곳에 서지 않게).
// 씬이나 물리 없이 숫자만으로 확인할 수 있게 Physics를 쓰지 않는다.
// =============================================================================
using UnityEngine;

public static class StoneBounceMath
{
    /// <summary>
    /// 면(normal)에 부딪힌 속도(velocity)가 튕긴 뒤의 속도.
    /// 면에 수직인 성분은 restitution(0~1)만큼만 살아 되튀고, 면을 따라가는 성분은 friction(0~1)만큼 깎인다.
    /// 예: restitution 0.4, friction 0.25 → 바닥에 떨어지면 높이 40%의 속도로 튀고, 앞으로 가는 속도는 25% 줄어든다.
    /// </summary>
    public static Vector3 Reflect(Vector3 velocity, Vector3 normal, float restitution, float friction)
    {
        float intoSurface = Vector3.Dot(velocity, normal);
        if (intoSurface >= 0f)
        {
            return velocity; // 면에서 멀어지는 중이면 그대로
        }
        Vector3 normalPart = normal * intoSurface;
        Vector3 alongPart = velocity - normalPart;
        return alongPart * (1f - Mathf.Clamp01(friction)) - normalPart * Mathf.Clamp01(restitution);
    }

    /// <summary>
    /// 이 부딪힘이 "튕김"인가 "구르기 시작"인가. 면에 수직으로 들어온 속도가 minBounceSpeed보다 느리면 더는 안 튀고 구른다.
    /// (끝없이 잔잔하게 튀며 떨게 하지 않으려는 것: 무한히 작은 튕김은 눈에도 귀에도 거슬린다)
    /// </summary>
    public static bool ShouldKeepBouncing(Vector3 velocity, Vector3 normal, float minBounceSpeed, int bouncesSoFar, int maxBounces)
    {
        if (bouncesSoFar >= maxBounces)
        {
            return false;
        }
        return -Vector3.Dot(velocity, normal) >= minBounceSpeed;
    }

    /// <summary>
    /// 구르는 중 수평 속도(velocity의 y는 무시). 마찰로 초당 deceleration(m/s²)만큼 느려지고, 0 아래로는 안 내려간다.
    /// </summary>
    public static Vector3 Roll(Vector3 velocity, float deceleration, float deltaTime)
    {
        Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
        float speed = flat.magnitude;
        if (speed <= 0.0001f)
        {
            return Vector3.zero;
        }
        float newSpeed = Mathf.Max(0f, speed - deceleration * deltaTime);
        return flat * (newSpeed / speed);
    }

    /// <summary>구르는 속도가 이보다 느리면 멈춘 것으로 본다.</summary>
    public static bool HasStopped(Vector3 velocity, float stopSpeed)
    {
        return new Vector3(velocity.x, 0f, velocity.z).sqrMagnitude <= stopSpeed * stopSpeed;
    }

    /// <summary>
    /// 소리 크기 0~1: 부딪힌 속도(면에 수직 성분)가 셀수록 크게. 가볍게 구르는 소리는 아주 작게 해서 귀가 피곤하지 않게 한다.
    /// </summary>
    public static float ImpactLoudness(float impactSpeed, float loudSpeed)
    {
        return Mathf.Clamp01(impactSpeed / Mathf.Max(0.01f, loudSpeed));
    }
}
