// =============================================================================
// StonePile.cs
// 역할: 땅에 놓인 작은 돌무더기. E를 누르면 손이 가득 찰 때까지(최대 3개) 돌을 줍는다. 돌무더기는 줄지 않는다.
// 붙이는 곳: 돌무더기 오브젝트 루트 (몬스터 시스템 만들기 도구가 길가·몬스터 근처에 놓는다).
//
// 줍는 동작은 몸을 숙이는 짧은 자세 하나 (상자 열기처럼 길게 누를 필요 없음: 복잡하고 귀찮은 조작은 피한다).
// =============================================================================
using UnityEngine;

public class StonePile : Interactable
{
    [SerializeField, Tooltip("줍는 동작 시간 (초). 이 동안 제자리에 선다")]
    private float pickSeconds = 0.35f;

    private PlayerInteractor activeUser;
    private float finishTime;

    public override string GetPromptKey(PlayerInteractor who)
    {
        return "interact.stones";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        StoneThrower thrower = who.Thrower;
        return thrower != null && !thrower.IsFull && who.CarriedRelic == null;
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        activeUser = who;
        finishTime = Time.time + pickSeconds;
        who.BeginAction(false, Vector3.zero, transform.position);
        enabled = true;
    }

    private void Awake()
    {
        enabled = false; // 줍는 동안만 Update를 돌린다
    }

    private void Update()
    {
        if (activeUser == null || Time.time < finishTime)
        {
            return;
        }
        if (activeUser.Thrower != null)
        {
            activeUser.Thrower.RefillStones();
        }
        Finish();
    }

    public override void Interrupt(PlayerInteractor who)
    {
        Finish();
    }

    private void Finish()
    {
        PlayerInteractor user = activeUser;
        activeUser = null;
        enabled = false;
        if (user != null)
        {
            user.FinishInteraction(this);
        }
    }
}
