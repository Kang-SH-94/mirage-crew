// =============================================================================
// CampMapTable.cs
// 역할: 야영지 지도 탁자. E를 누르면 원정 지도 창(CampMapWindow)이 펼쳐져 지나온 길·지금 여기·다음 길을 보여 주고,
//       지도를 맞춰 본 뒤 이 지역에서 내가 속았던(신기루였던) 것 하나를 알려 준다. 신기루 알림은 한 지역에 한 번만 된다.
// 붙이는 곳: 지도 탁자 오브젝트 (야영지 활동 만들기 도구가 중간 야영지 두 곳에 놓는다).
//
// 무엇이 가짜였는지는 서버 역할(HallucinationAuthority)만 안다. 이 스크립트는 "알려 주세요"만 보내고,
// 돌아온 결과(HallucinationView.CampRevealResult)를 안내 글자로 바꿔 보여 줄 뿐이다 (CLAUDE.md 7번).
// 속은 것이 없었던 사람도 "비교해 봤지만 다른 곳이 없었다"가 똑같이 나온다 (환각이 없는 줄 알게 되는 것을 피하려고).
// =============================================================================
using UnityEngine;

public class CampMapTable : Interactable
{
    [Header("연결 (야영지 활동 만들기 도구가 채움)")]
    [SerializeField, Tooltip("환각 화면 쪽. 지도 탁자 요청을 서버 역할에 전달하고 결과를 받는다")]
    private HallucinationView view;

    [SerializeField, Tooltip("지도 위 손이 닿는 곳 (손 자세의 목표)")]
    private Transform mapSpot;

    [SerializeField, Tooltip("누르면 펼쳐지는 원정 지도 창 (HUD)")]
    private CampMapWindow mapWindow;

    [SerializeField, Tooltip("이 야영지가 몇 번째 모이는 곳인지 (0 = 시작 캠프, 1 = 중간 캠프 1 ...). 지도 창의 '지금 여기' 자리")]
    private int waypointIndex = 1;

    [Header("동작")]
    [SerializeField, Min(0.2f), Tooltip("지도를 펼쳐 보는 시간 (초). 이 동안 제자리에 선다")]
    private float readSeconds = 1.6f;

    private PlayerInteractor user;
    private float finishTime;

    public override string GetPromptKey(PlayerInteractor who)
    {
        if (ExileVoteAuthority.IsLocalPlayerExiled)
        {
            return "interact.camp.exiled"; // 추방된 대원은 쓸 수 없다 (이유를 안내 글자로)
        }
        return "interact.camp.table";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        return who.CarriedRelic == null;
    }

    private void Awake()
    {
    }

    // 구독은 OnEnable이 아니라 Start/OnDestroy에서 한다. 이 컴포넌트는 평소 꺼져 있어서(enabled = false)
    // OnEnable 구독으로는 결과가 도착할 때 못 받는다.
    private void Start()
    {
        // Update는 필요할 때만 돈다. 꺼 두는 일은 Awake가 아니라 여기서 한다:
        // Awake에서 끄면 Unity가 Start를 켜질 때까지 부르지 않아, 아래 알림 등록·번호 등록이 영영 안 됐다 (2026-12-13 테스트: 획득 카드·상자 금액 안 뜸).
        enabled = false;
        if (view != null)
        {
            view.CampRevealResult += OnRevealResult;
        }
    }

    private void OnDestroy()
    {
        if (view != null)
        {
            view.CampRevealResult -= OnRevealResult;
        }
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        if (ExileVoteAuthority.IsLocalPlayerExiled)
        {
            // 추방된 "길 잃은 자"는 야영지 시설을 쓸 수 없다 (안내만 하고 끝낸다)
            if (PlayerInventory.Local != null)
            {
                PlayerInventory.Local.ShowNotice("exile.camp.denied");
            }
            who.FinishInteraction(this);
            return;
        }
        user = who;
        finishTime = Time.time + readSeconds;
        Transform target = mapSpot != null ? mapSpot : transform;
        who.BeginAction(false, Vector3.zero, target.position);
        if (who.Pose != null)
        {
            who.Pose.SetPose(ActionPoseKind.OneHandReach, target); // 한 손을 지도 위에 짚는다
        }
        PlayerInventory inventory = PlayerInventory.Local;
        if (inventory != null)
        {
            inventory.ShowNotice("camp.reveal.reading");
        }
        // 지도를 화면에 펼친다. 창을 닫아도 맞춰 보기(신기루 알림)는 그대로 끝까지 간다.
        if (mapWindow != null)
        {
            mapWindow.ShowFor(waypointIndex);
        }
        enabled = true;
    }

    private void Update()
    {
        if (user == null || Time.time < finishTime)
        {
            return;
        }
        // 다 본 뒤 한 번만 서버 역할에 묻는다. 도중에 맞아서 끊기면(Interrupt) 묻지 않으므로 한 번이 소모되지 않는다.
        if (view != null)
        {
            view.RequestCampReveal();
        }
        Finish();
    }

    public override void Interrupt(PlayerInteractor who)
    {
        Finish();
    }

    private void Finish()
    {
        PlayerInteractor finished = user;
        user = null;
        enabled = false;
        if (finished != null)
        {
            if (finished.Pose != null)
            {
                finished.Pose.ClearPose();
            }
            finished.FinishInteraction(this);
        }
    }

    // 서버 역할의 판정 결과를 안내 글자로 바꾼다
    private void OnRevealResult(CampRevealOutcome outcome, SightingKind kind)
    {
        PlayerInventory inventory = PlayerInventory.Local;
        if (inventory == null)
        {
            return;
        }
        switch (outcome)
        {
            case CampRevealOutcome.Revealed:
                inventory.ShowNotice(kind == SightingKind.Trap ? "camp.reveal.trap" : "camp.reveal.treasure");
                break;
            case CampRevealOutcome.AlreadyUsed:
                inventory.ShowNotice("camp.reveal.used");
                break;
            default:
                inventory.ShowNotice("camp.reveal.none");
                break;
        }
    }
}
