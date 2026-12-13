// =============================================================================
// LanternFuelState.cs
// 역할: 랜턴 연료가 얼마나 남았는지 계산한다 (초 단위). 쓰면 줄고, 기름으로 채운다. 순수 계산이다.
// 붙이는 곳: 붙이지 않는다. LanternFuel(플레이어에 붙는 스크립트)이 하나 들고 있다. 자동 테스트가 확인한다.
//
// 연료가 다 떨어져도 완전한 암흑이 되지는 않는다 (밝기를 줄일 뿐, 그 값은 LanternFuel이 정한다).
// 어둠이 무서운 게임이 아니라 "준비를 챙기는" 게임이라서다.
// =============================================================================

public class LanternFuelState
{
    private readonly float maxSeconds;
    private float currentSeconds;

    public LanternFuelState(float maxSeconds)
    {
        this.maxSeconds = maxSeconds < 1f ? 1f : maxSeconds;
        currentSeconds = this.maxSeconds; // 처음에는 가득
    }

    public float MaxSeconds => maxSeconds;
    public float CurrentSeconds => currentSeconds;
    public bool IsEmpty => currentSeconds <= 0f;
    public bool IsFull => currentSeconds >= maxSeconds;

    /// <summary>남은 비율 0~1.</summary>
    public float Fraction01 => currentSeconds / maxSeconds;

    /// <summary>연료를 쓴다 (불이 켜져 있는 동안). 0 밑으로 내려가지 않는다.</summary>
    public void Drain(float seconds)
    {
        if (seconds <= 0f)
        {
            return;
        }
        currentSeconds -= seconds;
        if (currentSeconds < 0f)
        {
            currentSeconds = 0f;
        }
    }

    /// <summary>기름을 넣는다. 가득을 넘지 않는다. 실제로 채운 초를 돌려준다.</summary>
    public float Refill(float seconds)
    {
        if (seconds <= 0f)
        {
            return 0f;
        }
        float before = currentSeconds;
        currentSeconds += seconds;
        if (currentSeconds > maxSeconds)
        {
            currentSeconds = maxSeconds;
        }
        return currentSeconds - before;
    }

    /// <summary>
    /// 남은 연료 비율로 정하는 밝기 배율. dimStartFraction 이상이면 1, 그 아래에서 0이 될 때까지 emptyBrightness로 내려간다.
    /// </summary>
    public static float BrightnessFactor(float fraction01, float dimStartFraction, float emptyBrightness)
    {
        float t = dimStartFraction > 0f ? fraction01 / dimStartFraction : 1f;
        t = t < 0f ? 0f : (t > 1f ? 1f : t);
        return emptyBrightness + (1f - emptyBrightness) * t;
    }

    /// <summary>
    /// 손에 든 랜턴(1인칭 LanternRaise) 불빛 세기. 들어 올린 정도로 기본~올린 세기 사이를 고르고 연료 배율을 곱한다.
    /// 테스트 지적 (2026-12-13): "연료가 0이 되었는데 여전히 밝아" — 손 랜턴 불빛이 연료를 보지 않고 늘 같은 세기였다.
    /// </summary>
    public static float HeldLightIntensity(float baseIntensity, float raisedIntensity, float raise01, bool lit, float fuelFactor)
    {
        if (!lit)
        {
            return 0f;
        }
        float r = raise01 < 0f ? 0f : (raise01 > 1f ? 1f : raise01);
        float f = fuelFactor < 0f ? 0f : (fuelFactor > 1f ? 1f : fuelFactor);
        return (baseIntensity + (raisedIntensity - baseIntensity) * r) * f;
    }
}
