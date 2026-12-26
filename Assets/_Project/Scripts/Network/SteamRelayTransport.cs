// =============================================================================
// SteamRelayTransport.cs
// 역할: 네트워크 데이터를 Steam 중계망(Steam Datagram Relay)으로 주고받는 통로.
//       친구가 공유기 뒤에 있어도 포트 열기 같은 설정 없이 붙고, 상대에게 내 IP 주소가 보이지 않는다. 무료다.
// 붙이는 곳: 씬의 "NetworkManager" 오브젝트 (맵 빌더가 붙인다). Steam 방(SteamLobbyService)이 쓸 때만 켜진다.
//
// 출처: Unity "multiplayer-community-contributions"의 Facepunch Transport (MIT 라이선스)를 우리 게임에 맞게 고쳤다.
//   Copyright (c) 2021 Unity Technologies. 원본: https://github.com/Unity-Technologies/multiplayer-community-contributions
//   고친 점:
//   - Steam 켜기·끄기는 SteamBootstrap이 맡는다 (원본은 방을 나갈 때 Steam까지 꺼서 초대를 못 받았다)
//   - 접속할 방장 Steam 번호는 SteamLobbyService가 넣는다
//   - 로그를 줄이고 한국어 주석을 달았다
//
// 받은 데이터는 미리 만든 바구니(payloadBuffer)에 복사해서 넘긴다. 메시지마다 새 메모리를 만들지 않으려고.
// =============================================================================
using System;
using System.Collections.Generic;
using Steamworks;
using Steamworks.Data;
using System.Runtime.InteropServices;
// Connection: Steamworks.Data와 Unity.Netcode(3.x) 둘 다 같은 이름이 있어서, 이 파일에서는 항상 전체 이름(Steamworks.Data.Connection)으로 쓴다.
using Unity.Netcode;
using UnityEngine;

// IConnectionManager = "내가 참가자일 때 방장과의 연결" 알림을 받는 약속
// ISocketManager     = "내가 방장일 때 여러 참가자 연결" 알림을 받는 약속
public class SteamRelayTransport : NetworkTransport, IConnectionManager, ISocketManager
{
    /// <summary>참가할 방장의 Steam 번호. SteamLobbyService가 방에 들어간 뒤 넣는다.</summary>
    public ulong TargetSteamId { get; set; }

    // 방장은 0번. 참가자들은 Steam이 붙여 주는 연결 번호를 그대로 쓴다.
    public override ulong ServerClientId => 0;

    private ConnectionManager clientConnection;   // 참가자일 때: 방장과의 연결 하나
    private SocketManager hostSocket;             // 방장일 때: 참가자들을 받는 소켓
    private readonly Dictionary<ulong, Steamworks.Data.Connection> connectedClients = new Dictionary<ulong, Steamworks.Data.Connection>();

    // 받은 데이터를 담을 바구니. 더 큰 메시지가 오면 그때만 키운다.
    private byte[] payloadBuffer = new byte[4096];

    // ---------------------------------------------------------------- NetworkTransport (Netcode가 부르는 함수)

    public override void Initialize(NetworkManager networkManager = null)
    {
        connectedClients.Clear();
    }

    public override bool StartServer()
    {
        if (!SteamClient.IsValid)
        {
            Debug.LogWarning("[SteamRelayTransport] Steam이 연결되어 있지 않아 방을 열 수 없습니다.");
            return false;
        }
        // 내 Steam 번호로 찾아오는 연결을 받는 중계 소켓을 연다.
        hostSocket = SteamNetworkingSockets.CreateRelaySocket<SocketManager>();
        hostSocket.Interface = this;
        return true;
    }

    public override bool StartClient()
    {
        if (!SteamClient.IsValid || TargetSteamId == 0)
        {
            Debug.LogWarning("[SteamRelayTransport] Steam이 없거나 방장 Steam 번호가 비어 있어 참가할 수 없습니다.");
            return false;
        }
        clientConnection = SteamNetworkingSockets.ConnectRelay<ConnectionManager>(TargetSteamId);
        clientConnection.Interface = this;
        return true;
    }

    public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery networkDelivery)
    {
        SendType sendType = ToSendType(networkDelivery);
        if (clientId == ServerClientId)
        {
            if (clientConnection != null)
            {
                clientConnection.Connection.SendMessage(payload.Array, payload.Offset, payload.Count, sendType);
            }
        }
        else if (connectedClients.TryGetValue(clientId, out Steamworks.Data.Connection connection))
        {
            connection.SendMessage(payload.Array, payload.Offset, payload.Count, sendType);
        }
    }

    // Netcode가 매 프레임 "새 소식 있어?" 하고 부른다. Steam 쪽 받은 편지함을 비우면
    // 아래 OnConnected/OnMessage 등이 불리면서 Netcode에 바로 알려 준다(InvokeOnTransportEvent).
    public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float receiveTime)
    {
        if (clientConnection != null)
        {
            clientConnection.Receive();
        }
        if (hostSocket != null)
        {
            hostSocket.Receive();
        }
        clientId = 0;
        payload = default(ArraySegment<byte>);
        receiveTime = Time.realtimeSinceStartup;
        return NetworkEvent.Nothing;
    }

    public override void DisconnectRemoteClient(ulong clientId)
    {
        if (connectedClients.TryGetValue(clientId, out Steamworks.Data.Connection connection))
        {
            connection.Flush(); // 보내던 것은 마저 보내고 끊는다
            connection.Close();
            connectedClients.Remove(clientId);
        }
    }

    public override void DisconnectLocalClient()
    {
        if (clientConnection != null)
        {
            clientConnection.Connection.Close();
        }
    }

    // 왕복 시간(핑). 지금은 쓰지 않아서 0을 돌려준다.
    public override ulong GetCurrentRtt(ulong clientId)
    {
        return 0;
    }

    public override void Shutdown()
    {
        // Steam 자체는 끄지 않는다 (SteamBootstrap이 게임 끝날 때 끈다). 연결만 닫는다.
        if (clientConnection != null)
        {
            clientConnection.Close();
            clientConnection = null;
        }
        if (hostSocket != null)
        {
            hostSocket.Close();
            hostSocket = null;
        }
        connectedClients.Clear();
    }

    // ---------------------------------------------------------------- 참가자일 때 (IConnectionManager)

    void IConnectionManager.OnConnecting(ConnectionInfo info)
    {
    }

    void IConnectionManager.OnConnected(ConnectionInfo info)
    {
        InvokeOnTransportEvent(NetworkEvent.Connect, ServerClientId, default(ArraySegment<byte>), Time.realtimeSinceStartup);
    }

    void IConnectionManager.OnDisconnected(ConnectionInfo info)
    {
        InvokeOnTransportEvent(NetworkEvent.Disconnect, ServerClientId, default(ArraySegment<byte>), Time.realtimeSinceStartup);
    }

    void IConnectionManager.OnMessage(IntPtr data, int size, long messageNum, long recvTime, int channel)
    {
        InvokeOnTransportEvent(NetworkEvent.Data, ServerClientId, CopyToBuffer(data, size), Time.realtimeSinceStartup);
    }

    // ---------------------------------------------------------------- 방장일 때 (ISocketManager)

    void ISocketManager.OnConnecting(Steamworks.Data.Connection connection, ConnectionInfo info)
    {
        // 인원 제한(8명)은 Netcode의 접속 승인(NetworkSessionLauncher)과 Steam 방 최대 인원이 맡는다. 여기서는 받는다.
        connection.Accept();
    }

    void ISocketManager.OnConnected(Steamworks.Data.Connection connection, ConnectionInfo info)
    {
        ulong clientId = connection.Id;
        if (connectedClients.ContainsKey(clientId))
        {
            return;
        }
        connectedClients.Add(clientId, connection);
        InvokeOnTransportEvent(NetworkEvent.Connect, clientId, default(ArraySegment<byte>), Time.realtimeSinceStartup);
    }

    void ISocketManager.OnDisconnected(Steamworks.Data.Connection connection, ConnectionInfo info)
    {
        ulong clientId = connection.Id;
        if (connectedClients.Remove(clientId))
        {
            InvokeOnTransportEvent(NetworkEvent.Disconnect, clientId, default(ArraySegment<byte>), Time.realtimeSinceStartup);
        }
    }

    void ISocketManager.OnMessage(Steamworks.Data.Connection connection, NetIdentity identity, IntPtr data, int size, long messageNum, long recvTime, int channel)
    {
        InvokeOnTransportEvent(NetworkEvent.Data, connection.Id, CopyToBuffer(data, size), Time.realtimeSinceStartup);
    }

    // ---------------------------------------------------------------- 도움 함수

    // Steam이 준 메모리 위치(IntPtr)의 데이터를 우리 바구니로 복사한다.
    // Marshal.Copy: C# 바깥(Steam) 메모리를 C# 배열로 옮기는 기본 함수. unsafe 설정 없이 쓸 수 있고 새 메모리를 만들지 않는다.
    private ArraySegment<byte> CopyToBuffer(IntPtr data, int size)
    {
        if (payloadBuffer.Length < size)
        {
            payloadBuffer = new byte[Math.Max(payloadBuffer.Length * 2, size)];
        }
        Marshal.Copy(data, payloadBuffer, 0, size);
        return new ArraySegment<byte>(payloadBuffer, 0, size);
    }

    // Netcode의 "보내는 방식"을 Steam의 방식으로 바꾼다. 반드시 도착해야 하면 Reliable, 버려져도 되면 Unreliable.
    private static SendType ToSendType(NetworkDelivery delivery)
    {
        switch (delivery)
        {
            case NetworkDelivery.Unreliable:
            case NetworkDelivery.UnreliableSequenced:
                return SendType.Unreliable;
            default:
                return SendType.Reliable;
        }
    }
}
