// =============================================================================
// FenceDirector.cs
// 역할: 맵의 모든 울타리 기믹(매듭, 무거운, 썩은 울타리)을 관리한다.
//       - 혼자 하기·방장 PC: "열어도 되는지", "두 사람이 같이 들고 있는지"를 판정한다.
//         썩은 울타리를 부수면 부서진 자리 땅에 나무 조각(WoodPiecePickup)이 떨어지고 E로 줍는다.
//         (바로 가방에 넣는 LocalWoodGranted는 woodPerBrokenFence가 0보다 클 때만 쓴다. 지금은 받는 쪽이 없어 0)
//       - 참가자 PC: 판정하지 않는다. 부탁만 보내고, 방장이 보낸 "열렸다 / 나무 조각 n개"를 화면에 맞춘다.
//       - 모든 PC: 방 인원이 2명 이상인지 보고 협동 울타리(HeavyFence)를 생기게 하거나 없앤다.
// 붙이는 곳: 원정 맵 씬의 FenceDirector 오브젝트 (원정 맵 빌더가 만든다). 씬에 하나.
//
// 네트워크로 주고받는 일은 FenceNetworkChannel(각 대원 프리팹에 붙음)이 맡는다.
// 숨은 정보는 없다: 울타리가 열렸는지는 모두가 보는 정보다.
// 나무 조각은 가방(PlayerInventory, 아이템 창 작업)에 들어가고, 캠프 모닥불이 자동으로 태운다 (그쪽 작업이 맡는다).
// 비용: 인원 확인은 0.5초마다 한 번. 울타리 수는 열 개 안팎이라 배열을 그대로 돈다.
// =============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

public class FenceDirector : MonoBehaviour
{
    [Header("연결 (원정 맵 빌더가 채운다)")]
    [SerializeField, Tooltip("맵의 모든 울타리 기믹. 순서 번호가 네트워크에서 쓰는 울타리 번호다 (모든 PC가 같은 씬이라 순서가 같다)")]
    private FenceGimmick[] fences;

    [SerializeField, Tooltip("판 진행. 방 인원(협동 울타리를 켤지)과 지금 목표 캠프를 읽는다")]
    private RunDirector run;

    [Header("나무 조각")]
    [SerializeField, Tooltip("썩은 울타리를 부순 사람 가방에 바로 넣는 나무 조각 수. 기본 0: 조각은 부서진 자리 땅에 떨어지고(WoodPiecePickup) E로 줍는다. " +
        "(예전 2는 받는 쪽 연결이 없어 아무것도 안 들어왔다 — 테스트 지적)")]
    private int woodPerBrokenFence = 0;

    [SerializeField, Tooltip("방 인원을 다시 확인하는 간격 (초)")]
    private float coopCheckInterval = 0.5f;

    /// <summary>
    /// 이 PC 주인이 울타리를 부숴 나무 조각을 얻었을 때 (개수). 가방(PlayerInventory)이 듣고 넣는다.
    /// event: 듣는 쪽이 +=로 등록하면, 일이 생길 때 등록한 함수가 모두 불린다.
    /// </summary>
    public event Action<int> LocalWoodGranted;

    private NetworkSessionLauncher launcher;
    private float nextCoopCheck;
    private bool coopActive;
    private bool coopInitialized;

    // ---- 혼자 하기·방장 PC만 쓰는 값 ----
    private List<ulong>[] heavyHolders; // 울타리마다 지금 들고 있는 사람들
    // 방 안 대원들의 통로 (참가자 위치 확인, 한 사람에게 보내기)
    private readonly List<FenceNetworkChannel> channels = new List<FenceNetworkChannel>(8);
    private FenceNetworkChannel localChannel;

    private bool IsClientMode => launcher != null
        && (launcher.State == NetworkSessionLauncher.SessionState.Client
            || launcher.State == NetworkSessionLauncher.SessionState.Connecting);

    private static ulong LocalClientId =>
        Unity.Netcode.NetworkManager.Singleton != null ? Unity.Netcode.NetworkManager.Singleton.LocalClientId : 0;

    private void Awake()
    {
        launcher = FindAnyObjectByType<NetworkSessionLauncher>();
        heavyHolders = new List<ulong>[fences.Length];
        for (int i = 0; i < fences.Length; i++)
        {
            fences[i].Setup(this, i);
            heavyHolders[i] = new List<ulong>(2);
        }
    }

    private void OnEnable()
    {
        if (launcher != null)
        {
            launcher.StateChanged += HandleSessionStateChanged;
        }
    }

    private void OnDisable()
    {
        if (launcher != null)
        {
            launcher.StateChanged -= HandleSessionStateChanged;
        }
    }

    // 남의 방에 들어가면 울타리를 모두 닫고 방장이 보내 줄 상태를 기다린다 (판 진행과 같은 규칙: RunDirector).
    private void HandleSessionStateChanged(NetworkSessionLauncher.SessionState state)
    {
        if (state == NetworkSessionLauncher.SessionState.Client)
        {
            ResetAll();
        }
    }

    /// <summary>
    /// 판을 처음부터 다시 할 때(원정 실패 뒤 다시 시작 등) 판 진행(RunDirector)이 부른다.
    /// 연 울타리·푼 매듭·부순 널빤지를 모두 처음 모양으로 되돌린다.
    /// (예전에는 남의 방에 들어갈 때만 되돌려서, 혼자 다시 시작하면 울타리가 사라진 채였다 — 테스트 지적)
    /// </summary>
    public void ResetForNewRun()
    {
        ResetAll();
    }

    private void ResetAll()
    {
        for (int i = 0; i < fences.Length; i++)
        {
            fences[i].ApplyReset();
            heavyHolders[i].Clear();
        }
        coopInitialized = false; // 다음 확인 때 협동 울타리 모양을 다시 맞춘다
    }

    private void Update()
    {
        if (Time.time < nextCoopCheck)
        {
            return;
        }
        nextCoopCheck = Time.time + coopCheckInterval;
        // 방 인원은 판 진행이 센다 (참가자 PC는 방장이 보낸 값). 2명 이상이면 협동 울타리가 생긴다.
        bool active = run != null && run.PlayersTotal >= 2;
        if (active == coopActive && coopInitialized)
        {
            return;
        }
        coopActive = active;
        coopInitialized = true;
        for (int i = 0; i < fences.Length; i++)
        {
            fences[i].RefreshCoopAvailability(active);
        }
    }

    // =====================================================================================
    // 이 PC의 울타리가 부르는 함수 (부탁)
    // =====================================================================================

    /// <summary>매듭을 다 풀었다 / 다 부쉈다: 열어 달라고 부탁한다.</summary>
    public void RequestOpen(int fenceId)
    {
        if (IsClientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestOpen(fenceId);
            }
            return;
        }
        ServerOpen(fenceId, LocalClientId);
    }

    /// <summary>무거운 울타리를 들기 시작했다(true) / 놓았다(false).</summary>
    public void RequestHeavyHold(int fenceId, bool holding)
    {
        if (IsClientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestHeavyHold(fenceId, holding);
            }
            return;
        }
        ServerHeavyHold(fenceId, LocalClientId, holding);
    }

    // =====================================================================================
    // 혼자 하기·방장 PC: 판정
    // =====================================================================================

    /// <summary>여럿이 하는 중인지 (판 진행이 센 인원 2명 이상). 캠프 출구 매듭이 "저절로 풀릴지"를 볼 때 쓴다.</summary>
    public bool IsCrewPlay => run != null && run.PlayersTotal >= 2;

    /// <summary>
    /// 판 진행이 출발시켰을 때 캠프 출구 매듭을 연다 (여럿이 모두 출발 준비를 마쳤을 때).
    /// 방장·혼자 PC에서만 열고 모두에게 알린다. 참가자 PC에서는 아무 일도 안 한다 (방장 알림을 기다린다).
    /// </summary>
    public void ServerOpenByRun(int fenceId)
    {
        ServerOpen(fenceId, LocalClientId);
    }

    public void ServerOpen(int fenceId, ulong byClient)
    {
        if (IsClientMode || fenceId < 0 || fenceId >= fences.Length || !fences[fenceId].ServerAllowsOpen)
        {
            return;
        }
        FenceGimmick fence = fences[fenceId];
        ApplyOpened(fenceId);
        if (localChannel != null)
        {
            localChannel.BroadcastOpened(fenceId);
        }
        if (fence.GivesWood && woodPerBrokenFence > 0)
        {
            SendWood(byClient, woodPerBrokenFence);
        }
    }

    public void ServerHeavyHold(int fenceId, ulong byClient, bool holding)
    {
        if (IsClientMode || fenceId < 0 || fenceId >= fences.Length || fences[fenceId].IsOpen || !coopActive)
        {
            return;
        }
        List<ulong> holders = heavyHolders[fenceId];
        if (holding)
        {
            if (!holders.Contains(byClient))
            {
                holders.Add(byClient);
            }
        }
        else
        {
            holders.Remove(byClient);
        }
        // 두 사람이 동시에 들고 있으면 들어 올려 연다
        if (holders.Count >= 2)
        {
            holders.Clear();
            ServerOpen(fenceId, byClient);
        }
    }

    // 부순 사람에게 나무 조각을 준다. 나면 바로, 참가자면 그 사람 통로로.
    private void SendWood(ulong clientId, int count)
    {
        if (clientId == LocalClientId)
        {
            LocalWoodGranted?.Invoke(count);
            return;
        }
        for (int i = 0; i < channels.Count; i++)
        {
            if (channels[i] != null && channels[i].OwnerClientId == clientId)
            {
                channels[i].SendWoodToOwner(count);
                return;
            }
        }
    }

    /// <summary>방장 PC: 늦게 들어온 사람에게 지금 열린 울타리 목록을 보낸다 (사람이 들어올 때 한 번).</summary>
    public void ServerSendSnapshotTo(FenceNetworkChannel channel)
    {
        if (IsClientMode)
        {
            return;
        }
        List<int> opened = new List<int>();
        for (int i = 0; i < fences.Length; i++)
        {
            if (fences[i].IsOpen)
            {
                opened.Add(i);
            }
        }
        channel.SendSnapshotToOwner(opened.ToArray());
    }

    /// <summary>방장 PC: 참가자가 나갔다. 그 사람이 들고 있던 무거운 울타리를 놓은 것으로 친다.</summary>
    public void ServerHandlePlayerLeft(ulong clientId)
    {
        for (int i = 0; i < heavyHolders.Length; i++)
        {
            heavyHolders[i].Remove(clientId);
        }
    }

    // =====================================================================================
    // 모든 PC: 결과 적용
    // =====================================================================================

    public void ApplyOpened(int fenceId)
    {
        if (fenceId >= 0 && fenceId < fences.Length)
        {
            fences[fenceId].ApplyOpened();
        }
    }

    public void ClientReceiveWood(int count)
    {
        LocalWoodGranted?.Invoke(count);
    }

    public void ClientApplySnapshot(int[] openedIds)
    {
        for (int i = 0; i < openedIds.Length; i++)
        {
            ApplyOpened(openedIds[i]);
        }
    }

    // ---------------------------------------------------------------- 통로 등록

    public void RegisterChannel(FenceNetworkChannel channel)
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

    public void UnregisterChannel(FenceNetworkChannel channel)
    {
        channels.Remove(channel);
        if (localChannel == channel)
        {
            localChannel = null;
        }
        if (!IsClientMode && channel != null && !channel.IsLocalOwner)
        {
            ServerHandlePlayerLeft(channel.OwnerClientId);
        }
    }
}
