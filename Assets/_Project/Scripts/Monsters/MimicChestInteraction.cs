// =============================================================================
// MimicChestInteraction.cs
// 역할: 흉내 상자 앞에서 E를 눌렀을 때의 일.
//   - 상자인 척하는 중: 진짜 상자와 똑같은 "[E] 길게 눌러 상자 열기" 안내가 뜬다. 누르면 서버 역할에 "열기"를 알린다
//     (그 순간 물린다. 진짜 상자와 구별되지 않아야 속는 재미가 있다).
//   - 동료가 물려 있는 중: "[E] 누르고 있기: 상자 비틀어 열기"가 뜬다. 누르고 있는 동안 구하기에 힘을 보탠다.
//   - 정체가 드러남(깨어 있음): 안내가 뜨지 않는다.
// 붙이는 곳: 흉내 상자 몬스터 루트 (MonsterView와 같이. 만들기 도구가 붙인다).
//
// 판정은 하지 않는다. 상태(MonsterView.State)를 보고 안내만 고르고, 요청을 서버 역할(MonsterDirector)에 넘긴다.
// =============================================================================
using UnityEngine;

public class MimicChestInteraction : Interactable
{
    [SerializeField, Tooltip("몬스터 서버 역할")]
    private MonsterDirector director;

    [SerializeField, Tooltip("이 흉내 상자의 몸 (상태를 읽는다)")]
    private MonsterView view;

    [SerializeField, Tooltip("이 몬스터 번호 (만들기 도구가 채운다)")]
    private int monsterId;

    private PlayerInteractor helper;   // 지금 비틀어 여는 중인 나
    private float helpStartTime;

    public int MonsterId => monsterId;

    private bool SomeoneElseGrabbed(PlayerInteractor who)
    {
        MonsterEffectReceiver receiver = director != null ? director.LocalReceiver : null;
        bool iAmGrabbed = receiver != null && receiver.GrabbedByMonsterId == monsterId;
        return view.State == MonsterState.Grabbing && !iAmGrabbed;
    }

    public override string GetPromptKey(PlayerInteractor who)
    {
        return SomeoneElseGrabbed(who) ? "interact.rescue" : "interact.open";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        if (who.CarriedRelic != null || view == null)
        {
            return false;
        }
        MonsterState state = view.State;
        return state == MonsterState.Idle || state == MonsterState.Flinch || SomeoneElseGrabbed(who);
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        if (SomeoneElseGrabbed(who))
        {
            helper = who;
            helpStartTime = Time.time;
            who.BeginAction(false, Vector3.zero, transform.position);
            director.SetRescueHold(monsterId, true);
            enabled = true;
            return;
        }
        // 상자 열기 = 물림. 서버 역할에 알리면 붙잡힘(MonsterEffectReceiver.BeginGrab)이 상자 앞 자리로 끌어당긴다.
        director.OpenMimic(monsterId);
        who.FinishInteraction(this);
    }

    /// <summary>비틀어 여는 중 진행 막대. 내가 누른 시간으로 어림한다 (정확한 값은 서버가 안다).</summary>
    public override float Progress01
    {
        get
        {
            if (helper == null || director == null)
            {
                return -1f;
            }
            return Mathf.Clamp01((Time.time - helpStartTime) / Mathf.Max(0.1f, director.Rules.mimic.rescueSeconds));
        }
    }

    private void Awake()
    {
        enabled = false; // 비틀어 여는 동안만 Update를 돌린다
    }

    private void Update()
    {
        if (helper == null)
        {
            enabled = false;
            return;
        }
        // 손을 떼거나, 동료가 풀려났으면(구출 성공·뱉어짐) 끝
        if (!helper.IsInteractHeld || view.State != MonsterState.Grabbing)
        {
            StopHelping();
        }
    }

    public override void Interrupt(PlayerInteractor who)
    {
        StopHelping();
    }

    private void StopHelping()
    {
        PlayerInteractor who = helper;
        helper = null;
        enabled = false;
        if (who != null)
        {
            director.SetRescueHold(monsterId, false);
            who.FinishInteraction(this);
        }
    }
}
