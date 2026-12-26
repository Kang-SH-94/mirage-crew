// =============================================================================
// HazeFrontMath.cs
// 역할: 긴박감 장치 "신기루 열기"의 순수 계산.
//       지역에 들어온 뒤 몇 초가 지났는지로 "열기 앞머리가 길을 따라 몇 m까지 왔는지"를 정하고,
//       어떤 위치가 길의 몇 m 지점에 해당하는지(길 위로 내린 가장 가까운 점)를 잰다.
// 붙이는 곳: 어디에도 붙이지 않는다. MirageHeatFront(World/Urgency)가 부른다.
//
// 왜 따로 떼었나: 시간과 거리 계산이 틀리면 "아직 안 왔는데 아프다" 같은 버그가 되므로
//   자동 테스트(Tests/EditMode/HazeFrontMathTests.cs)를 붙인다. Unity 없이 숫자만으로 확인할 수 있다.
//
// 길은 위에서 내려다본 점들의 줄(x, z)이다. 높이(y)는 쓰지 않는다 (언덕을 오르내려도 길 거리는 같게 본다).
// 지역마다 한 번 길 길이를 재고, 위치 재기는 0.25초에 한 번만 하므로 성능 부담이 없다. 새 메모리를 만들지 않는다.
// =============================================================================
using System;

public static class HazeFrontMath
{
    /// <summary>앞머리가 아직 출발하지 않았을 때 돌려주는 값. 어떤 길 위 거리보다 작다.</summary>
    public const float NotStarted = -1f;

    /// <summary>
    /// 지금 열기 앞머리가 길 시작점에서 몇 m까지 왔는지.
    /// secondsInRegion: 지역에 들어온 뒤 지난 초
    /// calmSeconds: 열기가 피어오르기 전 조용한 시간
    /// sweepSeconds: 피어오른 뒤 길 끝까지 덮는 데 걸리는 시간
    /// routeLength: 길 전체 길이(m)
    /// 조용한 시간에는 NotStarted. 끝까지 덮은 뒤에는 routeLength에서 멈춘다.
    /// </summary>
    public static float FrontDistance(float secondsInRegion, float calmSeconds, float sweepSeconds, float routeLength)
    {
        if (secondsInRegion < calmSeconds || routeLength <= 0f)
        {
            return NotStarted;
        }
        if (sweepSeconds <= 0f)
        {
            return routeLength; // Inspector에 0을 넣으면 한 번에 다 덮는다 (0으로 나누기 방지)
        }
        float t = (secondsInRegion - calmSeconds) / sweepSeconds;
        return Math.Min(1f, t) * routeLength;
    }

    /// <summary>
    /// 길 위 progress(m) 지점에 있는 사람이 열기 속에 있는지.
    /// 앞머리와 같은 자리면 안이라고 본다 (경계에서 들락날락 깜빡이지 않게 MirageHeatFront가 여유를 따로 둔다).
    /// </summary>
    public static bool IsInside(float progress, float frontDistance)
    {
        return frontDistance != NotStarted && progress <= frontDistance;
    }

    /// <summary>점 줄의 전체 길이 (m). 점이 2개보다 적으면 0.</summary>
    public static float RouteLength(float[] xs, float[] zs)
    {
        if (xs == null || zs == null || xs.Length < 2 || xs.Length != zs.Length)
        {
            return 0f;
        }
        float total = 0f;
        for (int i = 1; i < xs.Length; i++)
        {
            total += Distance(xs[i - 1], zs[i - 1], xs[i], zs[i]);
        }
        return total;
    }

    /// <summary>
    /// (px, pz) 위치를 길 위로 내렸을 때, 길 시작점에서 몇 m 지점인지.
    /// 길 조각마다 가장 가까운 점을 찾고, 그중 제일 가까운 조각을 쓴다.
    /// </summary>
    public static float ProjectOnRoute(float[] xs, float[] zs, float px, float pz)
    {
        if (xs == null || zs == null || xs.Length < 2 || xs.Length != zs.Length)
        {
            return 0f;
        }
        float bestSquared = float.MaxValue;
        float bestProgress = 0f;
        float walked = 0f; // 지금 조각 시작점까지의 길 거리
        for (int i = 1; i < xs.Length; i++)
        {
            float ax = xs[i - 1], az = zs[i - 1];
            float dx = xs[i] - ax, dz = zs[i] - az;
            float lengthSquared = dx * dx + dz * dz;
            float segmentLength = (float)Math.Sqrt(lengthSquared);
            // t = 조각 위에서 몇 % 지점이 가장 가까운지 (0 = 조각 시작, 1 = 조각 끝)
            float t = lengthSquared > 0f ? ((px - ax) * dx + (pz - az) * dz) / lengthSquared : 0f;
            t = Math.Max(0f, Math.Min(1f, t));
            float cx = ax + dx * t, cz = az + dz * t;
            float squared = (px - cx) * (px - cx) + (pz - cz) * (pz - cz);
            if (squared < bestSquared)
            {
                bestSquared = squared;
                bestProgress = walked + segmentLength * t;
            }
            walked += segmentLength;
        }
        return bestProgress;
    }

    /// <summary>
    /// 길 시작점에서 distance(m) 지점의 위치(x, z)와 길이 향하는 방향(dirX, dirZ, 길이 1).
    /// 열기 벽을 그 자리에 세우고 길을 가로지르게 돌릴 때 쓴다.
    /// </summary>
    public static void PointAt(float[] xs, float[] zs, float distance,
        out float x, out float z, out float dirX, out float dirZ)
    {
        x = 0f; z = 0f; dirX = 0f; dirZ = 1f;
        if (xs == null || zs == null || xs.Length < 2 || xs.Length != zs.Length)
        {
            return;
        }
        float remaining = Math.Max(0f, distance);
        for (int i = 1; i < xs.Length; i++)
        {
            float segmentLength = Distance(xs[i - 1], zs[i - 1], xs[i], zs[i]);
            bool isLast = i == xs.Length - 1;
            if (remaining <= segmentLength || isLast)
            {
                float t = segmentLength > 0f ? Math.Min(1f, remaining / segmentLength) : 0f;
                x = xs[i - 1] + (xs[i] - xs[i - 1]) * t;
                z = zs[i - 1] + (zs[i] - zs[i - 1]) * t;
                if (segmentLength > 0f)
                {
                    dirX = (xs[i] - xs[i - 1]) / segmentLength;
                    dirZ = (zs[i] - zs[i - 1]) / segmentLength;
                }
                return;
            }
            remaining -= segmentLength;
        }
    }

    private static float Distance(float ax, float az, float bx, float bz)
    {
        float dx = bx - ax, dz = bz - az;
        return (float)Math.Sqrt(dx * dx + dz * dz);
    }
}
