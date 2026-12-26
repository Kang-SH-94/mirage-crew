// =============================================================================
// CampSupplyBox.cs
// 역할: 야영지 보급 상자. E를 누르면 창(SupplyBoxMenu)이 열린다. 돈을 내고 랜턴 기름·붕대·던질 돌 같은 도구를 산다.
//       보물은 여기서 팔지 않고 곁에 선 저울지기(TraderNpc)에게 판다 (2026-12-13 사용자: "보급상자에서 보물을 파는 건 이상하다").
// 붙이는 곳: 보급 상자 오브젝트 (야영지 활동 만들기 도구가 중간 야영지 두 곳에 놓는다).
//
// 이 스크립트는 창을 여는 일만 한다. 값과 잔액 계산은 서버 역할(RewardAuthority)이 하고, 구매 창이 요청을 보낸다.
// =============================================================================
using UnityEngine;

public class CampSupplyBox : Interactable
{
    [SerializeField, Tooltip("열 보급 상자 창")]
    private SupplyBoxMenu menu;

    [SerializeField, Tooltip("뚜껑 (열었을 때 살짝 들리는 모습). 비워 두면 움직임 없음")]
    private Transform lid;

    [SerializeField, Range(0f, 110f), Tooltip("창이 열릴 때 뚜껑이 젖혀지는 각도 (도). 속이 보이게 크게 연다")]
    private float lidOpenAngle = 75f;

    [SerializeField, Tooltip("뚜껑이 열리고 닫히는 빠르기 (초당 도)")]
    private float lidSpeed = 260f;

    // 테스트 지적 (2026-12-13): "상자가 열리는 모션이 없어", "상자가 열릴 때 소리 넣는 것도 잊지 마".
    // 예전에는 뚜껑을 한 프레임에 28도로 툭 바꿔서 움직임이 안 보였고 소리도 없었다.
    // 이제 뚜껑이 경첩을 따라 천천히 젖혀지고, 열 때 삐걱+덜컥, 닫을 때 덜컥 소리가 난다.
    private Quaternion lidClosedRotation;
    private float lidAngle;       // 지금 뚜껑 각도
    private float lidTarget;      // 가야 할 각도 (열림 = lidOpenAngle, 닫힘 = 0)

    public override string GetPromptKey(PlayerInteractor who)
    {
        if (ExileVoteAuthority.IsLocalPlayerExiled)
        {
            return "interact.camp.exiled"; // 추방된 대원은 쓸 수 없다 (이유를 안내 글자로)
        }
        return "interact.camp.supply";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        return who.CarriedRelic == null && menu != null;
    }

    private void Awake()
    {
        if (lid != null)
        {
            lidClosedRotation = lid.localRotation;
        }
    }

    // 뚜껑이 움직이는 동안만 Update를 돈다. 처음엔 꺼 둔다 (Start 맨 앞에서 끈다: Awake에서 끄면 Start가 미뤄진다).
    private void Start()
    {
        enabled = false;
    }

    private void Update()
    {
        lidAngle = Mathf.MoveTowards(lidAngle, lidTarget, lidSpeed * Time.deltaTime);
        // 뚜껑 경첩은 뒤쪽 위. X축으로 돌려 앞쪽이 들리게 한다 (-각도)
        lid.localRotation = lidClosedRotation * Quaternion.Euler(-lidAngle, 0f, 0f);
        if (Mathf.Approximately(lidAngle, lidTarget))
        {
            enabled = false; // 다 움직였으면 쉰다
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
        // 창을 열면 캐릭터 조작이 잠기므로 상호작용 자체는 바로 끝낸다 (창이 열린 동안 E가 다시 눌리지 않는다)
        who.FinishInteraction(this);
        if (menu.Open())
        {
            SetLid(true);
            menu.Closed += OnMenuClosed;
        }
    }

    private void OnMenuClosed()
    {
        menu.Closed -= OnMenuClosed;
        SetLid(false);
    }

    private void SetLid(bool open)
    {
        // 상자 소리는 진짜 보상 상자(RewardChest)와 같은 것을 쓴다: 열 때 삐걱 + 덜컥, 닫을 때 덜컥(작게)
        if (open)
        {
            AudioDirector.PlaySfx(SfxNames.ChestCreak, transform.position, 0.7f);
            AudioDirector.PlaySfx(SfxNames.ChestOpen, transform.position, 0.8f);
        }
        else
        {
            AudioDirector.PlaySfx(SfxNames.ChestOpen, transform.position, 0.45f);
        }
        if (lid != null)
        {
            lidTarget = open ? lidOpenAngle : 0f;
            enabled = true; // Update가 뚜껑을 천천히 움직인다
        }
    }
}
