// =============================================================================
// MirageRoleNetworkChannel.cs
// 역할: 신기루 역할을 네트워크로 주고받는 "한 사람 전용 통로".
//   방장 → 신기루 본인만: "너는 신기루, 승리 조건은 이것" (SendTo.Owner: 다른 사람 PC에는 아예 가지 않는다)
//   방장 → 모두: 판 끝 신기루 정체와 승패 공개
// 붙이는 곳: 네트워크 대원 프리팹 NetworkCrewAvatar (NetworkSetupBuilder가 붙인다). 사람마다 하나.
//
// 판정은 하지 않는다. 판정은 방장 PC의 MirageRoleAuthority가 한다.
// RPC: 다른 PC의 함수를 부르는 네트워크 메시지. 함수 이름은 꼭 Rpc로 끝나야 한다 (Netcode 규칙).
// =============================================================================
using Unity.Netcode;

public class MirageRoleNetworkChannel : NetworkBehaviour
{
    private MirageRoleAuthority authority;

    public bool IsLocalOwner => IsSpawned && IsOwner;
    public ulong OwnerId => OwnerClientId;

    public override void OnNetworkSpawn()
    {
        // 보상 시스템이 없는 씬(메인화면 등)에는 없어서 아무 일도 하지 않는다.
        authority = FindAnyObjectByType<MirageRoleAuthority>();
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

    /// <summary>방장 PC: 이 통로 주인(신기루)에게만 역할을 알린다.</summary>
    public void SendRoleToOwner(byte condition, int target)
    {
        RoleRpc(condition, target);
    }

    [Rpc(SendTo.Owner)]
    private void RoleRpc(byte condition, int target)
    {
        if (authority != null)
        {
            authority.ClientReceiveRole(condition, target);
        }
    }

    /// <summary>방장 PC: 방장 자신의 통로에서 부른다. 판 끝 신기루 정체(-1 = 없음)와 승패를 참가자 모두에게 알린다.</summary>
    public void BroadcastResults(sbyte mirageSlot, bool won)
    {
        ResultsRpc(mirageSlot, won);
    }

    [Rpc(SendTo.NotServer)]
    private void ResultsRpc(sbyte mirageSlot, bool won)
    {
        if (authority != null)
        {
            authority.ClientReceiveResults(mirageSlot, won);
        }
    }
}
