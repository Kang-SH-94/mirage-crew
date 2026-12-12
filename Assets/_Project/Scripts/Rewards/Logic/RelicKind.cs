// =============================================================================
// RelicKind.cs
// 역할: 유물의 종류(고대 유적에서 나온 서로 다른 물건)와, 종류마다 다른 보상 규칙, 한 판의 유물 진행 상황을 계산한다.
//       유니티 기능을 쓰지 않는 순수 계산이라 자동 테스트(RelicProgressTests)로 확인할 수 있다.
// 붙이는 곳: 붙이지 않는다. RewardAuthority(서버 역할)가 RelicProgress를 하나 만들어 쓴다.
//
// 유물은 한 판에 여러 조각으로 흩어져 있고, 조각마다 모양과 보상이 조금 다르다:
//   - 야영지에 바치면 "다음 지역의 길잡이"가 밝아진다 (바친 조각이 많을수록 정확해진다).
//   - 바친 사람만 몰래 "속삭임"(숨겨진 정보 하나)을 받는다.
//   - 조각을 전부 바치면 마지막 탈출구 근처의 숨은 보물방이 열린다.
// 이 값들은 서버만 쓴다. 속삭임의 내용은 바친 사람에게만 보낸다 (CLAUDE.md 7번).
// =============================================================================

public enum RelicKind
{
    CrackedMask = 0,       // 금이 간 가면 조각: 누가 환각 중인지 속삭인다
    InscribedTablet = 1,   // 문자가 새겨진 석판: 내 화면의 가짜가 몇 개 남았는지 속삭인다
    IdolHead = 2,          // 우상 머리: 남은 가짜 중 함정과 보물이 각각 몇 개인지 속삭인다
    StarDisc = 3,          // 별자리 원반: 길잡이를 두 칸 밝히고, 가짜가 몇 개 남았는지 속삭인다
}

/// <summary>사람이 세우는 신호의 종류 (심리전 도구). 누가 세웠는지는 신호에 담기지 않는다.</summary>
public enum SignalKind
{
    Flare = 0,    // 신호탄: 멀리 보이는 기둥. 겨냥한 자리에 선다
    Marker = 1,   // 위조 표식: 땅에 꽂힌 화살 팻말. 쓴 사람의 발치에 선다
}

/// <summary>속삭임의 종류. 내용은 서버(환각 쪽)가 정해서 바친 사람에게만 보낸다.</summary>
public enum WhisperKind
{
    WhoIsHallucinating = 0,   // 대원 한 명이 지금 환각 중인지 (혼자일 때는 나 자신)
    FakeCount = 1,            // 내 화면에 남은 가짜 개수
    FakeBreakdown = 2,        // 내 화면에 남은 가짜 함정 개수와 가짜 보물 개수
    SelfCheck = 3,            // 진실의 가루: 지금 내가 환각 중인지 (b = 1이면 환각 중). 유물이 아니라 도구가 쓴다
}

public static class RelicRules
{
    public const int KindCount = 4;

    /// <summary>번호로 정하는 기본 종류: 유물 번호를 종류 수로 나눈 나머지. 번호가 늘어나도 종류가 돌아가며 섞인다.</summary>
    public static RelicKind KindForIndex(int relicIndex)
    {
        int value = relicIndex < 0 ? 0 : relicIndex % KindCount;
        return (RelicKind)value;
    }

    /// <summary>바치면 길잡이가 밝아지는 칸 수. 별자리 원반만 두 칸이다.</summary>
    public static int GetRouteSegments(RelicKind kind)
    {
        return kind == RelicKind.StarDisc ? 2 : 1;
    }

    /// <summary>바친 사람이 받는 속삭임의 종류.</summary>
    public static WhisperKind GetWhisper(RelicKind kind)
    {
        switch (kind)
        {
            case RelicKind.CrackedMask: return WhisperKind.WhoIsHallucinating;
            case RelicKind.IdolHead: return WhisperKind.FakeBreakdown;
            default: return WhisperKind.FakeCount;
        }
    }
}

/// <summary>유물 하나를 바쳤을 때의 결과.</summary>
public struct RelicDeliveryOutcome
{
    public RelicKind kind;
    public int routeSegmentsAdded;   // 이번에 새로 밝아진 길잡이 칸 수
    public WhisperKind whisper;      // 바친 사람이 받는 속삭임
    public bool completedAll;        // 이번에 마지막 조각까지 모두 바쳐졌는지 (숨은 보물방 열기)
}

/// <summary>
/// 한 판의 유물 진행: 어떤 조각이 바쳐졌는지, 다음 지역의 길잡이가 몇 칸 밝았는지.
///
/// 길잡이 칸 수는 두 가지로 나눠 센다:
///   pending  = 바쳤지만 아직 다음 지역이 시작되지 않아서 "다음 지역용으로 모아 둔" 칸
///   active   = 지금 지역에서 실제로 밝아져 있는 칸 (새 지역이 시작될 때 pending이 옮겨 온다)
/// 이렇게 나누는 이유: 야영지에서 바친 유물은 "다음 지역"을 위한 것이라서, 지금 끝난 지역의 길잡이를 바꾸면 안 되기 때문이다.
/// </summary>
public class RelicProgress
{
    private readonly RelicKind[] kinds;
    private readonly bool[] delivered;
    private int deliveredCount;
    private int pendingSegments;
    private int activeSegments;

    public RelicProgress(RelicKind[] kinds)
    {
        this.kinds = kinds ?? new RelicKind[0];
        delivered = new bool[this.kinds.Length];
    }

    public int TotalCount => kinds.Length;
    public int DeliveredCount => deliveredCount;
    public int PendingSegments => pendingSegments;
    public int ActiveSegments => activeSegments;
    public bool AllCollected => kinds.Length > 0 && deliveredCount >= kinds.Length;

    public RelicKind GetKind(int relicId)
    {
        return relicId >= 0 && relicId < kinds.Length ? kinds[relicId] : RelicKind.CrackedMask;
    }

    public bool IsDelivered(int relicId)
    {
        return relicId >= 0 && relicId < delivered.Length && delivered[relicId];
    }

    /// <summary>유물 하나를 바쳤다고 기록한다. 이미 바쳤거나 없는 번호면 아무것도 바꾸지 않고 false.</summary>
    public bool TryDeliver(int relicId, out RelicDeliveryOutcome outcome)
    {
        outcome = default(RelicDeliveryOutcome);
        if (relicId < 0 || relicId >= kinds.Length || delivered[relicId])
        {
            return false;
        }
        delivered[relicId] = true;
        deliveredCount++;

        RelicKind kind = kinds[relicId];
        outcome.kind = kind;
        outcome.routeSegmentsAdded = RelicRules.GetRouteSegments(kind);
        outcome.whisper = RelicRules.GetWhisper(kind);
        outcome.completedAll = AllCollected;
        pendingSegments += outcome.routeSegmentsAdded;
        return true;
    }

    /// <summary>새 지역이 시작될 때: 모아 둔 길잡이 칸이 이 지역에서 밝아지고, 모아 둔 칸은 0부터 다시 센다.</summary>
    public void BeginRegion()
    {
        activeSegments = pendingSegments;
        pendingSegments = 0;
    }

    /// <summary>새 판을 시작할 때 모두 처음으로.</summary>
    public void Reset()
    {
        for (int i = 0; i < delivered.Length; i++)
        {
            delivered[i] = false;
        }
        deliveredCount = 0;
        pendingSegments = 0;
        activeSegments = 0;
    }
}
