// =============================================================================
// HudStyle.cs  (에디터 전용)
// 역할: 화면 글자(HUD)에 쓰는 게임 글꼴을 한곳에서 정한다.
//       맵을 다 만든 뒤 ApplyFontToAll(HUD)을 부르면 HUD 안의 모든 글자가 같은 글꼴이 된다.
// 사용법: TestMapBuilder.Build()의 마지막에 HudStyle.ApplyFontToAll(hud)
//         새 글자를 만드는 코드는 text.font = HudStyle.LoadFont() 로 써도 된다.
//
// 글꼴: Jua (주아체, Google Fonts, SIL Open Font License 1.1 → 상업 이용 가능, CREDITS.md에 기록)
//   - 둥글고 통통해서 "가면 원정대"의 장난감 같은 분위기와 맞고, 숫자가 크고 또렷해서 체력·골드가 잘 읽힌다.
//   - 한글과 영어만 들어 있다. 일본어·중국어 글자는 글꼴 설정(.meta의 fontNames)에 적은
//     컴퓨터 기본 글꼴(Yu Gothic UI, Microsoft YaHei UI)로 대신 그린다. 언어별 전용 글꼴은 LATER.md에 적어 둠.
//   - 파일 크기 약 2MB. 글꼴 하나라 용량 부담이 작다.
// =============================================================================
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class HudStyle
{
    private const string FontPath = "Assets/_Project/Art/Fonts/Jua-Regular.ttf";

    /// <summary>게임 글꼴을 불러온다. 파일이 없으면 Unity 기본 글꼴을 돌려준다 (글자가 안 보이는 일은 없게).</summary>
    public static Font LoadFont()
    {
        Font font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (font == null)
        {
            Debug.LogWarning("[HudStyle] 게임 글꼴을 찾지 못해 기본 글꼴을 씁니다: " + FontPath);
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
        return font;
    }

    /// <summary>root 아래(꺼져 있는 것 포함) 모든 Text의 글꼴을 게임 글꼴로 바꾼다. 에디터에서 한 번만 실행된다.</summary>
    public static void ApplyFontToAll(Transform root)
    {
        Font font = LoadFont();
        Text[] texts = root.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            texts[i].font = font;
        }
    }
}
