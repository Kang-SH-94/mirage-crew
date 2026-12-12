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

    private static Material fur, furLight, furDark, goatHair, goatLight, horn, mothWing, mothBody, mothEye, statueStone, statueDark, statueGlow, leather, tooth, tongue, eyeAmber, eyePupil, gold;

    private static void LoadMaterials(TestMapMaterials m)
    {
        Texture2D fabric = ProceduralTextureLibrary.GetFabric();
        // 털·가죽은 천 무늬를 살짝 깔아 매끈한 플라스틱처럼 보이지 않게 한다. 채도는 낮게 (눈 피로 방지).
        // 여우 털은 사암 협곡에 묻히지 않게 조금 더 붉은 주황 (그래도 채도는 낮게), 흰 털은 크림색
        fur = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "FoxFur", TestMapMaterials.HexColor("#B9693A"), 0.12f, fabric);
        furLight = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "FoxFurLight", TestMapMaterials.HexColor("#E8DCC6"), 0.1f, fabric);
        furDark = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "FoxFurDark", TestMapMaterials.HexColor("#2B221C"), 0.1f, fabric);
        goatHair = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "GoatHair", TestMapMaterials.HexColor("#7D7062"), 0.1f, fabric);
        goatLight = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "GoatHairLight", TestMapMaterials.HexColor("#C8BBA5"), 0.1f, fabric);
        // 눈: 호박색 눈알 + 살짝 반짝이는 검은 동공 (반짝임이 "살아 있는 눈"으로 읽히게 한다)
        eyeAmber = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "EyeAmber", TestMapMaterials.HexColor("#D9A23F"), 0.55f, null);
        eyePupil = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "EyePupil", TestMapMaterials.HexColor("#14100D"), 0.8f, null);
        gold = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "PouchGold", TestMapMaterials.HexColor("#C9A04A"), 0.6f, null);
        mothBody = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "LightEaterBody", TestMapMaterials.HexColor("#3D3630"), 0.1f, fabric);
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
        // 빛먹이 눈: 빛을 먹어 은은하게 빛나는 두 점 (어둠 속에서 "눈이 있는 생물"로 보이게). 고정 밝기, 깜빡임 없음.
        mothEye = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "LightEaterEye", TestMapMaterials.HexColor("#F0D9A0"), 0.3f, null);
        mothEye.EnableKeyword("_EMISSION");
        mothEye.SetColor("_EmissionColor", TestMapMaterials.HexColor("#8A6A30"));
        mothEye.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        // 석상 눈구멍 속 희미한 불씨: 깊은 그늘 안에서 아주 약하게. 멀리서도 "얼굴이 나를 본다"가 읽히게.
        statueGlow = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "StatueEyeEmber", TestMapMaterials.HexColor("#5A3A1C"), 0f, null);
        statueGlow.EnableKeyword("_EMISSION");
        statueGlow.SetColor("_EmissionColor", TestMapMaterials.HexColor("#6A3E14"));
        statueGlow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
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

    // 한눈에 "여우"로 읽히게 하는 특징 (테스트 지적: 눈도 없고 무슨 몬스터인지 모르겠다):
    //   크고 뾰족한 귀(안쪽 밝은 털, 끝은 검정) · 호박색 눈과 세로 동공 · 가늘고 긴 주둥이와 검은 코 ·
    //   흰 볼과 가슴 · 검은 양말 다리 · 몸만큼 큰 북슬한 꼬리(끝은 흰색). 뒤에서 봐도 귀·꼬리 실루엣이 보인다.
    //   몸통은 가슴·갈비·엉덩이 세 덩어리를 이어 붙여 단순한 공이 아니라 날렵한 짐승 몸으로 만든다.
    // 크기: 어깨높이 약 55cm, 코부터 꼬리 끝까지 약 1.3m (2m 대원 옆에서 무릎보다 조금 높다).
    private static void BuildFox(GameObject root, Transform visual)
    {
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Smooth", 2, 0.03f, 41);
        Mesh cone = ProceduralMeshLibrary.GetCone("Cone_Ear", 1f, 1f, 10);
        Mesh upperLeg = NatureMeshLibrary.GetTaperedCylinder("Taper_FoxThigh", 0.05f, 0.035f, 0.24f, 8);
        Mesh lowerLeg = NatureMeshLibrary.GetTaperedCylinder("Taper_FoxSock", 0.032f, 0.026f, 0.2f, 8);

        Transform body = Group("Body", visual, new Vector3(0f, 0.44f, 0f));
        Part("Chest", body, lump, fur, new Vector3(0f, 0.04f, 0.17f), Vector3.zero, new Vector3(0.15f, 0.16f, 0.17f));
        Part("Ribs", body, lump, fur, new Vector3(0f, 0.05f, 0f), Vector3.zero, new Vector3(0.14f, 0.14f, 0.22f));
        Part("Hips", body, lump, fur, new Vector3(0f, 0.06f, -0.19f), Vector3.zero, new Vector3(0.14f, 0.14f, 0.15f));
        // 등줄기: 가슴·갈비·엉덩이 덩어리 사이 골을 메워 애벌레처럼 마디져 보이지 않게 하는 긴 덩어리
        Part("Back", body, lump, fur, new Vector3(0f, 0.07f, -0.01f), Vector3.zero, new Vector3(0.13f, 0.12f, 0.36f));
        Part("Belly", body, lump, furLight, new Vector3(0f, -0.04f, 0.05f), Vector3.zero, new Vector3(0.1f, 0.08f, 0.22f));
        Part("Bib", body, lump, furLight, new Vector3(0f, 0.02f, 0.3f), Vector3.zero, new Vector3(0.1f, 0.13f, 0.06f));
        Part("Neck", body, lump, fur, new Vector3(0f, 0.15f, 0.27f), new Vector3(-35f, 0f, 0f), new Vector3(0.085f, 0.14f, 0.09f));

        Transform head = Group("Head", body, new Vector3(0f, 0.27f, 0.36f));
        Part("Skull", head, lump, fur, Vector3.zero, Vector3.zero, new Vector3(0.12f, 0.1f, 0.115f));
        Part("CheekL", head, lump, furLight, new Vector3(-0.065f, -0.035f, 0.04f), Vector3.zero, new Vector3(0.065f, 0.055f, 0.07f));
        Part("CheekR", head, lump, furLight, new Vector3(0.065f, -0.035f, 0.04f), Vector3.zero, new Vector3(0.065f, 0.055f, 0.07f));
        Part("Snout", head, cone, furLight, new Vector3(0f, -0.03f, 0.15f), new Vector3(90f, 0f, 0f), new Vector3(0.06f, 0.17f, 0.05f));
        Part("SnoutTop", head, cone, fur, new Vector3(0f, -0.005f, 0.13f), new Vector3(96f, 0f, 0f), new Vector3(0.045f, 0.14f, 0.03f));
        Part("Nose", head, lump, furDark, new Vector3(0f, -0.025f, 0.235f), Vector3.zero, new Vector3(0.022f, 0.018f, 0.018f));
        BuildEye(head, lump, new Vector3(-0.058f, 0.02f, 0.09f), 0.028f, true, eyeAmber);
        BuildEye(head, lump, new Vector3(0.058f, 0.02f, 0.09f), 0.028f, true, eyeAmber);
        for (int side = -1; side <= 1; side += 2)
        {
            // 귀: 바깥 털, 안쪽 밝은 털, 끝은 검정. 바깥쪽으로 조금 벌어진다 (z 회전).
            Transform ear = Group(side < 0 ? "EarL" : "EarR", head, new Vector3(0.06f * side, 0.075f, -0.01f));
            ear.localRotation = Quaternion.Euler(-8f, 0f, -18f * side);
            Part("Outer", ear, cone, fur, new Vector3(0f, 0.085f, 0f), Vector3.zero, new Vector3(0.065f, 0.17f, 0.03f));
            Part("Inner", ear, cone, furLight, new Vector3(0f, 0.075f, 0.014f), Vector3.zero, new Vector3(0.042f, 0.125f, 0.01f));
            Part("Tip", ear, cone, furDark, new Vector3(0f, 0.15f, 0f), Vector3.zero, new Vector3(0.026f, 0.045f, 0.032f));
        }

        // 입에 문 돈 주머니 (도망칠 때만 보인다): 가죽 자루 + 끈 + 삐져나온 금화
        // 주둥이 끝 아래로 끈을 물고 자루가 옆으로 늘어진다 (주둥이를 가리지 않게 아래·옆으로 내린다)
        GameObject pouch = Group("Pouch", head, new Vector3(0.05f, -0.06f, 0.17f)).gameObject;
        Part("Cord", pouch.transform, lump, furDark, new Vector3(-0.02f, 0.0f, 0.0f), new Vector3(0f, 0f, 40f), new Vector3(0.012f, 0.04f, 0.012f));
        Part("Tie", pouch.transform, lump, furDark, new Vector3(0.01f, -0.04f, 0f), Vector3.zero, new Vector3(0.03f, 0.015f, 0.03f));
        Part("Bag", pouch.transform, lump, leather, new Vector3(0.02f, -0.11f, 0f), Vector3.zero, new Vector3(0.06f, 0.075f, 0.055f));
        Part("Coin", pouch.transform, lump, gold, new Vector3(0.04f, -0.05f, 0.03f), new Vector3(70f, 0f, 20f), new Vector3(0.026f, 0.007f, 0.026f));
        pouch.SetActive(false);

        // 꼬리: 몸 뒤에서 살짝 처졌다가 굵어지는 북슬한 꼬리, 끝은 흰색
        Transform tail = Group("Tail", body, new Vector3(0f, 0.09f, -0.3f));
        tail.localRotation = Quaternion.Euler(-15f, 0f, 0f);
        Part("TailBase", tail, lump, fur, new Vector3(0f, 0f, -0.12f), Vector3.zero, new Vector3(0.07f, 0.07f, 0.14f));
        Part("TailMid", tail, lump, fur, new Vector3(0f, 0.01f, -0.21f), Vector3.zero, new Vector3(0.09f, 0.09f, 0.14f));
        Part("TailBrush", tail, lump, fur, new Vector3(0f, 0.02f, -0.32f), Vector3.zero, new Vector3(0.11f, 0.11f, 0.17f));
        Part("TailTip", tail, lump, furLight, new Vector3(0f, 0.04f, -0.48f), Vector3.zero, new Vector3(0.085f, 0.085f, 0.1f));

        // 다리: 위는 털, 아래는 검은 양말, 발. 경첩(엉덩이·어깨)을 돌리면 다리가 통째로 흔들린다.
        Vector3[] hips =
        {
            new Vector3(-0.08f, 0f, 0.2f), new Vector3(0.08f, 0f, 0.2f),
            new Vector3(-0.08f, 0f, -0.2f), new Vector3(0.08f, 0f, -0.2f),
        };
        string[] names = { "LegFL", "LegFR", "LegBL", "LegBR" };
        Transform[] legs = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            legs[i] = Group(names[i], body, hips[i]);
            // 원기둥은 바닥이 기준점이라 180도 뒤집어 경첩 아래로 뻗게 한다
            Part("Thigh", legs[i], upperLeg, fur, Vector3.zero, new Vector3(180f, 0f, 0f), Vector3.one);
            Part("Sock", legs[i], lowerLeg, furDark, new Vector3(0f, -0.22f, 0f), new Vector3(180f, 0f, 0f), Vector3.one);
            Part("Paw", legs[i], lump, furDark, new Vector3(0f, -0.425f, 0.02f), Vector3.zero, new Vector3(0.035f, 0.02f, 0.05f));
        }

        FoxPose pose = root.AddComponent<FoxPose>();
        EditorAssetUtility.SetReference(pose, "body", body);
        EditorAssetUtility.SetReference(pose, "head", head);
        EditorAssetUtility.SetReference(pose, "tail", tail);
        EditorAssetUtility.SetReferenceArray(pose, "legs", legs);
        EditorAssetUtility.SetReference(pose, "pouch", pouch);
    }

    // 눈: 흰자 없이 색 눈알 + 동공. 동공을 조금 앞으로 내밀어 어느 쪽을 보는지 읽히게 한다.
    // verticalPupil = 여우·고양이처럼 세로 동공, false면 산양처럼 가로 동공. 동공은 살짝 반짝이는 재질(eyePupil).
    private static void BuildEye(Transform head, Mesh lump, Vector3 position, float size, bool verticalPupil, Material iris)
    {
        Part("Eye", head, lump, iris, position, Vector3.zero, Vector3.one * size);
        Vector3 outward = new Vector3(Mathf.Sign(position.x) * 0.25f, 0f, 1f).normalized; // 눈은 조금 바깥을 본다
        Vector3 pupilScale = verticalPupil
            ? new Vector3(size * 0.35f, size * 0.8f, size * 0.35f)
            : new Vector3(size * 0.8f, size * 0.32f, size * 0.35f);
        Part("Pupil", head, lump, eyePupil, position + outward * size * 0.75f, Vector3.zero, pupilScale);
    }

    // ---------------------------------------------------------------- 산양

    // 특징: 뒤로 말린 크고 굵은 뿔(세 마디), 가로 동공의 호박색 눈, 턱수염, 밝은 주둥이, 어깨 혹과 배 아래 덥수룩한 털,
    //       검은 발굽. 머리를 숙이면 뿔이 앞을 향해 "들이받을" 실루엣이 된다. 어깨높이 약 90cm.
    private static void BuildGoat(GameObject root, Transform visual)
    {
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Shaggy", 2, 0.06f, 41);
        Mesh cone = ProceduralMeshLibrary.GetCone("Cone_Horn", 1f, 1f, 8);
        Mesh thigh = NatureMeshLibrary.GetTaperedCylinder("Taper_GoatThigh", 0.075f, 0.05f, 0.4f, 8);
        Mesh shin = NatureMeshLibrary.GetTaperedCylinder("Taper_GoatShin", 0.04f, 0.034f, 0.22f, 8);
        Mesh hoof = NatureMeshLibrary.GetTaperedCylinder("Taper_GoatHoof", 0.045f, 0.04f, 0.06f, 8);
        Mesh hornBase = NatureMeshLibrary.GetTaperedCylinder("Taper_HornBase", 0.065f, 0.052f, 0.17f, 10);
        Mesh hornMid = NatureMeshLibrary.GetTaperedCylinder("Taper_HornMid", 0.052f, 0.036f, 0.16f, 10);
        Mesh hornTip = NatureMeshLibrary.GetTaperedCylinder("Taper_HornTip", 0.036f, 0.006f, 0.16f, 10);

        Transform body = Group("Body", visual, new Vector3(0f, 0.66f, 0f));
        Part("Torso", body, lump, goatHair, new Vector3(0f, 0.12f, 0f), Vector3.zero, new Vector3(0.25f, 0.26f, 0.46f));
        Part("Hump", body, lump, goatHair, new Vector3(0f, 0.2f, 0.24f), Vector3.zero, new Vector3(0.24f, 0.26f, 0.24f));
        Part("Rump", body, lump, goatHair, new Vector3(0f, 0.15f, -0.3f), Vector3.zero, new Vector3(0.22f, 0.22f, 0.21f));
        Part("Belly", body, lump, goatLight, new Vector3(0f, -0.02f, 0.02f), Vector3.zero, new Vector3(0.18f, 0.12f, 0.34f));
        for (int i = 0; i < 5; i++)
        {
            // 배 아래 덥수룩한 털 술 (아래를 향한 원뿔)
            float z = -0.24f + i * 0.12f;
            Part("Fringe", body, cone, goatHair, new Vector3((i % 2 == 0 ? 0.06f : -0.06f), -0.1f, z), new Vector3(180f, 0f, 0f), new Vector3(0.06f, 0.12f, 0.06f));
        }
        Part("Tail", body, cone, goatLight, new Vector3(0f, 0.28f, -0.48f), new Vector3(-120f, 0f, 0f), new Vector3(0.04f, 0.1f, 0.03f));

        // 머리: 목 끝(앞 위)에 경첩. 고개를 숙이면 뿔이 앞을 향한다.
        Transform head = Group("Head", body, new Vector3(0f, 0.34f, 0.46f));
        Part("Neck", head, lump, goatHair, new Vector3(0f, -0.06f, -0.06f), new Vector3(-35f, 0f, 0f), new Vector3(0.13f, 0.2f, 0.14f));
        Part("Skull", head, lump, goatHair, new Vector3(0f, 0.08f, 0.1f), new Vector3(25f, 0f, 0f), new Vector3(0.12f, 0.13f, 0.17f));
        Part("Muzzle", head, lump, goatLight, new Vector3(0f, 0f, 0.24f), Vector3.zero, new Vector3(0.08f, 0.08f, 0.1f));
        Part("Nose", head, lump, furDark, new Vector3(0f, 0.015f, 0.33f), Vector3.zero, new Vector3(0.04f, 0.025f, 0.02f));
        Part("Beard", head, cone, goatLight, new Vector3(0f, -0.11f, 0.24f), new Vector3(180f, 0f, 0f), new Vector3(0.045f, 0.15f, 0.035f));
        BuildEye(head, lump, new Vector3(-0.095f, 0.12f, 0.15f), 0.034f, false, eyeAmber);
        BuildEye(head, lump, new Vector3(0.095f, 0.12f, 0.15f), 0.034f, false, eyeAmber);
        Part("EarL", head, cone, goatHair, new Vector3(-0.13f, 0.11f, 0.05f), new Vector3(0f, 0f, 80f), new Vector3(0.035f, 0.11f, 0.015f));
        Part("EarR", head, cone, goatHair, new Vector3(0.13f, 0.11f, 0.05f), new Vector3(0f, 0f, -80f), new Vector3(0.035f, 0.11f, 0.015f));
        // 뿔: 이마에서 뒤·바깥으로 휘며 말리는 세 마디. 마디마다 경첩을 꺾어 이어 붙인다.
        for (int side = -1; side <= 1; side += 2)
        {
            Transform hornRoot = Group(side < 0 ? "HornL" : "HornR", head, new Vector3(0.06f * side, 0.19f, 0.09f));
            hornRoot.localRotation = Quaternion.Euler(-35f, 0f, -22f * side);
            Part("Base", hornRoot, hornBase, horn, Vector3.zero, Vector3.zero, Vector3.one);
            // 마디가 꺾이는 곳에 둥근 마디(Knuckle)를 넣어 틈 없이 한 줄기로 말려 보이게 한다
            Part("KnuckleA", hornRoot, lump, horn, new Vector3(0f, 0.165f, 0f), Vector3.zero, Vector3.one * 0.053f);
            Transform mid = Group("Mid", hornRoot, new Vector3(0f, 0.165f, 0f));
            mid.localRotation = Quaternion.Euler(-55f, 0f, -12f * side);
            Part("Mid", mid, hornMid, horn, Vector3.zero, Vector3.zero, Vector3.one);
            Part("KnuckleB", mid, lump, horn, new Vector3(0f, 0.155f, 0f), Vector3.zero, Vector3.one * 0.037f);
            Transform tip = Group("Tip", mid, new Vector3(0f, 0.155f, 0f));
            tip.localRotation = Quaternion.Euler(-60f, 0f, -10f * side);
            Part("Tip", tip, hornTip, horn, Vector3.zero, Vector3.zero, Vector3.one);
        }

        Vector3[] hips =
        {
            new Vector3(-0.15f, 0f, 0.3f), new Vector3(0.15f, 0f, 0.3f),
            new Vector3(-0.15f, 0f, -0.32f), new Vector3(0.15f, 0f, -0.32f),
        };
        string[] names = { "LegFL", "LegFR", "LegBL", "LegBR" };
        Transform[] legs = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            legs[i] = Group(names[i], body, hips[i]);
            Part("Thigh", legs[i], thigh, goatHair, Vector3.zero, new Vector3(180f, 0f, 0f), Vector3.one);
            Part("Shin", legs[i], shin, goatLight, new Vector3(0f, -0.38f, 0f), new Vector3(180f, 0f, 0f), Vector3.one);
            Part("Hoof", legs[i], hoof, furDark, new Vector3(0f, -0.6f, 0.01f), new Vector3(180f, 0f, 0f), Vector3.one);
        }

        GoatPose pose = root.AddComponent<GoatPose>();
        EditorAssetUtility.SetReference(pose, "body", body);
        EditorAssetUtility.SetReference(pose, "head", head);
        EditorAssetUtility.SetReferenceArray(pose, "legs", legs);
    }

    // ---------------------------------------------------------------- 빛먹이 떼

    // 특징: 손바닥만 한 먼지빛 나방 떼. 한 마리마다 통통한 몸, 넓게 펼친 두 쌍의 날개(살짝 빛남), 빛나는 두 눈, 더듬이.
    //       어두운 동굴에서 랜턴을 향해 몰려오는 "눈 달린 날벌레 무리"로 읽히게 한다.
    private static void BuildLightEaters(GameObject root, Transform visual)
    {
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Smooth", 2, 0.03f, 41);
        Mesh wingMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_Moth", 1, 0.08f, 57);
        Mesh antenna = NatureMeshLibrary.GetTaperedCylinder("Taper_Antenna", 0.003f, 0.0015f, 0.06f, 4);
        const int count = 14;
        Transform[] critters = new Transform[count];
        for (int i = 0; i < count; i++)
        {
            // 한 마리 = 빈 부모 하나. 자세 스크립트가 부모의 자리·방향·폭(날갯짓)을 바꾼다.
            float size = 1f + (i % 3) * 0.12f;
            Transform critter = Group("Critter_" + (i + 1), visual, new Vector3(0f, 1.3f, 0f));
            critter.localScale = Vector3.one * size;
            Part("Body", critter, lump, mothBody, Vector3.zero, Vector3.zero, new Vector3(0.022f, 0.022f, 0.05f));
            Part("Head", critter, lump, mothBody, new Vector3(0f, 0.004f, 0.05f), Vector3.zero, Vector3.one * 0.018f);
            Part("EyeL", critter, lump, mothEye, new Vector3(-0.011f, 0.008f, 0.062f), Vector3.zero, Vector3.one * 0.008f);
            Part("EyeR", critter, lump, mothEye, new Vector3(0.011f, 0.008f, 0.062f), Vector3.zero, Vector3.one * 0.008f);
            for (int side = -1; side <= 1; side += 2)
            {
                Part("WingFront", critter, wingMesh, mothWing, new Vector3(0.06f * side, 0.006f, 0.015f), new Vector3(0f, -20f * side, 8f * side), new Vector3(0.065f, 0.005f, 0.04f));
                Part("WingBack", critter, wingMesh, mothWing, new Vector3(0.045f * side, 0.003f, -0.03f), new Vector3(0f, 25f * side, 8f * side), new Vector3(0.045f, 0.005f, 0.03f));
                Part("Antenna", critter, antenna, mothBody, new Vector3(0.006f * side, 0.012f, 0.06f), new Vector3(55f, 0f, -25f * side), Vector3.one);
            }
            foreach (MeshRenderer renderer in critter.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 작아서 그림자는 비용만 든다
            }
            critters[i] = critter;
        }
        LightEatersPose pose = root.AddComponent<LightEatersPose>();
        EditorAssetUtility.SetReferenceArray(pose, "critters", critters);
    }

    // ---------------------------------------------------------------- 석상

    // 특징: 키 2.2m의 이끼 낀 수호자 석상. 투구를 쓴 길쭉한 가면 얼굴(이마 골, 콧날), 깊은 눈구멍 속 희미한 불씨,
    //       넓은 어깨 갑옷, 두 팔을 앞으로 뻗어 "잡으려는" 자세, 허리띠와 옷 주름. 금 간 자국과 부서진 귀퉁이.
    //       멀리서 실루엣만 봐도 "사람 모양 석상이 손을 뻗고 있다"가 읽혀서, 등을 돌리면 다가온다는 긴장이 생긴다.
    private static void BuildStatue(GameObject root, Transform visual)
    {
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        Mesh smooth = NatureMeshLibrary.GetLumpySphere("Lumpy_StatueHead", 2, 0.03f, 63);
        Mesh column = NatureMeshLibrary.GetTaperedCylinder("Taper_StatueBody", 0.36f, 0.27f, 1.15f, 10);
        Mesh arm = NatureMeshLibrary.GetTaperedCylinder("Taper_StatueArm", 0.1f, 0.075f, 0.62f, 8);
        Mesh cone = ProceduralMeshLibrary.GetCone("Cone_Ear", 1f, 1f, 10);
        Mesh plate = ProceduralMeshLibrary.GetRoundedBox("RBox_StatuePlate", new Vector3(1f, 1f, 1f), 0.15f, 2);
        Mesh belt = ProceduralMeshLibrary.GetTorus("Torus_StatueBelt", 0.31f, 0.04f, 20, 6);

        Transform body = Group("Body", visual, Vector3.zero);
        // 발 받침과 옷자락: 바닥에 닿는 넓적한 돌 (공중에 뜨지 않고 땅을 딛는다)
        Part("Foot", body, lump, statueStone, new Vector3(0f, 0.06f, 0f), Vector3.zero, new Vector3(0.42f, 0.1f, 0.36f));
        Part("Robe", body, column, statueStone, new Vector3(0f, 0.1f, 0f), Vector3.zero, Vector3.one);
        for (int i = 0; i < 5; i++)
        {
            // 옷 주름: 세로로 길게 솟은 돌 띠 (단순한 원기둥으로 안 보이게)
            float angle = -60f + i * 30f;
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            Part("Fold", body, plate, statueStone, dir * 0.3f + new Vector3(0f, 0.55f, 0f), new Vector3(0f, angle, 0f), new Vector3(0.06f, 0.9f, 0.05f));
        }
        Part("Belt", body, belt, statueStone, new Vector3(0f, 0.95f, 0f), Vector3.zero, Vector3.one);
        Part("Chest", body, smooth, statueStone, new Vector3(0f, 1.15f, 0.02f), Vector3.zero, new Vector3(0.33f, 0.26f, 0.24f));
        Part("Emblem", body, plate, statueDark, new Vector3(0f, 1.18f, 0.24f), new Vector3(0f, 0f, 45f), new Vector3(0.09f, 0.09f, 0.02f));
        Part("PauldronL", body, smooth, statueStone, new Vector3(-0.36f, 1.33f, 0f), new Vector3(0f, 0f, 20f), new Vector3(0.17f, 0.11f, 0.17f));
        Part("PauldronR", body, smooth, statueStone, new Vector3(0.36f, 1.33f, 0f), new Vector3(0f, 0f, -20f), new Vector3(0.17f, 0.11f, 0.17f));
        Part("Neck", body, smooth, statueStone, new Vector3(0f, 1.45f, 0f), Vector3.zero, new Vector3(0.1f, 0.1f, 0.1f));

        // 머리: 투구 + 길쭉한 가면 얼굴. 얼굴이 몸 앞(+z)을 본다.
        Transform head = Group("Head", body, new Vector3(0f, 1.68f, 0.03f));
        Part("Helm", head, smooth, statueStone, new Vector3(0f, 0.04f, -0.02f), Vector3.zero, new Vector3(0.2f, 0.24f, 0.21f));
        Part("Crest", head, plate, statueStone, new Vector3(0f, 0.25f, -0.03f), Vector3.zero, new Vector3(0.04f, 0.12f, 0.3f));
        Part("Face", head, smooth, statueStone, new Vector3(0f, -0.03f, 0.12f), Vector3.zero, new Vector3(0.14f, 0.2f, 0.1f));
        Part("Brow", head, plate, statueStone, new Vector3(0f, 0.06f, 0.2f), new Vector3(10f, 0f, 0f), new Vector3(0.24f, 0.04f, 0.06f));
        Part("NoseRidge", head, plate, statueStone, new Vector3(0f, -0.02f, 0.215f), new Vector3(-8f, 0f, 0f), new Vector3(0.03f, 0.12f, 0.04f));
        Part("Chin", head, cone, statueStone, new Vector3(0f, -0.2f, 0.12f), new Vector3(180f, 0f, 0f), new Vector3(0.07f, 0.1f, 0.06f));
        for (int side = -1; side <= 1; side += 2)
        {
            // 깊은 눈구멍 + 그 속의 희미한 불씨
            Part(side < 0 ? "EyeHollowL" : "EyeHollowR", head, smooth, statueDark, new Vector3(0.055f * side, 0.015f, 0.2f), Vector3.zero, new Vector3(0.042f, 0.028f, 0.03f));
            Part(side < 0 ? "EyeEmberL" : "EyeEmberR", head, smooth, statueGlow, new Vector3(0.055f * side, 0.015f, 0.218f), Vector3.zero, new Vector3(0.016f, 0.011f, 0.01f));
        }

        // 팔: 어깨에서 앞으로 뻗어 "잡으려는" 자세. 손가락 넷은 조금 굽힌다.
        for (int side = -1; side <= 1; side += 2)
        {
            Transform shoulder = Group(side < 0 ? "ArmL" : "ArmR", body, new Vector3(0.37f * side, 1.3f, 0.02f));
            shoulder.localRotation = Quaternion.Euler(70f, -8f * side, 0f); // 원기둥의 위(+y)가 앞·조금 아래를 향한다
            Part("UpperArm", shoulder, arm, statueStone, Vector3.zero, Vector3.zero, Vector3.one);
            Part("Hand", shoulder, smooth, statueStone, new Vector3(0f, 0.68f, 0f), Vector3.zero, new Vector3(0.08f, 0.1f, 0.05f));
            for (int finger = 0; finger < 4; finger++)
            {
                float x = (-0.045f + finger * 0.03f);
                Part("Finger", shoulder, cone, statueStone, new Vector3(x, 0.79f, 0.015f), new Vector3(20f, 0f, 0f), new Vector3(0.016f, 0.08f, 0.016f));
            }
        }

        // 가슴의 금 간 자국: 오래된 돌로 보이게
        Part("Crack", body, plate, statueDark, new Vector3(-0.15f, 1.15f, 0.25f), new Vector3(0f, 0f, 70f), new Vector3(0.006f, 0.16f, 0.01f));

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
        // 뚜껑 안쪽의 두 눈: 열렸을 때만 보인다 (닫혀 있으면 상자 몸통 속에 들어간다). "상자가 살아 있다!"가 바로 읽히게.
        Mesh eyeLump = NatureMeshLibrary.GetLumpySphere("Lumpy_Smooth", 2, 0.03f, 41);
        for (int side = -1; side <= 1; side += 2)
        {
            Part("Eye", lid, eyeLump, eyeAmber, new Vector3(0.2f * side, -0.035f, 0.36f), Vector3.zero, new Vector3(0.05f, 0.035f, 0.05f));
            Part("Pupil", lid, eyeLump, eyePupil, new Vector3(0.2f * side, -0.065f, 0.37f), Vector3.zero, new Vector3(0.012f, 0.012f, 0.03f));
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
