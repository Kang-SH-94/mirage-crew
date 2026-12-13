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
}
