// =============================================================================
// PickpocketAuthority.cs
// 역할: 누구나 쓰는 방해 행동 "몰래 배낭 뒤지기(소매치기)"의 서버 역할.
//       동료의 등 뒤에서 E를 길게 누르면(PickpocketTarget) 방장 PC가 정말 뒤에 있는지·손이 닿는지·횟수가 남았는지 보고,
//       그 동료의 숨은 주머니에서 조금(25%, 10~40 골드)을 도둑 주머니로 옮긴다.
//       뒤지려면 야영지 보급 상자에서 산 "소매치기 장갑"이 있어야 하고, 한 번 뒤질 때마다 하나 닳는다.
//       장갑 개수는 방장이 센다 (가방 숫자는 보여 주기용으로 이 값에 맞춘다). 고친 클라이언트가 장갑 없이 훔치지 못하게.
// 붙이는 곳: 씬의 RewardSystem 오브젝트 (보상 시스템 만들기 도구가 RewardAuthority 옆에 붙인다).
//
// 누가 무엇을 모르게 되나 (CLAUDE.md 0번, 7번):
//   - 잃은 사람: "누군가 내 배낭을 뒤졌다! -12 골드"만 안다. 누가 했는지는 모른다 → 그때 뒤에 있던 사람을 의심한다.
//   - 다른 대원: 아무 소식도 없다. 배낭에 두 손을 대는 모습(ActionPoseNetworkChannel)을 봤다면 알 수 있다 → 목격자가 생긴다.
//   - 신기루만이 아니라 누구나 한다 (기획서). "돈이 왜 비었지?"가 신기루 짓인지 욕심쟁이 짓인지 가리기 어렵다.
//   - 잔액은 원래 서로 모른다. 훔친 금액은 도둑 화면에만 뜬다.
//   - 누가 장갑을 샀는지도 모른다. 보급 상자 앞에 선 모습만 보인다.
// 혼자 하기에서는 남의 대원이 없어서 저절로 생기지 않는다.
// 성능: 요청이 올 때만 일한다. Update가 없다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class PickpocketAuthority : MonoBehaviour
{
    // 결과 (네트워크로 보내기 쉽게 byte)
    public const byte StealDone = 0;
    public const byte StealNoneLeft = 1;
    public const byte StealTooFar = 2;
    public const byte StealSeen = 3;     // 뒤가 아니었다 (상대가 돌아섰다)
    public const byte StealInvalid = 4;  // 쓰러졌거나, 없는 사람이거나, 자기 자신

    [SerializeField, Tooltip("뒤 판정 각도, 손 닿는 거리, 훔치는 금액, 지역마다 횟수")]
    private PickpocketRules rules = new PickpocketRules();

    [SerializeField, Range(0f, 40f), Tooltip("방장 판정에서 뒤 각도를 봐주는 폭 (도). 상대가 막 돌아선 순간의 네트워크 지연")]
    private float serverAngleSlack = 20f;

    [SerializeField, Range(0f, 2f), Tooltip("방장 판정에서 손 닿는 거리를 봐주는 폭 (미터)")]
    private float serverReachSlack = 0.8f;

    [Header("연결 (보상 시스템 만들기 도구가 채운다)")]
    [SerializeField, Tooltip("보상 서버 역할. 주머니 옮기기와 장부 칸을 여기서 한다")]
    private RewardAuthority rewards;

    /// <summary>화면 쪽(PickpocketTarget)이 같은 규칙으로 미리 안내를 정한다</summary>
    public PickpocketRules Rules => rules;

    /// <summary>이 PC의 내가 가진 소매치기 장갑 수 (방장이 알려 준 값)</summary>
    public int LocalUsesLeft { get; private set; }

    private int[] usesLeftBySlot;
    private RunDirector director;
    private ExileVoteAuthority exileVote;
    private Transform localPlayer;
    private readonly Dictionary<ulong, PickpocketNetworkChannel> channels = new Dictionary<ulong, PickpocketNetworkChannel>(RewardAuthority.MaxPlayers);
    private PickpocketNetworkChannel localChannel;

    private bool IsClientMode => rewards != null && rewards.IsClientMode;

    private void Awake()
    {
        usesLeftBySlot = new int[RewardAuthority.MaxPlayers];
        director = FindAnyObjectByType<RunDirector>();
        exileVote = FindAnyObjectByType<ExileVoteAuthority>(); // 없으면 추방 없음
        PlayerMovement movement = FindAnyObjectByType<PlayerMovement>(); // 씬의 내 캐릭터 (하나)
        localPlayer = movement != null ? movement.transform : null;
        // 여기서 ResetAll()을 부르지 않는다: ResetAll은 RewardAuthority의 슬롯 표(ServerActiveSlots)를 읽는데,
        // 스크립트 Awake 순서는 정해져 있지 않아서 RewardAuthority.Awake가 아직 안 돌았으면 슬롯 표가 비어 NullReferenceException이 났다
        // (넓은 협곡 테스트 맵, 2026-12-13). 장갑 개수 배열은 새로 만들면 모두 0이라 따로 0으로 맞출 필요가 없다.
        // 처음부터 다시 하기(ServerLedgerReset)와 새 대원 입장(ServerSlotJoined) 때는 슬롯 표가 준비된 뒤라 그때 맞춘다.
    }

    private void OnEnable()
    {
        if (rewards != null)
        {
            rewards.ServerSlotJoined += HandleSlotJoined;
            rewards.ServerLedgerReset += ResetAll;          // 처음부터 다시 하면 장갑도 없어진다
            rewards.ServerSupplyBought += HandleSupplyBought; // 보급 상자에서 장갑을 샀다
            rewards.ServerCanBuySupply = CanBuySupply;      // 한도(2개)를 넘는 구매는 돈을 받기 전에 막는다
        }
    }

    private void OnDisable()
    {
        if (rewards != null)
        {
            rewards.ServerSlotJoined -= HandleSlotJoined;
            rewards.ServerLedgerReset -= ResetAll;
            rewards.ServerSupplyBought -= HandleSupplyBought;
            if (rewards.ServerCanBuySupply == (System.Func<int, ItemKind, int, bool>)CanBuySupply)
            {
                rewards.ServerCanBuySupply = null;
            }
        }
    }

    // ---------------------------------------------------------------- 서버: 장갑 개수

    private void ResetAll()
    {
        if (usesLeftBySlot == null || IsClientMode)
        {
            return;
        }
        for (int slot = 0; slot < usesLeftBySlot.Length; slot++)
        {
            usesLeftBySlot[slot] = 0;
            SendUses(slot);
        }
    }

    private void HandleSlotJoined(int slot)
    {
        usesLeftBySlot[slot] = 0; // 새로 들어온 사람은 장갑이 없다
        SendUses(slot);
    }

    private bool CanBuySupply(int slot, ItemKind kind, int quantity)
    {
        if (kind != ItemKind.PickpocketGloves)
        {
            return true; // 다른 물건은 이 역할이 정하지 않는다
        }
        return slot >= 0 && slot < usesLeftBySlot.Length && rules.CanHoldMore(usesLeftBySlot[slot], quantity);
    }

    private void HandleSupplyBought(int slot, ItemKind kind, int quantity)
    {
        if (kind != ItemKind.PickpocketGloves || slot < 0 || slot >= usesLeftBySlot.Length)
        {
            return;
        }
        usesLeftBySlot[slot] = System.Math.Min(rules.MaxGlovesHeld, usesLeftBySlot[slot] + quantity);
        SendUses(slot);
    }

    private void SendUses(int slot)
    {
        if (rewards == null)
        {
            return;
        }
        if (slot == RewardPlayerSlots.LocalSlot)
        {
            SetLocalUses(usesLeftBySlot[slot]);
            return;
        }
        if (rewards.ServerActiveSlots[slot] && channels.TryGetValue(rewards.ServerClientIdOfSlot(slot), out PickpocketNetworkChannel channel) && channel != null)
        {
            channel.SendUsesToOwner(usesLeftBySlot[slot]);
        }
    }

    // ---------------------------------------------------------------- 요청

    /// <summary>이 PC의 내가 그 대원(접속 번호)의 배낭을 뒤졌다 (PickpocketTarget이 다 누른 뒤 부른다).</summary>
    public void RequestSteal(ulong victimClientId)
    {
        if (IsClientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestSteal(victimClientId);
            }
            return;
        }
        if (rewards == null || localPlayer == null)
        {
            return;
        }
        ServerSteal(RewardPlayerSlots.LocalSlot, localPlayer.position, victimClientId);
    }

    public void ServerHandleSteal(ulong thiefClientId, Vector3 thiefPosition, ulong victimClientId)
    {
        if (IsClientMode || rewards == null)
        {
            return;
        }
        int thiefSlot = rewards.ServerSlotOfClient(thiefClientId);
        if (thiefSlot != RewardPlayerSlots.NoSlot)
        {
            ServerSteal(thiefSlot, thiefPosition, victimClientId);
        }
    }

    private void ServerSteal(int thiefSlot, Vector3 thiefPosition, ulong victimClientId)
    {
        int victimSlot = rewards.ServerSlotOfClient(victimClientId);
        Transform victim = VictimTransform(victimSlot, victimClientId);
        byte result;
        int taken = 0;
        if (victimSlot == RewardPlayerSlots.NoSlot || victimSlot == thiefSlot || victim == null
            || !IsSlotAlive(thiefSlot) || !IsSlotAlive(victimSlot)
            || (exileVote != null && exileVote.ServerIsSlotExiled(thiefSlot))) // 길 잃은 자는 못 한다 (화면 쪽 검사를 우회한 요청 대비)
        {
            result = StealInvalid;
        }
        else if (usesLeftBySlot[thiefSlot] <= 0)
        {
            result = StealNoneLeft;
        }
        else
        {
            Vector3 offset = thiefPosition - victim.position;
            Vector3 forward = victim.forward;
            if (!rules.IsInReach(offset.x, offset.z, serverReachSlack))
            {
                result = StealTooFar;
            }
            else if (!rules.IsBehind(forward.x, forward.z, offset.x, offset.z, serverAngleSlack))
            {
                result = StealSeen;
            }
            else
            {
                usesLeftBySlot[thiefSlot]--;
                int amount = rules.StealAmount(rewards.ServerGetPocket(victimClientId));
                taken = amount > 0 ? rewards.ServerTakeFromPocket(victimClientId, amount) : 0;
                if (taken > 0)
                {
                    rewards.ServerAddToPocket(rewards.ServerClientIdOfSlot(thiefSlot), taken);
                    SendRobbed(victimSlot, taken);
                }
                result = StealDone;
            }
        }
        SendResult(thiefSlot, result, taken);
    }

    // 뒤짐을 당하는 사람의 몸: 방장 자신이면 씬의 내 캐릭터, 아니면 그 사람 대원(위치·방향은 네트워크로 맞춰진 값)
    private Transform VictimTransform(int victimSlot, ulong victimClientId)
    {
        if (victimSlot == RewardPlayerSlots.LocalSlot)
        {
            return localPlayer;
        }
        return channels.TryGetValue(victimClientId, out PickpocketNetworkChannel channel) && channel != null ? channel.transform : null;
    }

    private bool IsSlotAlive(int slot)
    {
        if (director == null)
        {
            return true; // 진행 관리자가 없는 시험 맵
        }
        return slot == RewardPlayerSlots.LocalSlot ? director.IsLocalAlive : director.IsRemoteAlive(rewards.ServerClientIdOfSlot(slot));
    }

    private void SendResult(int thiefSlot, byte result, int taken)
    {
        int left = usesLeftBySlot[thiefSlot];
        if (thiefSlot == RewardPlayerSlots.LocalSlot)
        {
            ClientReceiveResult(result, taken, left);
        }
        else if (channels.TryGetValue(rewards.ServerClientIdOfSlot(thiefSlot), out PickpocketNetworkChannel channel) && channel != null)
        {
            channel.SendResultToOwner(result, taken, left);
        }
    }

    private void SendRobbed(int victimSlot, int lost)
    {
        if (victimSlot == RewardPlayerSlots.LocalSlot)
        {
            ClientReceiveRobbed(lost);
        }
        else if (channels.TryGetValue(rewards.ServerClientIdOfSlot(victimSlot), out PickpocketNetworkChannel channel) && channel != null)
        {
            channel.SendRobbedToOwner(lost);
        }
    }

    // ---------------------------------------------------------------- 이 PC 화면

    public void ClientReceiveResult(byte result, int taken, int usesLeft)
    {
        SetLocalUses(usesLeft);
        PlayerInventory inventory = PlayerInventory.Local;
        if (inventory == null)
        {
            return;
        }
        switch (result)
        {
            case StealDone:
                if (taken > 0)
                {
                    AudioDirector.PlaySfx2D(SfxNames.Coin);
                    inventory.ShowNotice("pickpocket.done", taken);
                }
                else
                {
                    inventory.ShowNotice("pickpocket.empty");
                }
                break;
            case StealNoneLeft:
                inventory.ShowNotice("pickpocket.none");
                break;
            case StealSeen:
                inventory.ShowNotice("pickpocket.turned");
                break;
            default:
                inventory.ShowNotice("pickpocket.failed");
                break;
        }
    }

    public void ClientReceiveUses(int usesLeft)
    {
        SetLocalUses(usesLeft);
    }

    // 방장이 센 장갑 수를 받아 두고, 가방에 보이는 장갑 수도 같게 맞춘다
    private void SetLocalUses(int usesLeft)
    {
        LocalUsesLeft = usesLeft;
        if (PlayerInventory.Local != null)
        {
            PlayerInventory.Local.SyncCount(ItemKind.PickpocketGloves, usesLeft);
        }
    }

    public void ClientReceiveRobbed(int lost)
    {
        // 잔액 숫자는 보상 쪽이 이미 바꿨다. 여기서는 "왜 줄었는지"만 알린다 (누가 했는지는 모른다).
        AudioDirector.PlaySfx2D(SfxNames.UiClick);
        if (PlayerInventory.Local != null)
        {
            PlayerInventory.Local.ShowNotice("pickpocket.robbed", lost);
        }
    }

    // ---------------------------------------------------------------- 통로 등록

    public void RegisterChannel(PickpocketNetworkChannel channel)
    {
        channels[channel.OwnerId] = channel;
        if (channel.IsLocalOwner)
        {
            localChannel = channel;
        }
        // 방장 PC: 통로가 장부 칸보다 늦게 생겼을 수 있어서 횟수를 다시 알린다
        if (!IsClientMode && rewards != null && !channel.IsLocalOwner)
        {
            int slot = rewards.ServerSlotOfClient(channel.OwnerId);
            if (slot != RewardPlayerSlots.NoSlot)
            {
                SendUses(slot);
            }
        }
    }

    public void UnregisterChannel(PickpocketNetworkChannel channel)
    {
        if (channels.TryGetValue(channel.OwnerId, out PickpocketNetworkChannel known) && known == channel)
        {
            channels.Remove(channel.OwnerId);
        }
        if (localChannel == channel)
        {
            localChannel = null;
        }
    }
}
