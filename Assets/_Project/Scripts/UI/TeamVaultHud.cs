// =============================================================================
// TeamVaultHud.cs
// 역할: 화면 오른쪽 위(내 골드 아래)에 팀 금고 합계를 보여 준다. 모두에게 공개되는 값이다.
// 붙이는 곳: HUD 캔버스 오브젝트. 보상 서버 역할과 글자 하나를 연결한다.
//
// 내 골드(주머니)는 PlayerHud가 보여 준다. 금고는 팀 전체의 것이라 따로 둔다.
// 값이 바뀔 때만 글자를 고친다 (이벤트 구독).
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class TeamVaultHud : MonoBehaviour
{
    [SerializeField, Tooltip("팀 금고 값을 받는 서버 역할. 멀티에서는 서버가 모두에게 보내는 값이 된다")]
    private RewardAuthority authority;

    [SerializeField, Tooltip("금고 합계를 보여 줄 글자")]
    private Text vaultText;

    private const string VaultFormatKey = "hud.vault";
    private string vaultFormat;

    private void OnEnable()
    {
        Localization.LanguageChanged += Refresh;
        if (authority != null)
        {
            authority.TeamVaultChanged += ShowVault;
        }
        Refresh();
    }

    private void OnDisable()
    {
        Localization.LanguageChanged -= Refresh;
        if (authority != null)
        {
            authority.TeamVaultChanged -= ShowVault;
        }
    }

    private void Refresh()
    {
        vaultFormat = Localization.Get(VaultFormatKey);
        ShowVault(authority != null ? authority.TeamVault : 0);
    }

    private void ShowVault(int total)
    {
        if (vaultText != null)
        {
            vaultText.text = string.Format(vaultFormat, total);
        }
    }
}
