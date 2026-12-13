// =============================================================================
// MonsterRuleMath.cs
// 역할: 몬스터 규칙 중 "숫자만 넣으면 답이 나오는" 계산 모음. 자동 테스트(MonsterRuleTests)가 붙어 있다.
//   - 여우가 얼마를 훔치나
//   - 석상을 누가 "보고 있나" (보는 방향과 거리)
//   - 흉내 상자를 동료 몇 명이 비틀면 얼마나 빨리 열리나
//   - 던진 돌이 언제 어디에 있나 (포물선)와, 어떤 몸에 먼저 맞나
// 붙이는 곳: 어디에도 붙이지 않는다. static 함수 모음이라 MonsterRuleMath.StealAmount(...)처럼 부른다.
//
// 왜 따로 떼었나: 재화(돈)와 판정은 핵심 규칙이라 테스트를 붙여야 한다 (CLAUDE.md 1번).
// 씬이나 물리 없이 숫자만으로 확인할 수 있게 Physics나 MonoBehaviour를 쓰지 않는다.
// =============================================================================
using UnityEngine;

public static class MonsterRuleMath
{

    /// <summary>
    /// 빛먹이 무리가 대원에게 닿았을 때: 손에 켜진 랜턴이 있으면 유리에 달라붙어 불을 덮고(피해 없음),
    /// 없으면 몸을 문다(작은 피해). 테스트 지적 (2026-12-13): "문다고 꺼진다니 좀 이상한데".
    /// 두 결과를 나눠서 왜 꺼졌는지(덮어서) 눈으로 알게 한다.
    /// </summary>
    public static bool LightEatersSmotherLantern(bool lanternHeld)
    {
        return lanternHeld;
    }

    /// <summary>
    /// 빛먹이 무리가 이 대원의 불빛을 느끼는 거리. 켜진 랜턴이 없으면 0 (어둠 속 맨손은 보이지 않는다).
    /// 랜턴을 들어 올리면 빛이 더 넓게 퍼져 더 멀리서 알아챈다 (raisedMultiplier배).
    /// 테스트 지적 (2026-12-13): "랜턴을 보고 달려드는 애들인데 랜턴을 들면 쫓아낸다는 게 이상해" → 들어 올리면 오히려 더 끌린다.
    /// </summary>
    public static float LightEatersSenseRadius(bool lanternLit, bool lanternRaised, float senseRadius, float raisedMultiplier)
    {
        if (!lanternLit)
        {
            return 0f;
        }
        return lanternRaised ? senseRadius * Mathf.Max(1f, raisedMultiplier) : senseRadius;
    }

    /// <summary>
    /// 무리가 불(화로)에 닿아 타 버렸는지. 무리 가운데와 불꽃의 수평 거리 기준.
    /// 테스트 요청 (2026-12-13): "불을 보면 달려들어서 죽는다" → 영원히 없애는 방법.
    /// </summary>
    public static bool LightEatersBurnedByFire(float flatDistanceToFire, float burnRadius)
    {
        return flatDistanceToFire <= burnRadius;
    }

    /// <summary>
    /// 빛을 먹은 뒤 몸이 빛나는 정도 (0~1). 먹은 직후 가장 밝고 glowSeconds 동안 서서히 어두워진다.
    /// 테스트 요청 (2026-12-13): "빛먹이라는 이름이 있으니까 빛을 먹고 나면 빛나는 것도 괜찮겠어".
    /// 먹은 무리가 빛나면 "방금 누구 랜턴을 덮었구나"를 멀리서도 알 수 있다.
    /// </summary>
    public static float LightEatersGlow(float secondsSinceFed, float glowSeconds)
    {
        if (glowSeconds <= 0f || secondsSinceFed < 0f || secondsSinceFed >= glowSeconds)
        {
            return 0f;
        }
        float t = secondsSinceFed / glowSeconds;
        return 1f - t * t; // 처음엔 천천히, 끝에 빨리 어두워진다 (빛이 오래 남아 보이게)
    }

    /// <summary>
    /// 몬스터가 사람을 칠 수 있는지: 손이 닿는 거리 안이고, 둘 사이에 벽이 없어야 한다.
    /// 거리만 보면 벽 너머 사람도 맞는다 (테스트 지적: "수호 석상이 벽을 뚫고 공격해").
    /// </summary>
    public static bool CanStrike(float flatDistance, float hitRadius, bool clearLine)
    {
        return clearLine && flatDistance <= hitRadius;
    }

    /// <summary>
    /// 빛을 먹은 무리가 다시 불빛에 달려들 수 있는지: 몸이 빛나는 동안은 배불러 달려들지 않고, 빛이 다 꺼지면 다시 노린다.
    /// 사용자 결정 (2026-12-13): "빛이 안 날 때만 달려드는 걸로 하자" — 빛남이 곧 "지금은 안전" 신호라 눈으로 읽힌다.
    /// </summary>
    public static bool LightEatersReadyToHunt(float secondsSinceFed, float glowSeconds)
    {
        return LightEatersGlow(secondsSinceFed, glowSeconds) <= 0f;
    }

    /// <summary>
    /// 다시 노릴 때 불(화로)로 갈지 랜턴으로 갈지. 기본은 화로 쪽이고, 랜턴이 화로보다 margin(미터)보다 더 가까울 때만 랜턴으로 간다.
    /// 사용자 결정 (2026-12-13): "가까운 곳으로 가되, 거리 차이가 크지 않으면 화로로 우선" (난이도 조절용 여유값).
    /// 화로나 랜턴 중 하나만 있으면 있는 쪽으로 간다 (없는 쪽은 음수 거리로 넘긴다).
    /// </summary>
    public static bool LightEatersPrefersFire(float fireDistance, float lanternDistance, float margin)
    {
        if (fireDistance < 0f)
        {
            return false; // 켜진 화로가 없다
        }
        if (lanternDistance < 0f)
        {
            return true; // 노릴 랜턴이 없다
        }
        return !(lanternDistance + margin < fireDistance);
    }

    /// <summary>
    /// 여우가 이 사람을 노려도 되는지: 주머니에 골드가 있어야 한다 (테스트 지적: 골드 0인데 훔치는 동작·소리가 났다).
    /// </summary>
    public static bool FoxMayTarget(int pocket)
    {
        return pocket > 0;
    }

    /// <summary>
    /// 맨손으로 쫓기: 털기 전 여우에게 빠르게 움직이는 사람이 shooRadius 안으로 뛰어들었는지.
    /// speed = 그 사람 수평 속도, slowSpeed = 여우가 "느리다"고 보는 속도, flatDistance = 여우와의 수평 거리.
    /// </summary>
    public static bool FoxScaredByRusher(float speed, float slowSpeed, float flatDistance, float shooRadius)
    {
        return speed > slowSpeed && flatDistance <= shooRadius;
    }

    /// <summary>
    /// 여우가 가져가는 금액. 주머니의 일정 비율을 가져가되 최소·최대 사이로 맞춘다.
    /// 주머니에 최소 금액보다 적게 있으면 있는 만큼만. 빈 주머니면 0.
    /// 예: 주머니 100, 25% → 25. 주머니 12, 최소 5 → 5. 주머니 3 → 3. 주머니 1000, 최대 40 → 40.
    /// </summary>
    public static int StealAmount(int pocket, float fraction, int min, int max)
    {
        if (pocket <= 0)
        {
            return 0;
        }
        // 반올림 대신 내림: 손해를 보는 쪽(플레이어)에게 조금 유리하게.
        int amount = Mathf.FloorToInt(pocket * Mathf.Clamp01(fraction));
        if (max < min)
        {
            max = min; // Inspector 실수 대비
        }
        amount = Mathf.Clamp(amount, min, max);
        return Mathf.Min(amount, pocket);
    }

    /// <summary>
    /// 이 사람이 이 물체를 "보고 있는지" (가림 검사는 빼고 방향과 거리만).
    /// watcherYawDegrees: 그 사람이 보는 좌우 방향 (0 = +Z 북쪽, 90 = +X 동쪽. Unity의 y 회전과 같다).
    /// 1인칭이라 몸 방향 = 카메라 좌우 방향이다. 위아래(고개)는 보지 않는다 (네트워크로 오지 않는 값이라).
    /// </summary>
    public static bool IsWatching(Vector3 watcherPosition, float watcherYawDegrees, Vector3 targetPosition,
        float halfAngleDegrees, float maxDistance)
    {
        float dx = targetPosition.x - watcherPosition.x;
        float dz = targetPosition.z - watcherPosition.z;
        float sqrDistance = dx * dx + dz * dz;
        if (sqrDistance > maxDistance * maxDistance)
        {
            return false;
        }
        if (sqrDistance < 0.0001f)
        {
            return true; // 바로 붙어 있으면 본 것으로 친다
        }
        // 보는 방향과 물체 방향 사이 각도. Atan2(x, z) = Unity y 회전과 같은 기준의 각도.
        float targetYaw = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
        float difference = Mathf.Abs(Mathf.DeltaAngle(watcherYawDegrees, targetYaw));
        return difference <= halfAngleDegrees;
    }

    /// <summary>
    /// 흉내 상자 비틀어 열기 진행도를 한 걸음 올린다 (0~1). 동료가 많을수록 빨리 열린다.
    /// helperCount = 지금 옆에서 E를 누르고 있는 동료 수 (물린 사람은 빼고).
    /// </summary>
    public static float StepRescue(float progress, int helperCount, float deltaTime, float rescueSeconds)
    {
        if (helperCount <= 0)
        {
            return progress; // 아무도 안 도와주면 그대로 (줄어들지는 않는다: 손을 잠깐 떼도 괜찮게)
        }
        float speed = helperCount / Mathf.Max(0.1f, rescueSeconds);
        return Mathf.Min(1f, progress + speed * deltaTime);
    }

    /// <summary>던진 돌의 t초 뒤 위치 (포물선). 공기 저항은 없다고 친다.</summary>
    public static Vector3 StonePosition(Vector3 origin, Vector3 velocity, float gravity, float t)
    {
        // 고등학교 물리: 위치 = 처음 + 속도 × 시간 + ½ × 중력 × 시간²
        Vector3 position = origin + velocity * t;
        position.y += 0.5f * gravity * t * t;
        return position;
    }

    /// <summary>
    /// 돌의 한 구간(from → to)이 공 모양 몸(가운데, 반지름)을 지나가는지.
    /// 맞으면 0~1 사이 값(구간의 어디쯤에서 처음 닿는지)을 hitFraction에 넣고 true.
    /// 방법: 선분 위에서 공 가운데에 가장 가까운 점을 찾아, 그 거리가 반지름 안이면 맞은 것이다.
    /// </summary>
    public static bool SegmentHitsSphere(Vector3 from, Vector3 to, Vector3 center, float radius, out float hitFraction)
    {
        hitFraction = 0f;
        Vector3 segment = to - from;
        float lengthSqr = segment.sqrMagnitude;
        float t = 0f;
        if (lengthSqr > 0.000001f)
        {
            // 가장 가까운 점의 위치 (0 = from, 1 = to). Dot = 두 방향이 얼마나 같은 쪽인지.
            t = Mathf.Clamp01(Vector3.Dot(center - from, segment) / lengthSqr);
        }
        Vector3 closest = from + segment * t;
        if ((closest - center).sqrMagnitude > radius * radius)
        {
            return false;
        }
        hitFraction = t;
        return true;
    }

    /// <summary>
    /// 사람 수에 맞춰 가짜 몬스터 수를 정한다 (min ~ max, 후보가 그보다 적으면 후보 수까지).
    /// random01: 0 이상 1 미만의 주사위 값 (테스트에서 정해서 넣을 수 있게 밖에서 받는다).
    /// </summary>
    public static int PickFakeCount(int min, int max, int available, double random01)
    {
        if (max < min)
        {
            max = min;
        }
        int count = min + (int)(random01 * (max - min + 1));
        if (count > max)
        {
            count = max;
        }
        return Mathf.Clamp(count, 0, Mathf.Max(0, available));
    }

    // ---------------------------------------------------------------- 여우 도망·다시 나타나기 (2026-12 테스트 지적)

    /// <summary>
    /// 오르막 한 걸음이 "걸어 오를 수 있는 비탈"인지. rise = 오른 높이, run = 수평으로 간 거리.
    /// maxSlopeTan = 오를 수 있는 기울기의 탄젠트 (50도 = 1.19). 0.03m는 땅 울퉁불퉁함 여유.
    /// 왜: 예전에는 한 걸음마다 0.5m(턱 높이)까지 오르게 해서, 한 프레임 13cm 걸음으로도 50cm씩 올라 벽을 탔다.
    /// </summary>
    public static bool IsGentleRise(float rise, float run, float maxSlopeTan)
    {
        return rise <= run * maxSlopeTan + 0.03f;
    }

    /// <summary>
    /// 훔친 뒤 지난 시간에 따른 여우 도망 속도. 처음 burstSeconds 동안만 전속력(fastSpeed),
    /// 그 뒤 easeSeconds에 걸쳐 slowSpeed로 부드럽게 줄어든다 (테스트 지적: 처음만 빠르고 곧 느려져야 한다).
    /// </summary>
    public static float FoxFleeSpeed(float secondsSinceSteal, float burstSeconds, float fastSpeed, float slowSpeed, float easeSeconds)
    {
        if (secondsSinceSteal <= burstSeconds)
        {
            return fastSpeed;
        }
        float t = easeSeconds > 0f ? Mathf.Clamp01((secondsSinceSteal - burstSeconds) / easeSeconds) : 1f;
        return Mathf.Lerp(fastSpeed, slowSpeed, t);
    }

    /// <summary>
    /// 도망 방향 후보의 점수 (클수록 좋다). 탁 트인 땅을 가장 크게 본다: 벽 쪽으로 붙어 달리지 않게.
    /// awayDot = 쫓는 사람 반대쪽과 얼마나 같은지 (-1~1), clearFraction = 앞쪽 걸을 수 있는 거리 비율 (0~1),
    /// sideOpenFraction = 앞쪽 끝 양옆이 트였는지 비율 (0~1, 벽 옆이면 낮다), keepDot = 지금 방향과 얼마나 같은지 (-1~1, 갈팡질팡 방지).
    /// </summary>
    public static float FoxFleeScore(float awayDot, float clearFraction, float sideOpenFraction, float keepDot)
    {
        if (clearFraction <= 0f)
        {
            return -10f; // 바로 앞이 벽·낭떠러지: 고르지 않는다
        }
        return clearFraction * 2f + sideOpenFraction * 1.2f + awayDot * 1f + keepDot * 0.3f;
    }

    /// <summary>
    /// 다시 나타날 여우 굴 번호. 굴이 둘 이상이면 방금 숨은 굴(current)이 아닌 다른 굴 중 하나 (테스트 지적: 위치가 늘 같다).
    /// random01: 0 이상 1 미만 주사위 값.
    /// </summary>
    public static int PickNextDen(int denCount, int current, double random01)
    {
        if (denCount <= 1)
        {
            return 0;
        }
        int pick = (int)(random01 * (denCount - 1));
        if (pick >= denCount - 1)
        {
            pick = denCount - 2;
        }
        // current를 건너뛴다: 0..count-2 중 하나를 고르고, current 이상이면 하나 밀어 준다
        return current >= 0 && pick >= current ? pick + 1 : pick;
    }

    /// <summary>굴로 숨은 뒤 다시 나타나기까지 시간: 최소 minSeconds + 0~spreadSeconds 무작위 (매번 같은 박자로 나오지 않게).</summary>
    public static float FoxRespawnSeconds(float minSeconds, float spreadSeconds, double random01)
    {
        return minSeconds + Mathf.Max(0f, spreadSeconds) * (float)random01;
    }

    // ---------------------------------------------------------------- 돌 던지기 힘 모으기·깨짐 (2026-12 테스트 요청)

    /// <summary>
    /// 왼쪽 클릭을 누르고 있던 시간으로 모은 힘 (0~1). 처음에 빨리 차고 끝에서 천천히 찬다 (짧게 눌러도 손맛이 있게).
    /// </summary>
    public static float ThrowCharge(float heldSeconds, float chargeSeconds)
    {
        if (chargeSeconds <= 0f)
        {
            return 1f;
        }
        float t = Mathf.Clamp01(heldSeconds / chargeSeconds);
        return 1f - (1f - t) * (1f - t); // 처음 빠르고 끝 느린 곡선 (ease-out)
    }

    /// <summary>모은 힘(0~1)에 따른 던지기 빠르기. 힘 0 = minSpeed, 1 = maxSpeed.</summary>
    public static float ThrowSpeed(float charge01, float minSpeed, float maxSpeed)
    {
        return Mathf.Lerp(minSpeed, maxSpeed, Mathf.Clamp01(charge01));
    }

    /// <summary>
    /// 땅·벽에 부딪힌 빠르기로 돌이 깨지는지. 깨지지 않은 돌은 떨어진 자리에서 다시 주울 수 있다.
    /// 모든 PC가 같은 던지기를 같은 식으로 계산하므로, 누구 화면에서나 같은 돌이 깨진다.
    /// </summary>
    public static bool StoneBreaks(float impactSpeed, float breakImpactSpeed)
    {
        return impactSpeed >= breakImpactSpeed;
    }
    /// <summary>
    /// 몸을 낮출 때 다리를 벌리는 각도(도). 엉덩이가 drop만큼 내려가도 발이 땅에 남도록
    /// 길이 legLength인 다리를 기울인다: cos(각도) = (다리 길이 - 낮춘 높이) / 다리 길이.
    /// 몸만 내리고 다리를 그대로 두면 발이 땅 속으로 들어가 다리가 짧아 보인다 (테스트 지적: 여우 디자인이 이상해).
    /// </summary>
    public static float CrouchLegSplayDegrees(float drop, float legLength)
    {
        if (legLength <= 0f || drop <= 0f)
        {
            return 0f;
        }
        float ratio = System.Math.Max(0f, (legLength - drop) / legLength);
        return (float)(System.Math.Acos(System.Math.Min(1f, ratio)) * 180.0 / System.Math.PI);
    }

    /// <summary>
    /// 돌이 면에 부딪힌 뒤의 속도. 면에 수직인 성분은 뒤집고 restitution만큼만 남기고(튀어 오름),
    /// 면을 따라 미끄러지는 성분은 tangentKeep만큼 남긴다(마찰). normal은 부딪힌 면의 바깥 방향(길이 1).
    /// </summary>
    public static Vector3 StoneBounceVelocity(Vector3 incoming, Vector3 normal, float restitution, float tangentKeep)
    {
        float intoSurface = Vector3.Dot(incoming, normal);
        if (intoSurface >= 0f)
        {
            return incoming; // 면에서 멀어지는 중이면 그대로
        }
        Vector3 normalPart = normal * intoSurface;
        Vector3 tangentPart = incoming - normalPart;
        return tangentPart * tangentKeep - normalPart * restitution;
    }
}
