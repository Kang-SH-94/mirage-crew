// =============================================================================
// DamageFeedbackBuilder.cs  (에디터 전용)
// 역할: 테스트 맵을 만들 때 "맞았을 때·쓰러졌을 때" 효과를 붙이고 서로 연결한다.
//         - 캐릭터(Visual): 움찔 자세(CharacterHitReaction), 쓰러지는 동작(CharacterDeathMotion)
//         - 카메라: 맞을 때 살짝 밀림(CameraHitKick)
//         - HUD: 체력 막대(HealthBarView), 화면 가장자리 물듦(DamageVignette), 쓰러짐 안내(DownedNotice)
// 사용법: TestMapBuilder.Build()가 플레이어·카메라·HUD를 만든 뒤 DamageFeedbackBuilder.Build(...)를 부른다.
//
// TestMapBuilder 안에 다 넣지 않고 파일을 나눈 이유: 한 파일에 역할 하나 (CLAUDE.md 2번),
// 그리고 맵 작업과 효과 작업이 같은 파일을 동시에 고쳐서 부딪히는 일을 줄이려고.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public static class DamageFeedbackBuilder
{
    // 체력 막대 크기와 위치 (기준 해상도 1920x1080). 화면 왼쪽 위 맨 위. 숫자 글자가 막대 안에 들어간다.
    // 막대 아래(약 80 아래)는 개발용 조작키 안내 자리다 (HallucinationDebugTools).
    private static readonly Vector2 BarTopLeft = new Vector2(30f, -26f);
    private static readonly Vector2 BarSize = new Vector2(430f, 52f);

    public static void Build(GameObject player, Camera camera, Transform hudCanvas)
    {
        PlayerHealth health = player.GetComponent<PlayerHealth>();
        Transform visual = player.transform.Find("Visual");
        if (health == null || visual == null)
        {
            Debug.LogError("[DamageFeedbackBuilder] 플레이어의 PlayerHealth 또는 Visual을 찾지 못했습니다.");
            return;
        }

        // 캐릭터: 두 스크립트 모두 같은 Visual의 CharacterLimbAnimator에서 팔다리를 알아서 가져간다.
        visual.gameObject.AddComponent<CharacterHitReaction>();
        visual.gameObject.AddComponent<CharacterDeathMotion>();
        // 쓰러지면 몸은 땅에 남기고 유령이 된다. 1인칭이라 내 유령 모양은 없다 (화면 물듦과 글자로 알린다).
        CrewGhostForm ghostForm = player.AddComponent<CrewGhostForm>();
        EditorAssetUtility.SetReference(ghostForm, "body", visual);

        // 카메라
        CameraHitKick kick = camera.gameObject.AddComponent<CameraHitKick>();
        EditorAssetUtility.SetReference(kick, "playerHealth", health);

        // HUD: 화면 가장자리 물듦을 가장 먼저(= 가장 뒤에) 깔아서 글자와 막대를 가리지 않게 한다.
        CreateVignette(hudCanvas, health);
        CreateHealthBar(hudCanvas, health);
        CreateDownedNotice(hudCanvas, health);
    }

    private static void CreateVignette(Transform canvas, PlayerHealth health)
    {
        GameObject vignetteObject = new GameObject("DamageVignette", typeof(RectTransform));
        vignetteObject.transform.SetParent(canvas, false);
        vignetteObject.transform.SetAsFirstSibling();

        // 화면 전체를 덮는다 (네 모서리를 화면 네 모서리에 붙임)
        RectTransform rect = vignetteObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        RawImage image = vignetteObject.AddComponent<RawImage>();
        image.raycastTarget = false;

        DamageVignette vignette = vignetteObject.AddComponent<DamageVignette>();
        EditorAssetUtility.SetReference(vignette, "playerHealth", health);
    }

    private static void CreateHealthBar(Transform canvas, PlayerHealth health)
    {
        // 바깥 판: 둥근 모서리 + 은은한 테두리 (HudStyle.MakePanel)
        RectTransform barRect = HudStyle.MakePanel("HealthBar", canvas);
        barRect.anchorMin = new Vector2(0f, 1f);
        barRect.anchorMax = new Vector2(0f, 1f);
        barRect.pivot = new Vector2(0f, 1f);
        barRect.anchoredPosition = BarTopLeft;
        barRect.sizeDelta = BarSize;
        GameObject barObject = barRect.gameObject;

        // 왼쪽 하트 그림: 글자 "체력" 대신 한눈에 "체력"임을 알린다
        HudStyle.MakeIcon("HeartIcon", barObject.transform, HudSprites.Heart, new Vector2(10f, -8f), 36f);

        // 막대 홈(트랙): 하트 오른쪽에서 판 끝까지. 비어 있는 부분이 어두운 홈으로 보인다.
        GameObject track = new GameObject("Track", typeof(RectTransform));
        track.transform.SetParent(barObject.transform, false);
        RectTransform trackRect = track.GetComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0f, 0.5f);
        trackRect.anchorMax = new Vector2(1f, 0.5f);
        trackRect.pivot = new Vector2(0.5f, 0.5f);
        trackRect.offsetMin = new Vector2(54f, -13f);
        trackRect.offsetMax = new Vector2(-12f, 13f);
        Image trackImage = track.AddComponent<Image>();
        trackImage.sprite = HudSprites.Get(HudSprites.Bar);
        trackImage.type = Image.Type.Sliced;
        trackImage.color = new Color(0.06f, 0.05f, 0.04f, 0.75f);
        trackImage.raycastTarget = false;

        // 잔상이 먼저(뒤), 채움이 나중(앞). 잔상은 연한 살구색.
        Image trail = CreateBarLayer("Trail", track.transform, new Color(0.96f, 0.86f, 0.74f, 0.9f));
        Image fill = CreateBarLayer("Fill", track.transform, new Color(0.58f, 0.68f, 0.48f));

        // 막대 위에 겹치는 숫자 (체력 75 / 100). 막대 전체를 덮고 가운데 정렬.
        GameObject valueObject = new GameObject("Value", typeof(RectTransform));
        valueObject.transform.SetParent(track.transform, false);
        RectTransform valueRect = valueObject.GetComponent<RectTransform>();
        valueRect.anchorMin = Vector2.zero;
        valueRect.anchorMax = Vector2.one;
        valueRect.offsetMin = Vector2.zero;
        valueRect.offsetMax = Vector2.zero;
        Text valueText = valueObject.AddComponent<Text>();
        valueText.font = HudStyle.LoadFont();
        valueText.fontSize = 20;
        valueText.alignment = TextAnchor.MiddleCenter;
        valueText.color = new Color(0.98f, 0.95f, 0.9f); // 크림색 글자
        valueText.raycastTarget = false;
        // 막대가 밝은 곳(채움)과 어두운 곳(빈칸) 모두 지나가므로, 어두운 테두리를 둘러야 어디서든 읽힌다.
        Outline outline = valueObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.12f, 0.09f, 0.07f, 0.85f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        HealthBarView view = barObject.AddComponent<HealthBarView>();
        EditorAssetUtility.SetReference(view, "playerHealth", health);
        EditorAssetUtility.SetReference(view, "fill", fill);
        EditorAssetUtility.SetReference(view, "trail", trail);
        EditorAssetUtility.SetReference(view, "valueText", valueText);
    }

    // 홈 안쪽을 1픽셀 띄우고 꽉 채우는 둥근 막대 한 겹. 오른쪽 끝(anchorMax.x)은 HealthBarView가 체력에 맞춰 바꾼다.
    private static Image CreateBarLayer(string name, Transform parent, Color color)
    {
        GameObject layer = new GameObject(name, typeof(RectTransform));
        layer.transform.SetParent(parent, false);
        RectTransform rect = layer.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(1f, 1f);
        rect.offsetMax = new Vector2(-1f, -1f);
        Image image = layer.AddComponent<Image>();
        image.sprite = HudSprites.Get(HudSprites.Bar);
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void CreateDownedNotice(Transform canvas, PlayerHealth health)
    {
        GameObject textObject = new GameObject("DownedNotice", typeof(RectTransform));
        textObject.transform.SetParent(canvas, false);

        // 화면 가운데 아래쪽
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 180f);
        rect.sizeDelta = new Vector2(1000f, 60f);

        Text text = textObject.AddComponent<Text>();
        text.font = HudStyle.LoadFont();
        text.fontSize = 44;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color(0.97f, 0.92f, 0.86f); // 따뜻한 크림색 (순백보다 눈이 덜 피곤하다)
        text.raycastTarget = false;
        text.enabled = false;

        Shadow shadow = textObject.AddComponent<Shadow>();
        shadow.effectDistance = new Vector2(2f, -2f);

        DownedNotice notice = textObject.AddComponent<DownedNotice>();
        EditorAssetUtility.SetReference(notice, "playerHealth", health);
        EditorAssetUtility.SetReference(notice, "noticeText", text);
    }
}
