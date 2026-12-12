// =============================================================================
// PlayerWallet.cs
// 역할: 플레이어가 이번 판에서 모은 돈(재화)을 보관한다.
// 붙이는 곳: 플레이어 오브젝트.
//
// 이 지갑은 "보여 주기용 숫자"다. 진짜 잔액은 보상 서버 역할(RewardAuthority)의 장부에 있다.
//   - 혼자 하기·방장: 서버 역할이 같은 PC에 있어서 AddMoney로 바로 더해 준다.
//   - 참가자: 방장 PC가 "네 잔액은 얼마"를 나에게만 보내 주고, SetMoneyFromServer로 받는다.
// 남의 잔액은 어느 PC에도 오지 않는다 (기획: 잔액은 남에게 비공개, 판 끝 결과에서만 공개).
// =============================================================================
using System;
using UnityEngine;

public class PlayerWallet : MonoBehaviour
{
    // 돈이 바뀌면 HUD 등에 알려 준다. 넘겨주는 값: 현재 잔액
    public event Action<int> MoneyChanged;

    public int Money => money;

    private int money;

    /// <summary>
    /// 돈을 더한다. 0 이하는 무시한다. (돈을 빼는 기능은 상점을 만들 때 따로 추가)
    /// </summary>
    public void AddMoney(int amount)
    {
        if (amount <= 0)
        {
            return;
        }
        money += amount;
        MoneyChanged?.Invoke(money);
    }

    /// <summary>
    /// 멀티플레이 참가자 PC: 방장 PC(서버 역할)가 알려 준 "내 잔액"으로 바꾼다.
    /// 참가자는 돈을 직접 계산하지 않고, 서버가 정한 숫자만 받아서 보여 준다 (CLAUDE.md 7번).
    /// </summary>
    public void SetMoneyFromServer(int total)
    {
        if (total < 0 || total == money)
        {
            return;
        }
        money = total;
        MoneyChanged?.Invoke(money);
    }
}
