// =============================================================================
// InventoryUiBuilder.cs  (에디터 전용)
// 역할: 가방 기능을 맵에 붙인다. 플레이어에 가방·랜턴 연료·아이템 사용 스크립트를 붙이고,
//       화면(HUD)에 왼쪽 아래 가방 요약, 아래쪽 안내 한 줄, 가방 창(Tab), 보급 상자 구매 창을 만든다.
// 사용법: CampActivityBuilder.Build()가 부른다. 원정 맵 빌더에서 직접 부르지 않는다.
//
// 화면 배치(1920x1080 기준, 겹치지 않게 정한 자리):
//   - 왼쪽 아래: 가방 카드 (x 30, y 30, 크기 400x246)
//   - 아래 가운데: 안내 한 줄 (y 320). E 안내(y 190), 상자 금액(y 250)보다 위
//   - 가운데: 창 (가방 창 1000x600, 구매 창 900x470). 열려 있는 동안 뒤 화면을 어둡게 덮는다
// 창은 따로 Canvas를 두고 GraphicRaycaster(클릭 감지)를 붙인다. HUD 자체에는 클릭 감지가 없어서 가볍다.
// =============================================================================
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public static class InventoryUiBuilder
{
    // 눈이 편한 따뜻한 어두운 색 (옵션 메뉴와 같은 계열)
    private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.45f);
    private static readonly Color WindowColor = new Color(0.16f, 0.12f, 0.10f, 0.94f);
    private static readonly Color RowColor = new Color(1f, 1f, 1f, 0.05f);
    private static readonly Color ButtonColor = new Color(0.32f, 0.27f, 0.23f, 1f);
    private static readonly Color AccentButtonColor = new Color(0.55f, 0.36f, 0.26f, 1f);
    private static readonly Color TextColor = new Color(0.94f, 0.90f, 0.84f, 1f);
    private static readonly Color SubTextColor = new Color(0.80f, 0.74f, 0.66f, 1f);

    // 파는 물건 (가방 창은 도구 전부, 구매 창은 값이 있는 것만)
    private static readonly ItemKind[] BagKinds =
    {
        ItemKind.LanternOil, ItemKind.OilCan, ItemKind.Bandage, ItemKind.Stone, ItemKind.WoodPiece,
        ItemKind.Flare, ItemKind.ForgedMarker, ItemKind.TruthPowder, ItemKind.PickpocketGloves,
        ItemKind.RelicMask, ItemKind.RelicStarDisc, // 작은 유물: [사용] = 야영지에서 꺼내 바친다
    };
    private static readonly ItemKind[] SoldKinds =
    {
        ItemKind.LanternOil, ItemKind.OilCan, ItemKind.Bandage, ItemKind.Stone,
        ItemKind.Flare, ItemKind.ForgedMarker, ItemKind.TruthPowder, ItemKind.PickpocketGloves,
    };

    private static Font font;

    public struct Result
    {
        public SupplyBoxMenu supplyMenu;
        public PlayerInventory inventory;
        public CampMapWindow campMap; // 야영지 지도 탁자를 누르면 펼쳐지는 지도 창
    }

    public static Result Build(GameObject player, Transform hud, RewardAuthority rewards)
    {
        font = HudStyle.LoadFont();
        EnsureEventSystem();

        // ---- 플레이어에 붙이는 것 ----
        PlayerInventory inventory = player.AddComponent<PlayerInventory>();
        EditorAssetUtility.SetReference(inventory, "rewards", rewards);

        LanternFuel fuel = player.AddComponent<LanternFuel>();
        EditorAssetUtility.SetReference(fuel, "lantern", player.GetComponentInChildren<CrewLantern>(true));

        ItemUser itemUser = player.AddComponent<ItemUser>();
        EditorAssetUtility.SetReference(itemUser, "inventory", inventory);
        EditorAssetUtility.SetReference(itemUser, "lanternFuel", fuel);
        EditorAssetUtility.SetReference(itemUser, "health", player.GetComponent<PlayerHealth>());
        EditorAssetUtility.SetReference(itemUser, "rewards", rewards);

        InventoryDebugTools debugTools = player.AddComponent<InventoryDebugTools>();
        EditorAssetUtility.SetReference(debugTools, "inventory", inventory);

        // ---- 화면: 요약과 안내 ----
        BuildStrip(hud, inventory, fuel);
        BuildNotice(hud, inventory);
        BuildPickupCard(hud, inventory);

        // ---- 창 ----
        BuildInventoryWindow(hud, inventory, itemUser, fuel);
        SupplyBoxMenu supplyMenu = BuildSupplyMenu(hud, inventory, rewards, player.GetComponent<PlayerWallet>());

        CampMapWindow campMap = BuildCampMapWindow(hud);

        return new Result { supplyMenu = supplyMenu, inventory = inventory, campMap = campMap };
    }

    // ---------------------------------------------------------------- 요약과 안내

    // 왼쪽 아래 "가방 카드": 둥근 판 안에 줄마다 그림+글자, 그 아래 연료 막대와 키 안내.
    private static void BuildStrip(Transform hud, PlayerInventory inventory, LanternFuel fuel)
    {
        RectTransform card = HudStyle.MakePanel("InventoryCard", hud);
        card.anchorMin = Vector2.zero;
        card.anchorMax = Vector2.zero;
        card.pivot = Vector2.zero;
        card.anchoredPosition = new Vector2(30f, 30f);
        card.sizeDelta = new Vector2(400f, 246f);

        // 줄 네 개 (기름, 돌, 나무, 보물). 줄 높이 36, 위에서부터 쌓는다.
        string[] icons = { HudSprites.Drop, HudSprites.Stone, HudSprites.Wood, HudSprites.Gem };
        Text[] rows = new Text[icons.Length];
        for (int i = 0; i < icons.Length; i++)
        {
            float y = -14f - i * 36f;
            HudStyle.MakeIcon("Icon" + i, card, icons[i], new Vector2(16f, y - 2f), 32f);
            rows[i] = MakeText("Row" + i, card, new Vector2(0f, 1f), new Vector2(58f, y), new Vector2(326f, 36f), 24,
                TextAnchor.MiddleLeft, TextColor, new Vector2(0f, 1f), true);
            rows[i].horizontalOverflow = HorizontalWrapMode.Overflow; // 긴 번역도 줄바꿈 없이 한 줄로 (칸을 넘으면 작게)
            rows[i].resizeTextForBestFit = true;
            rows[i].resizeTextMinSize = 14;
            rows[i].resizeTextMaxSize = 24;
        }

        // 연료 막대: 불꽃 그림 + 둥근 홈 + 채움 + 퍼센트 글자
        float fuelY = -14f - icons.Length * 36f - 8f;
        HudStyle.MakeIcon("FuelIcon", card, HudSprites.Flame, new Vector2(16f, fuelY - 2f), 32f);
        GameObject track = MakeImage("FuelTrack", card, new Color(0.06f, 0.05f, 0.04f, 0.75f), false);
        Image trackImage = track.GetComponent<Image>();
        trackImage.sprite = HudSprites.Get(HudSprites.Bar);
        trackImage.type = Image.Type.Sliced;
        RectTransform trackRect = track.GetComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0f, 1f);
        trackRect.anchorMax = new Vector2(0f, 1f);
        trackRect.pivot = new Vector2(0f, 1f);
        trackRect.anchoredPosition = new Vector2(58f, fuelY - 4f);
        trackRect.sizeDelta = new Vector2(326f, 26f);

        GameObject fillObject = MakeImage("FuelFill", track.transform, new Color(0.92f, 0.72f, 0.42f), false);
        Image fillImage = fillObject.GetComponent<Image>();
        fillImage.sprite = HudSprites.Get(HudSprites.Bar);
        fillImage.type = Image.Type.Sliced;
        RectTransform fillRect = fillObject.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one; // 오른쪽 끝(anchorMax.x)은 InventoryStripView가 연료에 맞춰 바꾼다
        fillRect.offsetMin = new Vector2(1f, 1f);
        fillRect.offsetMax = new Vector2(-1f, -1f);

        Text fuelText = MakeText("FuelText", track.transform, Vector2.zero, Vector2.zero, Vector2.zero, 18,
            TextAnchor.MiddleCenter, TextColor, new Vector2(0.5f, 0.5f), false);
        RectTransform fuelTextRect = fuelText.rectTransform;
        fuelTextRect.anchorMin = Vector2.zero;
        fuelTextRect.anchorMax = Vector2.one;
        fuelTextRect.offsetMin = Vector2.zero;
        fuelTextRect.offsetMax = Vector2.zero;
        fuelText.gameObject.AddComponent<Outline>().effectColor = new Color(0.12f, 0.09f, 0.07f, 0.85f);

        // 맨 아래 키 안내 (작고 조금 흐리게)
        Text hint = MakeText("Hint", card, new Vector2(0f, 1f), new Vector2(18f, fuelY - 40f), new Vector2(366f, 28f), 18,
            TextAnchor.MiddleLeft, SubTextColor, new Vector2(0f, 1f), false);
        hint.resizeTextForBestFit = true;
        hint.resizeTextMinSize = 12;
        hint.resizeTextMaxSize = 18;

        InventoryStripView view = hud.gameObject.AddComponent<InventoryStripView>();
        EditorAssetUtility.SetReference(view, "inventory", inventory);
        EditorAssetUtility.SetReference(view, "lanternFuel", fuel);
        EditorAssetUtility.SetReference(view, "oilText", rows[0]);
        EditorAssetUtility.SetReference(view, "stoneText", rows[1]);
        EditorAssetUtility.SetReference(view, "woodText", rows[2]);
        EditorAssetUtility.SetReference(view, "lootText", rows[3]);
        EditorAssetUtility.SetReference(view, "fuelFill", fillImage);
        EditorAssetUtility.SetReference(view, "fuelText", fuelText);
        EditorAssetUtility.SetReference(view, "hintText", hint);
    }

    private static void BuildNotice(Transform hud, PlayerInventory inventory)
    {
        // 긴 번역도 칸을 넘지 않게 글자 크기를 자동으로 줄인다 (resizeTextForBestFit)
        Text notice = MakeText("ItemNotice", hud, new Vector2(0.5f, 0f), new Vector2(0f, 320f), new Vector2(1200f, 48f), 32,
            TextAnchor.MiddleCenter, TextColor, new Vector2(0.5f, 0f), true);
        notice.resizeTextForBestFit = true;
        notice.resizeTextMinSize = 20;
        notice.resizeTextMaxSize = 32;
        ItemNoticeView view = hud.gameObject.AddComponent<ItemNoticeView>();
        EditorAssetUtility.SetReference(view, "inventory", inventory);
        EditorAssetUtility.SetReference(view, "noticeText", notice);
    }

    // 획득 카드: 화면 아래 가운데, 한 줄 알림(ItemNotice) 바로 위. 왼쪽 색 칸 + 이름 + 한 줄 설명.
    // 칸 크기 760x110. 이름은 글자가 길면 자동으로 줄고, 설명은 두 줄까지 들어가며 넘치면 줄어든다 (잘리지 않게).
    private static void BuildPickupCard(Transform hud, PlayerInventory inventory)
    {
        GameObject card = MakeImage("PickupCard", hud, new Color(0.07f, 0.06f, 0.05f, 0.82f), false);
        RectTransform cardRect = card.GetComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0f);
        cardRect.anchorMax = new Vector2(0.5f, 0f);
        cardRect.pivot = new Vector2(0.5f, 0f);
        cardRect.anchoredPosition = new Vector2(0f, 390f);
        cardRect.sizeDelta = new Vector2(760f, 110f);

        GameObject icon = MakeImage("Icon", card.transform, Color.white, false);
        RectTransform iconRect = icon.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = new Vector2(14f, 0f);
        iconRect.sizeDelta = new Vector2(82f, 82f);

        Text title = MakeText("Title", card.transform, new Vector2(0f, 1f), new Vector2(112f, -8f), new Vector2(630f, 44f), 34,
            TextAnchor.MiddleLeft, TextColor, new Vector2(0f, 1f), false);
        title.resizeTextForBestFit = true;
        title.resizeTextMinSize = 20;
        title.resizeTextMaxSize = 34;
        Text description = MakeText("Description", card.transform, new Vector2(0f, 1f), new Vector2(112f, -54f), new Vector2(630f, 52f), 22,
            TextAnchor.UpperLeft, SubTextColor, new Vector2(0f, 1f), false);
        description.resizeTextForBestFit = true;
        description.resizeTextMinSize = 14;
        description.resizeTextMaxSize = 22;

        PickupCardView view = hud.gameObject.AddComponent<PickupCardView>();
        EditorAssetUtility.SetReference(view, "inventory", inventory);
        EditorAssetUtility.SetReference(view, "cardRoot", card);
        EditorAssetUtility.SetReference(view, "backgroundImage", card.GetComponent<Image>());
        EditorAssetUtility.SetReference(view, "iconImage", icon.GetComponent<Image>());
        EditorAssetUtility.SetReference(view, "titleText", title);
        EditorAssetUtility.SetReference(view, "descriptionText", description);
    }

    // ---------------------------------------------------------------- 가방 창

    private static void BuildInventoryWindow(Transform hud, PlayerInventory inventory, ItemUser itemUser, LanternFuel fuel)
    {
        GameObject root = CreateWindowCanvas("InventoryWindow", hud, 40, out GameObject panel, out GameObject window, new Vector2(1000f, 1000f));
        InventoryWindow component = root.AddComponent<InventoryWindow>();

        Text title = MakeLabel("Title", window.transform, "inventory.title", new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(900f, 56f), 42,
            TextAnchor.MiddleCenter, TextColor);

        SerializedObject serialized = new SerializedObject(component);
        SerializedProperty rowsProperty = serialized.FindProperty("rows");
        rowsProperty.arraySize = BagKinds.Length;

        for (int i = 0; i < BagKinds.Length; i++)
        {
            ItemKind kind = BagKinds[i];
            GameObject row = MakeImage("Row_" + kind, window.transform, RowColor, false);
            RectTransform rowRect = row.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0.5f, 1f);
            rowRect.anchorMax = new Vector2(0.5f, 1f);
            rowRect.pivot = new Vector2(0.5f, 1f);
            // 아홉 줄(소매치기 장갑 추가)이 창 높이 1000 안에 들어가게 줄 간격 84, 높이 78.
            // 맨 아래 줄 끝 -834, 보물 줄 -844~-904, 아래 연료 글자·랜턴 버튼(-916부터)과 겹치지 않는다.
            rowRect.anchoredPosition = new Vector2(0f, -84f - i * 84f);
            rowRect.sizeDelta = new Vector2(920f, 78f);

            // 왼쪽 아이템 그림 (그림은 ItemIconLibrary가 열 때 채운다)
            GameObject iconBack = MakeImage("IconBack", row.transform, new Color(0f, 0f, 0f, 0.30f), false);
            RectTransform iconBackRect = iconBack.GetComponent<RectTransform>();
            iconBackRect.anchorMin = new Vector2(0f, 0.5f);
            iconBackRect.anchorMax = new Vector2(0f, 0.5f);
            iconBackRect.pivot = new Vector2(0f, 0.5f);
            iconBackRect.anchoredPosition = new Vector2(12f, 0f);
            iconBackRect.sizeDelta = new Vector2(70f, 70f);
            GameObject iconObject = MakeImage("Icon", iconBack.transform, Color.white, false);
            Stretch(iconObject.GetComponent<RectTransform>());
            iconObject.GetComponent<RectTransform>().offsetMin = new Vector2(6f, 6f);
            iconObject.GetComponent<RectTransform>().offsetMax = new Vector2(-6f, -6f);

            Text nameText = MakeText("Name", row.transform, new Vector2(0f, 1f), new Vector2(100f, -4f), new Vector2(340f, 36f), 30,
                TextAnchor.MiddleLeft, TextColor, new Vector2(0f, 1f), false);
            nameText.resizeTextForBestFit = true; // 긴 번역 이름도 칸에 맞춘다
            nameText.resizeTextMinSize = 18;
            nameText.resizeTextMaxSize = 30;
            Text countText = MakeText("Count", row.transform, new Vector2(0f, 1f), new Vector2(450f, -4f), new Vector2(150f, 36f), 28,
                TextAnchor.MiddleLeft, SubTextColor, new Vector2(0f, 1f), false);
            Text descText = MakeText("Description", row.transform, new Vector2(0f, 1f), new Vector2(100f, -40f), new Vector2(620f, 36f), 22,
                TextAnchor.UpperLeft, SubTextColor, new Vector2(0f, 1f), false);
            descText.resizeTextForBestFit = true; // 긴 번역은 줄여서 두 줄 안에 맞춘다
            descText.resizeTextMinSize = 16;
            descText.resizeTextMaxSize = 22;

            Button useButton = null;
            if (kind == ItemKind.LanternOil || kind == ItemKind.OilCan || kind == ItemKind.Bandage
                || kind == ItemKind.Flare || kind == ItemKind.ForgedMarker || kind == ItemKind.TruthPowder
                || ItemKindInfo.IsRelic(kind))
            {
                useButton = MakeButton("Use", row.transform, "inventory.use", AccentButtonColor, new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(170f, 60f));
            }

            SerializedProperty element = rowsProperty.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("kind").enumValueIndex = (int)kind;
            element.FindPropertyRelative("iconImage").objectReferenceValue = iconObject.GetComponent<Image>();
            element.FindPropertyRelative("nameText").objectReferenceValue = nameText;
            element.FindPropertyRelative("countText").objectReferenceValue = countText;
            element.FindPropertyRelative("descriptionText").objectReferenceValue = descText;
            element.FindPropertyRelative("useButton").objectReferenceValue = useButton;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();

        // 보물 줄: 도구 아홉 줄 아래 (-844~-904). 목록이 길면 두 줄까지 글자 크기를 줄여 맞춘다.
        Text lootText = MakeText("LootText", window.transform, new Vector2(0.5f, 1f), new Vector2(0f, -844f), new Vector2(920f, 60f), 28,
            TextAnchor.MiddleLeft, TextColor, new Vector2(0.5f, 1f), false);
        lootText.resizeTextForBestFit = true;
        lootText.resizeTextMinSize = 18;
        lootText.resizeTextMaxSize = 28;
        EditorAssetUtility.SetReference(component, "lootText", lootText);

        Text fuelText = MakeText("FuelText", window.transform, new Vector2(0f, 0f), new Vector2(40f, 28f), new Vector2(430f, 44f), 28,
            TextAnchor.MiddleLeft, TextColor, new Vector2(0f, 0f), false);
        fuelText.resizeTextForBestFit = true;
        fuelText.resizeTextMinSize = 16;
        fuelText.resizeTextMaxSize = 28;
        // 랜턴 켜기·끄기 버튼 (랜턴 키와 같다). 글자는 켜짐/꺼짐 상태에 따라 코드가 바꾸므로 고정 번역 키(LocalizedText)는 떼어 낸다.
        Button lanternToggle = MakeButton("LanternToggle", window.transform, "lantern.toggle.turnOff", AccentButtonColor,
            new Vector2(1f, 0f), new Vector2(-260f, 28f), new Vector2(260f, 56f));
        Text lanternToggleText = lanternToggle.GetComponentInChildren<Text>();
        UnityEngine.Object.DestroyImmediate(lanternToggleText.GetComponent<LocalizedText>());
        lanternToggleText.resizeTextForBestFit = true;
        lanternToggleText.resizeTextMinSize = 16;
        lanternToggleText.resizeTextMaxSize = 28;
        Button close = MakeButton("Close", window.transform, "inventory.close", ButtonColor, new Vector2(1f, 0f), new Vector2(-40f, 28f), new Vector2(200f, 56f));

        EditorAssetUtility.SetReference(component, "panelRoot", panel);
        EditorAssetUtility.SetReference(component, "inventory", inventory);
        EditorAssetUtility.SetReference(component, "itemUser", itemUser);
        EditorAssetUtility.SetReference(component, "lanternFuel", fuel);
        EditorAssetUtility.SetReference(component, "fuelText", fuelText);
        EditorAssetUtility.SetReference(component, "health", itemUser.GetComponent<PlayerHealth>());
        EditorAssetUtility.SetReference(component, "lanternToggleButton", lanternToggle);
        EditorAssetUtility.SetReference(component, "lanternToggleText", lanternToggleText);
        EditorAssetUtility.SetReference(component, "closeButton", close);
        panel.SetActive(false);
    }

    // ---------------------------------------------------------------- 보급 상자 구매 창

    private static SupplyBoxMenu BuildSupplyMenu(Transform hud, PlayerInventory inventory, RewardAuthority rewards, PlayerWallet wallet)
    {
        GameObject root = CreateWindowCanvas("SupplyBoxMenu", hud, 41, out GameObject panel, out GameObject window, new Vector2(900f, 1000f));
        SupplyBoxMenu component = root.AddComponent<SupplyBoxMenu>();

        MakeLabel("Title", window.transform, "supply.title", new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(800f, 56f), 42,
            TextAnchor.MiddleCenter, TextColor);

        SerializedObject serialized = new SerializedObject(component);
        SerializedProperty rowsProperty = serialized.FindProperty("rows");
        rowsProperty.arraySize = SoldKinds.Length;

        for (int i = 0; i < SoldKinds.Length; i++)
        {
            ItemKind kind = SoldKinds[i];
            GameObject row = MakeImage("Row_" + kind, window.transform, RowColor, false);
            RectTransform rowRect = row.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0.5f, 1f);
            rowRect.anchorMax = new Vector2(0.5f, 1f);
            rowRect.pivot = new Vector2(0.5f, 1f);
            // 여덟 줄(소매치기 장갑 추가): 줄 간격 82, 높이 76. 맨 아래 줄 끝 -736, 판매 구역은 -746부터.
            rowRect.anchoredPosition = new Vector2(0f, -86f - i * 82f);
            rowRect.sizeDelta = new Vector2(820f, 76f);

            Text nameText = MakeText("Name", row.transform, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(330f, 50f), 34,
                TextAnchor.MiddleLeft, TextColor, new Vector2(0f, 0.5f), false);
            Text priceText = MakeText("Price", row.transform, new Vector2(0f, 1f), new Vector2(380f, -6f), new Vector2(230f, 38f), 28,
                TextAnchor.MiddleLeft, TextColor, new Vector2(0f, 1f), false);
            Text stockText = MakeText("Stock", row.transform, new Vector2(0f, 1f), new Vector2(380f, -44f), new Vector2(230f, 30f), 22,
                TextAnchor.MiddleLeft, SubTextColor, new Vector2(0f, 1f), false);
            Button buy = MakeButton("Buy", row.transform, "supply.buy", AccentButtonColor, new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(170f, 60f));

            SerializedProperty element = rowsProperty.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("kind").enumValueIndex = (int)kind;
            element.FindPropertyRelative("nameText").objectReferenceValue = nameText;
            element.FindPropertyRelative("priceText").objectReferenceValue = priceText;
            element.FindPropertyRelative("stockText").objectReferenceValue = stockText;
            element.FindPropertyRelative("buyButton").objectReferenceValue = buy;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();

        // ---- 판매 구역: 구매 줄 여덟 개 아래 -746~-910. 창 높이 1000의 아래 골드 글자·닫기 버튼(-916부터)과 떨어진다 ----
        GameObject sellArea = MakeImage("SellArea", window.transform, RowColor, false);
        RectTransform sellRect = sellArea.GetComponent<RectTransform>();
        sellRect.anchorMin = new Vector2(0.5f, 1f);
        sellRect.anchorMax = new Vector2(0.5f, 1f);
        sellRect.pivot = new Vector2(0.5f, 1f);
        sellRect.anchoredPosition = new Vector2(0f, -746f);
        sellRect.sizeDelta = new Vector2(820f, 164f);
        Text lootList = MakeText("LootList", sellArea.transform, new Vector2(0f, 1f), new Vector2(24f, -10f), new Vector2(770f, 80f), 26,
            TextAnchor.UpperLeft, TextColor, new Vector2(0f, 1f), false);
        lootList.resizeTextForBestFit = true; // 긴 번역은 줄여서 두 줄 안에 맞춘다
        lootList.resizeTextMinSize = 16;
        lootList.resizeTextMaxSize = 26;
        Text lootValue = MakeText("LootValue", sellArea.transform, new Vector2(0f, 0f), new Vector2(24f, 16f), new Vector2(520f, 50f), 30,
            TextAnchor.MiddleLeft, TextColor, new Vector2(0f, 0f), false);
        Button sell = MakeButton("Sell", sellArea.transform, "loot.sellAll", AccentButtonColor, new Vector2(1f, 0f), new Vector2(-24f, 16f), new Vector2(210f, 60f));
        EditorAssetUtility.SetReference(component, "lootListText", lootList);
        EditorAssetUtility.SetReference(component, "lootValueText", lootValue);
        EditorAssetUtility.SetReference(component, "sellButton", sell);

        Text moneyText = MakeText("MoneyText", window.transform, new Vector2(0f, 0f), new Vector2(40f, 28f), new Vector2(420f, 44f), 30,
            TextAnchor.MiddleLeft, TextColor, new Vector2(0f, 0f), false);
        Button close = MakeButton("Close", window.transform, "inventory.close", ButtonColor, new Vector2(1f, 0f), new Vector2(-40f, 28f), new Vector2(200f, 56f));

        EditorAssetUtility.SetReference(component, "panelRoot", panel);
        EditorAssetUtility.SetReference(component, "rewards", rewards);
        EditorAssetUtility.SetReference(component, "inventory", inventory);
        EditorAssetUtility.SetReference(component, "wallet", wallet);
        EditorAssetUtility.SetReference(component, "moneyText", moneyText);
        EditorAssetUtility.SetReference(component, "closeButton", close);
        panel.SetActive(false);
        return component;
    }

    // 야영지 지도 창: 원정 지도 그림(CampRouteMapTexture) + 지역 이름 + "지금 여기" + "다음 길" + 닫기 버튼.
    // 창 크기 1500x1000 (16:10 가로 1728에서도 양옆이 남는다). 지도 칸 1400x875 = 그림 비율 1024:640.
    private static CampMapWindow BuildCampMapWindow(Transform hud)
    {
        GameObject root = CreateWindowCanvas("CampMapWindow", hud, 42, out GameObject panel, out GameObject window, new Vector2(1500f, 1000f));
        CampMapWindow component = root.AddComponent<CampMapWindow>();
        MakeLabel("Title", window.transform, "camp.map.title", new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(900f, 50f), 36,
            TextAnchor.MiddleCenter, TextColor);

        GameObject mapObject = new GameObject("Map", typeof(RectTransform));
        mapObject.transform.SetParent(window.transform, false);
        RawImage map = mapObject.AddComponent<RawImage>();
        map.texture = CampRouteMapTexture.Get();
        map.raycastTarget = false;
        RectTransform mapRect = mapObject.GetComponent<RectTransform>();
        mapRect.anchoredPosition = new Vector2(0f, -8f);
        mapRect.sizeDelta = new Vector2(1400f, 875f);

        Color ink = new Color(0.2f, 0.15f, 0.12f, 1f);
        string[] regionKeys = { "camp.map.region1", "camp.map.region2", "camp.map.region3" };
        for (int i = 0; i < regionKeys.Length; i++)
        {
            Vector2 p = CampRouteMapTexture.RegionLabelPoints[i];
            Text label = MakeText("Region" + (i + 1), mapObject.transform, new Vector2(0.5f, 0.5f),
                new Vector2((p.x - 0.5f) * 1400f, (p.y - 0.5f) * 875f), new Vector2(360f, 44f), 30, TextAnchor.MiddleCenter, ink, new Vector2(0.5f, 0.5f), false);
            label.fontStyle = FontStyle.Bold;
            AttachKey(label, regionKeys[i]);
        }

        // 지금 여기: 붉은 마름모 + 아래 글자 (깜빡이지 않는다: 눈 피로 규칙)
        RectTransform here = MakeMarker("Here", mapObject.transform, new Color(0.62f, 0.16f, 0.12f, 1f), "camp.map.here", ink, 26f);
        RectTransform next = MakeMarker("Next", mapObject.transform, new Color(0.2f, 0.15f, 0.12f, 0.9f), "camp.map.next", ink, 16f);

        Button close = MakeButton("Close", window.transform, "inventory.close", ButtonColor, new Vector2(1f, 0f), new Vector2(-30f, 14f), new Vector2(200f, 52f));

        EditorAssetUtility.SetReference(component, "panelRoot", panel);
        EditorAssetUtility.SetReference(component, "mapArea", mapRect);
        EditorAssetUtility.SetReference(component, "hereMarker", here);
        EditorAssetUtility.SetReference(component, "nextMarker", next);
        EditorAssetUtility.SetReference(component, "closeButton", close);
        SerializedObject serialized = new SerializedObject(component);
        SerializedProperty points = serialized.FindProperty("waypointPoints");
        points.arraySize = CampRouteMapTexture.WaypointPoints.Length;
        for (int i = 0; i < points.arraySize; i++)
        {
            points.GetArrayElementAtIndex(i).vector2Value = CampRouteMapTexture.WaypointPoints[i];
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        panel.SetActive(false);
        return component;
    }

    // 지도 위 표시 하나: 45도 돌린 네모(마름모) + 그 아래 글자
    private static RectTransform MakeMarker(string name, Transform parent, Color color, string key, Color textColor, float size)
    {
        GameObject marker = new GameObject(name, typeof(RectTransform));
        marker.transform.SetParent(parent, false);
        RectTransform rect = marker.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(size, size);
        GameObject diamond = MakeImage("Diamond", marker.transform, color, false);
        RectTransform diamondRect = diamond.GetComponent<RectTransform>();
        diamondRect.sizeDelta = new Vector2(size, size);
        diamondRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Text label = MakeText("Label", marker.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -size - 14f), new Vector2(260f, 36f), 26,
            TextAnchor.MiddleCenter, textColor, new Vector2(0.5f, 0.5f), false);
        label.fontStyle = FontStyle.Bold;
        AttachKey(label, key);
        return rect;
    }

    // ---------------------------------------------------------------- 도움 함수

    // 창 전용 Canvas: 옵션 메뉴(정렬 50)보다 아래에 그리고 클릭 감지를 붙인다.
    // 반환: 창 루트(스크립트를 붙일 곳), panel = 켜고 끄는 덮개, window = 가운데 창
    private static GameObject CreateWindowCanvas(string name, Transform hud, int sortingOrder, out GameObject panel, out GameObject window, Vector2 windowSize)
    {
        GameObject root = new GameObject(name, typeof(RectTransform));
        root.transform.SetParent(hud, false);
        Stretch(root.GetComponent<RectTransform>());
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = sortingOrder;
        root.AddComponent<GraphicRaycaster>();

        // 화면 전체를 어둡게 덮는 판. 창 뒤 게임 화면을 클릭해도 아무 일이 없게 막는다.
        panel = MakeImage("Panel", root.transform, DimColor, true);
        Stretch(panel.GetComponent<RectTransform>());

        window = MakeImage("Window", panel.transform, WindowColor, true);
        window.GetComponent<RectTransform>().sizeDelta = windowSize;
        return root;
    }

    private static Text MakeLabel(string name, Transform parent, string key, Vector2 anchor, Vector2 position, Vector2 size, int fontSize,
        TextAnchor alignment, Color color)
    {
        Text text = MakeText(name, parent, anchor, position, size, fontSize, alignment, color, anchor, false);
        AttachKey(text, key);
        return text;
    }

    private static Button MakeButton(string name, Transform parent, string labelKey, Color color, Vector2 anchor, Vector2 position, Vector2 size)
    {
        GameObject buttonObject = MakeImage(name, parent, color, true);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = buttonObject.GetComponent<Image>();

        Text label = MakeText("Label", buttonObject.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size, 30,
            TextAnchor.MiddleCenter, TextColor, new Vector2(0.5f, 0.5f), false);
        Stretch(label.rectTransform);
        AttachKey(label, labelKey);
        return button;
    }

    // 번역표 키를 붙이면 언어가 바뀔 때 글자가 따라 바뀐다 (LocalizedText)
    private static void AttachKey(Text text, string key)
    {
        LocalizedText localized = text.gameObject.AddComponent<LocalizedText>();
        SerializedObject serialized = new SerializedObject(localized);
        serialized.FindProperty("key").stringValue = key;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        text.text = Localization.Get(key); // 씬 화면에서도 보이게 지금 언어로 미리 채워 둔다
    }

    private static Text MakeText(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, int fontSize,
        TextAnchor alignment, Color color, Vector2 pivot, bool shadow)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Text text = textObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false; // 글자는 클릭을 받을 필요가 없다 (UI 검사 비용 절약)
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        if (shadow)
        {
            // 밝은 바닥 위에서도 읽히도록 부드러운 그림자
            Shadow textShadow = textObject.AddComponent<Shadow>();
            textShadow.effectDistance = new Vector2(2f, -2f);
        }
        return text;
    }

    private static GameObject MakeImage(string name, Transform parent, Color color, bool raycastTarget)
    {
        GameObject imageObject = new GameObject(name, typeof(RectTransform));
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycastTarget;
        return imageObject;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // 버튼 클릭을 받으려면 씬에 EventSystem이 하나 있어야 한다 (옵션 메뉴 빌더와 같은 방식)
    private static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>() != null)
        {
            return;
        }
        GameObject eventSystemObject = new GameObject("EventSystem");
        eventSystemObject.AddComponent<EventSystem>();
        InputSystemUIInputModule module = eventSystemObject.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
    }
}
