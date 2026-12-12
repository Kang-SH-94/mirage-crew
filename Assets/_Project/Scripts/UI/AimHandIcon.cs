// =============================================================================
// AimHandIcon.cs
// 역할: 화면 한가운데 조준점. 평소에는 작은 점, 손이 닿는 물건(보물·상자·울타리·사다리 등)을 바라보면 손 모양으로 바뀐다.
//       1인칭에서 손은 평소에 화면 밖에 있고(맨손), 손을 뻗을 때만 올라온다. 대신 "지금 손을 쓸 수 있다"를 조준점 손 모양으로 알린다.
//       (사용자 요청 2026-12-12: "PEAK처럼 손은 안 보여도 에임 쪽에 손 모양을 표시")
// 붙이는 곳: HUD 캔버스 오브젝트. 보상 시스템 만들기 도구(RewardSystemBuilder)가 점·손 모양 이미지와 함께 만든다.
//
// 성능: 매 프레임 bool 몇 개만 비교하고, 모양이 바뀐 프레임에만 오브젝트를 켜고 끈다. 새 메모리 할당 없음.
// 눈 피로 (CLAUDE.md 11번): 점과 손은 작고 반투명한 밝은 베이지색이다. 깜빡이지 않는다.
// =============================================================================
using UnityEngine;

public class AimHandIcon : MonoBehaviour
{
    [SerializeField, Tooltip("상호작용 대상을 고르는 내 플레이어")]
    private PlayerInteractor interactor;

    [SerializeField, Tooltip("평소 조준점 (작은 점)")]
    private GameObject dot;

    [SerializeField, Tooltip("손이 닿는 물건을 볼 때 보이는 손 모양")]
    private GameObject hand;

    [SerializeField, Tooltip("쓰러졌을 때 숨기려고 읽는 체력 (비워 두면 interactor에서 찾는다)")]
    private PlayerHealth health;

    private bool dotShown = true;
    private bool handShown = true;

    private void Start()
    {
        if (health == null && interactor != null)
        {
            health = interactor.GetComponent<PlayerHealth>(); // 시작할 때 한 번만 찾는다
        }
        Show(false, false);
    }

    private void LateUpdate()
    {
        // 마우스가 풀려 있으면(메뉴·창 밖) 조준점이 필요 없다
        bool playing = Cursor.lockState == CursorLockMode.Locked && !GameplayInputGate.IsMenuOpen
                       && (health == null || !health.IsDead);
        bool canUse = false;
        if (playing && interactor != null && interactor.Active == null)
        {
            Interactable focused = interactor.Focused;
            canUse = focused != null && focused.CanInteract(interactor);
        }
        Show(playing && !canUse, playing && canUse);
    }

    private void Show(bool showDot, bool showHand)
    {
        if (dot != null && showDot != dotShown)
        {
            dotShown = showDot;
            dot.SetActive(showDot);
        }
        if (hand != null && showHand != handShown)
        {
            handShown = showHand;
            hand.SetActive(showHand);
        }
    }
}
