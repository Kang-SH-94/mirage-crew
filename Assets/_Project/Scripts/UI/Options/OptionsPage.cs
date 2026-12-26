// =============================================================================
// OptionsPage.cs
// 역할: 옵션 메뉴 탭 한 장(화면, 그래픽, 소리, 조작, 언어)의 공통 틀.
//       탭이 보일 때마다 메뉴의 "고치는 중인 설정(Draft)"을 읽어 각 줄에 보여 준다.
// 붙이는 곳: 직접 붙이지 않는다. DisplayOptionsPage 같은 탭 스크립트가 이 틀을 이어받는다(상속).
//
// abstract: "이 틀만으로는 쓸 수 없고, 이어받는 스크립트가 빈칸(Refresh, ResetSection)을 채워야 한다"는 표시.
// =============================================================================
using UnityEngine;

public abstract class OptionsPage : MonoBehaviour
{
    [SerializeField, Tooltip("이 탭이 들어 있는 옵션 메뉴")]
    protected OptionsMenu menu;

    /// <summary>메뉴가 들고 있는 "아직 적용 안 한" 설정 사본. 각 줄을 바꾸면 여기에 적는다.</summary>
    protected GameSettingsData Draft => menu.Draft;

    /// <summary>Draft 값을 각 줄에 다시 보여 준다.</summary>
    public abstract void Refresh();

    /// <summary>"기본값" 버튼: 이 탭에 속한 값만 기본값으로 되돌린다. (다른 탭 값은 그대로)</summary>
    public abstract void ResetSection(GameSettingsData draft, GameSettingsData defaults);

    protected virtual void OnEnable()
    {
        // 탭이 보일 때 최신 값으로 채우고, 보이는 동안 언어가 바뀌면 글자를 다시 채운다.
        Localization.LanguageChanged += Refresh;
        if (menu != null && menu.Draft != null)
        {
            Refresh();
        }
    }

    protected virtual void OnDisable()
    {
        Localization.LanguageChanged -= Refresh;
    }

    // 켬/끔 두 칸짜리 목록. 여러 탭에서 쓰므로 여기 둔다.
    // 번역된 글자를 담은 배열을 미리 하나 만들어 두고 다시 쓴다 (메뉴를 열 때마다 새로 만들지 않게).
    private readonly string[] onOffLabels = new string[2];

    protected string[] OnOffLabels()
    {
        onOffLabels[0] = Localization.Get("common.off");
        onOffLabels[1] = Localization.Get("common.on");
        return onOffLabels;
    }

    protected static int ToIndex(bool value) => value ? 1 : 0;
}
