// =============================================================================
// ChestSplitView.cs
// 역할: 상자를 다 열었을 때 "연 사람 화면에만" 뜨는 선택 창.
//       상자 속 금액을 보여 주고, 키 하나로 바로 정한다 (확정 단계 없음).
//         [1] 팀 금고에 넣기   [2] 몰래 주머니에 넣기
// 붙이는 곳: HUD 캔버스 오브젝트. 창 묶음(panel)과 글자 두 개를 연결한다 (맵 빌더가 만든다).
//
// 왜 이런 선택을 넣었나 (기획):
//   금고에 넣으면 모두가 보고 기여도가 오른다. 주머니에 넣으면 아무도 모르지만 기여도는 없다.
//   "그 상자 30골드밖에 없었어" 같은 거짓말이 가능해진다. 금액은 서버가 이 사람에게만 알려 준다.
//
// 성능: 창이 떠 있을 때만 Update가 돈다.
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ChestSplitView : MonoBehaviour
{
    [Header("연결 (맵 빌더가 채움)")]
    [SerializeField, Tooltip("창 전체 묶음. 보일 때만 켠다")]
    private GameObject panel;

    [SerializeField, Tooltip("\"상자 안에 N 골드\"")]
    private Text titleText;

    [SerializeField, Tooltip("키 안내 ([1] 금고 / [2] 주머니)")]
    private Text helpText;

    [Header("조절")]
    [SerializeField, Tooltip("창이 뜬 직후 키를 무시하는 시간 (초). 실수로 바로 눌리지 않게")]
    private float inputDelay = 0.3f;

    private InputAction vaultAction;    // 1키 (입력 설정의 Previous)
    private InputAction pocketAction;   // 2키 (입력 설정의 Next)

    private RewardChest chest;
    private int contents;
    private float shownTime;

    private void Awake()
    {
        InputActionAsset actions = InputSystem.actions;
        if (actions != null)
        {
            vaultAction = actions.FindAction("Player/Previous", true);
            pocketAction = actions.FindAction("Player/Next", true);
        }
        Hide();
    }

    /// <summary>
    /// 창을 띄운다. amount는 서버가 이 사람에게만 알려 준 상자 속 금액.
    /// </summary>
    public void Show(RewardChest openedChest, int amount)
    {
        chest = openedChest;
        contents = amount;
        shownTime = Time.time;
        panel.SetActive(true);
        enabled = true;

        titleText.text = string.Format(Localization.Get("chest.title"), contents);
        helpText.text = Localization.Get("chest.help");
    }

    public void Hide()
    {
        chest = null;
        if (panel != null)
        {
            panel.SetActive(false);
        }
        enabled = false;
    }

    private void Update()
    {
        if (chest == null || vaultAction == null || Time.time - shownTime < inputDelay)
        {
            return;
        }

        // 누르는 즉시 적용된다. 성공하면 상자가 Hide를 부른다.
        if (vaultAction.WasPressedThisFrame())
        {
            chest.ConfirmSplit(contents);   // 전부 팀 금고
        }
        else if (pocketAction.WasPressedThisFrame())
        {
            chest.ConfirmSplit(0);          // 전부 내 주머니
        }
    }
}
