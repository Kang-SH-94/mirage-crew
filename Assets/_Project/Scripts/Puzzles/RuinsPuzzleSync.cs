// =============================================================================
// RuinsPuzzleSync.cs
// 역할: 유적 퍼즐(발판 돌문, 가면 다이얼 사당, 미는 돌)을 여럿이 할 때 모든 PC가 같은 모습을 보게 맞춘다.
//   - 혼자 하기·방장 PC: 직접 판정한다. 문이 열리거나 다이얼이 돌면 참가자 모두에게 알린다.
//   - 참가자 PC: 다이얼을 돌리거나 발판 문이 열린 것을 보면 방장에게 알리고, 방장이 보낸 결과로 화면을 맞춘다.
//   - 가면 다이얼 힌트: 정답과 "누가 환각인지"는 방장 PC만 안다. 방장이 사람마다 볼 힌트를 정해 그 사람에게만 보낸다
//     (CLAUDE.md 7번: 숨겨진 정보는 서버만 아는 값).
// 붙이는 곳: 유적의 "Puzzles" 오브젝트 (유적 퍼즐 빌더가 만든다). 씬에 하나.
//
// 왜 필요했나 (테스트 전 점검에서 찾은 버그): 예전에는 PC마다 따로 정답을 뽑고 따로 판정해서,
//   여럿이 하면 사람마다 정답이 달랐고, 다이얼·문·미는 돌이 각자 화면에서만 움직였다.
// 네트워크로 주고받는 일은 PuzzleNetworkChannel(각 대원 프리팹에 붙음)이 맡는다.
// 비용: 일이 생길 때만 움직인다 (Update 없음).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class RuinsPuzzleSync : MonoBehaviour
{
    // 문 번호 (네트워크로 보내는 값)
    public const int GateDoorId = 0;   // 계단 위 발판 돌문
    public const int ShrineDoorId = 1; // 구덩이 사당 돌문

    [SerializeField, Tooltip("문들. 0 = 발판 돌문, 1 = 사당 돌문")]
    private SlidingStoneDoor[] doors;

    [SerializeField, Tooltip("가면 다이얼 퍼즐 (정답 판정과 힌트)")]
    private MaskDialPuzzle dialPuzzle;

    [SerializeField, Tooltip("미는 돌들 (여럿이 할 때 멈춘 자리를 서로 맞춘다)")]
    private PuzzleWeight[] weights;

    private NetworkSessionLauncher launcher;
    private readonly List<PuzzleNetworkChannel> channels = new List<PuzzleNetworkChannel>(8);
    private PuzzleNetworkChannel localChannel;

    /// <summary>남의 방에 들어간 참가자 PC인지. 참가자는 판정하지 않고 방장 결과를 따른다.</summary>
    public bool IsClientMode => launcher != null
        && (launcher.State == NetworkSessionLauncher.SessionState.Client
            || launcher.State == NetworkSessionLauncher.SessionState.Connecting);

    private void Awake()
    {
        launcher = FindAnyObjectByType<NetworkSessionLauncher>();
        for (int i = 0; weights != null && i < weights.Length; i++)
        {
            if (weights[i] != null)
            {
                weights[i].Setup(this, i);
            }
        }
    }

    // =====================================================================================
    // 이 PC에서 일어난 일 (부탁 또는 판정)
    // =====================================================================================

    /// <summary>이 PC에서 문이 열릴 조건이 됐다 (발판 둘이 눌림 등). 혼자·방장이면 열고 알리고, 참가자면 방장에게 알린다.</summary>
    public void ReportDoorOpened(int doorId)
    {
        if (IsClientMode)
        {
            OpenDoorLocally(doorId); // 내 화면은 바로 연다 (기다리지 않게). 방장이 모두에게 다시 알린다.
            if (localChannel != null)
            {
                localChannel.RequestOpenDoor(doorId);
            }
            return;
        }
        ServerOpenDoor(doorId);
    }

    /// <summary>이 PC 사람이 다이얼을 한 칸 돌렸다 (돌린 뒤 무늬 번호). 참가자면 방장에게 부탁한다.</summary>
    public void ReportDialTurned(int slot, int newSymbol)
    {
        if (IsClientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestTurnDial(slot);
            }
            return;
        }
        BroadcastDial(slot, newSymbol);
    }

    /// <summary>이 PC 사람이 민 돌이 멈췄다. 다른 PC들의 같은 돌을 이 자리로 옮긴다.</summary>
    public void ReportWeightRested(int index, Vector3 position, float yaw)
    {
        if (IsClientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestWeightRest(index, position, yaw);
            }
            return;
        }
        if (localChannel != null)
        {
            localChannel.BroadcastWeightRest(index, position, yaw);
        }
    }

    // =====================================================================================
    // 방장(혼자 하기 포함)만 하는 일
    // =====================================================================================

    public void ServerOpenDoor(int doorId)
    {
        if (!IsValidDoor(doorId) || doors[doorId].IsOpen)
        {
            return;
        }
        OpenDoorLocally(doorId);
        if (localChannel != null)
        {
            localChannel.BroadcastDoorOpened(doorId);
        }
    }

    /// <summary>참가자가 다이얼을 돌려 달라고 했다: 방장 다이얼을 한 칸 돌리고 결과 무늬를 모두에게 알린다.</summary>
    public void ServerTurnDial(int slot)
    {
        if (dialPuzzle == null || IsClientMode)
        {
            return;
        }
        MaskDial dial = dialPuzzle.GetDial(slot);
        if (dial == null)
        {
            return;
        }
        int symbol = MaskDialRules.NextSymbol(dial.Symbol);
        dial.ApplySymbol(symbol); // 방장 화면에서도 돈다. 다 돌면 퍼즐이 정답인지 본다.
        BroadcastDial(slot, symbol);
    }

    public void ServerWeightRested(int index, Vector3 position, float yaw)
    {
        ApplyWeightRest(index, position, yaw);
        if (localChannel != null)
        {
            localChannel.BroadcastWeightRest(index, position, yaw);
        }
    }

    /// <summary>방장: 들어온 사람에게 지금 상태(다이얼 무늬, 열린 문, 그 사람의 힌트)를 보낸다.</summary>
    public void ServerSendSnapshotTo(PuzzleNetworkChannel channel)
    {
        if (IsClientMode || channel == null)
        {
            return;
        }
        int[] symbols = dialPuzzle != null ? dialPuzzle.GetDialSymbols() : new int[0];
        bool gateOpen = IsValidDoor(GateDoorId) && doors[GateDoorId].IsOpen;
        bool shrineOpen = IsValidDoor(ShrineDoorId) && doors[ShrineDoorId].IsOpen;
        channel.SendSnapshotToOwner(symbols, gateOpen, shrineOpen);
        SendHintTo(channel);
    }

    /// <summary>방장: 모든 참가자에게 각자의 힌트를 다시 보낸다 (지역이 시작돼 환각이 새로 정해졌을 때).</summary>
    public void ServerSendHintsToAll()
    {
        if (IsClientMode)
        {
            return;
        }
        for (int i = 0; i < channels.Count; i++)
        {
            if (channels[i] != null && !channels[i].IsLocalOwner)
            {
                SendHintTo(channels[i]);
            }
        }
    }

    private void SendHintTo(PuzzleNetworkChannel channel)
    {
        if (dialPuzzle == null || channel.IsLocalOwner)
        {
            return; // 방장 자신의 힌트는 MaskDialPuzzle이 직접 석판에 보여 준다
        }
        channel.SendHintToOwner(dialPuzzle.ServerHintFor(channel.OwnerClientId));
    }

    private void BroadcastDial(int slot, int symbol)
    {
        if (localChannel != null)
        {
            localChannel.BroadcastDialSymbol(slot, symbol);
        }
    }

    // =====================================================================================
    // 방장이 보낸 결과를 화면에 맞추기 (참가자 PC)
    // =====================================================================================

    public void ApplyDoorOpened(int doorId)
    {
        OpenDoorLocally(doorId);
    }

    public void ApplyDialSymbol(int slot, int symbol)
    {
        if (dialPuzzle == null)
        {
            return;
        }
        MaskDial dial = dialPuzzle.GetDial(slot);
        if (dial != null)
        {
            dial.ApplySymbol(symbol);
        }
    }

    public void ApplyHint(int[] symbols)
    {
        if (dialPuzzle != null)
        {
            dialPuzzle.ShowReceivedHint(symbols);
        }
    }

    public void ApplySnapshot(int[] dialSymbols, bool gateOpen, bool shrineOpen)
    {
        for (int i = 0; dialSymbols != null && i < dialSymbols.Length; i++)
        {
            ApplyDialSymbol(i, dialSymbols[i]);
        }
        if (gateOpen)
        {
            OpenDoorLocally(GateDoorId);
        }
        if (shrineOpen)
        {
            OpenDoorLocally(ShrineDoorId);
        }
    }

    public void ApplyWeightRest(int index, Vector3 position, float yaw)
    {
        if (weights != null && index >= 0 && index < weights.Length && weights[index] != null)
        {
            weights[index].MoveTo(position, yaw);
        }
    }

    // =====================================================================================
    // 통로 등록 (PuzzleNetworkChannel이 부른다)
    // =====================================================================================

    public void RegisterChannel(PuzzleNetworkChannel channel)
    {
        if (!channels.Contains(channel))
        {
            channels.Add(channel);
        }
        if (channel.IsLocalOwner)
        {
            localChannel = channel;
        }
        else if (!IsClientMode)
        {
            SendHintTo(channel); // 방장 PC: 새로 들어온 사람의 힌트
        }
    }

    public void UnregisterChannel(PuzzleNetworkChannel channel)
    {
        channels.Remove(channel);
        if (localChannel == channel)
        {
            localChannel = null;
        }
    }

    private void OpenDoorLocally(int doorId)
    {
        if (!IsValidDoor(doorId))
        {
            return;
        }
        doors[doorId].Open();
        if (doorId == ShrineDoorId && dialPuzzle != null)
        {
            dialPuzzle.MarkSolved(); // 참가자 PC: 다이얼을 더 돌리지 못하게
        }
    }

    private bool IsValidDoor(int doorId)
    {
        return doors != null && doorId >= 0 && doorId < doors.Length && doors[doorId] != null;
    }
}
