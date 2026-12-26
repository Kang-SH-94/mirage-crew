// =============================================================================
// ExileVoteNetworkChannel.cs
// 역할: 야영지 추방 투표를 네트워크로 주고받는 "한 사람 전용 통로".
//   참가자 → 방장: "투표를 열래요"(돌판), "이 사람에게 한 표 / 건너뛰기"
//   방장 → 모두: 투표 상태(열림, 남은 초, 몇 명 냈나), 결과(누가 쫓겨났나, 몇 표), 판 끝 추방 결과
//   방장 → 그 사람만: "투표를 못 열었다(이유)", "표를 받았다"
//   이 대원이 추방됐는지: NetworkVariable 하나 (방장만 바꾼다). 늦게 들어온 사람도 바로 알고, 표시 천도 이걸 보고 켠다.
// 붙이는 곳: 네트워크 대원 프리팹 NetworkCrewAvatar (NetworkSetupBuilder가 붙인다). 사람마다 하나.
//
// 판정은 하지 않는다. 판정은 방장 PC의 ExileVoteAuthority가 한다.
// 숨겨진 정보: 누가 누구를 찍었는지는 보내지 않는다. 모두에게 가는 것은 "몇 명이 냈는지"와 결과뿐이다.
// RPC: 다른 PC의 함수를 부르는 네트워크 메시지. 함수 이름은 꼭 Rpc로 끝나야 한다 (Netcode 규칙).
// =============================================================================
using Unity.Netcode;
using UnityEngine;

public class ExileVoteNetworkChannel : NetworkBehaviour
{
    // 이 대원이 추방됐는지. WritePermission.Server = 방장 PC만 바꿀 수 있다 (본인이 스스로 풀 수 없다).
    private readonly NetworkVariable<bool> exiled = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private ExileVoteAuthority authority;
    private ExileVoteTarget target;     // 같은 대원에 붙은 "이 대원에게 한 표" (남의 대원에서만 쓴다)
    private ExileMarkView mark;         // 같은 대원에 붙은 추방 표시 천
    private ExileVoteCountTag countTag; // 같은 대원 머리 위의 받은 표 수 (남의 대원에서만 켜진다)
    private NetworkCrewAvatar avatar;

    public bool IsLocalOwner => IsSpawned && IsOwner;
    public ulong OwnerId => OwnerClientId;

    /// <summary>이 대원이 추방됐는지 (모든 PC에서 같은 값)</summary>
    public bool IsExiled => IsSpawned && exiled.Value;

    /// <summary>이 대원이 쓰러졌는지 (유령은 찍을 수 없다)</summary>
    public bool IsDowned => avatar != null && avatar.IsDowned;

    public override void OnNetworkSpawn()
    {
        // 이 대원에 붙은 것들을 한 번만 찾아 둔다 (대원이 생길 때 한 번이라 괜찮다).
        avatar = GetComponent<NetworkCrewAvatar>();
        target = GetComponent<ExileVoteTarget>();
        mark = GetComponentInChildren<ExileMarkView>(true);
        countTag = GetComponentInChildren<ExileVoteCountTag>(true);
        authority = FindAnyObjectByType<ExileVoteAuthority>(); // 원정 맵이 아닌 씬에는 없다
        exiled.OnValueChanged += HandleExiledChanged;
        ApplyExiled(exiled.Value);
        if (authority != null)
        {
            authority.RegisterChannel(this);
        }
        // 남의 대원이면 "이 대원에게 한 표"를 내 상호작용 후보에 넣는다. 내 대원은 나를 찍을 일이 없다.
        if (target != null)
        {
            target.Setup(this, authority, !IsOwner);
        }
        if (countTag != null)
        {
            countTag.Setup(authority, OwnerClientId, !IsOwner);
        }
        if (IsOwner && !IsServer)
        {
            RequestStateRpc(); // 늦게 들어왔으면 지금 투표 상태를 받는다
        }
    }

    public override void OnNetworkDespawn()
    {
        exiled.OnValueChanged -= HandleExiledChanged;
        if (authority != null)
        {
            authority.UnregisterChannel(this);
        }
    }

    private void HandleExiledChanged(bool before, bool now)
    {
        ApplyExiled(now);
    }

    private void ApplyExiled(bool now)
    {
        // 남의 대원이면 표시 천을 보여 준다. 내 대원은 화면에 안 보이는 대리인이라 표시가 필요 없다.
        if (mark != null)
        {
            mark.SetVisible(now && !IsOwner);
        }
        if (IsOwner && authority != null)
        {
            authority.SetLocalExiled(now);
        }
    }

    /// <summary>방장 PC: 이 대원의 추방 상태를 바꾼다 (모두에게 저절로 전해진다).</summary>
    public void ServerSetExiled(bool value)
    {
        if (IsServer)
        {
            exiled.Value = value;
        }
    }

    // ---------------------------------------------------------------- 참가자 → 방장

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void RequestStateRpc()
    {
        if (authority != null)
        {
            authority.ServerSendStateTo(this);
        }
    }

    /// <summary>참가자 PC: 돌판에서 투표를 열겠다고 방장에게 알린다.</summary>
    public void RequestOpen()
    {
        OpenRequestRpc();
    }

    // InvokePermission.Owner: 이 대원의 주인만 보낼 수 있다 (남인 척 못 한다). 위치는 방장이 아는 이 대원 위치로 잰다.
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void OpenRequestRpc()
    {
        if (authority != null)
        {
            authority.ServerHandleOpen(OwnerClientId, transform.position);
        }
    }

    /// <summary>참가자 PC: 표를 낸다. skip이면 건너뛰기, 아니면 targetClientId 대원에게.</summary>
    public void RequestCast(ulong targetClientId, bool skip)
    {
        CastRequestRpc(targetClientId, skip);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void CastRequestRpc(ulong targetClientId, bool skip)
    {
        if (authority != null)
        {
            authority.ServerHandleCast(OwnerClientId, targetClientId, skip);
        }
    }

    // ---------------------------------------------------------------- 방장 → 모두 (방장 자신의 통로에서 부른다)

    /// <summary>방장 PC: 투표 상태를 참가자 모두에게 알린다.</summary>
    public void BroadcastVoteState(bool open, float remaining, byte cast, byte voters, sbyte usedAtWaypoint)
    {
        VoteStateRpc(open, remaining, cast, voters, usedAtWaypoint);
    }

    [Rpc(SendTo.NotServer)]
    private void VoteStateRpc(bool open, float remaining, byte cast, byte voters, sbyte usedAtWaypoint)
    {
        if (authority != null)
        {
            authority.ClientReceiveState(open, remaining, cast, voters, usedAtWaypoint);
        }
    }

    /// <summary>방장 PC: 이 통로 주인(늦게 들어온 사람)에게만 지금 투표 상태를 보낸다.</summary>
    public void SendVoteStateToOwner(bool open, float remaining, byte cast, byte voters, sbyte usedAtWaypoint)
    {
        OwnerVoteStateRpc(open, remaining, cast, voters, usedAtWaypoint);
    }

    [Rpc(SendTo.Owner)]
    private void OwnerVoteStateRpc(bool open, float remaining, byte cast, byte voters, sbyte usedAtWaypoint)
    {
        if (authority != null)
        {
            authority.ClientReceiveState(open, remaining, cast, voters, usedAtWaypoint);
        }
    }

    /// <summary>방장 PC: 사람마다 받은 표 수(접속 번호, 표 수)와 건너뛰기 수를 참가자 모두에게 알린다. 누가 냈는지는 없다.</summary>
    public void BroadcastVoteCounts(ulong[] targetClientIds, byte[] counts, byte skipCount)
    {
        VoteCountsRpc(targetClientIds, counts, skipCount);
    }

    [Rpc(SendTo.NotServer)]
    private void VoteCountsRpc(ulong[] targetClientIds, byte[] counts, byte skipCount)
    {
        if (authority != null)
        {
            authority.ClientReceiveCounts(targetClientIds, counts, skipCount);
        }
    }

    /// <summary>방장 PC: 투표 결과를 참가자 모두에게 알린다. exiledSlot = 결과 화면의 대원 번호 - 1 (없으면 -1).</summary>
    public void BroadcastVoteResult(sbyte exiledSlot, byte topVotes, byte votesNeeded)
    {
        VoteResultRpc(exiledSlot, topVotes, votesNeeded);
    }

    [Rpc(SendTo.NotServer)]
    private void VoteResultRpc(sbyte exiledSlot, byte topVotes, byte votesNeeded)
    {
        if (authority != null)
        {
            authority.ClientReceiveResult(exiledSlot, topVotes, votesNeeded);
        }
    }

    /// <summary>방장 PC: 판 끝 추방 결과(칸마다 한 비트)를 참가자 모두에게 알린다. 결과 화면 줄 끝 글자용.</summary>
    public void BroadcastRunResults(byte exiledMask, byte lostEscapedMask)
    {
        RunResultsRpc(exiledMask, lostEscapedMask);
    }

    [Rpc(SendTo.NotServer)]
    private void RunResultsRpc(byte exiledMask, byte lostEscapedMask)
    {
        if (authority != null)
        {
            authority.ClientReceiveRunResults(exiledMask, lostEscapedMask);
        }
    }

    // ---------------------------------------------------------------- 방장 → 그 사람만

    /// <summary>방장 PC: 투표를 열지 못한 이유(ExileOpenResult)를 연 사람에게만 알린다.</summary>
    public void SendOpenDeniedToOwner(byte reason)
    {
        OpenDeniedRpc(reason);
    }

    [Rpc(SendTo.Owner)]
    private void OpenDeniedRpc(byte reason)
    {
        if (authority != null)
        {
            authority.ShowOpenDenied((ExileOpenResult)reason);
        }
    }

    /// <summary>방장 PC: 표를 받았는지(true) 못 받았는지를 낸 사람에게만 알린다.</summary>
    public void SendCastResultToOwner(bool accepted, bool skip)
    {
        CastResultRpc(accepted, skip);
    }

    [Rpc(SendTo.Owner)]
    private void CastResultRpc(bool accepted, bool skip)
    {
        if (authority != null)
        {
            authority.ClientReceiveCastResult(accepted, skip);
        }
    }
}
