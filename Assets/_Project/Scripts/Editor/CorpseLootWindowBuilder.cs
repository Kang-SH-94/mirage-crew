// =============================================================================
// CorpseLootWindowBuilder.cs  (에디터 전용)
// 역할: "쓰러진 대원의 배낭 뒤지기" 창(CorpseLootWindow)의 화면을 만든다. 가방 창과 같은 가죽 덮개·천 몸통·바늘땀 주머니 칸을 쓴다.
//       시안: 프로젝트 파일 art-mock/corpse-loot/corpse-flow-v2.png (2026-12-13 사용자 승인: 게이지는 창이 열리기 전에, 창 안에는 없음).
// 사용법: InventoryUiBuilder.Build()가 부른다 (가방이 있는 맵에서만).
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public static class CorpseLootWindowBuilder
{
    private static readonly Vector2 WindowSize = new Vector2(1120f, 760f);
    private const float TagHeight = 300f;

    public static CorpseLootWindow Build(Transform hud, PlayerInventory inventory, CorpseLootAuthority authority)
    {
        BagWindowBuilder.PrepareFont();

        // ---- 창 전용 Canvas (가방 창 40, 상점 창 41보다 위, 옵션 메뉴 50보다 아래) ----
        GameObject root = new GameObject("CorpseLootWindow", typeof(RectTransform));
        root.transform.SetParent(hud, false);
        BagWindowBuilder.Stretch(root.GetComponent<RectTransform>());
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 42;
        root.AddComponent<GraphicRaycaster>();
        CorpseLootWindow window = root.AddComponent<CorpseLootWindow>();

        GameObject panel = BagWindowBuilder.MakeImage("Panel", root.transform, null, BagWindowBuilder.DimColor, true);
        BagWindowBuilder.Stretch(panel.GetComponent<RectTransform>());

        GameObject bag = new GameObject("Bag", typeof(RectTransform));
        bag.transform.SetParent(panel.transform, false);
        RectTransform bagRect = bag.GetComponent<RectTransform>();
        bagRect.sizeDelta = WindowSize;

        // ---- 몸통 (천) ----
        GameObject bodyEdge = BagWindowBuilder.MakeSliced("BodyEdge", bag.transform, HudSprites.BagPanel, BagWindowBuilder.LeatherDark, false);
        BagWindowBuilder.Place(bodyEdge, -9f, BagWindowBuilder.BodyTop - 9f, WindowSize.x + 18f, WindowSize.y - BagWindowBuilder.BodyTop + 18f);
        GameObject body = BagWindowBuilder.MakeSliced("Body", bag.transform, HudSprites.BagPanel, BagWindowBuilder.ClothColor, true);
        BagWindowBuilder.Place(body, 0f, BagWindowBuilder.BodyTop, WindowSize.x, WindowSize.y - BagWindowBuilder.BodyTop);
        GameObject weave = BagWindowBuilder.MakeImage("Weave", body.transform, HudSprites.BagWeave, new Color(1f, 1f, 1f, 0.035f), false);
        weave.GetComponent<Image>().type = Image.Type.Tiled;
        BagWindowBuilder.Inset(weave, 10f);
        GameObject stitch = BagWindowBuilder.MakeStitch("Stitch", body.transform, BagWindowBuilder.StitchLight);
        BagWindowBuilder.Inset(stitch, 14f);
        Transform b = body.transform;

        // ---- 왼쪽 위: 안내 글 + 내 보물 자루 ----
        Text whose = BagWindowBuilder.MakeLabel("Whose", b, "corpse.whose", 26, BagWindowBuilder.TextColor, TextAnchor.UpperLeft);
        BagWindowBuilder.Place(whose.gameObject, 44f, 70f, 380f, 80f);
        Text mySack = BagWindowBuilder.MakeText("MySack", b, 22, BagWindowBuilder.SubTextColor, TextAnchor.MiddleLeft, 14);
        BagWindowBuilder.Place(mySack.gameObject, 44f, 170f, 380f, 34f);

        // ---- 설명 쪽지 ----
        Transform tag = BuildDetailTag(b, out Image detailIcon, out Text detailName, out Text detailCount,
            out Text detailDescription, out Button takeButton);

        // ---- 도구 주머니 8칸 ----
        Text toolsTitle = BagWindowBuilder.MakeLabel("ToolsTitle", b, "inventory.tools", 24, BagWindowBuilder.TextColor, TextAnchor.MiddleLeft);
        BagWindowBuilder.Place(toolsTitle.gameObject, 44f, 396f, 200f, 32f);
        BagItemSlot[] toolSlots = MakeRow(b, "Tool_", 8, 432f);

        // ---- 보물 자루 4칸 ----
        Text lootTitle = BagWindowBuilder.MakeLabel("LootTitle", b, "inventory.lootSack", 24, BagWindowBuilder.TextColor, TextAnchor.MiddleLeft);
        BagWindowBuilder.Place(lootTitle.gameObject, 44f, 550f, 200f, 32f);
        BagItemSlot[] lootSlots = MakeRow(b, "Loot_", 4, 586f);

        // ---- 버튼 ----
        Button takeAll = BagWindowBuilder.MakeButton("TakeAll", b, BagWindowBuilder.LanternButtonColor, BagWindowBuilder.TextColor, out Text takeAllText);
        BagWindowBuilder.Place(takeAll.gameObject, 520f, 616f, 360f, 58f);
        takeAllText.fontSize = 24;
        BagWindowBuilder.AttachKey(takeAllText, "corpse.takeAll");
        Button close = BagWindowBuilder.MakeButton("Close", b, BagWindowBuilder.LeatherDark, BagWindowBuilder.TextColor, out Text closeText);
        BagWindowBuilder.Place(close.gameObject, 956f, 616f, 120f, 58f);
        BagWindowBuilder.AttachKey(closeText, "inventory.close");

        // ---- 덮개 (가죽) + 버클 끈 + 이름표: 몸통보다 나중에 만들어 위에 그린다 ----
        GameObject flap = BagWindowBuilder.MakeSliced("Flap", bag.transform, HudSprites.BagPanel, BagWindowBuilder.LeatherColor, false);
        BagWindowBuilder.Place(flap, 40f, 0f, WindowSize.x - 80f, 96f);
        GameObject flapStitch = BagWindowBuilder.MakeStitch("Stitch", flap.transform, BagWindowBuilder.StitchLight);
        BagWindowBuilder.Inset(flapStitch, 10f);
        BagWindowBuilder.MakeStrap(bag.transform, "LeftStrap", 250f);
        BagWindowBuilder.MakeStrap(bag.transform, "RightStrap", WindowSize.x - 250f - 46f);
        GameObject patch = BagWindowBuilder.MakeSliced("TitlePatch", bag.transform, HudSprites.Panel, BagWindowBuilder.LabelPatch, false);
        BagWindowBuilder.Place(patch, (WindowSize.x - 360f) * 0.5f, 16f, 360f, 62f);
        GameObject patchStitch = BagWindowBuilder.MakeStitch("Stitch", patch.transform, new Color(0.35f, 0.24f, 0.16f, 0.35f));
        BagWindowBuilder.Inset(patchStitch, 4f);
        Text title = BagWindowBuilder.MakeLabel("Title", patch.transform, "corpse.title", 36, BagWindowBuilder.InkColor, TextAnchor.MiddleCenter);
        BagWindowBuilder.Stretch(title.rectTransform);

        // ---- 연결 ----
        EditorAssetUtility.SetReference(window, "panelRoot", panel);
        EditorAssetUtility.SetReference(window, "authority", authority);
        EditorAssetUtility.SetReference(window, "inventory", inventory);
        EditorAssetUtility.SetReferenceArray(window, "toolSlots", toolSlots);
        EditorAssetUtility.SetReferenceArray(window, "lootSlots", lootSlots);
        EditorAssetUtility.SetReference(window, "detailIcon", detailIcon);
        EditorAssetUtility.SetReference(window, "detailName", detailName);
        EditorAssetUtility.SetReference(window, "detailCount", detailCount);
        EditorAssetUtility.SetReference(window, "detailDescription", detailDescription);
        EditorAssetUtility.SetReference(window, "takeButton", takeButton);
        EditorAssetUtility.SetReference(window, "takeAllButton", takeAll);
        EditorAssetUtility.SetReference(window, "closeButton", close);
        EditorAssetUtility.SetReference(window, "mySackText", mySack);

        panel.SetActive(false);
        return window;
    }

    private static BagItemSlot[] MakeRow(Transform parent, string namePrefix, int count, float y)
    {
        BagItemSlot[] slots = new BagItemSlot[count];
        for (int i = 0; i < count; i++)
        {
            slots[i] = BagWindowBuilder.MakeItemSlot(namePrefix + i, parent);
            BagWindowBuilder.Place(slots[i].gameObject, 44f + i * (BagWindowBuilder.SlotSize + BagWindowBuilder.SlotGap), y,
                BagWindowBuilder.SlotSize, BagWindowBuilder.SlotSize);
        }
        return slots;
    }

    // 설명 쪽지 (가방 창과 같은 종이 꼬리표, 오른쪽 위)
    private static Transform BuildDetailTag(Transform parent, out Image icon, out Text nameText, out Text countText,
        out Text description, out Button take)
    {
        GameObject tagShadow = BagWindowBuilder.MakeSliced("DetailTagShadow", parent, HudSprites.Panel, BagWindowBuilder.PaperShadow, false);
        BagWindowBuilder.Place(tagShadow, 476f, 64f, 600f, TagHeight);
        tagShadow.transform.localRotation = Quaternion.Euler(0f, 0f, -0.6f);
        GameObject tag = BagWindowBuilder.MakeSliced("DetailTag", parent, HudSprites.Panel, BagWindowBuilder.PaperColor, false);
        BagWindowBuilder.Place(tag, 476f, 58f, 600f, TagHeight);
        tag.transform.localRotation = Quaternion.Euler(0f, 0f, -0.6f);
        Transform t = tag.transform;

        GameObject iconBack = BagWindowBuilder.MakeSliced("IconBack", t, HudSprites.Panel, new Color(0.35f, 0.24f, 0.20f, 0.12f), false);
        BagWindowBuilder.Place(iconBack, 44f, 30f, 110f, 110f);
        GameObject iconObject = BagWindowBuilder.MakeImage("Icon", iconBack.transform, null, Color.white, false);
        BagWindowBuilder.Inset(iconObject, 12f);
        icon = iconObject.GetComponent<Image>();

        nameText = BagWindowBuilder.MakeText("Name", t, 40, BagWindowBuilder.InkColor, TextAnchor.MiddleLeft, 22);
        BagWindowBuilder.Place(nameText.gameObject, 176f, 30f, 394f, 54f);
        countText = BagWindowBuilder.MakeText("Count", t, 26, BagWindowBuilder.InkSoft, TextAnchor.MiddleLeft, 16);
        BagWindowBuilder.Place(countText.gameObject, 178f, 90f, 392f, 34f);

        GameObject rule = BagWindowBuilder.MakeImage("Rule", t, null, new Color(0.35f, 0.24f, 0.16f, 0.25f), false);
        BagWindowBuilder.Place(rule, 40f, 152f, 520f, 2f);

        description = BagWindowBuilder.MakeText("Description", t, 25, BagWindowBuilder.InkColor, TextAnchor.UpperLeft, 15);
        BagWindowBuilder.Place(description.gameObject, 44f, 164f, 516f, 70f);

        take = BagWindowBuilder.MakeButton("Take", t, BagWindowBuilder.UseColor, new Color(0.97f, 0.93f, 0.86f, 1f), out Text takeText);
        BagWindowBuilder.Place(take.gameObject, 600f - 34f - 200f, TagHeight - 62f - 16f, 200f, 62f);
        BagWindowBuilder.AttachKey(takeText, "corpse.take");
        return t;
    }
}
