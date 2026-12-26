// =============================================================================
// ActionFocusMath.cs  (엔진 없는 계산, 자동 테스트가 지킨다)
// 역할: 행동하는 동안(매듭 풀기 등) 1인칭 시선을 행동 대상 쪽으로 부드럽게 돌릴 때 쓰는 각도 계산.
// 붙이는 곳: 어디에도 붙이지 않는다. PlayerCameraController가 부르고, EditMode 테스트가 검사한다.
//
// 왜 필요한가 (2026-12-13 테스트 지적: "매듭 풀기 동작은 괜찮은데 시점에 따라서 팔 위치가 이상해지니까 강제 시선 고정도 괜찮은 거 같아"):
//   1인칭 손(FirstPersonHands)은 카메라에 붙어 있고 매듭을 잡는 자세는 "매듭을 보고 있다"고 가정해 만들었다.
//   행동 중에 마우스로 딴 곳을 보면 손이 허공을 비틀어 이상해 보였다. 그래서 행동하는 동안 시선을 매듭으로 모은다.
// 각도 약속: yaw = 좌우(도, 0 = +z, 90 = +x), pitch = 위아래(도, 양수 = 아래). PlayerCameraController와 같다.
// =============================================================================
public static class ActionFocusMath
{
    private const float RadiansToDegrees = 180f / 3.14159265f;

    /// <summary>눈에서 대상까지의 방향(dx, dy, dz)을 볼 때의 좌우·위아래 각도. 대상이 바로 위·아래면 yaw는 0.</summary>
    public static void LookAngles(float dx, float dy, float dz, out float yaw, out float pitch)
    {
        float flat = (float)System.Math.Sqrt(dx * dx + dz * dz);
        yaw = flat > 0.0001f ? (float)System.Math.Atan2(dx, dz) * RadiansToDegrees : 0f;
        pitch = -(float)System.Math.Atan2(dy, flat) * RadiansToDegrees;
    }

    /// <summary>
    /// current 각도를 target 쪽으로 blend(0~1)만큼 옮긴다. 360도를 넘는 쪽이 아니라 가까운 쪽으로 돈다
    /// (예: 170도 → -170도는 340도를 돌지 않고 20도만 돈다). 결과는 -180~180.
    /// </summary>
    public static float TurnToward(float current, float target, float blend)
    {
        float delta = Wrap(target - current);
        return Wrap(current + delta * Clamp01(blend));
    }

    /// <summary>각도를 -180~180 안으로.</summary>
    public static float Wrap(float degrees)
    {
        float wrapped = degrees % 360f;
        if (wrapped > 180f) wrapped -= 360f;
        if (wrapped < -180f) wrapped += 360f;
        return wrapped;
    }

    private static float Clamp01(float value)
    {
        return value < 0f ? 0f : (value > 1f ? 1f : value);
    }
}
