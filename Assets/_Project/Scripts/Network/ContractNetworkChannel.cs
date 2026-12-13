// =============================================================================
// ContractNetworkChannel.cs
// 역할: 비밀 의뢰를 네트워크로 주고받는 "한 사람 전용 통로".
//   방장 → 그 사람만: "네 의뢰는 이것, 진행은 몇" (SendTo.Owner: 다른 사람 PC에는 아예 가지 않는다)
//   방장 → 모두: 판 끝 의뢰 성공·실패 공개
// 붙이는 곳: 네트워크 대원 프리팹 NetworkCrewAvatar (NetworkSetupBuilder가 붙인다). 사람마다 하나.
//
// 판정은 하지 않는다. 판정은 방장 PC의 ContractAuthority가 한다.
// RPC: 다른 PC의 함수를 부르는 네트워크 메시지. 함수 이름은 꼭 Rpc로 끝나야 한다 (Netcode 규칙).
// =============================================================================
using Unity.Netcode;

public class ContractNetworkChannel : NetworkBehaviour
{
    private ContractAuthority authority;

    public bool IsLocalOwner => IsSpawned && IsOwner;
    public ulong OwnerId => OwnerClientId;

    public override void OnNetworkSpawn()
    {
        // 보상 시스템이 없는 씬(메인화면 등)에는 없어서 아무 일도 하지 않는다.
        authority = FindAnyObjectByType<ContractAuthority>();
        if (authority != null)
        {
            authority.RegisterChannel(this);
        }
    }

    public override void OnNetworkDespawn()
    {
        if (authority != null)
        {
            authority.UnregisterChannel(this);
        }
    }

    /// <summary>방장 PC: 이 통로 주인에게만 의뢰를 보낸다.</summary>
    public void SendContractToOwner(byte kind, int target, int progress)
    {
        ContractRpc(kind, target, progress);
    }

    [Rpc(SendTo.Owner)]
    private void ContractRpc(byte kind, int target, int progress)
    {
        if (authority != null)
        {
            authority.ClientReceiveContract(kind, target, progress);
        }
    }

    /// <summary>방장 PC: 방장 자신의 통로에서 부른다. 판 끝 의뢰 결과를 참가자 모두에게 알린다.</summary>
    public void BroadcastResults(byte[] outcomes)
    {
        ResultsRpc(outcomes);
    }

    [Rpc(SendTo.NotServer)]
    private void ResultsRpc(byte[] outcomes)
    {
        if (authority != null)
        {
            authority.ClientReceiveResults(outcomes);
        }
    }
}
