// =============================================================================
// TrapPlacementRules.cs  (순수 C# 규칙, 엔진 없이 테스트 가능)
// 역할: "이 함정은 어디에 놓아야 실제로 밟히고 맞는가"를 숫자로 판단한다.
//       테스트 지적(2026-12-13): 넓은 열린 땅 한가운데 함정만 덩그러니 있으면 아무도 밟지 않고,
//       길 중간에 줄 하나만 있으면 어색하고, 바위가 굴러가도 맞을 사람이 없다.
// 붙이는 곳: 어디에도 붙이지 않는다. 에디터의 TrapSiteProbe/TrapGate(맵 만들 때)가 부른다.
//
// 함정을 세 가지 "역할"로 나눈다 (종류 → 역할 연결은 TrapGate.RoleOf):
//   Tripwire (줄 함정: 굴러오는 바위, 흔들 통나무): 줄이 길 폭 전체를 가로질러야 한다 → 열린 폭이 줄 길이 이하인 길목에만.
//   Plate (발판 함정: 가시 발판, 꺼지는 땅, 올가미, 독침 바위, 벽 창): 밟을 자리가 좁은 길목이거나, 미끼(보물·상자) 앞.
//   Bait (이빨 덫): 미끼 바로 앞이 가장 좋다. 미끼도 길목도 아니면 열린 땅이다.
//   Cloud (포자 버섯): 시야를 가리는 굽은 곳·갈림길. 폭 제한이 느슨하다.
// 좌표: 함정 기준 옆 방향(오른쪽 +)으로 잰 거리(미터). 엔진 없이 테스트하려고 float만 쓴다.
// =============================================================================
using System;

public enum TrapSiteRole
{
    Tripwire = 0,
    Plate = 1,
    Bait = 2,
    Cloud = 3,
}

/// <summary>길목 입구(깔때기) 바위가 설 자리: 옆으로 start 미터에서 length 미터 동안. length가 0이면 필요 없다.</summary>
public struct GateSide
{
    public float start;
    public float length;
    public bool sealedByBlocker; // 끝이 이미 있는 벽·바위에 닿아 완전히 막힌다 (돌아갈 수 없다)
}

public static class TrapPlacementRules
{
    /// <summary>줄 함정이 허락하는 최대 열린 폭. 줄 길이 3.4m + 여유 (RollingBoulder의 WireHalf 1.7m와 맞춘다).</summary>
    public const float MaxTripwireGap = 3.6f;

    /// <summary>발판 함정이 "길목"으로 인정하는 최대 열린 폭. 발판 한 칸(약 1.1m)을 둘이 나란히 걸어도 하나는 밟는 폭.</summary>
    public const float MaxPlateGap = 4.5f;

    /// <summary>포자 버섯은 구름이 퍼지므로 조금 더 넓어도 된다.</summary>
    public const float MaxCloudGap = 6f;

    /// <summary>이 거리 안에 미끼(보물·상자)가 있으면 발판 함정은 "미끼 앞"으로 인정한다.</summary>
    public const float BaitReach = 3.2f;

    /// <summary>열린 폭을 재는 최대 거리(한쪽). 이보다 넓으면 "아주 넓다"로 본다.</summary>
    public const float ProbeReach = 12f;

    /// <summary>입구 바위 줄의 기본 길이(한쪽). 너무 짧으면 옆으로 돌아가 버린다.</summary>
    public const float DefaultGateWallLength = 7f;

    /// <summary>줄 함정 맞는 구역의 옆 반 폭 (RollingBoulderMotion.strikeHalfWidth와 맞춘다).</summary>
    public const float BoulderStrikeHalfWidth = 1.8f;

    /// <summary>역할별로 허락하는 최대 열린 폭.</summary>
    public static float MaxGapFor(TrapSiteRole role)
    {
        switch (role)
        {
            case TrapSiteRole.Tripwire: return MaxTripwireGap;
            case TrapSiteRole.Cloud: return MaxCloudGap;
            default: return MaxPlateGap;
        }
    }

    /// <summary>
    /// 열린 폭(왼쪽 + 오른쪽)으로 길목인지 본다.
    /// 미끼 앞 발판·이빨 덫은 (baitDistance가 BaitReach 이하면) 폭과 관계없이 통과한다 → 미끼가 사람을 끌어온다.
    /// 줄 함정은 미끼가 있어도 폭을 지켜야 한다 (줄이 길 폭을 못 덮으면 그냥 걸어서 지나간다).
    /// </summary>
    public static bool IsPlacementOk(TrapSiteRole role, float openWidth, float baitDistance, out string reason)
    {
        float limit = MaxGapFor(role);
        if (openWidth <= limit + 0.01f)
        {
            reason = null;
            return true;
        }
        bool baited = baitDistance <= BaitReach;
        if (baited && (role == TrapSiteRole.Plate || role == TrapSiteRole.Bait))
        {
            reason = null;
            return true;
        }
        reason = role + " 함정이 열린 폭 " + openWidth.ToString("0.0") + "m 한가운데에 있음 (허락 " + limit.ToString("0.0") + "m, 미끼까지 "
            + (baitDistance >= 999f ? "없음" : baitDistance.ToString("0.0") + "m") + ")";
        return false;
    }

    /// <summary>
    /// 입구 바위 줄이 필요한 만큼 계산한다. 길 가운데(0)에서 왼쪽 leftOpen, 오른쪽 rightOpen까지 열려 있을 때,
    /// 열린 폭이 targetWidth가 되도록 양쪽에 바위 줄을 세운다. 이미 벽에 가까우면 그쪽은 줄이 필요 없다.
    /// wallLength: 바위 줄 길이(한쪽). 도중에 벽·바위를 만나면 거기까지만 세운다 (sealedByBlocker).
    /// </summary>
    public static void ComputeGate(float leftOpen, float rightOpen, float targetWidth, float wallLength,
        out GateSide left, out GateSide right)
    {
        float half = Math.Max(0.5f, targetWidth * 0.5f);
        left = ComputeSide(leftOpen, half, wallLength);
        right = ComputeSide(rightOpen, half, wallLength);
    }

    private static GateSide ComputeSide(float open, float half, float wallLength)
    {
        GateSide side = new GateSide { start = half, length = 0f, sealedByBlocker = open <= half + 0.3f };
        if (side.sealedByBlocker)
        {
            return side; // 이미 길목 폭 안에서 막혀 있다
        }
        float room = open - half; // 길목 가장자리에서 막는 것까지 거리
        if (room <= wallLength)
        {
            side.length = room;
            side.sealedByBlocker = open < ProbeReach - 0.01f; // 끝이 진짜 벽에 닿았을 때만 "막힘"
        }
        else
        {
            side.length = wallLength;
        }
        return side;
    }

    /// <summary>
    /// 줄 함정의 맞는 구역이 걸어 지나갈 수 있는 폭을 모두 덮는지.
    /// walkableHalfWidth: 줄 자리에서 걸어 지나갈 수 있는 옆 반 폭. strikeHalfWidth: 맞는 구역의 옆 반 폭.
    /// 덮지 못하면 길 한쪽 끝으로 돌아 지나가도 바위가 닿지 않는다 ("돌을 맞을 일이 없다" 지적).
    /// </summary>
    public static bool StrikeCoversWalkway(float walkableHalfWidth, float strikeHalfWidth)
    {
        return walkableHalfWidth <= strikeHalfWidth + 0.01f;
    }

    /// <summary>(x, z)와 (미끼 x, z)의 거리. 미끼가 없으면 매우 큰 값(999).</summary>
    public static float DistanceToNearest(float x, float z, float[] pointsXZ)
    {
        float best = 999f;
        if (pointsXZ == null)
        {
            return best;
        }
        for (int i = 0; i + 1 < pointsXZ.Length; i += 2)
        {
            float dx = pointsXZ[i] - x;
            float dz = pointsXZ[i + 1] - z;
            best = Math.Min(best, (float)Math.Sqrt(dx * dx + dz * dz));
        }
        return best;
    }
}
