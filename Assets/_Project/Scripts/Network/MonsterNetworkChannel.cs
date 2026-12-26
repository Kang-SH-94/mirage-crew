// =============================================================================
// MonsterNetworkChannel.cs
// 역할: 몬스터와 도구(돌, 랜턴)를 네트워크로 주고받는 "한 사람 전용 통로".
//   그 사람 → 방장: "돌을 여기서 이렇게 던졌어요", "흉내 상자 열어요", "비틀어 여는 중/손 뗐어요", "돈 주머니 주워요", "화로에 불 붙였어요"
//                    랜턴을 들어 올렸는지·손에 들었는지(장비)는 변수(NetworkVariable)로 모두에게 (숨길 정보가 아니다)
//   방장 → 그 사람만: 들이받힘·붙잡힘·풀려남·랜턴 꺼짐, 털린 금액·되찾은 금액, 그 사람 눈에만 보이는 몬스터(환각)
//   방장 → 모두: 진짜 몬스터의 위치·방향·상태, 누가 돌을 던졌다, 돈 주머니가 떨어졌다/주워졌다 (금액 없음), 화로에 불이 붙었다
// 붙이는 곳: 네트워크 대원 프리팹 NetworkCrewAvatar (만들기 도구가 붙인다). 대원마다 하나 = 사람마다 하나.
//
// 판정은 하지 않는다. 받은 요청을 MonsterDirector(방장 PC의 서버 역할)에 넘기고, 결과를 전해 줄 뿐이다.
// 숨은 정보 규칙 (CLAUDE.md 7번):
//   - 가짜 몬스터는 SendTo.Owner(그 사람 PC에만)로 보낸다. 다른 사람 PC에는 도착하지 않는다.
//   - 금액(털림, 되찾음)도 그 사람에게만.
//   - 요청을 보낸 사람은 메시지 내용이 아니라 통로 주인(OwnerClientId)으로 정해진다. 남인 척할 수 없다.
//
// 통신량: 몬스터 위치는 움직일 때만, 1초에 약 10번, "믿을 수 없는(Unreliable)" 방식으로 보낸다.
//   위치는 금방 새 값이 오니 하나쯤 잃어도 괜찮고, 그 대신 지연이 적다.
//   상태가 바뀔 때(예: 숨기, 물기)는 꼭 도착해야 해서 "믿을 수 있는(Reliable, 기본)" 방식으로 보낸다.
// =============================================================================
using Unity.Netcode;
using UnityEngine;

public class MonsterNetworkChannel : NetworkBehaviour
{
    private MonsterDirector director;
    private NetworkCrewAvatar avatar;
    private LanternRaise localLantern;

    // 랜턴을 들었는지. 주인만 바꾸고, 방장 PC의 빛먹이 두뇌가 읽는다.
    private readonly NetworkVariable<bool> lanternRaised = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    public bool IsLanternRaised => lanternRaised.Value;

    // 랜턴을 손에 들었는지(장비) 넣어 두었는지(맨손). 주인만 바꾸고 모두가 읽는다 (숨길 정보가 아니다: 눈으로 보인다).
    // 다른 PC의 RemoteLanternView가 읽어서, 남의 대원 손에 랜턴을 쥐여 주거나 배낭 고리에 다시 건다.
    private readonly NetworkVariable<bool> lanternHeld = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    public bool IsLanternHeld => lanternHeld.Value;

    // 보낸 사람이 쓰러져 있으면 돌 던지기·열기·구하기·줍기 요청은 받지 않는다 (손을 쓸 수 없다).
    private bool IsSenderDowned => avatar != null && avatar.IsDowned;

    public override void OnNetworkSpawn()
    {
        director = FindAnyObjectByType<MonsterDirector>(); // 씬에서 한 번만 찾는다
        avatar = GetComponent<NetworkCrewAvatar>();
        if (director == null)
        {
            return;
        }
        if (IsOwner)
        {
            director.SetLocalChannel(this);
            localLantern = director.LocalReceiver != null ? director.LocalReceiver.Lantern : null;
            if (localLantern != null)
            {
                localLantern.RaisedChanged += OnLocalLanternRaised;
                lanternRaised.Value = localLantern.IsRaised;
                localLantern.EquippedChanged += OnLocalLanternEquipped;
                lanternHeld.Value = localLantern.IsEquipped;
            }
        }
        // 방장 PC: 참가자의 대원이 생겼다 = 몬스터가 노릴 수 있는 사람이 늘었다.
        if (IsServer && !IsOwner)
        {
            director.ServerHandlePlayerJoined(OwnerClientId, avatar, this);
        }
    }

    public override void OnNetworkDespawn()
    {
        if (localLantern != null)
        {
            localLantern.RaisedChanged -= OnLocalLanternRaised;
            localLantern.EquippedChanged -= OnLocalLanternEquipped;
            localLantern = null;
        }
        if (director == null)
        {
            return;
        }
        if (IsOwner)
        {
            director.SetLocalChannel(null);
        }
        if (IsServer && !IsOwner)
        {
            director.ServerHandlePlayerLeft(OwnerClientId);
        }
    }

    private void OnLocalLanternEquipped(bool held)
    {
        if (IsSpawned && IsOwner)
        {
            lanternHeld.Value = held;
        }
    }

    private void OnLocalLanternRaised(bool raised)
    {
        if (IsSpawned && IsOwner)
        {
            lanternRaised.Value = raised;
        }
    }

    // =====================================================================================
    // 그 사람 → 방장 (요청). InvokePermission.Owner: 이 대원의 주인만 보낼 수 있다.
    // =====================================================================================

    public void RequestThrowStone(Vector3 origin, Vector3 velocity) => ThrowStoneRpc(origin, velocity);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void ThrowStoneRpc(Vector3 origin, Vector3 velocity)
    {
        if (director != null && !IsSenderDowned)
        {
            // 던진 자리가 그 사람 몸 근처인지는 서버 역할이 확인한다 (멀리서 던진 척 막기)
            director.ServerHandleThrow(OwnerClientId, origin, velocity, transform.position);
        }
    }

    public void RequestPickThrownStone(Vector3 position) => PickThrownStoneRpc(position);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void PickThrownStoneRpc(Vector3 position)
    {
        if (director != null && !IsSenderDowned)
        {
            director.ServerHandleStonePicked(position);
        }
    }

    public void RequestLightBrazier(int brazierIndex) => LightBrazierRpc(brazierIndex);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void LightBrazierRpc(int brazierIndex)
    {
        if (director != null && !IsSenderDowned)
        {
            director.ServerLightBrazier(brazierIndex);
        }
    }

    public void RequestOpenMimic(int monsterId) => OpenMimicRpc(monsterId);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void OpenMimicRpc(int monsterId)
    {
        if (director != null && !IsSenderDowned)
        {
            director.ServerHandleOpenMimic(OwnerClientId, monsterId);
        }
    }

    public void RequestRescueHold(int monsterId, bool holding) => RescueHoldRpc(monsterId, holding);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void RescueHoldRpc(int monsterId, bool holding)
    {
        // 손 떼기(false)는 쓰러졌어도 받는다: 정리해야 하니까
        if (director != null && (!holding || !IsSenderDowned))
        {
            director.ServerHandleRescueHold(OwnerClientId, monsterId, holding);
        }
    }

    public void RequestClaimDrop(int dropId) => ClaimDropRpc(dropId);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void ClaimDropRpc(int dropId)
    {
        if (director != null && !IsSenderDowned)
        {
            director.ServerHandleClaimDrop(OwnerClientId, dropId, transform.position);
        }
    }

    // =====================================================================================
    // 방장 → 그 사람만 (SendTo.Owner)
    // =====================================================================================

    public void SendHit(MonsterKind attacker, int damage, Vector3 source, HitStyle style, Vector3 impulse) => HitRpc((byte)attacker, damage, source, (byte)style, impulse);

    [Rpc(SendTo.Owner)]
    private void HitRpc(byte attacker, int damage, Vector3 source, byte style, Vector3 impulse)
    {
        if (director != null)
        {
            director.ClientReceiveHit((MonsterKind)attacker, damage, source, (HitStyle)style, impulse);
        }
    }

    public void SendGrab(int monsterId, Vector3 holdPoint) => GrabRpc(monsterId, holdPoint);

    [Rpc(SendTo.Owner)]
    private void GrabRpc(int monsterId, Vector3 holdPoint)
    {
        if (director != null)
        {
            director.ClientReceiveGrab(monsterId, holdPoint);
        }
    }

    public void SendRelease(Vector3 impulse) => ReleaseRpc(impulse);

    [Rpc(SendTo.Owner)]
    private void ReleaseRpc(Vector3 impulse)
    {
        if (director != null)
        {
            director.ClientReceiveRelease(impulse);
        }
    }

    public void SendSnuff(float seconds) => SnuffRpc(seconds);

    [Rpc(SendTo.Owner)]
    private void SnuffRpc(float seconds)
    {
        if (director != null)
        {
            director.ClientReceiveSnuff(seconds);
        }
    }

    public void SendStolen(int amount) => StolenRpc(amount);

    [Rpc(SendTo.Owner)]
    private void StolenRpc(int amount)
    {
        if (director != null)
        {
            director.ClientReceiveStolen(amount);
        }
    }

    public void SendRecovered(int amount) => RecoveredRpc(amount);

    [Rpc(SendTo.Owner)]
    private void RecoveredRpc(int amount)
    {
        if (director != null)
        {
            director.ClientReceiveRecovered(amount);
        }
    }

    // 이 사람에게만 보이는 몬스터(환각), 또는 처음 들어왔을 때 받는 진짜 몬스터 현재 상태.
    // 받는 쪽에서는 둘이 같은 모양이다 (진짜·가짜 표시 없음). kind는 처음 보는 번호의 몸을 고를 때 쓴다.
    public void SendPrivateState(int monsterId, MonsterKind kind, Vector3 position, float yaw, MonsterState state)
    {
        PrivateStateRpc(monsterId, (byte)kind, position, yaw, (byte)state);
    }

    [Rpc(SendTo.Owner)]
    private void PrivateStateRpc(int monsterId, byte kind, Vector3 position, float yaw, byte state)
    {
        if (director != null)
        {
            director.ClientReceiveState(monsterId, (MonsterKind)kind, position, yaw, (MonsterState)state, true);
        }
    }

    public void SendBrazierSnapshot(int brazierIndex) => BrazierSnapshotRpc(brazierIndex);

    [Rpc(SendTo.Owner)]
    private void BrazierSnapshotRpc(int brazierIndex)
    {
        if (director != null)
        {
            director.ClientBrazierLit(brazierIndex);
        }
    }

    public void SendDropSnapshot(int dropId, Vector3 position) => DropSnapshotRpc(dropId, position);

    [Rpc(SendTo.Owner)]
    private void DropSnapshotRpc(int dropId, Vector3 position)
    {
        if (director != null)
        {
            director.ClientDropSpawned(dropId, position);
        }
    }

    // =====================================================================================
    // 방장 → 모든 참가자 (SendTo.NotServer). 방장 자신의 통로에서만 부른다. 금액·가짜 정보는 넣지 않는다.
    // =====================================================================================

    public void BroadcastState(int monsterId, MonsterKind kind, Vector3 position, float yaw, MonsterState state, bool stateChanged)
    {
        if (stateChanged)
        {
            StateReliableRpc(monsterId, (byte)kind, position, yaw, (byte)state);
        }
        else
        {
            StateStreamRpc(monsterId, (byte)kind, position, yaw, (byte)state);
        }
    }

    [Rpc(SendTo.NotServer)]
    private void StateReliableRpc(int monsterId, byte kind, Vector3 position, float yaw, byte state)
    {
        if (director != null)
        {
            director.ClientReceiveState(monsterId, (MonsterKind)kind, position, yaw, (MonsterState)state, false);
        }
    }

    [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
    private void StateStreamRpc(int monsterId, byte kind, Vector3 position, float yaw, byte state)
    {
        if (director != null)
        {
            director.ClientReceiveState(monsterId, (MonsterKind)kind, position, yaw, (MonsterState)state, false);
        }
    }

    public void BroadcastStoneThrown(Vector3 origin, Vector3 velocity, ulong throwerId) => StoneThrownRpc(origin, velocity, throwerId);

    [Rpc(SendTo.NotServer)]
    private void StoneThrownRpc(Vector3 origin, Vector3 velocity, ulong throwerId)
    {
        if (director != null)
        {
            director.ClientStoneThrown(origin, velocity, throwerId);
        }
    }

    public void BroadcastStonePicked(Vector3 position) => StonePickedRpc(position);

    [Rpc(SendTo.NotServer)]
    private void StonePickedRpc(Vector3 position)
    {
        if (director != null)
        {
            director.ClientStonePicked(position);
        }
    }

    public void BroadcastBrazierLit(int brazierIndex) => BrazierLitRpc(brazierIndex);

    [Rpc(SendTo.NotServer)]
    private void BrazierLitRpc(int brazierIndex)
    {
        if (director != null)
        {
            director.ClientBrazierLit(brazierIndex);
        }
    }

    public void BroadcastDropSpawned(int dropId, Vector3 position) => DropSpawnedRpc(dropId, position);

    [Rpc(SendTo.NotServer)]
    private void DropSpawnedRpc(int dropId, Vector3 position)
    {
        if (director != null)
        {
            director.ClientDropSpawned(dropId, position);
        }
    }

    public void BroadcastDropTaken(int dropId) => DropTakenRpc(dropId);

    [Rpc(SendTo.NotServer)]
    private void DropTakenRpc(int dropId)
    {
        if (director != null)
        {
            director.ClientDropTaken(dropId);
        }
    }
}
