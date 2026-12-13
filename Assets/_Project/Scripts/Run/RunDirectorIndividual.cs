// =============================================================================
// RunDirectorIndividual.cs
// 역할: RunDirector의 "사람마다 따로 지역 넘나들기" 부분. RunDirector를 두 파일로 나눈 한쪽이다 (partial class).
//   왜 나눴나: RunDirector.cs가 이미 길고, 이 부분은 켜고 끌 수 있는 별개 방식(기능 스위치)이라서 파일을 따로 두었다.
//   partial로 나누면 같은 클래스라 RunDirector의 값(대원 목록, 지역 묶음, 길 막는 문)을 그대로 쓸 수 있다.
// 붙이는 곳: 따로 붙이지 않는다. RunDirector와 한 몸이다.
//
// 규칙 (판정은 엔진 없는 RegionGateTracker가 하고, 여기는 사람 위치·진행을 모아 넘기고 결과를 화면에 적용한다):
//   - 지역 g로 들어가는 캠프 출구 문은 가장 느린 대원이 지역 g-1에 들어가 있어야 열린다 (한 지역 앞까지만 자유).
//   - 문 앞에서 3분(Inspector에서 조절) 기다리면 느린 대원이 안 와도 열린다. 탈출구도 같다.
//   - 한 번 열린 문은 다시 닫히지 않는다. 지나간 지역으로 돌아가는 것도 막지 않는다.
//   - 유령·추방된 대원·연결이 끊긴 대원은 "가장 느린 사람" 계산에서 뺀다.
//
// 누가 아는가: 대원마다 어느 지역에 들어갔는지는 방장(혼자 하기 포함) PC만 모은다 (RunNetworkChannel.ServerRegionProgress).
//   참가자 PC는 방장이 보낸 "열린 문 개수"와 자기 진행만 안다. 숨은 정보는 없다.
//
// 이번 단계에서 아직 안 한 것 (LATER.md): 오래 머문 지역 압박은 아직 "한 지역을 모두가 같이" 가정한다.
//   (환각은 사람마다 자기 지역 기준, 추방 투표는 캠프 과반 기준이다.)
// =============================================================================
using UnityEngine;

public partial class RunDirector
{
    [Header("지역 따로 넘나들기 (여럿이 할 때 사람마다 따로)")]
    [SerializeField, Tooltip("켜면 모두 모여 같이 출발하는 대신 사람마다 따로 지역을 넘나든다 (기능 스위치). 문제가 생기면 끄고 예전 방식으로 돌아간다")]
    private bool individualRegionMovement;

    [SerializeField, Min(0f), Tooltip("앞선 대원이 닫힌 캠프 문 앞(탈출구 포함)에서 이만큼(초) 기다리면 뒤처진 대원이 안 와도 문이 열린다. 0이면 자동으로 열리지 않는다")]
    private float gateAutoUnlockSeconds = 180f;

    // 한 번에 따라가는 최대 인원. 방 최대 인원(8)보다 넉넉하게 잡아 두고, 배열은 처음에 한 번만 만든다 (매번 새로 만들지 않는다).
    private const int MaxTrackedPlayers = 16;

    private RegionGateTracker gateTracker;
    private int[] waitingAtGate;
    private readonly int[] snapProgress = new int[MaxTrackedPlayers];
    private readonly bool[] snapCounted = new bool[MaxTrackedPlayers];
    private readonly Vector3[] snapPosition = new Vector3[MaxTrackedPlayers];
    private int snapCount;

    // 방장 PC: 나갔다 다시 들어온 대원이 마지막 지역을 되찾도록 기억해 두는 표 (고유 열쇠 → 지역)
    private readonly ReconnectProgressBook reconnectBook = new ReconnectProgressBook();

    private int localRegionProgress; // 이 PC의 내가 들어간 가장 큰 지역 번호 (처음엔 0 = 시작 캠프가 있는 첫 지역)
    private int highestRegionRolled; // 환각을 이미 정해 둔 가장 앞 지역 (같은 지역은 한 번만 정한다)

    /// <summary>사람마다 따로 지역을 넘나드는 원정인지. 추방 투표·깃발 준비가 이 값을 보고 꺼진다.</summary>
    public bool IsIndividualMovement => individualRegionMovement;

    // 방장이 모두에게 보내는 "목표" 값. 한 방향 진행에서는 지금 목표 캠프 번호, 개인 이동에서는 열린 문 개수다.
    private int StateTarget => individualRegionMovement ? appliedDepartures : TargetWaypoint;

    /// <summary>이 위치가 있는 캠프의 모이는 곳 번호 (중간 캠프만, 1부터). 캠프 밖이면 -1. 사람마다 따로 가는 원정의 추방 투표가 쓴다.</summary>
    public int CampIndexAt(Vector3 position)
    {
        if (waypoints == null)
        {
            return -1;
        }
        for (int i = 1; i < waypoints.Length - 1; i++)
        {
            if (waypoints[i].Contains(position))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>이 위치가 탈출구 안인지 (마지막 모이는 곳). 판이 끝날 때 길 잃은 자의 탈출을 가린다.</summary>
    public bool IsInsideExitZone(Vector3 position)
    {
        return waypoints != null && waypoints.Length > 0 && waypoints[waypoints.Length - 1].Contains(position);
    }

    /// <summary>지역 수 (사람마다 따로 가는 원정에서 오래 머문 지역 압박이 지역마다 시계를 두려고 쓴다).</summary>
    public int IndividualRegionCount => RegionCount;

    /// <summary>
    /// 방장·혼자 PC: 이 지역에 들어가 있는 대원들의 위치를 buffer에 채우고 개수를 돌려준다 (방금 0.25초 안에 모은 값).
    /// 유령도 센다: 그 사람이 있는 지역의 보물이 가라앉을 수 있어야 한다.
    /// </summary>
    public int ServerFillPositionsInRegion(int region, Vector3[] buffer)
    {
        int count = 0;
        for (int i = 0; i < snapCount && count < buffer.Length; i++)
        {
            if (snapProgress[i] == region)
            {
                buffer[count++] = snapPosition[i];
            }
        }
        return count;
    }

    /// <summary>판이 아직 시작 캠프를 떠나기 전인지. 판을 다시 시작했을 때 투표·추방을 처음으로 되돌리는 기준이다.</summary>
    public bool IsRunAtStart => individualRegionMovement ? runStartTime < 0f : TargetWaypoint == 0;

    // ---------------------------------------------------------------- 연결

    private void IndividualSubscribe()
    {
        RegionPassage.LocalRegionEntered += HandleLocalRegionEntered;
    }

    private void IndividualUnsubscribe()
    {
        RegionPassage.LocalRegionEntered -= HandleLocalRegionEntered;
    }

    // 판을 처음으로 되돌릴 때 (ResetToStart가 부른다)
    private void IndividualResetState()
    {
        localRegionProgress = 0;
        highestRegionRolled = 0;
        snapCount = 0;
        reconnectBook.Clear(); // 새 판: 지난 판의 진행으로 새 판 지역에 서면 안 된다
        if (!individualRegionMovement)
        {
            return;
        }
        int regions = RegionCount;
        // 지역 수가 같으면 문 상태만 비우고, 처음이거나 바뀌었으면 새로 만든다 (판을 다시 시작할 때만 불려서 가볍다)
        if (gateTracker == null || waitingAtGate == null || waitingAtGate.Length != Mathf.Max(regions, 2))
        {
            gateTracker = new RegionGateTracker(regions, gateAutoUnlockSeconds);
            waitingAtGate = new int[Mathf.Max(regions, 2)];
        }
        else
        {
            gateTracker.ResetAll();
        }
        for (int i = 0; i < channels.Count; i++)
        {
            if (channels[i] != null)
            {
                channels[i].ServerRegionProgress = 0;
            }
        }
        TargetWaypoint = Mathf.Min(1, Mathf.Max(0, WaypointCount - 1));
        RegisterAllDeliveryCamps();
    }

    // 유물 배달·물건 팔기는 시작 캠프를 뺀 모든 캠프와 탈출구에서 받는다 (사람마다 있는 지역이 달라서).
    // 판을 다시 시작할 때만 불려서 배열을 새로 만들어도 괜찮다.
    private void RegisterAllDeliveryCamps()
    {
        if (rewards == null || WaypointCount < 2)
        {
            return;
        }
        int count = WaypointCount - 1;
        Transform[] centers = new Transform[count];
        float[] radii = new float[count];
        for (int i = 0; i < count; i++)
        {
            centers[i] = waypoints[i + 1].transform;
            radii[i] = waypoints[i + 1].GatherRadius;
        }
        rewards.SetAllCamps(centers, radii);
    }

    // 지금 분위기로 맞출 지역 번호 (유령이 다시 살아날 때)
    private int IndividualLookRegion()
    {
        return individualRegionMovement ? localRegionProgress : Mathf.Max(0, appliedDepartures - 1);
    }

    // ---------------------------------------------------------------- 내 진행

    // 이 PC의 내가 통로를 지나 지역에 들어갔다 (RegionPassage가 알린다). 진행은 올라가기만 한다.
    private void HandleLocalRegionEntered(int region)
    {
        if (!individualRegionMovement || region <= localRegionProgress || region >= RegionCount)
        {
            return;
        }
        localRegionProgress = region;

        // 이제 향할 곳은 내 지역 다음 캠프(마지막은 탈출구). 길잡이 화살표와 안내가 이 값을 따른다.
        TargetWaypoint = Mathf.Min(localRegionProgress + 1, WaypointCount - 1);
        // 쓰러지면 내가 들어온 지역 입구에서 일어난다
        if (localHealth != null)
        {
            localHealth.SetRespawnPoint(waypoints[localRegionProgress].RespawnPoint);
        }
        SetRewardCamp(TargetWaypoint);

        if (IsClientMode)
        {
            if (localChannel != null)
            {
                localChannel.ReportRegionEntered(region);
            }
        }
        else
        {
            nextCheckTime = 0f; // 방장·혼자: 다음 프레임에 바로 문을 다시 따져 본다
        }
        RefreshRegionActivation();
        StateChanged?.Invoke();
    }

    /// <summary>방장 PC: 참가자가 "지역 N에 들어갔다"고 알렸다. 올라가는 값만 받는다 (지역을 잘못 알려 문을 일찍 열 수 없게).</summary>
    public void ServerSetRegionProgress(RunNetworkChannel channel, int region)
    {
        if (!individualRegionMovement || IsClientMode || channel == null)
        {
            return;
        }
        // 한 걸음에 한 지역씩만 올라갈 수 있다 (통로를 차례로 지나므로). 엉뚱한 값은 버린다.
        if (region <= channel.ServerRegionProgress || region > channel.ServerRegionProgress + 1 || region >= RegionCount)
        {
            return;
        }
        channel.ServerRegionProgress = region;
        nextCheckTime = 0f;
        RememberProgress(channel, region);
    }

    // ---------------------------------------------------------------- 다시 들어온 대원 (방장 PC)

    private void RememberProgress(RunNetworkChannel channel, int region)
    {
        if (launcher != null && launcher.TryGetPlayerKey(channel.OwnerClientId, out string key))
        {
            reconnectBook.Remember(key, region);
        }
    }

    // 대원이 나갈 때: 마지막 진행을 적어 둔다 (다시 들어오면 되찾는다)
    private void IndividualRememberOnLeave(RunNetworkChannel channel)
    {
        if (individualRegionMovement && !IsClientMode && channel != null && !channel.IsLocalOwner)
        {
            RememberProgress(channel, channel.ServerRegionProgress);
        }
    }

    // 대원이 들어와 지금 상태를 달라고 할 때: 전에 있던 사람이면 마지막 지역을 되찾아 주고 그 입구로 보낸다.
    // 같은 열쇠가 이미 접속 중이면(같은 PC 창 여러 개 시험) 되찾지 않는다: 다른 사람의 진행을 가로채면 안 된다.
    private void IndividualRestoreOnJoin(RunNetworkChannel channel)
    {
        if (!individualRegionMovement || IsClientMode || launcher == null || channel.IsLocalOwner
            || !launcher.TryGetPlayerKey(channel.OwnerClientId, out string key))
        {
            return;
        }
        for (int i = 0; i < channels.Count; i++)
        {
            RunNetworkChannel other = channels[i];
            if (other != null && other != channel && launcher.TryGetPlayerKey(other.OwnerClientId, out string otherKey) && otherKey == key)
            {
                return; // 같은 열쇠의 다른 대원이 접속 중이다
            }
        }
        if (reconnectBook.TryRecall(key, out int region) && region > 0 && region < RegionCount)
        {
            channel.ServerRegionProgress = region;
            channel.RestoreRegionToOwner(region);
            nextCheckTime = 0f;
        }
    }

    /// <summary>참가자 PC: 방장이 "넌 전에 지역 N까지 갔다"고 알렸다. 그 지역 입구로 옮겨 진행을 되찾는다.</summary>
    public void ClientRestoreRegion(int region)
    {
        if (!individualRegionMovement || region <= localRegionProgress || region >= RegionCount)
        {
            return;
        }
        // 문이 열린 상태는 방장이 먼저 보낸 상태로 이미 맞춰졌다 (열린 문 개수 >= 지역 번호)
        ApplyGateOpenings(region);
        localRegionProgress = region;
        TargetWaypoint = Mathf.Min(localRegionProgress + 1, WaypointCount - 1);
        if (localHealth != null)
        {
            localHealth.SetRespawnPoint(waypoints[localRegionProgress].RespawnPoint);
        }
        SetRewardCamp(TargetWaypoint);
        RefreshRegionActivation(); // 옮기기 전에 그 지역을 켠다
        if (localPlayer != null)
        {
            localPlayer.TeleportTo(waypoints[localRegionProgress].RespawnPoint.position);
        }
        ApplyRegionLook(localRegionProgress);
        StateChanged?.Invoke();
    }

    // ---------------------------------------------------------------- 판정 (혼자 하기·방장)

    // 0.25초마다 (RunDirector.Update가 부른다). 문 열기, 새 지역 환각, 지역 켜고 끄기, 탈출을 정한다.
    private void IndividualTick()
    {
        if (gateTracker == null || WaypointCount < 2)
        {
            return;
        }
        SnapshotPlayers();
        bool changed = false;

        // 시작 캠프를 처음 떠나는 순간부터 판 시간을 잰다
        if (runStartTime < 0f && AnyCountedOutside(waypoints[0]))
        {
            runStartTime = Time.time;
            changed = true;
        }

        // 문 앞에서 기다리는 사람 세기: 문 g는 캠프 g 앞에 선 산 대원 수
        System.Array.Clear(waitingAtGate, 0, waitingAtGate.Length);
        for (int gate = 1; gate < waitingAtGate.Length && gate < WaypointCount - 1; gate++)
        {
            waitingAtGate[gate] = CountCountedInside(waypoints[gate]);
        }

        int slowest = RegionGateTracker.SlowestProgress(snapProgress, snapCounted, snapCount);
        int newlyOpened = gateTracker.Tick(Time.time, slowest, waitingAtGate);
        if (newlyOpened > 0)
        {
            ApplyGateOpenings(gateTracker.OpenedGateCount);
            changed = true;
        }

        RollHallucinationForNewRegions();
        RefreshRegionActivation();

        if (Phase == RunPhase.Exploring)
        {
            int alive = CountCounted();
            int atExit = CountCountedInside(waypoints[WaypointCount - 1]);
            if (gateTracker.TickExit(Time.time, atExit, alive) != ExitDecision.None)
            {
                Phase = RunPhase.Finished;
                runEndTime = Time.time;
                if (rewards != null)
                {
                    rewards.EndRun(); // 모두의 돈과 기여도를 처음 공개 (결과 화면)
                }
                changed = true;
            }
        }

        if (changed)
        {
            BroadcastState();
            StateChanged?.Invoke();
        }
    }

    // 모든 대원의 진행·위치·"느린 사람 계산에 넣는지"를 한 번에 모은다 (이 PC의 나 + 방 안 다른 사람).
    private void SnapshotPlayers()
    {
        snapCount = 0;
        if (localPlayer != null)
        {
            bool alive = localHealth == null || !localHealth.IsDead;
            bool exiled = exileVote != null && exileVote.IsLocalExiled;
            AddSnapshot(localRegionProgress, alive && !exiled, localPlayer.transform.position);
        }
        // for문: List를 foreach로 돌면 버전에 따라 메모리를 만들 수 있어 번호로 돈다.
        for (int i = 0; i < channels.Count && snapCount < MaxTrackedPlayers; i++)
        {
            RunNetworkChannel channel = channels[i];
            if (channel == null || channel.IsLocalOwner)
            {
                continue; // 내 대원은 위에서 이미 모았다
            }
            bool exiled = exileVote != null && exileVote.IsClientExiled(channel.OwnerClientId);
            AddSnapshot(channel.ServerRegionProgress, !channel.IsDowned && !exiled, channel.transform.position);
        }
    }

    private void AddSnapshot(int progress, bool counted, Vector3 position)
    {
        snapProgress[snapCount] = progress;
        snapCounted[snapCount] = counted;
        snapPosition[snapCount] = position;
        snapCount++;
    }

    private int CountCounted()
    {
        int count = 0;
        for (int i = 0; i < snapCount; i++)
        {
            if (snapCounted[i])
            {
                count++;
            }
        }
        return count;
    }

    private int CountCountedInside(RunWaypoint waypoint)
    {
        int count = 0;
        for (int i = 0; i < snapCount; i++)
        {
            if (snapCounted[i] && waypoint.Contains(snapPosition[i]))
            {
                count++;
            }
        }
        return count;
    }

    private bool AnyCountedOutside(RunWaypoint waypoint)
    {
        for (int i = 0; i < snapCount; i++)
        {
            if (snapCounted[i] && !waypoint.Contains(snapPosition[i]))
            {
                return true;
            }
        }
        return false;
    }

    // 환각은 사람마다 "자기가 있는 지역" 기준으로 정한다 (HallucinationAuthority.SetPlayerRegion).
    // 같은 지역의 씨앗은 처음 들어간 사람이 정하고 나머지도 같이 쓴다. 지역을 바꾼 사람의 몫만 다시 정하고 남의 몫은 그대로다.
    // 유물 길잡이(보상)만 전체가 하나라서 가장 앞선 지역이 바뀔 때 한 번 새로 시작한다.
    private void RollHallucinationForNewRegions()
    {
        if (hallucination != null)
        {
            hallucination.SetPlayerRegion(HallucinationAuthority.LocalPlayerKey, localRegionProgress);
            for (int i = 0; i < channels.Count; i++)
            {
                RunNetworkChannel channel = channels[i];
                if (channel != null && !channel.IsLocalOwner)
                {
                    hallucination.SetPlayerRegion(channel.OwnerClientId, channel.ServerRegionProgress);
                }
            }
        }

        int furthest = 0;
        for (int i = 0; i < snapCount; i++)
        {
            if (snapProgress[i] > furthest)
            {
                furthest = snapProgress[i];
            }
        }
        while (highestRegionRolled < furthest)
        {
            highestRegionRolled++;
            if (rewards != null)
            {
                rewards.ServerBeginRegion(); // 지난 야영지에서 바친 유물이 이 지역의 길잡이를 밝힌다
            }
        }
    }

    // ---------------------------------------------------------------- 적용 (모든 PC)

    // 캠프 문을 count번째까지 연다 (이미 연 문은 건너뛴다). 문 g는 캠프 g의 앞 문이다.
    private void ApplyGateOpenings(int count)
    {
        while (appliedDepartures < count && appliedDepartures < WaypointCount - 1)
        {
            appliedDepartures++;
            waypoints[appliedDepartures].Depart();
        }
        RefreshRegionActivation();
    }

    // 이 PC에서 켜 둘 지역을 정한다. 지역은 한 씬에 모두 있어서, 켠 지역만 그려지고 돌아간다 (CLAUDE.md 1번).
    //   내가 있는 지역 + 문이 열려서 곧 들어갈 다음 지역은 켠다.
    //   방장·혼자 PC는 거기에 더해 "다른 대원이 있는 지역"도 켠다 (그 사람의 함정·보물을 계속 돌려야 하니까).
    private void RefreshRegionActivation()
    {
        int regions = RegionCount;
        for (int region = 0; region < regions; region++)
        {
            bool needed = region == localRegionProgress
                || (region == localRegionProgress + 1 && region <= appliedDepartures);
            if (!needed && !IsClientMode && gateTracker != null)
            {
                needed = gateTracker.IsRegionNeeded(region, snapProgress, snapCount);
            }
            SetRegionActive(region, needed);
        }
    }

    // 참가자 PC: 방장이 보낸 "열린 문 개수"를 맞춘다 (ClientApplyState가 개인 이동일 때 부른다).
    private void IndividualApplyState(int openedGates, RunPhase phase, float countdownRemaining, float elapsed, bool firstState)
    {
        if (Phase == RunPhase.Failed && phase != RunPhase.Failed)
        {
            // 방장이 원정 실패 뒤 처음부터 다시 시작했다: 이 PC도 맵을 되돌리고 나를 살려 낸다.
            ResetToStart(true);
            ResetWorldForRestart();
        }
        ApplyGateOpenings(Mathf.Clamp(openedGates, 0, WaypointCount - 1));
        Phase = phase;
        CountdownEndTime = Time.time + countdownRemaining;
        if (elapsed > 0f)
        {
            runStartTime = Time.time - elapsed; // 걸린 시간은 방장 값을 기준으로 이 PC 시계에 맞춘다
        }
        if (Phase == RunPhase.Finished && runEndTime < 0f)
        {
            runEndTime = Time.time;
        }
        // 늦게 들어온 사람은 시작 캠프에서 시작한다 (ResetToStart가 이미 옮겼다). 따로 옮기지 않는다.
        StateChanged?.Invoke();
    }
}
