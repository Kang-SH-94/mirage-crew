// =============================================================================
// RewardLedger.cs
// 역할: 보상 장부. "누가 무엇을 가져갔고, 각자 주머니에 얼마, 기여도가 몇 점인지"를 계산한다.
//       유니티 기능을 거의 쓰지 않는 순수 계산이라 자동 테스트로 확인할 수 있다.
// 붙이는 곳: 붙이지 않는다. RewardAuthority(서버 역할)가 하나 만들어서 쓴다.
//
// 사람마다 두 가지 숫자를 따로 쌓는다. 둘 다 판 도중에는 본인만 알고 (CLAUDE.md 7번), 탈출 후 결과 화면에서 공개한다.
//   주머니(골드) = 주운 돈. 비밀 행동(상점)에 쓴다.
//   기여도       = 팀을 위해 한 행동의 점수 (상자 열기, 유물 운반. 나중에 함정 피하기, 동료 돕기도).
//
// 상자 하나의 흐름:  닫힘 → 여는 중(한 사람이 잡고 있음) → 비었음 (금액은 연 사람 주머니로, 연 사람만 앎)
// 유물 하나의 흐름:  놓여 있음 ⇄ 누군가 들고 있음 → 캠프에 도착 (나른 사람 주머니 + 기여도)
//
// 함수 이름이 Try로 시작하면 "규칙에 맞으면 처리하고 true, 아니면 아무것도 안 바꾸고 false"라는 뜻이다.
// 멀티플레이에서 클라이언트가 이상한 요청(이미 가져간 보물, 남이 여는 상자)을 보내도 여기서 걸러진다.
// =============================================================================
using System;

public class RewardLedger
{
    // 아무도 잡고 있지 않다는 표시
    public const int NoPlayer = -1;

    // 서버가 상자 여는 시간을 확인할 때 봐주는 오차 (초). 네트워크 지연이나 프레임 차이로 조금 빨리 올 수 있다.
    private const float OpenTimeTolerance = 0.15f;

    private enum ChestState
    {
        Closed,
        Opening,
        Emptied,
    }

    private readonly RewardRules rules;

    private readonly int[] pocketByPlayer;
    private readonly int[] contributionByPlayer;

    // 사람별로 "팔기 전에 들고 있는 보물" 개수. [사람 * 4 + 보물 종류]. 서버만 믿는 값이라, 이상한 클라이언트가
    // 가방에 없는 보물을 팔겠다고 해도 여기 기록만큼만 팔린다 (가방 화면은 이 장부를 따라 보여 줄 뿐이다).
    private const int LootKindCount = 4;
    private readonly int[] lootHeld;

    private readonly bool[] pickupTaken;
    private readonly LootKind[] pickupKinds;  // 번호별 보물 종류 (금액을 정한다)

    private readonly int[] chestContents;     // 서버만 아는 상자 속 금액
    private readonly ChestState[] chestStates;
    private readonly int[] chestOwner;        // 지금 이 상자를 여는(또는 나누는) 사람
    private readonly float[] chestOpenStartTime;

    private readonly int[] relicCarrier;      // 지금 이 유물을 든 사람 (없으면 NoPlayer)
    private readonly bool[] relicDelivered;

    // pickupKinds: 줍는 보물 번호별 종류. 길이가 보물 개수다.
    public RewardLedger(RewardRules rules, int playerCount, LootKind[] pickupKinds, int chestCount, int relicCount, int seed)
    {
        this.rules = rules;
        pocketByPlayer = new int[playerCount];
        contributionByPlayer = new int[playerCount];
        lootHeld = new int[playerCount * LootKindCount];

        this.pickupKinds = pickupKinds ?? new LootKind[0]; // ?? : 비어 있으면(null) 오른쪽 값을 쓴다
        pickupTaken = new bool[this.pickupKinds.Length];

        chestContents = new int[chestCount];
        chestStates = new ChestState[chestCount];
        chestOwner = new int[chestCount];
        chestOpenStartTime = new float[chestCount];

        // 상자 속 금액은 지역이 시작될 때 한 번에 정한다. 같은 seed면 항상 같은 금액 (버그 재현용).
        // System.Random을 쓰는 이유: UnityEngine.Random은 게임 전체가 같이 쓰는 하나라서, 다른 코드가 쓰면 결과가 바뀐다.
        Random random = new Random(seed);
        int min = Math.Min(rules.ChestMinValue, rules.ChestMaxValue);
        int max = Math.Max(rules.ChestMinValue, rules.ChestMaxValue);
        for (int i = 0; i < chestCount; i++)
        {
            chestContents[i] = random.Next(min, max + 1); // Next(a, b)는 b를 포함하지 않아서 +1
            chestOwner[i] = NoPlayer;
        }

        relicCarrier = new int[relicCount];
        relicDelivered = new bool[relicCount];
        for (int i = 0; i < relicCount; i++)
        {
            relicCarrier[i] = NoPlayer;
        }
    }

    // ---------------------------------------------------------------- 읽기

    public int PlayerCount => pocketByPlayer.Length;

    /// <summary>이 사람의 주머니 잔액. 본인에게만 보내야 하는 값.</summary>
    public int GetPocket(int playerId)
    {
        return IsValid(playerId, pocketByPlayer.Length) ? pocketByPlayer[playerId] : 0;
    }

    /// <summary>이 사람의 기여도 (행동 점수). 판 끝 결과 화면 전까지 본인에게만 보낸다.</summary>
    public int GetContribution(int playerId)
    {
        return IsValid(playerId, contributionByPlayer.Length) ? contributionByPlayer[playerId] : 0;
    }

    public bool IsPickupTaken(int pickupId)
    {
        return IsValid(pickupId, pickupTaken.Length) && pickupTaken[pickupId];
    }

    /// <summary>
    /// 아무도 안 주운 보물을 "없어짐"으로 적는다 (오래 머문 지역에서 땅속으로 가라앉음). 누구의 돈도 바뀌지 않는다.
    /// 이미 주웠거나 번호가 틀리면 false.
    /// </summary>
    public bool MarkPickupGone(int pickupId)
    {
        if (!IsValid(pickupId, pickupTaken.Length) || pickupTaken[pickupId])
        {
            return false;
        }
        pickupTaken[pickupId] = true;
        return true;
    }

    public bool IsRelicDelivered(int relicId)
    {
        return IsValid(relicId, relicDelivered.Length) && relicDelivered[relicId];
    }

    public int GetRelicCarrier(int relicId)
    {
        return IsValid(relicId, relicCarrier.Length) ? relicCarrier[relicId] : NoPlayer;
    }

    /// <summary>
    /// 지금 맵에 남은 상자·유물·원석·우상 조각 개수. 비밀 의뢰를 나눠 줄 때만 부른다 (판에 몇 번 없는 일이라 세어도 된다).
    /// 이미 누가 가져간 것은 빼고 세므로, 늦게 들어온 사람도 이룰 수 있는 의뢰만 받는다.
    /// </summary>
    public ContractSupply CountRemaining()
    {
        int chests = 0;
        for (int i = 0; i < chestStates.Length; i++)
        {
            chests += chestStates[i] == ChestState.Closed ? 1 : 0;
        }
        int relics = 0;
        for (int i = 0; i < relicDelivered.Length; i++)
        {
            relics += relicDelivered[i] ? 0 : 1;
        }
        int gems = 0;
        int idolFragments = 0;
        for (int i = 0; i < pickupKinds.Length; i++)
        {
            if (pickupTaken[i])
            {
                continue;
            }
            gems += pickupKinds[i] == LootKind.RoughGem ? 1 : 0;
            idolFragments += pickupKinds[i] == LootKind.IdolFragment ? 1 : 0;
        }
        return new ContractSupply(chests, relics, gems, idolFragments);
    }

    // ---------------------------------------------------------------- 보물 줍기

    /// <summary>
    /// 땅의 것을 줍는다. 아직 아무도 안 주웠을 때만 된다.
    ///   - 떨어진 돈(옛 동전, 탐험가 주머니): 바로 이 사람 주머니에 골드가 들어간다. 가방 자리는 필요 없다.
    ///   - 보물(원석, 우상 조각): 이 사람의 보물 가방에 자리가 있으면 가방에 들어간다. 돈은 아직 안 들어간다:
    ///     야영지 상자에서 팔아야(TrySellAllLoot) 주머니에 들어간다. 가방이 가득이면 false이고 줍지 않은 상태로 남는다.
    /// </summary>
    public bool TryClaimPickup(int playerId, int pickupId, out LootKind kind)
    {
        kind = LootKind.OldCoins;
        if (!IsValid(playerId, pocketByPlayer.Length) || !IsValid(pickupId, pickupTaken.Length) || pickupTaken[pickupId])
        {
            return false;
        }
        kind = pickupKinds[pickupId];
        if (LootKindInfo.PaysGoldImmediately(kind))
        {
            pickupTaken[pickupId] = true;
            pocketByPlayer[playerId] += rules.GetLootValue(kind);
            return true;
        }
        if (GetLootHeldTotal(playerId) >= rules.LootBagCapacity)
        {
            return false;
        }
        pickupTaken[pickupId] = true;
        lootHeld[playerId * LootKindCount + (int)kind]++;
        return true;
    }

    /// <summary>이 사람이 팔기 전에 들고 있는 보물 개수 (종류 합계).</summary>
    public int GetLootHeldTotal(int playerId)
    {
        if (!IsValid(playerId, pocketByPlayer.Length))
        {
            return 0;
        }
        int total = 0;
        for (int i = 0; i < LootKindCount; i++)
        {
            total += lootHeld[playerId * LootKindCount + i];
        }
        return total;
    }

    /// <summary>이 사람이 들고 있는 보물 가운데 한 종류의 개수.</summary>
    public int GetLootHeld(int playerId, LootKind kind)
    {
        int index = (int)kind;
        return IsValid(playerId, pocketByPlayer.Length) && index >= 0 && index < LootKindCount ? lootHeld[playerId * LootKindCount + index] : 0;
    }

    /// <summary>
    /// 들고 있는 보물을 전부 판다. 값은 종류별 금액(RewardRules)의 합이고, 돈은 이 사람 주머니로만 들어간다.
    /// 팔 것이 없으면 아무것도 바꾸지 않고 false. 기여도는 오르지 않는다 (팔기는 행동 점수가 아니다).
    /// </summary>
    public bool TrySellAllLoot(int playerId, out int soldCount, out int gold)
    {
        soldCount = 0;
        gold = 0;
        if (!IsValid(playerId, pocketByPlayer.Length))
        {
            return false;
        }
        for (int i = 0; i < LootKindCount; i++)
        {
            int count = lootHeld[playerId * LootKindCount + i];
            soldCount += count;
            gold += count * rules.GetLootValue((LootKind)i);
            lootHeld[playerId * LootKindCount + i] = 0;
        }
        pocketByPlayer[playerId] += gold;
        return soldCount > 0;
    }

    /// <summary>
    /// 들고 있는 보물 중 이 종류 하나만 판다 (야영지 저울지기의 [팔기]). 값은 그 종류의 금액이고 이 사람 주머니로만 간다.
    /// 장부에 그 종류가 없으면 아무것도 바꾸지 않고 false. 기여도는 오르지 않는다 (모두 팔기와 같다).
    /// </summary>
    public bool TrySellOneLoot(int playerId, LootKind kind, out int gold)
    {
        gold = 0;
        int index = (int)kind;
        if (!IsValid(playerId, pocketByPlayer.Length) || index < 0 || index >= LootKindCount)
        {
            return false;
        }
        int slot = playerId * LootKindCount + index;
        if (lootHeld[slot] <= 0)
        {
            return false;
        }
        lootHeld[slot]--;
        gold = rules.GetLootValue(kind);
        pocketByPlayer[playerId] += gold;
        return true;
    }

    /// <summary>
    /// 쓰러진 대원(fromPlayerId)의 보물 하나를 가져가는 사람(toPlayerId)의 보물 가방으로 옮긴다 (시체 뒤지기).
    /// 가져가는 사람의 보물 가방이 가득이거나, 그 종류가 없으면 아무것도 바꾸지 않고 false.
    /// 돈은 움직이지 않는다 (보물은 야영지에서 팔아야 돈이 된다). 기여도도 오르지 않는다.
    /// </summary>
    public bool TryMoveLoot(int fromPlayerId, int toPlayerId, LootKind kind)
    {
        int index = (int)kind;
        if (fromPlayerId == toPlayerId || !IsValid(fromPlayerId, pocketByPlayer.Length) || !IsValid(toPlayerId, pocketByPlayer.Length)
            || index < 0 || index >= LootKindCount)
        {
            return false;
        }
        int fromSlot = fromPlayerId * LootKindCount + index;
        if (lootHeld[fromSlot] <= 0 || GetLootHeldTotal(toPlayerId) >= rules.LootBagCapacity)
        {
            return false;
        }
        lootHeld[fromSlot]--;
        lootHeld[toPlayerId * LootKindCount + index]++;
        return true;
    }

    // ---------------------------------------------------------------- 상자

    /// <summary>
    /// 상자를 열기 시작한다. 닫힌 상자만 되고, 여는 동안 다른 사람은 이 상자를 못 연다.
    /// now: 지금 시각 (초). 다 열었다는 요청이 너무 빨리 오면 거절하려고 기억해 둔다.
    /// </summary>
    public bool TryBeginChestOpen(int playerId, int chestId, float now)
    {
        if (!IsValid(playerId, pocketByPlayer.Length) || !IsValid(chestId, chestStates.Length) || chestStates[chestId] != ChestState.Closed)
        {
            return false;
        }
        chestStates[chestId] = ChestState.Opening;
        chestOwner[chestId] = playerId;
        chestOpenStartTime[chestId] = now;
        return true;
    }

    /// <summary>
    /// 여는 도중에 손을 뗐거나 맞아서 멈췄다. 상자는 다시 닫힌 상태가 되어 누구나 열 수 있다.
    /// </summary>
    public void CancelChestOpen(int playerId, int chestId)
    {
        if (IsOpeningBy(playerId, chestId))
        {
            chestStates[chestId] = ChestState.Closed;
            chestOwner[chestId] = NoPlayer;
        }
    }

    /// <summary>
    /// 다 열었다. 여는 시간을 채웠으면 상자 속 금액을 연 사람 주머니에 넣고, 기여도를 준다.
    /// contents는 "연 사람에게만" 알려 주는 금액이다. 다른 사람은 얼마였는지 모른다.
    /// </summary>
    public bool TryFinishChestOpen(int playerId, int chestId, float now, out int contents)
    {
        contents = 0;
        if (!IsOpeningBy(playerId, chestId))
        {
            return false;
        }
        if (now - chestOpenStartTime[chestId] < rules.ChestOpenSeconds - OpenTimeTolerance)
        {
            return false; // 너무 빨리 왔다 (조작된 요청이거나 버그)
        }
        contents = chestContents[chestId];
        pocketByPlayer[playerId] += contents;
        contributionByPlayer[playerId] += rules.ChestOpenContribution;
        chestStates[chestId] = ChestState.Emptied;
        chestOwner[chestId] = NoPlayer;
        return true;
    }

    public bool IsChestClosed(int chestId)
    {
        return IsValid(chestId, chestStates.Length) && chestStates[chestId] == ChestState.Closed;
    }

    private bool IsOpeningBy(int playerId, int chestId)
    {
        return IsValid(chestId, chestStates.Length) && chestStates[chestId] == ChestState.Opening && chestOwner[chestId] == playerId;
    }

    // ---------------------------------------------------------------- 무거운 유물

    /// <summary>
    /// 유물을 든다. 아무도 안 들고 있고 아직 캠프에 도착하지 않은 유물만 된다.
    /// 남이 내려놓은 유물을 내가 들어서 캠프에 가져가면 기여도는 내 것이 된다 (가로채기 가능).
    /// </summary>
    public bool TryTakeRelic(int playerId, int relicId)
    {
        if (!IsValid(playerId, pocketByPlayer.Length) || !IsValid(relicId, relicCarrier.Length) ||
            relicDelivered[relicId] || relicCarrier[relicId] != NoPlayer)
        {
            return false;
        }
        relicCarrier[relicId] = playerId;
        return true;
    }

    /// <summary>
    /// 유물을 캠프 밖에 내려놓거나 떨어뜨렸다. 이제 누구나 다시 들 수 있다.
    /// </summary>
    public void ReleaseRelic(int playerId, int relicId)
    {
        if (IsValid(relicId, relicCarrier.Length) && relicCarrier[relicId] == playerId)
        {
            relicCarrier[relicId] = NoPlayer;
        }
    }

    /// <summary>
    /// 들고 있던 유물을 캠프 안에 내려놓았다. 나른 사람 주머니에 유물 값이 들어가고 기여도도 오른다.
    /// isInsideCamp: 내려놓은 자리가 캠프 안인지 (서버 역할이 위치로 판단해서 넘긴다).
    /// </summary>
    public bool TryDeliverRelic(int playerId, int relicId, bool isInsideCamp, out int amount)
    {
        amount = 0;
        if (!isInsideCamp || !IsValid(relicId, relicCarrier.Length) || relicCarrier[relicId] != playerId || relicDelivered[relicId])
        {
            return false;
        }
        relicCarrier[relicId] = NoPlayer;
        relicDelivered[relicId] = true;
        amount = rules.RelicValue;
        pocketByPlayer[playerId] += amount;
        contributionByPlayer[playerId] += rules.RelicDeliveryContribution;
        return true;
    }

    // ---------------------------------------------------------------- 몬스터 (여우 도둑)

    /// <summary>
    /// 주머니에서 돈을 꺼낸다 (여우가 훔쳐 감). 있는 만큼만 꺼내고, 실제로 꺼낸 금액을 돌려준다.
    /// 주머니가 음수가 되는 일은 없다.
    /// </summary>
    public int TakeFromPocket(int playerId, int amount)
    {
        if (!IsValid(playerId, pocketByPlayer.Length) || amount <= 0)
        {
            return 0;
        }
        int taken = Math.Min(amount, pocketByPlayer[playerId]);
        pocketByPlayer[playerId] -= taken;
        return taken;
    }

    /// <summary>
    /// 주머니에 돈을 넣는다 (여우가 떨어뜨린 돈 주머니를 주움). 0 이하는 무시한다.
    /// </summary>
    public void AddToPocket(int playerId, int amount)
    {
        if (IsValid(playerId, pocketByPlayer.Length) && amount > 0)
        {
            pocketByPlayer[playerId] += amount;
        }
    }

    // ---------------------------------------------------------------- 그 밖의 기여도

    /// <summary>
    /// 상자·유물 말고 다른 행동의 기여도를 준다 (나중에: 함정 피하기, 동료 돕기). 서버 역할만 부른다.
    /// </summary>
    public void AddContribution(int playerId, int points)
    {
        if (IsValid(playerId, contributionByPlayer.Length) && points > 0)
        {
            contributionByPlayer[playerId] += points;
        }
    }

    // ---------------------------------------------------------------- 판 끝 순위

    /// <summary>
    /// 탈출 후 결과 화면용 순위. 1등부터 플레이어 번호를 채워 준다 (ranking 길이 = 플레이어 수).
    /// 순서: 기여도가 높은 사람이 위. 같으면 돈이 많은 사람이 위. 그것도 같으면 번호가 작은 사람이 위.
    /// 배열을 밖에서 받는 이유: 판이 끝날 때 한 번이지만 새로 만들지 않고 재사용할 수 있게.
    /// </summary>
    public void FillRanking(int[] ranking)
    {
        int count = Math.Min(ranking.Length, pocketByPlayer.Length);
        for (int i = 0; i < count; i++)
        {
            ranking[i] = i;
        }
        SortRanking(ranking, count);
    }

    /// <summary>
    /// 멀티용: 방에 있는 사람(isActive가 true인 번호)만 순위를 매긴다. 채운 사람 수를 돌려준다.
    /// 장부는 최대 인원(8칸)으로 만들어 두고, 나간 사람이나 빈 칸은 결과에 넣지 않는다.
    /// </summary>
    public int FillRanking(int[] ranking, bool[] isActive)
    {
        int count = 0;
        int limit = Math.Min(pocketByPlayer.Length, isActive.Length);
        for (int i = 0; i < limit && count < ranking.Length; i++)
        {
            if (isActive[i])
            {
                ranking[count++] = i;
            }
        }
        SortRanking(ranking, count);
        return count;
    }

    /// <summary>상자가 이미 비었는지 (늦게 들어온 사람에게 "이 상자는 열렸다"를 알려 줄 때)</summary>
    public bool IsChestEmptied(int chestId)
    {
        return IsValid(chestId, chestStates.Length) && chestStates[chestId] == ChestState.Emptied;
    }

    /// <summary>이 사람이 들고 있던 유물을 모두 내려놓게 한다 (방에서 나갔을 때). 내려놓은 유물 수를 돌려준다.</summary>
    public int ReleaseAllRelicsOf(int playerId, int[] releasedRelicIds)
    {
        int count = 0;
        for (int i = 0; i < relicCarrier.Length; i++)
        {
            if (relicCarrier[i] == playerId)
            {
                relicCarrier[i] = NoPlayer;
                if (count < releasedRelicIds.Length)
                {
                    releasedRelicIds[count] = i;
                }
                count++;
            }
        }
        return count;
    }

    /// <summary>이 사람이 열던 상자를 닫는다 (방에서 나갔을 때)</summary>
    public void CancelAllChestsOf(int playerId)
    {
        for (int i = 0; i < chestStates.Length; i++)
        {
            if (chestStates[i] == ChestState.Opening && chestOwner[i] == playerId)
            {
                chestStates[i] = ChestState.Closed;
                chestOwner[i] = NoPlayer;
            }
        }
    }

    /// <summary>
    /// 이 번호 칸의 주머니와 기여도를 0으로 비운다. 멀티에서 나간 사람의 빈 칸을 새로 들어온 사람에게 줄 때 쓴다
    /// (앞사람의 돈을 물려받지 않게).
    /// </summary>
    public void ResetPlayer(int playerId)
    {
        if (IsValid(playerId, pocketByPlayer.Length))
        {
            pocketByPlayer[playerId] = 0;
            contributionByPlayer[playerId] = 0;
            for (int i = 0; i < LootKindCount; i++)
            {
                lootHeld[playerId * LootKindCount + i] = 0;
            }
        }
    }

    // ranking 앞쪽 count칸을 순위대로 정렬한다.
    // 사람 수가 많아야 8명이라 단순한 삽입 정렬이면 충분하다 (LINQ는 메모리를 써서 피한다).
    private void SortRanking(int[] ranking, int count)
    {
        for (int i = 1; i < count; i++)
        {
            int current = ranking[i];
            int j = i - 1;
            while (j >= 0 && RanksAbove(current, ranking[j]))
            {
                ranking[j + 1] = ranking[j];
                j--;
            }
            ranking[j + 1] = current;
        }
    }

    // a가 b보다 순위가 위인지
    private bool RanksAbove(int a, int b)
    {
        if (contributionByPlayer[a] != contributionByPlayer[b])
        {
            return contributionByPlayer[a] > contributionByPlayer[b];
        }
        if (pocketByPlayer[a] != pocketByPlayer[b])
        {
            return pocketByPlayer[a] > pocketByPlayer[b];
        }
        return a < b;
    }

    // ---------------------------------------------------------------- 쓰기 (야영지 보급 상자)

    /// <summary>
    /// 주머니에서 돈을 쓴다. 잔액이 모자라면 아무것도 빼지 않고 false (잔액이 음수가 되는 일은 없다).
    /// 기여도는 오르지 않는다: 돈을 쓰는 것은 행동 점수가 아니다.
    /// </summary>
    public bool TrySpend(int playerId, int amount)
    {
        if (!IsValid(playerId, pocketByPlayer.Length) || amount <= 0 || pocketByPlayer[playerId] < amount)
        {
            return false;
        }
        pocketByPlayer[playerId] -= amount;
        return true;
    }

    // ---------------------------------------------------------------- 도움 함수

    // 번호가 목록 범위 안인지. 이상한 번호가 와도 오류로 멈추지 않고 거절하려고.
    private static bool IsValid(int index, int length)
    {
        return index >= 0 && index < length;
    }
}
