// =============================================================================
// RewardNetworkChannel.cs
// 역할: 보상(보물·상자·유물·잔액)을 네트워크로 주고받는 "한 사람 전용 통로".
//   그 사람 → 방장: "몇 번 보물 주웠어요", "상자 열기 시작/취소/다 열었어요", "유물 들었어요/내려놓았어요/캠프에 놓았어요"
//   방장 → 그 사람만: "네 잔액은 얼마", "네가 연 상자 금액", "거절 (남이 먼저 했다)", 들어올 때의 현재 상태
//   방장 → 모두: "몇 번 보물이 주워졌다", "몇 번 상자가 열렸다", "유물을 누가 들었다/어디 놓였다", 판 끝 결과
// 붙이는 곳: 네트워크 대원 프리팹 NetworkCrewAvatar (맵 빌더가 붙인다). 대원마다 하나 = 사람마다 하나.
//
// 판정은 하지 않는다. 받은 요청을 RewardAuthority(방장 PC의 서버 역할)에 넘기고, 결과를 전해 줄 뿐이다.
//
// 숨은 정보 규칙 (CLAUDE.md 7번):
//   - 잔액과 상자 금액은 SendTo.Owner(그 사람 PC에만)로 보낸다. 다른 사람 PC에는 도착하지 않는다.
//   - 모두에게 가는 소식(SendTo.NotServer)에는 번호·위치·누가 했는지만 있고 금액은 없다.
//   - 요청을 보낸 사람은 메시지 내용이 아니라 통로 주인(OwnerClientId)으로 정해진다. 남인 척할 수 없다.
//
// RPC: 다른 PC의 함수를 부르는 네트워크 메시지. 함수 이름은 꼭 Rpc로 끝나야 한다 (Netcode 규칙).
// "모두에게" 보내는 소식은 방장 자신의 대원 통로에서 보낸다 (방장 PC에서 Broadcast... 함수를 부른다).
// =============================================================================
using Unity.Netcode;
using UnityEngine;

public class RewardNetworkChannel : NetworkBehaviour
{
    // 늦게 들어온 사람에게 보내는 유물 상태 번호
    public const byte RelicResting = 0;
    public const byte RelicCarried = 1;
    public const byte RelicDelivered = 2;

    private RewardAuthority authority;
    // 같은 대원의 몸. 방장 PC가 "쓰러진 사람의 요청은 받지 않는다"를 확인할 때 쓴다.
    private NetworkCrewAvatar avatar;

    // 보낸 사람이 쓰러져 있으면 줍기·열기·들기 요청을 받지 않는다 (쓰러진 사람은 손을 쓸 수 없다).
    // 내려놓기·취소는 받는다: 쓰러지면서 떨어뜨린 유물과 놓친 상자를 정리해야 하기 때문이다.
    private bool IsSenderDowned => avatar != null && avatar.IsDowned;

    public override void OnNetworkSpawn()
    {
        // 씬에서 한 번만 찾는다.
        authority = FindAnyObjectByType<RewardAuthority>();
        avatar = GetComponent<NetworkCrewAvatar>();
        if (authority == null)
        {
            return;
        }
        // 내 통로면 서버 역할에 알려 준다 (참가자는 요청을, 방장은 "모두에게 알리기"를 이 통로로 한다).
        if (IsOwner)
        {
            authority.SetLocalChannel(this);
        }
        // 참가자 PC: 내 대원이 생긴 뒤에 "들어왔어요, 지금 상태 보내 주세요"를 요청한다.
        // 받을 준비가 된 쪽이 먼저 불러야 메시지를 놓치지 않는다.
        if (IsOwner && !IsServer)
        {
            JoinRpc();
        }
    }

    public override void OnNetworkDespawn()
    {
        if (authority == null)
        {
            return;
        }
        if (IsOwner)
        {
            authority.SetLocalChannel(null);
        }
        // 방장 PC: 참가자가 나갔다. 들고 있던 유물과 열던 상자를 정리한다.
        if (IsServer && !IsOwner)
        {
            authority.ServerHandlePlayerLeft(OwnerClientId);
        }
    }

    // =====================================================================================
    // 참가자 → 방장 (요청). InvokePermission.Owner: 이 대원의 주인만 보낼 수 있다.
    // =====================================================================================

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void JoinRpc()
    {
        if (authority != null)
        {
            authority.ServerHandlePlayerJoined(OwnerClientId, this);
        }
    }

    public void RequestClaimPickup(int pickupId) => ClaimPickupRpc(pickupId);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void ClaimPickupRpc(int pickupId)
    {
        if (authority != null && !IsSenderDowned)
        {
            authority.ServerHandleClaimPickup(OwnerClientId, pickupId);
        }
    }

    public void RequestBeginChest(int chestId) => BeginChestRpc(chestId);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void BeginChestRpc(int chestId)
    {
        if (authority != null && !IsSenderDowned)
        {
            authority.ServerHandleBeginChest(OwnerClientId, chestId);
        }
    }

    public void RequestCancelChest(int chestId) => CancelChestRpc(chestId);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void CancelChestRpc(int chestId)
    {
        if (authority != null)
        {
            authority.ServerHandleCancelChest(OwnerClientId, chestId);
        }
    }

    public void RequestFinishChest(int chestId) => FinishChestRpc(chestId);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void FinishChestRpc(int chestId)
    {
        if (authority != null && !IsSenderDowned)
        {
            authority.ServerHandleFinishChest(OwnerClientId, chestId);
        }
    }

    public void RequestTakeRelic(int relicId) => TakeRelicRpc(relicId);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void TakeRelicRpc(int relicId)
    {
        if (authority != null && !IsSenderDowned)
        {
            authority.ServerHandleTakeRelic(OwnerClientId, relicId);
        }
    }

    public void RequestReleaseRelic(int relicId, Vector3 position, float yaw) => ReleaseRelicRpc(relicId, position, yaw);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void ReleaseRelicRpc(int relicId, Vector3 position, float yaw)
    {
        if (authority != null)
        {
            authority.ServerHandleReleaseRelic(OwnerClientId, relicId, position, yaw);
        }
    }

    public void RequestDeliverRelic(int relicId, Vector3 position, float yaw) => DeliverRelicRpc(relicId, position, yaw);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void DeliverRelicRpc(int relicId, Vector3 position, float yaw)
    {
        if (authority != null && !IsSenderDowned)
        {
            // transform.position: 방장 PC가 보고 있는 이 사람 대원의 위치. "캠프에서 멀리 있으면서 놓았다"는 속임을 막는다.
            authority.ServerHandleDeliverRelic(OwnerClientId, relicId, position, yaw, transform.position);
        }
    }

    // =====================================================================================
    // 방장 → 이 통로 주인 한 사람에게만 (SendTo.Owner)
    // =====================================================================================

    public void SendPocket(int total) => ReceivePocketRpc(total);

    [Rpc(SendTo.Owner)]
    private void ReceivePocketRpc(int total)
    {
        if (authority != null)
        {
            authority.ClientReceivePocket(total);
        }
    }

    public void SendChestLoot(int amount) => ReceiveChestLootRpc(amount);

    [Rpc(SendTo.Owner)]
    private void ReceiveChestLootRpc(int amount)
    {
        if (authority != null)
        {
            authority.ClientReceiveChestLoot(amount);
        }
    }

    public void SendChestDenied(int chestId) => ChestDeniedRpc(chestId);

    [Rpc(SendTo.Owner)]
    private void ChestDeniedRpc(int chestId)
    {
        if (authority != null)
        {
            authority.ClientChestDenied(chestId);
        }
    }

    public void SendRelicDenied(int relicId) => RelicDeniedRpc(relicId);

    [Rpc(SendTo.Owner)]
    private void RelicDeniedRpc(int relicId)
    {
        if (authority != null)
        {
            authority.ClientRelicDenied(relicId);
        }
    }

    public void SendSnapshot(int[] takenPickups, int[] emptiedChests, byte[] relicStates,
        Vector3[] relicPositions, float[] relicYaws, ulong[] relicCarriers, int pocket)
    {
        ReceiveSnapshotRpc(takenPickups, emptiedChests, relicStates, relicPositions, relicYaws, relicCarriers, pocket);
    }

    [Rpc(SendTo.Owner)]
    private void ReceiveSnapshotRpc(int[] takenPickups, int[] emptiedChests, byte[] relicStates,
        Vector3[] relicPositions, float[] relicYaws, ulong[] relicCarriers, int pocket)
    {
        if (authority != null)
        {
            authority.ClientApplySnapshot(takenPickups, emptiedChests, relicStates, relicPositions, relicYaws, relicCarriers, pocket);
        }
    }

    // =====================================================================================
    // 방장 → 모든 참가자 (SendTo.NotServer). 방장 자신의 통로에서만 부른다. 금액은 넣지 않는다.
    // actorClientId: 누가 한 일인지. 받는 쪽은 "내가 한 일"이면 이미 화면에 보였으니 건너뛴다.
    // =====================================================================================

    public void BroadcastPickupTaken(int pickupId, ulong actorClientId) => PickupTakenRpc(pickupId, actorClientId);

    [Rpc(SendTo.NotServer)]
    private void PickupTakenRpc(int pickupId, ulong actorClientId)
    {
        if (authority != null)
        {
            authority.ClientPickupTaken(pickupId, actorClientId);
        }
    }

    public void BroadcastChestEmptied(int chestId, ulong actorClientId) => ChestEmptiedRpc(chestId, actorClientId);

    [Rpc(SendTo.NotServer)]
    private void ChestEmptiedRpc(int chestId, ulong actorClientId)
    {
        if (authority != null)
        {
            authority.ClientChestEmptied(chestId, actorClientId);
        }
    }

    public void BroadcastRelicCarried(int relicId, ulong carrierClientId) => RelicCarriedRpc(relicId, carrierClientId);

    [Rpc(SendTo.NotServer)]
    private void RelicCarriedRpc(int relicId, ulong carrierClientId)
    {
        if (authority != null)
        {
            authority.ClientRelicCarried(relicId, carrierClientId);
        }
    }

    public void BroadcastRelicPlaced(int relicId, Vector3 position, float yaw, bool delivered, ulong actorClientId)
    {
        RelicPlacedRpc(relicId, position, yaw, delivered, actorClientId);
    }

    [Rpc(SendTo.NotServer)]
    private void RelicPlacedRpc(int relicId, Vector3 position, float yaw, bool delivered, ulong actorClientId)
    {
        if (authority != null)
        {
            authority.ClientRelicPlaced(relicId, position, yaw, delivered, actorClientId);
        }
    }

    // 판 끝 결과: 이때만 모두의 돈과 기여도를 모두에게 보낸다 (판이 끝났으니 공개).
    public void BroadcastRunResults(int[] shownRanking, int[] money, int[] contribution)
    {
        RunResultsRpc(shownRanking, money, contribution);
    }

    [Rpc(SendTo.NotServer)]
    private void RunResultsRpc(int[] shownRanking, int[] money, int[] contribution)
    {
        if (authority != null)
        {
            authority.ClientShowRunResults(shownRanking, money, contribution);
        }
    }

    // =====================================================================================
    // 야영지 보급 상자
    // =====================================================================================

    public void RequestBuySupply(byte kind, int quantity) => BuySupplyRpc(kind, quantity);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void BuySupplyRpc(byte kind, int quantity)
    {
        // 쓰러진 사람은 살 수 없다. 위치는 메시지가 아니라 방장 PC가 아는 이 대원의 몸 위치를 쓴다.
        if (authority != null && !IsSenderDowned)
        {
            authority.ServerHandleBuySupply(OwnerClientId, kind, quantity, transform.position);
        }
    }

    // 방장 PC에서 부른다: 산 결과를 이 사람에게만 보낸다 (quantity 0 = 거절).
    public void SendSupplyResult(byte kind, int quantity) => ReceiveSupplyResultRpc(kind, quantity);

    [Rpc(SendTo.Owner)]
    private void ReceiveSupplyResultRpc(byte kind, int quantity)
    {
        if (authority != null)
        {
            authority.ClientReceiveSupplyResult(kind, quantity);
        }
    }

    // =====================================================================================
    // 보물 판매 (야영지 저울지기)
    // =====================================================================================

    public void RequestSellLoot() => SellLootRpc();

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void SellLootRpc()
    {
        // 쓰러진 사람은 팔 수 없다. 위치는 방장 PC가 아는 이 대원의 몸 위치를 쓴다.
        if (authority != null && !IsSenderDowned)
        {
            authority.ServerHandleSellLoot(OwnerClientId, transform.position);
        }
    }

    // 보물 하나 팔기 (저울지기 창의 [팔기]). 종류 번호만 보낸다: 무엇을 얼마에 팔지는 방장 장부가 정한다.
    public void RequestSellOneLoot(byte kind) => SellOneLootRpc(kind);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void SellOneLootRpc(byte kind)
    {
        if (authority != null && !IsSenderDowned)
        {
            authority.ServerHandleSellOneLoot(OwnerClientId, transform.position, kind);
        }
    }

    // 방장 PC에서 부른다: 하나 판 결과를 이 사람에게만 보낸다 (골드 0 = 거절).
    public void SendLootSoldOne(byte kind, int gold) => ReceiveLootSoldOneRpc(kind, gold);

    [Rpc(SendTo.Owner)]
    private void ReceiveLootSoldOneRpc(byte kind, int gold)
    {
        if (authority != null)
        {
            authority.ClientReceiveLootSoldOne(kind, gold);
        }
    }

    // 방장 PC에서 부른다: 판 결과를 이 사람에게만 보낸다 (개수 0 = 팔 것이 없거나 거절).
    public void SendLootSold(int soldCount, int gold) => ReceiveLootSoldRpc(soldCount, gold);

    [Rpc(SendTo.Owner)]
    private void ReceiveLootSoldRpc(int soldCount, int gold)
    {
        if (authority != null)
        {
            authority.ClientReceiveLootSold(soldCount, gold);
        }
    }

    // =====================================================================================
    // 유물 보상: 길잡이·보물방 상태(모두에게), 속삭임(바친 사람에게만)
    // =====================================================================================

    public void BroadcastRelicStatus(int delivered, int total, int pending, int active) => RelicStatusRpc(delivered, total, pending, active);

    [Rpc(SendTo.NotServer)]
    private void RelicStatusRpc(int delivered, int total, int pending, int active)
    {
        if (authority != null)
        {
            authority.ClientApplyRelicStatus(delivered, total, pending, active);
        }
    }

    // 방장 PC에서 부른다: 속삭임을 바친 사람에게만 보낸다.
    public void SendRelicWhisper(byte whisper, int a, int b) => RelicWhisperRpc(whisper, a, b);

    [Rpc(SendTo.Owner)]
    private void RelicWhisperRpc(byte whisper, int a, int b)
    {
        if (authority != null)
        {
            authority.ClientReceiveRelicWhisper(whisper, a, b);
        }
    }

    // =====================================================================================
    // 심리전 도구: 신호(모두에게, 보낸 사람 없이), 진실의 가루(요청한 사람에게만 답)
    // =====================================================================================

    public void RequestSignal(byte kind, Vector3 position, float yaw) => SignalRpc(kind, position, yaw);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void SignalRpc(byte kind, Vector3 position, float yaw)
    {
        // 쓰러진 사람은 쓸 수 없다. 쓴 사람의 위치는 메시지가 아니라 방장 PC가 아는 이 대원의 몸 위치를 쓴다.
        if (authority != null && !IsSenderDowned)
        {
            authority.ServerHandleSignal(OwnerClientId, kind, position, yaw, transform.position);
        }
    }

    // 방장 PC에서 부른다: 모든 참가자 PC에 신호를 알린다. 보낸 사람은 싣지 않는다 (누가 쐈는지 모르게).
    public void BroadcastSignal(byte kind, Vector3 position, float yaw) => ReceiveSignalRpc(kind, position, yaw);

    [Rpc(SendTo.NotServer)]
    private void ReceiveSignalRpc(byte kind, Vector3 position, float yaw)
    {
        if (authority != null)
        {
            authority.ClientReceiveSignal(kind, position, yaw);
        }
    }

    public void RequestTruthPowder() => TruthPowderRpc();

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void TruthPowderRpc()
    {
        if (authority != null && !IsSenderDowned)
        {
            authority.ServerHandleTruthPowder(OwnerClientId);
        }
    }
}
