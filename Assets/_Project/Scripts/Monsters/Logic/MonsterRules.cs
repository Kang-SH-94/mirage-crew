// =============================================================================
// MonsterRules.cs
// 역할: 몬스터 다섯 종과 던지는 돌, 가짜 몬스터(환각)에 쓰는 숫자 모음.
// 붙이는 곳: 직접 붙이지 않는다. MonsterDirector(서버 역할)의 Inspector 안에 몬스터별 묶음으로 펼쳐진다.
//
// [Serializable]: 다른 컴포넌트 안에 넣으면 Inspector에 칸이 펼쳐져 보이게 해 준다.
// 숫자만 들어 있다. 계산은 MonsterRuleMath(자동 테스트 있음)와 몬스터 두뇌(Brains)가 한다.
// 거리는 미터, 시간은 초, 속도는 초당 미터. 플레이어 걷기 4, 달리기 7, 체력 100이 기준이다.
// =============================================================================
using System;
using UnityEngine;

[Serializable]
public class MonsterRules
{
    public FoxRules fox = new FoxRules();
    public GoatRules goat = new GoatRules();
    public LightEaterRules lightEaters = new LightEaterRules();
    public StatueRules statue = new StatueRules();
    public MimicRules mimic = new MimicRules();
    public StoneRules stone = new StoneRules();
    public FakeMonsterRules fakes = new FakeMonsterRules();
}

[Serializable]
public class FoxRules
{
    [Tooltip("이 거리 안의 사람을 노린다")]
    public float noticeRadius = 14f;
    [Tooltip("이 속도보다 느린 사람을 노린다. 유물을 든 사람(느림)과 상자 여는 사람(멈춤)이 걸린다")]
    public float targetSlowSpeed = 2.6f;
    [Tooltip("느린 채로 이만큼 있어야 노리기 시작한다")]
    public float targetSlowSeconds = 2f;
    [Tooltip("살금살금 다가가는 속도")]
    public float sneakSpeed = 3.4f;
    [Tooltip("이 거리까지 붙으면 주머니를 턴다")]
    public float stealReach = 1.1f;
    [Tooltip("맨손으로 쫓기: 살금살금 다가오거나 덮칠 준비를 하는 여우에게 이 거리 안으로 뛰어들면(빠르게 움직이면) 놀라서 달아난다")]
    public float shooRadius = 2.4f;
    [Tooltip("이 거리까지 다가오면 멈춰서 덮칠 준비를 한다 (예고 동작)")]
    public float pounceRadius = 2.6f;
    [Tooltip("덮치기 전 몸을 낮추고 꼬리를 흔드는 시간 (초). 이때 달아나면 피할 수 있다")]
    public float pounceWindupSeconds = 0.7f;
    [Tooltip("덮칠 때 뛰어드는 속도")]
    public float pounceSpeed = 7f;
    [Tooltip("덮치는 시간 (초). 이 안에 못 닿으면 놓친 것")]
    public float pounceSeconds = 0.45f;
    [Tooltip("주머니에서 가져가는 비율. 0.25 = 25%")]
    [Range(0f, 1f)] public float stealFraction = 0.25f;
    [Tooltip("한 번에 가져가는 최소 금액 (주머니에 그만큼 있을 때)")]
    public int stealMin = 5;
    [Tooltip("한 번에 가져가는 최대 금액")]
    public int stealMax = 40;
    [Tooltip("훔친 직후 전속력으로 달리는 시간. 이 한 번만 빠르고, 그 뒤로는 trotSpeed로 느려진다")]
    public float fleeBurstSeconds = 2.5f;
    [Tooltip("전속력 달리기 속도")]
    public float fleeSpeed = 7.6f;
    [Tooltip("헐떡이며 느려지는 시간. 이때 따라잡아 붙잡을 수 있다")]
    public float tiredSeconds = 3f;
    [Tooltip("헐떡일 때 속도")]
    public float tiredSpeed = 1.6f;
    [Tooltip("훔친 뒤 이만큼 지나면 굴로 숨어 돈과 함께 사라진다")]
    public float escapeSeconds = 12f;
    [Tooltip("사람 몸이 이 거리 안에 닿으면 붙잡힌다")]
    public float catchRadius = 1.2f;
    [Tooltip("돌에 맞거나 붙잡힌 뒤 어지러운 시간")]
    public float stunSeconds = 1.5f;
    [Tooltip("한 번 털고(또는 놓치고) 난 뒤 다시 노리기까지 쉬는 시간")]
    public float cooldownSeconds = 30f;
    [Tooltip("굴로 숨은 뒤 다시 나타나기까지 최소 시간. 여기에 0~respawnSpreadSeconds초가 무작위로 더해진다")]
    public float respawnSeconds = 90f;
    [Tooltip("돈을 되찾게 해 준 사람(돌로 맞히거나 붙잡은 사람)의 기여도")]
    public int recoverContribution = 5;
    [Tooltip("첫 전속력 뒤 도망 속도. 달리기(7)보다 느려서 쫓으면 따라잡을 수 있다")]
    public float trotSpeed = 4.6f;
    [Tooltip("전속력에서 trotSpeed로 줄어드는 데 걸리는 시간 (초)")]
    public float slowdownSeconds = 1f;
    [Tooltip("도망 방향을 다시 고르는 간격 (초). 짧을수록 벽을 잘 피하지만 광선 검사가 늘어난다")]
    public float fleeReplanSeconds = 0.25f;
    [Tooltip("도망 방향 후보마다 앞쪽 몇 m까지 걸을 수 있는 땅인지 본다")]
    public float fleeProbeDistance = 4.5f;
    [Tooltip("다시 나타나기까지 더해지는 무작위 시간 (초)")]
    public float respawnSpreadSeconds = 60f;
}

[Serializable]
public class GoatRules
{
    [Tooltip("이 거리 안에 사람이 오면 앞발을 구르기 시작한다")]
    public float alertRadius = 9f;
    [Tooltip("앞발 구르기(돌진 예고) 시간. 이 사이에 옆으로 비켜야 한다")]
    public float telegraphSeconds = 1.2f;
    [Tooltip("돌진 속도")]
    public float chargeSpeed = 11f;
    [Tooltip("한 번 돌진하는 최대 거리")]
    public float chargeDistance = 16f;
    [Tooltip("돌진 중 이 거리 안의 사람을 들이받는다")]
    public float hitRadius = 1.1f;
    [Tooltip("들이받힌 피해")]
    public int damage = 20;
    [Tooltip("밀려나는 세기 (옆으로)")]
    public float knockback = 9f;
    [Tooltip("밀려날 때 튀어 오르는 세기")]
    public float knockUp = 4f;
    [Tooltip("바위·벽에 부딪혀 어지러운 시간. 이 사이에 지나간다")]
    public float dazeSeconds = 3f;
    [Tooltip("돌진이 끝난 뒤 숨 고르는 시간")]
    public float restSeconds = 2.5f;
    [Tooltip("평소 걷는 속도")]
    public float walkSpeed = 1.4f;
    [Tooltip("집(서 있던 곳)에서 이만큼까지만 다닌다")]
    public float leashRadius = 14f;
    [Tooltip("돌이 이 거리 안에 떨어지면 그쪽을 보고 돌진한다 (유인)")]
    public float lureRadius = 12f;
}

[Serializable]
public class LightEaterRules
{
    [Tooltip("이 거리 안의 켜진 랜턴 불빛을 느끼고 몰려온다. 맨손(불빛 없음)은 느끼지 못한다")]
    public float senseRadius = 12f;
    [Tooltip("랜턴을 들어 올리면 빛이 넓게 퍼져 이 배수만큼 더 멀리서 알아챈다 (1.6 = 12m → 19m)")]
    public float raisedSenseMultiplier = 1.6f;
    [Tooltip("몰려가는 속도. 걷기(4)보다 느려서 랜턴을 넣고 걸어가면 떨칠 수 있다")]
    public float swarmSpeed = 3.2f;
    [Tooltip("(예전 값, 쓰지 않음) 들어 올린 랜턴에 물러나던 거리. 이제 들어 올리면 오히려 더 끌린다")]
    public float repelRadius = 6f;
    [Tooltip("배불러 흩어질 때·돌에 맞아 흩어질 때 속도")]
    public float fleeSpeed = 4.5f;
    [Tooltip("이 거리 안에 닿으면 랜턴 유리에 달라붙어 불을 덮는다 (맨손이면 문다)")]
    public float contactRadius = 1.1f;
    [Tooltip("랜턴이 꺼져 있는 시간")]
    public float snuffSeconds = 8f;
    [Tooltip("맨손일 때 닿으면 무는 피해 (작게). 랜턴을 들었으면 피해 없이 불만 덮는다")]
    public int damage = 5;
    [Tooltip("돌에 맞은 뒤 흩어져 있는 시간")]
    public float scatterSeconds = 5f;
    [Tooltip("(지금은 쓰지 않음: 쉬는 시간 = glowSeconds) 예전 '빛을 먹은 뒤 쉬는 시간'. 옛 값이 남아 있어도 영향 없다")]
    public float restAfterFeedSeconds = 25f;
    [Tooltip("빛을 먹은 뒤 몸이 빛나는 시간 (초). 서서히 어두워지고, 빛나는 동안은 불빛에 달려들지 않는다 (빛이 다 꺼지면 다시 노린다)")]
    public float glowSeconds = 25f;
    [Tooltip("쫓던 불빛이 꺼지면(랜턴을 넣으면) 마지막 불빛 자리를 맴도는 시간 (초). 그 사이 다시 켜면 바로 덮친다")]
    public float searchSeconds = 6f;
    [Tooltip("켜진 화로 불이 이 거리 안에 있으면 무엇보다 먼저 불로 날아든다")]
    public float fireLureRadius = 22f;
    [Tooltip("다시 노릴 때 화로 쪽을 우선하는 여유 거리 (미터). 랜턴이 화로보다 이만큼 넘게 더 가까울 때만 랜턴으로 간다. 클수록 화로를 더 자주 고른다 (난이도 조절)")]
    public float fireFavorMargin = 6f;
    [Tooltip("불로 날아드는 속도 (불에는 더 세게 끌린다)")]
    public float fireLureSpeed = 4.2f;
    [Tooltip("불꽃에 이 거리까지 닿으면 타 버린다 (영원히 사라짐)")]
    public float burnRadius = 0.9f;
    [Tooltip("집에서 이만큼까지만 따라온다 (불로 날아들 때는 상관없다)")]
    public float leashRadius = 18f;
    [Tooltip("집 근처를 떠도는 반지름")]
    public float wanderRadius = 3f;
}

[Serializable]
public class StatueRules
{
    [Tooltip("보는 방향에서 좌우로 이 각도(도) 안에 있으면 \"보고 있다\". 화면 가운데에서 조금 벗어나도 된다")]
    public float watchHalfAngle = 38f;
    [Tooltip("이 거리보다 멀면 봐도 소용없다")]
    public float watchMaxDistance = 35f;
    [Tooltip("이 거리 안의 사람에게 다가온다")]
    public float wakeRadius = 18f;
    [Tooltip("다가오는 속도. 걷기(4)보다 느려서 등 돌리고 걸어도 떨칠 수 있다")]
    public float moveSpeed = 3.2f;
    [Tooltip("이 거리까지 오면 밀쳐 낸다")]
    public float hitRadius = 1.3f;
    [Tooltip("밀쳐 낸 피해")]
    public int damage = 25;
    [Tooltip("밀려나는 세기")]
    public float knockback = 7f;
    [Tooltip("밀쳐 낸 뒤 멈춰 있는 시간")]
    public float cooldownSeconds = 3f;
    [Tooltip("받침돌에서 이만큼까지만 다가온다")]
    public float leashRadius = 22f;
}

[Serializable]
public class MimicRules
{
    [Tooltip("혼자 물려 있으면 이 시간 뒤 뱉어진다")]
    public float spitSeconds = 6f;
    [Tooltip("뱉어질 때 피해")]
    public int spitDamage = 15;
    [Tooltip("뱉어질 때 밀려나는 세기")]
    public float spitKnockback = 6f;
    [Tooltip("동료 한 명이 비틀어 열 때 걸리는 시간. 두 명이면 절반")]
    public float rescueSeconds = 2.5f;
    [Tooltip("동료가 이 거리 안에서 E를 누르고 있어야 비틀어 열 수 있다")]
    public float rescueReach = 2.2f;
    [Tooltip("구해 준 사람마다 받는 기여도")]
    public int rescueContribution = 10;
    [Tooltip("돌에 맞아 움찔하는 시간 (뚜껑이 들썩)")]
    public float flinchSeconds = 1.2f;
    [Tooltip("정체가 드러난 뒤 다시 상자인 척하기까지 시간")]
    public float awakeSeconds = 20f;
}

[Serializable]
public class StoneRules
{
    [Tooltip("한 번에 들 수 있는 돌 수")]
    public int maxStones = 3;
    [Tooltip("(예전 값) 길게 누르기 전의 고정 던지기 빠르기. 이제 minThrowSpeed~maxThrowSpeed를 쓴다. 다음 버전에서 지운다")]
    public float throwSpeed = 16f;
    [Tooltip("돌에 작용하는 중력 (플레이어 중력과 같게)")]
    public float gravity = -20f;
    [Tooltip("이 시간까지만 날아간다 (그 뒤는 땅에 떨어진 것으로)")]
    public float maxFlightSeconds = 2.5f;
    [Tooltip("궤적을 몇 초 간격으로 나눠 검사할지. 작을수록 정확하지만 계산이 는다")]
    public float traceStep = 0.04f;
    [Tooltip("참가자가 보낸 던진 자리와 그 사람 실제 위치가 이만큼 달라도 인정한다 (멀리서 던진 척 막기)")]
    public float originTolerance = 3f;
    [Tooltip("살짝 눌렀다 뗄 때(모으기 0) 던지는 빠르기")]
    public float minThrowSpeed = 11f;
    [Tooltip("끝까지 모아 던질 때 빠르기. 서버도 이 값보다 빠른 돌은 깎는다")]
    public float maxThrowSpeed = 22f;
    [Tooltip("왼쪽 클릭을 이만큼(초) 누르고 있으면 힘이 끝까지 모인다")]
    public float chargeSeconds = 0.9f;
    [Tooltip("이보다 빠르게(초당 m) 땅·벽에 부딪히면 돌이 깨진다 (주울 수 없음). 끝까지 모아 벽에 정면으로 던질 때쯤")]
    public float breakImpactSpeed = 19f;
}

[Serializable]
public class FakeMonsterRules
{
    [Tooltip("환각에 걸린 사람에게 보이는 가짜 몬스터 최소 수")]
    public int minFakes = 1;
    [Tooltip("최대 수")]
    public int maxFakes = 2;
}
