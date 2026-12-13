// =============================================================================
// LadderClimbMath.cs  (엔진 없는 계산, 자동 테스트가 지킨다)
// 역할: 사다리에 붙어 있을 때 키 입력을 "옆·앞으로 걷기"와 "오르내리기"로 나누고,
//       몸이 사다리 앞 구역 밖으로 빠지지 않게 되돌리는 속도를 계산한다.
// 붙이는 곳: 어디에도 붙이지 않는다. PlayerMovement가 부르고, EditMode 테스트가 검사한다.
//
// 왜 필요한가 (2026-12-13 테스트 지적: "사다리를 내려갈 때 몸이 아래로 내려가는 게 아니라 뒤로 빠지면서 공중에 떠 버려"):
//   사다리 위에서 S를 누르면 아래로 내려가는 동시에, 걷기 계산도 S를 "뒤로 걷기"로 읽어 몸이 사다리에서 멀어졌다.
//   몸이 사다리 구역(깊이 약 1m) 밖으로 나가면 사다리에서 떨어져 허공에 뜬 채 떨어졌다.
//   사람은 사다리를 내려갈 때 뒤로 걷지 않는다. 그래서 내려가는 입력(뒤)은 걷기에 쓰지 않는다.
//   오르는 입력(앞)은 그대로 둔다: 꼭대기에서 앞으로 걸어 발판 위로 넘어가야 하기 때문이다.
// =============================================================================
public static class LadderClimbMath
{
    /// <summary>
    /// 사다리 꼭대기에서 발판 위로 넘어가는 자동 동작 중 몸의 자리. t는 0~1(동작 진행).
    /// 처음 upFraction만큼은 제자리에서 위로 올라가고(손으로 발판 가장자리를 짚고 몸을 끌어올리는 부분),
    /// 그다음에 발판 쪽으로 걸어 들어가 선다. 양 끝이 부드럽게 시작하고 끝난다.
    /// 왜: 꼭대기까지 오르면 손이 허공을 쥔 채 올라가던 문제 (2026-12-13 테스트 지적).
    /// (UnityEngine을 쓰지 않으려고 숫자 세 개씩으로 계산한다)
    /// </summary>
    public static void ClimbOverPosition(float startX, float startY, float startZ, float targetX, float targetY, float targetZ,
        float t, float upFraction, out float x, out float y, out float z)
    {
        t = t < 0f ? 0f : (t > 1f ? 1f : t);
        upFraction = upFraction < 0.05f ? 0.05f : (upFraction > 0.95f ? 0.95f : upFraction);
        if (t <= upFraction)
        {
            float u = Smooth(t / upFraction);
            x = startX;
            z = startZ;
            y = startY + (targetY - startY) * u;
            return;
        }
        float v = Smooth((t - upFraction) / (1f - upFraction));
        y = targetY;
        x = startX + (targetX - startX) * v;
        z = startZ + (targetZ - startZ) * v;
    }

    private static float Smooth(float value)
    {
        return value * value * (3f - 2f * value); // 처음과 끝이 느린 곡선 (SmoothStep과 같다)
    }

    /// <summary>
    /// 사다리 위에서 걷기에 쓸 앞뒤 입력. 앞(양수)은 그대로, 뒤(음수)는 0.
    /// (오르내리기는 같은 입력을 그대로 쓴다: PlayerMovement.UpdateClimbVelocity)
    /// </summary>
    public static float WalkForwardInputOnLadder(float forwardInput)
    {
        return forwardInput > 0f ? forwardInput : 0f;
    }

    /// <summary>
    /// 사다리 구역 가운데 면에서 앞뒤로 offset(미터)만큼 벗어났을 때, 가운데 쪽으로 되돌리는 속도 (미터/초, 부호 = 방향).
    /// 구역 가장자리에서 margin 안쪽까지는 0 (자유롭게 둔다). 그 바깥은 벗어난 만큼 pullSpeed까지 커진다.
    /// 사다리가 기울어 있어 곧게 내려가면 몸이 사다리에 밀려 구역 끝으로 가는 경우도 붙잡아 둔다.
    /// </summary>
    public static float KeepInsideVelocity(float offset, float halfDepth, float margin, float pullSpeed)
    {
        float free = halfDepth - margin;
        if (free < 0f)
        {
            free = 0f;
        }
        float abs = offset < 0f ? -offset : offset;
        if (abs <= free || margin <= 0f)
        {
            return 0f;
        }
        float t = (abs - free) / margin;
        if (t > 1f)
        {
            t = 1f;
        }
        float speed = pullSpeed * t;
        return offset > 0f ? -speed : speed;
    }

    /// <summary>
    /// 사다리 폭(옆) 방향 한계. 구역 상자가 사다리보다 넓으면 옆으로 비껴 나가도 구역 안이라 허공에서 계속 올랐다
    /// (2026-12-13 테스트 지적: "사다리를 타는 중에 옆으로 빠져나가면 허공에서 사다리를 타").
    /// 구역 절반 폭과 사다리 절반 폭 중 작은 쪽을 쓴다.
    /// </summary>
    public static float LateralHalfWidth(float zoneHalfWidth, float ladderHalfWidth)
    {
        return zoneHalfWidth < ladderHalfWidth ? zoneHalfWidth : ladderHalfWidth;
    }

    /// <summary>사다리 가운데에서 옆으로 offset만큼 벗어난 몸이 사다리 옆 허공에 있는가 (이때는 사다리에서 떨어진다).</summary>
    public static bool IsBesideLadder(float lateralOffset, float halfWidth, float tolerance)
    {
        float abs = lateralOffset < 0f ? -lateralOffset : lateralOffset;
        return abs > halfWidth + tolerance;
    }
}
