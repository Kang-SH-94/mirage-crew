// =============================================================================
// PlayerWallet.cs
// 역할: 플레이어가 이번 판에서 모은 돈(재화)을 보관한다.
// 붙이는 곳: 플레이어 오브젝트.
//
// 지금은 혼자 하는 프로토타입이라 단순히 더하기만 한다.
// 멀티플레이를 붙일 때는 잔액을 서버가 계산하고 본인에게만 보내야 한다 (기획: 잔액은 남에게 비공개).
// 그때 이 스크립트를 서버 기준으로 바꾸고 자동 테스트를 붙인다.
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
}
