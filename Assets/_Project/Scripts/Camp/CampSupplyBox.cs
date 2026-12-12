// =============================================================================
// CampSupplyBox.cs
// 역할: 야영지 보급·매입 상자. E를 누르면 창(SupplyBoxMenu)이 열린다. 돈을 내고 랜턴 기름과 던질 돌을 사고,
//       길에서 주운 보물을 팔아 골드로 바꾼다.
// 붙이는 곳: 보급 상자 오브젝트 (야영지 활동 만들기 도구가 중간 야영지 두 곳에 놓는다).
//
// 이 스크립트는 창을 여는 일만 한다. 값과 잔액 계산은 서버 역할(RewardAuthority)이 하고, 구매 창이 요청을 보낸다.
// =============================================================================
using UnityEngine;

public class CampSupplyBox : Interactable
{
    [SerializeField, Tooltip("열 구매 창")]
    private SupplyBoxMenu menu;

    [SerializeField, Tooltip("뚜껑 (열었을 때 살짝 들리는 모습). 비워 두면 움직임 없음")]
    private Transform lid;

    [SerializeField, Range(0f, 60f), Tooltip("창이 열릴 때 뚜껑이 들리는 각도 (도)")]
    private float lidOpenAngle = 28f;

    private Quaternion lidClosedRotation;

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
        if (lid != null)
        {
            // 뚜껑 경첩은 뒤쪽 위. X축으로 돌려 앞쪽이 들리게 한다 (-각도)
            lid.localRotation = open ? lidClosedRotation * Quaternion.Euler(-lidOpenAngle, 0f, 0f) : lidClosedRotation;
        }
    }
}
