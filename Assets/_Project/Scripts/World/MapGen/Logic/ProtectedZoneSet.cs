// =============================================================================
// ProtectedZoneSet.cs  (순수 C# 규칙, 엔진 없이 테스트 가능)
// 역할: "여기에는 바위·나무·소품·함정을 놓지 않는다"는 보호 구역 목록.
//       테스트 지적 "진행에 필요한 곳(길, 지역 입구)이 돌로 막혀 있다" → 배치 단계가 놓기 전에 Blocks(...)로 묻고,
//       맵을 다 만든 뒤 검사(ProtectedZoneCheck)가 구역 안의 장식을 치운다.
//   - 원 구역: 입구·출구, 캠프, 사다리, 기믹·퍼즐 앞 같은 "점" (가운데 + 반지름)
//   - 길 구역: 꺾은선 길 (점들 + 길 폭의 절반)
// 좌표는 땅 위 평면 (x, z)만 쓴다. 엔진 없이 테스트하려고 Vector2 대신 float 두 개를 쓴다.
// =============================================================================
using System;
using System.Collections.Generic;

public sealed class ProtectedZoneSet
{
    private struct Circle
    {
        public float x, z, radius;
        public string label;
    }

    private struct Segment
    {
        public float ax, az, bx, bz, halfWidth;
        public string label;
    }

    private readonly List<Circle> circles = new List<Circle>();
    private readonly List<Segment> segments = new List<Segment>();

    public int CircleCount => circles.Count;
    public int SegmentCount => segments.Count;

    /// <summary>점 보호 구역: (x, z)에서 radius 안.</summary>
    public void AddCircle(float x, float z, float radius, string label)
    {
        circles.Add(new Circle { x = x, z = z, radius = Math.Max(0f, radius), label = label });
    }

    /// <summary>길 보호 구역: points는 x0, z0, x1, z1, ... 순서. 길 가운데선에서 halfWidth 안.</summary>
    public void AddPath(float[] points, float halfWidth, string label)
    {
        if (points == null)
        {
            return;
        }
        for (int i = 0; i + 3 < points.Length; i += 2)
        {
            segments.Add(new Segment
            {
                ax = points[i], az = points[i + 1], bx = points[i + 2], bz = points[i + 3],
                halfWidth = Math.Max(0f, halfWidth), label = label,
            });
        }
    }

    /// <summary>
    /// (x, z)에 반지름 objectRadius인 물체를 놓으면 보호 구역에 닿는지. 닿으면 어느 구역인지 label로 알려 준다.
    /// </summary>
    public bool Blocks(float x, float z, float objectRadius, out string label)
    {
        for (int i = 0; i < circles.Count; i++)
        {
            Circle c = circles[i];
            float dx = x - c.x, dz = z - c.z;
            float reach = c.radius + objectRadius;
            if (dx * dx + dz * dz < reach * reach)
            {
                label = c.label;
                return true;
            }
        }
        for (int i = 0; i < segments.Count; i++)
        {
            Segment s = segments[i];
            if (DistanceToSegment(x, z, s) < s.halfWidth + objectRadius)
            {
                label = s.label;
                return true;
            }
        }
        label = null;
        return false;
    }

    // 점에서 선분까지의 가장 가까운 거리
    private static float DistanceToSegment(float x, float z, Segment s)
    {
        float vx = s.bx - s.ax, vz = s.bz - s.az;
        float lengthSquared = vx * vx + vz * vz;
        float t = lengthSquared > 0f ? ((x - s.ax) * vx + (z - s.az) * vz) / lengthSquared : 0f;
        t = Math.Max(0f, Math.Min(1f, t));
        float px = s.ax + vx * t - x, pz = s.az + vz * t - z;
        return (float)Math.Sqrt(px * px + pz * pz);
    }
}
