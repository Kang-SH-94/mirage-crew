// =============================================================================
// LootShapeBuilder.cs  (에디터 전용)
// 역할: 땅에서 줍는 보물 네 종류의 모양을 만든다. 진짜 보물과 환각 속 가짜 보물이 이 함수 하나로 만들어진다.
//         옛 동전       : 작은 흙더미에 반쯤 묻힌 동전 몇 닢
//         탐험가 주머니 : 부러진 지팡이 옆에 떨어진 가죽 주머니, 동전 두 닢이 흘러나옴
//         원석          : 단단한 바위 윗면 틈에서 삐져나온 연한 청록 원석 조각
//         우상 조각     : 땅에 반쯤 묻혀 기울어진 금빛 우상 머리
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder가 불러 쓴다.
//
// 구조 (환각 시스템이 그대로 쓸 수 있게):
//   루트(기준점 = 땅 표면, 닿는 범위 Trigger, TreasurePickup)
//     ├ Visual  : 줍는 보물 자체. 흔들림·사라짐·손으로 빨려 들어가기는 이것만 움직인다.
//     └ Setting : 흙더미, 바위, 지팡이. 주워 가도 그 자리에 남는다 ("여기 뭔가 있었다"는 흔적).
//
// 그래픽 규칙 (CLAUDE.md 11번): 공중에 뜨지 않고 땅·바위에 박혀 있다. 크기는 2m 캐릭터 손에 맞춘다.
// 반짝임은 금빛 재질의 은은한 광택뿐이다 (깜빡임, 번쩍임 없음). 탐험하다 "어? 저기 뭐 있다" 정도로 보이게.
// =============================================================================
using UnityEditor;
using UnityEngine;

public static class LootShapeBuilder
{
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Map/Props"; // 지역과 상관없는 소품 (예전 파스텔 색이 다시 쓰이지 않게 새 폴더)

    /// <summary>
    /// 보물 하나를 만든다. 루트 위치를 땅 표면에 두면 된다.
    /// </summary>
    public static GameObject Create(LootKind kind, string name, Transform parent, TestMapMaterials materials)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        Transform visual = CreateGroup("Visual", root.transform);
        Transform setting = CreateGroup("Setting", root.transform);

        switch (kind)
        {
            case LootKind.OldCoins: BuildOldCoins(visual, setting, materials); break;
            case LootKind.ExplorerPouch: BuildExplorerPouch(visual, setting, materials); break;
            case LootKind.RoughGem: BuildRoughGem(visual, setting, materials); break;
            default: BuildIdolFragment(visual, setting, materials); break;
        }

        // 닿는 범위 (가짜 보물은 몸이 여기 닿으면 환각 쪽이 판정한다). 땅 위 낮은 곳만 감싼다.
        SphereCollider trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.25f, 0f);
        trigger.radius = 0.45f;
        if (kind == LootKind.RoughGem)
        {
            // 원석은 단단한 바위(반지름 약 0.45m)에 박혀 있어 몸이 그 안까지 못 들어간다. 바위 둘레에 서면 닿게 넓힌다.
            trigger.radius = 0.8f;
        }

        TreasurePickup pickup = root.AddComponent<TreasurePickup>();
        EditorAssetUtility.SetReference(pickup, "visual", visual);
        // 원석·우상 조각은 가방에 들어가는 보물, 동전·주머니는 바로 골드 (진짜·가짜 모두 모양 기준으로 똑같이)
        SerializedObject serializedPickup = new SerializedObject(pickup);
        serializedPickup.FindProperty("goesToBag").boolValue = !LootKindInfo.PaysGoldImmediately(kind);
        serializedPickup.ApplyModifiedPropertiesWithoutUndo();
        return root;
    }

    // ---------------------------------------------------------------- 옛 동전

    private static void BuildOldCoins(Transform visual, Transform setting, TestMapMaterials m)
    {
        // 낮은 흙더미 (지름 60cm, 높이 7cm). 반은 땅속.
        Mesh mound = NatureMeshLibrary.GetLumpySphere("Lumpy_DirtMound", 1, 0.12f, 31);
        Place(setting, "DirtMound", mound, m.path, new Vector3(0f, 0f, 0f), new Vector3(0f, 20f, 0f), new Vector3(0.3f, 0.07f, 0.25f));

        // 동전 다섯 닢. 흙더미 꼭대기 근처에 비스듬히 박혀 일부는 흙에 묻혀 있다.
        visual.localPosition = new Vector3(0f, 0.05f, 0f);
        Mesh coin = NatureMeshLibrary.GetTaperedCylinder("Taper_Coin", 0.045f, 0.045f, 0.012f, 12);
        Vector3[] spots =
        {
            new Vector3(0f, 0f, 0f), new Vector3(0.07f, -0.01f, 0.03f), new Vector3(-0.06f, -0.015f, 0.05f),
            new Vector3(0.02f, -0.02f, -0.07f), new Vector3(-0.08f, -0.025f, -0.04f),
        };
        Vector3[] tilts =
        {
            new Vector3(12f, 0f, 8f), new Vector3(-25f, 40f, 15f), new Vector3(35f, 80f, -10f),
            new Vector3(-15f, 130f, 30f), new Vector3(50f, 10f, 20f),
        };
        for (int i = 0; i < spots.Length; i++)
        {
            Place(visual, "Coin", coin, m.treasure, spots[i], tilts[i], Vector3.one);
        }
    }

    // ---------------------------------------------------------------- 탐험가 주머니

    private static void BuildExplorerPouch(Transform visual, Transform setting, TestMapMaterials m)
    {
        // 부러진 지팡이: 땅에 누워 있다 (높이의 절반이 땅에 닿게). 길이 0.8m.
        Mesh stick = NatureMeshLibrary.GetTaperedCylinder("Taper_WalkingStick", 0.025f, 0.02f, 0.8f, 8);
        Place(setting, "BrokenStick", stick, m.bark, new Vector3(-0.35f, 0.02f, -0.2f), new Vector3(0f, 35f, 88f), Vector3.one);
        Mesh pebble = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        Place(setting, "Pebble", pebble, m.boulder, new Vector3(0.22f, 0.02f, 0.12f), new Vector3(0f, 60f, 0f), Vector3.one * 0.07f);

        // 가죽 주머니: 바닥이 눌려 땅에 앉아 있다. 입구를 묶은 끈.
        Material leather = EditorAssetUtility.CreateOrLoadPhotoMaterial(MaterialFolder, "M_Map_Leather", "leather",
            TestMapMaterials.HexColor("#B89A84"), 0.25f, 1f, 0.8f);
        Mesh pouch = NatureMeshLibrary.GetLumpySphere("Lumpy_Pouch", 1, 0.05f, 9);
        Place(visual, "Pouch", pouch, leather, new Vector3(0f, 0.07f, 0f), new Vector3(0f, 0f, 12f), new Vector3(0.13f, 0.09f, 0.11f));
        Mesh tie = ProceduralMeshLibrary.GetTorus("Torus_PouchTie", 0.04f, 0.012f, 14, 6);
        Place(visual, "Tie", tie, m.rope, new Vector3(0.015f, 0.15f, 0f), new Vector3(0f, 0f, 12f), Vector3.one);

        // 입구에서 흘러나온 동전 두 닢 (땅에 납작하게)
        Mesh coin = NatureMeshLibrary.GetTaperedCylinder("Taper_Coin", 0.045f, 0.045f, 0.012f, 12);
        Place(visual, "SpilledCoin", coin, m.treasure, new Vector3(0.16f, 0.002f, 0.04f), new Vector3(0f, 30f, 4f), Vector3.one);
        Place(visual, "SpilledCoin", coin, m.treasure, new Vector3(0.22f, 0.002f, -0.04f), new Vector3(0f, 70f, -6f), Vector3.one);
    }

    // ---------------------------------------------------------------- 원석

    private static void BuildRoughGem(Transform visual, Transform setting, TestMapMaterials m)
    {
        // 무릎 높이 바위 (지름 약 0.9m). 아래쪽 1/3은 땅에 묻혀 있다. 단단한 바위라 몸이 뚫고 지나가지 않는다.
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        GameObject rockObject = Place(setting, "Rock", rock, m.boulder, new Vector3(0f, 0.12f, 0f), new Vector3(0f, 15f, 0f), new Vector3(0.45f, 0.32f, 0.4f));
        NatureDecorator.AddSolidCollider(rockObject);

        // 바위 윗면 앞쪽의 갈라진 틈: 어두운 홈 (원석이 "바위에서 자라 나왔다"로 읽히게, 바위 속에 파묻혀 보이지 않게)
        Mesh crack = NatureMeshLibrary.GetLumpySphere("Lumpy_DirtMound", 1, 0.12f, 31);
        Place(setting, "Crack", crack, m.trapHole, new Vector3(0.04f, 0.37f, 0.2f), new Vector3(-35f, 10f, 0f), new Vector3(0.13f, 0.02f, 0.09f));

        // 틈에서 원석 조각 세 개가 바깥(앞·위)으로 확실히 삐져나와 있다. 반 이상이 바위 밖에 보인다.
        // (예전엔 옆구리 표면에 붙어 대부분 바위 속에 묻혀, 돌과 겹친 것처럼 보였다 → 테스트 지적)
        // 색은 채도를 낮춘 청록 (오래 봐도 눈이 편하게). 광택은 은은하게.
        Material gem = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Map_RoughGem",
            TestMapMaterials.HexColor("#7FA39C"), 0.6f, null);
        Mesh shard = NatureMeshLibrary.GetLumpySphere("Lumpy_Gem", 0, 0f, 1);
        visual.localPosition = new Vector3(0.04f, 0.39f, 0.2f);
        Place(visual, "Shard", shard, gem, new Vector3(0f, 0.06f, 0.02f), new Vector3(35f, 0f, -12f), new Vector3(0.06f, 0.14f, 0.06f));
        Place(visual, "Shard", shard, gem, new Vector3(0.07f, 0.035f, 0f), new Vector3(30f, 30f, -40f), new Vector3(0.04f, 0.1f, 0.04f));
        Place(visual, "Shard", shard, gem, new Vector3(-0.06f, 0.03f, 0.01f), new Vector3(25f, -20f, 35f), new Vector3(0.035f, 0.085f, 0.035f));
    }

    // ---------------------------------------------------------------- 우상 조각

    private static void BuildIdolFragment(Transform visual, Transform setting, TestMapMaterials m)
    {
        // 둘레의 흙: 파묻혔다가 비에 드러난 느낌
        Mesh mound = NatureMeshLibrary.GetLumpySphere("Lumpy_DirtMound", 1, 0.12f, 31);
        Place(setting, "DirtRing", mound, m.path, Vector3.zero, new Vector3(0f, 70f, 0f), new Vector3(0.28f, 0.05f, 0.28f));

        // 기울어진 금빛 머리 (지름 약 26cm). 가운데가 땅 높이 근처라 절반쯤 묻혀 있다.
        visual.localPosition = new Vector3(0f, 0.05f, 0f);
        visual.localRotation = Quaternion.Euler(25f, 0f, -18f);
        Mesh head = NatureMeshLibrary.GetLumpySphere("Lumpy_IdolHead", 1, 0.04f, 13);
        Place(visual, "Head", head, m.treasure, Vector3.zero, Vector3.zero, new Vector3(0.12f, 0.14f, 0.11f));
        // 뾰족한 관 장식 하나와 코 (가면 원정대의 가면과 닮은 옛 유물이라는 느낌)
        Mesh crown = ProceduralMeshLibrary.GetCone("Cone_IdolCrown", 0.04f, 0.1f, 8);
        Place(visual, "Crown", crown, m.treasure, new Vector3(0f, 0.12f, 0f), Vector3.zero, Vector3.one);
        Mesh nose = ProceduralMeshLibrary.GetCone("Cone_IdolNose", 0.02f, 0.05f, 6);
        Place(visual, "Nose", nose, m.treasure, new Vector3(0f, -0.01f, 0.1f), new Vector3(90f, 0f, 0f), Vector3.one);
    }

    // ---------------------------------------------------------------- 도움 함수

    private static Transform CreateGroup(string name, Transform parent)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        return group;
    }

    private static GameObject Place(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition, Vector3 localEuler, Vector3 scale)
    {
        return NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, Quaternion.Euler(localEuler), scale, local: true);
    }
}
