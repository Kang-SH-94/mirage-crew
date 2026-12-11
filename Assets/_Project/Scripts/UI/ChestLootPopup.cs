// =============================================================================
// ChestLootPopup.cs
// 역할: 상자를 다 열었을 때 "연 사람 화면에만" 잠깐 뜨는 글자: "상자에서 45 골드 (나만 보임)".
//       선택이나 확정은 없다. 돈은 이미 내 주머니로 들어갔고, 이 글자는 얼마였는지 알려 주기만 한다.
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
        enabled = false;
    }

    // 꺼진 컴포넌트도 이벤트는 받아야 해서, 구독은 OnEnable이 아니라 Start/OnDestroy에서 짝을 맞춘다.
    private void Start()
    {
        if (authority != null)
        {
            authority.ChestLootRevealed += OnChestLoot;
        }
    }

    private void OnDestroy()
    {
        if (authority != null)
        {
            authority.ChestLootRevealed -= OnChestLoot;
        }
    }

    private void OnChestLoot(int playerId, int amount)
    {
        if (playerId != localPlayerId)
        {
            return; // 남의 상자 금액은 보여 주지 않는다 (멀티에서는 애초에 오지도 않는다)
        }
        lootText.text = string.Format(Localization.Get("chest.loot"), amount);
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
