// =============================================================================
// CampActivityBuilder.cs  (에디터 전용)
// 역할: 중간 야영지에서만 할 수 있는 일 네 가지를 만든다.
//         1) 모닥불 쉬기 (CampfireRest)      2) 지도 탁자 (CampMapTable)
//         3) 보급 상자 (CampSupplyBox)        4) 기록 돌 (CampRecordStone)
//         + 보물 상인 저울지기 (TraderNpc, 모양은 TraderNpcBuilder)
//       그리고 가방 기능(InventoryUiBuilder: 가방, 랜턴 연료, 가방 창, 안내 글자)을 플레이어와 화면에 붙인다.
// 사용법: 원정 맵 빌더(ExpeditionMapBuilder)가 보상 시스템을 만든 직후 Build()를 한 번 부른다.
//
// 자리 (모닥불 기준 반지름 5.8m): 돌 광장 가장자리(4.6m)와 선돌(7m) 사이의 빈 곳이다.
//   천막(남서), 상자 더미(남동), 봉화(북동), 남북 길을 피해 고른 각도:
//     지도 탁자 150도, 보급 상자 -10도, 기록 돌 190도, 저울지기 20도(반지름 5.0m) (각도는 +x 방향에서 위(+z)쪽으로 돈다).
//   모두 모닥불을 바라보고 서 있어서 사람이 불 쪽에서 다가가면 정면이 보인다.
//
// 모양 (CLAUDE.md 11번): 단순 도형을 그대로 쓰지 않는다. 둥근 모서리 판자(틈과 높이 차이), 벌어진 다리, 쇠 띠,
//   처진 종이, 울퉁불퉁한 돌, 모서리를 누르는 돌을 쓴다. 모두 땅에 닿는 곳에 받침돌이나 묻힘을 둔다.
// =============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class CampActivityBuilder
{
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Map/Props";
    private const string MeshFolder = "Assets/_Project/Art/Meshes/Generated/Camp";

    private const float PropRadius = 5.8f;        // 모닥불에서 물건까지 거리 (m)
    private const float TableAngle = 150f;
    private const float SupplyAngle = -10f;
    private const float StoneAngle = 190f;
    // 저울지기(보물 상인): 보급 상자와 봉화 사이. 키가 크고 등에 지게를 져서 선돌(7m)과 떨어지게 조금 안쪽(5.0m)에 선다.
    // 선돌(22.5도, 7m)과 지게 뒤 끝 사이 약 1.2m, 보급 상자와 약 2.9m, 봉화와 약 3.6m 떨어진다.
    private const float TraderAngle = 20f;
    private const float TraderRadius = 5.0f;

    // 번호 시작값: 야영지 i의 기록 돌 번호 = StoneIdBase + i. 한 번 정하면 바꾸지 않는다 (저장 파일이 이 번호로 돌을 구분한다)
    private const int StoneIdBase = 1;

    private static Material paper;
    private static Material carving;
    private static Material oilGlass;

    /// <summary>
    /// 야영지(siteName 오브젝트가 world 아래에 있어야 한다)마다 네 가지를 만들고 가방 기능을 붙인다.
    /// camps[i]와 siteNames[i]와 materials[i]는 같은 야영지다.
    /// </summary>
    public static void Build(Transform world, ExpeditionCampSiteBuilder[] camps, string[] siteNames, TestMapMaterials[] materials,
        GameObject player, Transform hud, RewardAuthority rewards)
    {
        paper = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Camp_Paper", TestMapMaterials.HexColor("#CDBB92"), 0.05f, ProceduralTextureLibrary.GetFabric());
        carving = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Camp_Carving", TestMapMaterials.HexColor("#2C2724"), 0.05f, null);
        oilGlass = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Camp_OilGlass", TestMapMaterials.HexColor("#8A5A2B"), 0.55f, null);

        InventoryUiBuilder.Result ui = SharedPlayerKitBuilder.EnsureBag(player, hud); // 가방은 모든 맵 공통 (SharedPlayerKitBuilder)
        HallucinationView view = Object.FindFirstObjectByType<HallucinationView>();

        for (int i = 0; i < camps.Length; i++)
        {
            Transform site = world.Find(siteNames[i]);
            if (site == null)
            {
                Debug.LogError("[CampActivityBuilder] 야영지 오브젝트를 찾지 못했습니다: " + siteNames[i]);
                continue;
            }
            Transform activities = new GameObject("CampActivities").transform;
            activities.SetParent(site, false);

            Vector3 fire = camps[i].GatherCenter;
            BuildFireRest(activities, site, fire, materials[i]);
            BuildMapTable(activities, camps[i], materials[i], fire, view, ui.campMap, i + 1); // 중간 캠프 i = 모이는 곳 i + 1
            BuildSupplyBox(activities, camps[i], materials[i], fire, ui.supplyMenu);
            BuildTrader(activities, camps[i], fire, ui.traderMenu);
            BuildRecordStone(activities, camps[i], materials[i], fire, StoneIdBase + i);
        }

        // 상호작용 후보를 다시 모은다 (보상 시스템이 먼저 모았기 때문에 새로 만든 물체가 빠져 있다)
        PlayerInteractor interactor = player.GetComponent<PlayerInteractor>();
        if (interactor != null)
        {
            Interactable[] all = Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            EditorAssetUtility.SetReferenceArray(interactor, "candidates", all);
        }
    }

    // ---------------------------------------------------------------- 1) 모닥불 쉬기

    private static void BuildFireRest(Transform parent, Transform site, Vector3 fire, TestMapMaterials m)
    {
        GameObject rest = new GameObject("CampfireRest");
        rest.transform.SetParent(parent, false);
        rest.transform.position = fire;
        CampfireRest component = rest.AddComponent<CampfireRest>();
        SetFloat(component, "interactRange", 2.6f); // 둘레 의자(2.3m) 위치까지 닿게
        // 이 빈 오브젝트에는 보이는 모양이 없다 (모닥불 몸은 캠프 빌더가 따로 만든다).
        // 모양으로 조준 범위를 재면 "보이는 모양이 없는" 경고가 뜨므로, 불 둘레에서 앉은 키~선 키를 직접 정한다.
        SerializedObject aim = new SerializedObject(component);
        aim.FindProperty("measureAimFromShape").boolValue = false;
        aim.FindProperty("aimBottom").floatValue = -0.1f;
        aim.FindProperty("aimTop").floatValue = 1.2f;
        aim.FindProperty("aimRadius").floatValue = 1.0f;
        aim.ApplyModifiedPropertiesWithoutUndo();

        // 나무 조각을 불에 던져 넣는 동작: 손이 뻗는 목표 점(불 위 0.5m)과 날아가는 나무 조각 모양 (평소엔 꺼 둔다)
        Transform reachPoint = new GameObject("TossTarget").transform;
        reachPoint.SetParent(rest.transform, false);
        reachPoint.localPosition = new Vector3(0f, 0.5f, 0f);
        Transform wood = new GameObject("TossedWood").transform;
        wood.SetParent(rest.transform, false);
        Part("PlankA", wood, RegionMeshKit.Box(new Vector3(0.42f, 0.035f, 0.1f)), m.plankLight, Vector3.zero, Quaternion.identity, Vector3.one, false);
        Part("PlankB", wood, RegionMeshKit.Box(new Vector3(0.34f, 0.035f, 0.09f)), m.plankLight, new Vector3(0.03f, 0.03f, 0.02f), Quaternion.Euler(0f, 35f, 5f), Vector3.one, false);
        wood.gameObject.SetActive(false);
        EditorAssetUtility.SetReference(component, "tossTarget", reachPoint);
        EditorAssetUtility.SetReference(component, "tossedWood", wood);

        // 캠프 빌더가 만든 모닥불 빛 (Camp/Campfire/FireLight)
        Transform fireLight = site.Find("Camp/Campfire/FireLight");
        if (fireLight != null)
        {
            EditorAssetUtility.SetReference(component, "fireLight", fireLight.GetComponent<Light>());
        }
        else
        {
            Debug.LogWarning("[CampActivityBuilder] 모닥불 빛(Camp/Campfire/FireLight)을 찾지 못했습니다. 불이 세져도 밝기는 그대로입니다.");
        }
    }

    // ---------------------------------------------------------------- 2) 지도 탁자

    private static void BuildMapTable(Transform parent, ExpeditionCampSiteBuilder camp, TestMapMaterials m, Vector3 fire, HallucinationView view,
        CampMapWindow mapWindow, int waypointIndex)
    {
        GameObject table = PlaceRoot("MapTable", parent, camp, fire, TableAngle, out Vector3 ground);
        System.Random random = new System.Random(31);

        const float topY = 0.9f;
        // 상판: 판자 다섯 장 (장마다 높이와 각도가 아주 조금 달라서 손으로 짠 느낌, 사이에 틈)
        Mesh plank = ProceduralMeshLibrary.GetRoundedBox("CampTablePlank", new Vector3(1.7f, 0.05f, 0.17f), 0.014f, 2);
        for (int i = 0; i < 5; i++)
        {
            float z = (i - 2) * 0.185f;
            Material mat = i % 2 == 0 ? m.plankLight : m.plankDark;
            Vector3 pos = new Vector3(0f, topY - 0.025f + (float)(random.NextDouble() - 0.5) * 0.008f, z);
            Quaternion rot = Quaternion.Euler(0f, (float)(random.NextDouble() - 0.5) * 1.2f, 0f);
            Part("Plank", table.transform, plank, mat, pos, rot, Vector3.one, true);
        }
        // 상판 밑 가로대 둘 (판자를 붙잡는다)
        Mesh cleat = ProceduralMeshLibrary.GetRoundedBox("CampTableCleat", new Vector3(0.07f, 0.06f, 0.9f), 0.015f, 2);
        Part("Cleat", table.transform, cleat, m.plankDark, new Vector3(-0.62f, topY - 0.08f, 0f), Quaternion.identity, Vector3.one, false);
        Part("Cleat", table.transform, cleat, m.plankDark, new Vector3(0.62f, topY - 0.08f, 0f), Quaternion.identity, Vector3.one, false);

        // 다리 네 개: 아래가 굵고 바깥으로 5도 벌어진다. 땅에 2cm 박힌다.
        Mesh leg = NatureMeshLibrary.GetTaperedCylinder("CampTableLeg", 0.05f, 0.036f, 0.9f, 8);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 pos = new Vector3(sx * 0.72f, -0.02f, sz * 0.36f);
                Quaternion rot = Quaternion.Euler(sz * -5f, 0f, sx * 5f);
                Part("Leg", table.transform, leg, m.bark, pos, rot, Vector3.one, true);
            }
        }
        // 다리 사이 아래 가로대 (앞뒤 두 줄)
        Mesh bar = ProceduralMeshLibrary.GetRoundedBox("CampTableBar", new Vector3(1.38f, 0.045f, 0.045f), 0.012f, 2);
        Part("Bar", table.transform, bar, m.bark, new Vector3(0f, 0.28f, 0.37f), Quaternion.identity, Vector3.one, false);
        Part("Bar", table.transform, bar, m.bark, new Vector3(0f, 0.28f, -0.37f), Quaternion.identity, Vector3.one, false);

        // 지도 종이: 가운데가 살짝 처지고 네 귀퉁이가 말려 올라간다. 종이에 원정 지도 그림(세 지역, 길, 캠프 천막, 탈출구 가위표)을
        // 입힌다 (CampRouteMapTexture). 예전에는 빈 종이에 선 세 개라 "지도 내용이 아무것도 없어 보였다" (테스트 지적).
        Material routeMap = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Camp_RouteMap", Color.white, 0.05f, CampRouteMapTexture.Get());
        Mesh sheet = BuildSagSheet("CampMapSheet", 1.1f, 0.72f, 12, 8);
        Part("MapSheet", table.transform, sheet, routeMap, new Vector3(0f, topY + 0.004f, 0f), Quaternion.Euler(0f, 4f, 0f), Vector3.one, false);
        Mesh ring = ProceduralMeshLibrary.GetTorus("CampMapCompass", 0.05f, 0.005f, 16, 6);
        Part("Compass", table.transform, ring, carving, new Vector3(-0.62f, topY + 0.02f, -0.3f), Quaternion.identity, Vector3.one, false); // 종이 밖 상판 위 나침반

        // 종이 귀퉁이를 누르는 돌 네 개 (바람에 날리지 않게)
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        float[] cx = { -0.5f, 0.5f, -0.5f, 0.5f };
        float[] cz = { -0.32f, -0.32f, 0.32f, 0.32f };
        for (int i = 0; i < 4; i++)
        {
            Part("CornerStone", table.transform, stone, m.boulder, new Vector3(cx[i], topY + 0.012f, cz[i]),
                Quaternion.Euler(0f, i * 61f, 0f), new Vector3(0.055f, 0.03f, 0.05f), false);
        }

        // 충돌체 (상판 + 다리를 감싸는 상자) 와 상호작용
        BoxCollider box = table.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, topY * 0.5f, 0f);
        box.size = new Vector3(1.7f, topY, 0.95f);

        GameObject spot = new GameObject("MapSpot");
        spot.transform.SetParent(table.transform, false);
        spot.transform.localPosition = new Vector3(0f, topY + 0.03f, 0.05f);

        CampMapTable component = table.AddComponent<CampMapTable>();
        SetFloat(component, "interactRange", 2.2f);
        EditorAssetUtility.SetReference(component, "view", view);
        EditorAssetUtility.SetReference(component, "mapSpot", spot.transform);
        EditorAssetUtility.SetReference(component, "mapWindow", mapWindow);
        SerializedObject serialized = new SerializedObject(component);
        serialized.FindProperty("waypointIndex").intValue = waypointIndex;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------------------------------------------------------- 3) 보급 상자

    private static void BuildSupplyBox(Transform parent, ExpeditionCampSiteBuilder camp, TestMapMaterials m, Vector3 fire, SupplyBoxMenu menu)
    {
        GameObject box = PlaceRoot("SupplyBox", parent, camp, fire, SupplyAngle, out Vector3 ground);
        Material iron = RegionMeshKit.IronMaterial();
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);

        // 받침돌 둘: 상자가 땅의 습기에 닿지 않게 괴어 놓는다 (땅에 닿는 곳의 표시)
        Part("FootStone", box.transform, stone, m.boulder, new Vector3(-0.38f, 0.03f, 0f), Quaternion.Euler(0f, 20f, 0f), new Vector3(0.2f, 0.07f, 0.34f), true);
        Part("FootStone", box.transform, stone, m.boulder, new Vector3(0.38f, 0.03f, 0f), Quaternion.Euler(0f, -35f, 0f), new Vector3(0.2f, 0.07f, 0.34f), true);

        // 몸통: 둥근 모서리 상자 + 쇠 띠 셋
        Mesh body = ProceduralMeshLibrary.GetRoundedBox("CampSupplyBody", new Vector3(1.1f, 0.44f, 0.68f), 0.025f, 2);
        Part("Body", box.transform, body, m.crateWood, new Vector3(0f, 0.1f + 0.22f, 0f), Quaternion.identity, Vector3.one, true);
        Mesh bodyBand = ProceduralMeshLibrary.GetRoundedBox("CampSupplyBodyBand", new Vector3(0.07f, 0.46f, 0.7f), 0.012f, 2);
        for (int i = -1; i <= 1; i++)
        {
            Part("Band", box.transform, bodyBand, iron, new Vector3(i * 0.4f, 0.32f, 0f), Quaternion.identity, Vector3.one, false);
        }

        // 뚜껑: 뒤쪽 위 모서리가 경첩 (Lid 오브젝트의 기준점). 앞쪽이 들린다.
        GameObject lid = new GameObject("Lid");
        lid.transform.SetParent(box.transform, false);
        lid.transform.localPosition = new Vector3(0f, 0.54f, -0.34f);
        Mesh lidMesh = ProceduralMeshLibrary.GetRoundedBox("CampSupplyLid", new Vector3(1.12f, 0.14f, 0.7f), 0.03f, 2);
        Part("LidBoard", lid.transform, lidMesh, m.plankDark, new Vector3(0f, 0.06f, 0.35f), Quaternion.identity, Vector3.one, true);
        Mesh lidBand = ProceduralMeshLibrary.GetRoundedBox("CampSupplyLidBand", new Vector3(0.07f, 0.16f, 0.72f), 0.012f, 2);
        for (int i = -1; i <= 1; i++)
        {
            Part("LidBand", lid.transform, lidBand, iron, new Vector3(i * 0.4f, 0.06f, 0.35f), Quaternion.identity, Vector3.one, false);
        }
        // 잠금판 (앞면 가운데)
        Mesh lockPlate = ProceduralMeshLibrary.GetRoundedBox("CampSupplyLock", new Vector3(0.13f, 0.15f, 0.03f), 0.01f, 2);
        Part("LockPlate", box.transform, lockPlate, iron, new Vector3(0f, 0.46f, 0.355f), Quaternion.identity, Vector3.one, false);

        // 옆에 놓인 것: 팔리는 물건을 보여 준다 (기름병 둘, 던질 돌 더미). 땅에 닿는 곳은 모두 바닥에 앉힌다.
        Mesh bottle = NatureMeshLibrary.GetTaperedCylinder("CampOilBottle", 0.055f, 0.032f, 0.22f, 10);
        Part("OilBottle", box.transform, bottle, oilGlass, new Vector3(-0.78f, 0f, 0.22f), Quaternion.identity, Vector3.one, true);
        Part("OilBottle", box.transform, bottle, oilGlass, new Vector3(-0.92f, 0f, 0.08f), Quaternion.Euler(0f, 0f, 78f), Vector3.one, true);
        Mesh cork = NatureMeshLibrary.GetTaperedCylinder("CampOilCork", 0.026f, 0.026f, 0.04f, 8);
        Part("Cork", box.transform, cork, m.bark, new Vector3(-0.78f, 0.22f, 0.22f), Quaternion.identity, Vector3.one, false);
        for (int i = 0; i < 3; i++)
        {
            float angle = i * 2.1f;
            Vector3 pos = new Vector3(0.85f + Mathf.Cos(angle) * 0.09f, 0.045f + (i == 2 ? 0.07f : 0f), 0.2f + Mathf.Sin(angle) * 0.09f);
            Part("ThrowStone", box.transform, stone, m.boulder, pos, Quaternion.Euler(0f, i * 80f, 0f), new Vector3(0.075f, 0.055f, 0.07f), true);
        }

        // 충돌체와 상호작용
        BoxCollider collider = box.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, 0.32f, 0f);
        collider.size = new Vector3(1.15f, 0.64f, 0.72f);

        CampSupplyBox component = box.AddComponent<CampSupplyBox>();
        SetFloat(component, "interactRange", 2.1f);
        EditorAssetUtility.SetReference(component, "menu", menu);
        EditorAssetUtility.SetReference(component, "lid", lid.transform);
    }

    // ---------------------------------------------------------------- 3-2) 저울지기 (보물 상인)

    // 보물은 보급 상자가 아니라 사람(저울지기)에게 판다 (2026-12-13 사용자: "보급상자에서 보물을 파는 건 이상하다",
    // "야영지에서 팔 수 있게 하되 NPC를 만들어 줘"). 모양과 몸짓은 TraderNpcBuilder / TraderNpc가 맡는다.
    private static void BuildTrader(Transform parent, ExpeditionCampSiteBuilder camp, Vector3 fire, TraderSellMenu menu)
    {
        GameObject trader = PlaceRoot("Trader", parent, camp, fire, TraderAngle, out _, TraderRadius);
        TraderNpcBuilder.Build(trader, menu);
    }

    // ---------------------------------------------------------------- 4) 기록 돌

    private static void BuildRecordStone(Transform parent, ExpeditionCampSiteBuilder camp, TestMapMaterials m, Vector3 fire, int stoneId)
    {
        GameObject root = PlaceRoot("RecordStone", parent, camp, fire, StoneAngle, out Vector3 ground);
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);

        // 서 있는 돌판: 둥근 모서리 상자(앞면이 반듯해서 표시를 새길 수 있다) + 위쪽을 깨뜨린 울퉁불퉁한 덩어리. 아래 0.12m는 땅에 박힌다.
        Mesh slab = ProceduralMeshLibrary.GetRoundedBox("CampRecordSlab", new Vector3(0.95f, 1.35f, 0.34f), 0.07f, 3);
        Part("Slab", root.transform, slab, m.cliffRock, new Vector3(0f, 1.35f * 0.5f - 0.12f, 0f), Quaternion.Euler(-2f, 0f, 1.5f), Vector3.one, true);
        Part("BrokenTop", root.transform, stone, m.cliffRock, new Vector3(0.18f, 1.22f, -0.01f), Quaternion.Euler(8f, 20f, -12f), new Vector3(0.36f, 0.2f, 0.17f), true);

        // 밑동을 받치는 돌 넷 (땅에 반쯤 묻힌다)
        Vector3[] basePos = { new Vector3(-0.42f, 0.05f, 0.14f), new Vector3(0.38f, 0.05f, 0.16f), new Vector3(0.05f, 0.04f, 0.26f), new Vector3(0.1f, 0.05f, -0.2f) };
        Vector3[] baseSize = { new Vector3(0.24f, 0.13f, 0.2f), new Vector3(0.22f, 0.12f, 0.18f), new Vector3(0.2f, 0.09f, 0.14f), new Vector3(0.26f, 0.14f, 0.2f) };
        for (int i = 0; i < 4; i++)
        {
            Part("BaseStone", root.transform, stone, m.boulder, basePos[i], Quaternion.Euler(0f, i * 53f, 0f), baseSize[i], true);
        }

        // 새기는 면 (앞면). 표시 네 가지는 미리 만들어 두고 CampRecordStone이 켜고 끈다.
        Transform face = new GameObject("CarveFace").transform;
        face.SetParent(root.transform, false);
        face.localPosition = new Vector3(0f, 0.85f, 0.175f);
        GameObject[] shapes =
        {
            BuildCircleMark(face), BuildTriangleMark(face), BuildCrossMark(face), BuildDiamondMark(face),
        };
        for (int i = 0; i < shapes.Length; i++)
        {
            shapes[i].SetActive(false);
        }

        // 바닥에 놓인 끌과 망치 (이 돌에 무엇을 하는 곳인지 알려 준다)
        Mesh handle = NatureMeshLibrary.GetTaperedCylinder("CampChiselHandle", 0.016f, 0.014f, 0.2f, 8);
        Part("Chisel", root.transform, handle, m.plankDark, new Vector3(0.62f, 0.02f, 0.3f), Quaternion.Euler(0f, 0f, 90f) * Quaternion.Euler(0f, 25f, 0f), Vector3.one, false);
        Mesh mallet = ProceduralMeshLibrary.GetRoundedBox("CampMalletHead", new Vector3(0.11f, 0.07f, 0.07f), 0.015f, 2);
        Part("MalletHead", root.transform, mallet, m.bark, new Vector3(0.7f, 0.04f, 0.42f), Quaternion.Euler(0f, 40f, 0f), Vector3.one, false);

        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, 0.65f, 0f);
        collider.size = new Vector3(1f, 1.3f, 0.4f);

        CampRecordStone component = root.AddComponent<CampRecordStone>();
        SetFloat(component, "interactRange", 2.1f);
        SerializedObject serialized = new SerializedObject(component);
        serialized.FindProperty("stoneId").intValue = stoneId;
        SerializedProperty shapesProperty = serialized.FindProperty("markShapes");
        shapesProperty.arraySize = shapes.Length;
        for (int i = 0; i < shapes.Length; i++)
        {
            shapesProperty.GetArrayElementAtIndex(i).objectReferenceValue = shapes[i];
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorAssetUtility.SetReference(component, "carveSpot", face);
    }

    // 표시 네 가지. 앞면(+z 쪽)에 2cm 튀어나온 어두운 홈처럼 보이는 선으로 그린다. 크기 약 40cm.
    private static GameObject BuildCircleMark(Transform face)
    {
        GameObject mark = new GameObject("Mark_Circle");
        mark.transform.SetParent(face, false);
        Mesh ring = ProceduralMeshLibrary.GetTorus("CampMarkRing", 0.19f, 0.018f, 24, 6);
        // 도넛을 세워서(구멍이 앞뒤로) 앞면에 붙인다
        Part("Ring", mark.transform, ring, carving, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(1f, 0.5f, 1f), false);
        return mark;
    }

    private static GameObject BuildTriangleMark(Transform face)
    {
        GameObject mark = new GameObject("Mark_Triangle");
        mark.transform.SetParent(face, false);
        Vector2 top = new Vector2(0f, 0.2f);
        Vector2 left = new Vector2(-0.2f, -0.15f);
        Vector2 right = new Vector2(0.2f, -0.15f);
        MarkBar(mark.transform, top, left);
        MarkBar(mark.transform, left, right);
        MarkBar(mark.transform, right, top);
        return mark;
    }

    private static GameObject BuildCrossMark(Transform face)
    {
        GameObject mark = new GameObject("Mark_Cross");
        mark.transform.SetParent(face, false);
        MarkBar(mark.transform, new Vector2(-0.18f, -0.18f), new Vector2(0.18f, 0.18f));
        MarkBar(mark.transform, new Vector2(-0.18f, 0.18f), new Vector2(0.18f, -0.18f));
        return mark;
    }

    private static GameObject BuildDiamondMark(Transform face)
    {
        GameObject mark = new GameObject("Mark_Diamond");
        mark.transform.SetParent(face, false);
        Vector2 a = new Vector2(0f, 0.21f);
        Vector2 b = new Vector2(0.17f, 0f);
        Vector2 c = new Vector2(0f, -0.21f);
        Vector2 d = new Vector2(-0.17f, 0f);
        MarkBar(mark.transform, a, b);
        MarkBar(mark.transform, b, c);
        MarkBar(mark.transform, c, d);
        MarkBar(mark.transform, d, a);
        return mark;
    }

    // 두 점(돌 앞면 위의 가로 x, 세로 y) 사이를 잇는 홈 한 토막
    private static void MarkBar(Transform parent, Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float length = delta.magnitude + 0.03f; // 모서리에서 선이 끊겨 보이지 않게 조금 길게
        Mesh bar = ProceduralMeshLibrary.GetRoundedBox("CampMarkBar_" + Mathf.RoundToInt(length * 100f), new Vector3(length, 0.034f, 0.026f), 0.008f, 1);
        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        Vector2 middle = (from + to) * 0.5f;
        Part("Bar", parent, bar, carving, new Vector3(middle.x, middle.y, 0f), Quaternion.Euler(0f, 0f, angle), Vector3.one, false);
    }

    // ---------------------------------------------------------------- 도움 함수

    // 모닥불에서 PropRadius만큼 떨어진 자리에 루트를 만든다. 모닥불 쪽을 바라보게 하고, 높이는 땅에 맞춘다.
    private static GameObject PlaceRoot(string name, Transform parent, ExpeditionCampSiteBuilder camp, Vector3 fire, float angleDegrees, out Vector3 ground,
        float radius = PropRadius)
    {
        float radians = angleDegrees * Mathf.Deg2Rad;
        float x = fire.x + Mathf.Cos(radians) * radius;
        float z = fire.z + Mathf.Sin(radians) * radius;
        ground = new Vector3(x, camp.GetHeight(x, z), z);

        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        // 앞(+z)이 모닥불을 보게 한다. Atan2(dx, dz): z축 기준 각도
        float yaw = Mathf.Atan2(fire.x - x, fire.z - z) * Mathf.Rad2Deg;
        root.transform.SetPositionAndRotation(ground, Quaternion.Euler(0f, yaw, 0f));
        return root;
    }

    // 부품 하나를 지역 좌표로 놓는다. 작은 부품은 그림자를 끈다 (그림자 계산 비용, CLAUDE.md 1번).
    private static GameObject Part(string name, Transform parent, Mesh mesh, Material material, Vector3 localPosition, Quaternion localRotation,
        Vector3 localScale, bool castShadows)
    {
        GameObject part = NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, localRotation, localScale, true);
        part.GetComponent<MeshRenderer>().shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return part;
    }

    // 처진 종이: 가운데가 조금 내려앉고 네 귀퉁이가 위로 말린다. 점 간격이 촘촘하지 않아도 부드럽게 보인다.
    private static Mesh BuildSagSheet(string name, float width, float depth, int columns, int rows)
    {
        Vector3[] vertices = new Vector3[(columns + 1) * (rows + 1)];
        Vector2[] uvs = new Vector2[vertices.Length];
        for (int r = 0; r <= rows; r++)
        {
            for (int c = 0; c <= columns; c++)
            {
                float u = (float)c / columns;
                float v = (float)r / rows;
                float x = (u - 0.5f) * width;
                float z = (v - 0.5f) * depth;
                // 가장자리로 갈수록 위로 말린다 (말린 귀퉁이는 가장자리 거리의 4제곱으로 급하게)
                float edge = Mathf.Max(Mathf.Abs(u - 0.5f) * 2f, Mathf.Abs(v - 0.5f) * 2f);
                float curl = Mathf.Pow(edge, 4f) * 0.012f;
                float wave = Mathf.Sin(u * 7f) * Mathf.Cos(v * 5f) * 0.0025f;
                vertices[r * (columns + 1) + c] = new Vector3(x, curl + wave, z);
                uvs[r * (columns + 1) + c] = new Vector2(u, v);
            }
        }
        int[] triangles = new int[columns * rows * 6];
        int t = 0;
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < columns; c++)
            {
                int a = r * (columns + 1) + c;
                int b = a + 1;
                int d = a + columns + 1;
                int e = d + 1;
                // 위에서 봤을 때 시계 방향 = 위를 보는 면
                triangles[t++] = a; triangles[t++] = d; triangles[t++] = b;
                triangles[t++] = b; triangles[t++] = d; triangles[t++] = e;
            }
        }
        Mesh mesh = new Mesh { name = name };
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return EditorAssetUtility.SaveOrLoadMesh(MeshFolder, mesh);
    }

    private static void SetFloat(Object component, string fieldName, float value)
    {
        SerializedObject serialized = new SerializedObject(component);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError("[CampActivityBuilder] " + component.GetType().Name + "에 " + fieldName + " 칸이 없습니다.");
            return;
        }
        property.floatValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
