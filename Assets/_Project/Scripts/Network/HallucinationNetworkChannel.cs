// =============================================================================
// HallucinationNetworkChannel.cs
// 역할: 환각 정보를 네트워크로 주고받는 "한 사람 전용 통로".
//   방장 → 그 사람: "네 화면에서 숨길 함정, 추가로 그릴 물체" (그 사람 몫만)
//   그 사람 → 방장: "이 번호 물체를 만졌어요"
//   방장 → 그 사람: "판정 결과: 사라짐 / 신기루 함정"
// 붙이는 곳: 네트워크 대원 프리팹 NetworkCrewAvatar (맵 빌더가 붙인다). 대원마다 하나 = 사람마다 하나.
//
// 숨은 정보 규칙 (CLAUDE.md 7번):
//   - 보내는 메시지는 모두 "주인 한 사람에게만"(SendTo.Owner) 간다. 다른 사람 PC에는 도착하지 않는다.
//   - 보내는 목록에는 "가짜"라는 표시도, "환각에 걸렸다"는 표시도 없다. 번호·종류·위치뿐이다.
//   - 방장에게 보내는 것은 번호 하나뿐이다. 방장은 그 사람 목록에 그 번호가 있는지만 본다
//     (남의 번호를 보내 봐야 "아무 일 없음"이 돌아온다).
//
// RPC: 다른 PC의 함수를 부르는 네트워크 메시지. 함수 이름은 꼭 Rpc로 끝나야 한다 (Netcode 규칙).
// =============================================================================
using Unity.Netcode;
using UnityEngine;

public class HallucinationNetworkChannel : NetworkBehaviour, IHallucinationViewSender
{
    private HallucinationAuthority authority;
    private HallucinationView localView;
    // 같은 대원의 몸 (쓰러져 있는지 확인용)
    private NetworkCrewAvatar avatar;

    /// <summary>이 통로가 "참가자 PC의 내 통로"면 true. 이때 만진 것을 방장에게 물어야 한다.</summary>
    public bool IsRemoteClient => IsSpawned && IsOwner && !IsServer;

    public override void OnNetworkSpawn()
    {
        // 씬에서 한 번만 찾는다.
        authority = FindAnyObjectByType<HallucinationAuthority>();
        localView = FindAnyObjectByType<HallucinationView>();
        avatar = GetComponent<NetworkCrewAvatar>();

        // 내 통로면 내 화면에 연결한다 (참가자일 때 만진 것을 이 통로로 보낸다).
        if (IsOwner && localView != null)
        {
            localView.SetNetworkChannel(this);
        }

        // 참가자 PC: 내 대원이 내 PC에 생긴 뒤에 "내 몫 보내 주세요"를 요청한다.
        // 방장이 먼저 보내면 아직 대원이 안 생겨서 받을 곳이 없을 수 있어서, 받을 준비가 된 쪽이 먼저 부른다.
        // (방장 자신의 몫은 같은 PC 화면으로 바로 가므로 요청하지 않는다)
        if (IsOwner && !IsServer)
        {
            RequestViewRpc();
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void RequestViewRpc()
    {
        // 방장 PC: 이 사람 몫의 환각을 정해서 이 통로로 보낸다.
        if (authority != null)
        {
            authority.RegisterRemotePlayer(OwnerClientId, this);
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsOwner && localView != null)
        {
            localView.SetNetworkChannel(null);
        }
        if (IsServer && !IsOwner && authority != null)
        {
            authority.UnregisterRemotePlayer(OwnerClientId);
        }
    }

    // ---------------------------------------------------------------- 방장 → 주인: 보여 줄 목록

    // 방장 PC에서 부른다 (IHallucinationViewSender). 목록을 배열로 풀어서 주인에게만 보낸다.
    // 지역이 시작될 때 사람마다 한 번이라, 여기서 배열을 새로 만드는 것은 성능에 문제가 없다.
    public void SendView(HallucinationViewData data)
    {
        int[] hiddenTrapIds = data.hiddenTrapIds.ToArray();
        int count = data.sightings.Count;
        int[] ids = new int[count];
        byte[] kinds = new byte[count];
        Vector3[] positions = new Vector3[count];
        float[] yaws = new float[count];
        for (int i = 0; i < count; i++)
        {
            Sighting sighting = data.sightings[i];
            ids[i] = sighting.id;
            kinds[i] = (byte)sighting.kind;
            positions[i] = sighting.position;
            yaws[i] = sighting.yawDegrees;
        }
        ReceiveViewRpc(hiddenTrapIds, ids, kinds, positions, yaws, data.additive, data.deepenLevel, data.removedSightingIds.ToArray());
    }

    // SendTo.Owner: 이 대원의 주인 PC에서만 실행된다. 다른 사람 PC로는 가지 않는다.
    [Rpc(SendTo.Owner)]
    private void ReceiveViewRpc(int[] hiddenTrapIds, int[] ids, byte[] kinds, Vector3[] positions, float[] yaws,
        bool additive, byte deepenLevel, int[] removedSightingIds)
    {
        if (localView == null)
        {
            return;
        }
        // 받은 배열을 화면 쪽이 아는 목록 모양으로 되돌린다. 지역 시작 때 한 번이라 새로 만들어도 괜찮다.
        HallucinationViewData data = new HallucinationViewData();
        data.hiddenTrapIds.AddRange(hiddenTrapIds);
        for (int i = 0; i < ids.Length; i++)
        {
            data.sightings.Add(new Sighting(ids[i], (SightingKind)kinds[i], positions[i], yaws[i]));
        }
        data.additive = additive;
        data.deepenLevel = deepenLevel;
        data.removedSightingIds.AddRange(removedSightingIds);
        localView.ApplyView(data);
    }

    // ---------------------------------------------------------------- 주인 → 방장: 만졌어요

    /// <summary>참가자 PC에서 부른다: 이 번호 물체를 만졌다고 방장에게 알린다.</summary>
    public void RequestTouch(int sightingId)
    {
        ReportTouchRpc(sightingId);
    }

    // SendTo.Server: 방장 PC에서만 실행된다. InvokePermission.Owner: 이 대원의 주인만 보낼 수 있다 (남의 통로로 못 보낸다).
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void ReportTouchRpc(int sightingId)
    {
        // 쓰러진 사람은 물체를 만질 수 없다 (쓰러지는 순간 몸이 닿은 것은 무시한다).
        if (authority == null || (avatar != null && avatar.IsDowned))
        {
            return;
        }
        // 누가 보냈는지는 메시지 내용이 아니라 이 통로의 주인(OwnerClientId)으로 안다. 남인 척할 수 없다.
        SightingTouchResult result = authority.ResolveTouch(OwnerClientId, sightingId, out Vector3 _);
        if (result != SightingTouchResult.Nothing)
        {
            ReceiveTouchResultRpc(sightingId, (byte)result);
        }
    }

    // ---------------------------------------------------------------- 랜턴으로 비춰 보기

    /// <summary>참가자 PC에서 부른다: 이 번호 물체에 랜턴을 비췄다고 방장에게 알린다.</summary>
    public void RequestInspect(int sightingId)
    {
        InspectRpc(sightingId);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void InspectRpc(int sightingId)
    {
        if (authority == null || (avatar != null && avatar.IsDowned))
        {
            return;
        }
        // 누가 보냈는지는 이 통로의 주인(OwnerClientId)으로 안다. 결과는 보낸 사람에게만 돌려준다.
        ReceiveInspectRpc(sightingId, authority.ResolveInspect(OwnerClientId, sightingId));
    }

    [Rpc(SendTo.Owner)]
    private void ReceiveInspectRpc(int sightingId, byte result)
    {
        if (localView != null)
        {
            localView.ApplyInspectResult(sightingId, result);
        }
    }

    // ---------------------------------------------------------------- 방장 → 주인: 판정 결과

    [Rpc(SendTo.Owner)]
    private void ReceiveTouchResultRpc(int sightingId, byte result)
    {
        if (localView != null)
        {
            localView.ApplyNetworkTouchResult(sightingId, (SightingTouchResult)result);
        }
    }

    // ---------------------------------------------------------------- 야영지 지도 탁자

    /// <summary>참가자 PC: 지도 탁자를 썼다고 방장에게 알린다 (정답은 방장 PC에만 있다).</summary>
    public void RequestCampReveal()
    {
        CampRevealRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void CampRevealRpc()
    {
        if (authority == null || (avatar != null && avatar.IsDowned))
        {
            return;
        }
        CampRevealOutcome outcome = authority.ResolveCampReveal(OwnerClientId, out int sightingId, out SightingKind kind);
        ReceiveCampRevealRpc((byte)outcome, sightingId, (byte)kind);
    }

    // 결과는 이 사람에게만 간다. 어떤 물체가 가짜였는지는 이 사람 화면 몫의 번호뿐이다.
    [Rpc(SendTo.Owner)]
    private void ReceiveCampRevealRpc(byte outcome, int sightingId, byte kind)
    {
        if (localView != null)
        {
            localView.ApplyCampRevealResult(outcome, sightingId, kind);
        }
    }
}
