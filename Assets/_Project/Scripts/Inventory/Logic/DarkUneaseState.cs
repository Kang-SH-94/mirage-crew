// =============================================================================
// DarkUneaseState.cs
// 역할: 어둠 불안(0~1)의 계산만 담당한다. 화면·랜턴을 모르는 순수 계산이라 자동 테스트가 쉽다.
// 쓰는 곳: DarkUnease (화면 쪽)가 매 프레임 Step을 부른다.
// =============================================================================
public class DarkUneaseState
{
    private readonly float secondsToFull;
    private readonly float secondsToCalm;
    private readonly float dimLightRate;

    public float Value { get; private set; } // 0 ~ 1

    public DarkUneaseState(float secondsToFull, float secondsToCalm, float dimLightRate)
    {
        this.secondsToFull = secondsToFull;
        this.secondsToCalm = secondsToCalm;
        this.dimLightRate = dimLightRate;
    }

    /// <summary>
    /// dark: 지금 어두운 지역인가. lit: 랜턴 불이 켜져 있는가. fuelEmpty: 연료가 떨어졌는가 (희미한 불).
    /// 어둡고 불이 없으면 차오르고, 연료가 없는 희미한 불이면 천천히 차오르고, 그 밖에는 가라앉는다.
    /// </summary>
    public void Step(float deltaSeconds, bool dark, bool lit, bool fuelEmpty)
    {
        float rate;
        if (!dark) { rate = -1f / secondsToCalm; }
        else if (!lit) { rate = 1f / secondsToFull; }
        else if (fuelEmpty) { rate = dimLightRate / secondsToFull; }
        else { rate = -1f / secondsToCalm; }
        float next = Value + rate * deltaSeconds;
        Value = next < 0f ? 0f : (next > 1f ? 1f : next);
    }
}
