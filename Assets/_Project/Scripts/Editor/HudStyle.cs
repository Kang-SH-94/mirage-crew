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

    // 눈이 편한 따뜻한 어두운 판 색 (옵션 메뉴와 같은 계열). 반투명이라 게임 화면을 너무 가리지 않는다.
    public static readonly Color PanelColor = new Color(0.13f, 0.10f, 0.09f, 0.62f);
    public static readonly Color FrameColor = new Color(0.86f, 0.74f, 0.58f, 0.40f);

    /// <summary>
    /// 둥근 판(어두운 바탕 + 은은한 테두리)을 만든다. rectParent 안에서 anchorMin~anchorMax 칸을 차지한다.
    /// 만든 판의 RectTransform을 돌려주니 크기와 자리는 그걸로 고친다.
    /// </summary>
    public static RectTransform MakePanel(string name, Transform parent)
    {
        GameObject panel = new GameObject(name, typeof(RectTransform));
        panel.transform.SetParent(parent, false);
        Image background = panel.AddComponent<Image>();
        background.sprite = HudSprites.Get(HudSprites.Panel);
        background.type = Image.Type.Sliced;
        background.color = PanelColor;
        background.raycastTarget = false; // 클릭을 받지 않는 그림은 꺼야 UI 검사 비용이 줄어든다

        GameObject frame = new GameObject("Frame", typeof(RectTransform));
        frame.transform.SetParent(panel.transform, false);
        RectTransform frameRect = frame.GetComponent<RectTransform>();
        frameRect.anchorMin = Vector2.zero;
        frameRect.anchorMax = Vector2.one;
        frameRect.offsetMin = Vector2.zero;
        frameRect.offsetMax = Vector2.zero;
        Image frameImage = frame.AddComponent<Image>();
        frameImage.sprite = HudSprites.Get(HudSprites.PanelFrame);
        frameImage.type = Image.Type.Sliced;
        frameImage.color = FrameColor;
        frameImage.raycastTarget = false;
        return panel.GetComponent<RectTransform>();
    }

    /// <summary>작은 그림(아이콘) 하나를 만든다. 자리는 parent의 왼쪽 위 기준 (x, y) 픽셀, 한 변 size 픽셀.</summary>
    public static Image MakeIcon(string name, Transform parent, string spriteName, Vector2 topLeft, float size)
    {
        GameObject icon = new GameObject(name, typeof(RectTransform));
        icon.transform.SetParent(parent, false);
        RectTransform rect = icon.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = topLeft;
        rect.sizeDelta = new Vector2(size, size);
        Image image = icon.AddComponent<Image>();
        image.sprite = HudSprites.Get(spriteName);
        image.raycastTarget = false;
        return image;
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
