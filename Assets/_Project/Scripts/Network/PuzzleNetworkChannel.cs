// =============================================================================
// PuzzleNetworkChannel.cs
// 역할: 유적 퍼즐을 네트워크로 주고받는 "한 사람 전용 통로".
//   참가자 → 방장: "문이 열렸어요", "다이얼 한 칸 돌려 주세요", "미는 돌이 여기 멈췄어요", "지금 상태 주세요"
//   방장 → 모두: "문이 열렸다", "다이얼 n번이 이 무늬다", "미는 돌이 여기 있다"
//   방장 → 그 사람만: 그 사람이 볼 석판 힌트(환각이면 틀린 힌트), 들어올 때의 퍼즐 상태
// 붙이는 곳: 네트워크 대원 프리팹 NetworkCrewAvatar (NetworkSetupBuilder가 붙인다). 사람마다 하나.
//
// 판정은 하지 않는다. 판정은 방장 PC의 RuinsPuzzleSync / MaskDialPuzzle이 한다.
// RPC: 다른 PC의 함수를 부르는 네트워크 메시지. 함수 이름은 꼭 Rpc로 끝나야 한다 (Netcode 규칙).
// =============================================================================
using Unity.Netcode;
using UnityEngine;

public class PuzzleNetworkChannel : NetworkBehaviour
{
    private RuinsPuzzleSync sync;

    public bool IsLocalOwner => IsSpawned && IsOwner;

    public override void OnNetworkSpawn()
    {
        // 유적이 없는 씬(테스트 맵 등)에서는 아무 일도 하지 않는다.
        sync = FindAnyObjectByType<RuinsPuzzleSync>();
        if (sync == null)
        {
            return;
        }
        sync.RegisterChannel(this);
        if (IsOwner && !IsServer)
        {
            RequestSnapshotRpc();
        }
    }

    public override void OnNetworkDespawn()
    {
        if (sync != null)
        {
            sync.UnregisterChannel(this);
        }
    }

    // ---------------------------------------------------------------- 참가자 → 방장

    public void RequestOpenDoor(int doorId)
    {
        OpenDoorRpc(doorId);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void OpenDoorRpc(int doorId)
    {
        if (sync != null)
        {
            sync.ServerOpenDoor(doorId);
        }
    }

    public void RequestTurnDial(int slot)
    {
        TurnDialRpc(slot);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void TurnDialRpc(int slot)
    {
        if (sync != null)
        {
            sync.ServerTurnDial(slot);
        }
    }

    public void RequestWeightRest(int index, Vector3 position, float yaw)
    {
        WeightRestToServerRpc(index, position, yaw);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void WeightRestToServerRpc(int index, Vector3 position, float yaw)
    {
        if (sync != null)
        {
            sync.ServerWeightRested(index, position, yaw);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void RequestSnapshotRpc()
    {
        if (sync != null)
        {
            sync.ServerSendSnapshotTo(this);
        }
    }

    // ---------------------------------------------------------------- 방장 → 모두

    /// <summary>방장 PC: 방장 자신의 통로에서 부른다.</summary>
    public void BroadcastDoorOpened(int doorId)
    {
        DoorOpenedRpc(doorId);
    }

    [Rpc(SendTo.NotServer)]
    private void DoorOpenedRpc(int doorId)
    {
        if (sync != null)
        {
            sync.ApplyDoorOpened(doorId);
        }
    }

    public void BroadcastDialSymbol(int slot, int symbol)
    {
        DialSymbolRpc(slot, symbol);
    }

    [Rpc(SendTo.NotServer)]
    private void DialSymbolRpc(int slot, int symbol)
    {
        if (sync != null)
        {
            sync.ApplyDialSymbol(slot, symbol);
        }
    }

    public void BroadcastWeightRest(int index, Vector3 position, float yaw)
    {
        WeightRestRpc(index, position, yaw);
    }

    [Rpc(SendTo.NotServer)]
    private void WeightRestRpc(int index, Vector3 position, float yaw)
    {
        if (sync != null)
        {
            sync.ApplyWeightRest(index, position, yaw);
        }
    }

    // ---------------------------------------------------------------- 방장 → 그 사람만

    public void SendHintToOwner(int[] symbols)
    {
        HintRpc(symbols);
    }

    [Rpc(SendTo.Owner)]
    private void HintRpc(int[] symbols)
    {
        if (sync != null)
        {
            sync.ApplyHint(symbols);
        }
    }

    public void SendSnapshotToOwner(int[] dialSymbols, bool gateOpen, bool shrineOpen)
    {
        SnapshotRpc(dialSymbols, gateOpen, shrineOpen);
    }

    [Rpc(SendTo.Owner)]
    private void SnapshotRpc(int[] dialSymbols, bool gateOpen, bool shrineOpen)
    {
        if (sync != null)
        {
            sync.ApplySnapshot(dialSymbols, gateOpen, shrineOpen);
        }
    }
}
