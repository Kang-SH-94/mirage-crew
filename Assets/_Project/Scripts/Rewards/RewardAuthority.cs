// =============================================================================
// RewardAuthority.cs
// 역할: 보상의 "서버 역할". 보상 장부(RewardLedger)를 혼자 들고, 줍기·상자·유물 요청이 규칙에 맞는지 판정한다.
//       상자 속 금액, 각자의 주머니 잔액과 기여도는 여기서만 알고, 해당하는 사람에게만 알려 준다.
//       판이 끝나면(탈출) 모두의 돈과 기여도를 한 번에 공개하고 순위를 매긴다.
// 붙이는 곳: 씬의 RewardSystem 오브젝트 (맵 빌더가 만든다). 지역마다 하나.
//
// 지금은 혼자 하는 프로토타입이라 같은 컴퓨터 안에서 함수로 부르지만,
// 멀티플레이를 붙이면 이 스크립트는 서버(방장)에서만 돌고, 아래 Try... 함수들이 "요청 메시지"가 된다.
//   - 결과 중 금액(상자 속, 주머니)은 요청한 사람에게만 보낸다.
//   - 판 끝 결과(EndRun)만 모두에게 보낸다.
// 화면 쪽 스크립트(TreasurePickup, RewardChest, HeavyRelic)는 번호(id)만 들고 있고, 금액을 모른다.
// =============================================================================
using System;
using UnityEngine;

public class RewardAuthority : MonoBehaviour
{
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

    [SerializeField, Tooltip("무거운 유물 개수")]
    private int relicCount;

    [SerializeField, Tooltip("유물을 내려놓으면 돈과 기여도가 되는 캠프의 가운데")]
    private Transform campCenter;

    [SerializeField, Tooltip("캠프 반지름 (미터). 이 안에 유물을 내려놓아야 한다")]
    private float campRadius = 6f;

    [Header("연결")]
    [SerializeField, Tooltip("플레이어 번호 순서대로 지갑. 혼자 하는 프로토타입은 하나뿐 (번호 0)")]
    private PlayerWallet[] playerWallets;

    [SerializeField, Tooltip("판 끝 결과 화면")]
    private RunResultsView resultsView;

    // 상자를 열었을 때 "연 사람에게만" 금액을 알린다. 넘겨주는 값: (플레이어 번호, 금액)
    // 멀티에서는 그 플레이어에게만 가는 메시지다.
    public event Action<int, int> ChestLootRevealed;

    // ---- 서버만 아는 값 ----
    private RewardLedger ledger;
    // 판 끝 결과 (재사용하는 배열). 순위와, 플레이어 번호별 돈·기여도.
    private int[] ranking;
    private int[] resultMoney;
    private int[] resultContribution;

    /// <summary>상자를 열 때 눌러야 하는 시간. 화면 쪽 진행 막대에 쓴다 (공개해도 되는 값).</summary>
    public float ChestOpenSeconds => rules.ChestOpenSeconds;

    private void Awake()
    {
        // Awake에서 만드는 이유: 다른 스크립트의 Start가 장부를 써도 이미 만들어져 있게.
        int seed = fixedSeed != 0 ? fixedSeed : UnityEngine.Random.Range(1, int.MaxValue);
        int playerCount = playerWallets != null ? playerWallets.Length : 0;
        ledger = new RewardLedger(rules, playerCount, pickupKinds, chestCount, relicCount, seed);
        ranking = new int[playerCount];
        resultMoney = new int[playerCount];
        resultContribution = new int[playerCount];
    }

    // ---------------------------------------------------------------- 줍는 보물

    public bool TryClaimPickup(int playerId, int pickupId)
    {
        if (!ledger.TryClaimPickup(playerId, pickupId, out int amount))
        {
            return false;
        }
        SendPocketToPlayer(playerId, amount);
        return true;
    }

    // ---------------------------------------------------------------- 상자

    public bool TryBeginChestOpen(int playerId, int chestId)
    {
        // 시간은 서버 시계로 잰다. 클라이언트가 "다 열었어요"를 빨리 보내도 장부가 거절한다.
        return ledger.TryBeginChestOpen(playerId, chestId, Time.time);
    }

    public void CancelChestOpen(int playerId, int chestId)
    {
        ledger.CancelChestOpen(playerId, chestId);
    }

    /// <summary>
    /// 다 열었다. 성공하면 상자 속 금액이 연 사람 주머니로 바로 들어가고 기여도가 오른다.
    /// 금액은 연 사람에게만 알린다 (ChestLootRevealed).
    /// </summary>
    public bool TryFinishChestOpen(int playerId, int chestId)
    {
        if (!ledger.TryFinishChestOpen(playerId, chestId, Time.time, out int contents))
        {
            return false;
        }
        SendPocketToPlayer(playerId, contents);
        ChestLootRevealed?.Invoke(playerId, contents);
        return true;
    }

    // ---------------------------------------------------------------- 유물

    public bool TryTakeRelic(int playerId, int relicId)
    {
        return ledger.TryTakeRelic(playerId, relicId);
    }

    public void ReleaseRelic(int playerId, int relicId)
    {
        ledger.ReleaseRelic(playerId, relicId);
    }

    /// <summary>
    /// 유물을 이 자리에 내려놓았다. 캠프 안이면 나른 사람 주머니에 돈을 넣고 기여도를 올린 뒤 true.
    /// 자리 판정도 서버가 한다 (클라이언트가 "캠프 안이에요"라고 우겨도 소용없게).
    /// </summary>
    public bool TryDeliverRelic(int playerId, int relicId, Vector3 position)
    {
        if (!ledger.TryDeliverRelic(playerId, relicId, IsInsideCamp(position), out int amount))
        {
            return false;
        }
        SendPocketToPlayer(playerId, amount);
        return true;
    }

    /// <summary>이 위치가 캠프 안인지. 캠프 위치는 모두가 아는 정보라 화면 안내에도 쓴다.</summary>
    public bool IsInsideCamp(Vector3 position)
    {
        if (campCenter == null)
        {
            return false;
        }
        // 높이는 빼고 바닥 거리만 잰다. 제곱끼리 비교하면 제곱근 계산(느림)을 안 해도 된다.
        float dx = position.x - campCenter.position.x;
        float dz = position.z - campCenter.position.z;
        return dx * dx + dz * dz <= campRadius * campRadius;
    }

    // ---------------------------------------------------------------- 판 끝

    /// <summary>
    /// 판이 끝났다 (탈출). 모두의 돈과 기여도를 처음으로 공개하고 순위를 매겨 결과 화면에 보낸다.
    /// 지금은 탈출 기능이 없어서 개발용 키(F11, RewardDebugTools)로 부른다.
    /// </summary>
    public void EndRun()
    {
        ledger.FillRanking(ranking);
        for (int i = 0; i < ranking.Length; i++)
        {
            resultMoney[i] = ledger.GetPocket(i);
            resultContribution[i] = ledger.GetContribution(i);
        }
        // 화면 쪽에는 계산이 끝난 숫자만 보낸다 (멀티에서는 모두에게 가는 메시지)
        if (resultsView != null)
        {
            resultsView.Show(ranking, resultMoney, resultContribution);
        }
    }

    // ---------------------------------------------------------------- 보내기

    // 그 사람 주머니에 돈을 넣는다. 멀티에서는 "이 사람에게만" 보내는 메시지 자리.
    private void SendPocketToPlayer(int playerId, int amount)
    {
        if (amount <= 0 || playerWallets == null || playerId < 0 || playerId >= playerWallets.Length)
        {
            return;
        }
        PlayerWallet wallet = playerWallets[playerId];
        if (wallet != null)
        {
            wallet.AddMoney(amount);
        }
    }
}
