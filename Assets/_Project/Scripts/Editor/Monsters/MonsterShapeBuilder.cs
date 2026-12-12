// =============================================================================
// MonsterShapeBuilder.cs  (에디터 전용)
// 역할: 몬스터 다섯 종의 모양을 코드로 만든다 (뼈대 없이 조각을 이어 붙이고, 자세 스크립트가 조각을 돌린다).
//         모래 도둑 여우  : 어깨높이 45cm, 모래빛 털, 흰 꼬리 끝. 도망칠 때 입에 가죽 돈 주머니
//         뿔바위 산양    : 어깨높이 85cm, 회갈색, 뒤로 휜 굵은 뿔과 턱수염
//         빛먹이 떼      : 손바닥만 한 먼지빛 나방 14마리. 은은하게 빛나서 어둠 속에서 보인다 (번쩍임 없음)
//         수호 석상      : 키 2.2m, 이끼 낀 돌. 받침돌은 제자리에 남고 석상만 움직인다
//         흉내 상자      : 진짜 상자와 같은 모양·같은 재질 (구별되면 안 된다). 열면 이빨과 혀
// 붙이는 곳: 어디에도 붙이지 않는다. MonsterSystemBuilder가 불러 쓴다.
//
// 구조: 루트(기준점 = 발바닥, MonsterView + 자세 스크립트) → "Visual" → 몸 조각들
// 그래픽 규칙 (CLAUDE.md 11번): 땅에 발이 닿는다, 크기는 2m 대원에 맞춘다, 채도 낮은 흙빛, 무기 없음.
// 충돌체: 흉내 상자만 있다 (진짜 상자와 같게). 움직이는 몬스터는 충돌체가 없다 — 판정은 서버 두뇌가 거리로 한다.
// =============================================================================
using UnityEngine;

public static class MonsterShapeBuilder
{
    // 결과물 머티리얼 폴더. Art/Materials/Map 아래라 .gitignore로 이미 빠진다 (만드는 코드가 원본).
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Map/Monsters";

    // 몬스터 조각은 대원·카메라 검사에 걸리지 않게 Ignore Raycast 레이어에 둔다 (돌·시선 검사는 서버가 따로 한다).
    private const int IgnoreRaycastLayer = 2;

    private static Material fur, furLight, furDark, goatHair, horn, mothWing, statueStone, statueDark, leather, tooth, tongue;

    private static void LoadMaterials(TestMapMaterials m)
    {
        Texture2D fabric = ProceduralTextureLibrary.GetFabric();
        // 털·가죽은 천 무늬를 살짝 깔아 매끈한 플라스틱처럼 보이지 않게 한다. 채도는 낮게 (눈 피로 방지).
        fur = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "FoxFur", TestMapMaterials.HexColor("#A8714A"), 0.12f, fabric);
        furLight = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "FoxFurLight", TestMapMaterials.HexColor("#D9C7A8"), 0.1f, fabric);
        furDark = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "FoxFurDark", TestMapMaterials.HexColor("#3B2E26"), 0.1f, fabric);
        goatHair = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "GoatHair", TestMapMaterials.HexColor("#857869"), 0.1f, fabric);
        horn = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "GoatHorn", TestMapMaterials.HexColor("#4E453B"), 0.3f, null);
        leather = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "PouchLeather", TestMapMaterials.HexColor("#6B4A32"), 0.25f, fabric);
        tooth = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "MimicTooth", TestMapMaterials.HexColor("#D8CDB0"), 0.35f, null);
        tongue = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "MimicTongue", TestMapMaterials.HexColor("#6E3A3A"), 0.45f, null);
        statueDark = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "StatueEyeHollow", TestMapMaterials.HexColor("#1E1B19"), 0f, null);
        // 석상은 지역 바위 재질을 그대로 쓴다 (지역마다 다른 사진 질감 + 이끼 낀 바위). 주변 바위와 어울려서 "그냥 석상"처럼 보이게.
        statueStone = m.boulderMoss != null ? m.boulderMoss : m.boulder;

        mothWing = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "LightEaterWing", TestMapMaterials.HexColor("#BDB39C"), 0.05f, null);
        // 아주 약하게 스스로 빛난다: 어두운 동굴에서도 떼의 모양이 보이게. 번쩍이지 않는 고정 밝기.
        mothWing.EnableKeyword("_EMISSION");
        mothWing.SetColor("_EmissionColor", TestMapMaterials.HexColor("#3A3426"));
        mothWing.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
    }

    /// <summary>몬스터 하나를 만든다. 루트를 발바닥(땅 위)에 놓으면 된다.</summary>
    public static MonsterView Create(MonsterKind kind, string name, Transform parent, TestMapMaterials materials)
    {
        LoadMaterials(materials);
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        Transform visual = Group("Visual", root.transform, Vector3.zero);

        switch (kind)
        {
            case MonsterKind.SandFox: BuildFox(root, visual); break;
            case MonsterKind.HornGoat: BuildGoat(root, visual); break;
            case MonsterKind.LightEaters: BuildLightEaters(root, visual); break;
            case MonsterKind.WatcherStatue: BuildStatue(root, visual); break;
            default: BuildMimic(root, visual, materials); break;
        }

        MonsterView view = root.AddComponent<MonsterView>();
        SetEnum(view, "kind", (int)kind);
        EditorAssetUtility.SetReference(view, "visual", visual);
        EditorAssetUtility.SetReference(view, "pose", root.GetComponent<MonsterPose>());
        SetLayerRecursively(root, IgnoreRaycastLayer);
        if (kind == MonsterKind.MimicChest)
        {
            root.layer = 0; // 상자 몸통 충돌체는 진짜 상자처럼 사람을 막아야 한다 (Default 레이어)
        }
        return view;
    }

    // ---------------------------------------------------------------- 여우

    private static void BuildFox(GameObject root, Transform visual)
    {
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Fur", 1, 0.05f, 41);
        Mesh leg = NatureMeshLibrary.GetTaperedCylinder("Taper_FoxLeg", 0.04f, 0.025f, 0.32f, 6);
        Mesh cone = ProceduralMeshLibrary.GetCone("Cone_Ear", 1f, 1f, 8);

        Transform body = Group("Body", visual, new Vector3(0f, 0.34f, 0f));
        Part("Torso", body, lump, fur, new Vector3(0f, 0.04f, 0f), Vector3.zero, new Vector3(0.17f, 0.15f, 0.34f));
        Part("Belly", body, lump, furLight, new Vector3(0f, -0.04f, 0.03f), Vector3.zero, new Vector3(0.13f, 0.1f, 0.26f));

        Transform head = Group("Head", body, new Vector3(0f, 0.14f, 0.32f));
        Part("Skull", head, lump, fur, new Vector3(0f, 0.02f, 0.02f), Vector3.zero, new Vector3(0.11f, 0.1f, 0.11f));
        Part("Snout", head, cone, furLight, new Vector3(0f, -0.01f, 0.15f), new Vector3(90f, 0f, 0f), new Vector3(0.05f, 0.14f, 0.045f));
        Part("Nose", head, lump, furDark, new Vector3(0f, -0.005f, 0.22f), Vector3.zero, Vector3.one * 0.018f);
        Part("EarL", head, cone, fur, new Vector3(-0.06f, 0.12f, -0.01f), new Vector3(-10f, 0f, 15f), new Vector3(0.04f, 0.09f, 0.02f));
        Part("EarR", head, cone, fur, new Vector3(0.06f, 0.12f, -0.01f), new Vector3(-10f, 0f, -15f), new Vector3(0.04f, 0.09f, 0.02f));
        Part("EyeL", head, lump, furDark, new Vector3(-0.05f, 0.04f, 0.09f), Vector3.zero, Vector3.one * 0.015f);
        Part("EyeR", head, lump, furDark, new Vector3(0.05f, 0.04f, 0.09f), Vector3.zero, Vector3.one * 0.015f);

        // 입에 문 돈 주머니 (도망칠 때만 보인다)
        GameObject pouch = Group("Pouch", head, new Vector3(0f, -0.08f, 0.2f)).gameObject;
        Part("Bag", pouch.transform, lump, leather, Vector3.zero, Vector3.zero, new Vector3(0.07f, 0.08f, 0.06f));
        Part("Tie", pouch.transform, lump, furDark, new Vector3(0f, 0.07f, 0f), Vector3.zero, new Vector3(0.03f, 0.015f, 0.03f));
        pouch.SetActive(false);

        // 꼬리: 몸 뒤에서 아래로 늘어졌다가 끝이 살짝 올라간 굵은 꼬리, 끝은 흰색
        Transform tail = Group("Tail", body, new Vector3(0f, 0.08f, -0.3f));
        tail.localRotation = Quaternion.Euler(35f, 0f, 0f);
        Part("TailBrush", tail, lump, fur, new Vector3(0f, 0f, -0.17f), Vector3.zero, new Vector3(0.08f, 0.08f, 0.2f));
        Part("TailTip", tail, lump, furLight, new Vector3(0f, 0f, -0.35f), Vector3.zero, new Vector3(0.06f, 0.06f, 0.07f));

        Transform[] legs = BuildLegs(body, leg, furDark, 0.09f, 0.22f, -0.2f, 0f);

        FoxPose pose = root.AddComponent<FoxPose>();
        EditorAssetUtility.SetReference(pose, "body", body);
        EditorAssetUtility.SetReference(pose, "head", head);
        EditorAssetUtility.SetReference(pose, "tail", tail);
        EditorAssetUtility.SetReferenceArray(pose, "legs", legs);
        EditorAssetUtility.SetReference(pose, "pouch", pouch);
    }

    // ---------------------------------------------------------------- 산양

    private static void BuildGoat(GameObject root, Transform visual)
    {
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Fur", 1, 0.05f, 41);
        Mesh leg = NatureMeshLibrary.GetTaperedCylinder("Taper_GoatLeg", 0.065f, 0.04f, 0.6f, 6);
        Mesh hornMesh = ProceduralMeshLibrary.GetCone("Cone_Horn", 1f, 1f, 8);

        Transform body = Group("Body", visual, new Vector3(0f, 0.62f, 0f));
        Part("Torso", body, lump, goatHair, new Vector3(0f, 0.2f, 0f), Vector3.zero, new Vector3(0.3f, 0.3f, 0.55f));
        Part("Shaggy", body, lump, goatHair, new Vector3(0f, 0.08f, 0.18f), Vector3.zero, new Vector3(0.27f, 0.25f, 0.3f));

        // 머리: 목 끝(앞 위)에 경첩. 고개를 숙이면 뿔이 앞을 향한다.
        Transform head = Group("Head", body, new Vector3(0f, 0.38f, 0.5f));
        Part("Neck", head, lump, goatHair, new Vector3(0f, -0.05f, -0.05f), new Vector3(-30f, 0f, 0f), new Vector3(0.12f, 0.18f, 0.13f));
        Part("Skull", head, lump, goatHair, new Vector3(0f, 0.08f, 0.12f), new Vector3(20f, 0f, 0f), new Vector3(0.12f, 0.13f, 0.2f));
        Part("Beard", head, hornMesh, horn, new Vector3(0f, -0.06f, 0.22f), new Vector3(180f, 0f, 0f), new Vector3(0.04f, 0.12f, 0.03f));
        Part("EyeL", head, lump, furDark, new Vector3(-0.1f, 0.14f, 0.18f), Vector3.zero, Vector3.one * 0.02f);
        Part("EyeR", head, lump, furDark, new Vector3(0.1f, 0.14f, 0.18f), Vector3.zero, Vector3.one * 0.02f);
        // 뿔: 이마에서 뒤로 휘어 넘어가는 굵은 뿔 (원뿔 두 마디를 꺾어 이어 붙인다)
        for (int side = -1; side <= 1; side += 2)
        {
            Transform hornRoot = Group(side < 0 ? "HornL" : "HornR", head, new Vector3(0.07f * side, 0.2f, 0.1f));
            hornRoot.localRotation = Quaternion.Euler(-55f, 15f * side, 10f * side);
            Part("Base", hornRoot, hornMesh, horn, new Vector3(0f, 0.1f, 0f), Vector3.zero, new Vector3(0.06f, 0.22f, 0.06f));
            Part("Curl", hornRoot, hornMesh, horn, new Vector3(0f, 0.2f, -0.08f), new Vector3(-60f, 0f, 0f), new Vector3(0.04f, 0.18f, 0.04f));
        }

        Transform[] legs = BuildLegs(body, leg, goatHair, 0.17f, 0.36f, -0.36f, 0.02f);

        GoatPose pose = root.AddComponent<GoatPose>();
        EditorAssetUtility.SetReference(pose, "body", body);
        EditorAssetUtility.SetReference(pose, "head", head);
        EditorAssetUtility.SetReferenceArray(pose, "legs", legs);
    }

    // 다리 네 개: 엉덩이·어깨 높이에 경첩을 두고, 다리 모양은 그 아래로 뻗는다 (경첩을 돌리면 다리가 앞뒤로 흔들린다).
    private static Transform[] BuildLegs(Transform body, Mesh leg, Material material, float halfWidth, float frontZ, float backZ, float hipY)
    {
        Vector3[] hips =
        {
            new Vector3(-halfWidth, hipY, frontZ), new Vector3(halfWidth, hipY, frontZ),
            new Vector3(-halfWidth, hipY, backZ), new Vector3(halfWidth, hipY, backZ),
        };
        string[] names = { "LegFL", "LegFR", "LegBL", "LegBR" };
        Transform[] legs = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            legs[i] = Group(names[i], body, hips[i]);
            // 원기둥은 바닥이 기준점이라 180도 뒤집어 경첩 아래로 뻗게 한다 (굵은 쪽이 몸에 붙는다)
            Part("Shin", legs[i], leg, material, Vector3.zero, new Vector3(180f, 0f, 0f), Vector3.one);
        }
        return legs;
    }

    // ---------------------------------------------------------------- 빛먹이 떼

    private static void BuildLightEaters(GameObject root, Transform visual)
    {
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Moth", 0, 0.08f, 57);
        const int count = 14;
        Transform[] critters = new Transform[count];
        for (int i = 0; i < count; i++)
        {
            // 날개를 펼친 나방: 납작하고 옆으로 넓은 모양. 크기는 손바닥 정도 (폭 16~20cm)
            float size = 0.08f + (i % 3) * 0.01f;
            GameObject critter = Part("Critter_" + (i + 1), visual, lump, mothWing,
                new Vector3(0f, 1.3f, 0f), Vector3.zero, new Vector3(size, size * 0.18f, size * 0.55f));
            MeshRenderer renderer = critter.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 작아서 그림자는 비용만 든다
            critters[i] = critter.transform;
        }
        LightEatersPose pose = root.AddComponent<LightEatersPose>();
        EditorAssetUtility.SetReferenceArray(pose, "critters", critters);
    }

    // ---------------------------------------------------------------- 석상

    private static void BuildStatue(GameObject root, Transform visual)
    {
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        Mesh smooth = NatureMeshLibrary.GetLumpySphere("Lumpy_StatueHead", 1, 0.04f, 63);
        Mesh column = NatureMeshLibrary.GetTaperedCylinder("Taper_StatueBody", 0.36f, 0.27f, 1.15f, 8);
        Mesh arm = NatureMeshLibrary.GetTaperedCylinder("Taper_StatueArm", 0.11f, 0.08f, 0.85f, 6);

        Transform body = Group("Body", visual, Vector3.zero);
        // 발 받침: 바닥에 닿는 넓적한 돌 (공중에 뜨지 않고 땅을 딛는다)
        Part("Foot", body, lump, statueStone, new Vector3(0f, 0.06f, 0f), Vector3.zero, new Vector3(0.42f, 0.1f, 0.36f));
        Part("Robe", body, column, statueStone, new Vector3(0f, 0.1f, 0f), Vector3.zero, Vector3.one);
        Part("Shoulders", body, lump, statueStone, new Vector3(0f, 1.3f, 0f), Vector3.zero, new Vector3(0.42f, 0.16f, 0.28f));
        Part("Head", body, smooth, statueStone, new Vector3(0f, 1.68f, 0.02f), Vector3.zero, new Vector3(0.22f, 0.27f, 0.23f));
        // 텅 빈 눈 (깊은 그늘). 가면처럼 길쭉한 얼굴이 멀리서도 "얼굴"로 읽히게
        Part("EyeL", body, smooth, statueDark, new Vector3(-0.08f, 1.74f, 0.19f), Vector3.zero, new Vector3(0.045f, 0.03f, 0.03f));
        Part("EyeR", body, smooth, statueDark, new Vector3(0.08f, 1.74f, 0.19f), Vector3.zero, new Vector3(0.045f, 0.03f, 0.03f));
        Part("ArmL", body, arm, statueStone, new Vector3(-0.38f, 1.32f, 0.05f), new Vector3(170f, 0f, -6f), Vector3.one);
        Part("ArmR", body, arm, statueStone, new Vector3(0.38f, 1.32f, 0.05f), new Vector3(170f, 0f, 6f), Vector3.one);
        // 손: 앞으로 살짝 내민 두 손 (다가올 때 "잡으려는" 실루엣)
        Part("HandL", body, lump, statueStone, new Vector3(-0.42f, 0.5f, 0.12f), Vector3.zero, Vector3.one * 0.1f);
        Part("HandR", body, lump, statueStone, new Vector3(0.42f, 0.5f, 0.12f), Vector3.zero, Vector3.one * 0.1f);

        StatuePose pose = root.AddComponent<StatuePose>();
        EditorAssetUtility.SetReference(pose, "body", body);
    }

    /// <summary>석상의 받침돌 (제자리에 남는 장식). 석상이 떠나면 빈 받침돌이 "여기 뭔가 있었다"는 단서가 된다.</summary>
    public static void CreateStatuePlinth(Transform parent, Vector3 groundPosition, float yaw, TestMapMaterials materials)
    {
        LoadMaterials(materials);
        Mesh slab = ProceduralMeshLibrary.GetRoundedBox("RBox_StatuePlinth", new Vector3(1.1f, 0.3f, 1.1f), 0.06f, 2);
        GameObject plinth = NatureDecorator.CreateMeshObject("StatuePlinth", parent, slab, statueStone,
            groundPosition + new Vector3(0f, 0.08f, 0f), Quaternion.Euler(0f, yaw, 0f), Vector3.one);
        BoxCollider solid = plinth.AddComponent<BoxCollider>();
        solid.size = new Vector3(1.1f, 0.3f, 1.1f);
    }

    // ---------------------------------------------------------------- 흉내 상자

    // 진짜 상자(RewardSystemBuilder.BuildChest)와 같은 크기·같은 메시·같은 재질. 숫자를 바꾸면 둘 다 바꾼다.
    private static void BuildMimic(GameObject root, Transform visual, TestMapMaterials m)
    {
        Mesh body = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestBody", new Vector3(0.8f, 0.42f, 0.5f), 0.03f, 3);
        Mesh band = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestBand", new Vector3(0.06f, 0.44f, 0.52f), 0.015f, 2);
        Part("Body", visual, body, m.crateWood, new Vector3(0f, 0.2f, 0f), Vector3.zero, Vector3.one);
        Part("BandLeft", visual, band, m.plankDark, new Vector3(-0.28f, 0.2f, 0f), Vector3.zero, Vector3.one);
        Part("BandRight", visual, band, m.plankDark, new Vector3(0.28f, 0.2f, 0f), Vector3.zero, Vector3.one);

        Transform lid = Group("Lid", visual, new Vector3(0f, 0.41f, -0.25f));
        Mesh lidMesh = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestLid", new Vector3(0.82f, 0.13f, 0.52f), 0.04f, 3);
        Mesh lidBand = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestLidBand", new Vector3(0.06f, 0.14f, 0.54f), 0.02f, 2);
        Mesh latch = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestLatch", new Vector3(0.1f, 0.12f, 0.03f), 0.01f, 2);
        Part("LidBoard", lid, lidMesh, m.crateWood, new Vector3(0f, 0.065f, 0.25f), Vector3.zero, Vector3.one);
        Part("LidBandLeft", lid, lidBand, m.plankDark, new Vector3(-0.28f, 0.065f, 0.25f), Vector3.zero, Vector3.one);
        Part("LidBandRight", lid, lidBand, m.plankDark, new Vector3(0.28f, 0.065f, 0.25f), Vector3.zero, Vector3.one);
        Part("Latch", lid, latch, m.treasure, new Vector3(0f, 0f, 0.515f), Vector3.zero, Vector3.one);

        // 입 속: 위·아래 이빨 줄과 혀. 뚜껑이 열릴 때만 보인다 (MimicPose).
        GameObject mouth = Group("Mouth", visual, Vector3.zero).gameObject;
        Mesh toothMesh = ProceduralMeshLibrary.GetCone("Cone_Tooth", 1f, 1f, 6);
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Fur", 1, 0.05f, 41);
        for (int i = 0; i < 7; i++)
        {
            float x = -0.33f + i * 0.11f;
            // 아래 이빨: 상자 앞 가장자리 위로 솟는다 (닫혀 있을 때는 숨긴다)
            Part("ToothLow", mouth.transform, toothMesh, tooth, new Vector3(x, 0.45f, 0.19f), Vector3.zero, new Vector3(0.035f, 0.08f, 0.035f));
            // 위 이빨: 뚜껑 안쪽 앞에서 아래로. 뚜껑과 같이 움직이게 뚜껑의 자식으로 둔다.
            // 닫혀 있을 때는 상자 몸통 속에 들어가 밖에서 안 보인다.
            Part("ToothUp", lid, toothMesh, tooth, new Vector3(x, -0.04f, 0.44f), new Vector3(180f, 0f, 0f), new Vector3(0.035f, 0.08f, 0.035f));
        }
        Part("Tongue", mouth.transform, lump, tongue, new Vector3(0f, 0.38f, 0.02f), new Vector3(-8f, 0f, 0f), new Vector3(0.22f, 0.05f, 0.2f));

        // 밑동의 작은 돌 (진짜 상자처럼 땅에 놓인 느낌)
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        Part("Stone", visual, stone, m.boulder, new Vector3(-0.3f, 0.02f, 0.29f), Vector3.zero, Vector3.one * 0.08f);
        Part("Stone", visual, stone, m.boulder, new Vector3(0.25f, 0.02f, -0.29f), new Vector3(0f, 70f, 0f), Vector3.one * 0.07f);

        BoxCollider solid = root.AddComponent<BoxCollider>();
        solid.center = new Vector3(0f, 0.27f, 0f);
        solid.size = new Vector3(0.82f, 0.54f, 0.52f);

        MimicPose pose = root.AddComponent<MimicPose>();
        EditorAssetUtility.SetReference(pose, "lid", lid);
        EditorAssetUtility.SetReference(pose, "mouthParts", mouth);
    }

    // ---------------------------------------------------------------- 돌, 돈 주머니

    /// <summary>날아가는 돌 하나 (주먹만 한 돌, 지름 약 10cm). 그림자는 끈다 (작고 빠르다).</summary>
    public static Transform CreateThrownStone(Transform parent, TestMapMaterials materials, int index)
    {
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        GameObject go = NatureDecorator.CreateMeshObject("Stone_" + (index + 1), parent, stone, materials.boulder,
            Vector3.zero, Quaternion.identity, Vector3.one * 0.05f, local: true);
        go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.layer = IgnoreRaycastLayer;
        return go.transform;
    }

    /// <summary>땅에 놓인 돌무더기 (주먹만 한 돌 대여섯 개가 모여 있다). 루트 = 땅 위 점.</summary>
    public static GameObject CreateStonePile(string name, Transform parent, Vector3 groundPosition, TestMapMaterials materials, int seed)
    {
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = groundPosition;
        System.Random random = new System.Random(seed);
        for (int i = 0; i < 6; i++)
        {
            float angle = i * 60f + (float)random.NextDouble() * 30f;
            float radius = i == 0 ? 0f : 0.12f + (float)random.NextDouble() * 0.08f;
            float size = 0.05f + (float)random.NextDouble() * 0.025f;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
            offset.y = size * 0.45f + (i == 0 ? 0.05f : 0f); // 반쯤 묻히고, 가운데 돌은 위에 얹힌다
            NatureDecorator.CreateMeshObject("Stone", root.transform, stone, materials.boulder,
                offset, Quaternion.Euler(0f, angle * 2f, 0f), Vector3.one * size, local: true);
        }
        return root;
    }

    /// <summary>여우가 떨어뜨리는 가죽 돈 주머니 (끈이 풀려 동전 두 닢이 흘러나옴). 루트 = 땅 위 점.</summary>
    public static GameObject CreateMoneyPouch(string name, Transform parent, TestMapMaterials materials)
    {
        LoadMaterials(materials);
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Fur", 1, 0.05f, 41);
        Mesh coin = NatureMeshLibrary.GetTaperedCylinder("Taper_Coin", 0.045f, 0.045f, 0.012f, 12);
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        Part("Bag", root.transform, lump, leather, new Vector3(0f, 0.06f, 0f), new Vector3(0f, 0f, 70f), new Vector3(0.08f, 0.1f, 0.07f));
        Part("Tie", root.transform, lump, furDark, new Vector3(0.09f, 0.05f, 0f), Vector3.zero, new Vector3(0.03f, 0.02f, 0.03f));
        Part("Coin", root.transform, coin, materials.treasure, new Vector3(0.16f, 0.004f, 0.03f), new Vector3(3f, 20f, 0f), Vector3.one);
        Part("Coin", root.transform, coin, materials.treasure, new Vector3(0.21f, 0.004f, -0.04f), new Vector3(-4f, 70f, 2f), Vector3.one);
        return root;
    }

    // ---------------------------------------------------------------- 도우미

    private static Transform Group(string name, Transform parent, Vector3 localPosition)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        group.localPosition = localPosition;
        return group;
    }

    private static GameObject Part(string name, Transform parent, Mesh mesh, Material material, Vector3 localPosition, Vector3 euler, Vector3 scale)
    {
        return NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, Quaternion.Euler(euler), scale, local: true);
    }

    private static void SetLayerRecursively(GameObject root, int layer)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = layer;
        }
    }

    private static void SetEnum(Object component, string fieldName, int value)
    {
        UnityEditor.SerializedObject serialized = new UnityEditor.SerializedObject(component);
        serialized.FindProperty(fieldName).enumValueIndex = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
