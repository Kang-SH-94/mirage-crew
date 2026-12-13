// =============================================================================
// ShopWindowBuilder.cs  (에디터 전용)
// 역할: 야영지 거래 창 두 개를 가방 창과 같은 모양으로 만든다.
//       - 보급 상자 창(SupplyBoxMenu): 상자 안 물건 칸 4x2(값 꼬리표) + 내 골드 + 설명 쪽지와 [구입]
//       - 저울지기 창(TraderSellMenu): 내 보물 자루 칸 4x2 중 6칸(매입가 꼬리표) + 내 골드 + 설명 쪽지와 [팔기]
//         + "모두 팔면 N 골드"와 [모두 팔기]
//       두 창 모두 나무 판자 뚜껑에 이름표를 달고, 몸통은 가방 창과 같은 천·바늘땀이다 (BagWindowBuilder 도움 함수를 같이 쓴다).
// 사용법: InventoryUiBuilder.Build()가 부른다. 시안: 프로젝트 파일 art-mock/supply-window/supply-v2-*.png,
//         art-mock/trader-npc/sell-window-v1-*.png (2026-12-13 사용자 승인: "오 좋은데 진행해").
//
// 화면 배치 (1920x1080 기준, 캔버스는 높이 기준이라 16:10에서는 가로 1728, 21:9에서는 2560이 된다):
//   창 전체 1120x678 (뚜껑 0~100, 몸통 78~678), 화면 가운데에서 12 아래 → 위 끝 y 213, 아래 끝 y 891.
//   위쪽 목표 줄(HUD 0~62)과 아래쪽 안내 줄(y 190 위로 올라오는 안내 칸)보다 떨어진다. 폭 1120은 16:10에서도 양옆 300 남는다.
//   몸통 왼쪽 위 기준 자리:
//     칸 제목 44,32 (412x32) / 조작 안내 44,64 (412x26) / 칸 44,98 (96칸, 가로 110, 세로 122 간격 → 끝 x 470, y 316 + 꼬리표 12)
//     내 골드 카드 44,360 (412x88)
//     설명 쪽지 500,40 (576x384)
//     보급 상자: 닫기 956,494 (120x62)
//     저울지기: "모두 팔면" 500,446 (420x36) / [모두 팔기] 500,494 (300x62) / 닫기 956,494 (120x62)
//   글자는 모두 번역표 키로 넣고, 긴 번역은 Best Fit(칸에 맞게 줄이기)로 칸 안에 맞춘다.
// =============================================================================
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class ShopWindowBuilder
{
    // ---- 색 (가방 창 색을 그대로 쓰고, 뚜껑만 나무색) ----
    private static readonly Color WoodColor = new Color(0.45f, 0.31f, 0.20f, 1f);
    private static readonly Color WoodDark = new Color(0.32f, 0.21f, 0.14f, 1f);
    private static readonly Color WoodGrain = new Color(0.22f, 0.14f, 0.09f, 0.35f);
    private static readonly Color NailColor = new Color(0.62f, 0.58f, 0.52f, 1f);
    private static readonly Color CloseColor = new Color(0.29f, 0.18f, 0.15f, 1f);

    // ---- 크기 ----
    private static readonly Vector2 WindowSize = new Vector2(1120f, 678f);
    private const float WindowCenterOffsetY = -12f;
    private const float BodyTop = 78f;
    private const float SlotStepX = 110f;
    private const float SlotStepY = 122f;  // 칸 96 + 꼬리표가 칸 밖으로 내려오는 12 + 사이 14
    private const int SlotColumns = 4;
    private const int TraderSlotCount = 6; // 보물 자루 크기 (InventoryData.LootCapacity 기본값과 같게 둔다)

    // 보급 상자에서 파는 물건 (값이 있는 것만). 칸 순서 = 이 순서. 가방 창의 도구 순서와 맞췄다.
    private static readonly ItemKind[] SupplyKinds =
    {
        ItemKind.LanternOil, ItemKind.OilCan, ItemKind.Bandage, ItemKind.Stone,
        ItemKind.Flare, ItemKind.ForgedMarker, ItemKind.TruthPowder, ItemKind.PickpocketGloves,
    };

    // 창마다 따로 채우는 설명 쪽지 부품
    private struct DetailParts
    {
        public Image icon;
        public Text name;
        public Text subLine;    // 보급 상자: 가진 수 / 저울지기: "매입가" 이름표
        public GameObject priceRow;
        public Text price;
        public Text description;
        public Button actionButton;
    }

    // ---------------------------------------------------------------- 보급 상자 창

    public static SupplyBoxMenu BuildSupplyMenu(Transform hud, PlayerInventory inventory, RewardAuthority rewards, PlayerWallet wallet)
    {
        BagWindowBuilder.PrepareFont();
        Transform body = BuildFrame("SupplyBoxMenu", hud, 41, "supply.title", out GameObject root, out GameObject panel);
        SupplyBoxMenu menu = root.AddComponent<SupplyBoxMenu>();

        MakeSectionTitle(body, "supply.goods", "supply.hint", out _);
        BagItemSlot[] slots = MakeSlotGrid(body, "Goods_", SupplyKinds.Length);
        Text money = MakeWalletCard(body);
        DetailParts detail = BuildDetailTag(body, "supply.buy", false);
        Button close = MakeCloseButton(body);

        EditorAssetUtility.SetReference(menu, "panelRoot", panel);
        EditorAssetUtility.SetReference(menu, "rewards", rewards);
        EditorAssetUtility.SetReference(menu, "inventory", inventory);
        EditorAssetUtility.SetReference(menu, "wallet", wallet);
        EditorAssetUtility.SetReferenceArray(menu, "goodsSlots", slots);
        EditorAssetUtility.SetReference(menu, "detailIcon", detail.icon);
        EditorAssetUtility.SetReference(menu, "detailName", detail.name);
        EditorAssetUtility.SetReference(menu, "detailCount", detail.subLine);
        EditorAssetUtility.SetReference(menu, "detailPrice", detail.price);
        EditorAssetUtility.SetReference(menu, "detailDescription", detail.description);
        EditorAssetUtility.SetReference(menu, "buyButton", detail.actionButton);
        EditorAssetUtility.SetReference(menu, "moneyText", money);
        EditorAssetUtility.SetReference(menu, "closeButton", close);

        SerializedObject serialized = new SerializedObject(menu);
        SerializedProperty kinds = serialized.FindProperty("goodsKinds");
        kinds.arraySize = SupplyKinds.Length;
        for (int i = 0; i < SupplyKinds.Length; i++)
        {
            // enumValueIndex는 "몇 번째 이름"이라 번호를 건너뛰는 enum에서 어긋날 수 있다. intValue로 실제 번호를 넣는다.
            kinds.GetArrayElementAtIndex(i).intValue = (int)SupplyKinds[i];
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();

        panel.SetActive(false);
        return menu;
    }

    // ---------------------------------------------------------------- 저울지기 창

    public static TraderSellMenu BuildTraderMenu(Transform hud, PlayerInventory inventory, RewardAuthority rewards, PlayerWallet wallet)
    {
        BagWindowBuilder.PrepareFont();
        Transform body = BuildFrame("TraderSellMenu", hud, 41, "trader.title", out GameObject root, out GameObject panel);
        TraderSellMenu menu = root.AddComponent<TraderSellMenu>();

        MakeSectionTitle(body, null, "trader.hint", out Text sackTitle);
        BagItemSlot[] slots = MakeSlotGrid(body, "Loot_", TraderSlotCount);
        Text money = MakeWalletCard(body);
        DetailParts detail = BuildDetailTag(body, "trader.sell", true);

        Text total = BagWindowBuilder.MakeText("Total", body, 28, BagWindowBuilder.TextColor, TextAnchor.MiddleLeft, 16);
        BagWindowBuilder.Place(total.gameObject, 500f, 446f, 420f, 38f);
        Button sellAll = BagWindowBuilder.MakeButton("SellAll", body, BagWindowBuilder.UseColor, new Color(0.97f, 0.93f, 0.86f, 1f), out Text sellAllText);
        BagWindowBuilder.Place(sellAll.gameObject, 500f, 494f, 300f, 62f);
        BagWindowBuilder.AttachKey(sellAllText, "loot.sellAll");
        Button close = MakeCloseButton(body);

        EditorAssetUtility.SetReference(menu, "panelRoot", panel);
        EditorAssetUtility.SetReference(menu, "rewards", rewards);
        EditorAssetUtility.SetReference(menu, "inventory", inventory);
        EditorAssetUtility.SetReference(menu, "wallet", wallet);
        EditorAssetUtility.SetReferenceArray(menu, "lootSlots", slots);
        EditorAssetUtility.SetReference(menu, "sackTitleText", sackTitle);
        EditorAssetUtility.SetReference(menu, "detailIcon", detail.icon);
        EditorAssetUtility.SetReference(menu, "detailName", detail.name);
        EditorAssetUtility.SetReference(menu, "detailPriceRow", detail.priceRow);
        EditorAssetUtility.SetReference(menu, "detailPrice", detail.price);
        EditorAssetUtility.SetReference(menu, "detailDescription", detail.description);
        EditorAssetUtility.SetReference(menu, "sellButton", detail.actionButton);
        EditorAssetUtility.SetReference(menu, "totalText", total);
        EditorAssetUtility.SetReference(menu, "sellAllButton", sellAll);
        EditorAssetUtility.SetReference(menu, "moneyText", money);
        EditorAssetUtility.SetReference(menu, "closeButton", close);

        panel.SetActive(false);
        return menu;
    }

    // ---------------------------------------------------------------- 공통 틀

    // 창 Canvas + 어두운 덮개 + 천 몸통(바늘땀) + 나무 판자 뚜껑(이름표). 돌려주는 값: 몸통 (칸 자리의 기준)
    private static Transform BuildFrame(string name, Transform hud, int sortingOrder, string titleKey, out GameObject root, out GameObject panel)
    {
        root = new GameObject(name, typeof(RectTransform));
        root.transform.SetParent(hud, false);
        BagWindowBuilder.Stretch(root.GetComponent<RectTransform>());
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = sortingOrder; // 가방 창(40)보다 위, 옵션 메뉴(50)보다 아래
        root.AddComponent<GraphicRaycaster>();

        // 화면 전체를 어둡게 덮는 판. 창 뒤 게임 화면을 눌러도 아무 일이 없게 막는다.
        panel = BagWindowBuilder.MakeImage("Panel", root.transform, null, BagWindowBuilder.DimColor, true);
        BagWindowBuilder.Stretch(panel.GetComponent<RectTransform>());

        GameObject window = new GameObject("Window", typeof(RectTransform));
        window.transform.SetParent(panel.transform, false);
        RectTransform windowRect = window.GetComponent<RectTransform>();
        windowRect.sizeDelta = WindowSize;
        windowRect.anchoredPosition = new Vector2(0f, WindowCenterOffsetY);

        // ---- 몸통 (천) : 가죽 테두리 → 천 → 올 무늬 → 바늘땀 (가방 창과 같은 재료) ----
        GameObject bodyEdge = BagWindowBuilder.MakeSliced("BodyEdge", window.transform, HudSprites.BagPanel, BagWindowBuilder.LeatherDark, false);
        BagWindowBuilder.Place(bodyEdge, -9f, BodyTop - 9f, WindowSize.x + 18f, WindowSize.y - BodyTop + 18f);
        GameObject body = BagWindowBuilder.MakeSliced("Body", window.transform, HudSprites.BagPanel, BagWindowBuilder.ClothColor, true);
        BagWindowBuilder.Place(body, 0f, BodyTop, WindowSize.x, WindowSize.y - BodyTop);
        GameObject weave = BagWindowBuilder.MakeImage("Weave", body.transform, HudSprites.BagWeave, new Color(1f, 1f, 1f, 0.035f), false);
        weave.GetComponent<Image>().type = Image.Type.Tiled;
        BagWindowBuilder.Inset(weave, 10f);
        GameObject stitch = BagWindowBuilder.MakeStitch("Stitch", body.transform, BagWindowBuilder.StitchLight);
        BagWindowBuilder.Inset(stitch, 14f);

        BuildPlankLid(window.transform, titleKey);
        return body.transform;
    }

    // 나무 판자 뚜껑: 판자 두 장(결 줄) + 네 귀퉁이 못 + 가운데 이름표. 몸통보다 나중에 만들어 위에 그린다.
    // 가방 창은 가죽 덮개, 상자·상인 창은 나무 뚜껑으로 "어디를 열었는지"를 구분한다.
    private static void BuildPlankLid(Transform window, string titleKey)
    {
        GameObject lid = BagWindowBuilder.MakeSliced("Lid", window, HudSprites.BagPanel, WoodDark, false);
        BagWindowBuilder.Place(lid, 30f, 0f, WindowSize.x - 60f, 100f);
        GameObject planks = BagWindowBuilder.MakeSliced("Planks", lid.transform, HudSprites.BagPanel, WoodColor, false);
        BagWindowBuilder.Inset(planks, 4f);
        // 판자 이음 한 줄 + 나뭇결 두 줄 (얇은 줄이라 그림 하나 없이 색 판으로 그린다)
        GameObject seam = BagWindowBuilder.MakeImage("Seam", lid.transform, null, WoodDark, false);
        BagWindowBuilder.Place(seam, 8f, 49f, WindowSize.x - 76f, 3f);
        float[] grainY = { 24f, 74f };
        for (int i = 0; i < grainY.Length; i++)
        {
            GameObject grain = BagWindowBuilder.MakeImage("Grain" + i, lid.transform, null, WoodGrain, false);
            BagWindowBuilder.Place(grain, 40f + i * 60f, grainY[i], WindowSize.x - 200f, 2f);
        }
        // 못: 네 귀퉁이에 작은 둥근 머리
        float[] nailX = { 14f, WindowSize.x - 60f - 26f };
        float[] nailY = { 14f, 74f };
        for (int x = 0; x < nailX.Length; x++)
        {
            for (int y = 0; y < nailY.Length; y++)
            {
                GameObject nail = BagWindowBuilder.MakeSliced("Nail", lid.transform, HudSprites.Panel, NailColor, false);
                BagWindowBuilder.Place(nail, nailX[x], nailY[y], 12f, 12f);
            }
        }

        GameObject patch = BagWindowBuilder.MakeSliced("TitlePatch", window, HudSprites.Panel, BagWindowBuilder.LabelPatch, false);
        BagWindowBuilder.Place(patch, (WindowSize.x - 240f) * 0.5f, 18f, 240f, 64f);
        GameObject patchStitch = BagWindowBuilder.MakeStitch("Stitch", patch.transform, new Color(0.35f, 0.24f, 0.16f, 0.35f));
        BagWindowBuilder.Inset(patchStitch, 4f);
        Text title = BagWindowBuilder.MakeLabel("Title", patch.transform, titleKey, 40, BagWindowBuilder.InkColor, TextAnchor.MiddleCenter);
        BagWindowBuilder.Stretch(title.rectTransform);
        title.rectTransform.offsetMin = new Vector2(10f, 0f);
        title.rectTransform.offsetMax = new Vector2(-10f, 0f);
    }

    // 칸 제목(굵게) + 그 아래 조작 안내(작게). titleKey가 null이면 제목은 창 스크립트가 채운다 (예: 내 보물 자루 5 / 6).
    private static void MakeSectionTitle(Transform body, string titleKey, string hintKey, out Text title)
    {
        title = titleKey != null
            ? BagWindowBuilder.MakeLabel("SectionTitle", body, titleKey, 26, BagWindowBuilder.TextColor, TextAnchor.MiddleLeft)
            : BagWindowBuilder.MakeText("SectionTitle", body, 26, BagWindowBuilder.TextColor, TextAnchor.MiddleLeft, 16);
        BagWindowBuilder.Place(title.gameObject, 44f, 32f, 412f, 32f);
        Text hint = BagWindowBuilder.MakeLabel("SectionHint", body, hintKey, 19, BagWindowBuilder.SubTextColor, TextAnchor.MiddleLeft);
        BagWindowBuilder.Place(hint.gameObject, 44f, 64f, 412f, 26f);
    }

    // 4열 칸 격자 (값 꼬리표 달린 칸)
    private static BagItemSlot[] MakeSlotGrid(Transform body, string namePrefix, int count)
    {
        BagItemSlot[] slots = new BagItemSlot[count];
        for (int i = 0; i < count; i++)
        {
            slots[i] = BagWindowBuilder.MakeItemSlot(namePrefix + i, body, true);
            float x = 44f + (i % SlotColumns) * SlotStepX;
            float y = 98f + (i / SlotColumns) * SlotStepY;
            BagWindowBuilder.Place(slots[i].gameObject, x, y, BagWindowBuilder.SlotSize, BagWindowBuilder.SlotSize);
        }
        return slots;
    }

    // 내 골드 카드: 바느질한 주머니 판 + 동전 그림 + "내 골드 (나만 보여요)" + 큰 숫자. 돌려주는 값: 숫자 글자
    private static Text MakeWalletCard(Transform body)
    {
        GameObject card = BagWindowBuilder.MakeSliced("Wallet", body, HudSprites.Panel, BagWindowBuilder.PocketColor, false);
        BagWindowBuilder.Place(card, 44f, 360f, 412f, 88f);
        GameObject stitch = BagWindowBuilder.MakeStitch("Stitch", card.transform, BagWindowBuilder.StitchFaint);
        BagWindowBuilder.Inset(stitch, 5f);
        GameObject coin = BagWindowBuilder.MakeImage("Coin", card.transform, HudSprites.Coin, Color.white, false);
        BagWindowBuilder.Place(coin, 24f, 18f, 52f, 52f);
        Text label = BagWindowBuilder.MakeLabel("Label", card.transform, "shop.walletLabel", 20, BagWindowBuilder.SubTextColor, TextAnchor.MiddleLeft);
        BagWindowBuilder.Place(label.gameObject, 94f, 10f, 300f, 28f);
        Text money = BagWindowBuilder.MakeText("Money", card.transform, 34, BagWindowBuilder.TextColor, TextAnchor.MiddleLeft, 20);
        BagWindowBuilder.Place(money.gameObject, 94f, 38f, 300f, 42f);
        return money;
    }

    // 설명 쪽지: 종이 꼬리표 (살짝 기울임). 큰 그림, 이름, 둘째 줄, 동전+값, 설명, 행동 버튼([구입]/[팔기]).
    // traderStyle: 둘째 줄에 "매입가" 이름표를 번역표로 넣는다 (보급 상자는 창 스크립트가 "가진 수"를 채운다).
    private static DetailParts BuildDetailTag(Transform body, string actionKey, bool traderStyle)
    {
        const float width = 576f;
        const float height = 384f;
        GameObject shadow = BagWindowBuilder.MakeSliced("DetailTagShadow", body, HudSprites.Panel, BagWindowBuilder.PaperShadow, false);
        BagWindowBuilder.Place(shadow, 500f, 46f, width, height);
        shadow.transform.localRotation = Quaternion.Euler(0f, 0f, -0.6f);
        GameObject tag = BagWindowBuilder.MakeSliced("DetailTag", body, HudSprites.Panel, BagWindowBuilder.PaperColor, false);
        BagWindowBuilder.Place(tag, 500f, 40f, width, height);
        tag.transform.localRotation = Quaternion.Euler(0f, 0f, -0.6f); // 손으로 단 꼬리표처럼 아주 조금 기울인다
        Transform t = tag.transform;

        DetailParts parts = new DetailParts();
        GameObject iconBack = BagWindowBuilder.MakeSliced("IconBack", t, HudSprites.Panel, new Color(0.35f, 0.24f, 0.20f, 0.12f), false);
        BagWindowBuilder.Place(iconBack, 44f, 34f, 132f, 132f);
        GameObject iconObject = BagWindowBuilder.MakeImage("Icon", iconBack.transform, null, Color.white, false);
        BagWindowBuilder.Inset(iconObject, 14f);
        parts.icon = iconObject.GetComponent<Image>();

        parts.name = BagWindowBuilder.MakeText("Name", t, 44, BagWindowBuilder.InkColor, TextAnchor.MiddleLeft, 24);
        BagWindowBuilder.Place(parts.name.gameObject, 200f, 34f, width - 240f, 58f);

        parts.priceRow = new GameObject("PriceRow", typeof(RectTransform));
        parts.priceRow.transform.SetParent(t, false);
        BagWindowBuilder.Place(parts.priceRow, 202f, 94f, width - 242f, 74f);
        parts.subLine = traderStyle
            ? BagWindowBuilder.MakeLabel("SubLine", parts.priceRow.transform, "trader.priceLabel", 26, BagWindowBuilder.InkSoft, TextAnchor.MiddleLeft)
            : BagWindowBuilder.MakeText("SubLine", parts.priceRow.transform, 26, BagWindowBuilder.InkSoft, TextAnchor.MiddleLeft, 16);
        BagWindowBuilder.Place(parts.subLine.gameObject, 0f, 0f, width - 242f, 34f);
        GameObject coin = BagWindowBuilder.MakeImage("Coin", parts.priceRow.transform, HudSprites.Coin, Color.white, false);
        BagWindowBuilder.Place(coin, 0f, 42f, 24f, 24f);
        parts.price = BagWindowBuilder.MakeText("Price", parts.priceRow.transform, 26, new Color(0.60f, 0.40f, 0.18f, 1f), TextAnchor.MiddleLeft, 16);
        BagWindowBuilder.Place(parts.price.gameObject, 32f, 38f, width - 274f, 32f);

        GameObject rule = BagWindowBuilder.MakeImage("Rule", t, null, new Color(0.35f, 0.24f, 0.16f, 0.25f), false);
        BagWindowBuilder.Place(rule, 40f, 180f, width - 80f, 2f);

        parts.description = BagWindowBuilder.MakeText("Description", t, 26, BagWindowBuilder.InkColor, TextAnchor.UpperLeft, 16);
        BagWindowBuilder.Place(parts.description.gameObject, 44f, 194f, width - 84f, 96f);

        parts.actionButton = BagWindowBuilder.MakeButton("Action", t, BagWindowBuilder.UseColor, new Color(0.97f, 0.93f, 0.86f, 1f), out Text actionText);
        BagWindowBuilder.Place(parts.actionButton.gameObject, width - 34f - 200f, 298f, 200f, 62f);
        BagWindowBuilder.AttachKey(actionText, actionKey);
        return parts;
    }

    private static Button MakeCloseButton(Transform body)
    {
        Button close = BagWindowBuilder.MakeButton("Close", body, CloseColor, BagWindowBuilder.TextColor, out Text closeText);
        BagWindowBuilder.Place(close.gameObject, 956f, 494f, 120f, 62f);
        BagWindowBuilder.AttachKey(closeText, "inventory.close");
        return close;
    }
}
