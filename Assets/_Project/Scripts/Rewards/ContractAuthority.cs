// =============================================================================
// ContractAuthority.cs
// 역할: 비밀 의뢰의 "서버 역할". 방에 2명 이상 모이면(협동·신기루 모드) 사람마다 비밀 의뢰를 하나씩 몰래 나눠 주고,
//       보상 판정(상자 열기, 유물 운반, 원석 줍기 등)이 끝날 때마다 진행을 세고, 판 끝에 성공하면 기여도를 더한다.
//       결과 화면에서 처음으로 모두의 의뢰 성공·실패를 공개한다.
// 붙이는 곳: 씬의 RewardSystem 오브젝트 (보상 시스템 만들기 도구가 RewardAuthority 옆에 붙인다).
//
// 숨겨진 정보 (CLAUDE.md 7번):
//   - 의뢰 장부(ContractBook)는 혼자 하기·방장 PC에만 있다. 방장 화면에도 남의 의뢰는 나오지 않는다.
//   - 각 사람에게는 자기 의뢰와 자기 진행만 그 사람 통로(ContractNetworkChannel, SendTo.Owner)로 보낸다.
//   - 판이 끝나면 성공·실패만 모두에게 보낸다.
//
// 왜 심리전에 맞나 (CLAUDE.md 0번): 누가 왜 저 상자에 집착하는지, 왜 보급품을 안 사는지 서로 모른다.
//   가끔 팀과 이해가 엇갈리는 의뢰(골드 1등, 골드 지키기)가 섞여 은근한 견제가 생긴다.
//
// 혼자 하기(1명)에는 의뢰가 없다 (기획서 인원별 모드: 속일 상대가 없다). 1인 도전 과제는 따로 만든다.
// 성능: 일이 있을 때만(이벤트) 돈다. Update가 없다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class ContractAuthority : MonoBehaviour
{
    [SerializeField, Tooltip("의뢰마다 목표 개수, 성공 기여도, 엇갈리는 의뢰 확률")]
    private ContractRules rules = new ContractRules();

    [SerializeField, Tooltip("0이면 판마다 무작위. 0이 아니면 이 숫자로 의뢰 배정을 고정 (버그를 똑같이 다시 볼 때)")]
    private int fixedSeed = 0;

    [Header("연결 (보상 시스템 만들기 도구가 채운다)")]
    [SerializeField, Tooltip("보상 서버 역할. 판정이 끝난 일과 사람이 들고 나는 소식을 여기서 듣는다")]
    private RewardAuthority rewards;

    [SerializeField, Tooltip("이 PC의 내 의뢰를 보여 주는 HUD 글자")]
    private ContractCardView card;

    // 결과 화면에 보내는 칸별 결과 (0 = 의뢰 없음, 1 = 성공, 2 = 실패)
    public const byte OutcomeNone = 0;
    public const byte OutcomeSuccess = 1;
    public const byte OutcomeFailed = 2;

    private ContractBook book;
    private int runSeed;
    private NetworkSessionLauncher launcher;
    private RunDirector director; // 출발했는지 본다. 시험 맵처럼 없으면 null (그때는 늘 출발 전으로 친다)
    private readonly Dictionary<ulong, ContractNetworkChannel> channels = new Dictionary<ulong, ContractNetworkChannel>(RewardAuthority.MaxPlayers);
    private ContractNetworkChannel localChannel;
    // 판 끝에 한 번 쓰는 배열. 미리 만들어 재사용한다.
    private int[] pockets;
    private byte[] outcomes;
    private string[] suffixes;

    private void Awake()
    {
        book = new ContractBook(RewardAuthority.MaxPlayers, rules);
        pockets = new int[RewardAuthority.MaxPlayers];
        outcomes = new byte[RewardAuthority.MaxPlayers];
        suffixes = new string[RewardAuthority.MaxPlayers];
        launcher = FindAnyObjectByType<NetworkSessionLauncher>();
        director = FindAnyObjectByType<RunDirector>();
        NewRunSeed();
    }

    private void OnEnable()
    {
        if (rewards != null)
        {
            rewards.ServerSlotJoined += HandleSlotJoined;
            rewards.ServerSlotLeft += HandleSlotLeft;
            rewards.ServerActivity += HandleActivity;
            rewards.ServerRunEnding += HandleRunEnding;
            rewards.ServerLedgerReset += HandleLedgerReset;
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
            rewards.ServerActivity -= HandleActivity;
            rewards.ServerRunEnding -= HandleRunEnding;
            rewards.ServerLedgerReset -= HandleLedgerReset;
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

    // ---------------------------------------------------------------- 서버 (혼자 하기·방장)

    private void HandleSlotJoined(int slot)
    {
        AssignMissingContracts();
        RefitTargetsBeforeDeparture();
    }

    private void HandleSlotLeft(int slot)
    {
        book.Clear(slot);
        RefitTargetsBeforeDeparture();
    }

    // 시작 캠프에서 사람이 들고 날 때마다 모두의 목표를 지금 인원에 다시 맞춘다.
    // 출발한 뒤에는 그대로 둔다: 하던 의뢰의 목표가 도중에 바뀌면 억울하고, 바뀐 까닭도 알 수 없다.
    // 목표 캠프 번호로 판단하지 않는다: 사람마다 따로 가는 원정은 출발 전에도 그 번호가 1이다.
    private void RefitTargetsBeforeDeparture()
    {
        if (IsClientMode || rewards == null || (director != null && !director.IsRunAtStart))
        {
            return;
        }
        ContractSupply supply = rewards.ServerCountRemaining();
        for (int slot = 0; slot < book.SlotCount; slot++)
        {
            if (book.RefitTarget(slot, rewards.ServerActiveSlots, supply))
            {
                SendContract(slot);
            }
        }
    }

    private void HandleLedgerReset()
    {
        // 새 판(처음, 실패 뒤 다시, 남의 방에서 나옴): 의뢰를 모두 지우고 새로 정한다.
        if (book == null)
        {
            return; // Awake 순서상 RewardAuthority가 먼저 장부를 만들 때 (아직 구독 전)
        }
        book.ClearAll();
        NewRunSeed();
        ClearResults();
        if (card != null)
        {
            card.Clear();
        }
        AssignMissingContracts();
    }

    // 지금 인원이 협동 이상이면, 아직 의뢰가 없는 사람에게 의뢰를 준다 (방장 자신 포함).
    private void AssignMissingContracts()
    {
        if (IsClientMode || rewards == null)
        {
            return;
        }
        bool[] active = rewards.ServerActiveSlots;
        int count = 0;
        for (int i = 0; i < active.Length; i++)
        {
            if (active[i])
            {
                count++;
            }
        }
        if (!CrewModeRules.HasSecretContracts(CrewModeRules.ForPlayerCount(count)))
        {
            return;
        }
        ContractSupply supply = rewards.ServerCountRemaining(); // 이 맵에서 이룰 수 있는 의뢰만 주려고
        for (int slot = 0; slot < active.Length; slot++)
        {
            if (active[slot] && !book.HasContract(slot))
            {
                // 칸마다 씨앗을 다르게 (같은 판 안에서 같은 칸이면 같은 결과: 버그 재현용)
                book.Assign(slot, unchecked(runSeed + slot * 7919), active, supply);
                SendContract(slot);
            }
        }
    }

    private void HandleActivity(int slot, ContractEvent happened, int amount)
    {
        if (book.Record(slot, happened, amount))
        {
            SendContract(slot);
        }
    }

    // 그 사람에게만 의뢰와 진행을 보낸다. 이 PC의 나(0번)는 화면에 바로.
    private void SendContract(int slot)
    {
        ContractKind kind = book.GetKind(slot);
        int target = book.GetTarget(slot);
        int progress = book.GetProgress(slot);
        if (slot == RewardPlayerSlots.LocalSlot)
        {
            if (card != null)
            {
                card.ShowContract(kind, target, progress);
            }
            return;
        }
        if (channels.TryGetValue(rewards.ServerClientIdOfSlot(slot), out ContractNetworkChannel channel) && channel != null)
        {
            channel.SendContractToOwner((byte)kind, target, progress);
        }
        // 통로가 아직 안 생겼으면 RegisterChannel에서 다시 보낸다
    }

    private void HandleRunEnding()
    {
        bool[] active = rewards.ServerActiveSlots;
        for (int slot = 0; slot < RewardAuthority.MaxPlayers; slot++)
        {
            pockets[slot] = active[slot] ? rewards.ServerGetPocketOfSlot(slot) : 0;
        }
        for (int slot = 0; slot < RewardAuthority.MaxPlayers; slot++)
        {
            if (!active[slot] || !book.HasContract(slot))
            {
                outcomes[slot] = OutcomeNone;
                continue;
            }
            bool success = book.IsComplete(slot, pockets, active);
            outcomes[slot] = success ? OutcomeSuccess : OutcomeFailed;
            if (success)
            {
                rewards.ServerAddContributionToSlot(slot, rules.SuccessContribution);
            }
        }
        ApplyOutcomes(outcomes);
        if (localChannel != null && launcher != null && launcher.State == NetworkSessionLauncher.SessionState.Host)
        {
            localChannel.BroadcastResults(outcomes);
        }
    }

    // ---------------------------------------------------------------- 통로 등록

    public void RegisterChannel(ContractNetworkChannel channel)
    {
        if (channel.IsLocalOwner)
        {
            localChannel = channel;
        }
        channels[channel.OwnerId] = channel;
        // 참가자 통로가 보상 쪽 "들어옴" 소식보다 늦게 생겼으면 여기서 의뢰를 보낸다
        if (!IsClientMode && rewards != null)
        {
            int slot = rewards.ServerSlotOfClient(channel.OwnerId);
            if (slot != RewardPlayerSlots.NoSlot && slot != RewardPlayerSlots.LocalSlot && book.HasContract(slot))
            {
                SendContract(slot);
            }
        }
    }

    public void UnregisterChannel(ContractNetworkChannel channel)
    {
        if (channels.TryGetValue(channel.OwnerId, out ContractNetworkChannel known) && known == channel)
        {
            channels.Remove(channel.OwnerId);
        }
        if (localChannel == channel)
        {
            localChannel = null;
        }
    }

    // ---------------------------------------------------------------- 참가자 PC

    // 남의 방에 들어가면 내 의뢰 표시를 지우고, 방장이 보내 줄 의뢰를 기다린다.
    private void HandleSessionStateChanged(NetworkSessionLauncher.SessionState state)
    {
        if (state == NetworkSessionLauncher.SessionState.Connecting || state == NetworkSessionLauncher.SessionState.Client)
        {
            ClearResults();
            if (card != null)
            {
                card.Clear();
            }
        }
    }

    public void ClientReceiveContract(byte kind, int target, int progress)
    {
        if (card != null)
        {
            card.ShowContract((ContractKind)kind, target, progress);
        }
    }

    public void ClientReceiveResults(byte[] receivedOutcomes)
    {
        ApplyOutcomes(receivedOutcomes);
    }

    // ---------------------------------------------------------------- 결과 화면

    // 결과 화면 줄 끝 글자를 이 PC의 언어로 만든다 (판 끝 한 번이라 문자열을 만들어도 괜찮다).
    private void ApplyOutcomes(byte[] byPlayer)
    {
        for (int i = 0; i < suffixes.Length; i++)
        {
            byte outcome = byPlayer != null && i < byPlayer.Length ? byPlayer[i] : OutcomeNone;
            suffixes[i] = outcome == OutcomeSuccess ? Localization.Get("contract.result.success")
                : outcome == OutcomeFailed ? Localization.Get("contract.result.failed")
                : null;
        }
        rewards.SetResultSuffixes(suffixes);
    }

    private void ClearResults()
    {
        for (int i = 0; i < suffixes.Length; i++)
        {
            suffixes[i] = null;
        }
        if (rewards != null)
        {
            rewards.SetResultSuffixes(suffixes);
        }
    }
}
