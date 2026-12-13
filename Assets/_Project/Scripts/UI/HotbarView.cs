// =============================================================================
// HotbarView.cs
// 역할: 화면 아래 가운데 "단축키 칸" 두 개. 칸 1 = 랜턴, 칸 2 = 던지는 돌. 지금 손에 든 칸이 밝게 보이고,
//       칸 위에 키 이름이, 돌 칸에는 돌 개수가 보인다. 돌을 안 가졌으면 돌 칸은 어둡다.
// 붙이는 곳: HUD 아래의 "Hotbar" 오브젝트 (MonsterSystemBuilder가 만든다. 모든 맵 공통).
//
// 왜 (2026-12-13 테스트 지적): 돌을 줍자마자 화면 가운데에 "돌 3/3"과 던지기 안내가 늘 떠서 거슬렸다. 돌 개수는 왼쪽 아래 가방 카드에 있다.
//   그래서 마인크래프트처럼 칸에서 골라 들었을 때만 던지게 하고, 무엇을 들었는지를 이 칸이 보여 준다.
// 성능: 값이 바뀔 때(이벤트)만 색과 글자를 고친다. Update는 없다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class HotbarView : MonoBehaviour
{
    [Header("연결 (만들기 도구가 채움)")]
    [SerializeField] private StoneThrower thrower;
    [SerializeField] private LanternRaise lantern;
    [SerializeField, Tooltip("칸 1(랜턴) 배경")] private Image lanternSlot;
    [SerializeField, Tooltip("칸 2(돌) 배경")] private Image stoneSlot;
    [SerializeField, Tooltip("칸 1 그림")] private Image lanternIcon;
    [SerializeField, Tooltip("칸 2 그림")] private Image stoneIcon;
    [SerializeField, Tooltip("칸 1 위 키 이름")] private Text lanternKeyText;
    [SerializeField, Tooltip("칸 2 위 키 이름")] private Text stoneKeyText;
    [SerializeField, Tooltip("돌 개수 글자")] private Text stoneCountText;

    [Header("색")]
    [SerializeField, Tooltip("손에 든 칸의 배경색 (따뜻한 금빛, 눈부시지 않게)")]
    private Color selectedColor = new Color(0.78f, 0.62f, 0.34f, 0.92f);

    [SerializeField, Tooltip("손에 안 든 칸의 배경색")]
    private Color idleColor = new Color(0.14f, 0.11f, 0.09f, 0.78f);

    [SerializeField, Tooltip("가진 것이 없는 칸의 그림 색 (어둡게)")]
    private Color emptyIconColor = new Color(1f, 1f, 1f, 0.28f);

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
        // 키 이름은 처음에 한 번만 읽는다 (글자를 새로 만들기 때문)
        if (lanternKeyText != null)
        {
            lanternKeyText.text = HotbarKeys.DisplayName(HotbarKeys.LanternActionPath, "1");
        }
        if (stoneKeyText != null)
        {
            stoneKeyText.text = HotbarKeys.DisplayName(HotbarKeys.StoneActionPath, "2");
        }
        Refresh();
    }

    private void OnDestroy()
    {
        if (thrower != null)
        {
            thrower.StonesChanged -= OnStonesChanged;
            thrower.EquippedChanged -= OnEquippedChanged;
        }
        if (lantern != null)
        {
            lantern.EquippedChanged -= OnLanternChanged;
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

    private void Refresh()
    {
        bool lanternHeld = lantern != null && lantern.IsEquipped;
        bool stoneHeld = thrower != null && thrower.IsEquipped;
        int stones = thrower != null ? thrower.StoneCount : 0;

        lanternSlot.color = lanternHeld ? selectedColor : idleColor;
        stoneSlot.color = stoneHeld ? selectedColor : idleColor;
        stoneIcon.color = stones > 0 ? Color.white : emptyIconColor;
        stoneCountText.text = stones > 0 ? stones.ToString() : string.Empty;
        lanternIcon.color = Color.white;
    }
}
