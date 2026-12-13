// =============================================================================
// CorpseLootNetworkChannel.cs
// 역할: "쓰러진 대원의 배낭 뒤지기"를 네트워크로 주고받는 "한 사람 전용 통로".
//   참가자 → 방장: 쓰러졌을 때 내 도구 가방 알림 / 시체 열어 보기 요청 / 가져가기 요청
//   방장 → 뒤지는 사람만: 시체 내용(스냅샷), 가져가기 결과
// 붙이는 곳: 네트워크 대원 프리팹 NetworkCrewAvatar (NetworkSetupBuilder가 붙인다). 사람마다 하나.
//
// 판정은 하지 않는다. 판정은 방장 PC의 CorpseLootAuthority가 한다.
// 숨겨진 정보: 시체 내용과 결과는 요청한 그 사람에게만 간다 (SendTo.Owner).
// =============================================================================
using Unity.Netcode;
using UnityEngine;

public class CorpseLootNetworkChannel : NetworkBehaviour
{
    private CorpseLootAuthority authority;
    private CorpseLootTarget target;
    private NetworkCrewAvatar avatar;

    public bool IsLocalOwner => IsSpawned && IsOwner;
    public ulong OwnerId => OwnerClientId;

    /// <summary>이 대원이 쓰러졌는지 (쓰러진 대원의 배낭만 뒤질 수 있다)</summary>
    public bool IsDowned => avatar != null && avatar.IsDowned;

    public override void OnNetworkSpawn()
    {
        avatar = GetComponent<NetworkCrewAvatar>();
        authority = FindAnyObjectByType<CorpseLootAuthority>(); // 보상 시스템이 없는 씬에는 없다
        // 시체 뒤지기 자리는 몸(Visual) 아래에 있다: 몸이 땅에 남을 때 같이 남는다. 대원이 생길 때 한 번 찾는다.
        target = GetComponentInChildren<CorpseLootTarget>(true);
        if (authority != null)
        {
            authority.RegisterChannel(this);
        }
        if (target != null)
        {
            target.Setup(this, authority, !IsOwner, GetComponent<CrewGhostForm>());
        }
    }

    public override void OnNetworkDespawn()
    {
        if (authority != null)
        {
            authority.UnregisterChannel(this);
        }
    }

    /// <summary>쓰러진 사람 PC: 내 도구 가방(종류 번호 순서의 개수)을 방장에게 알린다.</summary>
    public void ReportBag(int[] toolCounts)
    {
        ReportBagRpc(toolCounts);
    }

    // InvokePermission.Owner: 이 대원의 주인만 보낼 수 있다 (남인 척 못 한다). 위치는 방장이 아는 이 대원 위치로 잰다.
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void ReportBagRpc(int[] toolCounts)
    {
        if (authority != null)
        {
            authority.ServerHandleReport(OwnerClientId, transform.position, toolCounts);
        }
    }

    /// <summary>뒤지는 사람 PC: 이 사람(victimClientId)의 시체를 열어 보겠다고 방장에게 알린다.</summary>
    public void RequestOpen(ulong victimClientId)
    {
        OpenRequestRpc(victimClientId);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void OpenRequestRpc(ulong victimClientId)
    {
        if (authority != null && !IsDowned)
        {
            authority.ServerHandleOpen(OwnerClientId, transform.position, victimClientId);
        }
    }

    /// <summary>뒤지는 사람 PC: 시체에서 종류 하나를 가져가겠다고 알린다. maxAmount = 내 가방에 남은 자리.</summary>
    public void RequestTake(ulong victimClientId, byte kindValue, int maxAmount)
    {
        TakeRequestRpc(victimClientId, kindValue, maxAmount);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void TakeRequestRpc(ulong victimClientId, byte kindValue, int maxAmount)
    {
        if (authority != null && !IsDowned)
        {
            authority.ServerHandleTake(OwnerClientId, transform.position, victimClientId, kindValue, maxAmount);
        }
    }

    /// <summary>방장 PC: 뒤지는 사람에게만 시체 내용을 보낸다 (빈 배열 = 거절).</summary>
    public void SendSnapshotToOwner(ulong victimClientId, int[] counts)
    {
        SnapshotRpc(victimClientId, counts);
    }

    [Rpc(SendTo.Owner)]
    private void SnapshotRpc(ulong victimClientId, int[] counts)
    {
        if (authority != null)
        {
            authority.ClientReceiveSnapshot(victimClientId, counts);
        }
    }

    /// <summary>방장 PC: 뒤지는 사람에게만 가져가기 결과를 보낸다.</summary>
    public void SendTakeResultToOwner(ulong victimClientId, byte kindValue, int granted, int remaining)
    {
        TakeResultRpc(victimClientId, kindValue, granted, remaining);
    }

    [Rpc(SendTo.Owner)]
    private void TakeResultRpc(ulong victimClientId, byte kindValue, int granted, int remaining)
    {
        if (authority != null)
        {
            authority.ClientReceiveTakeResult(victimClientId, kindValue, granted, remaining);
        }
    }
}
