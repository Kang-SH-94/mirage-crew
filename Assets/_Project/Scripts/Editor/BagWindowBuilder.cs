// =============================================================================
// BagWindowBuilder.cs  (에디터 전용)
// 역할: 가방 창(Tab)을 "배낭을 열어 본 모습"으로 만든다. 가죽 덮개와 버클 끈, 천 몸통에 바늘땀 테두리,
//       왼쪽 내 대원 모습, 오른쪽 위 설명 쪽지, 아래 도구 주머니 9칸·보물 자루 6칸, 연료 막대와 버튼.
// 사용법: InventoryUiBuilder.Build()가 부른다. 시안: 프로젝트 파일 art-mock/bag-window/bag-v1-*.png (2026-12-13 사용자 승인,
//         설명 쪽지와 랜턴 칸을 잇던 노끈은 사용자 요청으로 뺐다).
//
// 화면 배치 (1920x1080 기준, 캔버스는 높이 기준이라 16:10에서는 가로 1728, 21:9에서는 2560이 된다):
//   가방 전체 1120x868, 화면 가운데에서 12 아래. 위쪽 목표 줄(HUD 0~62)과 떨어지고, 아래로 1080 안에 들어간다.
//   폭 1120은 16:10(1728)에서도 양옆 300 넘게 남는다. 창 안의 칸 자리(몸통 왼쪽 위 기준):
//     대원 그림 42,58 (290x360) | 손 칸 348,58 (96) | 설명 쪽지 476,58 (600x384)
//     도구 제목 44,470 / 도구 칸 44,506 (96칸 9개, 사이 14 → 끝 1020)
//     보물 제목 44,628 / 보물 칸 44,664 (6개 → 끝 690) | 연료 740,628 | 랜턴 버튼 740,700 (200) | 닫기 956,700 (120)
//   글자는 모두 번역표 키로 넣고, 긴 번역은 Best Fit(칸에 맞게 줄이기)로 칸 안에 맞춘다.
// =============================================================================
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class BagWindowBuilder
{
    // ---- 색 (해 질 녘 톤, 채도·대비 낮게: CLAUDE.md 11번 눈 피로) ----
    internal static readonly Color DimColor = new Color(0.08f, 0.05f, 0.06f, 0.52f);
    internal static readonly Color LeatherColor = new Color(0.37f, 0.23f, 0.18f, 1f);
    internal static readonly Color LeatherDark = new Color(0.29f, 0.18f, 0.15f, 1f);
    internal static readonly Color ClothColor = new Color(0.35f, 0.26f, 0.28f, 0.98f);
    internal static readonly Color StitchLight = new Color(0.94f, 0.84f, 0.74f, 0.30f);
    internal static readonly Color StitchFaint = new Color(0.94f, 0.84f, 0.74f, 0.18f);
    internal static readonly Color PocketColor = new Color(0.25f, 0.18f, 0.20f, 1f);
    internal static readonly Color SelectedColor = new Color(0.89f, 0.70f, 0.49f, 1f);
    internal static readonly Color HoverColor = new Color(1f, 0.92f, 0.82f, 0.08f);
    internal static readonly Color PaperColor = new Color(0.89f, 0.82f, 0.70f, 1f);
    internal static readonly Color PaperShadow = new Color(0.62f, 0.51f, 0.39f, 1f);
    internal static readonly Color InkColor = new Color(0.29f, 0.20f, 0.16f, 1f);
    internal static readonly Color InkSoft = new Color(0.48f, 0.36f, 0.28f, 1f);
    internal static readonly Color LabelPatch = new Color(0.85f, 0.76f, 0.63f, 1f);
    internal static readonly Color UseColor = new Color(0.66f, 0.40f, 0.30f, 1f);
    internal static readonly Color LanternButtonColor = new Color(0.55f, 0.35f, 0.27f, 1f);
    internal static readonly Color TextColor = new Color(0.94f, 0.88f, 0.80f, 1f);
    internal static readonly Color SubTextColor = new Color(0.80f, 0.73f, 0.65f, 1f);
    internal static readonly Color BadgeColor = new Color(0.90f, 0.82f, 0.70f, 0.90f);
    internal static readonly Color FuelTrackColor = new Color(0.23f, 0.16f, 0.18f, 1f);
    internal static readonly Color FuelColor = new Color(0.88f, 0.70f, 0.47f, 1f);

    // ---- 크기 ----
    private static readonly Vector2 BagSize = new Vector2(1120f, 868f);
    private const float BagCenterOffsetY = -12f;
    internal const float BodyTop = 78f;
    internal const float SlotSize = 96f;
    internal const float SlotGap = 14f;
    private const int LootSlotCount = 6;

    // 도구 주머니 순서 (예전 줄 목록과 같은 순서: 연료 → 회복 → 던지기 → 모닥불 → 심리전 도구). 가진 것만 이 순서로 앞 칸부터 들어간다
    private static readonly ItemKind[] ToolKinds =
    {
        ItemKind.LanternOil, ItemKind.OilCan, ItemKind.Bandage, ItemKind.Stone, ItemKind.WoodPiece,
        ItemKind.Flare, ItemKind.ForgedMarker, ItemKind.TruthPowder, ItemKind.PickpocketGloves,
    };

    // 단축키 (ItemUser가 읽는 키와 같게 둔다. 키를 바꾸면 여기도 같이 바꾼다). 키보드 글자라 번역하지 않는다.
    private static readonly ItemKind[] QuickKeyKinds =
    {
        ItemKind.LanternOil, ItemKind.Bandage, ItemKind.Flare, ItemKind.ForgedMarker, ItemKind.TruthPowder,
    };
    private static readonly string[] QuickKeyLabels = { "F", "H", "G", "T", "V" };

    private static Font font;

    /// <summary>도움 함수(MakeText 등)가 쓰는 글꼴을 읽어 둔다. 다른 창 만들기 도구(ShopWindowBuilder)가 도움 함수를 쓰기 전에 부른다.</summary>
    internal static void PrepareFont()
    {
        font = HudStyle.LoadFont();
    }

    public static void Build(Transform hud, PlayerInventory inventory, ItemUser itemUser, LanternFuel fuel)
    {
        PrepareFont();

        // ---- 창 전용 Canvas (옵션 메뉴 정렬 50보다 아래, 클릭 감지 있음) ----
        GameObject root = new GameObject("InventoryWindow", typeof(RectTransform));
        root.transform.SetParent(hud, false);
        Stretch(root.GetComponent<RectTransform>());
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 40;
        root.AddComponent<GraphicRaycaster>();
        InventoryWindow window = root.AddComponent<InventoryWindow>();

        // 화면 전체를 어둡게 덮는 판. 창 뒤 게임 화면을 눌러도 아무 일이 없게 막는다.
        GameObject panel = MakeImage("Panel", root.transform, null, DimColor, true);
        Stretch(panel.GetComponent<RectTransform>());

        GameObject bag = new GameObject("Bag", typeof(RectTransform));
        bag.transform.SetParent(panel.transform, false);
        RectTransform bagRect = bag.GetComponent<RectTransform>();
        bagRect.sizeDelta = BagSize;
        bagRect.anchoredPosition = new Vector2(0f, BagCenterOffsetY);

        // ---- 몸통 (천) : 가죽 테두리 → 천 → 올 무늬 → 바늘땀 ----
        GameObject bodyEdge = MakeSliced("BodyEdge", bag.transform, HudSprites.BagPanel, LeatherDark, false);
        Place(bodyEdge, -9f, BodyTop - 9f, BagSize.x + 18f, BagSize.y - BodyTop + 18f);
        GameObject body = MakeSliced("Body", bag.transform, HudSprites.BagPanel, ClothColor, true);
        Place(body, 0f, BodyTop, BagSize.x, BagSize.y - BodyTop);
        GameObject weave = MakeImage("Weave", body.transform, HudSprites.BagWeave, new Color(1f, 1f, 1f, 0.035f), false);
        weave.GetComponent<Image>().type = Image.Type.Tiled; // 천 올 무늬를 늘리지 않고 반복해서 깐다
        Inset(weave, 10f);
        GameObject bodyStitch = MakeStitch("Stitch", body.transform, StitchLight);
        Inset(bodyStitch, 14f);
        Transform b = body.transform; // 아래 칸들은 모두 몸통 왼쪽 위 기준 자리

        // ---- 내 대원 모습 ----
        BagCharacterPreview preview = BuildPortrait(b);
        Text rotateHint = MakeLabel("RotateHint", b, "inventory.rotateHint", 19, SubTextColor, TextAnchor.MiddleCenter);
        Place(rotateHint.gameObject, 42f, 424f, 290f, 28f);

        // ---- 손 칸 (랜턴) ----
        // 손 칸도 눌러서 랜턴 설명을 볼 수 있다 (2026-12-13 테스트 지적: "인벤토리에서 랜턴의 정보는 볼 수가 없네")
        GameObject hand = MakePocket("HandSlot", b, true, out Image handIcon);
        Button handButton = hand.AddComponent<Button>();
        handButton.transition = Selectable.Transition.None; // 눌렀을 때 색 대신 금빛 테두리로 "골랐음"을 보인다
        GameObject handSelected = MakeSliced("Selected", hand.transform, HudSprites.PanelFrame, SelectedColor, false);
        RectTransform handSelectedRect = handSelected.GetComponent<RectTransform>();
        Stretch(handSelectedRect);
        handSelectedRect.offsetMin = new Vector2(-4f, -4f);
        handSelectedRect.offsetMax = new Vector2(4f, 4f);
        handSelected.GetComponent<Image>().pixelsPerUnitMultiplier = 0.4f;
        handSelected.GetComponent<Image>().enabled = false;
        Place(hand, 348f, 58f, SlotSize, SlotSize);
        handIcon.sprite = HudSprites.Get(HudSprites.BagLantern);
        Text handLabel = MakeText("HandLabel", b, 17, SubTextColor, TextAnchor.MiddleCenter, 12);
        Place(handLabel.gameObject, 336f, 160f, 120f, 26f);

        // ---- 설명 쪽지 ----
        BuildDetailTag(b, window);

        // ---- 도구 주머니 ----
        Text toolsTitle = MakeLabel("ToolsTitle", b, "inventory.tools", 24, TextColor, TextAnchor.MiddleLeft);
        Place(toolsTitle.gameObject, 44f, 470f, 200f, 32f);
        Text toolsHint = MakeLabel("ToolsHint", b, "inventory.toolsHint", 19, SubTextColor, TextAnchor.MiddleLeft);
        Place(toolsHint.gameObject, 250f, 472f, 770f, 30f);
        BagItemSlot[] toolSlots = new BagItemSlot[ToolKinds.Length];
        for (int i = 0; i < ToolKinds.Length; i++)
        {
            toolSlots[i] = MakeItemSlot("Tool_" + i, b);
            Place(toolSlots[i].gameObject, 44f + i * (SlotSize + SlotGap), 506f, SlotSize, SlotSize);
        }

        // ---- 보물 자루 ----
        Text lootTitle = MakeLabel("LootTitle", b, "inventory.lootSack", 24, TextColor, TextAnchor.MiddleLeft);
        Place(lootTitle.gameObject, 44f, 628f, 200f, 32f);
        Text lootSummary = MakeText("LootSummary", b, 19, SubTextColor, TextAnchor.MiddleLeft, 12);
        Place(lootSummary.gameObject, 250f, 630f, 440f, 30f);
        BagItemSlot[] lootSlots = new BagItemSlot[LootSlotCount];
        for (int i = 0; i < LootSlotCount; i++)
        {
            lootSlots[i] = MakeItemSlot("Loot_" + i, b);
            Place(lootSlots[i].gameObject, 44f + i * (SlotSize + SlotGap), 664f, SlotSize, SlotSize);
        }

        // ---- 연료 막대 ----
        Text fuelText = MakeText("FuelText", b, 22, TextColor, TextAnchor.MiddleLeft, 14);
        Place(fuelText.gameObject, 740f, 626f, 336f, 30f);
        GameObject fuelTrack = MakeSliced("FuelTrack", b, HudSprites.Bar, FuelTrackColor, false);
        Place(fuelTrack, 740f, 662f, 336f, 22f);
        GameObject fuelFill = MakeSliced("FuelFill", fuelTrack.transform, HudSprites.Bar, FuelColor, false);
        RectTransform fuelFillRect = fuelFill.GetComponent<RectTransform>();
        fuelFillRect.anchorMin = Vector2.zero;
        fuelFillRect.anchorMax = Vector2.one; // 오른쪽 끝(anchorMax.x)은 InventoryWindow가 연료에 맞춰 바꾼다
        fuelFillRect.offsetMin = new Vector2(2f, 2f);
        fuelFillRect.offsetMax = new Vector2(-2f, -2f);

        // ---- 버튼: 랜턴 들기·넣기 (랜턴 키, 기본 R), 닫기 (Tab) ----
        Button lanternButton = MakeButton("LanternToggle", b, LanternButtonColor, TextColor, out Text lanternText);
        Place(lanternButton.gameObject, 740f, 700f, 200f, 58f);
        lanternText.fontSize = 23;
        Button closeButton = MakeButton("Close", b, LeatherDark, TextColor, out Text closeText);
        Place(closeButton.gameObject, 956f, 700f, 120f, 58f);
        AttachKey(closeText, "inventory.close");
        RectTransform closeTextRect = closeText.rectTransform;
        closeTextRect.offsetMin = new Vector2(4f, 16f); // 위쪽에 "닫기", 아래쪽 작은 "Tab"
        Text tabHint = MakeText("TabHint", closeButton.transform, 15, SubTextColor, TextAnchor.MiddleCenter, 10);
        tabHint.text = "Tab"; // 키보드 글자라 번역하지 않는다
        RectTransform tabRect = tabHint.rectTransform;
        tabRect.anchorMin = new Vector2(0f, 0f);
        tabRect.anchorMax = new Vector2(1f, 0f);
        tabRect.pivot = new Vector2(0.5f, 0f);
        tabRect.anchoredPosition = new Vector2(0f, 4f);
        tabRect.sizeDelta = new Vector2(0f, 18f);

        // ---- 덮개 (가죽) + 버클 끈 + 이름표: 몸통보다 나중에 만들어 위에 그린다 ----
        GameObject flap = MakeSliced("Flap", bag.transform, HudSprites.BagPanel, LeatherColor, false);
        Place(flap, 40f, 0f, BagSize.x - 80f, 96f);
        GameObject flapStitch = MakeStitch("Stitch", flap.transform, StitchLight);
        Inset(flapStitch, 10f);
        MakeStrap(bag.transform, "LeftStrap", 250f);
        MakeStrap(bag.transform, "RightStrap", BagSize.x - 250f - 46f);
        GameObject patch = MakeSliced("TitlePatch", bag.transform, HudSprites.Panel, LabelPatch, false);
        Place(patch, (BagSize.x - 240f) * 0.5f, 16f, 240f, 62f);
        GameObject patchStitch = MakeStitch("Stitch", patch.transform, new Color(0.35f, 0.24f, 0.16f, 0.35f));
        Inset(patchStitch, 4f);
        Text title = MakeLabel("Title", patch.transform, "inventory.title", 40, InkColor, TextAnchor.MiddleCenter);
        Stretch(title.rectTransform);

        // ---- 연결 ----
        EditorAssetUtility.SetReference(window, "panelRoot", panel);
        EditorAssetUtility.SetReference(window, "inventory", inventory);
        EditorAssetUtility.SetReference(window, "itemUser", itemUser);
        EditorAssetUtility.SetReference(window, "lanternFuel", fuel);
        EditorAssetUtility.SetReference(window, "health", itemUser.GetComponent<PlayerHealth>());
        EditorAssetUtility.SetReferenceArray(window, "toolSlots", toolSlots);
        EditorAssetUtility.SetReferenceArray(window, "lootSlots", lootSlots);
        EditorAssetUtility.SetReference(window, "lootSummaryText", lootSummary);
        EditorAssetUtility.SetReference(window, "handIcon", handIcon);
        EditorAssetUtility.SetReference(window, "handButton", handButton);
        EditorAssetUtility.SetReference(window, "handSelectedFrame", handSelected.GetComponent<Image>());
        EditorAssetUtility.SetReference(window, "handLabel", handLabel);
        EditorAssetUtility.SetReference(window, "lanternToggleButton", lanternButton);
        EditorAssetUtility.SetReference(window, "lanternToggleText", lanternText);
        EditorAssetUtility.SetReference(window, "fuelText", fuelText);
        EditorAssetUtility.SetReference(window, "fuelFill", fuelFillRect);
        EditorAssetUtility.SetReference(window, "characterPreview", preview);
        EditorAssetUtility.SetReference(window, "closeButton", closeButton);

        // enum·글자 배열은 SerializedProperty로 채운다 (SetReference는 오브젝트 연결 전용)
        SerializedObject serialized = new SerializedObject(window);
        SetEnumArray(serialized.FindProperty("toolKinds"), ToolKinds);
        SetEnumArray(serialized.FindProperty("quickKeyKinds"), QuickKeyKinds);
        SerializedProperty labels = serialized.FindProperty("quickKeyLabels");
        labels.arraySize = QuickKeyLabels.Length;
        for (int i = 0; i < QuickKeyLabels.Length; i++)
        {
            labels.GetArrayElementAtIndex(i).stringValue = QuickKeyLabels[i];
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();

        panel.SetActive(false);
    }

    // ---------------------------------------------------------------- 큰 부분

    // 대원 그림 칸: 어두운 바탕 + 위쪽 그늘 + 발밑 그림자 + 카메라 그림(RawImage) + 바늘땀
    private static BagCharacterPreview BuildPortrait(Transform parent)
    {
        GameObject frame = MakeSliced("Portrait", parent, HudSprites.Panel, LeatherDark, false);
        Place(frame, 42f, 58f, 290f, 360f);
        GameObject back = MakeSliced("Back", frame.transform, HudSprites.Panel, new Color(0.23f, 0.16f, 0.18f, 1f), false);
        Inset(back, 4f);
        GameObject shade = MakeSliced("Shade", back.transform, HudSprites.BagSlotShade, Color.white, false);
        Stretch(shade.GetComponent<RectTransform>());

        // 발밑 그림자: 대원이 바닥에 서 있게 보이도록 (CLAUDE.md 11번: 땅에 닿는 곳에 그림자)
        // 자리는 BagPreviewStageBuilder 카메라 구도에서 발바닥이 오는 높이 (그림 칸 아래에서 약 10% = 37)
        GameObject footShadow = MakeImage("FootShadow", back.transform, HudSprites.BagFootShadow, Color.white, false);
        RectTransform footRect = footShadow.GetComponent<RectTransform>();
        footRect.anchorMin = new Vector2(0.5f, 0f);
        footRect.anchorMax = new Vector2(0.5f, 0f);
        footRect.pivot = new Vector2(0.5f, 0.5f);
        footRect.anchoredPosition = new Vector2(0f, 37f);
        footRect.sizeDelta = new Vector2(170f, 40f);

        GameObject picture = new GameObject("CharacterPicture", typeof(RectTransform));
        picture.transform.SetParent(back.transform, false);
        Stretch(picture.GetComponent<RectTransform>());
        RawImage raw = picture.AddComponent<RawImage>();
        raw.raycastTarget = true; // 끌어서 돌리기를 받는다
        raw.enabled = false;      // 카메라 그림이 생기기 전에는 숨긴다 (흰 네모가 보이지 않게)

        GameObject stitch = MakeStitch("Stitch", frame.transform, StitchFaint);
        Inset(stitch, 8f);

        BagPreviewStageBuilder.Result stage = BagPreviewStageBuilder.Build();
        BagCharacterPreview preview = picture.AddComponent<BagCharacterPreview>();
        EditorAssetUtility.SetReference(preview, "previewCamera", stage.camera);
        EditorAssetUtility.SetReference(preview, "turntable", stage.turntable);
        EditorAssetUtility.SetReference(preview, "appearance", stage.appearance);
        return preview;
    }

    // 설명 쪽지: 종이 꼬리표 (살짝 기울임). 큰 그림, 이름, 가진 수, 단축키 줄, 설명, [사용] 또는 "어디서 쓰는지" 한 줄.
    // 시안에 있던 노끈(쪽지 왼쪽 위 ↔ 랜턴 칸)은 둘이 이어진 것처럼 보여서 뺐다 (2026-12-13 사용자 요청).
    private static void BuildDetailTag(Transform parent, InventoryWindow window)
    {
        GameObject tagShadow = MakeSliced("DetailTagShadow", parent, HudSprites.Panel, PaperShadow, false);
        Place(tagShadow, 476f, 64f, 600f, 384f);
        tagShadow.transform.localRotation = Quaternion.Euler(0f, 0f, -0.6f);
        GameObject tag = MakeSliced("DetailTag", parent, HudSprites.Panel, PaperColor, false);
        Place(tag, 476f, 58f, 600f, 384f);
        tag.transform.localRotation = Quaternion.Euler(0f, 0f, -0.6f); // 손으로 단 꼬리표처럼 아주 조금 기울인다
        Transform t = tag.transform;

        GameObject iconBack = MakeSliced("IconBack", t, HudSprites.Panel, new Color(0.35f, 0.24f, 0.20f, 0.12f), false);
        Place(iconBack, 44f, 34f, 132f, 132f);
        GameObject iconObject = MakeImage("Icon", iconBack.transform, null, Color.white, false);
        Inset(iconObject, 14f);

        Text nameText = MakeText("Name", t, 44, InkColor, TextAnchor.MiddleLeft, 24);
        Place(nameText.gameObject, 200f, 34f, 370f, 58f);
        Text countText = MakeText("Count", t, 26, InkSoft, TextAnchor.MiddleLeft, 16);
        Place(countText.gameObject, 202f, 96f, 368f, 34f);

        // 단축키 줄: [H] 바로 쓰기
        GameObject keyRow = new GameObject("KeyRow", typeof(RectTransform));
        keyRow.transform.SetParent(t, false);
        Place(keyRow, 202f, 134f, 368f, 30f);
        GameObject keyChip = MakeSliced("KeyChip", keyRow.transform, HudSprites.Panel, InkColor, false);
        Place(keyChip, 0f, 1f, 30f, 28f);
        Text keyText = MakeText("Key", keyChip.transform, 19, PaperColor, TextAnchor.MiddleCenter, 12);
        Stretch(keyText.rectTransform);
        Text keyLabel = MakeLabel("QuickUse", keyRow.transform, "inventory.quickUse", 21, InkSoft, TextAnchor.MiddleLeft);
        Place(keyLabel.gameObject, 40f, 0f, 320f, 30f);

        GameObject rule = MakeImage("Rule", t, null, new Color(0.35f, 0.24f, 0.16f, 0.25f), false);
        Place(rule, 40f, 180f, 520f, 2f);

        Text description = MakeText("Description", t, 26, InkColor, TextAnchor.UpperLeft, 16);
        Place(description.gameObject, 44f, 194f, 516f, 100f);

        Text note = MakeText("Note", t, 21, InkSoft, TextAnchor.MiddleLeft, 14);
        Place(note.gameObject, 44f, 310f, 516f, 50f);

        Button use = MakeButton("Use", t, UseColor, new Color(0.97f, 0.93f, 0.86f, 1f), out Text useText);
        Place(use.gameObject, 600f - 34f - 200f, 296f, 200f, 62f);
        AttachKey(useText, "inventory.use");

        EditorAssetUtility.SetReference(window, "detailIcon", iconObject.GetComponent<Image>());
        EditorAssetUtility.SetReference(window, "detailName", nameText);
        EditorAssetUtility.SetReference(window, "detailCount", countText);
        EditorAssetUtility.SetReference(window, "detailKeyRow", keyRow);
        EditorAssetUtility.SetReference(window, "detailKeyText", keyText);
        EditorAssetUtility.SetReference(window, "detailDescription", description);
        EditorAssetUtility.SetReference(window, "detailNote", note);
        EditorAssetUtility.SetReference(window, "detailUseButton", use);
    }

    // ---------------------------------------------------------------- 칸

    // 바느질한 주머니 칸의 겉모습 (바탕 + 위쪽 그늘 + 바늘땀 + 그림 자리). 클릭을 받을지는 raycast로 정한다.
    internal static GameObject MakePocket(string name, Transform parent, bool raycast, out Image icon)
    {
        GameObject root = MakeSliced(name, parent, HudSprites.Panel, PocketColor, raycast);
        GameObject shade = MakeSliced("Shade", root.transform, HudSprites.BagSlotShade, Color.white, false);
        Stretch(shade.GetComponent<RectTransform>());
        GameObject stitch = MakeStitch("Stitch", root.transform, StitchFaint);
        Inset(stitch, 5f);
        GameObject iconObject = MakeImage("Icon", root.transform, null, Color.white, false);
        Inset(iconObject, 14f);
        icon = iconObject.GetComponent<Image>();
        return root;
    }

    // withPriceTag: 칸 아래에 종이 값 꼬리표를 단다 (보급 상자·저울지기 창). 가방 창은 false.
    internal static BagItemSlot MakeItemSlot(string name, Transform parent, bool withPriceTag = false)
    {
        GameObject root = MakePocket(name, parent, true, out Image icon);

        GameObject hover = MakeSliced("Hover", root.transform, HudSprites.Panel, HoverColor, false);
        Stretch(hover.GetComponent<RectTransform>());

        // 고른 칸: 금빛 테두리 (번쩍이지 않는 고정 색, 눈 피로 금지)
        GameObject selected = MakeSliced("Selected", root.transform, HudSprites.PanelFrame, SelectedColor, false);
        RectTransform selectedRect = selected.GetComponent<RectTransform>();
        Stretch(selectedRect);
        selectedRect.offsetMin = new Vector2(-4f, -4f);
        selectedRect.offsetMax = new Vector2(4f, 4f);
        selected.GetComponent<Image>().pixelsPerUnitMultiplier = 0.4f; // 얇은 테두리 그림을 두껍게 (약 4픽셀)

        Text count = MakeText("Count", root.transform, 21, TextColor, TextAnchor.LowerRight, 12);
        RectTransform countRect = count.rectTransform;
        Stretch(countRect);
        countRect.offsetMin = new Vector2(6f, 3f);
        countRect.offsetMax = new Vector2(-7f, -6f);
        Shadow countShadow = count.gameObject.AddComponent<Shadow>();
        countShadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
        countShadow.effectDistance = new Vector2(1.5f, -1.5f);

        GameObject badge = MakeSliced("KeyBadge", root.transform, HudSprites.Panel, BadgeColor, false);
        Place(badge, 6f, 5f, 22f, 21f);
        Text badgeText = MakeText("Key", badge.transform, 15, InkColor, TextAnchor.MiddleCenter, 10);
        Stretch(badgeText.rectTransform);
        badge.SetActive(false); // 칸에 든 도구에 따라 InventoryWindow가 키 글자를 넣고 켠다

        BagItemSlot slot = root.AddComponent<BagItemSlot>();
        if (withPriceTag)
        {
            // 칸 아래 가장자리에 반쯤 걸친 종이 꼬리표 (시안 supply-v2 / sell-window-v1). 칸 밖으로 12 내려온다.
            GameObject tag = MakeSliced("PriceTag", root.transform, HudSprites.Panel, PaperColor, false);
            Place(tag, 6f, SlotSize - 14f, SlotSize - 12f, 26f);
            Text tagText = MakeText("Price", tag.transform, 17, InkColor, TextAnchor.MiddleCenter, 11);
            Stretch(tagText.rectTransform);
            tagText.rectTransform.offsetMin = new Vector2(3f, 0f);
            tagText.rectTransform.offsetMax = new Vector2(-3f, 0f);
            tag.SetActive(false); // 창이 값을 넣으면서 켠다
            EditorAssetUtility.SetReference(slot, "priceTag", tag);
            EditorAssetUtility.SetReference(slot, "priceText", tagText);
        }
        EditorAssetUtility.SetReference(slot, "iconImage", icon);
        EditorAssetUtility.SetReference(slot, "countText", count);
        EditorAssetUtility.SetReference(slot, "keyBadge", badge);
        EditorAssetUtility.SetReference(slot, "keyText", badgeText);
        EditorAssetUtility.SetReference(slot, "selectedFrame", selected.GetComponent<Image>());
        EditorAssetUtility.SetReference(slot, "hoverGlow", hover.GetComponent<Image>());
        return slot;
    }

    // 덮개에서 몸통으로 내려오는 가죽 끈 + 놋쇠 버클 (배낭 덮개를 여는 느낌)
    internal static void MakeStrap(Transform bag, string name, float x)
    {
        GameObject strap = MakeSliced(name, bag, HudSprites.Panel, LeatherDark, false);
        Place(strap, x, 56f, 46f, 70f);
        GameObject stitch = MakeStitch("Stitch", strap.transform, StitchFaint);
        Inset(stitch, 4f);
        GameObject buckle = MakeImage("Buckle", strap.transform, HudSprites.BagBuckle, Color.white, false);
        Place(buckle, 2f, 26f, 42f, 36f);
    }

    // ---------------------------------------------------------------- 도움 함수

    // 부모의 왼쪽 위를 (0,0)으로, 아래로 갈수록 y가 커지는 자리 (시안 그림의 좌표를 그대로 옮겨 쓰려고)
    internal static void Place(GameObject target, float x, float y, float width, float height)
    {
        RectTransform rect = target.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    internal static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    internal static void Inset(GameObject target, float inset)
    {
        RectTransform rect = target.GetComponent<RectTransform>();
        Stretch(rect);
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    internal static GameObject MakeImage(string name, Transform parent, string spriteName, Color color, bool raycast)
    {
        GameObject imageObject = new GameObject(name, typeof(RectTransform));
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.AddComponent<Image>();
        if (spriteName != null)
        {
            image.sprite = HudSprites.Get(spriteName);
        }
        image.color = color;
        image.raycastTarget = raycast; // 클릭을 받지 않는 그림은 꺼야 UI 검사 비용이 줄어든다
        return imageObject;
    }

    internal static GameObject MakeSliced(string name, Transform parent, string spriteName, Color color, bool raycast)
    {
        GameObject imageObject = MakeImage(name, parent, spriteName, color, raycast);
        imageObject.GetComponent<Image>().type = Image.Type.Sliced; // 늘려도 둥근 모서리가 찌그러지지 않게
        return imageObject;
    }

    // 바늘땀 테두리: 점선 그림을 Tiled로 깔아서, 칸 크기가 달라도 땀 간격이 같다
    internal static GameObject MakeStitch(string name, Transform parent, Color color)
    {
        GameObject stitch = MakeImage(name, parent, HudSprites.BagStitch, color, false);
        stitch.GetComponent<Image>().type = Image.Type.Tiled;
        stitch.GetComponent<Image>().fillCenter = false;
        return stitch;
    }

    internal static Button MakeButton(string name, Transform parent, Color color, Color textColor, out Text label)
    {
        GameObject buttonObject = MakeSliced(name, parent, HudSprites.Panel, color, true);
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = buttonObject.GetComponent<Image>();
        ColorBlock colors = button.colors;
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.55f); // 못 쓸 때는 흐리게 (번쩍이지 않게 부드럽게)
        button.colors = colors;
        label = MakeText("Label", buttonObject.transform, 26, textColor, TextAnchor.MiddleCenter, 14);
        Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(8f, 0f);
        label.rectTransform.offsetMax = new Vector2(-8f, 0f);
        return button;
    }

    // 번역표 키를 붙인 글자 (언어가 바뀌면 LocalizedText가 따라 바꾼다)
    internal static Text MakeLabel(string name, Transform parent, string key, int fontSize, Color color, TextAnchor alignment)
    {
        Text text = MakeText(name, parent, fontSize, color, alignment, Mathf.Max(10, fontSize - 10));
        AttachKey(text, key);
        return text;
    }

    // 코드가 채우는 글자. 긴 번역도 칸을 넘지 않게 Best Fit(칸에 맞게 글자 줄이기)를 켠다.
    internal static Text MakeText(string name, Transform parent, int fontSize, Color color, TextAnchor alignment, int minSize)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);
        Text text = textObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = minSize;
        text.resizeTextMaxSize = fontSize;
        return text;
    }

    internal static void AttachKey(Text text, string key)
    {
        LocalizedText localized = text.gameObject.AddComponent<LocalizedText>();
        SerializedObject serialized = new SerializedObject(localized);
        serialized.FindProperty("key").stringValue = key;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        text.text = Localization.Get(key); // 씬 화면에서도 보이게 지금 언어로 미리 채워 둔다
    }

    internal static void SetEnumArray(SerializedProperty property, ItemKind[] values)
    {
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            // enumValueIndex는 "몇 번째 이름"이라 번호를 건너뛰는 enum에서 어긋날 수 있다. intValue로 실제 번호를 넣는다.
            property.GetArrayElementAtIndex(i).intValue = (int)values[i];
        }
    }
}
