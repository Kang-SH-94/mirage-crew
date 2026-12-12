// =============================================================================
// LootShapeBuilder.cs  (에디터 전용)
// 역할: 땅에서 줍는 보물 네 종류의 모양을 만든다. 진짜 보물과 환각 속 가짜 보물이 이 함수 하나로 만들어진다.
//         옛 동전       : 흙에 반쯤 묻혀 옆으로 쓰러진 작은 흙 항아리, 입구에서 쏟아진 동전 더미
//         탐험가 주머니 : 부러진 지팡이 옆에 떨어진 가죽 주머니, 동전 두 닢이 흘러나옴
//         원석          : 단단한 바위의 갈라진 틈에서 자라 나온 육각기둥 결정 다발 + 바위 밑의 떨어진 결정 부스러기
//         우상 조각     : 흙에서 비스듬히 솟은 작은 금빛 조각상 (몸통·얼굴·눈·관이 보인다)
// 읽기 규칙 (테스트 지적 "보물이 왜 돌이랑 합쳐져 있어?"): 보물은 한눈에 "줍는 물건"으로 보여야 한다.
//   울퉁불퉁한 덩어리 하나(돌처럼 보임)로 만들지 않는다. 사람이 만든 물건(항아리, 동전, 조각상)이나
//   자연에서 자란 모양(결정은 각진 기둥 + 뾰족한 끝)이 분명하게 보이게 하고, 받침(흙·바위)과 색·모양이 확실히 다르게 한다.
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
        // 옆으로 쓰러져 반쯤 묻힌 작은 흙 항아리 (길이 22cm). 입구가 앞(+Z)을 본다. 주워 가도 항아리는 남는다.
        Material clay = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Map_Clay",
            TestMapMaterials.HexColor("#9C6B4E"), 0.15f, null);
        Mesh mound = NatureMeshLibrary.GetLumpySphere("Lumpy_DirtMound", 1, 0.12f, 31);
        Place(setting, "DirtMound", mound, m.path, new Vector3(0f, -0.02f, -0.12f), new Vector3(0f, 20f, 0f), new Vector3(0.2f, 0.06f, 0.18f));
        Mesh potBody = NatureMeshLibrary.GetTaperedCylinder("Taper_PotBody", 0.085f, 0.06f, 0.18f, 10);
        Mesh potRim = ProceduralMeshLibrary.GetTorus("Torus_PotRim", 0.06f, 0.014f, 12, 6);
        // 몸통 바닥이 뒤(-Z), 입구가 앞(+Z). X축으로 90도 눕히면 +Y(입구)가 +Z를 본다. 아래 1/3은 땅속.
        Place(setting, "PotBody", potBody, clay, new Vector3(0f, 0.04f, -0.2f), new Vector3(90f, 0f, 0f), Vector3.one);
        Place(setting, "PotRim", potRim, clay, new Vector3(0f, 0.04f, -0.02f), new Vector3(90f, 0f, 0f), Vector3.one);
        // 입구 안쪽 어둠 (비어 있는 항아리 속)
        Mesh hole = NatureMeshLibrary.GetLumpySphere("Lumpy_Gem", 0, 0f, 1);
        Place(setting, "PotMouth", hole, m.trapHole, new Vector3(0f, 0.04f, -0.035f), Vector3.zero, new Vector3(0.05f, 0.05f, 0.01f));

        // 입구에서 앞으로 쏟아진 동전: 쌓인 세 닢 + 흩어진 다섯 닢 + 모로 선 한 닢. 금빛이라 흙·항아리와 확실히 다르다.
        visual.localPosition = new Vector3(0f, 0.008f, 0.1f);
        Mesh coin = NatureMeshLibrary.GetTaperedCylinder("Taper_Coin", 0.045f, 0.045f, 0.012f, 12);
        Place(visual, "CoinStack", coin, m.treasure, new Vector3(-0.02f, 0f, 0f), new Vector3(0f, 0f, 0f), Vector3.one);
        Place(visual, "CoinStack", coin, m.treasure, new Vector3(-0.012f, 0.012f, 0.008f), new Vector3(0f, 30f, 0f), Vector3.one);
        Place(visual, "CoinStack", coin, m.treasure, new Vector3(-0.025f, 0.024f, 0.004f), new Vector3(3f, 60f, 2f), Vector3.one);
        Vector3[] spots =
        {
            new Vector3(0.09f, 0f, 0.05f), new Vector3(-0.1f, 0f, 0.08f), new Vector3(0.05f, 0f, 0.14f),
            new Vector3(0.12f, 0f, -0.05f), new Vector3(-0.08f, 0f, -0.04f),
        };
        for (int i = 0; i < spots.Length; i++)
        {
            Place(visual, "Coin", coin, m.treasure, spots[i], new Vector3(i * 3f - 6f, i * 47f, 4f - i * 2f), Vector3.one);
        }
        // 모로 선 동전 (굴러가다 흙에 꽂혔다). 아래 1/3은 흙속
        Place(visual, "CoinOnEdge", coin, m.treasure, new Vector3(0.02f, 0.03f, 0.2f), new Vector3(0f, 25f, 80f), Vector3.one);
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

        // 바위 윗면 앞쪽의 갈라진 틈: 어두운 홈. 결정은 이 틈에서 자라 나왔다.
        Mesh crack = NatureMeshLibrary.GetLumpySphere("Lumpy_DirtMound", 1, 0.12f, 31);
        Place(setting, "Crack", crack, m.trapHole, new Vector3(0.04f, 0.37f, 0.2f), new Vector3(-35f, 10f, 0f), new Vector3(0.15f, 0.025f, 0.1f));

        // 바위 밑에 떨어진 작은 결정 부스러기와 돌 조각 (주워 가도 남는다: "여기서 캐 갔다"는 흔적)
        Material gem = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Map_RoughGem",
            TestMapMaterials.HexColor("#7FA39C"), 0.6f, null);
        AddCrystal(setting, gem, new Vector3(0.32f, -0.01f, 0.36f), new Vector3(70f, 20f, 0f), 0.012f, 0.04f);
        AddCrystal(setting, gem, new Vector3(-0.2f, -0.01f, 0.42f), new Vector3(80f, -60f, 0f), 0.01f, 0.03f);
        Mesh chip = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_A", 1, 0.16f, 21);
        Place(setting, "RockChip", chip, m.boulder, new Vector3(0.18f, 0.01f, 0.44f), new Vector3(0f, 40f, 0f), new Vector3(0.05f, 0.03f, 0.04f));
        Place(setting, "RockChip", chip, m.boulder, new Vector3(-0.32f, 0.01f, 0.3f), new Vector3(0f, 110f, 0f), new Vector3(0.04f, 0.025f, 0.035f));

        // 틈에서 자라 나온 결정 다발: 육각기둥 + 뾰족한 끝. 한 뿌리에서 부채꼴로 퍼진다 (진짜 수정 군집처럼).
        // 뿌리 1/4만 틈 속에 있고 나머지는 바위 밖으로 확실히 나와 있다. 돌덩이처럼 둥글지 않게 각지게.
        // 색은 채도를 낮춘 청록 (오래 봐도 눈이 편하게). 광택은 은은하게.
        visual.localPosition = new Vector3(0.04f, 0.37f, 0.2f);
        AddCrystal(visual, gem, new Vector3(0f, -0.02f, 0f), new Vector3(18f, 0f, -6f), 0.032f, 0.2f);
        AddCrystal(visual, gem, new Vector3(0.04f, -0.02f, -0.01f), new Vector3(10f, 30f, -38f), 0.024f, 0.15f);
        AddCrystal(visual, gem, new Vector3(-0.04f, -0.02f, 0.01f), new Vector3(24f, -20f, 34f), 0.022f, 0.13f);
        AddCrystal(visual, gem, new Vector3(0.01f, -0.02f, 0.03f), new Vector3(48f, 10f, 8f), 0.018f, 0.1f);
    }

    // 결정 하나: 육각기둥 몸통 + 육각 뿔 끝. basePosition은 뿌리(아래 끝), euler는 뻗는 방향(+Y를 돌린 것).
    private static void AddCrystal(Transform parent, Material material, Vector3 basePosition, Vector3 euler, float radius, float length)
    {
        Transform crystal = CreateGroup("Crystal", parent);
        crystal.localPosition = basePosition;
        crystal.localRotation = Quaternion.Euler(euler);
        float bodyLength = length * 0.72f;
        float tipLength = length - bodyLength;
        // 메시는 1 크기로 만들고 크기는 배율로 준다 (같은 메시를 여러 결정이 같이 써서 메모리 절약)
        Mesh body = NatureMeshLibrary.GetTaperedCylinder("Taper_CrystalBody", 1f, 0.92f, 1f, 6);
        Mesh tip = ProceduralMeshLibrary.GetCone("Cone_CrystalTip", 0.92f, 1f, 6);
        Place(crystal, "Body", body, material, Vector3.zero, Vector3.zero, new Vector3(radius, bodyLength, radius));
        Place(crystal, "Tip", tip, material, new Vector3(0f, bodyLength + tipLength * 0.5f, 0f), new Vector3(0f, 30f, 0f), new Vector3(radius, tipLength, radius));
    }

    // ---------------------------------------------------------------- 우상 조각

    private static void BuildIdolFragment(Transform visual, Transform setting, TestMapMaterials m)
    {
        // 둘레의 흙: 파묻혔다가 비에 드러난 느낌. 납작한 판 하나 대신 작은 흙더미 + 흙덩이 몇 개 (평평한 돌처럼 보이지 않게)
        Mesh mound = NatureMeshLibrary.GetLumpySphere("Lumpy_DirtMound", 1, 0.12f, 31);
        Place(setting, "DirtMound", mound, m.path, new Vector3(0f, -0.03f, 0f), new Vector3(0f, 70f, 0f), new Vector3(0.18f, 0.07f, 0.16f));
        Mesh clod = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_A", 1, 0.16f, 21);
        for (int i = 0; i < 3; i++)
        {
            float angle = i * 2.1f + 0.5f;
            Place(setting, "DirtClod", clod, m.path, new Vector3(Mathf.Cos(angle) * 0.24f, 0f, Mathf.Sin(angle) * 0.24f),
                new Vector3(0f, i * 60f, 0f), new Vector3(0.05f, 0.03f, 0.045f));
        }

        // 작은 금빛 조각상 (보이는 키 약 30cm). 아래 몸통은 흙에 묻히고, 비스듬히 솟아 있다.
        // 둥근 덩어리 하나로 만들면 돌처럼 보여서(테스트 지적) 몸통·머리·눈·관을 따로 만들어 "사람 모양"이 읽히게 한다.
        visual.localPosition = new Vector3(0f, -0.04f, 0f);
        visual.localRotation = Quaternion.Euler(18f, 0f, -12f);
        Mesh body = NatureMeshLibrary.GetTaperedCylinder("Taper_IdolBody", 0.075f, 0.055f, 0.2f, 8);
        Place(visual, "Body", body, m.treasure, Vector3.zero, Vector3.zero, Vector3.one);
        Mesh band = ProceduralMeshLibrary.GetTorus("Torus_IdolBelt", 0.066f, 0.01f, 14, 6);
        Place(visual, "Belt", band, m.treasure, new Vector3(0f, 0.12f, 0f), Vector3.zero, Vector3.one);
        // 머리: 매끈한 공 (울퉁불퉁하지 않게). 얼굴은 앞(+Z)
        Mesh head = NatureMeshLibrary.GetLumpySphere("Lumpy_IdolHeadSmooth", 2, 0.01f, 13);
        Place(visual, "Head", head, m.treasure, new Vector3(0f, 0.27f, 0f), Vector3.zero, new Vector3(0.068f, 0.078f, 0.066f));
        // 뚫린 눈 두 개 (어두운 홈): 멀리서도 "얼굴"로 읽힌다. 대원들의 가면과 닮은 옛 유물
        Mesh eye = NatureMeshLibrary.GetLumpySphere("Lumpy_Gem", 0, 0f, 1);
        Place(visual, "Eye", eye, m.trapHole, new Vector3(-0.024f, 0.285f, 0.058f), Vector3.zero, new Vector3(0.014f, 0.01f, 0.01f));
        Place(visual, "Eye", eye, m.trapHole, new Vector3(0.024f, 0.285f, 0.058f), Vector3.zero, new Vector3(0.014f, 0.01f, 0.01f));
        Mesh nose = ProceduralMeshLibrary.GetCone("Cone_IdolNose", 0.012f, 0.03f, 6);
        Place(visual, "Nose", nose, m.treasure, new Vector3(0f, 0.265f, 0.07f), new Vector3(90f, 0f, 0f), Vector3.one);
        // 관: 머리 위 뾰족한 장식 세 개 (가운데가 높다)
        Mesh crown = ProceduralMeshLibrary.GetCone("Cone_IdolCrown", 0.018f, 0.06f, 6);
        Place(visual, "Crown", crown, m.treasure, new Vector3(0f, 0.37f, 0f), Vector3.zero, Vector3.one);
        Place(visual, "Crown", crown, m.treasure, new Vector3(-0.035f, 0.35f, 0f), new Vector3(0f, 0f, 22f), Vector3.one * 0.8f);
        Place(visual, "Crown", crown, m.treasure, new Vector3(0.035f, 0.35f, 0f), new Vector3(0f, 0f, -22f), Vector3.one * 0.8f);
        // 가슴에 모은 두 팔
        Mesh arm = NatureMeshLibrary.GetTaperedCylinder("Taper_IdolArm", 0.016f, 0.014f, 0.09f, 6);
        Place(visual, "Arm", arm, m.treasure, new Vector3(-0.065f, 0.18f, 0.02f), new Vector3(60f, 0f, -60f), Vector3.one);
        Place(visual, "Arm", arm, m.treasure, new Vector3(0.065f, 0.18f, 0.02f), new Vector3(60f, 0f, 60f), Vector3.one);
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
