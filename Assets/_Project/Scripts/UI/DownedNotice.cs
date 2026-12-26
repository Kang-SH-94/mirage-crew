// =============================================================================
// DownedNotice.cs
// 역할: 쓰러지면 화면 가운데 아래에 "털썩… 기절!", 몸을 떠나 유령이 되면 "유령이 되었다" 안내를 보여 준다.
// 붙이는 곳: HUD Canvas 안의 Text 오브젝트. playerHealth와 글자(Text)를 연결한다.
//
// 글자는 번역표(Localization)의 키로 불러온다 (CLAUDE.md 6번).
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class DownedNotice : MonoBehaviour
{
    [SerializeField, Tooltip("쓰러짐 소식을 받을 플레이어 체력")]
    private PlayerHealth playerHealth;

    [SerializeField, Tooltip("안내를 보여 줄 글자")]
    private Text noticeText;

    private const string DownedKey = "hud.downed";
    private const string GhostKey = "hud.ghost";

    private void OnEnable()
    {
        if (playerHealth == null || noticeText == null)
        {
            Debug.LogWarning("[DownedNotice] 연결 칸이 비어 있습니다. Mirage Crew → Build Test Map으로 다시 만들어 보세요.");
            enabled = false;
            return;
        }
        playerHealth.Died += OnDied;
        playerHealth.BecameGhost += OnBecameGhost;
        playerHealth.Respawned += OnRespawned;
        Localization.LanguageChanged += RefreshText;
        RefreshText();
        noticeText.enabled = playerHealth.IsDead;
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.Died -= OnDied;
            playerHealth.BecameGhost -= OnBecameGhost;
            playerHealth.Respawned -= OnRespawned;
        }
        Localization.LanguageChanged -= RefreshText;
    }

    private void RefreshText()
    {
        noticeText.text = Localization.Get(playerHealth.IsGhost ? GhostKey : DownedKey);
    }

    private void OnDied(DeathCause cause)
    {
        RefreshText();
        noticeText.enabled = true;
    }

    private void OnBecameGhost()
    {
        RefreshText(); // 바뀔 때 한 번만 글자를 고친다
    }

    private void OnRespawned()
    {
        noticeText.enabled = false;
    }
}
