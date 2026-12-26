// =============================================================================
// ChestLootPopup.cs
// 역할: 무언가를 얻었을 때 "내 화면에만" 잠깐 뜨는 글자.
//         상자: "상자 안에서 45 골드를 찾았다" (나에게만 뜬다)
//         보물: "옛 동전 획득!" / 유물: "유물을 캠프에 옮겼다!"
//       선택이나 확정은 없다. 돈은 이미 내 주머니로 들어갔고, 이 글자는 무엇을 얼마나 얻었는지 알려 주기만 한다.
//       오른쪽 위 골드 숫자의 "+N" 강조와 소리는 MoneyGainFeedback이 한다 (모든 획득에 똑같이).
// 붙이는 곳: HUD 캔버스 오브젝트. 서버 역할, 글자 하나를 연결한다 (맵 빌더가 만든다).
//
// 다른 사람은 이 금액을 모른다. "그 상자 별거 없었어" 같은 거짓말이 가능하다.
// 성능: 글자가 떠 있는 동안만 Update가 돈다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class ChestLootPopup : MonoBehaviour
{
    [SerializeField, Tooltip("상자 금액을 알려 주는 서버 역할")]
    private RewardAuthority authority;

    [SerializeField, Tooltip("금액을 보여 줄 글자")]
    private Text lootText;

    [SerializeField, Tooltip("이 컴퓨터 플레이어의 번호. 이 번호에게 온 금액만 보여 준다")]
    private int localPlayerId = 0;

    [SerializeField, Tooltip("글자가 떠 있는 시간 (초)")]
    private float showSeconds = 2.5f;

    private float hideTime;

    private void Awake()
    {
        lootText.enabled = false;
    }

    // 꺼진 컴포넌트도 이벤트는 받아야 해서, 구독은 OnEnable이 아니라 Start/OnDestroy에서 짝을 맞춘다.
    private void Start()
    {
        // Update는 필요할 때만 돈다. 꺼 두는 일은 Awake가 아니라 여기서 한다:
        // Awake에서 끄면 Unity가 Start를 켜질 때까지 부르지 않아, 아래 알림 등록·번호 등록이 영영 안 됐다 (2026-12-13 테스트: 획득 카드·상자 금액 안 뜸).
        enabled = false;
        if (authority != null)
        {
            authority.ChestLootRevealed += OnChestLoot;
            authority.LocalLootFound += OnLootFound;
        }
    }

    private void OnDestroy()
    {
        if (authority != null)
        {
            authority.ChestLootRevealed -= OnChestLoot;
            authority.LocalLootFound -= OnLootFound;
        }
    }

    private void OnChestLoot(int playerId, int amount)
    {
        if (playerId != localPlayerId)
        {
            return; // 남의 상자 금액은 보여 주지 않는다 (멀티에서는 애초에 오지도 않는다)
        }
        Show(string.Format(Localization.Get("chest.loot"), amount));
    }

    // 보물을 주웠거나 유물을 캠프에 옮겼다 (번역표 키를 받는다)
    private void OnLootFound(string lootKey)
    {
        Show(Localization.Get(lootKey));
    }

    private void Show(string message)
    {
        lootText.text = message;
        lootText.enabled = true;
        hideTime = Time.time + showSeconds;
        enabled = true;
    }

    private void Update()
    {
        if (Time.time >= hideTime)
        {
            lootText.enabled = false;
            enabled = false;
        }
    }
}
