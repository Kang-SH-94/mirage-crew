// =============================================================================
// TripwireWireRules.cs  (순수 C# 규칙, 엔진 없이 테스트 가능)
// 역할: 줄 함정(굴러오는 바위, 흔들 통나무)의 가는 줄이 비탈에서도 땅 위에 "딱 알맞게" 걸리게 계산하고 검사한다.
//       테스트 지적(2026-12-13): 오르막에서 줄이 땅에 파묻히거나 공중에 떠서 어색했다.
//       원인: 줄 높이를 함정 가운데 땅 기준 9cm로 고정했는데, 줄 양 끝(±1.7m)은 비탈 때문에 땅 높이가 달랐다.
// 붙이는 곳: 어디에도 붙이지 않는다. 에디터의 TripwireFit(줄 맞추기)과 TrapPlacementCheck(검사)가 부른다.
//
// 땅 높이는 줄을 따라 같은 간격으로 잰 값 목록(ground)으로 받는다. 첫 값 = 줄 한쪽 끝, 마지막 값 = 반대쪽 끝.
// =============================================================================
using System;

public static class TripwireWireRules
{
    /// <summary>줄이 땅에서 뜨는 기본 높이(m). 발목보다 낮게 숨기려고 9cm (RiggedTrapShapes 주석 참고).</summary>
    public const float RestHeight = 0.09f;

    /// <summary>줄 어느 곳에서도 땅과 이만큼은 떨어져야 한다(m). 더 낮으면 땅에 파묻혀 보인다.</summary>
    public const float MinClearance = 0.04f;

    /// <summary>줄 어느 곳에서도 땅과 이보다 멀면 안 된다(m). 더 높으면 공중에 뜬 줄로 보인다.</summary>
    public const float MaxClearance = 0.30f;

    /// <summary>양 끝 땅 높이 차이 상한(m). 3.4m 줄에서 약 5도. 이보다 가파르면 줄이 비탈을 가로지르는 자리가 아니다.</summary>
    public const float MaxEndHeightDifference = 0.30f;

    /// <summary>
    /// 땅 높이 목록으로 줄 양 끝 높이를 정한다.
    /// 끝은 각자 땅 + RestHeight (비탈을 따라 기울어진 줄). 가운데가 볼록해서 땅에 파묻히면 줄 전체를 들어 올린다.
    /// </summary>
    public static void FitWire(float[] ground, out float startY, out float endY)
    {
        int last = ground.Length - 1;
        startY = ground[0] + RestHeight;
        endY = ground[last] + RestHeight;
        float lift = 0f;
        for (int i = 0; i <= last; i++)
        {
            float t = last == 0 ? 0f : (float)i / last;
            float wireY = startY + (endY - startY) * t;
            lift = Math.Max(lift, ground[i] + RestHeight - wireY); // 가운데 땅이 줄보다 높으면 그만큼 올린다
        }
        startY += lift;
        endY += lift;
    }

    /// <summary>줄이 땅 위 알맞은 높이에 있는지. 아니면 이유를 돌려준다.</summary>
    public static bool IsWireOk(float[] ground, float startY, float endY, out string reason)
    {
        int last = ground.Length - 1;
        float endDifference = Math.Abs(ground[0] - ground[last]);
        if (endDifference > MaxEndHeightDifference)
        {
            reason = "줄 양 끝 땅 높이 차이 " + endDifference.ToString("F2") + "m (상한 " + MaxEndHeightDifference.ToString("F2") + "m): 비탈이 너무 가파르다";
            return false;
        }
        for (int i = 0; i <= last; i++)
        {
            float t = last == 0 ? 0f : (float)i / last;
            float clearance = startY + (endY - startY) * t - ground[i];
            if (clearance < MinClearance - 0.0001f)
            {
                reason = "줄이 땅에 묻힘: 줄 " + (t * 100f).ToString("F0") + "% 지점 땅과 간격 " + clearance.ToString("F2") + "m";
                return false;
            }
            if (clearance > MaxClearance)
            {
                reason = "줄이 공중에 뜸: 줄 " + (t * 100f).ToString("F0") + "% 지점 땅과 간격 " + clearance.ToString("F2") + "m";
                return false;
            }
        }
        reason = null;
        return true;
    }
}
