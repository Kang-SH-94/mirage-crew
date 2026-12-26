// =============================================================================
// RunNetworkChannel.cs
// 역할: 판 진행(캠프 모이기, 출발, 탈출)을 네트워크로 주고받는 "한 사람 전용 통로".
//   방장 → 모두: "지금 몇 번째 모이는 곳으로 가는 중, 상태, 초 세기 남은 시간, 모인 인원, 걸린 시간"
//   참가자 → 방장: "들어왔어요, 지금 상태 보내 주세요" (늦게 들어온 사람용)
//   참가자 → 방장: "이 캠프에서 출발 준비했어요 / 취소해요" (캠프 깃발에서 E)
//   참가자 → 방장: "나 지금 지역 N에 들어갔어요" (사람마다 따로 지역을 넘나드는 원정, 캠프 출구 문 판정용)
//   방장 → 그 사람만: 들어올 때의 지금 상태
// 붙이는 곳: 네트워크 대원 프리팹 NetworkCrewAvatar (맵 빌더가 붙인다). 대원마다 하나 = 사람마다 하나.
//   방장 PC는 이 통로가 붙은 대원의 위치로 "캠프 안에 몇 명 있는지"를 센다.
//
// 판정은 하지 않는다. 판정은 방장 PC의 RunDirector가 하고, 여기는 전해 주기만 한다.
// 숨은 정보는 없다: 캠프 위치, 모인 인원, 준비한 인원, 남은 초는 모두가 눈으로 볼 수 있는 정보다.
//
// RPC: 다른 PC의 함수를 부르는 네트워크 메시지. 함수 이름은 꼭 Rpc로 끝나야 한다 (Netcode 규칙).
// =============================================================================
using Unity.Netcode;
using UnityEngine;

public class RunNetworkChannel : NetworkBehaviour
{
    private RunDirector director;
    private NetworkCrewAvatar avatar; // 같은 대원에 붙은 쓰러짐 상태 (한 번만 찾아 둔다)

    /// <summary>이 통로가 이 PC 주인의 것인지 (내 대원인지).</summary>
    public bool IsLocalOwner => IsSpawned && IsOwner;

    /// <summary>이 대원이 쓰러졌는지 (= 유령인지). 방장 PC가 "모두 유령이면 원정 실패"와 인원 세기에 쓴다.</summary>
    public bool IsDowned => avatar != null && avatar.IsDowned;

    /// <summary>
    /// 방장 PC만 쓰는 값: 이 대원이 출발 준비를 한 모이는 곳 번호 (안 했으면 -1). RunDirector가 세고 지운다.
    /// 참가자 PC에서는 쓰지 않는다 (참가자는 방장이 센 인원만 받는다).
    /// </summary>
    public int ServerReadyWaypoint { get; set; } = -1;

    /// <summary>
    /// 방장 PC만 쓰는 값: 이 대원이 들어간 가장 큰 지역 번호 (처음엔 0 = 시작 캠프가 있는 첫 지역).
    /// 캠프 출구 문을 열어도 되는지(가장 느린 사람 기준) 판단하는 데 쓴다. 한 번 올라가면 내려가지 않는다.
    /// </summary>
    public int ServerRegionProgress { get; set; }

    public override void OnNetworkSpawn()
    {
        avatar = GetComponent<NetworkCrewAvatar>();
        // 씬에서 한 번만 찾는다. 원정 맵이 아닌 씬(테스트 맵)에는 없어서 아무 일도 하지 않는다.
        director = FindAnyObjectByType<RunDirector>();
        if (director == null)
        {
            return;
        }
        director.RegisterChannel(this);

        // 참가자 PC: 내 대원이 생긴 뒤에 지금 상태를 달라고 한다.
        // 받을 준비가 된 쪽이 먼저 불러야 메시지를 놓치지 않는다.
        if (IsOwner && !IsServer)
        {
            RequestStateRpc();
        }
    }

    public override void OnNetworkDespawn()
    {
        if (director != null)
        {
            director.UnregisterChannel(this);
        }
    }

    // 참가자 → 방장. InvokePermission.Owner: 이 대원의 주인만 보낼 수 있다.
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void RequestStateRpc()
    {
        if (director != null)
        {
            director.ServerSendStateTo(this);
        }
    }

    /// <summary>참가자 PC: 내 대원 통로에서 부른다. 이 캠프(waypoint 번호)에서 출발 준비했는지 방장에게 알린다.</summary>
    public void RequestReady(int waypoint, bool ready)
    {
        ReadyRpc(waypoint, ready);
    }

    // 참가자 → 방장. 주인만 자기 준비를 바꿀 수 있다 (남의 준비를 대신 누를 수 없게).
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void ReadyRpc(int waypoint, bool ready)
    {
        if (director != null)
        {
            director.ServerSetReady(this, waypoint, ready);
        }
    }

    /// <summary>참가자 PC: 내가 지역 region에 들어갔다고 방장에게 알린다.</summary>
    public void ReportRegionEntered(int region)
    {
        RegionEnteredRpc(region);
    }

    // 참가자 → 방장. 주인만 자기 진행을 알릴 수 있다 (남의 진행을 대신 올릴 수 없게).
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void RegionEnteredRpc(int region)
    {
        if (director != null)
        {
            director.ServerSetRegionProgress(this, region);
        }
    }

    /// <summary>방장 PC: 다시 들어온 이 통로 주인에게 "마지막으로 들어간 지역"을 알려 그 지역 입구로 보낸다.</summary>
    public void RestoreRegionToOwner(int region)
    {
        RestoreRegionRpc(region);
    }

    [Rpc(SendTo.Owner)]
    private void RestoreRegionRpc(int region)
    {
        if (director != null)
        {
            director.ClientRestoreRegion(region);
        }
    }

    /// <summary>방장 PC: 이 통로 주인(늦게 들어온 사람)에게만 지금 상태를 보낸다.</summary>
    public void SendStateToOwner(int target, byte phase, float countdownRemaining, byte inside, byte total, byte ready, float elapsed)
    {
        ReceiveStateRpc(target, phase, countdownRemaining, inside, total, ready, elapsed);
    }

    [Rpc(SendTo.Owner)]
    private void ReceiveStateRpc(int target, byte phase, float countdownRemaining, byte inside, byte total, byte ready, float elapsed)
    {
        if (director != null)
        {
            director.ClientApplyState(target, phase, countdownRemaining, inside, total, ready, elapsed);
        }
    }

    /// <summary>방장 PC: 방장 자신의 통로에서 부른다. 참가자 모두에게 지금 상태를 보낸다.</summary>
    public void BroadcastState(int target, byte phase, float countdownRemaining, byte inside, byte total, byte ready, float elapsed)
    {
        StateRpc(target, phase, countdownRemaining, inside, total, ready, elapsed);
    }

    [Rpc(SendTo.NotServer)]
    private void StateRpc(int target, byte phase, float countdownRemaining, byte inside, byte total, byte ready, float elapsed)
    {
        if (director != null)
        {
            director.ClientApplyState(target, phase, countdownRemaining, inside, total, ready, elapsed);
        }
    }
}
