// =============================================================================
// MirageRoleAuthority.cs
// 역할: 신기루(숨은 배신자) 역할의 "서버 역할". 4명 이상 판(신기루 모드)에서 첫 출발 때 확률(기본 60%)로
//       한 명을 몰래 신기루로 정하고, 그 사람에게만 "너는 신기루, 이기는 조건은 이것"을 알린다.
//       탈출해서 판이 끝나면 승리 조건을 판정하고, 결과 화면에서 처음으로 정체와 승패를 공개한다.
// 붙이는 곳: 씬의 RewardSystem 오브젝트 (보상 시스템 만들기 도구가 RewardAuthority 옆에 붙인다).
//
// 숨겨진 정보 (CLAUDE.md 7번):
//   - 누가 신기루인지, 승리 조건은 혼자 하기·방장 PC의 이 코드만 안다. 방장 화면에도 남의 정체는 나오지 않는다.
//   - 신기루 본인에게만 그 사람 통로(MirageRoleNetworkChannel, SendTo.Owner)로 보낸다.
//   - 신기루가 아닌 사람에게는 아무것도 보내지 않는다. "이번 판에 신기루가 있긴 한가?"부터 의심하게 된다.
//
// 왜 심리전에 맞나 (CLAUDE.md 0번): 승리 조건이 판마다 달라서 "저 사람이 왜 유물을 안 옮기지?",
//   "왜 돈을 혼자 챙기지?" 같은 행동이 의심거리가 된다. 비밀 의뢰(ContractAuthority)도 비슷한 행동을 만들어 신기루를 가려 준다.
//
// 함께 도는 것: 방해 행동(MirageSabotageAuthority, 추방되면 못 한다), 야영지 추방 투표(ExileVoteAuthority).
// 지금 없는 것 (다음 단계): 모두 쓰러져 실패했을 때의 신기루 승리 공개.
// 성능: 일이 있을 때만(이벤트) 돈다. Update가 없다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class MirageRoleAuthority : MonoBehaviour
{
    [SerializeField, Tooltip("신기루가 나올 확률, 승리 목표, 이겼을 때 기여도")]
    private MirageRoleRules rules = new MirageRoleRules();

    [SerializeField, Tooltip("0이면 판마다 무작위. 0이 아니면 이 숫자로 신기루 배정을 고정 (버그를 똑같이 다시 볼 때)")]
    private int fixedSeed = 0;

    [SerializeField, Tooltip("개발용: 켜면 2명 방에서도 신기루를 뽑는다 (PC 두 대로 시험할 때). 확률은 그대로라 확인하려면 fixedSeed도 같이 바꿔 본다")]
    private bool debugAllowSmallRoom = false;

    [Header("연결 (보상 시스템 만들기 도구가 채운다)")]
    [SerializeField, Tooltip("보상 서버 역할. 사람이 들고 나는 소식, 판 끝, 골드를 여기서 얻는다")]
    private RewardAuthority rewards;

    [SerializeField, Tooltip("이 PC의 내가 신기루일 때만 보이는 HUD 한 줄")]
    private MirageRoleCardView card;

    private RunDirector director;
    private NetworkSessionLauncher launcher;
    private readonly Dictionary<ulong, MirageRoleNetworkChannel> channels = new Dictionary<ulong, MirageRoleNetworkChannel>(RewardAuthority.MaxPlayers);
    private MirageRoleNetworkChannel localChannel;

    private int runSeed;
    private bool rolled;
    private int mirageSlot = MirageRoleRules.NoMirage;
    private MirageWinCondition condition = MirageWinCondition.None;

    /// <summary>방장·혼자 PC: 이번 판 신기루의 장부 칸 (없으면 MirageRoleRules.NoMirage). 방해 행동 판정(MirageSabotageAuthority)만 읽는다.</summary>
    public int ServerMirageSlot => IsClientMode ? MirageRoleRules.NoMirage : mirageSlot;

    /// <summary>방장·혼자 PC: 신기루가 정해졌거나(칸 번호) 없어졌을 때(NoMirage). 방해 행동 횟수를 채운다.</summary>
    public event System.Action<int> ServerMirageChanged;

    /// <summary>이 PC의 내가 신기루인지 (나에게 역할이 왔을 때만 true). 방해 행동 키(MiragePlanter)가 읽는다.</summary>
    public bool IsLocalMirage { get; private set; }

    /// <summary>이 PC 주인의 통로 (참가자가 방장에게 방해 행동을 요청할 때 쓴다)</summary>
    public MirageRoleNetworkChannel LocalChannel => localChannel;

    // 판 끝에 한 번 쓰는 배열. 미리 만들어 재사용한다.
    private bool[] escaped;
    private int[] pockets;
    private string[] suffixes;

    private void Awake()
    {
        escaped = new bool[RewardAuthority.MaxPlayers];
        pockets = new int[RewardAuthority.MaxPlayers];
        suffixes = new string[RewardAuthority.MaxPlayers];
        director = FindAnyObjectByType<RunDirector>(); // 넓은 협곡 시험 맵처럼 없을 수도 있다
        launcher = FindAnyObjectByType<NetworkSessionLauncher>();
        NewRunSeed();
    }

    private void OnEnable()
    {
        if (rewards != null)
        {
            rewards.ServerSlotJoined += HandleSlotJoined;
            rewards.ServerSlotLeft += HandleSlotLeft;
            rewards.ServerRunEnding += HandleRunEnding;
            rewards.ServerLedgerReset += HandleLedgerReset;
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
        if (rewards != null)
        {
            rewards.ServerSlotJoined -= HandleSlotJoined;
            rewards.ServerSlotLeft -= HandleSlotLeft;
            rewards.ServerRunEnding -= HandleRunEnding;
            rewards.ServerLedgerReset -= HandleLedgerReset;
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

    private bool IsClientMode => rewards != null && rewards.IsClientMode;

    private void NewRunSeed()
    {
        runSeed = fixedSeed != 0 ? fixedSeed : Random.Range(1, int.MaxValue);
    }

    // ---------------------------------------------------------------- 서버: 언제 정하나

    // 진행 관리자(RunDirector)가 있는 맵: 첫 출발(시작 캠프를 떠날 때) 한 번 정한다.
    // 그래야 로비에서 늦게 들어온 사람도 후보가 되고, 출발 뒤에는 인원이 바뀌어도 그대로 둔다.
    private void HandleRunStateChanged()
    {
        if (rolled || IsClientMode || director.ElapsedSeconds <= 0f)
        {
            return;
        }
        Roll();
    }

    // 진행 관리자가 없는 시험 맵: 4명이 처음 모이는 순간 정한다.
    private void HandleSlotJoined(int slot)
    {
        if (director == null && !rolled && !IsClientMode && IsMirageModeNow())
        {
            Roll();
        }
    }

    private void HandleSlotLeft(int slot)
    {
        // 신기루가 나가면 이번 판은 신기루 없이 간다 (다시 뽑으면 남은 사람이 정체를 짐작하기 쉬워진다)
        if (slot == mirageSlot)
        {
            mirageSlot = MirageRoleRules.NoMirage;
            condition = MirageWinCondition.None;
            ServerMirageChanged?.Invoke(MirageRoleRules.NoMirage);
        }
    }

    private void HandleLedgerReset()
    {
        if (escaped == null)
        {
            return; // Awake 순서상 아직 준비 전
        }
        rolled = false;
        mirageSlot = MirageRoleRules.NoMirage;
        condition = MirageWinCondition.None;
        NewRunSeed();
        ClearResults();
        ClearLocalRole();
        ServerMirageChanged?.Invoke(MirageRoleRules.NoMirage);
    }

    // 지금 인원이 신기루 모드인지 (개발용 작은 방 허용 포함)
    private bool IsMirageModeNow()
    {
        int count = CountActive();
        return CrewModeRules.HasMirageRole(CrewModeRules.ForPlayerCount(count)) || (DevTools.Enabled && debugAllowSmallRoom && count >= 2);
    }

    private int CountActive()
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

    private void Roll()
    {
        rolled = true; // 4명이 안 돼도 이번 판은 정한 것으로 친다 (출발 뒤에 갑자기 생기지 않게)
        if (rewards == null || !IsMirageModeNow())
        {
            return;
        }
        mirageSlot = rules.PickMirage(runSeed, rewards.ServerActiveSlots, out condition);
        if (mirageSlot != MirageRoleRules.NoMirage)
        {
            SendRole();
            ServerMirageChanged?.Invoke(mirageSlot);
        }
    }

    // 신기루 본인에게만 알린다. 이 PC의 나(0번)면 화면에 바로.
    private void SendRole()
    {
        int target = rules.TargetFor(condition);
        if (mirageSlot == RewardPlayerSlots.LocalSlot)
        {
            ShowLocalRole(condition, target);
            return;
        }
        if (channels.TryGetValue(rewards.ServerClientIdOfSlot(mirageSlot), out MirageRoleNetworkChannel channel) && channel != null)
        {
            channel.SendRoleToOwner((byte)condition, target);
        }
        // 통로가 아직 안 생겼으면 RegisterChannel에서 다시 보낸다
    }

    // ---------------------------------------------------------------- 서버: 판 끝

    private void HandleRunEnding()
    {
        bool won = false;
        bool[] active = rewards.ServerActiveSlots;
        if (mirageSlot != MirageRoleRules.NoMirage && active[mirageSlot])
        {
            for (int slot = 0; slot < RewardAuthority.MaxPlayers; slot++)
            {
                pockets[slot] = active[slot] ? rewards.ServerGetPocketOfSlot(slot) : 0;
                escaped[slot] = active[slot] && IsSlotAlive(slot);
            }
            won = rules.HasMirageWon(condition, mirageSlot, active, escaped, pockets, rewards.RelicDeliveredCount);
            if (won)
            {
                rewards.ServerAddContributionToSlot(mirageSlot, rules.WinContribution);
            }
        }
        else
        {
            mirageSlot = MirageRoleRules.NoMirage;
        }
        ApplyResults(mirageSlot, won);
        if (localChannel != null && launcher != null && launcher.State == NetworkSessionLauncher.SessionState.Host)
        {
            localChannel.BroadcastResults((sbyte)mirageSlot, won);
        }
    }

    // 탈출할 때 살아 있었는지. 진행 관리자가 없는 시험 맵은 모두 탈출한 것으로 본다.
    private bool IsSlotAlive(int slot)
    {
        if (director == null)
        {
            return true;
        }
        if (slot == RewardPlayerSlots.LocalSlot)
        {
            return director.IsLocalAlive;
        }
        return director.IsRemoteAlive(rewards.ServerClientIdOfSlot(slot));
    }

    // ---------------------------------------------------------------- 통로 등록

    public void RegisterChannel(MirageRoleNetworkChannel channel)
    {
        if (channel.IsLocalOwner)
        {
            localChannel = channel;
        }
        channels[channel.OwnerId] = channel;
        // 신기루로 정해진 뒤에 통로가 생겼으면 여기서 알린다
        if (!IsClientMode && rewards != null && mirageSlot != MirageRoleRules.NoMirage && mirageSlot != RewardPlayerSlots.LocalSlot
            && rewards.ServerSlotOfClient(channel.OwnerId) == mirageSlot)
        {
            SendRole();
        }
    }

    /// <summary>방장 PC: 그 사람(접속 번호)의 통로. 없으면 null.</summary>
    public MirageRoleNetworkChannel ServerChannelOf(ulong clientId)
    {
        return channels.TryGetValue(clientId, out MirageRoleNetworkChannel channel) ? channel : null;
    }

    public void UnregisterChannel(MirageRoleNetworkChannel channel)
    {
        if (channels.TryGetValue(channel.OwnerId, out MirageRoleNetworkChannel known) && known == channel)
        {
            channels.Remove(channel.OwnerId);
        }
        if (localChannel == channel)
        {
            localChannel = null;
        }
    }

    // ---------------------------------------------------------------- 참가자 PC

    private void HandleSessionStateChanged(NetworkSessionLauncher.SessionState state)
    {
        if (state == NetworkSessionLauncher.SessionState.Connecting || state == NetworkSessionLauncher.SessionState.Client)
        {
            ClearResults();
            ClearLocalRole();
        }
    }

    public void ClientReceiveRole(byte receivedCondition, int target)
    {
        ShowLocalRole((MirageWinCondition)receivedCondition, target);
    }

    private void ShowLocalRole(MirageWinCondition shownCondition, int target)
    {
        IsLocalMirage = shownCondition != MirageWinCondition.None;
        if (card != null)
        {
            card.ShowRole(shownCondition, target);
        }
    }

    private void ClearLocalRole()
    {
        IsLocalMirage = false;
        if (card != null)
        {
            card.Clear();
        }
    }

    public void ClientReceiveResults(sbyte receivedMirageSlot, bool won)
    {
        ApplyResults(receivedMirageSlot, won);
    }

    // ---------------------------------------------------------------- 결과 화면

    // 신기루 줄에만 "· 신기루 승리/패배"를 붙인다 (판 끝 한 번이라 문자열을 만들어도 괜찮다).
    private void ApplyResults(int shownMirageSlot, bool won)
    {
        for (int i = 0; i < suffixes.Length; i++)
        {
            suffixes[i] = i == shownMirageSlot
                ? Localization.Get(won ? "mirage.result.won" : "mirage.result.lost")
                : null;
        }
        if (rewards != null)
        {
            rewards.SetRoleResultSuffixes(suffixes);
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
            rewards.SetRoleResultSuffixes(suffixes);
        }
    }
}
