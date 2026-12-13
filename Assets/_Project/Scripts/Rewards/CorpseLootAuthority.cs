// =============================================================================
// CorpseLootAuthority.cs
// 역할: "쓰러진 대원의 배낭 뒤지기"의 서버 역할. 멀티에서는 죽어도 끝이 아니라서, 남은 대원이 시체의 도구·보물을 가져갈 수 있다.
//       - 쓰러진 사람 PC가 "내 도구 가방은 이렇다"를 방장에게 알린다 (몸과 함께 땅에 남는다. 쓰러진 사람의 가방은 비워진다).
//       - 뒤지기를 마친 사람이 열어 보기를 요청하면, 방장이 거리·생존 여부를 보고 내용을 그 사람에게만 보낸다.
//       - 가져가기 요청은 방장이 한 번 더 확인한다. 도구는 시체 개수표(CorpseBag)에서, 보물은 서버 장부에서 옮긴다.
// 붙이는 곳: 씬의 RewardSystem 오브젝트 (보상 시스템 만들기 도구가 PickpocketAuthority 옆에 붙인다).
//
// 누가 무엇을 모르게 되나 (CLAUDE.md 0번, 7번):
//   - 시체의 내용은 뒤지기를 마친 사람에게만 간다. 남은 대원들은 누가 뒤졌는지·무엇을 가져갔는지 모른다
//     (몸을 숙이는 모습을 봤다면 알 수 있다 → 목격자). "내 가방에 있던 붕대가 왜 없지?"는 쓰러진 사람도 모른다.
//   - 보물은 서버 장부의 값이라 가방 화면을 고쳐도 속일 수 없다. 가져가는 사람의 가방이 가득이면 장부도 옮기지 않는다.
// 이번에 빠진 것: 소매치기 장갑(방장이 센다)과 작은 유물은 시체에 남지 않는다. 혼자 하기에서는 남은 대원이 없어 쓰이지 않는다.
// 성능: 쓰러졌을 때와 요청이 올 때만 일한다. Update가 없다.
// =============================================================================
using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class CorpseLootAuthority : MonoBehaviour
{
    private sealed class Corpse
    {
        public CorpseBag bag;
        public Vector3 position; // 쓰러진 자리 (손 닿는 거리를 잴 기준)
    }

    [SerializeField, Tooltip("뒤지는 시간(초)과 손 닿는 거리")]
    private CorpseSearchRules rules = new CorpseSearchRules();

    [SerializeField, Range(0f, 2f), Tooltip("방장 판정에서 손 닿는 거리를 봐주는 폭 (미터)")]
    private float serverReachSlack = 0.8f;

    [Header("연결 (보상 시스템 만들기 도구가 채운다)")]
    [SerializeField, Tooltip("보상 서버 역할. 사람 번호와 보물 장부를 여기서 읽는다")]
    private RewardAuthority rewards;

    /// <summary>화면 쪽(CorpseLootTarget)이 같은 규칙(뒤지는 시간)을 읽는다</summary>
    public CorpseSearchRules Rules => rules;

    /// <summary>뒤지기를 마치고 시체 내용을 받았다 (쓰러진 사람 접속 번호, 종류별 개수). 창이 열린다.</summary>
    public event Action<ulong, int[]> SnapshotReceived;

    /// <summary>가져가기 결과 (쓰러진 사람 접속 번호, 종류, 가져간 개수, 시체에 남은 개수). granted 0 = 못 가져갔다.</summary>
    public event Action<ulong, ItemKind, int, int> TakeResultReceived;

    private readonly Dictionary<ulong, Corpse> corpses = new Dictionary<ulong, Corpse>(RewardAuthority.MaxPlayers);
    private readonly Dictionary<ulong, CorpseLootNetworkChannel> channels = new Dictionary<ulong, CorpseLootNetworkChannel>(RewardAuthority.MaxPlayers);
    private CorpseLootNetworkChannel localChannel;
    private PlayerHealth localHealth;
    private Transform localPlayer;
    private RunDirector director;
    private ExileVoteAuthority exileVote;
    private int[] reportBuffer; // 쓰러질 때 한 번 쓰는 배열 (여러 번 새로 만들지 않는다)
    private int[] snapshotBuffer;

    private bool IsClientMode => rewards != null && rewards.IsClientMode;

    private void Awake()
    {
        reportBuffer = new int[ItemKindInfo.Count];
        snapshotBuffer = new int[ItemKindInfo.Count];
        director = FindAnyObjectByType<RunDirector>(); // 없는 시험 맵도 있다
        exileVote = FindAnyObjectByType<ExileVoteAuthority>();
        localHealth = FindAnyObjectByType<PlayerHealth>(); // 씬의 내 캐릭터 (하나)
        localPlayer = localHealth != null ? localHealth.transform : null;
    }

    private void OnEnable()
    {
        if (localHealth != null)
        {
            localHealth.Died += OnLocalDied;
        }
        if (rewards != null)
        {
            rewards.ServerLedgerReset += ServerClearCorpses; // 처음부터 다시 하면 시체도 없다
        }
    }

    private void OnDisable()
    {
        if (localHealth != null)
        {
            localHealth.Died -= OnLocalDied;
        }
        if (rewards != null)
        {
            rewards.ServerLedgerReset -= ServerClearCorpses;
        }
    }

    // ---------------------------------------------------------------- 쓰러진 사람 PC

    // 내가 쓰러졌다: 도구 가방을 몸과 함께 두고 간다. 방에 들어와 있을 때만 (혼자 하기에는 뒤질 사람이 없다).
    private void OnLocalDied(DeathCause cause)
    {
        NetworkManager network = NetworkManager.Singleton;
        if (cause == DeathCause.Fall || network == null || !network.IsListening || PlayerInventory.Local == null)
        {
            return; // 떨어져 죽으면 몸이 맵 밖이라 남는 시체가 없다
        }
        InventoryData data = PlayerInventory.Local.Data;
        Array.Clear(reportBuffer, 0, reportBuffer.Length);
        for (int i = 1; i < reportBuffer.Length; i++)
        {
            ItemKind kind = (ItemKind)i;
            if (CorpseSearchRules.IsToolKind(kind))
            {
                reportBuffer[i] = data.GetCount(kind);
            }
        }

        if (IsClientMode)
        {
            if (localChannel != null)
            {
                localChannel.ReportBag(reportBuffer);
            }
        }
        else if (localPlayer != null)
        {
            ServerStoreCorpse(rewards.ServerClientIdOfSlot(RewardPlayerSlots.LocalSlot), localPlayer.position, reportBuffer);
        }

        // 쓰러진 사람(유령)의 가방에는 살아 있을 때의 도구가 남지 않는다 (CLAUDE.md 11번).
        // 보물은 서버 장부에 남아 있다가 뒤진 사람에게 옮겨진다. 여기서는 화면 숫자만 비운다.
        for (int i = 1; i < reportBuffer.Length; i++)
        {
            if (reportBuffer[i] > 0)
            {
                data.TryRemove((ItemKind)i, reportBuffer[i]);
            }
        }
        data.ClearLoot();
    }

    // ---------------------------------------------------------------- 요청 (뒤지는 사람 PC)

    /// <summary>뒤지기를 마쳤다: 그 시체의 내용을 보여 달라고 요청한다 (CorpseLootTarget이 부른다).</summary>
    public void RequestOpen(ulong victimClientId)
    {
        if (IsClientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestOpen(victimClientId);
            }
            return;
        }
        if (rewards != null && localPlayer != null)
        {
            ServerOpen(RewardPlayerSlots.LocalSlot, localPlayer.position, victimClientId);
        }
    }

    /// <summary>시체에서 종류 하나를 가져가려고 한다. maxAmount = 내 가방에 남은 자리.</summary>
    public void RequestTake(ulong victimClientId, ItemKind kind, int maxAmount)
    {
        if (IsClientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestTake(victimClientId, (byte)kind, maxAmount);
            }
            return;
        }
        if (rewards != null && localPlayer != null)
        {
            ServerTake(RewardPlayerSlots.LocalSlot, localPlayer.position, victimClientId, kind, maxAmount);
        }
    }

    // ---------------------------------------------------------------- 서버 (방장·혼자 PC)

    /// <summary>방장 PC: 참가자가 쓰러져서 알려 온 도구 가방. 위치는 방장이 아는 그 대원 위치다.</summary>
    public void ServerHandleReport(ulong victimClientId, Vector3 victimPosition, int[] toolCounts)
    {
        if (IsClientMode || rewards == null)
        {
            return;
        }
        ServerStoreCorpse(victimClientId, victimPosition, toolCounts);
    }

    private void ServerStoreCorpse(ulong victimClientId, Vector3 position, int[] toolCounts)
    {
        corpses[victimClientId] = new Corpse { bag = new CorpseBag(toolCounts), position = position };
    }

    private void ServerClearCorpses()
    {
        corpses.Clear();
    }

    public void ServerHandleOpen(ulong looterClientId, Vector3 looterPosition, ulong victimClientId)
    {
        if (IsClientMode || rewards == null)
        {
            return;
        }
        int looterSlot = rewards.ServerSlotOfClient(looterClientId);
        if (looterSlot != RewardPlayerSlots.NoSlot)
        {
            ServerOpen(looterSlot, looterPosition, victimClientId);
        }
    }

    public void ServerHandleTake(ulong looterClientId, Vector3 looterPosition, ulong victimClientId, byte kindValue, int maxAmount)
    {
        if (IsClientMode || rewards == null || !ItemKindInfo.IsValid(kindValue))
        {
            return;
        }
        int looterSlot = rewards.ServerSlotOfClient(looterClientId);
        if (looterSlot != RewardPlayerSlots.NoSlot)
        {
            ServerTake(looterSlot, looterPosition, victimClientId, (ItemKind)kindValue, maxAmount);
        }
    }

    // 뒤질 수 있는지 방장이 한 번 더 본다: 시체가 있고, 내가 살아 있고, 추방되지 않았고, 손이 닿는다. 통과하면 시체와 사람 번호를 돌려준다.
    private bool ServerCheck(int looterSlot, Vector3 looterPosition, ulong victimClientId, out Corpse corpse, out int victimSlot)
    {
        corpse = null;
        victimSlot = rewards.ServerSlotOfClient(victimClientId);
        if (victimSlot == RewardPlayerSlots.NoSlot || victimSlot == looterSlot || !corpses.TryGetValue(victimClientId, out corpse)
            || !IsSlotAlive(looterSlot)
            || (exileVote != null && exileVote.ServerIsSlotExiled(looterSlot)))
        {
            return false;
        }
        Vector3 offset = looterPosition - corpse.position;
        return rules.IsInReach(offset.x, offset.z, serverReachSlack);
    }

    private void ServerOpen(int looterSlot, Vector3 looterPosition, ulong victimClientId)
    {
        if (!ServerCheck(looterSlot, looterPosition, victimClientId, out Corpse corpse, out int victimSlot))
        {
            SendSnapshot(looterSlot, victimClientId, null); // 거절: 빈 내용 대신 "열지 못했다"
            return;
        }
        corpse.bag.CopyTo(snapshotBuffer);
        // 보물 칸은 서버 장부가 센다
        for (int value = ItemKindInfo.FirstLoot; value <= ItemKindInfo.LastLoot; value++)
        {
            snapshotBuffer[value] = rewards.ServerGetLootHeld(victimSlot, (ItemKind)value);
        }
        SendSnapshot(looterSlot, victimClientId, snapshotBuffer);
    }

    private void ServerTake(int looterSlot, Vector3 looterPosition, ulong victimClientId, ItemKind kind, int maxAmount)
    {
        int granted = 0;
        int remaining = 0;
        if (CorpseSearchRules.IsLootableKind(kind)
            && ServerCheck(looterSlot, looterPosition, victimClientId, out Corpse corpse, out int victimSlot))
        {
            if (ItemKindInfo.IsLoot(kind))
            {
                // 보물은 한 번에 하나. 가져가는 사람의 클라이언트 가방에 자리가 있다고 알려 온 경우에만 장부를 옮긴다
                // (장부와 가방 화면이 어긋나지 않게: 예전 "원석이 안 팔리던" 버그).
                if (maxAmount >= 1 && rewards.ServerMoveLoot(victimSlot, looterSlot, kind))
                {
                    granted = 1;
                }
                remaining = rewards.ServerGetLootHeld(victimSlot, kind);
            }
            else
            {
                granted = corpse.bag.Take(kind, maxAmount);
                remaining = corpse.bag.GetCount(kind);
            }
        }
        SendTakeResult(looterSlot, victimClientId, kind, granted, remaining);
    }

    private bool IsSlotAlive(int slot)
    {
        if (director == null)
        {
            return true; // 진행 관리자가 없는 시험 맵
        }
        return slot == RewardPlayerSlots.LocalSlot ? director.IsLocalAlive : director.IsRemoteAlive(rewards.ServerClientIdOfSlot(slot));
    }

    private void SendSnapshot(int looterSlot, ulong victimClientId, int[] counts)
    {
        if (looterSlot == RewardPlayerSlots.LocalSlot)
        {
            ClientReceiveSnapshot(victimClientId, counts);
        }
        else if (channels.TryGetValue(rewards.ServerClientIdOfSlot(looterSlot), out CorpseLootNetworkChannel channel) && channel != null)
        {
            // 네트워크로는 빈 배열을 "거절"로 보낸다 (null은 보낼 수 없다)
            channel.SendSnapshotToOwner(victimClientId, counts != null ? counts : Array.Empty<int>());
        }
    }

    private void SendTakeResult(int looterSlot, ulong victimClientId, ItemKind kind, int granted, int remaining)
    {
        if (looterSlot == RewardPlayerSlots.LocalSlot)
        {
            ClientReceiveTakeResult(victimClientId, (byte)kind, granted, remaining);
        }
        else if (channels.TryGetValue(rewards.ServerClientIdOfSlot(looterSlot), out CorpseLootNetworkChannel channel) && channel != null)
        {
            channel.SendTakeResultToOwner(victimClientId, (byte)kind, granted, remaining);
        }
    }

    // ---------------------------------------------------------------- 이 PC 화면 (뒤지는 사람)

    /// <summary>내용을 받았다. 비어 있거나 길이가 맞지 않으면 "열지 못했다" 안내만 띄운다.</summary>
    public void ClientReceiveSnapshot(ulong victimClientId, int[] counts)
    {
        if (counts == null || counts.Length < ItemKindInfo.Count)
        {
            if (PlayerInventory.Local != null)
            {
                PlayerInventory.Local.ShowNotice("corpse.failed");
            }
            return;
        }
        SnapshotReceived?.Invoke(victimClientId, counts);
    }

    public void ClientReceiveTakeResult(ulong victimClientId, byte kindValue, int granted, int remaining)
    {
        if (!ItemKindInfo.IsValid(kindValue))
        {
            return;
        }
        ItemKind kind = (ItemKind)kindValue;
        PlayerInventory inventory = PlayerInventory.Local;
        if (granted > 0 && inventory != null && inventory.Data.TryAdd(kind, granted, out int added))
        {
            inventory.ShowPickupCard(PlayerInventory.GetItemName(kind) + " +" + added,
                Localization.Get("item." + (int)kind + ".desc"), PlayerInventory.GetItemColor(kind));
        }
        TakeResultReceived?.Invoke(victimClientId, kind, granted, remaining);
    }

    // ---------------------------------------------------------------- 통로 등록

    public void RegisterChannel(CorpseLootNetworkChannel channel)
    {
        channels[channel.OwnerId] = channel;
        if (channel.IsLocalOwner)
        {
            localChannel = channel;
        }
    }

    public void UnregisterChannel(CorpseLootNetworkChannel channel)
    {
        if (channels.TryGetValue(channel.OwnerId, out CorpseLootNetworkChannel known) && known == channel)
        {
            channels.Remove(channel.OwnerId);
        }
        if (localChannel == channel)
        {
            localChannel = null;
        }
        corpses.Remove(channel.OwnerId); // 나간 사람의 시체는 사라진다
    }
}
