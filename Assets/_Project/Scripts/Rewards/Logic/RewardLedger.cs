// =============================================================================
// RewardLedger.cs
// 역할: 보상 장부. "누가 무엇을 가져갔고, 팀 금고와 각자 주머니에 얼마가 있는지"를 계산한다.
//       유니티 기능을 거의 쓰지 않는 순수 계산이라 자동 테스트로 확인할 수 있다.
// 붙이는 곳: 붙이지 않는다. RewardAuthority(서버 역할)가 하나 만들어서 쓴다.
//
// 돈이 들어가는 두 곳:
//   팀 금고  = 모두에게 공개. 넣은 만큼 "기여도"가 올라가고, 판이 끝나면 기여도로 순위와 몫을 나눈다.
//   주머니   = 나만 아는 잔액 (CLAUDE.md 7번). 비밀 행동(상점)에 쓴다.
//
// 상자 하나의 흐름:  닫힘 → 여는 중(한 사람이 잡고 있음) → 나누기 기다림(연 사람만 금액을 앎) → 비었음
// 유물 하나의 흐름:  놓여 있음 ⇄ 누군가 들고 있음 → 캠프에 도착(팀 금고에 들어감)
//
// 함수 이름이 Try로 시작하면 "규칙에 맞으면 처리하고 true, 아니면 아무것도 안 바꾸고 false"라는 뜻이다.
// 멀티플레이에서 클라이언트가 이상한 요청(이미 가져간 보석, 남이 여는 상자)을 보내도 여기서 걸러진다.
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
        AwaitingSplit,
        Emptied,
    }

    private readonly RewardRules rules;

    private readonly int[] pocketByPlayer;
    private readonly int[] contributionByPlayer;
    private int teamVault;

    private readonly bool[] pickupTaken;

    private readonly int[] chestContents;     // 서버만 아는 상자 속 금액
    private readonly ChestState[] chestStates;
    private readonly int[] chestOwner;        // 지금 이 상자를 여는(또는 나누는) 사람
    private readonly float[] chestOpenStartTime;

    private readonly int[] relicCarrier;      // 지금 이 유물을 든 사람 (없으면 NoPlayer)
    private readonly bool[] relicDelivered;

    public RewardLedger(RewardRules rules, int playerCount, int pickupCount, int chestCount, int relicCount, int seed)
    {
        this.rules = rules;
        pocketByPlayer = new int[playerCount];
        contributionByPlayer = new int[playerCount];

        pickupTaken = new bool[pickupCount];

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

    /// <summary>팀 금고 합계. 모두에게 공개되는 값.</summary>
    public int TeamVault => teamVault;

    /// <summary>이 사람의 주머니 잔액. 본인에게만 보내야 하는 값.</summary>
    public int GetPocket(int playerId)
    {
        return IsValid(playerId, pocketByPlayer.Length) ? pocketByPlayer[playerId] : 0;
    }

    /// <summary>이 사람이 팀 금고에 넣은 총액 (판 끝 순위에 쓴다).</summary>
    public int GetContribution(int playerId)
    {
        return IsValid(playerId, contributionByPlayer.Length) ? contributionByPlayer[playerId] : 0;
    }

    public bool IsPickupTaken(int pickupId)
    {
        return IsValid(pickupId, pickupTaken.Length) && pickupTaken[pickupId];
    }

    public bool IsRelicDelivered(int relicId)
    {
        return IsValid(relicId, relicDelivered.Length) && relicDelivered[relicId];
    }

    public int GetRelicCarrier(int relicId)
    {
        return IsValid(relicId, relicCarrier.Length) ? relicCarrier[relicId] : NoPlayer;
    }

    // ---------------------------------------------------------------- 보석 줍기

    /// <summary>
    /// 보석을 줍는다. 아직 아무도 안 주웠으면 주운 사람 주머니에 돈을 넣고 true.
    /// </summary>
    public bool TryClaimPickup(int playerId, int pickupId, out int amount)
    {
        amount = 0;
        if (!IsValid(playerId, pocketByPlayer.Length) || !IsValid(pickupId, pickupTaken.Length) || pickupTaken[pickupId])
        {
            return false;
        }
        pickupTaken[pickupId] = true;
        amount = rules.PickupValue;
        pocketByPlayer[playerId] += amount;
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
    /// 다 열었다. 여는 시간을 채웠으면 상자 속 금액을 "연 사람에게만" 알려 준다 (돈은 아직 아무 데도 안 들어감).
    /// 연 사람은 이어서 TryConfirmChestSplit으로 금고/주머니에 나눈다.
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
        chestStates[chestId] = ChestState.AwaitingSplit;
        contents = chestContents[chestId];
        return true;
    }

    /// <summary>
    /// 연 사람이 금액을 나눈다. vaultAmount는 팀 금고로, 나머지는 몰래 자기 주머니로.
    /// 금고에 넣은 만큼 기여도가 오른다. 다른 사람은 금고가 얼마 늘었는지만 볼 수 있다.
    /// </summary>
    public bool TryConfirmChestSplit(int playerId, int chestId, int vaultAmount, out int pocketAmount)
    {
        pocketAmount = 0;
        if (!IsValid(chestId, chestStates.Length) || chestStates[chestId] != ChestState.AwaitingSplit || chestOwner[chestId] != playerId)
        {
            return false;
        }
        int contents = chestContents[chestId];
        if (vaultAmount < 0 || vaultAmount > contents)
        {
            return false; // 상자보다 많이 넣거나 음수는 안 된다
        }
        pocketAmount = contents - vaultAmount;
        teamVault += vaultAmount;
        contributionByPlayer[playerId] += vaultAmount;
        pocketByPlayer[playerId] += pocketAmount;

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
    /// 들고 있던 유물을 캠프 안에 내려놓았다. 팀 금고에 유물 값이 들어가고 기여도는 나른 사람 것이 된다.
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
        teamVault += amount;
        contributionByPlayer[playerId] += amount;
        return true;
    }

    // ---------------------------------------------------------------- 도움 함수

    // 번호가 목록 범위 안인지. 이상한 번호가 와도 오류로 멈추지 않고 거절하려고.
    private static bool IsValid(int index, int length)
    {
        return index >= 0 && index < length;
    }
}
