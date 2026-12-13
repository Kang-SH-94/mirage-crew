// =============================================================================
// OptionsMenuBuilder.cs  (에디터 전용)
// 역할: Esc 옵션 메뉴 화면(창, 탭, 줄, 버튼)을 코드로 만들어 HUD 안에 넣고, 스크립트끼리 연결한다.
//       클릭을 받기 위한 EventSystem(UI 입력 담당)도 씬에 하나 만든다.
// 사용법: TestMapBuilder.Build()에서 OptionsMenuBuilder.Build(hud)를 부른다. 직접 부를 일은 없다.
//
// 화면 배치 (기준 해상도 1920x1080):
//   ┌──────────────────── 옵션 ────────────────────┐
//   │ [화면] [그래픽] [소리] [조작] [언어]          │  ← 탭
//   │  창 모드                <  테두리 없는 창  >   │  ← 고르기 줄 (OptionSelector)
//   │  밝기                   ━━━━━●━━━━━   0      │  ← 밀대 줄 (OptionSlider)
//   │  ...                                         │
//   │ [기본값]                       [적용] [닫기]  │
//   └──────────────────────────────────────────────┘
//
// 모양은 일부러 단순한 회색 상자다. 게임 그림 방향을 새로 잡는 중이라, 정해지면 색과 모양만 바꾼다.
// 글꼴은 HudStyle의 게임 글꼴(Jua)을 쓴다. 일본어·중국어는 컴퓨터 기본 글꼴로 대신 그려진다.
// =============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public static class OptionsMenuBuilder
{
    // ---------------------------------------------------------------- 크기와 색

    private static readonly Vector2 WindowSize = new Vector2(1120f, 940f); // 키 줄 11개 + 감도·반전 = 648px가 들어가게 (900이면 618px라 넘친다)
    private const int MenuSortingOrder = 100; // HUD(0)보다 위

    private const float RowHeight = 56f;
    private const float KeyRowHeight = 40f; // 키 줄은 개수가 많아서 조금 낮게
    private const float RowSpacing = 8f;
    private const int LabelFontSize = 30;
    private const int ValueFontSize = 28;

    // 눈이 편한 낮은 대비의 회보라 계열 (CLAUDE.md 11번)
    private static readonly Color DimColor = new Color(0.06f, 0.05f, 0.04f, 0.45f);
    private static readonly Color WindowColor = new Color(0.16f, 0.13f, 0.11f, 0.96f);
    private static readonly Color RowColor = new Color(1f, 1f, 1f, 0.04f);
    private static readonly Color ButtonColor = new Color(0.32f, 0.27f, 0.23f, 1f);
    private static readonly Color AccentButtonColor = new Color(0.55f, 0.36f, 0.26f, 1f);
    private static readonly Color SliderBackColor = new Color(0.32f, 0.27f, 0.23f, 1f);
    private static readonly Color SliderFillColor = new Color(0.80f, 0.62f, 0.42f, 1f);
    private static readonly Color HandleColor = new Color(0.94f, 0.90f, 0.84f, 1f);
    private static readonly Color TextColor = new Color(0.94f, 0.90f, 0.84f, 1f);
    private static readonly Color SubTextColor = new Color(0.80f, 0.74f, 0.66f, 1f);

    private static Font font;

    // ---------------------------------------------------------------- 만들기

    public static void Build(Transform hud)
    {
        font = HudStyle.LoadFont();
        EnsureEventSystem();

        // 메뉴 전용 Canvas: HUD 안이 아니라 따로 둔다 (씬 맨 위 단계).
        //   - 정렬 순서(sortingOrder)를 HUD(0)보다 크게 해서 늘 HUD 위에 그린다.
        //   - 화면 비율이 달라도(4:3, 21:9) 창이 화면 안에 들어오게, 높이 기준으로 크기를 맞춘다(match = 1).
        //     세로가 늘 1080 기준이라 900 높이 창이 잘리지 않고, 가로는 4:3에서도 1440이라 1120 창이 들어간다.
        //   - 클릭 감지(GraphicRaycaster)는 메뉴에만 붙인다 (HUD는 누를 버튼이 없어서 가볍게 둔다).
        GameObject menuObject = new GameObject("OptionsMenu", typeof(RectTransform));
        Canvas canvas = menuObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = MenuSortingOrder;
        CanvasScaler scaler = menuObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        menuObject.AddComponent<GraphicRaycaster>();
        OptionsMenu menu = menuObject.AddComponent<OptionsMenu>();
        // 메뉴가 열려 있는 동안 HUD(체력, 골드, 목표 등)를 숨겨서 메뉴와 겹쳐 보이지 않게 한다.
        EditorAssetUtility.SetReference(menu, "hudCanvas", hud.GetComponent<Canvas>());

        // 화면 전체를 살짝 어둡게 덮는 판. 메뉴 뒤의 게임 화면을 클릭해도 아무 일이 없게 막는 역할도 한다.
        GameObject panel = CreateImage("Panel", menuObject.transform, DimColor, true);
        Stretch(panel.GetComponent<RectTransform>());

        GameObject window = CreateImage("Window", panel.transform, WindowColor, true);
        RectTransform windowRect = window.GetComponent<RectTransform>();
        windowRect.sizeDelta = WindowSize;

        Text title = CreateText("Title", window.transform, "options.title", 40, TextAnchor.MiddleCenter, TextColor);
        PlaceTop(title.rectTransform, 24f, 56f, 40f);

        // 탭 버튼 줄
        GameObject tabBar = CreateUiObject("Tabs", window.transform);
        RectTransform tabRect = tabBar.GetComponent<RectTransform>();
        PlaceTop(tabRect, 96f, 56f, 40f);
        HorizontalLayoutGroup tabLayout = tabBar.AddComponent<HorizontalLayoutGroup>();
        tabLayout.spacing = 10f;
        // 버튼 크기를 탭 줄에 꽉 맞춘다. (Control을 켜지 않으면 버튼이 기본 100x100 크기 그대로라 아래 목록을 덮는다)
        tabLayout.childControlWidth = true;
        tabLayout.childControlHeight = true;
        tabLayout.childForceExpandWidth = true;
        tabLayout.childForceExpandHeight = true;

        // 탭 내용이 들어갈 자리
        GameObject pageArea = CreateUiObject("Pages", window.transform);
        RectTransform pageRect = pageArea.GetComponent<RectTransform>();
        pageRect.anchorMin = new Vector2(0f, 0f);
        pageRect.anchorMax = new Vector2(1f, 1f);
        pageRect.offsetMin = new Vector2(40f, 110f);   // 아래 버튼 줄 자리
        pageRect.offsetMax = new Vector2(-40f, -172f); // 제목·탭 자리

        List<Button> tabButtons = new List<Button>();
        List<OptionsPage> pages = new List<OptionsPage>();

        AddTab("options.tab.display", BuildDisplayPage(pageArea.transform, menu), tabBar.transform, tabButtons, pages);
        AddTab("options.tab.graphics", BuildGraphicsPage(pageArea.transform, menu), tabBar.transform, tabButtons, pages);
        AddTab("options.tab.audio", BuildAudioPage(pageArea.transform, menu), tabBar.transform, tabButtons, pages);
        AddTab("options.tab.controls", BuildControlsPage(pageArea.transform, menu), tabBar.transform, tabButtons, pages);
        AddTab("options.tab.language", BuildLanguagePage(pageArea.transform, menu), tabBar.transform, tabButtons, pages);

        // 아래 버튼 줄: 왼쪽 기본값, 오른쪽 적용·닫기
        Button defaultsButton = CreateButton("DefaultsButton", window.transform, "options.defaults", ButtonColor);
        PlaceBottom(defaultsButton.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(40f, 32f), new Vector2(220f, 60f));
        Button applyButton = CreateButton("ApplyButton", window.transform, "options.apply", AccentButtonColor);
        PlaceBottom(applyButton.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-280f, 32f), new Vector2(220f, 60f));
        Button closeButton = CreateButton("CloseButton", window.transform, "options.close", ButtonColor);
        PlaceBottom(closeButton.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-40f, 32f), new Vector2(220f, 60f));

        // 가운데 아래: 메인화면으로 돌아가기 (게임 맵에서만 보인다)
        Button mainMenuButton = CreateButton("MainMenuButton", window.transform, "options.mainMenu", ButtonColor);
        PlaceBottom(mainMenuButton.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(300f, 32f), new Vector2(300f, 60f));
        EditorAssetUtility.SetReference(menu, "mainMenuButton", mainMenuButton);

        EditorAssetUtility.SetReference(menu, "panel", panel);
        EditorAssetUtility.SetReferenceArray(menu, "tabButtons", tabButtons.ToArray());
        EditorAssetUtility.SetReferenceArray(menu, "pages", pages.ToArray());
        EditorAssetUtility.SetReference(menu, "applyButton", applyButton);
        EditorAssetUtility.SetReference(menu, "defaultsButton", defaultsButton);
        EditorAssetUtility.SetReference(menu, "closeButton", closeButton);

        BuildMicrophoneVolumeToast(hud);

        // 처음에는 닫혀 있다. (OptionsMenu.Awake에서도 끄지만, 씬 화면에서 HUD를 가리지 않게 미리 끈다)
        panel.SetActive(false);
    }

    // ---------------------------------------------------------------- 탭 내용

    private static OptionsPage BuildDisplayPage(Transform parent, OptionsMenu menu)
    {
        Transform page = CreatePage("DisplayPage", parent);
        DisplayOptionsPage view = page.gameObject.AddComponent<DisplayOptionsPage>();
        EditorAssetUtility.SetReference(view, "menu", menu);
        EditorAssetUtility.SetReference(view, "windowModeRow", CreateSelectorRow(page, "options.windowMode"));
        EditorAssetUtility.SetReference(view, "resolutionRow", CreateSelectorRow(page, "options.resolution"));
        EditorAssetUtility.SetReference(view, "frameRateRow", CreateSelectorRow(page, "options.frameRate"));
        EditorAssetUtility.SetReference(view, "vSyncRow", CreateSelectorRow(page, "options.vsync"));
        EditorAssetUtility.SetReference(view, "brightnessRow", CreateSliderRow(page, "options.brightness"));
        EditorAssetUtility.SetReference(view, "fieldOfViewRow", CreateSliderRow(page, "options.fov"));
        EditorAssetUtility.SetReference(view, "cameraShakeRow", CreateSelectorRow(page, "options.cameraShake"));
        if (HallucinationWobble.FeatureEnabled) // 흔들림은 게임에서 뺐다 (코드만 보존)
        {
            EditorAssetUtility.SetReference(view, "wobbleRow", CreateSelectorRow(page, "options.wobble"));
        }
        return view;
    }

    private static OptionsPage BuildGraphicsPage(Transform parent, OptionsMenu menu)
    {
        Transform page = CreatePage("GraphicsPage", parent);
        GraphicsOptionsPage view = page.gameObject.AddComponent<GraphicsOptionsPage>();
        EditorAssetUtility.SetReference(view, "menu", menu);
        EditorAssetUtility.SetReference(view, "presetRow", CreateSelectorRow(page, "options.preset"));
        EditorAssetUtility.SetReference(view, "shadowRow", CreateSelectorRow(page, "options.shadows"));
        EditorAssetUtility.SetReference(view, "fogRow", CreateSelectorRow(page, "options.fog"));
        EditorAssetUtility.SetReference(view, "viewDistanceRow", CreateSelectorRow(page, "options.viewDistance"));
        EditorAssetUtility.SetReference(view, "ambientOcclusionRow", CreateSelectorRow(page, "options.ao"));
        EditorAssetUtility.SetReference(view, "antiAliasingRow", CreateSelectorRow(page, "options.aa"));
        EditorAssetUtility.SetReference(view, "renderScaleRow", CreateSliderRow(page, "options.renderScale"));
        return view;
    }

    private static OptionsPage BuildAudioPage(Transform parent, OptionsMenu menu)
    {
        Transform page = CreatePage("AudioPage", parent);
        AudioOptionsPage view = page.gameObject.AddComponent<AudioOptionsPage>();
        EditorAssetUtility.SetReference(view, "menu", menu);
        EditorAssetUtility.SetReference(view, "masterVolumeRow", CreateSliderRow(page, "options.masterVolume"));
        EditorAssetUtility.SetReference(view, "sfxVolumeRow", CreateSliderRow(page, "options.sfxVolume"));
        EditorAssetUtility.SetReference(view, "musicVolumeRow", CreateSliderRow(page, "options.musicVolume"));
        EditorAssetUtility.SetReference(view, "microphoneRow", CreateSelectorRow(page, "options.microphone"));
        EditorAssetUtility.SetReference(view, "outputRow", CreateSelectorRow(page, "options.output"));
        EditorAssetUtility.SetReference(view, "voiceChatRow", CreateSelectorRow(page, "options.voiceChat"));
        EditorAssetUtility.SetReference(view, "voiceModeRow", CreateSelectorRow(page, "options.voiceMode"));
        EditorAssetUtility.SetReference(view, "microphoneVolumeRow", CreateSliderRow(page, "options.microphoneVolume"));
        return view;
    }

    private static OptionsPage BuildControlsPage(Transform parent, OptionsMenu menu)
    {
        Transform page = CreatePage("ControlsPage", parent);
        ControlsOptionsPage view = page.gameObject.AddComponent<ControlsOptionsPage>();
        EditorAssetUtility.SetReference(view, "menu", menu);
        EditorAssetUtility.SetReference(view, "mouseSensitivityRow", CreateSliderRow(page, "options.mouseSensitivity"));
        EditorAssetUtility.SetReference(view, "invertYRow", CreateSelectorRow(page, "options.invertY"));

        // 바꿀 수 있는 키 (입력 이름, 이동처럼 묶인 입력의 칸 이름, 화면 이름표 키)
        KeyBindingRow[] keyRows =
        {
            CreateKeyRow(page, "options.key.moveForward", "Player/Move", "up"),
            CreateKeyRow(page, "options.key.moveBack", "Player/Move", "down"),
            CreateKeyRow(page, "options.key.moveLeft", "Player/Move", "left"),
            CreateKeyRow(page, "options.key.moveRight", "Player/Move", "right"),
            CreateKeyRow(page, "options.key.jump", "Player/Jump", ""),
            CreateKeyRow(page, "options.key.sprint", "Player/Sprint", ""),
            CreateKeyRow(page, "options.key.interact", "Player/Interact", ""),
            CreateKeyRow(page, "options.key.lantern", LanternKey.ActionPath, ""),
            CreateKeyRow(page, "options.key.pushToTalk", "Voice/PushToTalk", ""),
            CreateKeyRow(page, "options.key.micDown", "Voice/MicVolumeDown", ""),
            CreateKeyRow(page, "options.key.micUp", "Voice/MicVolumeUp", ""),
        };
        EditorAssetUtility.SetReferenceArray(view, "keyRows", keyRows);
        return view;
    }

    private static OptionsPage BuildLanguagePage(Transform parent, OptionsMenu menu)
    {
        Transform page = CreatePage("LanguagePage", parent);
        LanguageOptionsPage view = page.gameObject.AddComponent<LanguageOptionsPage>();
        EditorAssetUtility.SetReference(view, "menu", menu);
        EditorAssetUtility.SetReference(view, "languageRow", CreateSelectorRow(page, "options.language"));
        return view;
    }

    private static void AddTab(string labelKey, OptionsPage page, Transform tabBar, List<Button> tabButtons, List<OptionsPage> pages)
    {
        Button tab = CreateButton(page.name.Replace("Page", "Tab"), tabBar, labelKey, ButtonColor);
        tabButtons.Add(tab);
        pages.Add(page);
        // 첫 탭만 켜 둔다 (메뉴를 열면 OptionsMenu가 다시 정한다)
        page.gameObject.SetActive(pages.Count == 1);
    }

    // 플레이 중 [ ] 키로 마이크 볼륨을 바꾸면 오른쪽 아래에 잠깐 "마이크 75%"가 뜬다.
    private static void BuildMicrophoneVolumeToast(Transform hud)
    {
        GameObject toastObject = CreateUiObject("MicrophoneVolumeToast", hud);
        Stretch(toastObject.GetComponent<RectTransform>());
        Text text = CreateText("Text", toastObject.transform, null, 32, TextAnchor.LowerRight, TextColor);
        RectTransform rect = text.rectTransform;
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-30f, 30f);
        rect.sizeDelta = new Vector2(400f, 50f);
        text.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f); // 밝은 바닥 위에서도 읽히게

        MicrophoneVolumeToast toast = toastObject.AddComponent<MicrophoneVolumeToast>();
        EditorAssetUtility.SetReference(toast, "volumeText", text);
    }

    // ---------------------------------------------------------------- 줄 만들기

    // 탭 한 장: 줄을 위에서부터 차례로 쌓는다 (VerticalLayoutGroup이 자리를 계산).
    private static Transform CreatePage(string name, Transform parent)
    {
        GameObject page = CreateUiObject(name, parent);
        Stretch(page.GetComponent<RectTransform>());
        VerticalLayoutGroup layout = page.AddComponent<VerticalLayoutGroup>();
        layout.spacing = RowSpacing;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        return page.transform;
    }

    // 한 줄의 바탕과 왼쪽 이름표. 오른쪽 절반(값 칸)은 각 줄 종류가 채운다.
    private static Transform CreateRowBase(Transform page, string labelKey, out RectTransform valueArea, float height = RowHeight)
    {
        GameObject row = CreateImage(labelKey.Replace("options.", "") + "Row", page, RowColor, false);
        LayoutElement layout = row.AddComponent<LayoutElement>();
        layout.preferredHeight = height;
        layout.minHeight = height;

        Text label = CreateText("Label", row.transform, labelKey, LabelFontSize, TextAnchor.MiddleLeft, TextColor);
        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = new Vector2(0f, 0f);
        labelRect.anchorMax = new Vector2(0.45f, 1f);
        labelRect.offsetMin = new Vector2(20f, 0f);
        labelRect.offsetMax = Vector2.zero;

        GameObject area = CreateUiObject("Value", row.transform);
        valueArea = area.GetComponent<RectTransform>();
        valueArea.anchorMin = new Vector2(0.48f, 0f);
        valueArea.anchorMax = new Vector2(1f, 1f);
        valueArea.offsetMin = new Vector2(0f, 4f);
        valueArea.offsetMax = new Vector2(-12f, -4f);
        return row.transform;
    }

    //  [이름표]          <   값   >
    public static OptionSelector CreateSelectorRow(Transform page, string labelKey)
    {
        Transform row = CreateRowBase(page, labelKey, out RectTransform area);

        Button previous = CreateArrowButton("Previous", area, "<", 0f);
        Button next = CreateArrowButton("Next", area, ">", 1f);

        Text value = CreateText("ValueText", area, null, ValueFontSize, TextAnchor.MiddleCenter, SubTextColor);
        RectTransform valueRect = value.rectTransform;
        Stretch(valueRect);
        valueRect.offsetMin = new Vector2(60f, 0f);
        valueRect.offsetMax = new Vector2(-60f, 0f);

        OptionSelector selector = row.gameObject.AddComponent<OptionSelector>();
        EditorAssetUtility.SetReference(selector, "previousButton", previous);
        EditorAssetUtility.SetReference(selector, "nextButton", next);
        EditorAssetUtility.SetReference(selector, "valueText", value);
        return selector;
    }

    //  [이름표]          ━━━━●━━━━   75%
    public static OptionSlider CreateSliderRow(Transform page, string labelKey)
    {
        Transform row = CreateRowBase(page, labelKey, out RectTransform area);

        // Slider 구조: 바탕(Background) / 채움 영역(Fill Area → Fill) / 손잡이 영역(Handle Slide Area → Handle)
        GameObject sliderObject = CreateUiObject("Slider", area);
        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        sliderRect.anchorMin = new Vector2(0f, 0.5f);
        sliderRect.anchorMax = new Vector2(0.78f, 0.5f);
        sliderRect.sizeDelta = new Vector2(0f, 24f);
        sliderRect.anchoredPosition = Vector2.zero;

        GameObject background = CreateImage("Background", sliderObject.transform, SliderBackColor, true);
        RectTransform backRect = background.GetComponent<RectTransform>();
        backRect.anchorMin = new Vector2(0f, 0.3f);
        backRect.anchorMax = new Vector2(1f, 0.7f);
        backRect.offsetMin = Vector2.zero;
        backRect.offsetMax = Vector2.zero;

        GameObject fillArea = CreateUiObject("Fill Area", sliderObject.transform);
        RectTransform fillAreaRect = fillArea.GetComponent<RectTransform>();
        fillAreaRect.anchorMin = new Vector2(0f, 0.3f);
        fillAreaRect.anchorMax = new Vector2(1f, 0.7f);
        fillAreaRect.offsetMin = Vector2.zero;
        fillAreaRect.offsetMax = Vector2.zero;
        GameObject fill = CreateImage("Fill", fillArea.transform, SliderFillColor, false);
        RectTransform fillRect = fill.GetComponent<RectTransform>();
        fillRect.sizeDelta = Vector2.zero;

        GameObject handleArea = CreateUiObject("Handle Slide Area", sliderObject.transform);
        RectTransform handleAreaRect = handleArea.GetComponent<RectTransform>();
        Stretch(handleAreaRect);
        handleAreaRect.offsetMin = new Vector2(10f, 0f);
        handleAreaRect.offsetMax = new Vector2(-10f, 0f);
        GameObject handle = CreateImage("Handle", handleArea.transform, HandleColor, true);
        RectTransform handleRect = handle.GetComponent<RectTransform>();
        handleRect.sizeDelta = new Vector2(20f, 0f);

        Slider slider = sliderObject.AddComponent<Slider>();
        slider.fillRect = fillRect;
        slider.handleRect = handleRect;
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.direction = Slider.Direction.LeftToRight;
        slider.wholeNumbers = true;

        Text value = CreateText("ValueText", area, null, ValueFontSize, TextAnchor.MiddleRight, SubTextColor);
        RectTransform valueRect = value.rectTransform;
        valueRect.anchorMin = new Vector2(0.8f, 0f);
        valueRect.anchorMax = new Vector2(1f, 1f);
        valueRect.offsetMin = Vector2.zero;
        valueRect.offsetMax = Vector2.zero;

        OptionSlider optionSlider = row.gameObject.AddComponent<OptionSlider>();
        EditorAssetUtility.SetReference(optionSlider, "slider", slider);
        EditorAssetUtility.SetReference(optionSlider, "valueText", value);
        return optionSlider;
    }

    //  [이름표]                    [  W  ]
    private static KeyBindingRow CreateKeyRow(Transform page, string labelKey, string actionPath, string compositePart)
    {
        Transform row = CreateRowBase(page, labelKey, out RectTransform area, KeyRowHeight);

        GameObject buttonObject = CreateImage("KeyButton", area, ButtonColor, true);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.25f, 0f);
        rect.anchorMax = new Vector2(0.75f, 1f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = buttonObject.GetComponent<Image>();

        Text keyText = CreateText("KeyText", buttonObject.transform, null, ValueFontSize - 2, TextAnchor.MiddleCenter, TextColor);
        Stretch(keyText.rectTransform);

        KeyBindingRow keyRow = row.gameObject.AddComponent<KeyBindingRow>();
        SerializedObject serialized = new SerializedObject(keyRow);
        serialized.FindProperty("actionPath").stringValue = actionPath;
        serialized.FindProperty("compositePart").stringValue = compositePart;
        serialized.FindProperty("keyButton").objectReferenceValue = button;
        serialized.FindProperty("keyText").objectReferenceValue = keyText;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return keyRow;
    }

    // ---------------------------------------------------------------- 작은 부품

    private static Button CreateArrowButton(string name, RectTransform area, string arrow, float anchorX)
    {
        GameObject buttonObject = CreateImage(name, area, ButtonColor, true);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(anchorX, 0f);
        rect.anchorMax = new Vector2(anchorX, 1f);
        rect.pivot = new Vector2(anchorX, 0.5f);
        rect.sizeDelta = new Vector2(52f, 0f);
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = buttonObject.GetComponent<Image>(); // 누를 때 색이 바뀌는 대상

        // 화살표 기호(<, >)는 어느 언어에서나 같아서 번역표에 넣지 않는다.
        Text text = CreateText("Arrow", buttonObject.transform, null, ValueFontSize, TextAnchor.MiddleCenter, TextColor);
        text.text = arrow;
        Stretch(text.rectTransform);
        return button;
    }

    public static Button CreateButton(string name, Transform parent, string labelKey, Color color)
    {
        GameObject buttonObject = CreateImage(name, parent, color, true);
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = buttonObject.GetComponent<Image>(); // 누를 때 색이 바뀌는 대상
        Text text = CreateText("Label", buttonObject.transform, labelKey, LabelFontSize, TextAnchor.MiddleCenter, TextColor);
        Stretch(text.rectTransform);
        return button;
    }

    // labelKey가 있으면 LocalizedText를 붙여 언어에 맞는 글자가 자동으로 들어가게 한다.
    // 없으면(숫자·값 글자) 스크립트가 채운다.
    private static Text CreateText(string name, Transform parent, string labelKey, int fontSize, TextAnchor alignment, Color color)
    {
        GameObject textObject = CreateUiObject(name, parent);
        Text text = textObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false; // 글자는 클릭을 받을 필요가 없다 (UI 검사 비용 절약)
        // 긴 번역(예: 독일어처럼 긴 말)이 칸을 넘으면 줄이지 말고 살짝 작게 줄여 맞춘다.
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Max(12, fontSize - 10);
        text.resizeTextMaxSize = fontSize;

        if (!string.IsNullOrEmpty(labelKey))
        {
            LocalizedText localized = textObject.AddComponent<LocalizedText>();
            SerializedObject serialized = new SerializedObject(localized);
            serialized.FindProperty("key").stringValue = labelKey;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            // 씬 화면에서도 무슨 글자인지 보이게 지금 언어로 미리 채워 둔다 (Play하면 다시 채워진다).
            text.text = Localization.Get(labelKey);
        }
        return text;
    }

    private static GameObject CreateImage(string name, Transform parent, Color color, bool raycastTarget)
    {
        GameObject imageObject = CreateUiObject(name, parent);
        Image image = imageObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycastTarget;
        return imageObject;
    }

    private static GameObject CreateUiObject(string name, Transform parent)
    {
        GameObject uiObject = new GameObject(name, typeof(RectTransform));
        uiObject.transform.SetParent(parent, false);
        return uiObject;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // 위쪽에 가로로 꽉 차게 붙인다. top = 위에서 떨어진 거리, height = 높이, sideMargin = 좌우 여백
    private static void PlaceTop(RectTransform rect, float top, float height, float sideMargin)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(sideMargin, -top - height);
        rect.offsetMax = new Vector2(-sideMargin, -top);
    }

    // 아래쪽 모서리(왼쪽 아래 또는 오른쪽 아래)에 붙인다.
    private static void PlaceBottom(RectTransform rect, Vector2 corner, Vector2 offset, Vector2 size)
    {
        rect.anchorMin = corner;
        rect.anchorMax = corner;
        rect.pivot = corner;
        rect.anchoredPosition = offset;
        rect.sizeDelta = size;
    }

    // 버튼 클릭을 받으려면 씬에 EventSystem이 하나 있어야 한다.
    // 새 입력 시스템(Input System)용 모듈을 붙여야 옛 입력 방식 경고가 나지 않는다.
    private static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>() != null)
        {
            return;
        }
        GameObject eventSystemObject = new GameObject("EventSystem");
        eventSystemObject.AddComponent<EventSystem>();
        InputSystemUIInputModule module = eventSystemObject.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions(); // 마우스 클릭·이동 같은 기본 UI 입력을 연결한다
    }
}
