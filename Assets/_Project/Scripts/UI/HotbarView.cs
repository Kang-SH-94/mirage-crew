// =============================================================================
// HotbarView.cs
// 역할: 화면 아래 가운데 손 칸. 왼쪽 둥근 칸 "R" = 랜턴(왼손, 키 고정), 그 오른쪽 칸 "1" = 던지는 돌(오른손, 단축키 칸).
//       든 칸은 밝게 올라오고 안 든 칸은 어둡다. 칸 위 글자는 어느 손인지 알려 준다 ("왼손 · 랜턴", "오른손 · 돌").
//       그 오른쪽 칸 "2~5" = 가진 도구 (가방 도구 주머니와 같은 순서로 2번부터 채워지고, 없으면 빈 주머니). 숫자 키로 쓴다 (ItemUser).
//       두 손 동작 중에는 두 칸이 모두 어두워지고 글자가 "허리띠", "가방"으로 바뀌며 "두 손 사용 중"이 뜬다.
// 붙이는 곳: HUD 아래의 "Hotbar" 오브젝트 (MonsterSystemBuilder가 만든다. 모든 맵 공통).
//
// 왜 (2026-12-13 테스트 지적): 랜턴과 돌을 동시에 들 수 있는데 어느 손인지, 어느 칸이 켜졌는지 구분이 안 됐다.
//   규칙: 랜턴 = 왼손, 돌 = 오른손 (서로 다른 손이라 함께 들 수 있다). 두 손을 쓰는 동작에서는 둘 다 치운다 (HandUseRules).
// 성능: 값이 바뀔 때(이벤트)만 색과 글자를 고친다. Update는 없다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class HotbarView : MonoBehaviour
{
    [Header("연결 (만들기 도구가 채움)")]
    [SerializeField] private StoneThrower thrower;
    [SerializeField] private LanternRaise lantern;
    [SerializeField, Tooltip("두 손 동작 중인지 알려 주는 스크립트")] private TwoHandState twoHand;
    [SerializeField, Tooltip("랜턴 칸 몸통")] private Image lanternSlot;
    [SerializeField, Tooltip("돌 칸 몸통")] private Image stoneSlot;
    [SerializeField, Tooltip("랜턴 칸 그림")] private Image lanternIcon;
    [SerializeField, Tooltip("돌 칸 그림")] private Image stoneIcon;
    [SerializeField, Tooltip("랜턴 칸 키 이름 (R)")] private Text lanternKeyText;
    [SerializeField, Tooltip("돌 칸 키 이름 (1)")] private Text stoneKeyText;
    [SerializeField, Tooltip("돌 개수 글자")] private Text stoneCountText;
    [SerializeField, Tooltip("랜턴 칸 위 글자 (왼손 · 랜턴 / 허리띠)")] private Text lanternLabel;
    [SerializeField, Tooltip("돌 칸 위 글자 (오른손 · 돌 / 가방)")] private Text stoneLabel;
    [SerializeField, Tooltip("두 손 동작 중에 뜨는 글자")] private Text twoHandBanner;

    [Header("도구 칸 2~5 (만들기 도구가 채움)")]
    [SerializeField, Tooltip("내 가방. 도구를 얻거나 쓰면 칸을 다시 그린다")] private PlayerInventory inventory;
    [SerializeField, Tooltip("도구 칸 몸통 (칸 2~5)")] private Image[] toolSlots;
    [SerializeField, Tooltip("도구 칸 그림")] private Image[] toolIcons;
    [SerializeField, Tooltip("도구 칸 키 이름 (2~5)")] private Text[] toolKeyTexts;
    [SerializeField, Tooltip("도구 칸 개수 글자")] private Text[] toolCountTexts;

    private readonly ItemKind[] toolKinds = new ItemKind[HotbarToolSlots.ToolSlotCount]; // 칸 채우기용, 다시 쓴다

    [Header("색")]
    [SerializeField, Tooltip("손에 든 칸의 몸통색 (따뜻한 밝은 천색, 눈부시지 않게)")]
    private Color selectedColor = new Color(1f, 0.93f, 0.8f, 1f);

    [SerializeField, Tooltip("손에 안 든 칸의 몸통색")]
    private Color idleColor = new Color(0.62f, 0.52f, 0.5f, 1f);

    [SerializeField, Tooltip("두 손 동작으로 치워진 칸의 몸통색 (어둡게)")]
    private Color stowedColor = new Color(0.38f, 0.32f, 0.32f, 0.9f);

    [SerializeField, Tooltip("가진 것이 없는 칸의 그림 색 (어둡게)")]
    private Color emptyIconColor = new Color(1f, 1f, 1f, 0.28f);

    [SerializeField, Tooltip("두 손 동작으로 치워진 칸의 그림 색 (회색빛)")]
    private Color stowedIconColor = new Color(0.7f, 0.68f, 0.66f, 0.55f);

    private void Start()
    {
        if (thrower != null)
        {
            thrower.StonesChanged += OnStonesChanged;
            thrower.EquippedChanged += OnEquippedChanged;
        }
        if (lantern != null)
        {
            lantern.EquippedChanged += OnLanternChanged;
        }
        if (twoHand != null)
        {
            twoHand.Changed += OnTwoHandChanged;
        }
        if (inventory != null && inventory.Data != null)
        {
            inventory.Data.Changed += OnToolsChanged;
        }
        // 키 이름은 처음에 한 번만 읽는다 (글자를 새로 만들기 때문)
        if (lanternKeyText != null)
        {
            lanternKeyText.text = LanternKey.DisplayName();
        }
        if (stoneKeyText != null)
        {
            stoneKeyText.text = HotbarKeys.DisplayName(HotbarKeys.StoneActionPath, "1");
        }
        for (int i = 0; i < toolKeyTexts.Length; i++)
        {
            toolKeyTexts[i].text = HotbarKeys.DisplayName(HotbarKeys.SlotActionPaths[i + 1], (i + 2).ToString());
        }
        Refresh();
    }

    private void OnDestroy()
    {
        if (inventory != null && inventory.Data != null)
        {
            inventory.Data.Changed -= OnToolsChanged;
        }
        if (thrower != null)
        {
            thrower.StonesChanged -= OnStonesChanged;
            thrower.EquippedChanged -= OnEquippedChanged;
        }
        if (lantern != null)
        {
            lantern.EquippedChanged -= OnLanternChanged;
        }
        if (twoHand != null)
        {
            twoHand.Changed -= OnTwoHandChanged;
        }
    }

    private void OnStonesChanged(int count, int max)
    {
        Refresh();
    }

    private void OnEquippedChanged(bool value)
    {
        Refresh();
    }

    private void OnLanternChanged(bool value)
    {
        Refresh();
    }

    private void OnToolsChanged()
    {
        Refresh();
    }

    private void OnTwoHandChanged(bool value)
    {
        Refresh();
    }

    private void Refresh()
    {
        bool stowed = twoHand != null && twoHand.IsTwoHanded;
        bool lanternHeld = lantern != null && lantern.IsEquipped;
        bool stoneHeld = thrower != null && thrower.IsEquipped;
        int stones = thrower != null ? thrower.StoneCount : 0;

        lanternSlot.color = stowed ? stowedColor : (lanternHeld ? selectedColor : idleColor);
        stoneSlot.color = stowed ? stowedColor : (stoneHeld ? selectedColor : idleColor);
        // 든 칸은 살짝 위로 올라와 "지금 손에 있음"이 색을 못 보는 사람에게도 읽힌다
        SetRaised(lanternSlot, !stowed && lanternHeld);
        SetRaised(stoneSlot, !stowed && stoneHeld);
        lanternIcon.color = stowed ? stowedIconColor : Color.white;
        stoneIcon.color = stowed ? stowedIconColor : (stones > 0 ? Color.white : emptyIconColor);
        stoneCountText.text = stones > 0 ? stones.ToString() : string.Empty;

        RefreshToolSlots(stowed);

        if (lanternLabel != null)
        {
            lanternLabel.text = Localization.Get(stowed ? "hand.belt" : "hand.left.lantern");
        }
        if (stoneLabel != null)
        {
            stoneLabel.text = Localization.Get(stowed ? "hand.bag" : "hand.right.stone");
        }
        if (twoHandBanner != null)
        {
            twoHandBanner.gameObject.SetActive(stowed);
        }
    }

    // 도구 칸 2~5: 가진 도구만 2번부터 채우고 나머지는 빈 주머니(그림 없음, 어두운 칸).
    private void RefreshToolSlots(bool stowed)
    {
        if (inventory == null || inventory.Data == null)
        {
            return;
        }
        HotbarToolSlots.Fill(inventory.Data, toolKinds);
        for (int i = 0; i < toolSlots.Length; i++)
        {
            ItemKind kind = toolKinds[i];
            bool owned = kind != ItemKind.None;
            toolSlots[i].color = owned && !stowed ? idleColor : stowedColor;
            toolIcons[i].enabled = owned;
            if (owned)
            {
                toolIcons[i].sprite = ItemIconLibrary.Get(kind); // 가방 창과 같은 그림 (캐시됨)
                toolIcons[i].color = stowed ? stowedIconColor : Color.white;
                int count = inventory.Data.GetCount(kind);
                toolCountTexts[i].text = count > 1 ? count.ToString() : string.Empty;
            }
            else
            {
                toolCountTexts[i].text = string.Empty;
            }
        }
    }

    private static void SetRaised(Image slot, bool raised)
    {
        RectTransform rect = slot.rectTransform;
        Vector2 position = rect.anchoredPosition;
        position.y = raised ? 8f : 0f;
        rect.anchoredPosition = position;
    }
}
