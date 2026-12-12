// =============================================================================
// CoopCarryDirector.cs
// 역할: 맵의 협동 석상(CoopStatue)들을 관리한다.
//       - 방장 PC(혼자 하기 포함): 누가 잡았는지, 들렸는지, 내려놓는 자리에 도착했는지 판정하고, 보상을 나눠 주고, 모두에게 결과를 알린다.
//       - 참가자 PC: 판정하지 않는다. 부탁(잡기/놓기)만 보내고, 방장이 보낸 상태를 화면에 맞춘다.
//       - 모든 PC: 방 인원이 2명 이상일 때만 석상이 생기게 한다 (혼자 하기에서는 협동 전용 물건이 없다).
// 붙이는 곳: 원정 맵 씬의 CoopCarryDirector 오브젝트 (원정 맵 빌더가 만든다). 씬에 하나.
//
// 네트워크 메시지는 FenceNetworkChannel(각 대원 프리팹에 이미 붙어 있음)이 맡는다 (프리팹을 새로 고치지 않으려고 같은 통로를 쓴다).
// 숨은 정보는 없다: 석상 상태는 모두가 보는 정보다. 돈은 방장 PC의 서버 장부(RewardAuthority)에만 더한다 (CLAUDE.md 7번).
// 성능: 인원·거리 확인은 0.25~0.5초마다 한 번. 석상 수는 한두 개라 배열을 그대로 돈다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class CoopCarryDirector : MonoBehaviour
{
    [Header("연결 (원정 맵 빌더가 채운다)")]
    [SerializeField, Tooltip("맵의 협동 석상들. 순서 번호가 네트워크에서 쓰는 석상 번호다 (모든 PC가 같은 씬이라 순서가 같다)")]
    private CoopStatue[] statues;

    [SerializeField, Tooltip("판 진행. 방 인원(석상을 켤지)을 읽는다")]
    private RunDirector run;

    [SerializeField, Tooltip("보상 서버 역할. 도착하면 두 사람 주머니에 골드를 더한다 (방장 PC만)")]
    private RewardAuthority rewards;

    [SerializeField, Tooltip("석상을 내려놓는 자리 가운데 (맵 빌더가 만든 표시). 이 안에서 놓으면 도착")]
    private Transform deliveryCenter;

    [Header("규칙")]
    [SerializeField, Min(1), Tooltip("도착했을 때 받는 골드 총액. 둘이 나눈다. 우상 조각(35골드)보다 훨씬 크게: 둘이 힘을 합친 값어치")]
    private int rewardGold = 160;

    [SerializeField, Min(0), Tooltip("도착했을 때 두 사람 각자에게 더하는 기여도 점수")]
    private int contributionPoints = 3;

    [SerializeField, Min(1f), Tooltip("두 사람이 이 거리(미터)보다 멀어지면 석상을 떨어뜨린다. 들것 길이(약 2.8m)보다 조금 길게")]
    private float maxApart = 5f;

    [SerializeField, Min(1f), Tooltip("내려놓는 자리 반지름 (미터)")]
    private float deliveryRadius = 3.5f;

    [SerializeField, Tooltip("방 인원·거리를 확인하는 간격 (초)")]
    private float checkInterval = 0.25f;

    private NetworkSessionLauncher launcher;
    private CoopCarryState[] states;
    private bool[] firstOnB;
    private float nextCheck;
    private bool coopActive;
    private bool coopInitialized;

    // 방 안 대원들의 통로 (몸 위치를 읽고, 보내는 데 쓴다)
    private readonly List<FenceNetworkChannel> channels = new List<FenceNetworkChannel>(8);
    private FenceNetworkChannel localChannel;

    private bool IsClientMode => launcher != null
        && (launcher.State == NetworkSessionLauncher.SessionState.Client
            || launcher.State == NetworkSessionLauncher.SessionState.Connecting);

    /// <summary>이 PC 주인의 접속 번호 (혼자 하기는 0)</summary>
    public ulong LocalClientId =>
        Unity.Netcode.NetworkManager.Singleton != null ? Unity.Netcode.NetworkManager.Singleton.LocalClientId : 0;

    public int RewardGold => rewardGold;

    private void Awake()
    {
        launcher = FindAnyObjectByType<NetworkSessionLauncher>();
        states = new CoopCarryState[statues.Length];
        firstOnB = new bool[statues.Length];
        for (int i = 0; i < statues.Length; i++)
        {
            states[i] = new CoopCarryState();
            statues[i].Setup(this, i);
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

    // 남의 방에 들어가면 석상을 처음 자리로 돌리고 방장이 보내 줄 상태를 기다린다
    private void HandleSessionStateChanged(NetworkSessionLauncher.SessionState state)
    {
        if (state == NetworkSessionLauncher.SessionState.Client)
        {
            for (int i = 0; i < statues.Length; i++)
            {
                states[i].Reset();
                statues[i].ResetToStart();
            }
        }
    }

    private void Update()
    {
        if (Time.time < nextCheck)
        {
            return;
        }
        nextCheck = Time.time + checkInterval;

        // 방 인원이 2명 이상일 때만 석상이 있다
        bool active = run != null && run.PlayersTotal >= 2;
        if (!coopInitialized || active != coopActive)
        {
            coopActive = active;
            coopInitialized = true;
            for (int i = 0; i < statues.Length; i++)
            {
                if (!active)
                {
                    // 인원이 줄어 혼자가 되면 석상을 처음 자리로 돌려 놓고 끈다
                    states[i].Reset();
                    statues[i].ResetToStart();
                }
                statues[i].RefreshCoopAvailability(active);
            }
        }

        if (IsClientMode || !coopActive)
        {
            return;
        }
        // 방장 PC: 들려 있는 석상의 두 사람이 너무 멀어졌으면 떨어뜨린다
        for (int i = 0; i < statues.Length; i++)
        {
            if (states[i].ShouldDrop(statues[i].GetHolderDistance(), maxApart))
            {
                ServerRelease(i, states[i].Holders[0], false);
            }
        }
    }

    // =====================================================================================
    // 이 PC의 석상이 부르는 함수 (부탁)
    // =====================================================================================

    public void RequestGrab(int statueId, bool sideIsB)
    {
        if (IsClientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestCoopGrab(statueId, sideIsB);
            }
            return;
        }
        ServerGrab(statueId, LocalClientId, sideIsB);
    }

    public void RequestRelease(int statueId, bool tryDeliver)
    {
        if (IsClientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestCoopRelease(statueId, tryDeliver);
            }
            return;
        }
        ServerRelease(statueId, LocalClientId, tryDeliver);
    }

    /// <summary>내려놓는 자리 안인지 (석상도 화면 안내도 같은 판정을 쓴다)</summary>
    public bool IsInsideDeliveryZone(Vector3 position)
    {
        if (deliveryCenter == null)
        {
            return false;
        }
        Vector3 offset = position - deliveryCenter.position;
        offset.y = 0f;
        return offset.sqrMagnitude <= deliveryRadius * deliveryRadius;
    }

    /// <summary>
    /// 접속 번호로 그 사람의 몸 (석상이 따라갈 위치). 이 PC 주인이면 내 플레이어, 남이면 그 사람의 네트워크 대원.
    /// 매 프레임 불리므로 목록을 돌기만 하고 새로 만들거나 찾지 않는다 (채널은 사람이 들어올 때 한 번 등록된다).
    /// </summary>
    public Transform GetBody(ulong clientId, PlayerInteractor localPlayer)
    {
        if (clientId == LocalClientId && localPlayer != null)
        {
            return localPlayer.transform;
        }
        for (int i = 0; i < channels.Count; i++)
        {
            if (channels[i] != null && channels[i].OwnerClientId == clientId)
            {
                return channels[i].transform;
            }
        }
        return null;
    }

    // =====================================================================================
    // 방장 PC (혼자 하기 포함): 판정
    // =====================================================================================

    public void ServerGrab(int statueId, ulong byClient, bool sideIsB)
    {
        if (IsClientMode || !IsValid(statueId) || !coopActive)
        {
            return;
        }
        CoopCarryState state = states[statueId];
        if (state.HolderCount == 0)
        {
            firstOnB[statueId] = sideIsB; // 첫 사람이 잡은 쪽 끝. 둘째는 반대쪽
        }
        state.TryGrab(byClient);
        Broadcast(statueId, null); // 거절됐어도 현재 상태를 다시 보내 요청한 사람의 화면을 바로잡는다
    }

    public void ServerRelease(int statueId, ulong byClient, bool tryDeliver)
    {
        if (IsClientMode || !IsValid(statueId))
        {
            return;
        }
        CoopCarryState state = states[statueId];
        if (!state.IsHolding(byClient))
        {
            return;
        }

        if (tryDeliver && state.IsLifted && IsInsideDeliveryZone(statues[statueId].transform.position))
        {
            // 도착: 두 사람에게 골드를 나눠 주고 기여도를 더한다 (장부는 방장 PC에만 있다)
            List<ulong> holders = new List<ulong>(state.Holders);
            if (state.TryDeliver())
            {
                for (int i = 0; i < holders.Count; i++)
                {
                    int share = CoopCarryState.GetShare(rewardGold, holders.Count, i);
                    if (rewards != null)
                    {
                        rewards.ServerAddToPocket(holders[i], share);
                        rewards.ServerAddContribution(holders[i], contributionPoints);
                    }
                }
                Broadcast(statueId, holders);
                return;
            }
        }
        state.Release(byClient, out bool _);
        Broadcast(statueId, null);
    }

    /// <summary>방장 PC: 참가자가 나갔다. 그 사람이 잡고 있던 석상은 그 자리에 내려놓는다.</summary>
    public void ServerHandlePlayerLeft(ulong clientId)
    {
        for (int i = 0; i < states.Length; i++)
        {
            if (states[i].IsHolding(clientId))
            {
                states[i].Release(clientId, out bool _);
                Broadcast(i, null);
            }
        }
    }

    /// <summary>방장 PC: 늦게 들어온 사람에게 석상 상태를 모두 보낸다.</summary>
    public void ServerSendSnapshotTo(FenceNetworkChannel channel)
    {
        if (IsClientMode)
        {
            return;
        }
        for (int i = 0; i < states.Length; i++)
        {
            BuildMessage(i, out byte code, out ulong first, out ulong second, out Vector3 position, out float yaw);
            channel.SendCoopStateToOwner(i, code, first, second, firstOnB[i], position, yaw);
        }
    }

    // 현재 상태를 만들어 모두에게 알리고(참가자) 내 화면에도 적용한다.
    // deliveredHolders: 도착 때만. 받은 몫을 각자 화면에 알리려고 (없으면 null)
    private void Broadcast(int statueId, List<ulong> deliveredHolders)
    {
        BuildMessage(statueId, out byte code, out ulong first, out ulong second, out Vector3 position, out float yaw);
        if (localChannel != null)
        {
            localChannel.BroadcastCoopState(statueId, code, first, second, firstOnB[statueId], position, yaw);
        }
        ApplyToStatue(statueId, code, first, second, firstOnB[statueId], position, yaw, deliveredHolders != null ? deliveredHolders.ToArray() : null);
    }

    private void BuildMessage(int statueId, out byte code, out ulong first, out ulong second, out Vector3 position, out float yaw)
    {
        CoopCarryState state = states[statueId];
        IReadOnlyList<ulong> holders = state.Holders;
        first = holders.Count > 0 ? holders[0] : 0UL;
        second = holders.Count > 1 ? holders[1] : 0UL;
        if (state.IsDelivered)
        {
            code = CoopStatue.StateDelivered;
        }
        else if (state.IsLifted)
        {
            code = CoopStatue.StateLifted;
        }
        else
        {
            code = state.HolderCount == 1 ? CoopStatue.StateWaiting : CoopStatue.StateResting;
        }
        position = statues[statueId].transform.position;
        yaw = statues[statueId].transform.eulerAngles.y;
        // 내려앉거나 도착하는 순간에는 땅 위 자리를 계산해서 보낸다 (들려 있던 높이가 아니라)
        if (code == CoopStatue.StateResting || code == CoopStatue.StateDelivered)
        {
            statues[statueId].GetDropPose(out position, out yaw);
        }
    }

    // =====================================================================================
    // 모든 PC: 결과 적용
    // =====================================================================================

    /// <summary>참가자 PC: 방장이 보낸 석상 상태를 받았다.</summary>
    public void ClientApplyState(int statueId, byte code, ulong first, ulong second, bool firstOnBSide, Vector3 position, float yaw)
    {
        if (!IsValid(statueId))
        {
            return;
        }
        firstOnB[statueId] = firstOnBSide;
        ApplyToStatue(statueId, code, first, second, firstOnBSide, position, yaw, code == CoopStatue.StateDelivered ? new[] { first, second } : null);
    }

    // 도착이면 이 PC 주인이 받은 몫을 계산해서 같이 넘긴다 (화면 안내용)
    private void ApplyToStatue(int statueId, byte code, ulong first, ulong second, bool firstOnBSide, Vector3 position, float yaw, ulong[] deliveredHolders)
    {
        int localShare = 0;
        if (deliveredHolders != null)
        {
            for (int i = 0; i < deliveredHolders.Length; i++)
            {
                if (deliveredHolders[i] == LocalClientId)
                {
                    localShare = CoopCarryState.GetShare(rewardGold, deliveredHolders.Length, i);
                }
            }
        }
        statues[statueId].ApplyState(code, first, second, firstOnBSide, position, yaw, localShare);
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

    private bool IsValid(int statueId)
    {
        return statueId >= 0 && statueId < statues.Length;
    }
}
