// =============================================================================
// ExileVoteBuilder.cs  (에디터 전용)
// 역할: 야영지 추방 투표를 만든다.
//   1) Build: 서버 역할(ExileVoteAuthority, RewardSystem 오브젝트)과 화면 안내(투표 띠, 길 잃은 자 한 줄)
//   2) AttachVoteStones: 캠프마다 이미 있는 투표 돌판(VoteStone)에 ExileVoteStone을 붙인다
//   3) AddToAvatarPrefab: 네트워크 대원 프리팹에 통로·"이 대원에게 한 표"·추방 표시 천을 붙인다
// 붙이는 곳: 붙이지 않는다. MirageRoleBuilder(1), ExpeditionMapBuilder(2), NetworkSetupBuilder(3)가 부른다.
// =============================================================================
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class ExileVoteBuilder
{
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Character/MaskCrew";

    // ---------------------------------------------------------------- 1) 서버 역할 + 화면

    public static ExileVoteAuthority Build(GameObject systemObject, RewardAuthority rewards, Transform hud)
    {
        ExileVoteAuthority authority = systemObject.AddComponent<ExileVoteAuthority>();
        EditorAssetUtility.SetReference(authority, "rewards", rewards);
        if (hud == null)
        {
            return authority;
        }

        // 투표 띠: 화면 가운데 기준 위 390px (위에서 86~214px), 560 x 128, 세 줄. 자리 이유는 ExileVoteView 머리말.
        // 폭 560: HUD는 높이 기준이라 16:10 화면은 가로가 1728로 줄어 오른쪽 위 의뢰·신기루 칸(폭 520)이 x 1178까지 온다.
        // 띠가 그보다 넓으면 겹친다. 설명 줄은 두 줄까지 쓰게 높이를 52로 둔다.
        RectTransform panel = HudStyle.MakePanel("ExileVoteBanner", hud);
        panel.anchorMin = new Vector2(0.5f, 0.5f);
        panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = new Vector2(0f, 390f);
        panel.sizeDelta = new Vector2(560f, 128f);
        Text title = MakeText("Title", panel, new Vector2(0f, -6f), new Vector2(520f, 36f), 28, TestMapMaterials.HexColor("#F1DDC2"));
        Text detail = MakeText("Detail", panel, new Vector2(0f, -42f), new Vector2(520f, 52f), 20, TestMapMaterials.HexColor("#D8C3A5"));
        Text counts = MakeText("Counts", panel, new Vector2(0f, -96f), new Vector2(520f, 26f), 20, TestMapMaterials.HexColor("#E8C9A0"));

        // 길 잃은 자 한 줄: 오른쪽 위, 신기루 두 줄(위에서 128~192px) 바로 아래 196~228px
        GameObject lostObject = new GameObject("ExileLostStatus", typeof(RectTransform));
        lostObject.transform.SetParent(hud, false);
        RectTransform lostRect = lostObject.GetComponent<RectTransform>();
        lostRect.anchorMin = new Vector2(1f, 1f);
        lostRect.anchorMax = new Vector2(1f, 1f);
        lostRect.pivot = new Vector2(1f, 1f);
        lostRect.anchoredPosition = new Vector2(-30f, -196f);
        lostRect.sizeDelta = new Vector2(520f, 32f);
        Text lost = lostObject.AddComponent<Text>();
        StyleText(lost, 22, TextAnchor.UpperRight, TestMapMaterials.HexColor("#B9B3C9")); // 차분한 잿빛 보라 (밤 그늘 색)
        lostObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);

        ExileVoteView view = hud.gameObject.AddComponent<ExileVoteView>(); // 띠를 끄고 켜야 해서 띠 밖(HUD)에 붙인다
        EditorAssetUtility.SetReference(view, "authority", authority);
        EditorAssetUtility.SetReference(view, "banner", panel.gameObject);
        EditorAssetUtility.SetReference(view, "titleText", title);
        EditorAssetUtility.SetReference(view, "detailText", detail);
        EditorAssetUtility.SetReference(view, "countsText", counts);
        EditorAssetUtility.SetReference(view, "lostStatusText", lost);
        EditorAssetUtility.SetReference(authority, "view", view);
        panel.gameObject.SetActive(false);
        lostObject.SetActive(false);
        return authority;
    }

    private static Text MakeText(string name, RectTransform parent, Vector2 topCenter, Vector2 size, int fontSize, Color color)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = topCenter;
        rect.sizeDelta = size;
        Text text = textObject.AddComponent<Text>();
        StyleText(text, fontSize, TextAnchor.MiddleCenter, color);
        return text;
    }

    private static void StyleText(Text text, int fontSize, TextAnchor alignment, Color color)
    {
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // HudStyle이 나중에 게임 글꼴로 바꾼다
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.resizeTextForBestFit = true; // 긴 번역도 칸 안에 (잘리거나 겹치면 안 된다)
        text.resizeTextMinSize = 14;
        text.resizeTextMaxSize = fontSize;
        text.color = color;
        text.raycastTarget = false;
    }

    // ---------------------------------------------------------------- 2) 캠프 돌판

    /// <summary>씬의 모든 투표 돌판(VoteStone)에 ExileVoteStone을 붙인다. 후보 목록은 뒤의 만들기 도구가 다시 모은다.</summary>
    public static int AttachVoteStones(Transform world)
    {
        ExileVoteAuthority authority = Object.FindFirstObjectByType<ExileVoteAuthority>();
        if (authority == null || world == null)
        {
            return 0;
        }
        int count = 0;
        foreach (Transform child in world.GetComponentsInChildren<Transform>(true))
        {
            if (child.name != "VoteStone" || child.GetComponent<ExileVoteStone>() != null)
            {
                continue;
            }
            // 손 짚는 곳: 돌판 윗면 조금 앞 (돌판 높이 1m, 앞면 +z)
            GameObject hand = new GameObject("HandSpot");
            hand.transform.SetParent(child, false);
            hand.transform.localPosition = new Vector3(0f, 0.95f, 0.06f);
            ExileVoteStone stone = child.gameObject.AddComponent<ExileVoteStone>();
            EditorAssetUtility.SetReference(stone, "authority", authority);
            EditorAssetUtility.SetReference(stone, "handSpot", hand.transform);
            SerializedObject so = new SerializedObject(stone);
            so.FindProperty("interactRange").floatValue = 2.0f; // 돌판 앞 조약돌 줄 뒤에서도 닿게
            so.ApplyModifiedPropertiesWithoutUndo();
            count++;
        }
        Debug.Log("[추방 투표] 투표 돌판 " + count + "곳에 연결했습니다 (중간 야영지에서만 열린다).");
        return count;
    }

    // ---------------------------------------------------------------- 3) 네트워크 대원 프리팹

    /// <summary>
    /// 대원 프리팹에 추방 투표 통로, "이 대원에게 한 표", 추방 표시 천을 붙인다.
    /// 유령 겉모습(GhostVisualBuilder)을 만든 뒤에 불러야 천이 유령에 복사되지 않는다.
    /// </summary>
    public static void AddToAvatarPrefab(GameObject root, Transform visual)
    {
        root.AddComponent<ExileVoteNetworkChannel>();

        // 가리키는 곳: 가슴 높이. 대원 기준점은 몸 한가운데(발 -1.1m)라 0.35m 위가 가슴이다.
        GameObject point = new GameObject("VotePointAt");
        point.transform.SetParent(root.transform, false);
        point.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        ExileVoteTarget target = root.AddComponent<ExileVoteTarget>();
        EditorAssetUtility.SetReference(target, "pointAt", point.transform);
        SerializedObject so = new SerializedObject(target);
        so.FindProperty("interactRange").floatValue = 2.6f; // 모닥불 둘레에 둘러선 동료를 가리킬 수 있는 거리
        so.ApplyModifiedPropertiesWithoutUndo();

        BuildCountTag(root.transform);

        Transform head = visual.Find("UpperBody/Head");
        if (head == null)
        {
            Debug.LogWarning("[추방 투표] 대원 머리(Visual/UpperBody/Head)를 못 찾아 표시 천을 만들지 않았습니다.");
            return;
        }
        GameObject markRoot = new GameObject("ExileMark");
        markRoot.transform.SetParent(head, false);
        ExileMarkView mark = markRoot.AddComponent<ExileMarkView>();
        GameObject shroud = BuildShroud(markRoot.transform);
        EditorAssetUtility.SetReference(mark, "shroud", shroud);
        shroud.SetActive(false);
    }

    // 머리 위 받은 표 수: 후드 꼭대기(기준점 +1.1m) 위 0.45m에 뜨는 작은 월드 캔버스.
    // 머리(Head) 아래가 아니라 대원 뿌리에 붙인다: 걸음마다 흔들리는 머리를 따라가면 숫자가 출렁여 읽기 어렵다.
    // 글자는 게임 글꼴(Jua), 판은 어두운 반투명 (밤에도 읽히고 번쩍이지 않게).
    private static void BuildCountTag(Transform root)
    {
        GameObject tagHolder = new GameObject("VoteCountTag");
        tagHolder.transform.SetParent(root, false);
        ExileVoteCountTag tag = tagHolder.AddComponent<ExileVoteCountTag>();

        GameObject canvasObject = new GameObject("TagCanvas", typeof(RectTransform), typeof(Canvas));
        canvasObject.transform.SetParent(tagHolder.transform, false);
        canvasObject.transform.localPosition = new Vector3(0f, 1.55f, 0f);
        canvasObject.transform.localScale = Vector3.one * 0.01f; // 캔버스 1칸 = 1cm
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(110f, 52f);
        Image back = canvasObject.AddComponent<Image>();
        back.color = new Color(0.10f, 0.08f, 0.08f, 0.62f);
        back.raycastTarget = false;

        GameObject textObject = new GameObject("Count", typeof(RectTransform));
        textObject.transform.SetParent(canvasObject.transform, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(6f, 2f);
        textRect.offsetMax = new Vector2(-6f, -2f);
        Text text = textObject.AddComponent<Text>();
        StyleText(text, 36, TextAnchor.MiddleCenter, TestMapMaterials.HexColor("#F1DDC2"));
        text.font = HudStyle.LoadFont();
        text.raycastTarget = false;

        EditorAssetUtility.SetReference(tag, "tagRoot", canvasObject);
        EditorAssetUtility.SetReference(tag, "countText", text);
        canvasObject.SetActive(false);
    }

    // 해진 검은 천: 두건 뒤쪽 절반을 덮고 양옆으로 찢어진 자락이 늘어진다.
    // 왜 뒤쪽만: 가면 위 장식(귀, 뿔, 해 문장)이 두건 앞·위에 있어서 덮으면 뚫고 나온다. 아래는 배낭 위 침낭과 닿지 않게 짧게 자른다.
    // 모양은 녹여 붙이는 메시(MonsterBlobMesh)로 만든다: 껍데기 = 큰 타원 - 안쪽 구. 그래서 구멍 없는 닫힌 메시가 된다
    // (CLAUDE.md 11번 "메시는 모두 닫힌 모양"). 두건(반지름 0.4)과 1.5cm 떨어져 서로 뚫지 않는다.
    private static GameObject BuildShroud(Transform parent)
    {
        Vector3 hood = new Vector3(0f, 0f, -0.05f); // 두건 가운데 (MaskCrewCharacterBuilder.BuildHead)
        MonsterBlobMesh cloth = new MonsterBlobMesh(0.01f, 0.012f);
        cloth.Ellipsoid(hood + new Vector3(0f, 0.005f, -0.01f), new Vector3(0.455f, 0.45f, 0.455f), Vector3.zero, 0);
        cloth.Carve(hood, 0.415f);                                    // 속을 파내 3~4cm 두께 천으로
        cloth.Carve(new Vector3(0f, 0.15f, 0.5f), 0.6f);              // 앞·위(가면과 장식 자리)를 비운다
        cloth.Carve(new Vector3(0f, -5.08f, -0.05f), 5f);             // 아래를 거의 평평하게 자른다 (두건 가운데보다 8cm 아래)
        // 찢어진 단: 아랫단을 몇 군데 물어뜯은 듯 파낸다
        cloth.Carve(new Vector3(0.18f, -0.08f, -0.42f), 0.05f);
        cloth.Carve(new Vector3(-0.26f, -0.07f, -0.36f), 0.045f);
        cloth.Carve(new Vector3(-0.05f, -0.06f, -0.46f), 0.035f);
        cloth.Carve(new Vector3(0.36f, -0.02f, -0.2f), 0.04f);
        Mesh mesh = cloth.Build("Blob_ExileShroud", 1, Vector3.up, 4f);

        // 양옆으로 늘어진 찢어진 자락: 따로 만든다 (위의 파내기가 자락까지 잘라 버리지 않게).
        // 천 아랫단 바깥에서 시작해 어깨 위에서 끝난다 (두건 겉면과 3mm 이상 떨어지고, 팔·목도리에 닿지 않는다).
        MonsterBlobMesh tails = new MonsterBlobMesh(0.008f, 0.01f);
        tails.Capsule(new Vector3(0.43f, -0.05f, -0.12f), new Vector3(0.47f, -0.2f, -0.1f), 0.033f, 0.012f, 0);
        tails.Capsule(new Vector3(-0.425f, -0.05f, -0.16f), new Vector3(-0.46f, -0.18f, -0.17f), 0.028f, 0.01f, 0);
        tails.Capsule(new Vector3(-0.33f, -0.06f, -0.33f), new Vector3(-0.37f, -0.16f, -0.36f), 0.022f, 0.008f, 0);
        Mesh tailMesh = tails.Build("Blob_ExileShroudTails", 1, Vector3.up, 4f);

        Texture2D fabric = ProceduralTextureLibrary.GetFabric();
        // 잿빛 쪽빛: 대원 옷의 바랜 염료색들보다 확 어둡고 채도가 낮아 멀리서도 눈에 띈다 (눈 피로 규칙: 번쩍임 없음)
        Material material = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Crew_ExileShroud",
            TestMapMaterials.HexColor("#2C2A33"), 0.05f, fabric);
        GameObject shroud = NatureDecorator.CreateMeshObject("Shroud", parent, mesh, material, Vector3.zero, Quaternion.identity, Vector3.one, local: true);
        shroud.layer = 2; // Ignore Raycast: 카메라 벽 검사에서 대원 조각을 뺀다 (다른 대원 조각과 같게)
        GameObject tailObject = NatureDecorator.CreateMeshObject("ShroudTails", shroud.transform, tailMesh, material, Vector3.zero, Quaternion.identity, Vector3.one, local: true);
        tailObject.layer = 2;
        tailObject.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 작은 부품은 그림자를 끈다 (비용)
        return shroud;
    }
}
