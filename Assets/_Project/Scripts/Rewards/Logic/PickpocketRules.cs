// =============================================================================
// PickpocketRules.cs
// 역할: 방해 행동 "몰래 주머니 뒤지기(소매치기)"의 규칙. 뒤에서만 되는지, 얼마를 훔치는지, 장갑을 몇 개까지 드는지.
// 붙이는 곳: 어디에도 붙이지 않는다. 방장·혼자 PC의 PickpocketAuthority와 화면 쪽 안내(PickpocketTarget)가 부른다.
//            Unity 없이 도는 순수 C#라 자동 검사(EditMode 테스트)가 지킨다.
//
// 기획서 "방해 행동" 표: 소매치기 = 동료 지갑에서 돈을 몰래 조금 훔친다. 신기루만이 아니라 누구나 한다
//   (그래야 돈이 비었을 때 "신기루 짓인가, 욕심쟁이 짓인가"를 가리기 어렵다).
// 추천 값 (테스트 뒤 정한다):
//   - 상대 등 뒤(상대가 바라보는 쪽에서 110도 넘게 벗어난 곳)에서, 2.2m 안에서만 된다. 마주 보면 못 한다.
//   - 상대 주머니의 25%, 적어도 10, 많아야 40 골드. 주머니가 10보다 적으면 있는 만큼.
//   - 야영지 보급 상자에서 "소매치기 장갑"(20 골드)을 사야 한다 (2026-12-13 사용자: 공짜 대신 사는 것으로).
//     한 번 뒤지면 하나 닳고, 한 번에 2개까지 든다. 값을 치르니 훔치는 양은 값보다 크게 둔다.
//     장갑을 사는 모습은 남에게 보여도 무엇을 샀는지는 모른다 → "저 사람 상자에서 뭘 샀지?"가 생긴다.
// =============================================================================
using System;
using UnityEngine;

// [Serializable]: 서버 역할의 Inspector에 이 숫자들이 그대로 보이게 한다 (MirageRoleRules와 같은 방식).
[Serializable]
public class PickpocketRules
{
    [SerializeField, Range(60f, 170f), Tooltip("등 뒤로 치는 각도 (도). 상대가 바라보는 쪽에서 이만큼 넘게 벗어나야 뒤질 수 있다")]
    private float minBehindDegrees = 110f;

    [SerializeField, Min(0.5f), Tooltip("손이 닿는 거리 (미터, 몸 가운데끼리). 방장은 네트워크 오차를 생각해 조금 더 봐준다")]
    private float maxDistance = 2.2f;

    [SerializeField, Range(0f, 1f), Tooltip("상대 주머니에서 훔치는 비율")]
    private float stealFraction = 0.25f;

    [SerializeField, Min(0), Tooltip("한 번에 훔치는 가장 적은 금액 (주머니에 그만큼 있을 때)")]
    private int minSteal = 10;

    [SerializeField, Min(1), Tooltip("한 번에 훔치는 가장 많은 금액. 크면 팀이 서로 등을 안 보이려고만 한다")]
    private int maxSteal = 40;

    [SerializeField, Min(1), Tooltip("소매치기 장갑을 한 번에 들 수 있는 개수 (가방 PlayerInventory의 한도와 같게 둔다)")]
    private int maxGlovesHeld = 2;

    public float MaxDistance => maxDistance;
    public int MaxSteal => maxSteal;
    public int MaxGlovesHeld => maxGlovesHeld;

    /// <summary>지금 장갑이 held개일 때 bought개를 더 살 수 있는지 (한도를 넘으면 안 된다).</summary>
    public bool CanHoldMore(int held, int bought)
    {
        return bought > 0 && held + bought <= maxGlovesHeld;
    }

    /// <summary>
    /// 도둑이 상대의 등 뒤에 있는지. 위에서 내려다본 평면(x, z)으로만 잰다.
    /// victimForward: 상대가 바라보는 방향, victimToThief: 상대 몸에서 도둑 몸으로 가는 방향.
    /// slackDegrees: 방장이 판정할 때 네트워크 지연(상대가 막 돌아선 경우)을 봐주는 각도. 화면 안내는 0으로 엄격하게 본다.
    /// </summary>
    public bool IsBehind(float victimForwardX, float victimForwardZ, float victimToThiefX, float victimToThiefZ, float slackDegrees = 0f)
    {
        float forwardLength = (float)Math.Sqrt(victimForwardX * victimForwardX + victimForwardZ * victimForwardZ);
        float offsetLength = (float)Math.Sqrt(victimToThiefX * victimToThiefX + victimToThiefZ * victimToThiefZ);
        if (forwardLength < 1e-4f || offsetLength < 1e-4f)
        {
            return false; // 같은 자리에 겹쳐 있거나 방향을 모르면 안 된다
        }
        float cos = (victimForwardX * victimToThiefX + victimForwardZ * victimToThiefZ) / (forwardLength * offsetLength);
        // 각도가 minBehindDegrees보다 크다 = 코사인이 그 각도의 코사인보다 작다
        return cos < (float)Math.Cos((minBehindDegrees - slackDegrees) * Math.PI / 180.0);
    }

    /// <summary>손이 닿는 거리인지 (평면 거리). slackMeters: 방장 판정에서 네트워크 오차만큼 더 봐주는 거리.</summary>
    public bool IsInReach(float offsetX, float offsetZ, float slackMeters = 0f)
    {
        float reach = maxDistance + slackMeters;
        return offsetX * offsetX + offsetZ * offsetZ <= reach * reach;
    }

    /// <summary>상대 주머니에서 훔칠 금액. 주머니가 비었으면 0.</summary>
    public int StealAmount(int victimPocket)
    {
        if (victimPocket <= 0)
        {
            return 0;
        }
        int amount = (int)Math.Round(victimPocket * stealFraction);
        if (amount < minSteal)
        {
            amount = minSteal;
        }
        if (amount > maxSteal)
        {
            amount = maxSteal;
        }
        return amount > victimPocket ? victimPocket : amount;
    }
}
