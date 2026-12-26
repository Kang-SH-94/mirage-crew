// =============================================================================
// ExileVoteAuthority.cs
// 역할: 야영지 추방 투표의 "서버 역할". 신기루 모드(4명 이상)에서 중간 야영지의 투표 돌판으로 투표를 열고,
//       표를 세고(ExileBallot), 과반이 찍은 대원을 "길 잃은 자"로 만든다. 판이 끝나면 추방 결과를 결과 화면에 붙인다.
// 붙이는 곳: 씬의 RewardSystem 오브젝트 (추방 투표 만들기 도구 ExileVoteBuilder가 붙인다). 씬에 하나.
//
// 흐름:
//   1) 누군가 돌판에서 E를 길게 누른다 (ExileVoteStone) → 방장 PC가 열 수 있는지 본다 (ExileVoteRules).
//   2) 30초 동안 투표. 동료를 바라보고 E를 길게 눌러 한 표 (ExileVoteTarget), 돌판에서 E = 건너뛰기.
//      닫히기 전까지는 표를 다른 사람·건너뛰기로 옮길 수 있다 (Feign처럼). 사람마다 받은 표 수는 머리 위에
//      실시간으로 보인다 (마피아처럼 숫자만, ExileVoteCountTag). 투표 중에는 출발 초 세기가 멈춘다.
//   3) 시간이 다 되면 결과. 모두 냈으면 마지막으로 바꿀 5초만 남긴다. 산 대원의 과반이 한 사람을 찍었으면 추방.
//
// 추방된 대원 "길 잃은 자" (Project Winter의 "기지에서 내쫓기"를 참고: 없애지 않고 시설에서 내쫓는다):
//   - 야영지 시설(모닥불 쉬기, 보급 상자, 지도 탁자)을 쓸 수 없고, 유물(태양의 가면 조각)을 들 수 없다.
//   - 야영지가 기다려 주지 않는다 (모이는 인원에서 빠진다). 출발할 때 캠프 밖에 있으면 다음 지역 입구로 끌려온다.
//   - 다시 투표할 수 없다. 신기루였다면 방해 행동도 못 한다.
//   - 그래도 팀이 탈출할 때 탈출구 안에 있으면 "길 잃은 자 탈출" 기여도를 받는다 (혼자 살아남은 보상).
//   - 정체는 공개하지 않는다. 결과 화면에서 처음 밝혀진다 → "우리가 맞게 쫓아냈나?" 의심이 판 끝까지 남는다.
//
// 누가 무엇을 모르게 되나 (CLAUDE.md 0번, 7번):
//   - 누가 누구를 찍었는지는 방장 PC의 이 코드만 안다. 화면에는 "몇 명이 냈는지"와 "사람마다 받은 표 수"만 나온다.
//     표 수가 바뀌는 순간을 보면 "방금 누가 옮겼지?"를 추리할 수 있다 (숨긴 정보를 주지 않고 눈치 싸움만 만든다).
//     (다만 손을 뻗어 가리키는 모습은 남의 화면에도 보인다. 눈치 싸움거리)
//   - 쫓겨난 사람이 신기루였는지는 아무도 모른다 (판 끝 공개).
// 성능: 투표 중에만 0.25초마다 시간을 본다. 새 메모리를 만들지 않는다 (판 끝 글자 몇 개는 한 번뿐이라 괜찮다).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class ExileVoteAuthority : MonoBehaviour
{
    [Header("규칙 (추천 값, 테스트 뒤 다듬는다)")]
    [SerializeField, Range(10f, 90f), Tooltip("투표 시간 (초). 짧으면 말할 틈이 없고, 길면 출발이 늘어진다")]
    private float voteSeconds = 30f;

    [SerializeField, Min(0), Tooltip("추방된 대원이 팀 탈출 때 탈출구 안에 있으면 받는 기여도 (혼자 살아남은 보상)")]
    private int lostEscapeContribution = 40;

    [SerializeField, Tooltip("개발용: 켜면 4명이 안 돼도(2명 이상) 투표를 열 수 있다. PC 두세 대로 시험할 때")]
    private bool debugAllowSmallRoom = false;

    [Header("연결 (추방 투표 만들기 도구가 채운다)")]
    [SerializeField, Tooltip("보상 서버 역할. 장부 칸, 기여도, 판 끝 소식을 여기서 얻는다")]
    private RewardAuthority rewards;

    [SerializeField, Tooltip("화면 안내 (투표 띠, 결과, 길 잃은 자 한 줄)")]
    private ExileVoteView view;

    /// <summary>이 PC의 내가 추방됐는지. 야영지 시설·유물이 막을 때 읽는다 (씬에 하나라 static으로 바로 묻는다).</summary>
    public static bool IsLocalPlayerExiled => instance != null && instance.IsLocalExiled;

    /// <summary>지금 추방 투표 중인지 (투표 중에는 몰래 배낭 뒤지기 같은 다른 대원 상호작용을 막는다).</summary>
    public static bool IsAnyVoteOpen => instance != null && instance.IsVoteOpen;

    private static ExileVoteAuthority instance;

    // ---- 모든 PC가 아는 값 (화면용). 숨은 정보 없음 ----
    public bool IsVoteOpen { get; private set; }
    public float VoteEndTime { get; private set; }      // 이 PC 시계 기준
    public int CastCount { get; private set; }
    public int VoterCount { get; private set; }
    public int UsedAtWaypoint { get; private set; } = -1;
    public bool LocalHasVoted { get; private set; }
    public bool IsLocalExiled { get; private set; }

    /// <summary>내가 지금 표를 준 대원(접속 번호). 건너뛰기나 아직 안 냈으면 의미 없다 (LocalVotedSkip, LocalHasVoted를 같이 본다)</summary>
    public ulong LocalVoteTargetClientId { get; private set; }

    /// <summary>내 표가 지금 건너뛰기인지</summary>
    public bool LocalVotedSkip { get; private set; }

    /// <summary>건너뛰기에 들어간 표 수 (모두가 본다, 마피아 게임처럼 숫자만)</summary>
    public int SkipVotes { get; private set; }

    /// <summary>
    /// 받은 표 수가 바뀔 때 (머리 위 표 수 ExileVoteCountTag, 투표 띠가 듣는다).
    /// 누가 누구를 찍었는지는 오지 않는다. 사람마다 "몇 표"만 온다.
    /// </summary>
    public event System.Action CountsChanged;

    // 받은 표 수: 접속 번호 → 표 수 (모든 PC). 투표가 닫히면 비운다.
    private readonly Dictionary<ulong, int> votesAgainst = new Dictionary<ulong, int>(RewardAuthority.MaxPlayers);
    private ulong pendingTargetClientId;
    private bool pendingSkip;

    /// <summary>투표 상태나 내 상태가 바뀔 때 (돌판 안내·화면이 듣는다). 바뀔 때만 불린다.</summary>
    public event System.Action StateChanged;

    // ---- 방장·혼자 PC만 쓰는 값 ----
    private ExileBallot ballot;
    private bool[] eligible;
    private bool[] exiledBySlot;
    private bool[] lostEscapedBySlot;
    private string[] suffixes;
    private float serverEndTime;
    private float nextCheckTime;

    private RunDirector director;
    private NetworkSessionLauncher launcher;
    private readonly Dictionary<ulong, ExileVoteNetworkChannel> channels = new Dictionary<ulong, ExileVoteNetworkChannel>(RewardAuthority.MaxPlayers);
    private ExileVoteNetworkChannel localChannel;

    private bool IsClientMode => rewards != null && rewards.IsClientMode;
    private bool IsHost => launcher != null && launcher.State == NetworkSessionLauncher.SessionState.Host;

    private void Awake()
    {
        ballot = new ExileBallot(RewardAuthority.MaxPlayers);
        eligible = new bool[RewardAuthority.MaxPlayers];
        exiledBySlot = new bool[RewardAuthority.MaxPlayers];
        lostEscapedBySlot = new bool[RewardAuthority.MaxPlayers];
        suffixes = new string[RewardAuthority.MaxPlayers];
        director = FindAnyObjectByType<RunDirector>(); // 진행 관리자가 없는 시험 맵에서는 투표가 열리지 않는다
        launcher = FindAnyObjectByType<NetworkSessionLauncher>();
    }

    private void OnEnable()
    {
        instance = this;
        if (rewards != null)
        {
            rewards.ServerSlotLeft += HandleSlotLeft;
            rewards.ServerRunEnding += HandleRunEnding;
            rewards.ServerLedgerReset += ServerResetAll;
            rewards.ServerRelicBlocked = ServerIsSlotExiled; // 추방된 사람은 유물을 못 든다 (방장이 한 번 더 막는다)
        }
        if (director != null)
        {
            director.StateChanged += HandleRunStateChanged;
        }
        if (launcher != null)
        {
            launcher.StateChanged += HandleSessionStateChanged;
        }
    }

    private void OnDisable()
    {
        if (instance == this)
        {
            instance = null;
        }
        if (rewards != null)
        {
            rewards.ServerSlotLeft -= HandleSlotLeft;
            rewards.ServerRunEnding -= HandleRunEnding;
            rewards.ServerLedgerReset -= ServerResetAll;
            rewards.ServerRelicBlocked = null;
        }
        if (director != null)
        {
            director.StateChanged -= HandleRunStateChanged;
        }
        if (launcher != null)
        {
            launcher.StateChanged -= HandleSessionStateChanged;
        }
    }

    // ---------------------------------------------------------------- 모두가 묻는 값

    /// <summary>
    /// 방 안 인원. 대원마다 통로가 하나씩 있어서 통로 수 = 사람 수 (참가자 PC도 똑같이 센다). 혼자 하기는 1명.
    /// </summary>
    public int PlayerCount => channels.Count > 0 ? channels.Count : 1;

    /// <summary>지금 인원이 추방 투표가 있는 모드인지 (돌판 안내가 읽는다)</summary>
    public bool IsVoteModeNow
    {
        get
        {
            int count = PlayerCount;
            return CrewModeRules.HasExileVote(CrewModeRules.ForPlayerCount(count)) || (DevTools.Enabled && debugAllowSmallRoom && count >= 2);
        }
    }

    /// <summary>이 PC의 내가 지금 표를 내거나 바꿀 수 있는지 (투표 중 + 추방 안 됨). 닫히기 전까지 몇 번이든 바꿀 수 있다</summary>
    public bool CanLocalVote => IsVoteOpen && !IsLocalExiled;

    /// <summary>그 대원(접속 번호)이 지금 받은 표 수</summary>
    public int GetVotesAgainst(ulong clientId)
    {
        return votesAgainst.TryGetValue(clientId, out int count) ? count : 0;
    }

    /// <summary>이 PC의 내가 받은 표 수 (내 머리 위는 내가 못 보니 투표 띠에 적는다)</summary>
    public int LocalVotesAgainst => localChannel != null ? GetVotesAgainst(localChannel.OwnerId) : 0;

    /// <summary>내 표가 지금 그 대원에게 가 있는지</summary>
    public bool IsLocalVoteOn(ulong clientId) => IsVoteOpen && LocalHasVoted && !LocalVotedSkip && LocalVoteTargetClientId == clientId;

    /// <summary>그 사람(접속 번호)이 추방됐는지. 진행 관리자가 캠프 인원을 셀 때 쓴다.</summary>
    public bool IsClientExiled(ulong clientId)
    {
        return channels.TryGetValue(clientId, out ExileVoteNetworkChannel channel) && channel != null && channel.IsExiled;
    }

    /// <summary>방장·혼자 PC: 그 장부 칸 사람이 추방됐는지 (유물 막기, 방해 행동 막기)</summary>
    public bool ServerIsSlotExiled(int slot)
    {
        return !IsClientMode && slot >= 0 && slot < exiledBySlot.Length && exiledBySlot[slot];
    }

    // ---------------------------------------------------------------- 이 PC에서 부르는 요청

    /// <summary>돌판에서 투표를 열겠다 (이 PC의 나). 참가자면 방장에게 보낸다.</summary>
    public void RequestOpen(Vector3 openerPosition)
    {
        if (IsClientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestOpen();
            }
            return;
        }
        ServerOpen(RewardPlayerSlots.LocalSlot, openerPosition, null);
    }

    /// <summary>표를 낸다 (이 PC의 나). skip이면 건너뛰기, 아니면 그 대원(접속 번호)에게.</summary>
    public void RequestCast(ulong targetClientId, bool skip)
    {
        if (!CanLocalVote)
        {
            return;
        }
        pendingTargetClientId = targetClientId; // 받아들여지면 "내 표가 지금 어디 있나"로 쓴다
        pendingSkip = skip;
        if (IsClientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestCast(targetClientId, skip);
            }
            return;
        }
        int target = skip ? ExileBallot.SkipVote : rewards.ServerSlotOfClient(targetClientId);
        bool accepted = target != RewardPlayerSlots.NoSlot && ServerCast(RewardPlayerSlots.LocalSlot, target);
        ClientReceiveCastResult(accepted, skip);
    }

    // ---------------------------------------------------------------- 서버: 열기

    public void ServerHandleOpen(ulong clientId, Vector3 senderPosition)
    {
        int slot = rewards != null ? rewards.ServerSlotOfClient(clientId) : RewardPlayerSlots.NoSlot;
        if (slot == RewardPlayerSlots.NoSlot)
        {
            return;
        }
        channels.TryGetValue(clientId, out ExileVoteNetworkChannel channel);
        ServerOpen(slot, senderPosition, channel);
    }

    private void ServerOpen(int openerSlot, Vector3 openerPosition, ExileVoteNetworkChannel replyChannel)
    {
        if (IsClientMode || rewards == null)
        {
            return;
        }
        ExileOpenResult result;
        int voteCamp = director != null ? director.TargetWaypoint : 0; // 투표하는 캠프 번호
        if (director == null || director.Phase == RunPhase.Finished || director.Phase == RunPhase.Failed)
        {
            result = ExileOpenResult.NotVoteCamp;
        }
        else if (director.IsIndividualMovement)
        {
            // 사람마다 따로 가는 원정: 연 사람이 서 있는 캠프에서, 그 캠프에 산 대원의 과반이 있을 때만 연다.
            voteCamp = director.CampIndexAt(openerPosition);
            int votersAtCamp = FillEligibleAtCamp(voteCamp, out int livingTotal);
            int playerCount = CountActiveSlots();
            if (debugAllowSmallRoom && playerCount >= 2)
            {
                playerCount = CrewModeRules.MirageMinPlayers; // 개발용: 작은 방도 신기루 모드로 친다
            }
            bool usedHere = voteCamp >= 0 && (usedCampsMask & (1 << voteCamp)) != 0;
            result = ExileVoteRules.CanOpenAtCamp(playerCount, voteCamp, director.WaypointCount, usedHere,
                ballot.IsOpen, eligible[openerSlot], votersAtCamp, livingTotal);
        }
        else
        {
            int eligibleCount = FillEligible();
            int playerCount = CountActiveSlots();
            if (DevTools.Enabled && debugAllowSmallRoom && playerCount >= 2)
            {
                playerCount = CrewModeRules.MirageMinPlayers; // 개발용: 작은 방도 신기루 모드로 친다
            }
            result = ExileVoteRules.CanOpen(playerCount, director.TargetWaypoint, director.WaypointCount,
                director.IsInsideTargetWaypoint(openerPosition), UsedAtWaypoint, ballot.IsOpen,
                eligible[openerSlot], eligibleCount);
        }

        if (result != ExileOpenResult.Opened)
        {
            if (replyChannel != null)
            {
                replyChannel.SendOpenDeniedToOwner((byte)result);
            }
            else
            {
                ShowOpenDenied(result);
            }
            return;
        }

        ballot.Open(eligible);
        UsedAtWaypoint = voteCamp;
        if (voteCamp >= 0 && voteCamp < 31)
        {
            usedCampsMask |= 1 << voteCamp; // 사람마다 따로 가는 원정은 캠프마다 한 번씩 (마지막 하나만 기억하면 모자란다)
        }
        serverEndTime = Time.time + voteSeconds;
        nextCheckTime = 0f;
        ApplyState(true, voteSeconds, 0, ballot.VoterCount, UsedAtWaypoint, true);
        BroadcastState();
    }

    // 사람마다 따로 가는 원정에서 투표를 이미 연 캠프들 (비트 하나 = 캠프 번호 하나). 방장·혼자 PC만 쓴다.
    private int usedCampsMask;

    // 사람마다 따로 가는 원정: 표를 낼 수 있는 사람 = 살아 있고 추방되지 않았고 "그 캠프 안에 있는" 대원.
    // livingTotal에는 방 전체의 산 대원 수를 돌려준다 (과반 계산용). 돌려주는 값은 캠프 안 투표자 수.
    private int FillEligibleAtCamp(int campIndex, out int livingTotal)
    {
        bool[] active = rewards.ServerActiveSlots;
        int atCamp = 0;
        livingTotal = 0;
        for (int slot = 0; slot < eligible.Length; slot++)
        {
            bool living = slot < active.Length && active[slot] && !exiledBySlot[slot] && IsSlotAlive(slot);
            if (living)
            {
                livingTotal++;
            }
            eligible[slot] = living && campIndex >= 0 && IsSlotInsideCamp(slot, campIndex);
            if (eligible[slot])
            {
                atCamp++;
            }
        }
        return atCamp;
    }

    private bool IsSlotInsideCamp(int slot, int campIndex)
    {
        if (slot == RewardPlayerSlots.LocalSlot)
        {
            return director.CampIndexAt(director.LocalPlayerPosition) == campIndex;
        }
        return channels.TryGetValue(rewards.ServerClientIdOfSlot(slot), out ExileVoteNetworkChannel channel) && channel != null
            && director.CampIndexAt(channel.transform.position) == campIndex;
    }

    // 표를 낼 수 있는 사람: 방에 있고, 살아 있고, 추방되지 않은 대원
    private int FillEligible()
    {
        bool[] active = rewards.ServerActiveSlots;
        int count = 0;
        for (int slot = 0; slot < eligible.Length; slot++)
        {
            eligible[slot] = slot < active.Length && active[slot] && !exiledBySlot[slot] && IsSlotAlive(slot);
            if (eligible[slot])
            {
                count++;
            }
        }
        return count;
    }

    private int CountActiveSlots()
    {
        bool[] active = rewards.ServerActiveSlots;
        int count = 0;
        for (int i = 0; i < active.Length; i++)
        {
            if (active[i])
            {
                count++;
            }
        }
        return count;
    }

    private bool IsSlotAlive(int slot)
    {
        if (director == null)
        {
            return true;
        }
        return slot == RewardPlayerSlots.LocalSlot ? director.IsLocalAlive : director.IsRemoteAlive(rewards.ServerClientIdOfSlot(slot));
    }

    // ---------------------------------------------------------------- 서버: 표

    public void ServerHandleCast(ulong voterClientId, ulong targetClientId, bool skip)
    {
        if (IsClientMode || rewards == null)
        {
            return;
        }
        int voter = rewards.ServerSlotOfClient(voterClientId);
        int target = skip ? ExileBallot.SkipVote : rewards.ServerSlotOfClient(targetClientId);
        bool accepted = voter != RewardPlayerSlots.NoSlot && target != RewardPlayerSlots.NoSlot && ServerCast(voter, target);
        if (channels.TryGetValue(voterClientId, out ExileVoteNetworkChannel channel) && channel != null)
        {
            channel.SendCastResultToOwner(accepted, skip);
        }
    }

    private bool ServerCast(int voter, int target)
    {
        // 투표를 연 뒤 쓰러진 사람은 표를 낼 수 없다 (유령에게 숨은 정보·영향력을 주지 않는다)
        if (!IsSlotAlive(voter) || !ballot.Cast(voter, target))
        {
            return false;
        }
        CastCount = ballot.CastCount;
        ServerAfterVotesChanged();
        return true;
    }

    // 표가 들어오거나 바뀌거나 사람이 나간 뒤: 모두 냈으면 마지막 5초만 남기고(바꿀 틈), 상태와 받은 표 수를 모두에게 보낸다
    private void ServerAfterVotesChanged()
    {
        if (ballot.AllVoted)
        {
            serverEndTime = ExileVoteRules.EndTimeWhenAllVoted(Time.time, serverEndTime);
            VoteEndTime = serverEndTime; // 방장 화면도 같은 시계
        }
        BroadcastState();
        ServerBroadcastCounts();
        StateChanged?.Invoke();
    }

    // 사람마다 받은 표 수를 보낸다 (누가 냈는지는 빼고). 표가 바뀔 때만 불려서 배열을 새로 만들어도 괜찮다 (투표당 몇 번).
    private void ServerBroadcastCounts()
    {
        int targets = 0;
        for (int slot = 0; slot < RewardAuthority.MaxPlayers; slot++)
        {
            if (ballot.GetVotesFor(slot) > 0)
            {
                targets++;
            }
        }
        ulong[] ids = new ulong[targets];
        byte[] counts = new byte[targets];
        int index = 0;
        for (int slot = 0; slot < RewardAuthority.MaxPlayers; slot++)
        {
            int votes = ballot.GetVotesFor(slot);
            if (votes > 0)
            {
                ids[index] = rewards.ServerClientIdOfSlot(slot);
                counts[index] = (byte)votes;
                index++;
            }
        }
        ApplyCounts(ids, counts, ballot.SkipCount);
        if (localChannel != null && IsHost)
        {
            localChannel.BroadcastVoteCounts(ids, counts, (byte)ballot.SkipCount);
        }
    }

    // ---------------------------------------------------------------- 서버: 시간과 결과

    private void Update()
    {
        if (!ballot.IsOpen || IsClientMode || Time.time < nextCheckTime)
        {
            return;
        }
        nextCheckTime = Time.time + 0.25f;
        if (Time.time >= serverEndTime)
        {
            ServerClose();
        }
    }

    private void ServerClose()
    {
        int needed = ballot.VotesNeeded;
        int exiledSlot = ballot.Close(out int topVotes);
        if (exiledSlot != ExileBallot.NobodyExiled)
        {
            ServerSetExiled(exiledSlot, true);
        }
        ApplyState(false, 0f, ballot.CastCount, ballot.VoterCount, UsedAtWaypoint, false);
        BroadcastState();
        ShowResult(exiledSlot, topVotes, needed);
        if (localChannel != null && IsHost)
        {
            localChannel.BroadcastVoteResult((sbyte)exiledSlot, (byte)topVotes, (byte)needed);
        }
    }

    private void ServerSetExiled(int slot, bool value)
    {
        exiledBySlot[slot] = value;
        if (channels.TryGetValue(rewards.ServerClientIdOfSlot(slot), out ExileVoteNetworkChannel channel) && channel != null)
        {
            channel.ServerSetExiled(value); // 모두에게 전해지고, 그 사람 PC에서는 SetLocalExiled가 불린다
        }
        if (slot == RewardPlayerSlots.LocalSlot)
        {
            SetLocalExiled(value); // 혼자 하기·방장 자신 (통로가 없을 수도 있다)
        }
    }

    // 투표 중에 사람이 나가면 그 사람 표를 지운다. 추방 표시도 지운다 (칸은 다음 사람이 쓴다).
    private void HandleSlotLeft(int slot)
    {
        if (ballot.IsOpen)
        {
            ballot.Remove(slot);
            CastCount = ballot.CastCount;
            VoterCount = ballot.VoterCount;
            ServerAfterVotesChanged();
        }
        exiledBySlot[slot] = false;
    }

    // 판이 처음으로 돌아가면(원정 실패 뒤 다시 시작) 추방도 투표도 처음으로. 판이 끝나거나 실패하면 투표를 닫는다.
    private void HandleRunStateChanged()
    {
        if (IsClientMode)
        {
            return;
        }
        if (ballot.IsOpen && (director.Phase == RunPhase.Failed || director.Phase == RunPhase.Finished))
        {
            ballot.Close(out _);
            ApplyState(false, 0f, 0, 0, UsedAtWaypoint, false);
            BroadcastState();
        }
        if (director.IsRunAtStart && director.Phase == RunPhase.Exploring && (UsedAtWaypoint >= 0 || usedCampsMask != 0 || AnyExiled()))
        {
            ServerResetAll();
        }
    }

    private bool AnyExiled()
    {
        for (int i = 0; i < exiledBySlot.Length; i++)
        {
            if (exiledBySlot[i])
            {
                return true;
            }
        }
        return false;
    }

    private void ServerResetAll()
    {
        if (ballot == null || IsClientMode)
        {
            return; // Awake 전이거나 참가자 PC (참가자는 방장 소식으로 맞춘다)
        }
        if (ballot.IsOpen)
        {
            ballot.Close(out _);
        }
        for (int slot = 0; slot < exiledBySlot.Length; slot++)
        {
            if (exiledBySlot[slot])
            {
                ServerSetExiled(slot, false);
            }
            lostEscapedBySlot[slot] = false;
        }
        SetLocalExiled(false);
        usedCampsMask = 0;
        ApplyState(false, 0f, 0, 0, -1, false);
        BroadcastState();
        ClearResults();
    }

    // ---------------------------------------------------------------- 서버: 판 끝

    // 판이 끝날 때(결과 순위를 매기기 전): 탈출구 안에 있는 길 잃은 자에게 기여도를 주고, 결과 화면 글자를 붙인다.
    private void HandleRunEnding()
    {
        byte exiledMask = 0;
        byte lostMask = 0;
        for (int slot = 0; slot < exiledBySlot.Length; slot++)
        {
            lostEscapedBySlot[slot] = false;
            if (!exiledBySlot[slot])
            {
                continue;
            }
            exiledMask |= (byte)(1 << slot);
            if (IsSlotAlive(slot) && IsSlotInsideExit(slot))
            {
                lostEscapedBySlot[slot] = true;
                lostMask |= (byte)(1 << slot);
                rewards.ServerAddContributionToSlot(slot, lostEscapeContribution);
            }
        }
        ApplyRunResults(exiledMask, lostMask);
        if (localChannel != null && IsHost)
        {
            localChannel.BroadcastRunResults(exiledMask, lostMask);
        }
    }

    private bool IsSlotInsideExit(int slot)
    {
        if (director == null)
        {
            return false;
        }
        if (slot == RewardPlayerSlots.LocalSlot)
        {
            return director.IsInsideExitZone(director.LocalPlayerPosition);
        }
        return channels.TryGetValue(rewards.ServerClientIdOfSlot(slot), out ExileVoteNetworkChannel channel) && channel != null
            && director.IsInsideExitZone(channel.transform.position);
    }

    // ---------------------------------------------------------------- 상태 보내기·받기

    private void BroadcastState()
    {
        if (localChannel != null && IsHost)
        {
            localChannel.BroadcastVoteState(IsVoteOpen, Mathf.Max(0f, serverEndTime - Time.time),
                (byte)CastCount, (byte)VoterCount, (sbyte)UsedAtWaypoint);
        }
    }

    /// <summary>방장 PC: 늦게 들어온 사람에게 지금 투표 상태를 보낸다.</summary>
    public void ServerSendStateTo(ExileVoteNetworkChannel channel)
    {
        if (!IsClientMode)
        {
            channel.SendVoteStateToOwner(IsVoteOpen, Mathf.Max(0f, serverEndTime - Time.time),
                (byte)CastCount, (byte)VoterCount, (sbyte)UsedAtWaypoint);
            if (IsVoteOpen)
            {
                ServerBroadcastCounts(); // 늦게 들어온 사람도 받은 표 수를 본다 (모두에게 다시 보내도 같은 값)
            }
        }
    }

    public void ClientReceiveState(bool open, float remaining, byte cast, byte voters, sbyte usedAtWaypoint)
    {
        ApplyState(open, remaining, cast, voters, usedAtWaypoint, open && !IsVoteOpen);
    }

    // newVote: 투표가 새로 열렸다 → 내 표 기록을 지운다
    private void ApplyState(bool open, float remaining, int cast, int voters, int usedAtWaypoint, bool newVote)
    {
        bool justOpened = open && !IsVoteOpen;
        if (newVote || justOpened)
        {
            LocalHasVoted = false;
            LocalVotedSkip = false;
        }
        if (!open || justOpened)
        {
            ClearCounts(); // 닫히면 머리 위 표 수를 지운다. 새로 열리면 0부터
        }
        IsVoteOpen = open;
        VoteEndTime = Time.time + remaining;
        CastCount = cast;
        VoterCount = voters;
        UsedAtWaypoint = usedAtWaypoint;
        if (justOpened && view != null)
        {
            view.ShowOpened();
        }
        StateChanged?.Invoke();
    }

    public void ClientReceiveCastResult(bool accepted, bool skip)
    {
        if (accepted)
        {
            LocalHasVoted = true;
            LocalVotedSkip = pendingSkip;
            LocalVoteTargetClientId = pendingTargetClientId;
            AudioDirector.PlaySfx2D(SfxNames.PlateClick);
        }
        if (view != null)
        {
            view.ShowCastResult(accepted, skip);
        }
        StateChanged?.Invoke();
    }

    public void ClientReceiveCounts(ulong[] ids, byte[] counts, byte skip)
    {
        ApplyCounts(ids, counts, skip);
    }

    private void ApplyCounts(ulong[] ids, byte[] counts, int skip)
    {
        votesAgainst.Clear();
        int length = ids != null && counts != null ? Mathf.Min(ids.Length, counts.Length) : 0;
        for (int i = 0; i < length; i++)
        {
            votesAgainst[ids[i]] = counts[i];
        }
        SkipVotes = skip;
        CountsChanged?.Invoke();
    }

    private void ClearCounts()
    {
        if (votesAgainst.Count == 0 && SkipVotes == 0)
        {
            return;
        }
        votesAgainst.Clear();
        SkipVotes = 0;
        CountsChanged?.Invoke();
    }

    public void ClientReceiveResult(sbyte exiledSlot, byte topVotes, byte votesNeeded)
    {
        ShowResult(exiledSlot, topVotes, votesNeeded);
    }

    private void ShowResult(int exiledSlot, int topVotes, int votesNeeded)
    {
        AudioDirector.PlaySfx2D(SfxNames.DepartChime);
        if (view != null)
        {
            view.ShowResult(exiledSlot, topVotes, votesNeeded);
        }
    }

    public void ShowOpenDenied(ExileOpenResult reason)
    {
        if (view != null)
        {
            view.ShowOpenDenied(reason);
        }
    }

    /// <summary>이 PC의 내가 추방됐거나 풀렸다 (내 통로의 추방 값이 바뀌었을 때, 또는 방장 자신).</summary>
    public void SetLocalExiled(bool value)
    {
        if (IsLocalExiled == value)
        {
            return;
        }
        IsLocalExiled = value;
        if (view != null)
        {
            view.SetLocalExiled(value);
        }
        StateChanged?.Invoke();
    }

    public void ClientReceiveRunResults(byte exiledMask, byte lostEscapedMask)
    {
        ApplyRunResults(exiledMask, lostEscapedMask);
    }

    // 결과 화면 줄 끝: "· 추방됨" 또는 "· 길 잃은 자 탈출 +40" (판 끝 한 번이라 문자열을 만들어도 괜찮다)
    private void ApplyRunResults(byte exiledMask, byte lostEscapedMask)
    {
        for (int slot = 0; slot < suffixes.Length; slot++)
        {
            bool wasExiled = (exiledMask & (1 << slot)) != 0;
            bool lostEscaped = (lostEscapedMask & (1 << slot)) != 0;
            suffixes[slot] = !wasExiled ? null
                : lostEscaped ? string.Format(Localization.Get("exile.result.lostEscaped"), lostEscapeContribution)
                : Localization.Get("exile.result.exiled");
        }
        if (rewards != null)
        {
            rewards.SetExileResultSuffixes(suffixes);
        }
    }

    private void ClearResults()
    {
        for (int i = 0; i < suffixes.Length; i++)
        {
            suffixes[i] = null;
        }
        if (rewards != null)
        {
            rewards.SetExileResultSuffixes(suffixes);
        }
    }

    // 남의 방에 들어가면 내 PC의 투표·추방 기록을 지운다 (방장 소식으로 다시 맞춘다)
    private void HandleSessionStateChanged(NetworkSessionLauncher.SessionState state)
    {
        if (state == NetworkSessionLauncher.SessionState.Connecting || state == NetworkSessionLauncher.SessionState.Client)
        {
            ApplyState(false, 0f, 0, 0, -1, false);
            SetLocalExiled(false);
            ClearResults();
        }
    }

    // ---------------------------------------------------------------- 통로 등록

    public void RegisterChannel(ExileVoteNetworkChannel channel)
    {
        channels[channel.OwnerId] = channel;
        if (channel.IsLocalOwner)
        {
            localChannel = channel;
            SetLocalExiled(channel.IsExiled);
        }
        // 방장 PC: 이미 추방된 칸에 다시 들어온 통로라면(드묾) 값을 맞춘다
        if (!IsClientMode && rewards != null)
        {
            int slot = rewards.ServerSlotOfClient(channel.OwnerId);
            if (slot != RewardPlayerSlots.NoSlot && exiledBySlot[slot] != channel.IsExiled)
            {
                channel.ServerSetExiled(exiledBySlot[slot]);
            }
        }
        StateChanged?.Invoke(); // 인원이 바뀌어 돌판 안내가 달라질 수 있다
    }

    public void UnregisterChannel(ExileVoteNetworkChannel channel)
    {
        if (channels.TryGetValue(channel.OwnerId, out ExileVoteNetworkChannel known) && known == channel)
        {
            channels.Remove(channel.OwnerId);
        }
        if (localChannel == channel)
        {
            localChannel = null;
        }
        StateChanged?.Invoke();
    }
}
