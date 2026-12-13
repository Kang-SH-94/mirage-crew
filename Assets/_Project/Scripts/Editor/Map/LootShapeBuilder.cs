// =============================================================================
// LootShapeBuilder.cs  (에디터 전용)
// 역할: 땅에서 줍는 보물 네 종류의 모양을 만든다. 진짜 보물과 환각 속 가짜 보물이 이 함수 하나로 만들어진다.
//         옛 동전       : 땅에 옆으로 쓰러진 작은 흙 항아리, 입구에서 쏟아진 동전 더미
//         탐험가 주머니 : 부러진 지팡이 옆에 떨어진 가죽 주머니, 동전 두 닢이 흘러나옴
//         원석          : 땅 위에 따로 놓인 육각기둥 결정 다발 (바위·흙 받침 없음)
//         우상 조각     : 땅 위에 똑바로 선 작은 금빛 조각상 (받침판·몸통·얼굴·눈·관이 보인다)
// 읽기 규칙 (테스트 지적 "보물이 왜 돌이랑 합쳐져 있어?"): 보물은 한눈에 "줍는 물건"으로 보여야 한다.
//   울퉁불퉁한 덩어리 하나(돌처럼 보임)로 만들지 않는다. 사람이 만든 물건(항아리, 동전, 조각상)이나
//   자연에서 자란 모양(결정은 각진 기둥 + 뾰족한 끝)이 분명하게 보이게 한다.
//   테스트 지적 2 ("흙이랑 합쳐진 모양은 쓰지 마"): 보물을 흙더미·바위 받침에 박거나 붙이지 않는다. 보물은 땅 위에 따로 놓인다.
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder가 불러 쓴다.
//
// 구조 (환각 시스템이 그대로 쓸 수 있게):
// 크기(2026-12 테스트 지적 "보물이 너무 작아 안 보여"): 종류마다 2.2~2.6배로 키운다. 우상 조각이 가장 크다 (LootHoldInfo).
//   루트(기준점 = 땅 표면, 닿는 범위 Trigger, TreasurePickup)
//     ├ Visual  : 줍는 보물 자체. 흔들림·사라짐·손으로 빨려 들어가기는 이것만 움직인다.
//     └ Setting : 쓰러진 항아리, 부러진 지팡이처럼 보물 옆에 따로 놓인 물건. 주워 가도 남는다 (흙더미·바위 받침은 두지 않는다).
//
// 그래픽 규칙 (CLAUDE.md 11번): 공중에 뜨지 않고 땅 위에 놓여 있다. 크기는 2m 캐릭터 손에 맞춘다.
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

        // 크기: 예전엔 20~40cm라 멀리서 안 보였다 (테스트 지적). 종류마다 다르게 키운다 (LootLogic의 LootHoldInfo 표).
        // visual 위치도 같은 배율로 옮겨서, 키운 모양 안에서 원래 배치(동전이 항아리 앞에 쏟아진 자리 등)가 유지된다.
        float worldScale = LootHoldInfo.GetWorldScale(kind);
        visual.localPosition *= worldScale;
        visual.localScale = Vector3.one * worldScale;
        setting.localScale = Vector3.one * worldScale;

        // 닿는 범위 (가짜 보물은 몸이 여기 닿으면 환각 쪽이 판정한다). 땅 위 낮은 곳만 감싼다. 보물이 커진 만큼 넓힌다.
        SphereCollider trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.25f * worldScale, 0f);
        trigger.radius = 0.45f * worldScale * 0.75f;

        TreasurePickup pickup = root.AddComponent<TreasurePickup>();
        EditorAssetUtility.SetReference(pickup, "visual", visual);
        // 원석·우상 조각은 가방에 들어가는 보물, 동전·주머니는 바로 골드 (진짜·가짜 모두 모양 기준으로 똑같이)
        SerializedObject serializedPickup = new SerializedObject(pickup);
        serializedPickup.FindProperty("goesToBag").boolValue = !LootKindInfo.PaysGoldImmediately(kind);
        serializedPickup.FindProperty("lootKind").enumValueIndex = (int)kind;
        serializedPickup.ApplyModifiedPropertiesWithoutUndo();
        // 중력: 게임이 시작할 때(가짜 보물은 나타날 때) 바로 아래 땅으로 내려앉는다. 맵 빌더가 잡은 자리 높이가
        // 실제 땅과 어긋나도(협곡 가장자리, 바뀐 지형) 공중에 뜨지 않는다 (2026-12-13 테스트: "아이템이 공중에 떠 있는 건 여전해").
        // 진짜·가짜 모두 같은 부품이라 놓인 모양으로는 구별되지 않는다.
        root.AddComponent<GravityDrop>();
        return root;
    }

    // ---------------------------------------------------------------- 옛 동전

    private static void BuildOldCoins(Transform visual, Transform setting, TestMapMaterials m)
    {
        // 땅 위에 옆으로 쓰러진 작은 흙 항아리 (길이 22cm). 입구가 앞(+Z)을 본다. 주워 가도 항아리는 남는다.
        // 흙더미에 묻지 않는다 (보물이 흙과 합쳐져 보이면 안 된다): 몸통 반지름만큼 올려 땅에 얹는다.
        Material clay = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Map_Clay",
            TestMapMaterials.HexColor("#9C6B4E"), 0.15f, null);
        // 항아리 모양 (디테일 원칙): 둥근 배 + 잘록한 목 + 말린 입술 + 양 어깨 작은 손잡이 + 배를 두른 색 띠 + 금 간 자국.
        // 옆으로 누워 있어 배가 땅에 닿고(중심 높이 = 배 반지름), 목·입구는 앞(+Z)을 본다.
        Material clayDark = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Map_ClayDark",
            TestMapMaterials.HexColor("#6E4634"), 0.15f, null);
        const float bellyRadius = 0.09f;
        float axisY = bellyRadius - 0.004f; // 4mm는 땅에 눌려 앉는다
        Mesh belly = NatureMeshLibrary.GetLumpySphere("Lumpy_PotBelly", 2, 0.015f, 41);
        Place(setting, "PotBelly", belly, clay, new Vector3(0f, axisY, -0.14f), Vector3.zero, new Vector3(bellyRadius, bellyRadius, 0.105f));
        // 목: 배 앞쪽에서 입구까지 (원기둥은 +Y로 서 있어 X축으로 90도 눕히면 +Z를 본다)
        Mesh neck = RegionMeshKit.Cylinder(0.05f, 0.043f, 0.06f, 12);
        Place(setting, "PotNeck", neck, clay, new Vector3(0f, axisY, -0.06f), new Vector3(90f, 0f, 0f), Vector3.one);
        // 말린 입술: 고리 메시는 XY 평면에 누워 있어 그대로 두면 +Z(입구 쪽)를 본다
        Mesh lip = ProceduralMeshLibrary.GetTorus("Torus_PotLip", 0.046f, 0.01f, 16, 6);
        Place(setting, "PotLip", lip, clay, new Vector3(0f, axisY, 0f), Vector3.zero, Vector3.one);
        // 입구 안쪽 어둠 (비어 있는 항아리 속)
        Mesh hole = NatureMeshLibrary.GetLumpySphere("Lumpy_Gem", 0, 0f, 1);
        Place(setting, "PotMouth", hole, m.trapHole, new Vector3(0f, axisY, -0.004f), Vector3.zero, new Vector3(0.038f, 0.038f, 0.008f));
        // 어깨 손잡이 두 개: 배와 목 사이 양옆의 작은 고리 (고리 면이 Z축을 따라 세워지게 Y축으로 90도)
        Mesh handle = ProceduralMeshLibrary.GetTorus("Torus_PotHandle", 0.022f, 0.006f, 12, 5);
        Place(setting, "PotHandle", handle, clay, new Vector3(-0.06f, axisY + 0.03f, -0.07f), new Vector3(0f, 90f, 30f), Vector3.one);
        Place(setting, "PotHandle", handle, clay, new Vector3(0.06f, axisY + 0.03f, -0.07f), new Vector3(0f, 90f, -30f), Vector3.one);
        // 배를 두른 진한 색 띠 (그려 넣은 무늬). 배 가장 굵은 곳을 감싼다
        Mesh band = ProceduralMeshLibrary.GetTorus("Torus_PotBand", bellyRadius * 0.995f, 0.004f, 24, 4);
        Place(setting, "PotBand", band, clayDark, new Vector3(0f, axisY, -0.11f), Vector3.zero, Vector3.one);
        // 금 간 자국: 배 윗면을 지나는 가는 어두운 선 두 줄
        Mesh crack = ProceduralMeshLibrary.GetRoundedBox("RBox_PotCrack", new Vector3(0.004f, 0.003f, 0.06f), 0.001f, 1);
        Place(setting, "PotCrack", crack, m.trapHole, new Vector3(0.02f, axisY + bellyRadius - 0.001f, -0.16f), new Vector3(0f, 20f, 0f), Vector3.one);
        Place(setting, "PotCrack", crack, m.trapHole, new Vector3(0.035f, axisY + bellyRadius - 0.006f, -0.2f), new Vector3(10f, -35f, -20f), Vector3.one * 0.7f);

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
        // 항아리 입구에 기대 선 동전 한 닢 (모로 서 있어 멀리서도 "동전"으로 읽힌다)
        Place(visual, "CoinOnEdge", coin, m.treasure, new Vector3(0.02f, 0.04f, -0.07f), new Vector3(-20f, 25f, 80f), Vector3.one);
    }

    // ---------------------------------------------------------------- 탐험가 주머니

    private static void BuildExplorerPouch(Transform visual, Transform setting, TestMapMaterials m)
    {
        // 부러진 지팡이: 땅에 누워 있다 (높이의 절반이 땅에 닿게). 길이 0.8m.
        Mesh stick = NatureMeshLibrary.GetTaperedCylinder("Taper_WalkingStick", 0.025f, 0.02f, 0.8f, 8);
        Place(setting, "BrokenStick", stick, m.bark, new Vector3(-0.35f, 0.02f, -0.2f), new Vector3(0f, 35f, 88f), Vector3.one);

        // 가죽 돈주머니: 끈으로 졸라맨 입구, 주름진 입구 천, 매듭과 늘어진 끈, 솔기, 덧댄 조각 (PouchBuilder).
        // 입구가 +X 쪽으로 기울어 그쪽으로 동전이 흘러나왔다.
        PouchBuilder.Build(visual, "Pouch", Vector3.zero, 0.12f, -12f, LeatherMaterial(), m.plankDark, m.rope, m.tentCanvas);

        // 입구에서 흘러나온 동전: 땅에 납작하게 누운 세 닢 + 주머니에 기대 선 한 닢 (입구에서 멀어질수록 드문드문)
        Mesh coin = NatureMeshLibrary.GetTaperedCylinder("Taper_Coin", 0.045f, 0.045f, 0.012f, 12);
        Place(visual, "SpilledCoin", coin, m.treasure, new Vector3(0.17f, 0.002f, 0.03f), new Vector3(0f, 30f, 4f), Vector3.one);
        Place(visual, "SpilledCoin", coin, m.treasure, new Vector3(0.24f, 0.002f, -0.05f), new Vector3(0f, 70f, -6f), Vector3.one);
        Place(visual, "SpilledCoin", coin, m.treasure, new Vector3(0.31f, 0.002f, 0.04f), new Vector3(0f, 110f, 3f), Vector3.one);
        Place(visual, "LeaningCoin", coin, m.treasure, new Vector3(0.135f, 0.035f, -0.02f), new Vector3(0f, 10f, 62f), Vector3.one);
    }

    // ---------------------------------------------------------------- 원석

    private static void BuildRoughGem(Transform visual, Transform setting, TestMapMaterials m)
    {
        // 땅 위에 따로 놓인 결정 다발 하나 (바위·흙 받침 없음 — 테스트 지적: 흙·바위와 합쳐진 모양은 돌처럼 보인다).
        // 굵은 육각기둥 몇 개가 한 뿌리에서 부채꼴로 퍼지고, 옆으로 누운 결정 하나가 다발을 받쳐 땅에 앉아 보이게 한다.
        // 색은 채도를 낮춘 청록 (오래 봐도 눈이 편하게). 광택은 은은하게. 다 주워 가면 자리에 아무것도 남지 않는다.
        Material gem = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Map_RoughGem",
            TestMapMaterials.HexColor("#7FA39C"), 0.6f, null);
        visual.localPosition = Vector3.zero;
        // 뿌리 결정들: 뿌리(아래 끝)를 땅에서 1cm 아래에 두어 떠 보이지 않게 한다
        AddCrystal(visual, gem, new Vector3(0f, -0.01f, 0f), new Vector3(8f, 0f, -4f), 0.042f, 0.27f);
        AddCrystal(visual, gem, new Vector3(0.05f, -0.01f, -0.015f), new Vector3(6f, 30f, -32f), 0.032f, 0.2f);
        AddCrystal(visual, gem, new Vector3(-0.05f, -0.01f, 0.015f), new Vector3(14f, -20f, 30f), 0.03f, 0.18f);
        AddCrystal(visual, gem, new Vector3(0.015f, -0.01f, 0.05f), new Vector3(40f, 10f, 6f), 0.024f, 0.14f);
        AddCrystal(visual, gem, new Vector3(-0.02f, -0.01f, -0.05f), new Vector3(-36f, 0f, -8f), 0.022f, 0.12f);
        // 옆으로 누운 결정 (반지름만큼 올려 땅에 닿게)
        AddCrystal(visual, gem, new Vector3(0.07f, 0.026f, 0.06f), new Vector3(86f, 50f, 0f), 0.028f, 0.16f);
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
        // 땅 위에 똑바로 선 작은 금빛 조각상 (보이는 키 약 40cm). 흙더미에 묻지 않는다 (테스트 지적: 흙과 합쳐진 모양 금지).
        // 넘어지지 않게 조각상 자체의 납작한 금빛 받침판 위에 선다. 둥근 덩어리 하나로 만들면 돌처럼 보여서
        // 몸통·머리·눈·관을 따로 만들어 "사람 모양"이 읽히게 한다.
        visual.localPosition = Vector3.zero;
        visual.localRotation = Quaternion.Euler(0f, 15f, 0f);
        Mesh plinth = NatureMeshLibrary.GetTaperedCylinder("Taper_IdolPlinth", 0.1f, 0.09f, 0.03f, 8);
        Place(visual, "Plinth", plinth, m.treasure, Vector3.zero, Vector3.zero, Vector3.one);
        Transform figure = CreateGroup("Figure", visual);
        figure.localPosition = new Vector3(0f, 0.03f, 0f); // 받침판 위
        visual = figure; // 아래 몸통·머리는 받침판 위 조각상에 붙인다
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

    /// <summary>주머니 가죽 머티리얼 (사진 질감 + 색). 상자 속 주머니도 같은 가죽을 쓴다.</summary>
    public static Material LeatherMaterial()
    {
        return EditorAssetUtility.CreateOrLoadPhotoMaterial(MaterialFolder, "M_Map_Leather", "leather",
            TestMapMaterials.HexColor("#B89A84"), 0.25f, 1f, 0.8f);
    }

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
