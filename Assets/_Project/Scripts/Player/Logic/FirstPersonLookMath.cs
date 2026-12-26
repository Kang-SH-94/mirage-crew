// =============================================================================
// FirstPersonLookMath.cs  (엔진 없는 계산, 자동 테스트가 지킨다)
// 역할: 1인칭에서 아래를 내려다볼 때 눈(카메라)을 앞으로 얼마나 내밀지 계산하고,
//       화면 가운데 시선이 내 배(몸통 앞면)를 넘어 땅에 닿는지 확인한다.
// 붙이는 곳: 어디에도 붙이지 않는다. PlayerCameraController가 부르고, EditMode 테스트가 검사한다.
//
// 왜 필요한가 (2026-12-13 테스트 지적: "아래를 봤을 때 배가 너무 튀어나와서 시야를 가려"):
//   대원은 배가 둥글게 나온 통통한 체형이라 몸통 앞면이 몸 가운데에서 약 0.39m 앞에 있다.
//   그런데 눈은 몸 가운데에서 0.1m 앞에 고정이라, 내려다보면 시선이 배에 막혀 화면 아래 절반이 배로 찼다.
//   사람은 발밑을 볼 때 고개와 윗몸을 앞으로 숙여 배 너머를 본다. 그래서 내려다보는 만큼 눈을 앞으로 내민다.
//   (몸통은 계속 보이게 둔다: 숨기면 다리만 떠 보이던 예전 버그가 돌아온다. FirstPersonBodyHider 참고)
// =============================================================================
public static class FirstPersonLookMath
{
    private const float DegreesToRadians = 3.14159265f / 180f;

    /// <summary>
    /// 내려다보는 각도(pitch, 양수 = 아래)에 따라 눈을 앞으로 더 내미는 거리 (미터).
    /// leanStartPitch보다 덜 내려다보면 0, maxPitch에서 maxLean. 사이는 부드럽게(처음과 끝이 느리게) 늘어난다.
    /// </summary>
    public static float LookDownLean(float pitch, float leanStartPitch, float maxPitch, float maxLean)
    {
        if (maxPitch <= leanStartPitch || pitch <= leanStartPitch)
        {
            return 0f;
        }
        float t = (pitch - leanStartPitch) / (maxPitch - leanStartPitch);
        if (t > 1f)
        {
            t = 1f;
        }
        // SmoothStep(3t² − 2t³): 시점이 "툭" 밀리지 않고 고개를 숙이듯 서서히 나간다.
        float smooth = t * t * (3f - 2f * t);
        return maxLean * smooth;
    }

    /// <summary>
    /// 눈(eyeHeight, eyeForward)에서 pitch 각도로 내려다본 시선이 배 높이(bellyHeight)에 닿을 때
    /// 몸 가운데에서 얼마나 앞(미터)에 있는지. 이 값이 배 앞면(bellyFront)보다 크면 시선이 배를 넘어간다.
    /// 높이·앞 거리는 모두 같은 기준점(발바닥 가운데)에서 잰다.
    /// </summary>
    public static float SightForwardAtHeight(float eyeHeight, float eyeForward, float pitch, float bellyHeight)
    {
        if (pitch >= 89.9f)
        {
            return eyeForward; // 바로 아래: 앞으로 더 나가지 않는다
        }
        if (pitch <= 0f)
        {
            return float.MaxValue; // 수평보다 위를 보면 배에 닿지 않는다
        }
        float drop = eyeHeight - bellyHeight;
        float tangent = (float)System.Math.Tan(pitch * DegreesToRadians);
        return eyeForward + drop / tangent;
    }

    /// <summary>
    /// 1인칭 화면 세로 중 내 배(몸통 앞면)가 차지하는 몫 (0~1). 0이면 배가 안 보이고, 0.5면 화면 아래 절반이 배다.
    /// 배 앞면은 bellyFront 앞에 서 있는 세로 면(bellyBottomHeight~bellyTopHeight, 허리띠 포함)으로 본다.
    /// 앞쪽 아래로 가는 시선은 앞면 위 모서리에, 뒤쪽 아래로 가는 시선(눈이 배보다 앞에 나왔을 때)은 아래 모서리에 먼저 막힌다.
    /// 두 모서리 중 더 얕은 각도보다 가파른 시선은 모두 배에 막힌다고 본다.
    /// verticalFov는 카메라 세로 시야각(도). 화면 높이는 시선 각도의 tan에 비례하므로 tan으로 나눈다.
    /// 2026-12-13 두 번째 지적: "완전 아래를 바라봐야 조금 보일 정도로" → 테스트가 각도별 몫을 지킨다.
    /// </summary>
    public static float BellyScreenFraction(float eyeHeight, float eyeForward, float pitch,
                                            float bellyTopHeight, float bellyBottomHeight, float bellyFront, float verticalFov)
    {
        // 수평에서 아래로 잰 각도 (90 넘으면 뒤쪽 아래). atan2라 눈이 배 앞면보다 앞에 있어도 맞게 나온다.
        float topEdge = DepressionTo(eyeHeight - bellyTopHeight, bellyFront - eyeForward);
        float bottomEdge = DepressionTo(eyeHeight - bellyBottomHeight, bellyFront - eyeForward);
        float edgeDepression = topEdge < bottomEdge ? topEdge : bottomEdge;
        float halfFov = verticalFov * 0.5f;
        float fromCenter = edgeDepression - pitch; // 화면 가운데에서 배 모서리까지 아래로 몇 도
        if (fromCenter >= halfFov)
        {
            return 0f;
        }
        if (fromCenter <= -halfFov)
        {
            return 1f;
        }
        float screenY = (float)(System.Math.Tan(fromCenter * DegreesToRadians) / System.Math.Tan(halfFov * DegreesToRadians));
        return (1f - screenY) * 0.5f;
    }

    private static float DepressionTo(float drop, float forward)
    {
        return (float)(System.Math.Atan2(drop, forward) / DegreesToRadians);
    }
}
