// =============================================================================
// MainMenuBuilder.cs  (에디터 전용)
// 역할: 메인화면 씬(MainMenu.unity)을 코드로 만든다. 노을 하늘 + 산 능선 3겹 배경, 왼쪽의 제목과 버튼 4개,
//       옵션 창(게임 안 Esc 옵션과 같은 것), Steam 연결을 넣는다.
// 사용법: 유니티 위쪽 메뉴 "Mirage Crew → Build Main Menu (메인화면)"을 누른다.
//         → Assets/_Project/Scenes/MainMenu.unity 가 생기고 열린다. 빌드 설정(Build Settings) 맨 앞(0번)에 들어간다.
//         → 이 씬을 연 상태에서 Play를 누르면 메인화면부터 시작한다. (원정 맵 씬을 열고 Play하면 예전처럼 바로 맵이 나온다)
//
// 화면 배치 (기준 1920x1080, 세로 기준으로 크기를 맞춘다. 4:3, 21:9에서도 버튼 줄이 화면 안에 들어온다):
//   ┌────────────────────────────────────────────┐
//   │  ┌──────────────┐        (노을 하늘)        │
//   │  │ Mirage Crew  │                           │
//   │  │ 부제          │          ☀               │
//   │  │ [혼자 시작]   │      ▲▲   ▲▲▲            │
//   │  │ [친구와 함께] │   ▲▲▲▲▲▲▲▲▲▲▲▲▲           │
//   │  │ [옵션]       │ ▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲        │
//   │  │ [종료]       │                  버전 0.1  │
//   │  │ 안내 글자     │                           │
//   │  └──────────────┘                           │
//   └────────────────────────────────────────────┘
//
// 성능·용량 (CLAUDE.md 1번):
//   배경 그림은 아주 작은 그림 4장(하늘 8x512, 해 256x256, 능선 1024x256 3장, 모두 코드로 만듦)이라 합쳐도 수백 KB 이하다.
//   매 프레임 하는 일이 없다 (움직이는 배경, 깜빡임 없음 → 눈 피로 최소, 11번 규칙).
//
// 이 씬과 그림은 결과물이라 git에 올리지 않는다 (.gitignore). 씬 GUID는 아래 고정 값을 쓴다.
// =============================================================================
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public static class MainMenuBuilder
{
    private const string ScenePath = "Assets/_Project/Scenes/MainMenu.unity";
    private const string ExpeditionScenePath = "Assets/_Project/Scenes/Expedition.unity";
    private const string SceneGuid = "3c0f6a1e7b8d4f29a5d1e6b4c7a92f10"; // 바꾸지 않는다
    private const string TextureFolder = "Assets/_Project/Art/Textures/Generated";

    // ---- 크기 (기준 해상도 1920x1080 기준) ----
    private const float ColumnLeftMargin = 150f;
    private const float ColumnWidth = 640f;
    private const float ColumnHeight = 900f;
    private const float ButtonHeight = 88f;
    private const float ButtonSpacing = 18f;
    private const int TitleFontSize = 104;
    private const int SubtitleFontSize = 34;
    private const int ButtonFontSize = 40;
    private const int MessageFontSize = 28;
    private const int VersionFontSize = 24;

    // ---- 색: "신기루 파스텔" 노을. 채도와 대비는 낮게 (CLAUDE.md 11번) ----
    private static readonly Color SkyTop = new Color(0.27f, 0.25f, 0.38f);
    private static readonly Color SkyMiddle = new Color(0.66f, 0.46f, 0.52f);
    private static readonly Color SkyHorizon = new Color(0.95f, 0.72f, 0.56f);
    private static readonly Color SunGlowColor = new Color(1f, 0.82f, 0.62f, 0.55f);
    private static readonly Color FarRidgeColor = new Color(0.64f, 0.46f, 0.54f);
    private static readonly Color MidRidgeColor = new Color(0.46f, 0.32f, 0.43f);
    private static readonly Color NearRidgeColor = new Color(0.27f, 0.19f, 0.29f);
    private static readonly Color ColumnShade = new Color(0.10f, 0.07f, 0.11f, 0.38f);
    private static readonly Color TextColor = new Color(0.98f, 0.94f, 0.88f);
    private static readonly Color SubTextColor = new Color(0.93f, 0.85f, 0.78f);
    private static readonly Color ButtonColor = new Color(0.30f, 0.22f, 0.30f, 0.94f);
    private static readonly Color AccentButtonColor = new Color(0.62f, 0.40f, 0.34f, 0.97f);

    private static Font font;

    [MenuItem("Mirage Crew/Build Main Menu (메인화면)", priority = 1)]
    public static void Build()
    {
        if (EditorPlayModeGuard.RefuseWhilePlaying()) return; // Play 중이면 만들지 않고 안내만 (NewScene 오류 방지)
        if (!TestMapBuilder.IsOnlyGeneratedSceneOpen(ScenePath) && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        font = HudStyle.LoadFont();
        UnityEngine.SceneManagement.Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        BuildCamera();
        EventSystem eventSystem = BuildEventSystem();

        // ---- 화면 전체 Canvas (옵션 창과 같은 기준: 세로 1080 기준으로 맞춤) ----
        GameObject canvasObject = new GameObject("MainMenu", typeof(RectTransform));
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f; // 세로 기준: 가로가 좁은 4:3에서도 세로 크기는 그대로
        canvasObject.AddComponent<GraphicRaycaster>();

        BuildBackdrop(canvasObject.transform);

        // 옵션 창이 열리면 숨길 덩어리(제목+버튼+버전). 배경은 남겨서 옵션 창 뒤에도 노을이 보인다.
        // 안쪽 Canvas(nested canvas)는 끄면 아래 전체가 한 번에 숨겨진다. 클릭을 받으려면 자기 GraphicRaycaster가 필요하다.
        GameObject hudObject = CreateUiObject("MenuContent", canvasObject.transform);
        Stretch(hudObject.GetComponent<RectTransform>());
        hudObject.AddComponent<Canvas>();
        hudObject.AddComponent<GraphicRaycaster>();

        BuildColumnShade(hudObject.transform);
        Transform column = BuildColumn(hudObject.transform, out Button soloButton, out Button friendsButton,
            out Button optionsButton, out Button quitButton, out Text messageText);
        Text versionText = BuildVersionText(hudObject.transform);

        // ---- 스크립트 연결 ----
        SteamBootstrap steam = canvasObject.AddComponent<SteamBootstrap>(); // Steam이 켜져 있는지 알아야 "친구와 함께"를 안내할 수 있다
        MainMenuController controller = canvasObject.AddComponent<MainMenuController>();
        MainMenuInviteListener inviteListener = canvasObject.AddComponent<MainMenuInviteListener>();

        // 옵션 창: 게임 안 Esc 옵션과 같은 창을 만든다. 열리면 hudObject(메뉴 덩어리)를 숨긴다.
        OptionsMenuBuilder.Build(hudObject.transform);
        OptionsMenu optionsMenu = Object.FindAnyObjectByType<OptionsMenu>();

        EditorAssetUtility.SetReference(controller, "soloButton", soloButton);
        EditorAssetUtility.SetReference(controller, "friendsButton", friendsButton);
        EditorAssetUtility.SetReference(controller, "optionsButton", optionsButton);
        EditorAssetUtility.SetReference(controller, "quitButton", quitButton);
        EditorAssetUtility.SetReference(controller, "messageText", messageText);
        EditorAssetUtility.SetReference(controller, "versionText", versionText);
        EditorAssetUtility.SetReference(controller, "optionsMenu", optionsMenu);
        EditorAssetUtility.SetReference(controller, "steam", steam);
        EditorAssetUtility.SetReference(inviteListener, "controller", controller);

        // 키보드·게임패드로 열었을 때 첫 버튼이 선택되어 있게 한다
        eventSystem.firstSelectedGameObject = soloButton.gameObject;

        HudStyle.ApplyFontToAll(canvasObject.transform);

        AssetDatabase.SaveAssets();
        TestMapBuilder.EnsureSceneMetaWithFixedGuid(ScenePath, SceneGuid);
        EditorSceneManager.SaveScene(scene, ScenePath);
        RegisterInBuildSettings();
        Debug.Log("[MainMenuBuilder] 메인화면을 만들었습니다: " + ScenePath + "  이 씬을 연 채로 Play 버튼을 누르면 메인화면부터 시작합니다.");
    }

    // ---------------------------------------------------------------- 카메라, 입력

    // 배경은 모두 UI 그림이라 카메라는 단색으로 지우기만 한다. 그리는 물체가 없어서 가장 가볍다.
    private static void BuildCamera()
    {
        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera"; // 그래픽 설정(밝기, 시야각)이 Camera.main으로 찾는다
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = SkyTop;
        camera.cullingMask = 0; // 아무것도 그리지 않는다 (UI는 Overlay라 카메라와 상관없이 그려진다)
        camera.allowHDR = false;
        camera.allowMSAA = false;
        cameraObject.AddComponent<AudioListener>(); // 전체 볼륨 설정이 AudioListener.volume에 들어간다
    }

    private static EventSystem BuildEventSystem()
    {
        GameObject eventSystemObject = new GameObject("EventSystem");
        EventSystem eventSystem = eventSystemObject.AddComponent<EventSystem>();
        InputSystemUIInputModule module = eventSystemObject.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions(); // 마우스 클릭, 이동, 확인 같은 기본 UI 입력을 연결한다
        return eventSystem;
    }

    // ---------------------------------------------------------------- 배경

    private static void BuildBackdrop(Transform canvas)
    {
        GameObject backdrop = CreateUiObject("Backdrop", canvas);
        Stretch(backdrop.GetComponent<RectTransform>());

        // 하늘: 위(어두운 보라) → 가운데(분홍빛) → 지평선(살구색)
        Sprite sky = SaveSprite("T_MenuSky", CreateSkyPixels(8, 512), 8, 512, TextureWrapMode.Clamp);
        GameObject skyObject = CreateImage("Sky", backdrop.transform, Color.white, sky, false);
        Stretch(skyObject.GetComponent<RectTransform>());

        // 해 번짐: 지평선 오른쪽 위에 은은하게. 선명한 원이 아니라 번진 빛이라 눈이 편하다.
        Sprite glow = SaveSprite("T_MenuGlow", CreateGlowPixels(256), 256, 256, TextureWrapMode.Clamp);
        GameObject glowObject = CreateImage("SunGlow", backdrop.transform, SunGlowColor, glow, false);
        RectTransform glowRect = glowObject.GetComponent<RectTransform>();
        glowRect.anchorMin = new Vector2(0.68f, 0.30f);
        glowRect.anchorMax = new Vector2(0.68f, 0.30f);
        glowRect.sizeDelta = new Vector2(1100f, 1100f);

        // 능선 3겹: 멀수록 옅고 작게, 가까울수록 짙고 크게 (공기 원근). 아래쪽에 붙이고 가로로 꽉 채운다.
        AddRidge(backdrop.transform, "RidgeFar", 11, 0.46f, FarRidgeColor, 0.05f);
        AddRidge(backdrop.transform, "RidgeMid", 23, 0.34f, MidRidgeColor, 0.02f);
        AddRidge(backdrop.transform, "RidgeNear", 37, 0.22f, NearRidgeColor, 0f);
    }

    private static void AddRidge(Transform parent, string name, int seed, float heightFraction, Color color, float bottomFraction)
    {
        Sprite ridge = SaveSprite("T_Menu" + name, CreateRidgePixels(1024, 256, seed), 1024, 256, TextureWrapMode.Clamp);
        GameObject ridgeObject = CreateImage(name, parent, color, ridge, false);
        RectTransform rect = ridgeObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, bottomFraction);
        rect.anchorMax = new Vector2(1f, bottomFraction + heightFraction);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // 세로 8칸 하늘 색 띠. 위아래로 3색을 부드럽게 이어 붙인다.
    private static Color[] CreateSkyPixels(int width, int height)
    {
        Color[] pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            float t = y / (float)(height - 1); // 0 = 맨 아래(지평선), 1 = 맨 위
            Color color = t < 0.5f
                ? Color.Lerp(SkyHorizon, SkyMiddle, Mathf.SmoothStep(0f, 1f, t / 0.5f))
                : Color.Lerp(SkyMiddle, SkyTop, Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 0.5f));
            for (int x = 0; x < width; x++)
            {
                pixels[y * width + x] = color;
            }
        }
        return pixels;
    }

    // 가운데가 밝고 가장자리로 갈수록 투명해지는 둥근 번짐
    private static Color[] CreateGlowPixels(int size)
    {
        Color[] pixels = new Color[size * size];
        float center = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - distance), 2.2f); // 제곱 이상으로 줄여서 가장자리가 부드럽게 사라진다
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        return pixels;
    }

    // 산 능선: 사인 곡선 여러 개를 겹쳐서 자연스러운 울퉁불퉁함을 만든다. 능선 아래는 꽉 채운다.
    // 흰색 + 투명도로만 만들고, 색은 Image.color로 입힌다 (색을 바꿔도 그림을 다시 만들지 않아도 됨).
    private static Color[] CreateRidgePixels(int width, int height, int seed)
    {
        Color[] pixels = new Color[width * height];
        System.Random random = new System.Random(seed);
        float phaseA = (float)random.NextDouble() * 6.28f;
        float phaseB = (float)random.NextDouble() * 6.28f;
        float phaseC = (float)random.NextDouble() * 6.28f;

        for (int x = 0; x < width; x++)
        {
            float u = x / (float)width;
            // 큰 산(낮은 주파수) + 중간 산 + 잔 울퉁불퉁. 양 끝이 같은 높이로 이어지게 주파수는 정수 배.
            float ridge = 0.55f
                + 0.18f * Mathf.Sin(u * 6.28f * 2f + phaseA)
                + 0.10f * Mathf.Sin(u * 6.28f * 5f + phaseB)
                + 0.04f * Mathf.Sin(u * 6.28f * 13f + phaseC);
            int top = Mathf.Clamp(Mathf.RoundToInt(ridge * height), 1, height - 1);
            for (int y = 0; y < height; y++)
            {
                // 능선 선 근처 2칸은 반투명으로 둬서 계단(깨짐)이 덜 보이게 한다
                float alpha = y < top - 1 ? 1f : (y < top + 1 ? 0.5f : 0f);
                pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        return pixels;
    }

    // PNG로 저장하고 Sprite로 가져온다. 작은 그림이라 압축 없이(선명하게) 둔다.
    private static Sprite SaveSprite(string name, Color[] pixels, int width, int height, TextureWrapMode wrapMode)
    {
        EditorAssetUtility.EnsureFolder(TextureFolder);
        string assetPath = TextureFolder + "/" + name + ".png";

        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.SetPixels(pixels);
        texture.Apply();
        byte[] png = texture.EncodeToPNG();
        Object.DestroyImmediate(texture);

        string fullPath = Path.Combine(Application.dataPath, assetPath.Substring("Assets/".Length));
        File.WriteAllBytes(fullPath, png);
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;        // 화면 UI라 크기가 변하지 않아 필요 없다
        importer.wrapMode = wrapMode;
        importer.filterMode = FilterMode.Bilinear;
        importer.alphaIsTransparency = true;
        importer.maxTextureSize = 1024;        // CLAUDE.md 용량 규칙: 최대 2048, 대부분 1024 이하
        importer.textureCompression = TextureImporterCompression.Compressed;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    // ---------------------------------------------------------------- 제목과 버튼

    // 글자 뒤를 살짝 어둡게 깔아서 밝은 노을 위에서도 글자가 읽히게 한다 (왼쪽 줄 전체 높이).
    private static void BuildColumnShade(Transform parent)
    {
        GameObject shade = CreateImage("ColumnShade", parent, ColumnShade, null, false);
        RectTransform rect = shade.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(ColumnLeftMargin * 2f + ColumnWidth - 100f, 0f);
    }

    private static Transform BuildColumn(Transform parent, out Button soloButton, out Button friendsButton,
        out Button optionsButton, out Button quitButton, out Text messageText)
    {
        GameObject column = CreateUiObject("Column", parent);
        RectTransform rect = column.GetComponent<RectTransform>();
        // 왼쪽 가운데에 붙인다. 화면이 넓어져도(21:9) 줄은 왼쪽에 그대로 있다.
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(ColumnLeftMargin, 0f);
        rect.sizeDelta = new Vector2(ColumnWidth, ColumnHeight);

        // 위에서부터 차례로 쌓는다. 칸 높이는 아래 LayoutElement로 정하고, 자리는 레이아웃이 계산한다.
        VerticalLayoutGroup layout = column.AddComponent<VerticalLayoutGroup>();
        layout.spacing = ButtonSpacing;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        // 글자는 길이가 다른 번역(영어는 길고 한자는 짧음)에도 칸을 넘지 않게 CreateText가 자동으로 줄여 맞춘다.
        Text title = CreateText("Title", column.transform, "menu.title", TitleFontSize, 40, TextAnchor.MiddleLeft, TextColor);
        SetHeight(title.gameObject, 150f);
        title.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(3f, -3f);

        Text subtitle = CreateText("Subtitle", column.transform, "menu.subtitle", SubtitleFontSize, 20, TextAnchor.MiddleLeft, SubTextColor);
        SetHeight(subtitle.gameObject, 56f);

        AddSpacer(column.transform, 44f);

        soloButton = CreateMenuButton("SoloButton", column.transform, "menu.solo", AccentButtonColor);
        friendsButton = CreateMenuButton("FriendsButton", column.transform, "menu.friends", ButtonColor);
        optionsButton = CreateMenuButton("OptionsButton", column.transform, "menu.options", ButtonColor);
        quitButton = CreateMenuButton("QuitButton", column.transform, "menu.quit", ButtonColor);

        AddSpacer(column.transform, 24f);

        // 안내·오류 글자: 키는 MainMenuController가 상황에 맞게 정해서 채운다 (그래서 LocalizedText를 붙이지 않는다)
        messageText = CreateText("Message", column.transform, null, MessageFontSize, 16, TextAnchor.UpperLeft, SubTextColor);
        SetHeight(messageText.gameObject, 120f);
        return column.transform;
    }

    private static Text BuildVersionText(Transform parent)
    {
        Text version = CreateText("Version", parent, null, VersionFontSize, 14, TextAnchor.LowerRight, SubTextColor);
        RectTransform rect = version.rectTransform;
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-40f, 28f);
        rect.sizeDelta = new Vector2(560f, 40f);
        version.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
        return version;
    }

    private static Button CreateMenuButton(string name, Transform parent, string labelKey, Color color)
    {
        GameObject buttonObject = CreateImage(name, parent, color, null, true);
        SetHeight(buttonObject, ButtonHeight);
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = buttonObject.GetComponent<Image>();

        // 누르거나 마우스를 올리면 색이 바뀐다. 기본 색(Normal)은 살짝 어둡게 두고, 올리면 원래 색으로 밝아진다.
        // 키보드·패드로 고른(Selected) 버튼도 같은 색이라 어디가 선택됐는지 보인다.
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.7f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        Text label = CreateText("Label", buttonObject.transform, labelKey, ButtonFontSize, 22, TextAnchor.MiddleCenter, TextColor);
        Stretch(label.rectTransform);
        // 글자가 버튼 테두리에 붙지 않게 양옆을 비운다
        label.rectTransform.offsetMin = new Vector2(20f, 0f);
        label.rectTransform.offsetMax = new Vector2(-20f, 0f);
        return button;
    }

    // ---------------------------------------------------------------- 도움 함수

    // minFontSize: 번역이 길어서 칸을 넘을 때 글자를 줄여도 되는 최솟값. 이보다 작아지면 줄을 바꾼다(Wrap)가 아니라 잘린다
    //   → 그래서 최솟값을 읽을 수 있는 크기로 정해 두고, 메시지처럼 긴 글은 칸 높이를 넉넉히 줬다.
    private static Text CreateText(string name, Transform parent, string labelKey, int fontSize, int minFontSize,
        TextAnchor alignment, Color color)
    {
        GameObject textObject = CreateUiObject(name, parent);
        Text text = textObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false; // 글자는 클릭을 받을 필요가 없다 (UI 검사 비용 절약)
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = minFontSize;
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

    private static GameObject CreateImage(string name, Transform parent, Color color, Sprite sprite, bool raycastTarget)
    {
        GameObject imageObject = CreateUiObject(name, parent);
        Image image = imageObject.AddComponent<Image>();
        image.color = color;
        image.sprite = sprite;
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

    // 세로로 쌓는 줄(VerticalLayoutGroup)에서 이 칸의 높이를 정한다
    private static void SetHeight(GameObject target, float height)
    {
        LayoutElement element = target.GetComponent<LayoutElement>();
        if (element == null)
        {
            element = target.AddComponent<LayoutElement>();
        }
        element.minHeight = height;
        element.preferredHeight = height;
    }

    private static void AddSpacer(Transform parent, float height)
    {
        GameObject spacer = CreateUiObject("Spacer", parent);
        SetHeight(spacer, height);
    }

    // ---------------------------------------------------------------- 빌드 설정

    // 메인화면을 빌드 설정 맨 앞(0번)에 둔다: 게임을 켜면 메인화면이 먼저 열린다.
    // 원정 맵(Expedition)이 이미 만들어져 있으면 목록에 같이 넣어 둔다 (메인화면 → 원정 맵 이동에 필요).
    private static void RegisterInBuildSettings()
    {
        System.Collections.Generic.List<EditorBuildSettingsScene> scenes =
            new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);

        scenes.RemoveAll(scene => scene.path == ScenePath);
        scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));

        bool hasExpedition = scenes.Exists(scene => scene.path == ExpeditionScenePath);
        if (!hasExpedition && File.Exists(ExpeditionScenePath))
        {
            scenes.Add(new EditorBuildSettingsScene(ExpeditionScenePath, true));
        }
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
