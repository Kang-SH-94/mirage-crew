// =============================================================================
// ExileVoteRules.cs
// 역할: 야영지 추방 투표를 "열 수 있는지"를 정하는 규칙. 어느 야영지에서, 몇 명일 때, 한 야영지에 몇 번.
// 붙이는 곳: 어디에도 붙이지 않는다. ExileVoteAuthority(방장·혼자 PC)와 돌판 안내(ExileVoteStone)가 부른다.
//
// 추천 값 (테스트 뒤 정한다):
//   - 신기루 모드(4명 이상)에서만 연다. 그보다 적으면 한 명만 빠져도 판이 무너진다.
//   - 중간 야영지에서만 연다. 시작 캠프는 아직 신기루를 정하기 전이고, 탈출구에서는 쫓아내도 의미가 없다.
//   - 한 야영지에서 한 번만 연다. 같은 곳에서 계속 열면 출발이 끝없이 늦어진다 (신기루가 시간을 끄는 수단이 된다).
//   - 표를 낼 수 있는 대원(살아 있고 추방되지 않은 사람)이 3명 이상이어야 한다. 2명이면 서로 찍는 것밖에 없다.
// =============================================================================
public enum ExileOpenResult : byte
{
    Opened = 0,
    NotMirageMode = 1,   // 4명이 안 된다
    NotVoteCamp = 2,     // 중간 야영지가 아니다 (또는 돌판 곁이 아니다)
    AlreadyUsedHere = 3, // 이 야영지에서는 이미 했다
    AlreadyOpen = 4,     // 투표 중이다
    CannotVote = 5,      // 연 사람이 쓰러졌거나 추방됐다
    TooFewVoters = 6,    // 표를 낼 사람이 3명이 안 된다
}

public static class ExileVoteRules
{
    /// <summary>투표를 열 수 있는 최소 투표자 수</summary>
    public const int MinVoters = 3;

    /// <summary>
    /// 모두 표를 냈을 때 남기는 마지막 바꿀 시간 (초). 표를 바꿀 수 있으니 모두 냈다고 바로 닫지 않고,
    /// 받은 표 수를 보고 마지막으로 마음을 바꿀 짧은 틈을 준다 (2026-12-13 사용자: 확정 전 바꾸기).
    /// </summary>
    public const float FinalChangeSeconds = 5f;

    /// <summary>모두 냈을 때 새 마감 시각: 남은 시간이 FinalChangeSeconds보다 길면 그만큼으로 줄인다 (늘리지는 않는다).</summary>
    public static float EndTimeWhenAllVoted(float now, float currentEndTime)
    {
        float shortened = now + FinalChangeSeconds;
        return shortened < currentEndTime ? shortened : currentEndTime;
    }

    /// <summary>
    /// 지금 목표인 모이는 곳이 투표하는 야영지인지. 0 = 시작 캠프, 마지막 = 탈출구라서 그 사이만.
    /// </summary>
    public static bool IsVoteCamp(int targetWaypoint, int waypointCount)
    {
        return targetWaypoint >= 1 && targetWaypoint <= waypointCount - 2;
    }

    /// <summary>
    /// 투표를 열 수 있는지 판정한다. 열 수 있으면 Opened.
    /// usedAtWaypoint: 투표를 이미 한 야영지 번호 (없으면 -1). 야영지는 앞으로만 가므로 마지막 하나만 기억하면 된다.
    /// </summary>
    public static ExileOpenResult CanOpen(int playerCount, int targetWaypoint, int waypointCount, bool openerInsideCamp,
        int usedAtWaypoint, bool isOpen, bool openerCanVote, int eligibleVoters)
    {
        if (!CrewModeRules.HasExileVote(CrewModeRules.ForPlayerCount(playerCount)))
        {
            return ExileOpenResult.NotMirageMode;
        }
        if (!IsVoteCamp(targetWaypoint, waypointCount) || !openerInsideCamp)
        {
            return ExileOpenResult.NotVoteCamp;
        }
        if (isOpen)
        {
            return ExileOpenResult.AlreadyOpen;
        }
        if (usedAtWaypoint == targetWaypoint)
        {
            return ExileOpenResult.AlreadyUsedHere;
        }
        if (!openerCanVote)
        {
            return ExileOpenResult.CannotVote;
        }
        return eligibleVoters < MinVoters ? ExileOpenResult.TooFewVoters : ExileOpenResult.Opened;
    }
}
