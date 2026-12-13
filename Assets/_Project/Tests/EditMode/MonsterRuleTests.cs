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
}
