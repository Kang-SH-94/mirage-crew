// =============================================================================
// GaitMath.cs  (엔진 없는 계산, 자동 테스트가 지킨다)
// 역할: 걸음 계산. "지금 이 발이 엉덩이 기준으로 앞뒤 어디에, 얼마나 들려 있어야 하는가"를 알려 준다.
//       두 발(대원)과 네 발(여우·산양)이 같은 식을 쓴다.
// 붙이는 곳: 붙이지 않는다. CrewLegGait(대원)와 FoxPose·GoatPose(몬스터)가 부르고, GaitMathTests가 검사한다.
//
// 왜 필요한가: 예전에는 다리를 sin 곡선으로 흔들기만 해서, 걷는 동안 발이 땅 위를 미끄러졌다
//   (대원은 한 걸음에 1.2m 나아가는데 발은 0.6m만 뒤로 갔다. 나머지 절반은 미끄러짐).
//   발이 땅에 닿은 동안에는 "몸이 앞으로 간 만큼 정확히 뒤로" 가야 땅에 붙어 보인다.
//
// 걸음 한 번(cycle, 0~1)의 구성:
//   0 ~ duty      발이 땅에 닿은 구간. 앞에서 뒤로 일정한 빠르기로 간다.
//   duty ~ 1      발을 들어 뒤에서 앞으로 옮기는 구간.
//   duty = 한 걸음 중 땅에 닿아 있는 비율. 빠를수록 작아진다 (뛸 때는 두 발이 모두 뜨는 순간이 있다).
// =============================================================================
public static class GaitMath
{
    /// <summary>
    /// 초당 걸음 수(한 발이 다시 땅에 닿기까지를 1번). 느리면 slow, 걷기 속도에서 walk, 달리기 속도에서 run.
    /// </summary>
    public static float Cadence(float speed, float walkSpeed, float runSpeed, float slowCadence, float walkCadence, float runCadence)
    {
        if (speed <= walkSpeed)
        {
            return Lerp(slowCadence, walkCadence, walkSpeed > 0f ? speed / walkSpeed : 1f);
        }
        return Lerp(walkCadence, runCadence, runSpeed > walkSpeed ? (speed - walkSpeed) / (runSpeed - walkSpeed) : 1f);
    }

    /// <summary>
    /// 발이 땅에 닿아 있는 동안 앞에서 뒤로 가는 거리(m).
    /// 다리 길이 때문에 maxTravel을 넘지 못하고, 느릴 때는 땅에 닿은 비율이 maxDuty를 넘지 않게 짧아진다.
    /// </summary>
    public static float StanceTravel(float speed, float cadence, float maxTravel, float maxDuty)
    {
        if (speed <= 0f || cadence <= 0f)
        {
            return 0f;
        }
        return System.Math.Min(maxTravel, speed * maxDuty / cadence);
    }

    /// <summary>
    /// 땅에 닿아 있는 비율. 닿은 시간 = 거리 ÷ 속도여야 발이 미끄러지지 않으므로 여기서 거꾸로 구한다.
    /// </summary>
    public static float DutyFactor(float speed, float cadence, float stanceTravel, float maxDuty)
    {
        if (speed <= 0f)
        {
            return maxDuty;
        }
        return Clamp(stanceTravel * cadence / speed, 0.01f, maxDuty);
    }

    /// <summary>
    /// 걸음 자리(cycle)에서 발의 위치.
    /// along: 앞(+0.5) ~ 뒤(-0.5). 여기에 stanceTravel을 곱하면 미터가 된다.
    /// lift: 든 높이 0~1. 0이면 땅에 닿아 있다.
    /// </summary>
    public static void FootPosition(float cycle, float duty, out float along, out float lift)
    {
        cycle = Repeat01(cycle);
        if (cycle < duty)
        {
            along = 0.5f - cycle / duty;
            lift = 0f;
            return;
        }
        float t = (cycle - duty) / (1f - duty);
        along = -0.5f + t * t * (3f - 2f * t); // 부드럽게 출발하고 부드럽게 닿는다
        lift = (float)System.Math.Sin(t * System.Math.PI);
    }

    /// <summary>
    /// 팔 흔들기와 몸 기울기는 예전부터 "sin(phase)"로 움직인다. 그 박자에 다리를 맞춘 걸음 자리를 준다.
    /// phase = π일 때 왼발이 몸 바로 아래에서 땅을 딛는다. halfStep = 오른발(반 걸음 뒤)이면 true.
    /// </summary>
    public static float CycleFromPhase(float phase, float duty, bool halfStep)
    {
        return Repeat01(phase / (2f * (float)System.Math.PI) - 0.5f + duty * 0.5f + (halfStep ? 0.5f : 0f));
    }

    /// <summary>발을 앞뒤로 along(m)만큼 보내려면 다리를 몇 도 기울여야 하는지. 앞이 +.</summary>
    public static float LegAngleDegrees(float along, float legLength)
    {
        if (legLength <= 0f)
        {
            return 0f;
        }
        return (float)(System.Math.Asin(Clamp(along / legLength, -1f, 1f)) * 180.0 / System.Math.PI);
    }

    /// <summary>
    /// 곧은 다리를 기울이면 발끝이 이만큼(m) 올라간다. 그만큼 엉덩이를 내려야 발이 땅에 남는다.
    /// </summary>
    public static float LegRise(float angleDegrees, float legLength)
    {
        return legLength * (1f - (float)System.Math.Cos(angleDegrees * System.Math.PI / 180.0));
    }

    // 네 발 동물의 발 순서 (leg: 0 앞왼, 1 앞오, 2 뒤왼, 3 뒤오). 값 = 그 발이 땅에 닿는 때 (걸음 한 번 중 0~1).
    //   걷기: 뒤왼 → 앞왼 → 뒤오 → 앞오. 실제 여우·산양이 천천히 걷는 순서다.
    //   속보: 대각선 두 발이 같이.
    //   질주: 뒤 두 발이 거의 같이 차고, 이어서 앞 두 발이 받는다.
    private static readonly float[] WalkTouchdown = { 0.25f, 0.75f, 0f, 0.5f };
    private static readonly float[] TrotTouchdown = { 0.5f, 1f, 0f, 0.5f };
    private static readonly float[] GallopTouchdown = { 0.5f, 0.62f, 0f, 0.12f };

    /// <summary>
    /// 네 발 동물의 발마다 걸음이 어긋나는 정도(0~1). trot: 0 걷기 → 1 속보, gallop: 0 속보 → 1 질주.
    /// 두 값을 섞어 쓰므로 빨라질 때 발 순서가 툭 바뀌지 않는다.
    /// </summary>
    public static float FourLegOffset(int leg, float trot, float gallop)
    {
        float walkToTrot = LerpCircle(WalkTouchdown[leg], TrotTouchdown[leg], Clamp(trot, 0f, 1f));
        return LerpCircle(walkToTrot, GallopTouchdown[leg], Clamp(gallop, 0f, 1f));
    }

    /// <summary>0~1을 되풀이하는 값으로 접는다 (1.2 → 0.2, -0.3 → 0.7).</summary>
    public static float Repeat01(float value)
    {
        float result = value - (float)System.Math.Floor(value);
        return result >= 1f ? 0f : result; // 아주 작은 음수는 반올림되어 1이 될 수 있다
    }

    // 시계처럼 도는 값(0과 1이 같은 자리)을 가까운 쪽으로 섞는다. 0.9와 0.1의 중간은 0.5가 아니라 0이다.
    private static float LerpCircle(float a, float b, float t)
    {
        float difference = Repeat01(b - a + 0.5f) - 0.5f;
        return Repeat01(a + difference * t);
    }

    private static float Lerp(float a, float b, float t)
    {
        return a + (b - a) * Clamp(t, 0f, 1f);
    }

    private static float Clamp(float value, float min, float max)
    {
        return value < min ? min : (value > max ? max : value);
    }
}
