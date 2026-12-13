// =============================================================================
// CampRestSessionTests.cs  (자동 테스트, 에디터 전용)
// 역할: 모닥불 쉬기의 체력 회복 계산(CampRestSession)이 약속대로 되는지 자동으로 확인한다.
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
//
// 확인하는 것: 1초에 정해진 양이 차고, 프레임 길이와 상관없이 같은 양이 차며(소수점 모으기),
//              나무 조각을 넣으면 한동안만 배율이 적용되고, 그 시간이 끝나면 원래 속도로 돌아온다.
// =============================================================================
using NUnit.Framework;

public class CampRestSessionTests
{
    // 1초에 2, 센 불이면 3배, 나무 조각 하나가 10초
    private static CampRestSession Create()
    {
        return new CampRestSession(2f, 3f, 10f);
    }

    private static int RunFor(CampRestSession session, float seconds, float frameTime)
    {
        int total = 0;
        int frames = (int)(seconds / frameTime + 0.5f);
        for (int i = 0; i < frames; i++)
        {
            total += session.Tick(frameTime);
        }
        return total;
    }

    [Test]
    public void Heals_BaseRate_PerSecond()
    {
        CampRestSession session = Create();
        Assert.AreEqual(20, RunFor(session, 10f, 0.1f));
    }

    [Test]
    public void SameAmount_ForAnyFrameRate()
    {
        // 30fps와 144fps 같은 10초라도 거의 같게 찬다 (한 칸 차이: 소수점 모으기 덕분에 잃지 않는다)
        int slow = RunFor(Create(), 10f, 1f / 30f);
        int fast = RunFor(Create(), 10f, 1f / 144f);
        Assert.AreEqual(20, slow, 1);
        Assert.AreEqual(20, fast, 1);
    }

    [Test]
    public void Wood_BoostsForLimitedTime_ThenReturnsToBase()
    {
        CampRestSession session = Create();
        session.AddWood();
        Assert.IsTrue(session.IsBoosted);

        // 센 불 10초: 2 x 3 x 10 = 60. 0.1초씩 더하면 소수점 오차가 조금 쌓여서, 10.2초 돌리고 한 칸 오차를 허용한다
        // (뒤의 0.2초는 기본 속도로 0.4가 더해진다)
        Assert.AreEqual(60, RunFor(session, 10.2f, 0.1f), 1);
        Assert.IsFalse(session.IsBoosted, "10초가 지나면 불이 원래대로");
        // 그 뒤 10초는 기본 속도: 20
        Assert.AreEqual(20, RunFor(session, 10f, 0.1f), 1);
    }

    [Test]
    public void Wood_StacksTime()
    {
        CampRestSession session = Create();
        session.AddWood();
        session.AddWood();
        Assert.AreEqual(20f, session.BoostRemainingSeconds, 0.001f);
    }

    [Test]
    public void BoostEndsInTheMiddleOfAFrame_IsCountedExactly()
    {
        CampRestSession session = Create();
        session.AddWood(); // 10초
        // 한 프레임에 15초가 지났다고 치면: 센 불 10초(60) + 기본 5초(10) = 70
        Assert.AreEqual(70, session.Tick(15f));
    }

    [Test]
    public void ZeroOrNegativeTime_HealsNothing()
    {
        CampRestSession session = Create();
        Assert.AreEqual(0, session.Tick(0f));
        Assert.AreEqual(0, session.Tick(-1f));
    }

    [Test]
    public void Reset_ClearsBoostAndFraction()
    {
        CampRestSession session = Create();
        session.AddWood();
        session.Tick(0.2f);
        session.Reset();
        Assert.IsFalse(session.IsBoosted);
        Assert.AreEqual(0, session.Tick(0.2f), "남은 소수점도 지워진다 (0.4)");
    }

    [Test]
    public void Wood_BonusHealIsCapped()
    {
        // 기본 2/초, 3배, 10초, 나무 조각 하나의 덤 한계 12: 10초 동안 덤은 최대 12 (제한 없으면 40)
        CampRestSession session = new CampRestSession(2f, 3f, 10f, 12f);
        session.AddWood();
        int healed = RunFor(session, 10f, 0.02f);
        Assert.LessOrEqual(healed, 20 + 12 + 1); // 기본 20 + 덤 12
        Assert.GreaterOrEqual(healed, 20 + 12 - 1);
        Assert.IsFalse(session.IsBoosted);
    }
}
