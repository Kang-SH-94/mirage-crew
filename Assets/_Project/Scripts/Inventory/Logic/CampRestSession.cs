// =============================================================================
// CampRestSession.cs
// 역할: 모닥불 옆에서 쉬는 동안 "몇 초마다 체력을 얼마나 채울지" 계산한다. 나무 조각을 넣으면 한동안 더 빨리 찬다.
// 붙이는 곳: 붙이지 않는다. CampfireRest가 쉬는 동안 하나를 들고 매 프레임 Tick을 부른다. 자동 테스트가 이 계산을 확인한다.
//
// 체력은 정수(100 기준)인데 한 프레임에 채우는 양은 0.0x라서, 소수 부분을 모아 두었다가
// 1이 넘을 때만 정수로 내보낸다. (그냥 반올림하면 프레임이 높을수록 영영 안 차거나 더 빨리 찬다)
// =============================================================================

public class CampRestSession
{
    private readonly float baseHealPerSecond;
    private readonly float boostMultiplier;
    private readonly float boostSecondsPerWood;

    private float boostRemaining;
    private float fraction;

    public CampRestSession(float baseHealPerSecond, float boostMultiplier, float boostSecondsPerWood)
    {
        this.baseHealPerSecond = baseHealPerSecond < 0f ? 0f : baseHealPerSecond;
        this.boostMultiplier = boostMultiplier < 1f ? 1f : boostMultiplier;
        this.boostSecondsPerWood = boostSecondsPerWood < 0f ? 0f : boostSecondsPerWood;
    }

    /// <summary>불이 세진 시간이 남아 있는지. 화면 안내(불꽃 세기)에 쓴다.</summary>
    public bool IsBoosted => boostRemaining > 0f;

    public float BoostRemainingSeconds => boostRemaining;

    /// <summary>쉬기를 새로 시작한다. 모아 둔 소수점과 이전 불 세기를 지운다.</summary>
    public void Reset()
    {
        boostRemaining = 0f;
        fraction = 0f;
    }

    /// <summary>나무 조각 하나를 불에 넣었다: 센 불 시간이 늘어난다 (연달아 넣으면 쌓인다).</summary>
    public void AddWood()
    {
        boostRemaining += boostSecondsPerWood;
    }

    /// <summary>deltaTime만큼 지났다. 이번에 실제로 채울 체력(정수, 0 이상)을 돌려준다.</summary>
    public int Tick(float deltaTime)
    {
        if (deltaTime <= 0f)
        {
            return 0;
        }

        // 센 불이 이번 시간 중 얼마나 탔는지 따로 센다 (센 불이 중간에 꺼져도 정확하게)
        float boostedTime = boostRemaining < deltaTime ? boostRemaining : deltaTime;
        if (boostedTime < 0f)
        {
            boostedTime = 0f;
        }
        boostRemaining -= boostedTime;
        if (boostRemaining < 0f)
        {
            boostRemaining = 0f;
        }

        float normalTime = deltaTime - boostedTime;
        fraction += baseHealPerSecond * (normalTime + boostedTime * boostMultiplier);

        int whole = (int)fraction; // 소수점 아래를 버린다
        fraction -= whole;
        return whole;
    }
}
