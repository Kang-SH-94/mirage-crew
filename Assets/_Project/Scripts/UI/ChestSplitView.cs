// =============================================================================
// ChestSplitView.cs
// 역할: 상자를 다 열었을 때 "연 사람 화면에만" 뜨는 나누기 창.
//       상자 속 금액을 보여 주고, 팀 금고와 내 주머니에 얼마씩 넣을지 고르게 한다.
//         [1] 금고 쪽으로 더   [2] 주머니 쪽으로 더   [E] 확정
// 붙이는 곳: HUD 캔버스 오브젝트. 창 묶음(panel)과 글자 세 개를 연결한다 (맵 빌더가 만든다).
//
// 왜 이런 선택을 넣었나 (기획):
//   금고에 넣으면 모두가 보고 기여도가 오른다. 주머니에 넣으면 아무도 모르지만 기여도는 없다.
//   "그 상자 30골드밖에 없었어" 같은 거짓말이 가능해진다. 금액은 서버가 이 사람에게만 알려 준다.
//
// 기본값은 "전부 금고". 몰래 챙기려면 일부러 키를 눌러야 한다.
// 성능: 창이 떠 있을 때만 Update가 돈다. 글자는 값이 바뀔 때만 새로 만든다.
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

    [SerializeField, Tooltip("\"팀 금고 N · 몰래 주머니 M\"")]
    private Text splitText;

    [SerializeField, Tooltip("키 안내")]
    private Text helpText;

    [Header("조절")]
    [SerializeField, Range(2, 10), Tooltip("나누는 칸 수. 4면 0%, 25%, 50%, 75%, 100% 다섯 가지")]
    private int steps = 4;

    [SerializeField, Tooltip("창이 뜬 직후 키를 무시하는 시간 (초). 상자를 열던 E가 그대로 확정이 되지 않게")]
    private float inputDelay = 0.3f;

    private InputAction moreVaultAction;    // 1키 (입력 설정의 Previous)
    private InputAction morePocketAction;   // 2키 (입력 설정의 Next)
    private InputAction confirmAction;      // E키 (입력 설정의 Interact)

    private RewardChest chest;
    private int contents;
    private int vaultStep;       // 0 ~ steps. steps면 전부 금고
    private float shownTime;

    private void Awake()
    {
        InputActionAsset actions = InputSystem.actions;
        if (actions != null)
        {
            moreVaultAction = actions.FindAction("Player/Previous", true);
            morePocketAction = actions.FindAction("Player/Next", true);
            confirmAction = actions.FindAction("Player/Interact", true);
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
        vaultStep = steps;
        shownTime = Time.time;
        panel.SetActive(true);
        enabled = true;

        titleText.text = string.Format(Localization.Get("chest.title"), contents);
        helpText.text = Localization.Get("chest.help");
        RefreshSplit();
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
        if (chest == null || confirmAction == null || Time.time - shownTime < inputDelay)
        {
            return;
        }

        if (moreVaultAction.WasPressedThisFrame() && vaultStep < steps)
        {
            vaultStep++;
            RefreshSplit();
        }
        else if (morePocketAction.WasPressedThisFrame() && vaultStep > 0)
        {
            vaultStep--;
            RefreshSplit();
        }
        else if (confirmAction.WasPressedThisFrame())
        {
            // ConfirmSplit이 성공하면 상자가 Hide를 부른다
            chest.ConfirmSplit(GetVaultAmount());
        }
    }

    private int GetVaultAmount()
    {
        // 반올림한 금고 몫. 나머지가 주머니 몫이라 두 수의 합은 항상 상자 금액과 같다.
        return Mathf.RoundToInt(contents * (float)vaultStep / steps);
    }

    // 값이 바뀔 때만 불리므로 문자열을 새로 만들어도 괜찮다.
    private void RefreshSplit()
    {
        int vault = GetVaultAmount();
        splitText.text = string.Format(Localization.Get("chest.split"), vault, contents - vault);
    }
}
