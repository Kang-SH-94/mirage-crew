// =============================================================================
// FenceNetworkChannel.cs
// 역할: 울타리 기믹을 네트워크로 주고받는 "한 사람 전용 통로".
//   참가자 → 방장: "이 울타리 다 풀었어요/부쉈어요", "무거운 울타리 들고 있어요/놓았어요", "지금 상태 주세요"
//   방장 → 모두: "이 울타리가 열렸다"
//   방장 → 그 사람만: "나무 조각 n개를 얻었다", 들어올 때의 열린 울타리 목록
// 붙이는 곳: 네트워크 대원 프리팹 NetworkCrewAvatar (맵 빌더가 붙인다). 사람마다 하나.
//
// 판정은 하지 않는다. 판정은 방장 PC의 FenceDirector가 한다.
// RPC: 다른 PC의 함수를 부르는 네트워크 메시지. 함수 이름은 꼭 Rpc로 끝나야 한다 (Netcode 규칙).
// =============================================================================
using Unity.Netcode;

public class FenceNetworkChannel : NetworkBehaviour
{
    private FenceDirector director;

    public bool IsLocalOwner => IsSpawned && IsOwner;

    public override void OnNetworkSpawn()
    {
        // 원정 맵이 아닌 씬(테스트 맵)에는 없어서 아무 일도 하지 않는다.
        director = FindAnyObjectByType<FenceDirector>();
        if (director == null)
        {
            return;
        }
        director.RegisterChannel(this);
        if (IsOwner && !IsServer)
        {
            RequestSnapshotRpc();
        }
    }

    public override void OnNetworkDespawn()
    {
        if (director != null)
        {
            director.UnregisterChannel(this);
        }
    }

    // ---------------------------------------------------------------- 참가자 → 방장

    public void RequestOpen(int fenceId)
    {
        RequestOpenRpc(fenceId);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void RequestOpenRpc(int fenceId)
    {
        if (director != null)
        {
            director.ServerOpen(fenceId, OwnerClientId);
        }
    }

    public void RequestHeavyHold(int fenceId, bool holding)
    {
        HeavyHoldRpc(fenceId, holding);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void HeavyHoldRpc(int fenceId, bool holding)
    {
        if (director != null)
        {
            director.ServerHeavyHold(fenceId, OwnerClientId, holding);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void RequestSnapshotRpc()
    {
        if (director != null)
        {
            director.ServerSendSnapshotTo(this);
        }
    }

    // ---------------------------------------------------------------- 방장 → 모두 / 그 사람만

    /// <summary>방장 PC: 방장 자신의 통로에서 부른다. 참가자 모두에게 "열렸다"를 알린다.</summary>
    public void BroadcastOpened(int fenceId)
    {
        OpenedRpc(fenceId);
    }

    [Rpc(SendTo.NotServer)]
    private void OpenedRpc(int fenceId)
    {
        if (director != null)
        {
            director.ApplyOpened(fenceId);
        }
    }

    public void SendWoodToOwner(int count)
    {
        WoodRpc(count);
    }

    [Rpc(SendTo.Owner)]
    private void WoodRpc(int count)
    {
        if (director != null)
        {
            director.ClientReceiveWood(count);
        }
    }

    public void SendSnapshotToOwner(int[] openedIds)
    {
        SnapshotRpc(openedIds);
    }

    [Rpc(SendTo.Owner)]
    private void SnapshotRpc(int[] openedIds)
    {
        if (director != null)
        {
            director.ClientApplySnapshot(openedIds);
        }
    }
}
