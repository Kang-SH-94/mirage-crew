// =============================================================================
// PickpocketNetworkChannel.cs
// 역할: 방해 행동 "몰래 배낭 뒤지기"를 네트워크로 주고받는 "한 사람 전용 통로".
//   참가자 → 방장: "이 대원(접속 번호)의 배낭을 뒤질래요"
//   방장 → 그 사람만: 결과(성공·실패 이유, 훔친 금액, 남은 횟수), 남은 횟수, "누군가 내 배낭을 뒤졌다(잃은 금액)"
// 붙이는 곳: 네트워크 대원 프리팹 NetworkCrewAvatar (NetworkSetupBuilder가 붙인다). 사람마다 하나.
//
// 판정은 하지 않는다. 판정은 방장 PC의 PickpocketAuthority가 한다.
// 숨겨진 정보: 누가 훔쳤는지는 어디에도 보내지 않는다. 도둑에게는 금액, 잃은 사람에게는 잃은 금액만 간다.
// =============================================================================
using Unity.Netcode;
using UnityEngine;

public class PickpocketNetworkChannel : NetworkBehaviour
{
    private PickpocketAuthority authority;
    private PickpocketTarget target;
    private NetworkCrewAvatar avatar;

    public bool IsLocalOwner => IsSpawned && IsOwner;
    public ulong OwnerId => OwnerClientId;

    /// <summary>이 대원이 쓰러졌는지 (유령의 배낭은 뒤질 수 없다)</summary>
    public bool IsDowned => avatar != null && avatar.IsDowned;

    public override void OnNetworkSpawn()
    {
        avatar = GetComponent<NetworkCrewAvatar>();
        target = GetComponent<PickpocketTarget>();
        authority = FindAnyObjectByType<PickpocketAuthority>(); // 보상 시스템이 없는 씬에는 없다
        if (authority != null)
        {
            authority.RegisterChannel(this);
        }
        if (target != null)
        {
            target.Setup(this, authority, !IsOwner);
        }
    }

    public override void OnNetworkDespawn()
    {
        if (authority != null)
        {
            authority.UnregisterChannel(this);
        }
    }

    /// <summary>참가자 PC: 이 대원(victimClientId)의 배낭을 뒤지겠다고 방장에게 알린다.</summary>
    public void RequestSteal(ulong victimClientId)
    {
        StealRequestRpc(victimClientId);
    }

    // InvokePermission.Owner: 이 대원의 주인만 보낼 수 있다 (남인 척 못 한다). 도둑 위치는 방장이 아는 이 대원 위치로 잰다.
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void StealRequestRpc(ulong victimClientId)
    {
        if (authority != null)
        {
            authority.ServerHandleSteal(OwnerClientId, transform.position, victimClientId);
        }
    }

    /// <summary>방장 PC: 도둑에게만 결과를 보낸다.</summary>
    public void SendResultToOwner(byte result, int taken, int usesLeft)
    {
        ResultRpc(result, taken, usesLeft);
    }

    [Rpc(SendTo.Owner)]
    private void ResultRpc(byte result, int taken, int usesLeft)
    {
        if (authority != null)
        {
            authority.ClientReceiveResult(result, taken, usesLeft);
        }
    }

    /// <summary>방장 PC: 이 사람에게만 남은 횟수를 알린다 (지역이 바뀌거나 들어왔을 때).</summary>
    public void SendUsesToOwner(int usesLeft)
    {
        UsesRpc(usesLeft);
    }

    [Rpc(SendTo.Owner)]
    private void UsesRpc(int usesLeft)
    {
        if (authority != null)
        {
            authority.ClientReceiveUses(usesLeft);
        }
    }

    /// <summary>방장 PC: 뒤짐을 당한 사람에게만 잃은 금액을 알린다 (누가 했는지는 보내지 않는다).</summary>
    public void SendRobbedToOwner(int lost)
    {
        RobbedRpc(lost);
    }

    [Rpc(SendTo.Owner)]
    private void RobbedRpc(int lost)
    {
        if (authority != null)
        {
            authority.ClientReceiveRobbed(lost);
        }
    }
}
