// =============================================================================
// RewardAuthority.cs
// 역할: 보상의 "서버 역할". 보상 장부(RewardLedger)를 혼자 들고, 줍기·상자·유물 요청이 규칙에 맞는지 판정한다.
//       상자 속 금액, 각자의 주머니 잔액과 기여도는 여기서만 알고, 해당하는 사람에게만 알려 준다.
//       판이 끝나면(탈출) 모두의 돈과 기여도를 한 번에 공개하고 순위를 매긴다.
// 붙이는 곳: 씬의 RewardSystem 오브젝트 (맵 빌더가 만든다). 지역마다 하나.
//
// 멀티플레이에서 하는 일 (방장 방식: 방장 PC가 서버 역할):
//   - 혼자 하기·방장 PC: 장부를 들고 직접 판정한다. 사람마다 장부 칸(0~7)이 있고, 0번은 이 PC의 나다.
//   - 참가자 PC: 장부를 쓰지 않는다. 아래 Try... 함수가 불리면 내 통로(RewardNetworkChannel)로 방장 PC에 "요청"만 보낸다.
//     화면은 먼저 움직이고(빠른 반응), 돈은 방장 PC가 인정한 뒤에 "내 잔액"으로 들어온다.
//   - 방장(사람)이 정하는 것은 하나도 없다. 판정은 이 코드가 규칙대로 자동으로 한다.
//
// 누가 무엇을 받나 (CLAUDE.md 7번: 숨겨진 정보는 알아야 하는 사람에게만):
//   - 내 잔액, 내가 연 상자 금액  → 나에게만
//   - "몇 번 보물이 주워졌다", "몇 번 상자가 열렸다", "유물을 누가 들었다/어디 놓였다" → 모두에게 (금액 없음)
//   - 판 끝 결과(모두의 돈·기여도)  → 모두에게, 판이 끝났을 때 한 번
//
// 화면 쪽 스크립트(TreasurePickup, RewardChest, HeavyRelic)는 번호(id)만 들고 있고, 금액을 모른다.
// =============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

public class RewardAuthority : MonoBehaviour
{
    // 한 방 최대 인원 (방장 포함). 장부를 처음부터 이 칸 수로 만들어 둔다.
    public const int MaxPlayers = 8;

    [Header("규칙")]
    [SerializeField, Tooltip("보물 종류별 값, 상자 금액 범위, 유물 값, 기여도, 상자 여는 시간")]
    private RewardRules rules = new RewardRules();

    [SerializeField, Tooltip("0이면 지역마다 무작위. 0이 아니면 이 숫자로 상자 금액을 고정 (버그를 똑같이 다시 볼 때)")]
    private int fixedSeed = 0;

    [Header("이 지역 (맵 빌더가 채운다)")]
    [SerializeField, Tooltip("줍는 보물의 종류. 순서 번호가 보물의 번호(id)다. 금액은 종류로 정해진다")]
    private LootKind[] pickupKinds;

    [SerializeField, Tooltip("상자 개수")]
    private int chestCount;

    [SerializeField, Tooltip("유물 번호별 종류 (고대 유물 네 가지). 비어 있으면 번호 순서대로 돌아가며 정한다")]
    private RelicKind[] relicKinds;

    [SerializeField, Tooltip("환각 서버 역할. 유물의 속삭임(숨겨진 정보)을 물어볼 때 쓴다. 없으면 속삭임이 없다")]
    private HallucinationAuthority hallucination;

    [Header("심리전 도구 (신호탄·위조 표식·진실의 가루)")]
    [SerializeField, Min(0f), Tooltip("신호탄을 쏠 수 있는 최대 거리 (미터). 방장 PC가 쓴 사람의 실제 위치와 비교해서 이보다 멀면 거절한다")]
    private float flareMaxDistance = 45f;

    [SerializeField, Min(0f), Tooltip("위조 표식은 쓴 사람의 발치에서 이 거리(미터) 안에만 세울 수 있다")]
    private float markerMaxDistance = 4f;

    [SerializeField, Min(0f), Tooltip("심리전 도구를 같은 사람이 다시 쓸 수 있을 때까지 걸리는 시간 (초). 신호로 화면을 뒤덮는 것을 막는다")]
    private float signalCooldownSeconds = 4f;

    [Header("무거운 유물")]
    [SerializeField, Tooltip("무거운 유물 개수")]
    private int relicCount;

    [SerializeField, Tooltip("유물을 내려놓으면 돈과 기여도가 되는 캠프의 가운데")]
    private Transform campCenter;
    // 개인 이동 원정에서 등록하는 모든 캠프 (SetAllCamps). 한 방향 진행에서는 비어 있다.
    private Transform[] allCampCenters = new Transform[0];
    private float[] allCampRadii = new float[0];

    [SerializeField, Tooltip("캠프 반지름 (미터). 이 안에 유물을 내려놓아야 한다")]
    private float campRadius = 6f;

    [Header("멀티 판정")]
    [SerializeField, Tooltip("참가자가 \"캠프에 내려놓았다\"고 보낸 자리와 그 사람의 실제 위치가 이만큼(미터)까지 달라도 인정한다. " +
                             "너무 크면 멀리서 캠프에 놓았다고 속일 수 있다")]
    private float deliverPositionTolerance = 3f;

    [Header("연결")]
    [SerializeField, Tooltip("이 PC 플레이어의 지갑 (잔액을 보여 주는 곳)")]
    private PlayerWallet localWallet;

    [SerializeField, Tooltip("판 끝 결과 화면")]
    private RunResultsView resultsView;

    // 상자를 열었을 때 "연 사람에게만" 금액을 알린다. 넘겨주는 값: (플레이어 번호, 금액)
    // 이 PC의 나는 언제나 0번이라, 화면(ChestLootPopup)은 0번에게 온 것만 보여 준다.
    public event Action<int, int> ChestLootRevealed;

    // 이 PC의 내가 무엇을 얻었는지 화면에 알린다 (번역표 키, 예: "loot.RoughGem"). 금액은 지갑 변화로 따로 보인다.
    // 무엇을 주웠는지는 숨은 정보가 아니다 (남도 내가 줍는 모습을 본다). 금액만 숨긴다.
    public event Action<string> LocalLootFound;

    // ---- 서버 역할끼리만 쓰는 소식 (비밀 의뢰 ContractAuthority가 듣는다). 혼자 하기·방장 PC에서만 일어난다 ----
    // 장부 칸이 생겼다(사람이 들어옴) / 사라졌다(나감). 넘겨주는 값: 장부 칸 번호
    public event Action<int> ServerSlotJoined;
    public event Action<int> ServerSlotLeft;
    // 판정이 끝난 일 (장부 칸, 무슨 일, 몇 개). 보물 줍기는 종류별로 알린다.
    public event Action<int, ContractEvent, int> ServerActivity;
    // 판 끝 순위를 매기기 직전. 이때 의뢰 성공 기여도를 더해야 순위에 들어간다.
    public event Action ServerRunEnding;
    // 장부를 새로 만들었다 (처음, 판 다시 시작, 남의 방에서 나옴). 의뢰도 처음부터.
    public event Action ServerLedgerReset;

    // 번역표 키를 미리 만들어 둔다 (주울 때마다 문자열을 합치지 않게)
    private static readonly string[] LootKindKeys = { "loot.OldCoins", "loot.ExplorerPouch", "loot.RoughGem", "loot.IdolFragment" };
    private const string RelicDeliveredKey = "loot.relicDelivered";

    // ---- 서버(혼자 하기·방장)만 쓰는 값 ----
    private RewardLedger ledger;
    private RewardPlayerSlots slots;
    // 참가자 통로: 접속 번호 → 그 사람 통로. 그 사람에게만 보낼 메시지(잔액, 상자 금액, 거절)에 쓴다.
    private readonly Dictionary<ulong, RewardNetworkChannel> remoteChannels = new Dictionary<ulong, RewardNetworkChannel>(MaxPlayers);
    // 재사용하는 배열 (판 끝, 나간 사람 유물 정리)
    private int[] ranking;
    private int[] resultMoney;
    private int[] resultContribution;
    private int[] releasedRelicBuffer;

    // ---- 모든 PC가 쓰는 값 ----
    private RewardWorldSync world;
    private NetworkSessionLauncher launcher;
    // 이 PC 주인의 통로 (방에 있을 때만). 참가자는 요청을 보내고, 방장은 모두에게 알리는 데 쓴다.
    private RewardNetworkChannel localChannel;
    private bool clientMode;

    /// <summary>상자를 열 때 눌러야 하는 시간. 화면 쪽 진행 막대에 쓴다 (공개해도 되는 값).</summary>
    public float ChestOpenSeconds => rules.ChestOpenSeconds;

    /// <summary>참가자 PC면 true. 이때는 판정하지 않고 방장 PC에 요청만 보낸다.</summary>
    public bool IsClientMode => clientMode;

    // 심리전 도구 쿨다운 (자리마다). 방장 PC만 쓴다.
    private SignalCooldown signalCooldown;

    // 방장일 때만 "모두에게 알리기"를 한다. 혼자 하기에서는 알릴 사람이 없다.
    private RewardNetworkChannel Broadcaster =>
        launcher != null && launcher.State == NetworkSessionLauncher.SessionState.Host ? localChannel : null;

    // 이 PC의 접속 번호. 모두에게 오는 소식 중 "내가 한 일"을 걸러 내는 데 쓴다.
    private static ulong LocalClientId =>
        Unity.Netcode.NetworkManager.Singleton != null ? Unity.Netcode.NetworkManager.Singleton.LocalClientId : 0;

    private void Awake()
    {
        // Awake에서 만드는 이유: 다른 스크립트의 Start(물체 등록)가 이걸 써도 이미 만들어져 있게.
        launcher = FindAnyObjectByType<NetworkSessionLauncher>();
        CreateLedger();
        world = new RewardWorldSync(pickupKinds != null ? pickupKinds.Length : 0, chestCount, relicCount);
        ranking = new int[MaxPlayers];
        resultMoney = new int[MaxPlayers];
        resultContribution = new int[MaxPlayers];
        releasedRelicBuffer = new int[Mathf.Max(1, relicCount)];
    }

    private void OnEnable()
    {
        if (launcher != null)
        {
            launcher.StateChanged += HandleSessionStateChanged;
        }
    }

    private void OnDisable()
    {
        if (launcher != null)
        {
            launcher.StateChanged -= HandleSessionStateChanged;
        }
    }

    // 장부를 새로 만든다 (처음, 그리고 남의 방에서 나와 혼자 하기로 돌아올 때).
    private void CreateLedger()
    {
        int seed = fixedSeed != 0 ? fixedSeed : UnityEngine.Random.Range(1, int.MaxValue);
        ledger = new RewardLedger(rules, MaxPlayers, pickupKinds, chestCount, relicCount, seed);
        // 방장의 접속 번호는 Netcode에서 언제나 0이다 (NetworkManager.ServerClientId).
        slots = new RewardPlayerSlots(MaxPlayers, 0);
        relicProgress = new RelicProgress(BuildRelicKinds());
        signalCooldown = new SignalCooldown(MaxPlayers);
        ServerLedgerReset?.Invoke();
    }

    // 유물 번호별 종류. 맵 빌더가 정해 준 값이 있으면 그것을, 모자라는 번호는 순서대로 돌아가며 채운다.
    private RelicKind[] BuildRelicKinds()
    {
        RelicKind[] result = new RelicKind[relicCount];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = relicKinds != null && i < relicKinds.Length ? relicKinds[i] : RelicRules.KindForIndex(i);
        }
        return result;
    }

    // ---------------------------------------------------------------- 네트워크 상태가 바뀔 때

    private void HandleSessionStateChanged(NetworkSessionLauncher.SessionState state)
    {
        bool nowClient = state == NetworkSessionLauncher.SessionState.Client
                         || state == NetworkSessionLauncher.SessionState.Connecting;

        if (nowClient && !clientMode)
        {
            // 남의 방에 들어간다: 내 PC의 보상 진행은 버리고, 방장 PC가 보내 줄 현재 상태를 기다린다.
            clientMode = true;
            world.ResetAll();
            SetLocalMoney(0);
        }
        else if (!nowClient && clientMode)
        {
            // 남의 방에서 나와 혼자 하기로: 새 판처럼 처음부터.
            clientMode = false;
            localChannel = null;
            CreateLedger();
            world.ResetAll();
            SetLocalMoney(0);
        }
        else if (state == NetworkSessionLauncher.SessionState.Offline)
        {
            // 내가 연 방이 닫혔다: 참가자들은 모두 나간 것으로 정리한다 (내 진행은 그대로 이어서 혼자 하기).
            foreach (ulong clientId in new List<ulong>(remoteChannels.Keys))
            {
                ServerHandlePlayerLeft(clientId);
            }
            slots.ReleaseAllRemote();
            localChannel = null;
        }
    }

    /// <summary>이 PC 주인의 네트워크 통로가 생기거나(this) 사라질 때(null) 통로가 부른다.</summary>
    public void SetLocalChannel(RewardNetworkChannel channel)
    {
        localChannel = channel;
    }

    // =====================================================================================
    // 야영지 보급 상자: 돈을 내고 아이템 사기
    // 값 계산과 잔액 빼기는 서버 역할만 한다. 아이템 가방은 각자 PC에 있고 숨길 정보가 아니라서,
    // 서버는 "샀다"는 결과만 그 사람에게 보내고 가방에 넣는 것은 그 사람 PC가 한다.
    // =====================================================================================

    /// <summary>이 PC의 내가 산 것이 인정됐을 때 (종류, 개수). 가방(PlayerInventory)이 듣고 넣는다.</summary>
    public event Action<ItemKind, int> SupplyPurchased;

    /// <summary>이 PC의 내 구매가 거절됐을 때 (돈이 모자람 등). 종류만 알려 준다.</summary>
    public event Action<ItemKind> SupplyDenied;

    /// <summary>이 PC의 내가 보물을 주워 서버가 인정했을 때 (보물 종류). 가방(PlayerInventory)이 듣고 넣는다.</summary>
    public event Action<ItemKind> LootGranted;

    /// <summary>이 PC의 내가 보물을 팔았을 때 (판 개수, 받은 골드). 가방이 보물을 비우고 안내를 띄운다.</summary>
    public event Action<int, int> LootSold;

    /// <summary>이 PC의 내가 보물 하나를 팔았을 때 (판 종류, 받은 골드). 골드 0 = 거절. 가방이 하나 빼고 안내를 띄운다.</summary>
    public event Action<ItemKind, int> LootSoldOne;

    // 한 번에 살 수 있는 최대 개수. 이상한 큰 숫자가 와도 한 번에 크게 못 사게 한다.
    private const int MaxSupplyQuantity = 5;

    /// <summary>
    /// 방장 PC: 보급 상자에서 누군가 실제로 샀을 때 (장부 칸, 종류, 개수). 방장이 개수를 쥐는 물건
    /// (소매치기 장갑 → PickpocketAuthority)이 듣고 자기 장부에 더한다. 받는 쪽이 없으면 가방에만 들어간다.
    /// </summary>
    public event Action<int, ItemKind, int> ServerSupplyBought;

    /// <summary>
    /// 방장 PC: 이 사람이 이 물건을 지금 더 살 수 있는지 묻는다 (장부 칸, 종류, 개수). 비워 두면 늘 된다.
    /// 돈을 받기 전에 묻는다. 한도를 넘는 구매로 골드만 날리지 않게 하려는 것 (PickpocketAuthority가 채운다).
    /// </summary>
    public Func<int, ItemKind, int, bool> ServerCanBuySupply;

    /// <summary>보급 상자 값 (한 개). 0이면 팔지 않는 물건. 값은 모두가 아는 정보라 화면에 보여 준다.</summary>
    public int GetSupplyPrice(ItemKind kind)
    {
        return rules.GetSupplyPrice(kind);
    }

    /// <summary>
    /// 이 PC의 내가 보급 상자에서 사려고 한다. 참가자 PC는 요청만 보내고, 혼자 하기·방장은 바로 판정한다.
    /// 반환값은 "요청을 보냈다/처리했다"일 뿐이다. 실제로 샀는지는 SupplyPurchased/SupplyDenied로 알려 준다.
    /// </summary>
    public bool TryBuySupply(int playerId, ItemKind kind, int quantity)
    {
        if (quantity < 1 || quantity > MaxSupplyQuantity || rules.GetSupplyPrice(kind) <= 0)
        {
            return false;
        }
        if (clientMode)
        {
            if (localChannel == null)
            {
                return false;
            }
            localChannel.RequestBuySupply((byte)kind, quantity);
            return true;
        }
        ServerBuySupply(playerId, kind, quantity);
        return true;
    }

    private void ServerBuySupply(int slot, ItemKind kind, int quantity)
    {
        int price = rules.GetSupplyPrice(kind);
        if (price <= 0 || quantity < 1 || quantity > MaxSupplyQuantity
            || (ServerCanBuySupply != null && !ServerCanBuySupply(slot, kind, quantity))
            || !ledger.TrySpend(slot, price * quantity))
        {
            RespondSupply(slot, kind, 0);
            return;
        }
        SendPocket(slot);
        RespondSupply(slot, kind, quantity);
        ServerSupplyBought?.Invoke(slot, kind, quantity);
    }

    // 결과를 그 사람에게만 알린다. quantity 0 = 거절
    private void RespondSupply(int slot, ItemKind kind, int quantity)
    {
        if (slot == RewardPlayerSlots.LocalSlot)
        {
            RaiseSupplyResult(kind, quantity);
        }
        else if (TryGetChannel(slot, out RewardNetworkChannel channel))
        {
            channel.SendSupplyResult((byte)kind, quantity);
        }
    }

    private void RaiseSupplyResult(ItemKind kind, int quantity)
    {
        if (quantity > 0 && ItemKindInfo.IsLoot(kind))
        {
            LootGranted?.Invoke(kind); // 산 것이 아니라 주운 보물
        }
        else if (quantity > 0)
        {
            SupplyPurchased?.Invoke(kind, quantity);
        }
        else
        {
            SupplyDenied?.Invoke(kind);
        }
    }

    /// <summary>방장 PC: 참가자의 구매 요청. 보내는 사람이 캠프 근처에 있을 때만 받는다.</summary>
    public void ServerHandleBuySupply(ulong clientId, byte kindValue, int quantity, Vector3 senderPosition)
    {
        int slot = RemoteSlotOf(clientId);
        if (slot == RewardPlayerSlots.NoSlot || !ItemKindInfo.IsValid(kindValue))
        {
            return;
        }
        ItemKind kind = (ItemKind)kindValue;
        // 캠프에서 멀리 떨어진 곳에서 사려는 요청은 거절한다 (캠프 반지름 + 조금 여유)
        if (!IsNearCamp(senderPosition, deliverPositionTolerance))
        {
            RespondSupply(slot, kind, 0);
            return;
        }
        ServerBuySupply(slot, kind, quantity);
    }

    /// <summary>참가자 PC: 방장 PC가 보낸 구매 결과 (개수 0 = 거절).</summary>
    public void ClientReceiveSupplyResult(byte kindValue, int quantity)
    {
        if (ItemKindInfo.IsValid(kindValue))
        {
            RaiseSupplyResult((ItemKind)kindValue, quantity);
        }
    }

    /// <summary>보물 종류별 판매 값 (한 개). 값표는 모두가 아는 정보라 화면에 보여 준다.</summary>
    public int GetLootValue(LootKind kind)
    {
        return rules.GetLootValue(kind);
    }

    /// <summary>보물 가방 칸 수.</summary>
    public int LootBagCapacity => rules.LootBagCapacity;

    /// <summary>
    /// 이 PC의 내가 들고 있는 보물을 전부 팔려고 한다. 참가자 PC는 요청만 보내고, 혼자 하기·방장은 바로 판정한다.
    /// 무엇을 얼마에 팔았는지는 서버 장부가 정한다 (가방 화면의 개수를 믿지 않는다). 결과는 LootSold로 알려 준다.
    /// </summary>
    public bool TrySellAllLoot(int playerId)
    {
        if (clientMode)
        {
            if (localChannel == null)
            {
                return false;
            }
            localChannel.RequestSellLoot();
            return true;
        }
        ServerSellAllLoot(playerId);
        return true;
    }

    private void ServerSellAllLoot(int slot)
    {
        if (!ledger.TrySellAllLoot(slot, out int soldCount, out int gold))
        {
            RespondLootSold(slot, 0, 0); // 팔 보물이 없다
            return;
        }
        SendPocket(slot);
        RespondLootSold(slot, soldCount, gold);
        ServerActivity?.Invoke(slot, ContractEvent.LootSold, soldCount);
    }

    private void RespondLootSold(int slot, int soldCount, int gold)
    {
        if (slot == RewardPlayerSlots.LocalSlot)
        {
            LootSold?.Invoke(soldCount, gold);
        }
        else if (TryGetChannel(slot, out RewardNetworkChannel channel))
        {
            channel.SendLootSold(soldCount, gold);
        }
    }

    /// <summary>
    /// 이 PC의 내가 들고 있는 보물 중 이 종류 하나를 팔려고 한다 (저울지기 창의 [팔기]).
    /// 참가자 PC는 요청만 보내고, 혼자 하기·방장은 바로 판정한다. 결과는 LootSoldOne으로 알려 준다.
    /// </summary>
    public bool TrySellOneLoot(int playerId, ItemKind kind)
    {
        if (!ItemKindInfo.IsLoot(kind))
        {
            return false;
        }
        if (clientMode)
        {
            if (localChannel == null)
            {
                return false;
            }
            localChannel.RequestSellOneLoot((byte)kind);
            return true;
        }
        ServerSellOneLoot(playerId, kind);
        return true;
    }

    private void ServerSellOneLoot(int slot, ItemKind kind)
    {
        // 무엇을 팔 수 있는지는 서버 장부가 정한다 (요청한 화면의 가방 개수를 믿지 않는다)
        if (!LootKindInfo.TryFromItemKind(kind, out LootKind lootKind) || !ledger.TrySellOneLoot(slot, lootKind, out int gold))
        {
            RespondLootSoldOne(slot, kind, 0);
            return;
        }
        SendPocket(slot);
        RespondLootSoldOne(slot, kind, gold);
        ServerActivity?.Invoke(slot, ContractEvent.LootSold, 1); // "보물 N개 팔기" 비밀 의뢰도 하나씩 센다
    }

    private void RespondLootSoldOne(int slot, ItemKind kind, int gold)
    {
        if (slot == RewardPlayerSlots.LocalSlot)
        {
            LootSoldOne?.Invoke(kind, gold);
        }
        else if (TryGetChannel(slot, out RewardNetworkChannel channel))
        {
            channel.SendLootSoldOne((byte)kind, gold);
        }
    }

    /// <summary>방장 PC: 참가자의 보물 하나 판매 요청. 캠프 근처에 있을 때만 받는다 (모두 팔기와 같은 조건).</summary>
    public void ServerHandleSellOneLoot(ulong clientId, Vector3 senderPosition, byte kindValue)
    {
        int slot = RemoteSlotOf(clientId);
        if (slot == RewardPlayerSlots.NoSlot || !ItemKindInfo.IsValid(kindValue))
        {
            return;
        }
        ItemKind kind = (ItemKind)kindValue;
        if (!IsNearCamp(senderPosition, deliverPositionTolerance))
        {
            RespondLootSoldOne(slot, kind, 0);
            return;
        }
        ServerSellOneLoot(slot, kind);
    }

    /// <summary>참가자 PC: 방장 PC가 보낸 하나 판매 결과 (골드 0 = 거절).</summary>
    public void ClientReceiveLootSoldOne(byte kindValue, int gold)
    {
        if (ItemKindInfo.IsValid(kindValue))
        {
            LootSoldOne?.Invoke((ItemKind)kindValue, gold);
        }
    }

    /// <summary>방장 PC: 참가자의 보물 판매 요청. 캠프 근처에 있을 때만 받는다.</summary>
    public void ServerHandleSellLoot(ulong clientId, Vector3 senderPosition)
    {
        int slot = RemoteSlotOf(clientId);
        if (slot == RewardPlayerSlots.NoSlot)
        {
            return;
        }
        if (!IsNearCamp(senderPosition, deliverPositionTolerance))
        {
            RespondLootSold(slot, 0, 0);
            return;
        }
        ServerSellAllLoot(slot);
    }

    /// <summary>참가자 PC: 방장 PC가 보낸 판매 결과 (판 개수 0 = 팔 것이 없거나 거절).</summary>
    public void ClientReceiveLootSold(int soldCount, int gold)
    {
        LootSold?.Invoke(soldCount, gold);
    }

    // 캠프 가운데에서 (반지름 + 여유) 안인지. 높이는 보지 않는다.
    // 사람마다 따로 지역을 넘나드는 원정에서는 등록된 모든 캠프(SetAllCamps)도 같이 본다.
    private bool IsNearCamp(Vector3 position, float extra)
    {
        if (IsInsideZone(campCenter, campRadius + extra, position))
        {
            return true;
        }
        for (int i = 0; i < allCampCenters.Length; i++)
        {
            if (IsInsideZone(allCampCenters[i], allCampRadii[i] + extra, position))
            {
                return true;
            }
        }
        return false;
    }

    // 높이는 빼고 바닥 거리만 잰다. 제곱끼리 비교하면 제곱근 계산(느림)을 안 해도 된다.
    private static bool IsInsideZone(Transform center, float radius, Vector3 position)
    {
        if (center == null)
        {
            return false;
        }
        float dx = position.x - center.position.x;
        float dz = position.z - center.position.z;
        return dx * dx + dz * dz <= radius * radius;
    }

    // ---------------------------------------------------------------- 물체 등록

    public void RegisterPickup(int id, TreasurePickup pickup)
    {
        world.RegisterPickup(id, pickup);
    }

    public void RegisterChest(int id, RewardChest chest)
    {
        world.RegisterChest(id, chest);
    }

    public void RegisterRelic(int id, HeavyRelic relic)
    {
        world.RegisterRelic(id, relic);
    }

    // =====================================================================================
    // 이 PC의 물체가 부르는 함수 (playerId는 이 PC의 나 = 0번)
    // 참가자 PC에서는 요청만 보내고, 혼자 하기·방장 PC에서는 바로 판정한다.
    // =====================================================================================

    public bool TryClaimPickup(int playerId, int pickupId)
    {
        if (clientMode)
        {
            if (localChannel == null)
            {
                return false; // 아직 방에 완전히 들어가지 않았다
            }
            localChannel.RequestClaimPickup(pickupId);
            AnnounceLocalPickup(pickupId);
            return true; // 먼저 줍는 모습을 보여 준다. 돈은 방장 PC가 인정하면 들어온다.
        }
        bool claimed = ServerClaimPickup(playerId, pickupId);
        if (claimed)
        {
            AnnounceLocalPickup(pickupId);
        }
        return claimed;
    }

    // "옛 동전 획득" 같은 글자를 내 화면에 띄우게 알린다
    private void AnnounceLocalPickup(int pickupId)
    {
        if (pickupKinds == null || pickupId < 0 || pickupId >= pickupKinds.Length)
        {
            return;
        }
        int kindIndex = (int)pickupKinds[pickupId];
        if (kindIndex >= 0 && kindIndex < LootKindKeys.Length)
        {
            LocalLootFound?.Invoke(LootKindKeys[kindIndex]);
        }
    }

    public bool TryBeginChestOpen(int playerId, int chestId)
    {
        if (clientMode)
        {
            if (localChannel == null)
            {
                return false;
            }
            localChannel.RequestBeginChest(chestId);
            return true; // 남이 먼저 열고 있으면 방장 PC가 거절을 보내고, 상자가 ApplyDenied로 되돌린다.
        }
        return ServerBeginChest(playerId, chestId);
    }

    public void CancelChestOpen(int playerId, int chestId)
    {
        if (clientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestCancelChest(chestId);
            }
            return;
        }
        ledger.CancelChestOpen(playerId, chestId);
    }

    /// <summary>
    /// 다 열었다. 성공하면 상자 속 금액이 연 사람 주머니로 바로 들어가고 기여도가 오른다.
    /// 금액은 연 사람에게만 알린다 (ChestLootRevealed).
    /// </summary>
    public bool TryFinishChestOpen(int playerId, int chestId)
    {
        if (clientMode)
        {
            if (localChannel == null)
            {
                return false;
            }
            localChannel.RequestFinishChest(chestId);
            return true; // 금액은 방장 PC가 나에게만 보내 준다
        }
        return ServerFinishChest(playerId, chestId);
    }

    public bool TryTakeRelic(int playerId, int relicId)
    {
        if (clientMode)
        {
            if (localChannel == null)
            {
                return false;
            }
            localChannel.RequestTakeRelic(relicId);
            return true;
        }
        return ServerTakeRelic(playerId, relicId);
    }

    /// <summary>유물을 캠프 밖에 내려놓았거나 떨어뜨렸다. 유물이 놓인 자리는 유물 오브젝트에서 읽는다.</summary>
    public void ReleaseRelic(int playerId, int relicId)
    {
        world.GetRelicPose(relicId, out Vector3 position, out float yaw);
        if (clientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestReleaseRelic(relicId, position, yaw);
            }
            return;
        }
        ServerReleaseRelic(playerId, relicId, position, yaw);
    }

    /// <summary>
    /// 유물을 이 자리에 내려놓았다. 캠프 안이면 나른 사람 주머니에 돈을 넣고 기여도를 올린 뒤 true.
    /// 자리 판정도 서버가 한다 (클라이언트가 "캠프 안이에요"라고 우겨도 소용없게).
    /// 참가자 PC는 요청만 보내고 false를 돌려준다 (유물은 일단 놓인 상태, 방장 PC가 인정하면 "도착"이 된다).
    /// </summary>
    public bool TryDeliverRelic(int playerId, int relicId, Vector3 position)
    {
        world.GetRelicPose(relicId, out Vector3 _, out float yaw);
        if (clientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestDeliverRelic(relicId, position, yaw);
            }
            return false;
        }
        bool delivered = ServerDeliverRelic(playerId, relicId, position, yaw, IsInsideCamp(position));
        if (delivered)
        {
            LocalLootFound?.Invoke(RelicDeliveredKey);
        }
        return delivered;
    }

    /// <summary>
    /// 유물을 배달할 캠프를 바꾼다. 15분 원정 맵에서는 지역마다 다음 캠프(마지막은 탈출구)가 배달 장소다.
    /// 캠프 위치는 모두가 아는 정보라, 방장·참가자 PC 모두 판 진행(RunDirector)이 똑같이 바꾼다.
    /// </summary>
    public void SetCamp(Transform center, float radius)
    {
        campCenter = center;
        campRadius = radius;
    }

    /// <summary>
    /// 사람마다 따로 지역을 넘나드는 원정: 유물 배달과 물건 팔기를 받는 캠프를 모두 등록한다.
    /// 사람마다 있는 지역이 달라서 "지금 다음 캠프" 하나로는 서로 다른 지역의 사람을 모두 받을 수 없다.
    /// 캠프 위치는 모두가 아는 정보라 방장·참가자 PC가 똑같이 등록한다. 배열은 등록할 때 한 번만 만든다.
    /// </summary>
    public void SetAllCamps(Transform[] centers, float[] radii)
    {
        allCampCenters = centers ?? new Transform[0];
        allCampRadii = radii ?? new float[0];
    }

    /// <summary>이 위치가 캠프 안인지. 캠프 위치는 모두가 아는 정보라 화면 안내에도 쓴다.</summary>
    public bool IsInsideCamp(Vector3 position)
    {
        return IsNearCamp(position, 0f);
    }

    // =====================================================================================
    // 서버 판정 (혼자 하기·방장 PC에서만 돈다). slot = 장부 칸 번호 (0 = 이 PC의 나)
    // =====================================================================================

    private bool ServerClaimPickup(int slot, int pickupId)
    {
        if (!ledger.TryClaimPickup(slot, pickupId, out LootKind lootKind))
        {
            return false; // 이미 누가 주웠다 (참가자 화면은 "주워졌다" 소식으로 정리된다) 또는 보물 가방이 가득 찼다.
        }
        if (lootKind == LootKind.RoughGem)
        {
            ServerActivity?.Invoke(slot, ContractEvent.GemPicked, 1);
        }
        else if (lootKind == LootKind.IdolFragment)
        {
            ServerActivity?.Invoke(slot, ContractEvent.IdolFragmentPicked, 1);
        }
        if (LootKindInfo.PaysGoldImmediately(lootKind))
        {
            SendPocket(slot); // 떨어진 돈: 바로 주머니로
        }
        else
        {
            // 보물: 돈은 아직 안 준다. 줍는 사람의 가방에 들어갈 뿐이고, 야영지 상자에서 팔아야 주머니로 들어간다.
            // 가방 화면용 알림은 "산 것" 알림 길을 같이 쓴다 (종류가 보물이면 LootGranted로 나뉜다).
            RespondSupply(slot, LootKindInfo.ToItemKind(lootKind), 1);
        }
        if (slot != RewardPlayerSlots.LocalSlot)
        {
            world.ApplyPickupTaken(pickupId); // 방장 화면에서도 사라지게
        }
        if (Broadcaster != null)
        {
            Broadcaster.BroadcastPickupTaken(pickupId, slots.GetClientId(slot));
        }
        return true;
    }

    private bool ServerBeginChest(int slot, int chestId)
    {
        // 시간은 서버 시계로 잰다. 클라이언트가 "다 열었어요"를 빨리 보내도 장부가 거절한다.
        if (ledger.TryBeginChestOpen(slot, chestId, Time.time))
        {
            return true;
        }
        SendChestDenied(slot, chestId);
        return false;
    }

    private bool ServerFinishChest(int slot, int chestId)
    {
        if (!ledger.TryFinishChestOpen(slot, chestId, Time.time, out int contents))
        {
            // 시간이 모자라는 등 인정할 수 없다: 상자를 다시 닫아서 누구나 열 수 있게 한다.
            ledger.CancelChestOpen(slot, chestId);
            SendChestDenied(slot, chestId);
            return false;
        }
        SendPocket(slot);
        RevealChestLoot(slot, contents);
        ServerActivity?.Invoke(slot, ContractEvent.ChestOpened, 1);
        if (slot != RewardPlayerSlots.LocalSlot)
        {
            world.ApplyChestEmptied(chestId);
        }
        if (Broadcaster != null)
        {
            Broadcaster.BroadcastChestEmptied(chestId, slots.GetClientId(slot));
        }
        return true;
    }

    /// <summary>
    /// 방장·혼자 PC: 이 장부 칸 사람이 유물을 들 수 없는지 묻는 함수. 추방 투표(ExileVoteAuthority)가 채운다
    /// (추방된 "길 잃은 자"는 태양의 가면 조각을 들 수 없다). 비어 있으면 아무도 막지 않는다.
    /// 보상 쪽이 추방 코드를 직접 몰라도 되게 함수 하나만 받는다.
    /// </summary>
    public Func<int, bool> ServerRelicBlocked;

    private bool ServerTakeRelic(int slot, int relicId)
    {
        if ((ServerRelicBlocked != null && ServerRelicBlocked(slot)) || !ledger.TryTakeRelic(slot, relicId))
        {
            if (slot != RewardPlayerSlots.LocalSlot && TryGetChannel(slot, out RewardNetworkChannel channel))
            {
                channel.SendRelicDenied(relicId);
            }
            return false;
        }
        ulong carrierClientId = slots.GetClientId(slot);
        RelicCarryChanged?.Invoke(slot, relicId, true);
        if (slot != RewardPlayerSlots.LocalSlot)
        {
            world.ApplyRelicCarried(relicId, carrierClientId); // 방장 화면: 그 사람 대원이 들고 간다
        }
        if (Broadcaster != null)
        {
            Broadcaster.BroadcastRelicCarried(relicId, carrierClientId);
        }
        return true;
    }

    private void ServerReleaseRelic(int slot, int relicId, Vector3 position, float yaw)
    {
        if (ledger.GetRelicCarrier(relicId) != slot)
        {
            return; // 들고 있지 않은 사람의 요청 (이미 캠프에 도착 처리된 경우 등)
        }
        ledger.ReleaseRelic(slot, relicId);
        PublishRelicPlaced(slot, relicId, position, yaw, false);
        RelicCarryChanged?.Invoke(slot, relicId, false);
    }

    private bool ServerDeliverRelic(int slot, int relicId, Vector3 position, float yaw, bool isInsideCamp)
    {
        if (!ledger.TryDeliverRelic(slot, relicId, isInsideCamp, out int _))
        {
            return false;
        }
        SendPocket(slot);
        PublishRelicPlaced(slot, relicId, position, yaw, true);
        RelicCarryChanged?.Invoke(slot, relicId, false);
        OnRelicDelivered(slot, relicId);
        ServerActivity?.Invoke(slot, ContractEvent.RelicDelivered, 1);
        return true;
    }

    // 유물이 놓였다는 소식: 방장 화면에 반영하고(남이 놓은 경우), 모두에게 알린다.
    private void PublishRelicPlaced(int slot, int relicId, Vector3 position, float yaw, bool delivered)
    {
        if (slot != RewardPlayerSlots.LocalSlot)
        {
            world.ApplyRelicPlaced(relicId, position, yaw, delivered);
        }
        if (Broadcaster != null)
        {
            Broadcaster.BroadcastRelicPlaced(relicId, position, yaw, delivered, slots.GetClientId(slot));
        }
    }

    // =====================================================================================
    // 유물 보상: 길잡이(다음 지역의 길 밝히기), 속삭임(바친 사람만 받는 정보), 숨은 보물방
    // 무엇을 얼마나 밝힐지는 서버만 정한다. 길잡이 칸 수와 "조각을 다 모았는지"는 모두가 아는 팀 정보라서
    // 모두에게 보내고, 속삭임은 바친 사람에게만 보낸다 (CLAUDE.md 7번).
    // =====================================================================================

    private RelicProgress relicProgress;

    /// <summary>이 PC 화면의 유물 상태가 바뀌었을 때 (바친 조각 수, 전체 조각 수, 다음 지역용 칸, 지금 지역 칸). 길잡이와 보물방이 듣는다.</summary>
    public event Action<int, int, int, int> RelicStatusChanged;

    /// <summary>이 PC의 내가 유물을 바쳐 속삭임을 받았을 때 (종류, a, b). 숫자 뜻은 HallucinationAuthority.ResolveWhisper 참고. 가방이 안내 글자로 바꾼다.</summary>
    public event Action<WhisperKind, int, int> RelicWhisper;

    /// <summary>
    /// (서버 쪽 전용) 누군가 유물을 들거나 내려놓았을 때 (칸 번호, 유물 번호, 들었는지). 몬스터가 "유물을 든 사람을 쫓기"에 쓴다.
    /// 몬스터 기능이 합쳐질 때 여기에 연결한다 (README의 "유물 보상" 참고).
    /// </summary>
    public event Action<int, int, bool> RelicCarryChanged;

    public int RelicDeliveredCount => relicProgress != null ? relicProgress.DeliveredCount : 0;
    public int RelicTotalCount => relicProgress != null ? relicProgress.TotalCount : 0;
    public int RelicActiveSegments => relicProgress != null ? relicProgress.ActiveSegments : 0;
    public int RelicPendingSegments => relicProgress != null ? relicProgress.PendingSegments : 0;
    public bool AllRelicsCollected => relicProgress != null && relicProgress.AllCollected;

    // 방장·혼자 PC에서만 불린다. 새 지역이 시작되었다: 모아 둔 길잡이 칸이 이 지역에서 밝아진다.
    public void ServerBeginRegion()
    {
        if (relicProgress == null || clientMode)
        {
            return;
        }
        relicProgress.BeginRegion();
        PublishRelicStatus();
    }

    private void PublishRelicStatus()
    {
        RelicStatusChanged?.Invoke(relicProgress.DeliveredCount, relicProgress.TotalCount, relicProgress.PendingSegments, relicProgress.ActiveSegments);
        if (Broadcaster != null)
        {
            Broadcaster.BroadcastRelicStatus(relicProgress.DeliveredCount, relicProgress.TotalCount, relicProgress.PendingSegments, relicProgress.ActiveSegments);
        }
    }

    // 유물을 바친 직후: 길잡이 칸을 더하고, 바친 사람에게만 속삭임을 보낸다.
    private void OnRelicDelivered(int slot, int relicId)
    {
        if (!relicProgress.TryDeliver(relicId, out RelicDeliveryOutcome outcome))
        {
            return;
        }
        PublishRelicStatus();
        if (hallucination == null)
        {
            return;
        }
        hallucination.ResolveWhisper(slots.GetClientId(slot), outcome.whisper, out int a, out int b);
        if (slot == RewardPlayerSlots.LocalSlot)
        {
            RelicWhisper?.Invoke(outcome.whisper, a, b);
        }
        else if (TryGetChannel(slot, out RewardNetworkChannel channel))
        {
            channel.SendRelicWhisper((byte)outcome.whisper, a, b);
        }
    }

    /// <summary>참가자 PC: 방장 PC가 알려 준 유물 상태.</summary>
    public void ClientApplyRelicStatus(int delivered, int total, int pending, int active)
    {
        RelicStatusChanged?.Invoke(delivered, total, pending, active);
    }

    /// <summary>참가자 PC: 방장 PC가 보낸 속삭임.</summary>
    public void ClientReceiveRelicWhisper(byte whisperValue, int a, int b)
    {
        RelicWhisper?.Invoke((WhisperKind)whisperValue, a, b);
    }

    // ---------------------------------------------------------------- 심리전 도구: 신호탄 · 위조 표식 · 진실의 가루
    //
    // 핵심은 "누가 했는지 모른다"와 "서버만 아는 사실"이다.
    //   신호탄·위조 표식: 모두에게 똑같이 보이는 신호. 보낸 사람 정보는 신호에 담지 않는다 (진짜 구조 신호인지 유인인지는 각자 판단).
    //   진실의 가루: 지금 내가 환각 중인지는 서버(환각 서버 역할)만 안다. 답은 쓴 사람에게만 간다.
    // 가방의 개수는 각자 PC에서 줄이고 (자기 가방일 뿐이라 속여 봐야 자기만 이득), 여기서는 거리와 쿨다운만 서버가 판정한다.

    /// <summary>모든 PC: 신호가 세워졌다 (종류, 자리, 방향). 신호 화면(SignalDisplay)이 듣는다.</summary>
    public event Action<SignalKind, Vector3, float> SignalRaised;

    /// <summary>
    /// 이 PC의 플레이어가 신호를 세우려 한다. 방장·혼자면 바로 판정하고, 참가자면 방장 PC에 요청을 보낸다.
    /// 반환값: 요청을 보냈거나 처리했으면 true (거절될 수는 있다). 쓴 사람의 위치는 보낸 값이 아니라 방장 PC가 아는 몸 위치로 확인한다.
    /// </summary>
    public bool TryUseSignal(SignalKind kind, Vector3 position, float yaw, Vector3 ownBodyPosition)
    {
        if (clientMode)
        {
            if (localChannel == null)
            {
                return false;
            }
            localChannel.RequestSignal((byte)kind, position, yaw);
            return true;
        }
        return ServerPlaceSignal(RewardPlayerSlots.LocalSlot, kind, position, yaw, ownBodyPosition);
    }

    /// <summary>방장 PC: 참가자의 신호 요청. 보낸 사람의 몸 위치(senderPosition)는 방장 PC가 아는 값이다.</summary>
    public void ServerHandleSignal(ulong clientId, byte kindValue, Vector3 position, float yaw, Vector3 senderPosition)
    {
        int slot = RemoteSlotOf(clientId);
        if (slot == RewardPlayerSlots.NoSlot || kindValue > (byte)SignalKind.Marker)
        {
            return;
        }
        ServerPlaceSignal(slot, (SignalKind)kindValue, position, yaw, senderPosition);
    }

    private bool ServerPlaceSignal(int slot, SignalKind kind, Vector3 position, float yaw, Vector3 senderPosition)
    {
        float limit = kind == SignalKind.Flare ? flareMaxDistance : markerMaxDistance;
        if ((position - senderPosition).sqrMagnitude > limit * limit || !signalCooldown.TryUse(slot, Time.time, signalCooldownSeconds))
        {
            return false;
        }
        SignalRaised?.Invoke(kind, position, yaw);
        if (Broadcaster != null)
        {
            Broadcaster.BroadcastSignal((byte)kind, position, yaw); // 보낸 사람은 담지 않는다
        }
        return true;
    }

    /// <summary>참가자 PC: 방장 PC가 알려 준 신호.</summary>
    public void ClientReceiveSignal(byte kindValue, Vector3 position, float yaw)
    {
        if (kindValue <= (byte)SignalKind.Marker)
        {
            SignalRaised?.Invoke((SignalKind)kindValue, position, yaw);
        }
    }

    /// <summary>이 PC의 플레이어가 진실의 가루를 쓴다. 답(RelicWhisper 이벤트, 종류 SelfCheck)은 이 사람에게만 온다.</summary>
    public bool TryUseTruthPowder()
    {
        if (clientMode)
        {
            if (localChannel == null)
            {
                return false;
            }
            localChannel.RequestTruthPowder();
            return true;
        }
        if (hallucination == null || !signalCooldown.TryUse(RewardPlayerSlots.LocalSlot, Time.time, signalCooldownSeconds))
        {
            return false;
        }
        hallucination.ResolveWhisper(slots.GetClientId(RewardPlayerSlots.LocalSlot), WhisperKind.SelfCheck, out int a, out int b);
        RelicWhisper?.Invoke(WhisperKind.SelfCheck, a, b);
        return true;
    }

    /// <summary>방장 PC: 참가자의 진실의 가루 요청. 답은 요청한 사람에게만 보낸다.</summary>
    public void ServerHandleTruthPowder(ulong clientId)
    {
        int slot = RemoteSlotOf(clientId);
        if (slot == RewardPlayerSlots.NoSlot || hallucination == null || !signalCooldown.TryUse(slot, Time.time, signalCooldownSeconds))
        {
            return;
        }
        hallucination.ResolveWhisper(clientId, WhisperKind.SelfCheck, out int a, out int b);
        if (TryGetChannel(slot, out RewardNetworkChannel channel))
        {
            channel.SendRelicWhisper((byte)WhisperKind.SelfCheck, a, b);
        }
    }

    // ---------------------------------------------------------------- 서버: 한 사람에게만 보내기

    // 그 사람의 잔액을 알려 준다. 나(0번)면 내 지갑에 바로, 참가자면 그 사람 통로로.
    private void SendPocket(int slot)
    {
        int total = ledger.GetPocket(slot);
        if (slot == RewardPlayerSlots.LocalSlot)
        {
            SetLocalMoney(total);
        }
        else if (TryGetChannel(slot, out RewardNetworkChannel channel))
        {
            channel.SendPocket(total);
        }
    }

    private void RevealChestLoot(int slot, int amount)
    {
        if (slot == RewardPlayerSlots.LocalSlot)
        {
            ChestLootRevealed?.Invoke(RewardPlayerSlots.LocalSlot, amount);
        }
        else if (TryGetChannel(slot, out RewardNetworkChannel channel))
        {
            channel.SendChestLoot(amount);
        }
    }

    private void SendChestDenied(int slot, int chestId)
    {
        if (slot != RewardPlayerSlots.LocalSlot && TryGetChannel(slot, out RewardNetworkChannel channel))
        {
            channel.SendChestDenied(chestId);
        }
    }

    private bool TryGetChannel(int slot, out RewardNetworkChannel channel)
    {
        channel = null;
        return slots.IsActive(slot) && remoteChannels.TryGetValue(slots.GetClientId(slot), out channel) && channel != null;
    }

    private void SetLocalMoney(int total)
    {
        if (localWallet != null)
        {
            localWallet.SetMoneyFromServer(total);
        }
    }

    // =====================================================================================
    // 방장 PC: 통로(RewardNetworkChannel)가 참가자의 요청을 받아 부르는 함수
    // 누가 보냈는지(clientId)는 통로 주인으로 정해진다. 메시지 내용으로 남인 척할 수 없다.
    // =====================================================================================

    /// <summary>참가자가 들어왔다: 장부 칸을 주고, 지금 보상 상태(주워진 보물, 열린 상자, 유물 자리, 내 잔액)를 보낸다.</summary>
    public void ServerHandlePlayerJoined(ulong clientId, RewardNetworkChannel channel)
    {
        if (clientMode)
        {
            return;
        }
        int slot = slots.AssignSlot(clientId, out bool isNew);
        if (slot == RewardPlayerSlots.NoSlot)
        {
            return; // 방이 꽉 찼다 (접속 단계에서 이미 막지만 혹시 몰라서)
        }
        if (isNew)
        {
            ledger.ResetPlayer(slot); // 앞서 이 칸을 쓰던 사람의 돈을 물려받지 않게
        }
        remoteChannels[clientId] = channel;
        SendSnapshot(slot, channel);
        ServerSlotJoined?.Invoke(slot);
    }

    /// <summary>참가자가 나갔다: 들고 있던 유물은 그 자리에 떨어지고, 열던 상자는 다시 닫힌다.</summary>
    public void ServerHandlePlayerLeft(ulong clientId)
    {
        int slot = slots.FindSlot(clientId);
        remoteChannels.Remove(clientId);
        if (slot == RewardPlayerSlots.NoSlot || slot == RewardPlayerSlots.LocalSlot)
        {
            return;
        }
        ledger.CancelAllChestsOf(slot);
        int count = ledger.ReleaseAllRelicsOf(slot, releasedRelicBuffer);
        for (int i = 0; i < count && i < releasedRelicBuffer.Length; i++)
        {
            int relicId = releasedRelicBuffer[i];
            RelicCarryChanged?.Invoke(slot, relicId, false);
            if (world.DropRelicOfLeaver(relicId, out Vector3 position, out float yaw) && Broadcaster != null)
            {
                Broadcaster.BroadcastRelicPlaced(relicId, position, yaw, false, clientId);
            }
        }
        slots.Release(clientId);
        ServerSlotLeft?.Invoke(slot);
    }

    public void ServerHandleClaimPickup(ulong clientId, int pickupId)
    {
        int slot = RemoteSlotOf(clientId);
        if (slot != RewardPlayerSlots.NoSlot)
        {
            ServerClaimPickup(slot, pickupId);
        }
    }

    public void ServerHandleBeginChest(ulong clientId, int chestId)
    {
        int slot = RemoteSlotOf(clientId);
        if (slot != RewardPlayerSlots.NoSlot)
        {
            ServerBeginChest(slot, chestId);
        }
    }

    public void ServerHandleCancelChest(ulong clientId, int chestId)
    {
        int slot = RemoteSlotOf(clientId);
        if (slot != RewardPlayerSlots.NoSlot)
        {
            ledger.CancelChestOpen(slot, chestId);
        }
    }

    public void ServerHandleFinishChest(ulong clientId, int chestId)
    {
        int slot = RemoteSlotOf(clientId);
        if (slot != RewardPlayerSlots.NoSlot)
        {
            ServerFinishChest(slot, chestId);
        }
    }

    public void ServerHandleTakeRelic(ulong clientId, int relicId)
    {
        int slot = RemoteSlotOf(clientId);
        if (slot != RewardPlayerSlots.NoSlot)
        {
            ServerTakeRelic(slot, relicId);
        }
    }

    public void ServerHandleReleaseRelic(ulong clientId, int relicId, Vector3 position, float yaw)
    {
        int slot = RemoteSlotOf(clientId);
        if (slot != RewardPlayerSlots.NoSlot)
        {
            ServerReleaseRelic(slot, relicId, position, yaw);
        }
    }

    /// <summary>
    /// 참가자가 유물을 캠프에 놓았다고 한다. senderPosition: 방장 PC가 보고 있는 그 사람 대원의 위치.
    /// 보낸 자리가 캠프 안이고, 그 사람이 실제로 그 근처에 있을 때만 인정한다.
    /// 인정되지 않으면 참가자가 곧이어 보내는 "내려놓기"로 처리된다.
    /// </summary>
    public void ServerHandleDeliverRelic(ulong clientId, int relicId, Vector3 position, float yaw, Vector3 senderPosition)
    {
        int slot = RemoteSlotOf(clientId);
        if (slot == RewardPlayerSlots.NoSlot)
        {
            return;
        }
        float dx = position.x - senderPosition.x;
        float dz = position.z - senderPosition.z;
        bool nearSender = dx * dx + dz * dz <= deliverPositionTolerance * deliverPositionTolerance;
        ServerDeliverRelic(slot, relicId, position, yaw, nearSender && IsInsideCamp(position));
    }

    private int RemoteSlotOf(ulong clientId)
    {
        if (clientMode)
        {
            return RewardPlayerSlots.NoSlot;
        }
        int slot = slots.FindSlot(clientId);
        return slot == RewardPlayerSlots.LocalSlot ? RewardPlayerSlots.NoSlot : slot;
    }

    // 늦게 들어온 사람에게 지금 상태를 한 번에 보낸다. 사람이 들어올 때 한 번이라 배열을 새로 만들어도 괜찮다.
    // 금액(상자 속, 남의 잔액)은 넣지 않는다. 그 사람 잔액만 넣는다.
    private void SendSnapshot(int slot, RewardNetworkChannel channel)
    {
        List<int> takenPickups = new List<int>();
        int pickupCount = pickupKinds != null ? pickupKinds.Length : 0;
        for (int i = 0; i < pickupCount; i++)
        {
            if (ledger.IsPickupTaken(i))
            {
                takenPickups.Add(i);
            }
        }
        List<int> emptiedChests = new List<int>();
        for (int i = 0; i < chestCount; i++)
        {
            if (ledger.IsChestEmptied(i))
            {
                emptiedChests.Add(i);
            }
        }
        byte[] relicStates = new byte[relicCount];
        Vector3[] relicPositions = new Vector3[relicCount];
        float[] relicYaws = new float[relicCount];
        ulong[] relicCarriers = new ulong[relicCount];
        for (int i = 0; i < relicCount; i++)
        {
            world.GetRelicPose(i, out relicPositions[i], out relicYaws[i]);
            int carrierSlot = ledger.GetRelicCarrier(i);
            if (ledger.IsRelicDelivered(i))
            {
                relicStates[i] = RewardNetworkChannel.RelicDelivered;
            }
            else if (carrierSlot != RewardLedger.NoPlayer)
            {
                relicStates[i] = RewardNetworkChannel.RelicCarried;
                relicCarriers[i] = slots.GetClientId(carrierSlot);
            }
            else
            {
                relicStates[i] = RewardNetworkChannel.RelicResting;
            }
        }
        channel.SendSnapshot(takenPickups.ToArray(), emptiedChests.ToArray(),
            relicStates, relicPositions, relicYaws, relicCarriers, ledger.GetPocket(slot));
    }

    // =====================================================================================
    // 참가자 PC: 내 통로가 방장 PC의 메시지를 받아 부르는 함수
    // =====================================================================================

    public void ClientReceivePocket(int total)
    {
        SetLocalMoney(total);
    }

    public void ClientReceiveChestLoot(int amount)
    {
        // 참가자 PC에서도 "나"는 0번이라 화면(ChestLootPopup)이 그대로 보여 준다.
        ChestLootRevealed?.Invoke(RewardPlayerSlots.LocalSlot, amount);
    }

    public void ClientChestDenied(int chestId)
    {
        world.ApplyChestDenied(chestId);
    }

    public void ClientRelicDenied(int relicId)
    {
        world.ApplyRelicDenied(relicId);
    }

    // 아래 소식은 모두에게 온다. 내가 한 일이면 내 화면은 이미 그렇게 움직였으니 건너뛴다.
    // 주운 사람이 "아무도 아님"(NoActorClientId)이면 오래 머문 지역에서 보물이 가라앉은 것이다.
    public void ClientPickupTaken(int pickupId, ulong actorClientId)
    {
        if (actorClientId == NoActorClientId)
        {
            world.ApplyPickupFaded(pickupId);
            PickupFaded?.Invoke();
            return;
        }
        if (actorClientId != LocalClientId)
        {
            world.ApplyPickupTaken(pickupId);
        }
    }

    public void ClientChestEmptied(int chestId, ulong actorClientId)
    {
        if (actorClientId != LocalClientId)
        {
            world.ApplyChestEmptied(chestId);
        }
    }

    public void ClientRelicCarried(int relicId, ulong carrierClientId)
    {
        if (carrierClientId != LocalClientId)
        {
            world.ApplyRelicCarried(relicId, carrierClientId);
        }
    }

    public void ClientRelicPlaced(int relicId, Vector3 position, float yaw, bool delivered, ulong actorClientId)
    {
        if (actorClientId == LocalClientId)
        {
            // 내가 놓은 것: 자리는 이미 맞다. 캠프 도착으로 인정됐으면 더는 못 들게만 한다.
            if (delivered)
            {
                world.MarkRelicDelivered(relicId);
            }
            return;
        }
        world.ApplyRelicPlaced(relicId, position, yaw, delivered);
    }

    public void ClientApplySnapshot(int[] takenPickups, int[] emptiedChests, byte[] relicStates,
        Vector3[] relicPositions, float[] relicYaws, ulong[] relicCarriers, int pocket)
    {
        world.ResetAll();
        for (int i = 0; i < takenPickups.Length; i++)
        {
            world.ApplyPickupTaken(takenPickups[i]);
        }
        for (int i = 0; i < emptiedChests.Length; i++)
        {
            world.ApplyChestEmptied(emptiedChests[i]);
        }
        int relics = Mathf.Min(relicStates.Length, world.RelicCount);
        for (int i = 0; i < relics; i++)
        {
            if (relicStates[i] == RewardNetworkChannel.RelicCarried)
            {
                world.ApplyRelicCarried(i, relicCarriers[i]);
            }
            else
            {
                world.ApplyRelicPlaced(i, relicPositions[i], relicYaws[i], relicStates[i] == RewardNetworkChannel.RelicDelivered);
            }
        }
        SetLocalMoney(pocket);
    }

    public void ClientShowRunResults(int[] shownRanking, int[] money, int[] contribution)
    {
        if (resultsView != null)
        {
            resultsView.Show(shownRanking, money, contribution);
        }
    }

    // =====================================================================================
    // 몬스터 서버 역할(MonsterDirector)이 부르는 함수. 혼자 하기·방장 PC에서만 뜻이 있다.
    // 사람은 접속 번호(clientId)로 가리킨다. 혼자 하기와 방장 자신은 0번이다.
    // 금액은 그 사람에게만 알린다 (잔액 갱신). 몬스터 쪽은 화면에 "얼마"를 그 사람에게만 따로 보여 준다.
    // =====================================================================================

    /// <summary>이 사람의 잔액 (여우가 얼마를 훔칠지 정할 때). 서버 역할끼리만 쓴다.</summary>
    public int ServerGetPocket(ulong clientId)
    {
        int slot = ServerSlotOf(clientId);
        return slot == RewardPlayerSlots.NoSlot ? 0 : ledger.GetPocket(slot);
    }

    /// <summary>이 사람이 들고 있는 보물 가운데 한 종류의 개수 (시체 뒤지기 창이 보여 줄 값). 보물 종류가 아니면 0.</summary>
    public int ServerGetLootHeld(int slot, ItemKind kind)
    {
        if (clientMode || ledger == null || !LootKindInfo.TryFromItemKind(kind, out LootKind lootKind))
        {
            return 0;
        }
        return ledger.GetLootHeld(slot, lootKind);
    }

    /// <summary>쓰러진 대원(fromSlot)의 보물 하나를 가져가는 사람(toSlot)의 보물 가방으로 옮긴다. 옮겼으면 true (시체 뒤지기).</summary>
    public bool ServerMoveLoot(int fromSlot, int toSlot, ItemKind kind)
    {
        if (clientMode || ledger == null || !LootKindInfo.TryFromItemKind(kind, out LootKind lootKind))
        {
            return false;
        }
        return ledger.TryMoveLoot(fromSlot, toSlot, lootKind);
    }

    /// <summary>여우가 주머니를 털었다: 최대 amount만큼 꺼내고 실제로 꺼낸 금액을 돌려준다.</summary>
    public int ServerTakeFromPocket(ulong clientId, int amount)
    {
        int slot = ServerSlotOf(clientId);
        if (slot == RewardPlayerSlots.NoSlot)
        {
            return 0;
        }
        int taken = ledger.TakeFromPocket(slot, amount);
        if (taken > 0)
        {
            SendPocket(slot);
        }
        return taken;
    }

    /// <summary>여우가 떨어뜨린 돈 주머니를 주웠다: 주운 사람 주머니에 넣는다.</summary>
    public void ServerAddToPocket(ulong clientId, int amount)
    {
        int slot = ServerSlotOf(clientId);
        if (slot == RewardPlayerSlots.NoSlot || amount <= 0)
        {
            return;
        }
        ledger.AddToPocket(slot, amount);
        SendPocket(slot);
    }

    /// <summary>몬스터 관련 행동(여우 잡기, 흉내 상자에서 동료 구하기)의 기여도.</summary>
    public void ServerAddContribution(ulong clientId, int points)
    {
        int slot = ServerSlotOf(clientId);
        if (slot != RewardPlayerSlots.NoSlot)
        {
            ledger.AddContribution(slot, points);
        }
    }

    // ---------------------------------------------------------------- 비밀 의뢰(ContractAuthority)용 서버 함수

    /// <summary>지금 방에 있는 장부 칸 표시 (true = 사람 있음). 읽기만 한다.</summary>
    public bool[] ServerActiveSlots => slots.ActiveFlags;

    /// <summary>지금 맵에 남은 것의 개수 (이룰 수 있는 의뢰만 나눠 주려고). 서버만 쓴다.</summary>
    public ContractSupply ServerCountRemaining() => ledger.CountRemaining();

    /// <summary>장부 칸의 잔액 (판 끝 의뢰 판정용)</summary>
    public int ServerGetPocketOfSlot(int slot) => clientMode ? 0 : ledger.GetPocket(slot);

    /// <summary>장부 칸의 접속 번호 (그 사람 통로를 찾을 때)</summary>
    public ulong ServerClientIdOfSlot(int slot) => slots.GetClientId(slot);

    /// <summary>접속 번호의 장부 칸. 없으면 RewardPlayerSlots.NoSlot</summary>
    public int ServerSlotOfClient(ulong clientId) => ServerSlotOf(clientId);

    /// <summary>장부 칸에 기여도를 더한다 (의뢰 성공 보너스)</summary>
    public void ServerAddContributionToSlot(int slot, int points)
    {
        if (!clientMode && points > 0)
        {
            ledger.AddContribution(slot, points);
        }
    }

    /// <summary>판 끝 결과 화면에 줄마다 붙일 글자 (비밀 의뢰 결과). 장부 칸 번호 순서.</summary>
    public void SetResultSuffixes(string[] suffixBySlot)
    {
        if (resultsView != null)
        {
            resultsView.SetRowSuffixes(suffixBySlot);
        }
    }

    /// <summary>판 끝 결과 화면 줄 끝 두 번째 글자 (신기루 정체 공개). 장부 칸 번호 순서.</summary>
    /// <summary>결과 화면 셋째 줄 끝 글자 (추방 결과 "· 추방됨"). 추방 투표가 판 끝에 부른다.</summary>
    public void SetExileResultSuffixes(string[] suffixBySlot)
    {
        if (resultsView != null)
        {
            resultsView.SetExileSuffixes(suffixBySlot);
        }
    }

    public void SetRoleResultSuffixes(string[] suffixBySlot)
    {
        if (resultsView != null)
        {
            resultsView.SetRoleSuffixes(suffixBySlot);
        }
    }

    // 접속 번호 → 장부 칸. 참가자 PC에서는 장부가 없으니 언제나 NoSlot.
    private int ServerSlotOf(ulong clientId)
    {
        return clientMode ? RewardPlayerSlots.NoSlot : slots.FindSlot(clientId);
    }

    // ---------------------------------------------------------------- 오래 머문 지역: 보물이 가라앉는다

    /// <summary>"주운 사람 없음" 표시. 보물이 스스로 가라앉았다는 뜻으로 줍기 소식에 실어 보낸다 (실제 접속 번호와 겹치지 않는 값).</summary>
    public const ulong NoActorClientId = ulong.MaxValue;

    /// <summary>어딘가에서 보물 하나가 가라앉았다 (모든 PC). 안내 글자(RegionLingerPressure)가 듣는다.</summary>
    public event Action PickupFaded;

    /// <summary>
    /// 방장·혼자 PC: 아무도 안 주운 보물 하나를 골라 가라앉힌다. 고르는 법:
    ///   - 누군가에게서 nearRadius(미터) 안 = 지금 사람들이 있는 지역. 높이 차가 maxHeightDifference보다 크면 다른 층(굴 아래 등)으로 보고 뺀다.
    ///   - 모든 사람에게서 minDistance보다 멀다 = 손을 뻗던 보물, 눈앞 보물이 갑자기 사라지지 않게.
    ///   - 그중 사람들에게서 가장 먼 것 (눈에 덜 띄는 곳부터).
    /// playerPositions: 사람 위치 (count개). 가라앉혔으면 true. 몇십 초에 한 번 부르므로 보물 목록을 도는 비용은 괜찮다.
    /// </summary>
    public bool ServerTryFadeOnePickup(Vector3[] playerPositions, int count, float nearRadius, float minDistance, float maxHeightDifference)
    {
        if (clientMode || count <= 0)
        {
            return false;
        }
        float nearSqr = nearRadius * nearRadius;
        float minSqr = minDistance * minDistance;
        int best = -1;
        float bestNearestSqr = -1f;
        for (int id = 0; id < world.PickupCount; id++)
        {
            if (ledger.IsPickupTaken(id) || !world.TryGetPickupPosition(id, out Vector3 position))
            {
                continue;
            }
            float nearestSqr = float.MaxValue;
            bool inRegion = false;
            for (int p = 0; p < count; p++)
            {
                Vector3 offset = position - playerPositions[p];
                float sqr = offset.sqrMagnitude;
                if (sqr < nearestSqr)
                {
                    nearestSqr = sqr;
                }
                if (sqr <= nearSqr && Mathf.Abs(offset.y) <= maxHeightDifference)
                {
                    inRegion = true;
                }
            }
            if (inRegion && nearestSqr >= minSqr && nearestSqr > bestNearestSqr)
            {
                best = id;
                bestNearestSqr = nearestSqr;
            }
        }
        if (best < 0 || !ledger.MarkPickupGone(best))
        {
            return false;
        }
        world.ApplyPickupFaded(best);
        if (Broadcaster != null)
        {
            Broadcaster.BroadcastPickupTaken(best, NoActorClientId);
        }
        PickupFaded?.Invoke();
        return true;
    }

    /// <summary>
    /// 방장·혼자 PC: 방 안 사람들의 위치를 buffer에 채운다 (이 PC의 나는 local로 따로 넘긴다). 채운 개수를 돌려준다.
    /// </summary>
    public int ServerFillPlayerPositions(Transform local, Vector3[] buffer)
    {
        int count = 0;
        if (local != null && count < buffer.Length)
        {
            buffer[count++] = local.position;
        }
        // Dictionary를 foreach로 도는 일반적인 방법. 몇십 초에 한 번이라 괜찮다.
        foreach (KeyValuePair<ulong, RewardNetworkChannel> pair in remoteChannels)
        {
            if (pair.Value != null && count < buffer.Length)
            {
                buffer[count++] = pair.Value.transform.position;
            }
        }
        return count;
    }

    // ---------------------------------------------------------------- 판 끝

    /// <summary>
    /// 원정 실패 뒤 처음부터 다시 할 때: 혼자 하기면 돈·상자·유물을 처음 상태로 되돌린다.
    /// 방 안(방장·참가자)에서는 아무것도 하지 않는다. 모두에게 맞춰 보낼 방법은 아직 없다 (LATER.md "로비 → 새 판 시작 흐름").
    /// </summary>
    public bool RestartSoloRun()
    {
        if (clientMode || remoteChannels.Count > 0)
        {
            return false;
        }
        CreateLedger();
        world.ResetAll();
        SetLocalMoney(0);
        // 장부(서버 역할)가 새로 만들어졌으니 내 가방도 같이 비운다.
        // 안 비우면 가방엔 원석이 남는데 장부엔 없어서, 저울지기가 "팔 보물이 없다"며 사 주지 않는다 (나무 조각·돌도 그대로 남던 버그).
        if (PlayerInventory.Local != null)
        {
            PlayerInventory.Local.ResetForNewRun();
        }
        return true;
    }

    /// <summary>
    /// 판이 끝났다 (탈출). 모두의 돈과 기여도를 처음으로 공개하고 순위를 매겨 결과 화면에 보낸다.
    /// 지금은 탈출 기능이 없어서 개발용 키(F11, RewardDebugTools)로 부른다.
    /// 참가자 PC에서는 아무 일도 하지 않는다 (결과는 방장 PC가 정해서 보내 준다).
    /// </summary>
    public void EndRun()
    {
        if (clientMode)
        {
            return;
        }
        ServerRunEnding?.Invoke(); // 비밀 의뢰 성공 기여도를 먼저 더한다
        // 지금 방에 있는 사람만 순위에 넣는다 (혼자 하기면 0번 한 명).
        int count = ledger.FillRanking(ranking, slots.ActiveFlags);
        int[] shownRanking = new int[count]; // 판이 끝날 때 한 번이라 새로 만들어도 괜찮다
        Array.Copy(ranking, shownRanking, count);
        for (int i = 0; i < MaxPlayers; i++)
        {
            // 방에 없는 칸은 0으로 보낸다 (나간 사람의 숫자를 남길 이유가 없다)
            bool active = slots.IsActive(i);
            resultMoney[i] = active ? ledger.GetPocket(i) : 0;
            resultContribution[i] = active ? ledger.GetContribution(i) : 0;
        }
        // 화면 쪽에는 계산이 끝난 숫자만 보낸다
        if (resultsView != null)
        {
            resultsView.Show(shownRanking, resultMoney, resultContribution);
        }
        if (Broadcaster != null)
        {
            Broadcaster.BroadcastRunResults(shownRanking, resultMoney, resultContribution);
        }
    }
}
