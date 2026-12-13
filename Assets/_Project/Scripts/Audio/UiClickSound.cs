// =============================================================================
// UiClickSound.cs
// 역할: 메뉴 버튼·슬라이더·선택 칸을 누를 때 "톡" 소리를 낸다.
// 붙이는 곳: AudioDirector가 자기 오브젝트에 자동으로 붙인다.
//
// 왜 버튼마다 소리 스크립트를 달지 않나:
//   옵션 메뉴 등 UI는 도구가 코드로 만들어서 버튼이 많고 계속 바뀐다. 마우스 버튼을 뗀 순간
//   "방금 누른 곳이 눌리는 UI(Selectable)인가"만 한 곳에서 보면 새 버튼도 자동으로 소리가 난다.
//   매 프레임 하는 일은 마우스 왼쪽 버튼을 뗐는지 보는 것뿐이다.
//   (누른 순간이 아니라 뗀 순간을 보는 이유: UI가 "선택된 버튼"을 정하는 시점과 순서가 겹치지 않게)
// =============================================================================
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class UiClickSound : MonoBehaviour
{
    [SerializeField, Range(0f, 1f), Tooltip("UI 클릭 소리 크기")]
    private float volume = 0.6f;

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasReleasedThisFrame)
        {
            return;
        }
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null || !eventSystem.IsPointerOverGameObject())
        {
            return;
        }
        // 눌렀던 곳에 Selectable(버튼, 슬라이더, 토글)이 있을 때만 소리를 낸다. 빈 패널을 눌렀을 때는 조용히.
        GameObject hovered = eventSystem.currentSelectedGameObject;
        if (hovered != null && hovered.GetComponent<Selectable>() != null)
        {
            AudioDirector.PlaySfx2D(SfxNames.UiClick, volume);
        }
    }
}
