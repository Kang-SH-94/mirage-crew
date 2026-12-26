// =============================================================================
// PlayerHud.cs
// 역할: 화면 오른쪽 위에 내 돈(골드)을 글자로 보여 준다. (체력 글자 칸도 남아 있지만, 지금 맵은 체력을 숫자 달린 체력 막대 HealthBarView로 보여 주므로 비워 둔다)
// 붙이는 곳: Canvas 안의 HUD 오브젝트. 플레이어와 글자(Text) 두 개를 연결한다.
//
// 값이 "바뀔 때만" 글자를 고친다 (이벤트 구독).
// 매 프레임 글자를 새로 만들면 문자열 메모리가 계속 쌓여서 끊김(GC)의 원인이 된다.
//
// 글자 모양("체력 {0} / {1}")은 코드에 쓰지 않고 번역표(Localization)에서 가져온다.
//
// 지금은 설치 없이 바로 쓸 수 있는 기본 Text를 쓴다.
// 전용 글꼴과 예쁜 글자가 필요해지면 TextMeshPro로 바꾼다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class PlayerHud : MonoBehaviour
{
    [Header("연결")]
    [SerializeField, Tooltip("체력을 읽어 올 플레이어")]
    private PlayerHealth playerHealth;

    [SerializeField, Tooltip("돈을 읽어 올 플레이어")]
    private PlayerWallet playerWallet;

    [SerializeField, Tooltip("체력을 표시할 글자")]
    private Text healthText;

    [SerializeField, Tooltip("돈을 표시할 글자")]
    private Text moneyText;

    // 번역표 키. 오타를 한곳에서만 고치도록 상수로 둔다.
    private const string HealthFormatKey = "hud.health";
    private const string MoneyFormatKey = "hud.money";

    // 번역된 글자 틀을 기억해 둔다. 숫자가 바뀔 때마다 번역표를 다시 찾지 않으려고.
    private string healthFormat;
    private string moneyFormat;

    // OnEnable/OnDisable에서 구독과 해제를 짝으로 맞춘다.
    // 해제를 안 하면 HUD가 꺼진 뒤에도 이벤트가 불려서 오류가 나거나 메모리가 새어 나간다.
    private void OnEnable()
    {
        Localization.LanguageChanged += RefreshAll;
        LoadFormats();

        if (playerHealth != null)
        {
            playerHealth.HealthChanged += ShowHealth;
            ShowHealth(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        }
        if (playerWallet != null)
        {
            playerWallet.MoneyChanged += ShowMoney;
            ShowMoney(playerWallet.Money);
        }
    }

    // Start: 씬의 모든 Awake가 끝난 뒤에 불린다.
    // OnEnable은 플레이어의 Awake(체력을 최대치로 채우는 곳)보다 먼저 불릴 수 있어서,
    // 그때 읽으면 체력이 0으로 보인다. 그래서 시작할 때 한 번 더 지금 값으로 그린다.
    private void Start()
    {
        RefreshAll();
    }

    private void OnDisable()
    {
        Localization.LanguageChanged -= RefreshAll;
        if (playerHealth != null)
        {
            playerHealth.HealthChanged -= ShowHealth;
        }
        if (playerWallet != null)
        {
            playerWallet.MoneyChanged -= ShowMoney;
        }
    }

    private void LoadFormats()
    {
        healthFormat = Localization.Get(HealthFormatKey);
        moneyFormat = Localization.Get(MoneyFormatKey);
    }

    // 언어가 바뀌면 글자 틀을 다시 가져와서 지금 값으로 다시 그린다.
    private void RefreshAll()
    {
        LoadFormats();
        if (playerHealth != null)
        {
            ShowHealth(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        }
        if (playerWallet != null)
        {
            ShowMoney(playerWallet.Money);
        }
    }

    private void ShowHealth(int current, int max)
    {
        if (healthText != null)
        {
            // 값이 바뀔 때만 불리므로 문자열을 만들어도 괜찮다.
            healthText.text = string.Format(healthFormat, current, max);
        }
    }

    private void ShowMoney(int money)
    {
        if (moneyText != null)
        {
            moneyText.text = string.Format(moneyFormat, money);
        }
    }
}
