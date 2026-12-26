// =============================================================================
// ThrownStonePickup.cs
// 역할: 던진 뒤 깨지지 않고 땅에 남은 돌을 E로 다시 줍는다 (한 번에 1개). 테스트 요청: "던진 돌도 다시 주울 수 있게".
// 붙이는 곳: 날아가는 돌 풀(StoneProjectilePool)의 돌 하나하나 (몬스터 시스템 만들기 도구가 붙인다).
//            풀이 시작할 때 Setup으로 "몇 번 돌인지"를 알려 준다.
//
// 줍기는 돌무더기(StonePile)와 같은 짧은 한 손 집기 동작이다. 주우면 다른 사람 화면의 같은 돌도 사라진다
// (MonsterDirector.PickUpThrownStone). 날아가는 중이거나 이미 주운 돌은 안내가 뜨지 않는다.
// =============================================================================
using UnityEngine;

public class ThrownStonePickup : Interactable
{
    [SerializeField, Tooltip("줍는 동작 시간 (초). 이 동안 제자리에 선다")]
    private float pickSeconds = 0.3f;

    [SerializeField, Tooltip("주웠다고 다른 사람에게 알리는 몬스터 서버 역할 (만들기 도구가 채움)")]
    private MonsterDirector director;

    private StoneProjectilePool pool;
    private int index = -1;
    private PlayerInteractor activeUser;
    private float finishTime;

    /// <summary>풀이 시작할 때 부른다: 이 돌은 pool의 index번 돌이다.</summary>
    public void Setup(StoneProjectilePool owner, int stoneIndex)
    {
        pool = owner;
        index = stoneIndex;
    }

    public override string GetPromptKey(PlayerInteractor who)
    {
        return "interact.pickStone";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        StoneThrower thrower = who.Thrower;
        return pool != null && pool.IsResting(index)
               && thrower != null && !thrower.IsFull && who.CarriedRelic == null;
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        activeUser = who;
        finishTime = Time.time + pickSeconds;
        who.BeginAction(false, Vector3.zero, transform.position);
        enabled = true;
    }

    private void Start()
    {
        enabled = false; // 줍는 동안만 Update를 돌린다 (Awake가 아니라 Start에서 끈다: CLAUDE.md 2번)
    }

    private void Update()
    {
        if (activeUser == null || Time.time < finishTime)
        {
            return;
        }
        // 줍는 사이 다른 사람이 먼저 주웠으면 아무것도 얻지 않는다
        if (pool != null && pool.IsResting(index) && activeUser.Thrower != null && activeUser.Thrower.AddStones(1))
        {
            Vector3 spot = transform.position;
            pool.HideStone(index); // 내 화면에서 바로 숨긴다
            if (director != null)
            {
                director.PickUpThrownStone(spot); // 다른 사람 화면의 같은 돌도 숨긴다
            }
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
