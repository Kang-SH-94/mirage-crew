// =============================================================================
// RunDirector.cs
// 역할: 한 판(15분 원정)의 진행을 맡는다. 캠프에 모두 모였는지(여럿이면 모두 출발 준비했는지) 보고, 다음 지역 길을 열고,
//       지나간 지역을 끄고, 새 지역의 환각을 다시 정하고, 마지막 탈출구에서 판을 끝낸다.
// 붙이는 곳: 원정 맵 씬의 RunDirector 오브젝트 (원정 맵 빌더가 만든다). 씬에 하나.
//
// 누가 정하나 (사람이 아니라 게임 코드가 자동으로 정한다, CLAUDE.md 7번):
//   - 혼자 하기·방장 PC: 이 스크립트가 직접 판정한다 (RunProgress 규칙). 방장 화면에 남의 숨은 정보는 없다.
//   - 참가자 PC: 판정하지 않는다. 방장이 보낸 "지금 몇 번째 캠프로 가는 중, 몇 초 남음"만 받아서 화면에 맞춘다.
//   네트워크로 주고받는 일은 RunNetworkChannel(각 대원 프리팹에 붙음)이 맡는다.
//
// 지역 켜고 끄기: 세 지역은 한 씬에 서로 떨어져 있다. "지금 지역 + 캠프에서 초를 세는 동안 다음 지역"만 켠다.
//   꺼진 지역은 화면에 그려지지 않고 그 안의 스크립트 Update도 돌지 않는다 (CLAUDE.md 1번 "지나간 지역은 내린다").
//   씬을 나눠 불러오는(Additive) 방식은 지역이 커질 때로 미뤘다 (LATER.md). 15분 맵은 지역이 작아 메모리 차이가 적고,
//   멀티에서 씬을 따로 불러오면 맞추기가 어려워 버그가 생기기 쉽기 때문이다.
//
// 출발 준비 (2026-12-13 사용자: "출발대기는 10초를 기다리는거보다 상호작용이 좋을거같아"):
//   여럿이 할 때는 캠프 깃발(DepartReadySpot)에서 각자 E를 눌러 "출발 준비"를 한다. 캠프 안 모두가 준비하면 바로 출발한다.
//   캠프 밖으로 나가면 내 준비는 풀린다. 혼자 하기는 준비가 필요 없다 (도착하면 바로 출발, 매듭은 직접 푼다).
//   참가자의 준비는 "참가자 → 방장" 부탁으로만 바뀌고, 방장이 세어서 모두에게 인원(n/m)만 알린다.
//
// 사람마다 따로 지역을 넘나드는 방식(개인 이동, 기능 스위치)은 RunDirectorIndividual.cs에 있다 (같은 클래스를 두 파일로 나눴다).
//
// 비용: 판정은 0.25초마다 한 번, 최대 8명의 거리만 잰다. 새 메모리를 만들지 않는다.
// =============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class RunDirector : MonoBehaviour
{
    [Header("맵 구성 (원정 맵 빌더가 채운다)")]
    [SerializeField, Tooltip("모이는 곳 순서: 0 = 시작 캠프 출발점, 중간 캠프들, 마지막 = 탈출구")]
    private RunWaypoint[] waypoints;

    [SerializeField, Tooltip("지역 묶음 순서. 모이는 곳 i에서 출발하면 지역 i로 들어간다. 개수 = 모이는 곳 수 - 1")]
    private GameObject[] regionRoots;

    [SerializeField, Tooltip("지역마다의 분위기 번호 (RegionLookSwitcher 목록의 번호). 판을 다시 시작하거나 쓰러져서 지역 입구에서 일어날 때 입힌다. -1이면 바꾸지 않는다")]
    private int[] regionLookIndices;

    [Header("규칙")]
    // 예전 기본값은 10초였다. 기다리기 대신 "출발 준비" 상호작용으로 바꿔서 0초(모두 준비하면 바로 출발)가 기본이다.
    [SerializeField, Tooltip("캠프에 모두 모이고(여럿이면 모두 출발 준비하고) 실제로 출발할 때까지 세는 초. 0이면 바로 출발")]
    private float gatherSeconds = 0f;

    [SerializeField, Tooltip("탈출구에 모두 모인 뒤 판이 끝날 때까지 세는 초")]
    private float escapeSeconds = 3f;

    [SerializeField, Tooltip("모두 유령이 되어 원정이 실패한 뒤, 처음부터 다시 시작할 때까지 기다리는 초. 실패 글자를 읽을 시간")]
    private float failRestartSeconds = 5f;

    [SerializeField, Tooltip("몇 초마다 모였는지 확인할지. 작을수록 빠르게 반응하지만 일이 늘어난다")]
    private float checkInterval = 0.25f;

    [Header("연결 (원정 맵 빌더가 채운다)")]
    [SerializeField, Tooltip("이 PC의 플레이어 이동 (위치를 읽고, 늦게 들어왔을 때 옮긴다)")]
    private PlayerMovement localPlayer;

    [SerializeField, Tooltip("이 PC의 플레이어 체력 (부활 자리를 바꾼다)")]
    private PlayerHealth localHealth;

    [SerializeField, Tooltip("환각 서버 역할. 새 지역에 들어갈 때 다시 정하게 한다")]
    private HallucinationAuthority hallucination;

    [SerializeField, Tooltip("보상 서버 역할. 유물 배달 캠프를 바꾸고, 탈출하면 결과 화면을 띄운다")]
    private RewardAuthority rewards;

    [SerializeField, Tooltip("지역 분위기(빛·안개·랜턴) 바꾸기. 없으면 비워 둔다")]
    private RegionLookSwitcher lookSwitcher;

    /// <summary>상태가 바뀔 때 (HUD 글자를 고치라고 알려 준다). 바뀔 때만 불린다.</summary>
    public event Action StateChanged;

    // ---- 화면(HUD)이 읽는 값. 모두가 아는 정보만 있다. ----
    public RunPhase Phase { get; private set; } = RunPhase.Exploring;
    public int TargetWaypoint { get; private set; }
    public int PlayersInside { get; private set; }
    public int PlayersTotal { get; private set; } = 1;
    /// <summary>지금 목표 캠프 안에서 출발 준비를 한 사람 수 (HUD "출발 준비 2/4").</summary>
    public int PlayersReady { get; private set; }

    /// <summary>이번 캠프에서 출발 준비가 필요한지. 여럿이 하고, 탈출구가 아닐 때만.</summary>
    public bool IsReadyNeeded => PlayersTotal > 1 && !IsHeadingToExit;

    /// <summary>이 PC의 내가 지금 목표 캠프에서 출발 준비를 했는지 (깃발 안내 "준비 취소"로 바뀐다).</summary>
    public bool IsLocalReady => localReadyWaypoint >= 0 && localReadyWaypoint == TargetWaypoint;
    public bool IsClientMode => launcher != null
        && (launcher.State == NetworkSessionLauncher.SessionState.Client
            || launcher.State == NetworkSessionLauncher.SessionState.Connecting);
    public int WaypointCount => waypoints != null ? waypoints.Length : 0;
    public bool IsHeadingToExit => TargetWaypoint == WaypointCount - 1;

    /// <summary>지금 향하는 곳의 이름 번역표 키 (HUD "목표: ○○").</summary>
    public string TargetNameKey =>
        waypoints != null && TargetWaypoint < waypoints.Length ? waypoints[TargetWaypoint].DisplayNameKey : string.Empty;

    /// <summary>지금 향하는 곳의 세계 위치. 유물 길잡이(화살표)가 가리킨다. 목표가 없으면 (0,0,0).</summary>
    public Vector3 TargetPosition =>
        waypoints != null && waypoints.Length > 0 ? waypoints[Mathf.Clamp(TargetWaypoint, 0, waypoints.Length - 1)].transform.position : Vector3.zero;

    /// <summary>초 세기가 끝나는 시각 (이 PC의 Time.time 기준). Gathering일 때만 뜻이 있다.</summary>
    public float CountdownEndTime { get; private set; }

    /// <summary>시작 캠프 출발부터 지금(탈출했으면 탈출)까지 걸린 초.</summary>
    public float ElapsedSeconds => runStartTime < 0f ? 0f : (runEndTime >= 0f ? runEndTime : Time.time) - runStartTime;

    // ---- 혼자 하기·방장 PC만 쓰는 값 ----
    private RunProgress progress;
    private float nextCheckTime;

    // 방 안 다른 사람의 통로 (위치를 읽어 인원을 센다). 방장 자신의 통로도 들어 있지만 셀 때 뺀다.
    private readonly List<RunNetworkChannel> channels = new List<RunNetworkChannel>(8);
    // 이 PC 주인의 통로. 방장일 때 "모두에게 알리기"를 이 통로로 한다.
    private RunNetworkChannel localChannel;

    // ---- 모든 PC가 쓰는 값: 이 PC 화면에 어디까지 적용했는지 ----
    private int appliedDepartures;   // 출발을 몇 번 적용했는지 (= 문을 몇 개 열었는지)
    private int preparedRegion;      // 켜 둔 지역 중 가장 앞 번호
    private float runStartTime = -1f;
    private float runEndTime = -1f;
    private bool receivedFirstState; // 참가자: 방장 상태를 처음 받았는지 (늦게 들어왔으면 자리를 옮긴다)

    // 이 PC의 내가 출발 준비를 한 모이는 곳 번호. 안 했으면 -1.
    // bool 대신 번호로 두는 이유: 출발해서 목표가 바뀌면 따로 지우지 않아도 "이번 캠프 준비 안 함"이 된다.
    private int localReadyWaypoint = -1;

    private NetworkSessionLauncher launcher;

    // 야영지 추방 투표 (신기루 모드). 투표 중에는 출발 초를 세지 않고, 추방된 대원은 모이는 인원에서 뺀다.
    // 시험 맵처럼 없으면 null이라 예전과 똑같이 돈다.
    private ExileVoteAuthority exileVote;

    // 맵의 울타리 관리자. 판을 다시 시작할 때 울타리·매듭을 처음 모양으로 되돌린다. 없으면(시험 맵) null.
    private FenceDirector fences;

    // ---------------------------------------------------------------- 시작

    private void Awake()
    {
        // 씬에서 한 번만 찾는다.
        launcher = FindAnyObjectByType<NetworkSessionLauncher>();
        exileVote = FindAnyObjectByType<ExileVoteAuthority>();
        fences = FindAnyObjectByType<FenceDirector>();
        ResetToStart(false);
    }

    private void OnEnable()
    {
        if (launcher != null)
        {
            launcher.StateChanged += HandleSessionStateChanged;
        }
        if (localHealth != null)
        {
            localHealth.Respawned += HandleLocalRespawned;
        }
        IndividualSubscribe();
    }

    private void OnDisable()
    {
        if (launcher != null)
        {
            launcher.StateChanged -= HandleSessionStateChanged;
        }
        if (localHealth != null)
        {
            localHealth.Respawned -= HandleLocalRespawned;
        }
        IndividualUnsubscribe();
    }

    // 유령에서 살아나면(지금은 원정 실패 뒤 다시 시작할 때만), 지금 지역 분위기로 맞춘다.
    // (동굴 안에서 유령이 됐다가 시작 캠프에서 살아나면, 동굴 분위기가 남아 있으면 안 된다)
    private void HandleLocalRespawned()
    {
        ApplyRegionLook(IndividualLookRegion());
    }

    private void ApplyRegionLook(int regionIndex)
    {
        if (lookSwitcher != null && regionLookIndices != null && regionIndex < regionLookIndices.Length
            && regionLookIndices[regionIndex] >= 0)
        {
            lookSwitcher.Apply(regionLookIndices[regionIndex]);
        }
    }

    // 혼자 하기 → 방장: 진행을 그대로 이어 간다 (방장 PC가 이미 판정하고 있었다).
    // 남의 방에 들어가거나 방에서 나와 혼자가 되면: 처음부터 다시 한다. 방장 진행을 받아서(참가자) 다시 맞춘다.
    // (참가자가 혼자 먼저 진행한 상태를 방장 판에 섞을 수 없어서다. LATER.md "로비 → 새 판 시작 흐름")
    private void HandleSessionStateChanged(NetworkSessionLauncher.SessionState state)
    {
        switch (state)
        {
            case NetworkSessionLauncher.SessionState.Host:
                BroadcastState();
                break;
            case NetworkSessionLauncher.SessionState.Connecting:
                break;
            case NetworkSessionLauncher.SessionState.Client:
                ResetToStart(true);
                receivedFirstState = false;
                break;
            default: // Offline
                // 방장이 방을 닫았으면 진행을 그대로 이어 간다. 참가자였다가 나왔으면 처음부터 한다.
                if (wasClient)
                {
                    ResetToStart(true);
                }
                receivedFirstState = false;
                break;
        }
        wasClient = state == NetworkSessionLauncher.SessionState.Client
            || state == NetworkSessionLauncher.SessionState.Connecting;
    }

    // 바로 전 상태가 참가자(또는 참가 중)였는지
    private bool wasClient;

    /// <summary>판을 처음 상태로 되돌린다: 문을 닫고, 첫 지역만 켜고, 플레이어를 시작 캠프로 보낸다.</summary>
    private void ResetToStart(bool movePlayer)
    {
        int waypointCount = WaypointCount;
        progress = new RunProgress(waypointCount, gatherSeconds, escapeSeconds);
        Phase = RunPhase.Exploring;
        TargetWaypoint = 0;
        PlayersInside = 0;
        PlayersTotal = 1;
        PlayersReady = 0;
        localReadyWaypoint = -1;
        for (int i = 0; i < channels.Count; i++)
        {
            if (channels[i] != null)
            {
                channels[i].ServerReadyWaypoint = -1; // 처음부터 다시 하면 모두의 준비를 지운다
            }
        }
        appliedDepartures = 0;
        runStartTime = -1f;
        runEndTime = -1f;
        IndividualResetState();

        for (int i = 0; i < waypointCount; i++)
        {
            waypoints[i].UsesIndividualGate = individualRegionMovement;
            waypoints[i].ResetToStart();
        }
        // 첫 지역은 시작 캠프에서 바로 보이게 켜 두고, 나머지는 끈다.
        preparedRegion = 0;
        for (int i = 0; i < RegionCount; i++)
        {
            SetRegionActive(i, i == 0);
        }
        if (waypointCount > 1)
        {
            SetRewardCamp(1);
        }
        if (localHealth != null && waypointCount > 0)
        {
            localHealth.SetRespawnPoint(waypoints[0].RespawnPoint);
        }
        if (movePlayer && localPlayer != null && waypointCount > 0)
        {
            localPlayer.TeleportTo(waypoints[0].RespawnPoint.position);
        }
        // 게임을 처음 켤 때(movePlayer = false)는 환각 쪽이 Start에서 첫 지역(0번)을 스스로 정한다.
        // 여기서 부르면 화면 쪽(HallucinationView)이 아직 준비되기 전(Awake 전)일 수 있다.
        if (movePlayer && hallucination != null)
        {
            hallucination.BeginRegion(0, HallucinationAuthority.NewRandomSeed());
        }
        if (movePlayer && rewards != null && !rewards.IsClientMode)
        {
            rewards.ServerBeginRegion(); // 새 판의 첫 지역: 유물 길잡이 칸은 0에서 시작
        }
        if (movePlayer)
        {
            ApplyRegionLook(0); // 처음 지역 분위기로 되돌린다
        }
        StateChanged?.Invoke();
    }

    private int RegionCount => regionRoots != null ? regionRoots.Length : 0;

    // ---------------------------------------------------------------- 판정 (혼자 하기·방장)

    private void Update()
    {
        // 모든 PC: 내가 준비한 뒤 캠프 밖으로 나가면 준비를 푼다. 준비했을 때만 거리 하나를 잰다 (가볍다).
        if (localReadyWaypoint >= 0)
        {
            ClearLocalReadyIfLeft();
        }
        if (IsClientMode || WaypointCount < 2 || Phase == RunPhase.Finished)
        {
            return;
        }
        if (Time.time < nextCheckTime)
        {
            return;
        }
        nextCheckTime = Time.time + checkInterval;

        // 원정 실패 중: 정한 초가 지나면 처음부터 다시 시작한다.
        if (Phase == RunPhase.Failed)
        {
            if (Time.time >= CountdownEndTime)
            {
                RestartAfterFailure();
            }
            return;
        }

        // 살아 있는 사람이 아무도 없으면 원정 실패. 판정은 혼자 하기·방장 PC만 한다 (참가자는 결과만 받는다).
        if (IsEveryoneGhost())
        {
            Phase = RunPhase.Failed;
            CountdownEndTime = Time.time + failRestartSeconds; // 다시 시작까지 남은 초를 화면에 보여 준다
            BroadcastState();
            StateChanged?.Invoke();
            return;
        }

        // 사람마다 따로 지역을 넘나드는 원정: 캠프 문 열기와 탈출은 개인 이동 규칙이 판정한다 (RunDirectorIndividual.cs)
        if (individualRegionMovement)
        {
            IndividualTick();
            return;
        }

        // 모두가 지금 목표를 지나쳐 다음 모이는 곳(다음 캠프)에 와 있으면, 지금 목표에서 출발한 것으로 치고 넘어간다.
        // (예: 시작 깃발에서 10초를 기다리지 않고 바로 떠나면, 다음 캠프 문이 안 열려 막혔다)
        bool voteOpen = exileVote != null && exileVote.IsVoteOpen;
        if (Phase == RunPhase.Exploring && TargetWaypoint + 1 < WaypointCount && !voteOpen)
        {
            CountPlayers(waypoints[TargetWaypoint + 1], out int aheadInside, out int aheadTotal, out _);
            if (aheadTotal > 0 && aheadInside >= aheadTotal && progress.SkipAhead(Time.time))
            {
                if (runStartTime < 0f)
                {
                    runStartTime = progress.RunStartTime;
                }
                ApplyDepartures(progress.TargetWaypoint, true);
                BroadcastState();
                StateChanged?.Invoke();
                return; // 다음 확인(0.25초 뒤)부터 새 목표에서 초 세기가 시작된다
            }
        }

        CountPlayers(waypoints[TargetWaypoint], out int inside, out int total, out int ready);
        bool countsChanged = inside != PlayersInside || total != PlayersTotal || ready != PlayersReady;
        PlayersInside = inside;
        PlayersTotal = total;
        PlayersReady = ready;

        // 추방 투표 중에는 "아직 아무도 안 모였다"로 쳐서 출발 초 세기를 멈춘다 (세던 중이면 취소된다).
        // 투표가 끝나면 다시 모인 인원으로 처음부터 센다. 화면의 인원 숫자는 실제 값 그대로 보여 준다.
        // 여럿이면 캠프 안 모두가 깃발에서 출발 준비를 해야 출발한다 (RunProgress가 판정)
        RunStep step = progress.Tick(Time.time, voteOpen ? 0 : inside, total, ready);
        switch (step)
        {
            case RunStep.CountdownStarted:
                Phase = RunPhase.Gathering;
                CountdownEndTime = progress.CountdownEndTime;
                PrepareRegion(TargetWaypoint); // 문 너머 다음 지역을 미리 켠다
                break;
            case RunStep.CountdownCancelled:
                Phase = RunPhase.Exploring;
                break;
            case RunStep.Departed:
                if (runStartTime < 0f)
                {
                    runStartTime = progress.RunStartTime;
                }
                ApplyDepartures(progress.TargetWaypoint, true);
                Phase = RunPhase.Exploring;
                break;
            case RunStep.Escaped:
                Phase = RunPhase.Finished;
                runEndTime = progress.RunEndTime;
                if (rewards != null)
                {
                    rewards.EndRun(); // 모두의 돈과 기여도를 처음 공개 (결과 화면)
                }
                break;
            default:
                if (!countsChanged)
                {
                    return; // 아무것도 안 바뀌었으면 알리지 않는다
                }
                break;
        }
        BroadcastState();
        StateChanged?.Invoke();
    }

    // 살아 있는 사람이 하나도 없는지 (모두 유령인지).
    // 이 PC의 나는 "유령이 된 뒤"부터 센다: 쓰러지는 연출과 유령으로 바뀌는 모습을 본 다음에 실패가 뜨게 한다.
    // 다른 사람은 쓰러졌는지(IsDowned)만 안다 (유령 전환은 그 사람 PC에서 보인다).
    private bool IsEveryoneGhost()
    {
        if (localHealth == null || !localHealth.IsGhost)
        {
            return false;
        }
        for (int i = 0; i < channels.Count; i++)
        {
            RunNetworkChannel channel = channels[i];
            if (channel != null && !channel.IsLocalOwner && !channel.IsDowned)
            {
                return false; // 아직 살아 있는 사람이 있다
            }
        }
        return true;
    }

    // 원정 실패 뒤: 맵과 진행을 처음으로 되돌리고, 이 PC의 나를 시작 캠프에서 살려 낸다.
    // 참가자 PC는 방장이 보낸 "실패 → 탐험" 상태를 받을 때 같은 일을 한다 (ClientApplyState).
    private void RestartAfterFailure()
    {
        // 혼자 하기: 씬을 통째로 다시 불러와 몬스터·화로·돌·조각까지 모두 완전 처음 상태로 (RunRestartRules 머리말 참고).
        bool inRoom = launcher != null && launcher.State != NetworkSessionLauncher.SessionState.Offline;
        if (RunRestartRules.ReloadSceneOnFailure(inRoom))
        {
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
            return;
        }
        ResetToStart(true);
        ResetWorldForRestart();
        BroadcastState();
    }

    private void ResetWorldForRestart()
    {
        if (localHealth != null && WaypointCount > 0)
        {
            localHealth.Revive(waypoints[0].RespawnPoint.position);
        }
        // 무너진 굴 천장 돌을 다시 숨긴다. 판을 다시 시작할 때 한 번이라 찾기(Find) 비용은 괜찮다.
        TunnelCollapseEvent[] collapses = FindObjectsByType<TunnelCollapseEvent>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < collapses.Length; i++)
        {
            collapses[i].ResetToStart();
        }
        // 연 울타리·푼 매듭도 닫힌 처음 모양으로 (모든 PC가 같은 순간에 부르므로 따로 맞춰 보낼 필요가 없다)
        if (fences != null)
        {
            fences.ResetForNewRun();
        }
        // 꺼진 땅·닫힌 덫·굴러간 바위·올가미 같은 "한 번 쓰면 끝"인 함정도 처음 모습으로 (죽고 다시 시작했는데 덮개가 무너진 채였다: 테스트 지적).
        // 모든 PC가 같은 순간에 부르므로 따로 맞춰 보낼 필요가 없다.
        Trap.ResetAllForNewRun();
        // 혼자 하기면 보상(돈·상자·유물)도 처음으로. 방 안에서는 아직 맞춰 보낼 방법이 없어 그대로 둔다 (LATER.md)
        if (rewards != null)
        {
            rewards.RestartSoloRun();
        }
    }

    // 모이는 곳 안에 몇 명 있는지 센다. 이 PC의 나 + 방 안 다른 사람.
    // 쓰러진 사람(유령)은 세지 않는다: 산 사람만 모이면 출발하고, 유령은 출발할 때 따라온다 (ApplyDepartures).
    // ready = 모이는 곳 안에 있으면서 이 모이는 곳에서 출발 준비를 한 사람 수 (밖에 있는 사람의 준비는 세지 않는다)
    private void CountPlayers(RunWaypoint waypoint, out int inside, out int total, out int ready)
    {
        CountPlayers(waypoint, true, out inside, out total, out ready);
        // 살아 있는 사람이 모두 추방된 대원뿐이면 그 사람들로 센다 (아무도 안 세면 출발을 영영 못 한다)
        if (total == 0)
        {
            CountPlayers(waypoint, false, out inside, out total, out ready);
        }
    }

    // skipExiled: 추방된 대원("길 잃은 자")은 야영지가 기다려 주지 않는다 (모이는 인원에서 뺀다).
    private void CountPlayers(RunWaypoint waypoint, bool skipExiled, out int inside, out int total, out int ready)
    {
        inside = 0;
        total = 0;
        ready = 0;
        int waypointIndex = TargetWaypoint; // 준비는 지금 목표 캠프 번호로 맞춰 본다 (앞 캠프를 셀 때는 0명이 된다)
        bool countReady = waypoints[waypointIndex] == waypoint;
        bool localSkipped = skipExiled && exileVote != null && exileVote.IsLocalExiled;
        if (localPlayer != null && (localHealth == null || !localHealth.IsDead) && !localSkipped)
        {
            total++;
            if (waypoint.Contains(localPlayer.transform.position))
            {
                inside++;
                if (countReady && localReadyWaypoint == waypointIndex)
                {
                    ready++;
                }
            }
        }
        // for문: List를 foreach로 돌면 버전에 따라 메모리를 만들 수 있어 번호로 돈다.
        for (int i = 0; i < channels.Count; i++)
        {
            RunNetworkChannel channel = channels[i];
            if (channel == null || channel.IsLocalOwner || channel.IsDowned)
            {
                continue; // 내 대원은 위에서 이미 셌다. 유령은 세지 않는다
            }
            if (skipExiled && exileVote != null && exileVote.IsClientExiled(channel.OwnerClientId))
            {
                continue; // 길 잃은 자는 세지 않는다
            }
            total++;
            if (waypoint.Contains(channel.transform.position))
            {
                inside++;
                if (countReady && channel.ServerReadyWaypoint == waypointIndex)
                {
                    ready++;
                }
            }
        }
    }

    // ---------------------------------------------------------------- 적용 (모든 PC)

    // 출발을 target번째 모이는 곳까지 차례로 적용한다. 참가자가 늦게 들어오면 여러 번을 한꺼번에 적용한다.
    private void ApplyDepartures(int target, bool isServer)
    {
        while (appliedDepartures < target && appliedDepartures < WaypointCount - 1)
        {
            int from = appliedDepartures; // 여기서 출발해서 지역 from으로 들어간다
            waypoints[from].Depart();
            PrepareRegion(from);
            if (from > 0)
            {
                SetRegionActive(from - 1, false); // 지나온 지역을 끈다 (뒤는 장애물로 막혔다)
            }
            if (localHealth != null)
            {
                localHealth.SetRespawnPoint(waypoints[from].RespawnPoint);
                // 유령이 캠프 밖을 떠돌다 출발을 놓치면, 꺼지는 지역에 갇힌다. 출발하는 캠프 출구로 데려간다.
                // 추방된 대원도 같다: 야영지가 기다려 주지 않지만, 꺼진 지역에 갇히게 두지는 않는다.
                bool leftBehind = localHealth.IsGhost || (exileVote != null && exileVote.IsLocalExiled);
                if (leftBehind && localPlayer != null
                    && !waypoints[from].Contains(localPlayer.transform.position))
                {
                    localPlayer.TeleportTo(waypoints[from].RespawnPoint.position);
                }
            }
            SetRewardCamp(from + 1); // 이 지역의 유물은 다음 캠프(마지막은 탈출구)로 나른다
            // 분위기는 여기서 바꾸지 않는다. 출발 순간에는 아직 캠프에 서 있어서, 동굴 분위기로 바꾸면 캠프가 깜깜해진다.
            // 지역 입구의 통로(RegionPassage)가 도착할 때 바꾼다.
            // 첫 지역의 환각은 시작할 때 이미 정했다. 다음 지역부터 들어갈 때마다 다시 정한다 (방장·혼자 PC만).
            if (isServer && from > 0 && hallucination != null)
            {
                hallucination.BeginRegion(from, HallucinationAuthority.NewRandomSeed());
            }
            if (isServer && from > 0 && rewards != null)
            {
                rewards.ServerBeginRegion(); // 지난 야영지에서 바친 유물이 이 지역의 길잡이를 밝힌다
            }
            appliedDepartures++;
        }
        TargetWaypoint = Mathf.Min(target, WaypointCount - 1);
    }

    private void PrepareRegion(int regionIndex)
    {
        if (regionIndex < RegionCount && regionIndex > preparedRegion)
        {
            preparedRegion = regionIndex;
        }
        SetRegionActive(regionIndex, true);
    }

    private void SetRegionActive(int regionIndex, bool active)
    {
        if (regionIndex < 0 || regionIndex >= RegionCount || regionRoots[regionIndex] == null)
        {
            return;
        }
        // 같은 값이면 건드리지 않는다 (SetActive는 바뀔 때 그 아래 모든 물체를 깨우거나 재워서 비싸다)
        if (regionRoots[regionIndex].activeSelf != active)
        {
            regionRoots[regionIndex].SetActive(active);
        }
    }

    private void SetRewardCamp(int waypointIndex)
    {
        if (rewards != null && waypointIndex < WaypointCount)
        {
            RunWaypoint camp = waypoints[waypointIndex];
            rewards.SetCamp(camp.transform, camp.GatherRadius);
        }
    }

    /// <summary>이 위치가 지금 목표인 모이는 곳(캠프·탈출구) 안인지. 추방 투표 돌판과 길 잃은 자 탈출 판정이 쓴다.</summary>
    public bool IsInsideTargetWaypoint(Vector3 position)
    {
        return waypoints != null && TargetWaypoint < waypoints.Length && waypoints[TargetWaypoint].Contains(position);
    }

    /// <summary>이 PC의 내 위치 (판 끝 판정용). 없으면 (0,0,0).</summary>
    public Vector3 LocalPlayerPosition => localPlayer != null ? localPlayer.transform.position : Vector3.zero;

    /// <summary>
    /// 판 끝 판정용(신기루 승리 조건): 이 PC의 나가 살아 있는지 (유령이 아닌지).
    /// </summary>
    public bool IsLocalAlive => localHealth == null || !localHealth.IsDead;

    /// <summary>
    /// 판 끝 판정용: 다른 대원(접속 번호)이 살아 있는지. 통로를 못 찾으면(나간 사람) 탈출 못 한 것으로 본다.
    /// 판 끝에 한 번만 부르므로 목록을 도는 비용은 괜찮다.
    /// </summary>
    public bool IsRemoteAlive(ulong clientId)
    {
        for (int i = 0; i < channels.Count; i++)
        {
            RunNetworkChannel channel = channels[i];
            if (channel != null && !channel.IsLocalOwner && channel.OwnerClientId == clientId)
            {
                return !channel.IsDowned;
            }
        }
        return false;
    }

    // ---------------------------------------------------------------- 출발 준비 (깃발)

    /// <summary>
    /// 이 PC의 내가 이 모이는 곳에서 지금 출발 준비를 누를 수 있는지. 깃발(DepartReadySpot)이 안내를 띄울 때 본다.
    /// 여럿이 할 때, 지금 목표인 캠프 안에 살아 있고, 판이 진행 중일 때만.
    /// </summary>
    public bool CanLocalReadyAt(RunWaypoint waypoint)
    {
        if (individualRegionMovement)
        {
            return false; // 개인 이동에서는 출발 준비가 없다 (캠프 문은 느린 대원이 따라오면 열린다)
        }
        if (waypoints == null || TargetWaypoint >= waypoints.Length || waypoints[TargetWaypoint] != waypoint)
        {
            return false; // 이미 지나온 캠프나 아직 먼 캠프의 깃발
        }
        if (!IsReadyNeeded || (Phase != RunPhase.Exploring && Phase != RunPhase.Gathering))
        {
            return false;
        }
        if (localPlayer == null || (localHealth != null && localHealth.IsDead))
        {
            return false; // 유령은 기다려 주는 쪽이라 준비할 일이 없다
        }
        if (exileVote != null && exileVote.IsLocalExiled)
        {
            return false; // 길 잃은 자는 인원에서 빠진다
        }
        return waypoint.Contains(localPlayer.transform.position);
    }

    /// <summary>깃발에서 E: 출발 준비 ↔ 준비 취소. 판정은 방장(혼자면 이 PC)이 한다.</summary>
    public void LocalToggleReady(RunWaypoint waypoint)
    {
        if (!CanLocalReadyAt(waypoint))
        {
            return;
        }
        SetLocalReady(!IsLocalReady);
    }

    private void SetLocalReady(bool ready)
    {
        localReadyWaypoint = ready ? TargetWaypoint : -1;
        if (IsClientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestReady(TargetWaypoint, ready);
            }
            // 화면 숫자는 방장이 센 값을 받아서 고친다. 내 깃발 안내(준비/취소)만 바로 바꾼다.
        }
        else
        {
            nextCheckTime = 0f; // 방장·혼자: 다음 프레임에 바로 다시 센다 (마지막 사람이 누르면 곧장 출발)
        }
        StateChanged?.Invoke();
    }

    // 준비한 뒤 캠프 밖으로 나갔거나, 쓰러졌거나, 목표가 바뀌었으면 준비를 푼다.
    private void ClearLocalReadyIfLeft()
    {
        bool stillValid = localReadyWaypoint == TargetWaypoint
            && TargetWaypoint < WaypointCount
            && localPlayer != null
            && (localHealth == null || !localHealth.IsDead)
            && waypoints[TargetWaypoint].Contains(localPlayer.transform.position);
        if (stillValid)
        {
            return;
        }
        if (localReadyWaypoint != TargetWaypoint)
        {
            localReadyWaypoint = -1; // 출발해서 목표가 바뀌었다: 방장도 번호가 달라 이미 안 센다. 알릴 필요 없다
            return;
        }
        SetLocalReady(false);
    }

    /// <summary>방장 PC: 참가자가 출발 준비(또는 취소)를 부탁했다. 지금 목표 캠프 번호가 맞을 때만 받는다.</summary>
    public void ServerSetReady(RunNetworkChannel channel, int waypoint, bool ready)
    {
        if (IsClientMode || channel == null)
        {
            return;
        }
        if (waypoint != TargetWaypoint)
        {
            return; // 출발 직전에 보낸 늦은 부탁: 다음 캠프에 "이미 준비"로 남지 않게 버린다
        }
        channel.ServerReadyWaypoint = ready ? waypoint : -1;
        nextCheckTime = 0f; // 다음 프레임에 바로 센다
    }

    // ---------------------------------------------------------------- 네트워크

    /// <summary>대원이 생길 때 그 대원의 통로가 부른다 (모든 PC).</summary>
    public void RegisterChannel(RunNetworkChannel channel)
    {
        if (!channels.Contains(channel))
        {
            channels.Add(channel);
        }
        if (channel.IsLocalOwner)
        {
            localChannel = channel;
        }
    }

    public void UnregisterChannel(RunNetworkChannel channel)
    {
        IndividualRememberOnLeave(channel);
        channels.Remove(channel);
        if (localChannel == channel)
        {
            localChannel = null;
        }
    }

    // 방장일 때만 모두에게 지금 상태를 보낸다. 혼자 하기에서는 보낼 사람이 없다.
    private void BroadcastState()
    {
        if (launcher == null || launcher.State != NetworkSessionLauncher.SessionState.Host || localChannel == null)
        {
            return;
        }
        localChannel.BroadcastState(StateTarget, (byte)Phase, GetCountdownRemaining(),
            (byte)PlayersInside, (byte)PlayersTotal, (byte)PlayersReady, ElapsedSeconds);
    }

    /// <summary>방장 PC: 늦게 들어온 참가자가 지금 상태를 달라고 했다. 그 사람에게만 보낸다.</summary>
    public void ServerSendStateTo(RunNetworkChannel channel)
    {
        if (IsClientMode)
        {
            return;
        }
        channel.SendStateToOwner(StateTarget, (byte)Phase, GetCountdownRemaining(),
            (byte)PlayersInside, (byte)PlayersTotal, (byte)PlayersReady, ElapsedSeconds);
        // 상태를 먼저 보낸 뒤에 되찾기를 보낸다 (열린 문 개수가 먼저 맞아야 그 지역 입구로 옮길 수 있다)
        IndividualRestoreOnJoin(channel);
    }

    /// <summary>참가자 PC: 방장이 보낸 상태를 화면에 맞춘다. 판정은 하지 않는다.</summary>
    public void ClientApplyState(int target, byte phase, float countdownRemaining, byte inside, byte total, byte ready, float elapsed)
    {
        if (!IsClientMode)
        {
            return;
        }
        bool firstState = !receivedFirstState;
        receivedFirstState = true;

        // 개인 이동: 방장이 보낸 값은 "열린 캠프 문 개수"다. 문만 맞추고, 내 자리는 건드리지 않는다 (처음 들어오면 시작 캠프)
        if (individualRegionMovement)
        {
            IndividualApplyState(target, (RunPhase)phase, countdownRemaining, elapsed, firstState);
            return;
        }

        // 방장 쪽이 원정 실패 뒤 처음부터 다시 시작했다: 이 PC도 맵을 되돌리고 나를 살려 낸다.
        if (Phase == RunPhase.Failed && (RunPhase)phase != RunPhase.Failed)
        {
            ResetToStart(true);
            ResetWorldForRestart();
        }

        ApplyDepartures(Mathf.Clamp(target, 0, WaypointCount - 1), false);
        Phase = (RunPhase)phase;
        PlayersInside = inside;
        PlayersTotal = total;
        PlayersReady = ready;
        CountdownEndTime = Time.time + countdownRemaining;
        // 걸린 시간은 방장 값을 기준으로 이 PC 시계에 맞춘다
        if (elapsed > 0f)
        {
            runStartTime = Time.time - elapsed;
        }
        if (Phase == RunPhase.Gathering)
        {
            PrepareRegion(TargetWaypoint);
        }
        if (Phase == RunPhase.Finished && runEndTime < 0f)
        {
            runEndTime = Time.time;
        }

        // 늦게 들어왔는데 방장 팀이 이미 출발했으면, 지금 지역 입구(지나온 캠프 출구)로 옮긴다.
        // (그대로 두면 꺼진 지역이나 장애물 뒤 시작 캠프에 갇힌다)
        if (firstState && appliedDepartures > 0 && localPlayer != null)
        {
            localPlayer.TeleportTo(waypoints[appliedDepartures - 1].RespawnPoint.position);
        }
        StateChanged?.Invoke();
    }

    private float GetCountdownRemaining()
    {
        // 초 세기 중이거나 실패 뒤 다시 시작을 기다리는 중이면 남은 초를 보낸다
        return Phase == RunPhase.Gathering || Phase == RunPhase.Failed
            ? Mathf.Max(0f, CountdownEndTime - Time.time) : 0f;
    }
}
