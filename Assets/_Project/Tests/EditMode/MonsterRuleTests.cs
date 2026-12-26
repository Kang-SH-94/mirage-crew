// =============================================================================
// MonsterRuleTests.cs  (자동 테스트, 에디터 전용)
// 역할: 몬스터 규칙 계산(MonsterRuleMath)이 약속대로 되는지 자동으로 확인한다.
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
//
// 확인하는 것: 여우가 훔치는 금액(비율·최소·최대·잔액 한도), 석상을 "보고 있다"의 각도·거리,
//              흉내 상자 구하기 속도(동료 수), 돌의 포물선과 몸 맞히기, 가짜 몬스터 수.
// =============================================================================
using NUnit.Framework;
using UnityEngine;

public class MonsterRuleTests
{
    // ---------------------------------------------------------------- 여우가 훔치는 금액

    [Test]
    public void Steal_TakesFractionWithinMinMax()
    {
        Assert.AreEqual(25, MonsterRuleMath.StealAmount(100, 0.25f, 5, 40), "100의 25%");
        Assert.AreEqual(40, MonsterRuleMath.StealAmount(1000, 0.25f, 5, 40), "최대 40");
        Assert.AreEqual(5, MonsterRuleMath.StealAmount(12, 0.25f, 5, 40), "12의 25%는 3이지만 최소 5");
    }

    [Test]
    public void Steal_NeverMoreThanPocket()
    {
        Assert.AreEqual(3, MonsterRuleMath.StealAmount(3, 0.25f, 5, 40), "주머니에 3밖에 없으면 3");
        Assert.AreEqual(0, MonsterRuleMath.StealAmount(0, 0.25f, 5, 40), "빈 주머니");
        Assert.AreEqual(0, MonsterRuleMath.StealAmount(-7, 0.25f, 5, 40), "음수 잔액도 0");
    }

    [Test]
    public void Steal_RoundsDownInPlayersFavor()
    {
        Assert.AreEqual(9, MonsterRuleMath.StealAmount(39, 0.25f, 1, 40), "9.75는 9로 내림");
    }

    // ---------------------------------------------------------------- 석상: 보고 있나

    [Test]
    public void Watching_InsideAngleAndDistance()
    {
        Vector3 watcher = Vector3.zero;
        Vector3 statueNorth = new Vector3(0f, 0f, 10f);
        Assert.IsTrue(MonsterRuleMath.IsWatching(watcher, 0f, statueNorth, 38f, 35f), "정면");
        Assert.IsTrue(MonsterRuleMath.IsWatching(watcher, 30f, statueNorth, 38f, 35f), "30도 옆으로 봐도 각도 안");
        Assert.IsFalse(MonsterRuleMath.IsWatching(watcher, 60f, statueNorth, 38f, 35f), "60도면 못 본다");
        Assert.IsFalse(MonsterRuleMath.IsWatching(watcher, 180f, statueNorth, 38f, 35f), "등 돌림");
        Assert.IsFalse(MonsterRuleMath.IsWatching(watcher, 0f, new Vector3(0f, 0f, 50f), 38f, 35f), "너무 멀다");
    }

    [Test]
    public void Watching_UsesUnityYawConvention()
    {
        // Unity y 회전 90도 = +X(동쪽)를 본다
        Assert.IsTrue(MonsterRuleMath.IsWatching(Vector3.zero, 90f, new Vector3(10f, 0f, 0f), 10f, 35f));
        // -170도와 190도는 같은 방향 (각도가 360을 넘나들어도 맞게)
        Assert.IsTrue(MonsterRuleMath.IsWatching(Vector3.zero, 190f, new Vector3(-1.7f, 0f, -10f), 10f, 35f));
        Assert.IsTrue(MonsterRuleMath.IsWatching(Vector3.zero, -170f, new Vector3(-1.7f, 0f, -10f), 10f, 35f));
    }

    // ---------------------------------------------------------------- 흉내 상자 구하기

    [Test]
    public void Rescue_MoreHelpersAreFaster()
    {
        float alone = MonsterRuleMath.StepRescue(0f, 1, 1f, 2.5f);
        float pair = MonsterRuleMath.StepRescue(0f, 2, 1f, 2.5f);
        Assert.AreEqual(0.4f, alone, 0.0001f, "한 명이면 2.5초에 다 열린다");
        Assert.AreEqual(0.8f, pair, 0.0001f, "두 명이면 두 배");
        Assert.AreEqual(1f, MonsterRuleMath.StepRescue(0.9f, 3, 1f, 2.5f), "1을 넘지 않는다");
        Assert.AreEqual(0.5f, MonsterRuleMath.StepRescue(0.5f, 0, 1f, 2.5f), "아무도 안 도우면 그대로 (줄지 않는다)");
    }

    // ---------------------------------------------------------------- 던진 돌

    [Test]
    public void Stone_FollowsParabola()
    {
        Vector3 start = new Vector3(0f, 2f, 0f);
        Vector3 velocity = new Vector3(0f, 10f, 5f);
        Vector3 atOne = MonsterRuleMath.StonePosition(start, velocity, -20f, 1f);
        // 높이 = 2 + 10×1 + ½×(-20)×1² = 2, 앞으로 5m
        Assert.AreEqual(2f, atOne.y, 0.0001f);
        Assert.AreEqual(5f, atOne.z, 0.0001f);
        Assert.AreEqual(start, MonsterRuleMath.StonePosition(start, velocity, -20f, 0f));
    }

    [Test]
    public void Stone_SegmentHitsSphere()
    {
        Vector3 from = new Vector3(0f, 1f, 0f);
        Vector3 to = new Vector3(0f, 1f, 10f);
        Assert.IsTrue(MonsterRuleMath.SegmentHitsSphere(from, to, new Vector3(0.3f, 1f, 5f), 0.5f, out float fraction));
        Assert.AreEqual(0.5f, fraction, 0.01f, "가운데쯤에서 맞는다");
        Assert.IsFalse(MonsterRuleMath.SegmentHitsSphere(from, to, new Vector3(2f, 1f, 5f), 0.5f, out _), "옆으로 비켜 감");
        Assert.IsFalse(MonsterRuleMath.SegmentHitsSphere(from, to, new Vector3(0f, 1f, 12f), 0.5f, out _), "구간보다 멀다");
        Assert.IsTrue(MonsterRuleMath.SegmentHitsSphere(from, from, from, 0.1f, out _), "길이 0 구간도 안전하다");
    }

    // ---------------------------------------------------------------- 가짜 몬스터 수

    [Test]
    public void FakeCount_StaysInRangeAndSpots()
    {
        Assert.AreEqual(1, MonsterRuleMath.PickFakeCount(1, 2, 6, 0.0));
        Assert.AreEqual(2, MonsterRuleMath.PickFakeCount(1, 2, 6, 0.99));
        Assert.AreEqual(1, MonsterRuleMath.PickFakeCount(1, 2, 1, 0.99), "자리가 하나뿐이면 하나");
        Assert.AreEqual(0, MonsterRuleMath.PickFakeCount(1, 2, 0, 0.5), "자리가 없으면 0");
        Assert.AreEqual(3, MonsterRuleMath.PickFakeCount(3, 1, 6, 0.5), "최대가 최소보다 작게 잘못 들어가도 깨지지 않는다");
    }

    // ---------------------------------------------------------------- 여우: 빈 주머니, 맨손으로 쫓기

    [Test]
    public void Fox_DoesNotTargetEmptyPocket()
    {
        // 버그 재현: 골드 0인 사람도 노려서 훔치는 동작·소리가 났다
        Assert.IsFalse(MonsterRuleMath.FoxMayTarget(0), "빈 주머니는 노리지 않는다");
        Assert.IsFalse(MonsterRuleMath.FoxMayTarget(-3), "잘못된 음수도 노리지 않는다");
        Assert.IsTrue(MonsterRuleMath.FoxMayTarget(1));
    }

    [Test]
    public void Fox_ScaredByRusherOnlyWhenFastAndClose()
    {
        Assert.IsTrue(MonsterRuleMath.FoxScaredByRusher(7f, 2.6f, 2f, 2.4f), "달려서 가까이 오면 물러난다");
        Assert.IsFalse(MonsterRuleMath.FoxScaredByRusher(1f, 2.6f, 2f, 2.4f), "천천히 다가오면 겁먹지 않는다 (노리는 대상)");
        Assert.IsFalse(MonsterRuleMath.FoxScaredByRusher(7f, 2.6f, 5f, 2.4f), "멀리서 뛰는 것은 상관없다");
    }

    [Test]
    public void Step_CannotClimbWallInSmallSteps()
    {
        // 테스트 지적 "벽도 타고": 13cm 걸음에 50cm 오르기(약 75도)는 벽이다. 같은 걸음에 10cm 오르기(약 37도)는 비탈.
        Assert.IsFalse(MonsterRuleMath.IsGentleRise(0.5f, 0.13f, 1.19f), "작은 걸음으로 턱 높이만큼 오르면 벽 타기");
        Assert.IsTrue(MonsterRuleMath.IsGentleRise(0.1f, 0.13f, 1.19f), "완만한 비탈은 오른다");
        Assert.IsTrue(MonsterRuleMath.IsGentleRise(-0.6f, 0.13f, 1.19f), "내리막은 기울기 제한 없음 (낭떠러지는 따로 1m로 막는다)");
    }

    [Test]
    public void Fox_FleeFastOnlyAtStartThenSlowerThanRun()
    {
        Assert.AreEqual(7.6f, MonsterRuleMath.FoxFleeSpeed(1f, 2.5f, 7.6f, 4.6f, 1f), 0.001f, "처음엔 전속력");
        Assert.AreEqual(6.1f, MonsterRuleMath.FoxFleeSpeed(3f, 2.5f, 7.6f, 4.6f, 1f), 0.001f, "줄어드는 중");
        float later = MonsterRuleMath.FoxFleeSpeed(8f, 2.5f, 7.6f, 4.6f, 1f);
        Assert.AreEqual(4.6f, later, 0.001f, "그 뒤로는 느리게");
        Assert.Less(later, 7f, "나중 도망은 플레이어 달리기(7)보다 느려야 쫓아갈 수 있다");
    }

    [Test]
    public void Fox_PrefersOpenGroundOverWallSide()
    {
        // 정반대쪽이지만 벽에 붙은 길 vs 조금 비껴 있지만 탁 트인 땅 → 트인 땅을 고른다 (테스트 지적: 벽 쪽으로만 간다)
        float wallSide = MonsterRuleMath.FoxFleeScore(1f, 1f, 0f, 1f);
        float openGround = MonsterRuleMath.FoxFleeScore(0.5f, 1f, 1f, 0.5f);
        Assert.Greater(openGround, wallSide);
        Assert.Less(MonsterRuleMath.FoxFleeScore(1f, 0f, 0f, 1f), MonsterRuleMath.FoxFleeScore(-1f, 0.34f, 0f, -1f), "바로 앞이 막힌 쪽은 고르지 않는다");
    }

    [Test]
    public void LightEaters_SmotherHeldLantern_BiteOnlyBareHanded()
    {
        // 테스트 지적: "문다고 꺼진다니 이상해". 랜턴을 들었으면 덮어서 끄고(피해 없음), 맨손이면 문다(랜턴 그대로)
        Assert.IsTrue(MonsterRuleMath.LightEatersSmotherLantern(true));
        Assert.IsFalse(MonsterRuleMath.LightEatersSmotherLantern(false));
    }

    [Test]
    public void Fox_RespawnsAtDifferentDenAndNotTooSoon()
    {
        for (int current = 0; current < 3; current++)
        {
            for (double r = 0; r < 1; r += 0.1)
            {
                int pick = MonsterRuleMath.PickNextDen(3, current, r);
                Assert.AreNotEqual(current, pick, "방금 숨은 굴이 아닌 다른 굴");
                Assert.IsTrue(pick >= 0 && pick <= 2, "굴 번호 범위");
            }
        }
        Assert.AreEqual(0, MonsterRuleMath.PickNextDen(1, 0, 0.7), "굴이 하나면 그 굴");
        Assert.AreEqual(90f, MonsterRuleMath.FoxRespawnSeconds(90f, 60f, 0.0), 0.001f);
        Assert.AreEqual(150f, MonsterRuleMath.FoxRespawnSeconds(90f, 60f, 0.9999999), 0.01f);
        Assert.GreaterOrEqual(new FoxRules().respawnSeconds, 60f, "다시 나타나기까지 1분 이상 (테스트 지적: 너무 빠르다)");
    }

    [Test]
    public void Stone_LongerHoldThrowsFaster()
    {
        Assert.AreEqual(0f, MonsterRuleMath.ThrowCharge(0f, 0.9f), 0.001f, "바로 떼면 힘 0");
        Assert.AreEqual(1f, MonsterRuleMath.ThrowCharge(2f, 0.9f), 0.001f, "오래 눌러도 1을 넘지 않는다");
        float half = MonsterRuleMath.ThrowCharge(0.45f, 0.9f);
        Assert.Greater(half, 0.5f, "처음에 빨리 찬다 (짧게 눌러도 손맛)");
        StoneRules rules = new StoneRules();
        float tap = MonsterRuleMath.ThrowSpeed(0f, rules.minThrowSpeed, rules.maxThrowSpeed);
        float full = MonsterRuleMath.ThrowSpeed(1f, rules.minThrowSpeed, rules.maxThrowSpeed);
        Assert.Greater(full, tap, "끝까지 모으면 더 빠르다 = 더 멀리");
    }

    [Test]
    public void Stone_BreaksOnlyOnHardImpact()
    {
        StoneRules rules = new StoneRules();
        Assert.IsFalse(MonsterRuleMath.StoneBreaks(rules.minThrowSpeed, rules.breakImpactSpeed), "살짝 던진 돌은 깨지지 않아 다시 줍는다");
        Assert.IsTrue(MonsterRuleMath.StoneBreaks(rules.maxThrowSpeed, rules.breakImpactSpeed), "끝까지 모아 벽에 정면으로 던지면 깨진다");
    }
    [Test]
    public void LightEaters_NoticeOnlyLitLantern_RaisedFromFarther()
    {
        // 테스트 지적: "랜턴을 보고 달려드는 애들인데 랜턴을 들면 쫓아낸다는 이상해". 불빛이 없으면 못 느끼고, 들어 올리면 더 멀리서 느낀다.
        LightEaterRules rules = new LightEaterRules();
        Assert.AreEqual(0f, MonsterRuleMath.LightEatersSenseRadius(false, false, rules.senseRadius, rules.raisedSenseMultiplier), 0.001f, "맨손(불빛 없음)은 보이지 않는다");
        Assert.AreEqual(0f, MonsterRuleMath.LightEatersSenseRadius(false, true, rules.senseRadius, rules.raisedSenseMultiplier), 0.001f, "꺼진 랜턴은 들어도 보이지 않는다");
        float held = MonsterRuleMath.LightEatersSenseRadius(true, false, rules.senseRadius, rules.raisedSenseMultiplier);
        float raised = MonsterRuleMath.LightEatersSenseRadius(true, true, rules.senseRadius, rules.raisedSenseMultiplier);
        Assert.AreEqual(rules.senseRadius, held, 0.001f);
        Assert.Greater(raised, held, "들어 올린 랜턴은 쫓아내지 않고 오히려 더 멀리서 끌어들인다");
    }

    [Test]
    public void LightEaters_RestLongAfterFeeding()
    {
        // "리젠량을 좀 줄이자": 한 번 덮은 뒤 곧바로 다시 덮치지 않게 오래 쉰다 (예전 5초)
        LightEaterRules rules = new LightEaterRules();
        Assert.GreaterOrEqual(rules.glowSeconds, 20f);
        Assert.Greater(rules.glowSeconds, rules.snuffSeconds, "랜턴이 다시 켜진 뒤에도 빛나는 동안은 오지 않는다 (쉬는 시간 = 빛나는 시간)");
    }

    [Test]
    public void LightEaters_BurnInFire()
    {
        LightEaterRules rules = new LightEaterRules();
        Assert.IsTrue(MonsterRuleMath.LightEatersBurnedByFire(0.5f, rules.burnRadius));
        Assert.IsFalse(MonsterRuleMath.LightEatersBurnedByFire(3f, rules.burnRadius));
        Assert.Greater(rules.fireLureRadius, rules.senseRadius * rules.raisedSenseMultiplier, "불은 어떤 랜턴보다 멀리서 무리를 끈다 (불 붙이기가 어렵지 않게)");
    }

    [Test]
    public void LightEaters_GlowFadesAfterFeeding()
    {
        // "빛을 먹고 나면 빛나는 것도 괜찮겠어": 먹은 직후 가장 밝고 서서히 어두워진다
        Assert.AreEqual(1f, MonsterRuleMath.LightEatersGlow(0f, 20f), 0.001f);
        Assert.Greater(MonsterRuleMath.LightEatersGlow(5f, 20f), MonsterRuleMath.LightEatersGlow(15f, 20f));
        Assert.AreEqual(0f, MonsterRuleMath.LightEatersGlow(20f, 20f), 0.001f);
        Assert.AreEqual(0f, MonsterRuleMath.LightEatersGlow(-1f, 20f), 0.001f, "먹기 전에는 빛나지 않는다");
    }

    [Test]
    public void Statue_DoesNotStrikeThroughWalls()
    {
        // 테스트 지적: "수호 석상이 벽을 뚫고 공격해" — 닿는 거리여도 벽이 사이에 있으면 못 친다
        Assert.IsFalse(MonsterRuleMath.CanStrike(1.0f, 1.3f, false), "벽 너머");
        Assert.IsTrue(MonsterRuleMath.CanStrike(1.0f, 1.3f, true));
        Assert.IsFalse(MonsterRuleMath.CanStrike(2.0f, 1.3f, true), "너무 멀다");
    }

    [Test]
    public void LightEaters_HuntOnlyWhenNotGlowing()
    {
        // 사용자 결정: "빛이 안 날 때만 달려드는 걸로 하자"
        Assert.IsFalse(MonsterRuleMath.LightEatersReadyToHunt(0f, 25f), "막 먹었을 때(가장 밝음)는 달려들지 않는다");
        Assert.IsFalse(MonsterRuleMath.LightEatersReadyToHunt(24.5f, 25f), "희미하게라도 빛나면 달려들지 않는다");
        Assert.IsTrue(MonsterRuleMath.LightEatersReadyToHunt(25f, 25f), "빛이 다 꺼지면 다시 노린다");
    }
    [Test]
    public void LightEaters_PreferFireUnlessLanternClearlyCloser()
    {
        // 사용자 결정: 거리 차이가 크지 않으면 화로 우선, 랜턴이 여유 거리(6m)보다 더 가까울 때만 랜턴
        Assert.IsTrue(MonsterRuleMath.LightEatersPrefersFire(10f, 8f, 6f), "랜턴이 조금 더 가까워도 화로");
        Assert.IsTrue(MonsterRuleMath.LightEatersPrefersFire(10f, 4f, 6f), "딱 여유 거리만큼 가까우면 아직 화로");
        Assert.IsFalse(MonsterRuleMath.LightEatersPrefersFire(10f, 3f, 6f), "랜턴이 훨씬 가까우면 랜턴");
        Assert.IsTrue(MonsterRuleMath.LightEatersPrefersFire(20f, -1f, 6f), "랜턴이 없으면 화로");
        Assert.IsFalse(MonsterRuleMath.LightEatersPrefersFire(-1f, 5f, 6f), "화로가 없으면 랜턴");
    }
    [Test]
    public void Fox_CrouchKeepsFeetOnGround()
    {
        // 다리를 벌린 뒤 발 높이 = 엉덩이 높이 - 낮춘 높이 - 다리 길이 × cos(각도) = 땅(0) 그대로
        float legLength = 0.42f, hip = 0.44f, drop = 0.07f;
        float angle = MonsterRuleMath.CrouchLegSplayDegrees(drop, legLength);
        float foot = hip - drop - legLength * (float)System.Math.Cos(angle * System.Math.PI / 180.0);
        Assert.AreEqual(hip - legLength, foot, 0.001f);
        Assert.AreEqual(0f, MonsterRuleMath.CrouchLegSplayDegrees(0f, legLength));
        Assert.AreEqual(90f, MonsterRuleMath.CrouchLegSplayDegrees(1f, legLength), 0.001f); // 다리보다 더 낮추면 바닥에 눕는 각도까지만
    }

    [Test]
    public void StoneBounce_FloorKeepsSomeSpeedAndReversesVertical()
    {
        Vector3 result = MonsterRuleMath.StoneBounceVelocity(new Vector3(8f, -10f, 0f), Vector3.up, 0.4f, 0.75f);
        Assert.AreEqual(6f, result.x, 0.001f, "옆 속도는 마찰로 75%만 남는다");
        Assert.AreEqual(4f, result.y, 0.001f, "수직 속도는 뒤집히고 40%만 남는다 (튀어 오름)");
    }

    [Test]
    public void StoneBounce_WallSendsStoneBack()
    {
        Vector3 result = MonsterRuleMath.StoneBounceVelocity(new Vector3(10f, 0f, 0f), Vector3.left, 0.4f, 0.75f);
        Assert.AreEqual(-4f, result.x, 0.001f, "벽에 맞으면 반대쪽으로 40%");
    }

    [Test]
    public void StoneBounce_MovingAwayIsUnchanged()
    {
        Vector3 v = new Vector3(1f, 5f, 0f);
        Assert.AreEqual(v, MonsterRuleMath.StoneBounceVelocity(v, Vector3.up, 0.4f, 0.75f));
    }
}
