// =============================================================================
// CrewModeRules.cs
// 역할: 인원수로 이번 판의 모드(혼자 / 협동 / 신기루)를 정하고, 모드마다 무엇이 들어가는지 알려 준다.
// 붙이는 곳: 어디에도 붙이지 않는다. 비밀 의뢰(ContractAuthority) 같은 서버 역할이 부른다.
//
// 기획서 "인원별 모드" 표:
//   1인   솔로   : 환각, 확인 도구, 1인 도전 과제 (비밀 의뢰 없음: 속일 상대가 없다)
//   2~3인 협동   : 환각, 비밀 의뢰, 몰래 확인과 엿보기, 도플갱어. 신기루·추방 투표 없음
//   4~8인 신기루 : 전부 (신기루, 추방 투표, 방해 행동)
// 인원이 적으면 신기루와 투표가 의미가 없어서 나눈다 (2명 중 1명이 신기루면 바로 들킨다).
// =============================================================================
public enum CrewMode
{
    Solo = 0,
    Coop = 1,
    Mirage = 2,
}

public static class CrewModeRules
{
    /// <summary>협동 모드가 시작되는 인원 (이보다 적으면 솔로)</summary>
    public const int CoopMinPlayers = 2;

    /// <summary>신기루 모드가 시작되는 인원</summary>
    public const int MirageMinPlayers = 4;

    public static CrewMode ForPlayerCount(int playerCount)
    {
        if (playerCount >= MirageMinPlayers)
        {
            return CrewMode.Mirage;
        }
        return playerCount >= CoopMinPlayers ? CrewMode.Coop : CrewMode.Solo;
    }

    /// <summary>비밀 의뢰를 나눠 주는지 (협동·신기루)</summary>
    public static bool HasSecretContracts(CrewMode mode) => mode != CrewMode.Solo;

    /// <summary>가짜 대원 "신기루"가 섞일 수 있는지</summary>
    public static bool HasMirageRole(CrewMode mode) => mode == CrewMode.Mirage;

    /// <summary>야영지 추방 투표가 있는지</summary>
    public static bool HasExileVote(CrewMode mode) => mode == CrewMode.Mirage;

    /// <summary>동료와 똑같이 생긴 가짜(도플갱어)가 나오는지. 신기루가 없는 작은 방의 속이기 장치</summary>
    public static bool HasDoppelganger(CrewMode mode) => mode == CrewMode.Coop;
}
