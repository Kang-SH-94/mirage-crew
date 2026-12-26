// =============================================================================
// MonsterShapeBuilder.cs  (에디터 전용)
// 역할: 몬스터 다섯 종의 모양을 코드로 만든다 (뼈대 없이 조각을 이어 붙이고, 자세 스크립트가 조각을 돌린다).
//         모래 도둑 여우  : 어깨높이 45cm, 모래빛 털, 흰 꼬리 끝. 도망칠 때 입에 가죽 돈 주머니
//         뿔바위 산양    : 어깨높이 85cm, 회갈색, 뒤로 휜 굵은 뿔과 턱수염
//         빛먹이 무리    : 손바닥만 한 먼지빛 나방 10마리. 은은하게 빛나서 어둠 속에서 보이고, 빛을 먹으면 더 밝게 빛난다 (번쩍임 없음)
//         수호 석상      : 키 2.2m, 깎은 돌. 받침돌은 제자리에 남고 석상만 움직인다
//         흉내 상자      : 진짜 상자와 같은 모양·같은 재질 (구별되면 안 된다). 열면 이빨과 혀
// 붙이는 곳: 어디에도 붙이지 않는다. MonsterSystemBuilder가 불러 쓴다.
//
// 구조: 루트(기준점 = 발바닥, MonsterView + 자세 스크립트) → "Visual" → 몸 조각들
// 그래픽 규칙 (CLAUDE.md 11번): 땅에 발이 닿는다, 크기는 2m 대원에 맞춘다, 채도 낮은 흙빛, 무기 없음.
// 충돌체: 흉내 상자만 있다 (진짜 상자와 같게). 움직이는 몬스터는 충돌체가 없다 — 판정은 서버 두뇌가 거리로 한다.
// =============================================================================
using System.Collections.Generic;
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
        // 석상은 지역 바위 사진 질감을 쓴다 (주변 바위와 어울려 "그냥 석상"처럼 보이게).
        // 이끼 낀 바위 재질은 쓰지 않는다: 움직이는 몬스터에 이끼·흙이 붙어 보이면 이상하다 (사용자 지적).
        statueStone = m.boulder;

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
    /// chestScale: 흉내 상자만 쓴다. 곁의 진짜 상자와 같은 크기 배율 (RewardSystemBuilder.NearestChestScale).
    public static MonsterView Create(MonsterKind kind, string name, Transform parent, TestMapMaterials materials, float chestScale = RewardSystemBuilder.MediumChestScale)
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
            default: BuildMimic(root, visual, materials, chestScale); break;
        }

        MonsterView view = root.AddComponent<MonsterView>();
        SetEnum(view, "kind", (int)kind);
        EditorAssetUtility.SetReference(view, "visual", visual);
        EditorAssetUtility.SetReference(view, "pose", root.GetComponent<MonsterPose>());
        if (kind == MonsterKind.LightEaters)
        {
            Transform sparks = root.transform.Find("BurnSparks");
            EditorAssetUtility.SetReference(view, "burnEffect", sparks != null ? sparks.GetComponent<ParticleSystem>() : null);
        }
        SetLayerRecursively(root, IgnoreRaycastLayer);
        if (kind == MonsterKind.MimicChest)
        {
            root.layer = 0; // 상자 몸통 충돌체는 진짜 상자처럼 사람을 막아야 한다 (Default 레이어)
        }
        return view;
    }

    // ---------------------------------------------------------------- 여우

    // 한눈에 "여우"로 읽히게 하는 특징:
    //   크고 뾰족한 귀(안쪽 밝은 털, 끝은 검정) · 호박색 눈과 세로 동공 · 가늘고 긴 주둥이(위는 주황, 아래는 흰색)와 검은 코 ·
    //   흰 볼 털뭉치와 가슴 · 검은 양말 다리 · 몸만큼 큰 북슬한 꼬리(끝은 흰색). 뒤에서 봐도 귀·꼬리 실루엣이 보인다.
    // 몸통·머리·꼬리·다리는 각각 매끈한 한 덩어리(MonsterBlobMesh)라서 이음새·마디가 보이지 않는다 (테스트 지적).
    // 움직이는 조각(머리·꼬리·다리)은 경첩 자리 안쪽까지 몸통 속으로 깊이 파고들게 만들어, 돌아가도 틈이 생기지 않는다.
    private static void BuildFox(GameObject root, Transform visual)
    {
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Smooth", 2, 0.03f, 41);
        Material[] furSet = { fur, furLight, furDark };

        // 몸통: 가슴 → 갈비 → 엉덩이가 이어진 날씬한 몸, 아래쪽과 가슴은 흰 털, 앞으로 솟은 목
        Transform body = Group("Body", visual, new Vector3(0f, 0.44f, 0f));
        MonsterBlobMesh torso = new MonsterBlobMesh(0.014f, 0.06f);
        torso.Ellipsoid(new Vector3(0f, 0.04f, 0.16f), new Vector3(0.115f, 0.135f, 0.15f), Vector3.zero, 0);
        torso.Ellipsoid(new Vector3(0f, 0.05f, 0f), new Vector3(0.11f, 0.12f, 0.18f), Vector3.zero, 0);
        torso.Ellipsoid(new Vector3(0f, 0.06f, -0.18f), new Vector3(0.105f, 0.115f, 0.13f), Vector3.zero, 0);
        torso.Ellipsoid(new Vector3(0f, -0.035f, 0.05f), new Vector3(0.08f, 0.06f, 0.2f), Vector3.zero, 1);
        torso.Ellipsoid(new Vector3(0f, 0.03f, 0.26f), new Vector3(0.075f, 0.11f, 0.06f), Vector3.zero, 1);
        torso.Capsule(new Vector3(0f, 0.09f, 0.2f), new Vector3(0f, 0.25f, 0.33f), 0.075f, 0.06f, 0);
        BlobPart("Torso", body, torso.Build("Blob_FoxTorso", 3, Vector3.forward, 8f), furSet);

        // 머리: 둥근 머리통 + 흰 볼 털뭉치(옆으로 뻗친 술) + 길고 가는 주둥이. 목 뿌리가 몸통 목 속으로 들어간다.
        Transform head = Group("Head", body, new Vector3(0f, 0.27f, 0.36f));
        MonsterBlobMesh skull = new MonsterBlobMesh(0.008f, 0.03f);
        skull.Ellipsoid(Vector3.zero, new Vector3(0.1f, 0.082f, 0.092f), Vector3.zero, 0);
        skull.Capsule(new Vector3(0f, -0.03f, -0.02f), new Vector3(0f, -0.09f, -0.1f), 0.058f, 0.06f, 0);
        for (int side = -1; side <= 1; side += 2)
        {
            skull.Ellipsoid(new Vector3(0.055f * side, -0.032f, 0.03f), new Vector3(0.052f, 0.042f, 0.055f), Vector3.zero, 1);
            // 볼 털술: 옆·아래로 뾰족하게 뻗친 흰 털. 정면에서 얼굴이 "역삼각형 + 양옆 흰 갈기"로 읽히는 핵심이라
            // 앞에서도 보이게 바깥으로 넉넉히 뻗친다 (테스트 지적: 정면 디자인이 별로 — 얼굴이 좁고 밋밋했다)
            skull.Capsule(new Vector3(0.075f * side, -0.04f, 0.015f), new Vector3(0.15f * side, -0.08f, -0.02f), 0.03f, 0.004f, 1);
            skull.Capsule(new Vector3(0.07f * side, -0.06f, 0.0f), new Vector3(0.12f * side, -0.11f, -0.03f), 0.022f, 0.004f, 1);
            // 귀: 머리와 한 덩어리로 녹여 붙인 넓은 세모 귀 (예전 원뿔 조각은 정면에서 가는 선처럼 보였다).
            // 앞을 향해 벌어진 귀 안쪽(밝은 털)이 정면에서 보이고, 끝은 검정.
            // 크기: 머리 높이만큼(약 13cm). 예전 귀(약 19cm, 몸 높이만큼)는 토끼 귀처럼 길쭉해 보였다 (테스트 지적: 여우 디자인이 이상해).
            //       밑동을 넓게, 바깥으로 더 벌려 "넓은 세모"로 읽히게 한다.
            Vector3 earBase = new Vector3(0.06f * side, 0.055f, -0.01f);
            Vector3 earUp = new Vector3(0.45f * side, 0.89f, -0.06f).normalized;
            Vector3 earTurn = new Vector3(-8f, 0f, -26f * side);
            skull.Ellipsoid(earBase + earUp * 0.045f, new Vector3(0.06f, 0.06f, 0.022f), earTurn, 0);
            skull.Ellipsoid(earBase + earUp * 0.088f, new Vector3(0.034f, 0.04f, 0.017f), earTurn, 0);
            skull.Ellipsoid(earBase + earUp * 0.055f + new Vector3(0f, 0f, 0.012f), new Vector3(0.04f, 0.046f, 0.012f), earTurn, 1); // 귀 안쪽 털
            skull.Ellipsoid(earBase + earUp * 0.122f, new Vector3(0.019f, 0.025f, 0.013f), earTurn, 2);                           // 검은 귀 끝
        }
        skull.Capsule(new Vector3(0f, -0.002f, 0.05f), new Vector3(0f, -0.016f, 0.195f), 0.042f, 0.015f, 0);  // 주둥이 위 (주황)
        skull.Capsule(new Vector3(0f, -0.03f, 0.05f), new Vector3(0f, -0.03f, 0.19f), 0.04f, 0.014f, 1);      // 주둥이 아래·턱 (흰색)
        skull.Ellipsoid(new Vector3(0f, 0.05f, 0.04f), new Vector3(0.062f, 0.035f, 0.06f), Vector3.zero, 0);  // 이마 골
        BlobPart("Skull", head, skull.Build("Blob_FoxHead", 3, Vector3.forward, 10f), new[] { fur, furLight, furDark });
        Part("Nose", head, lump, furDark, new Vector3(0f, -0.018f, 0.207f), Vector3.zero, new Vector3(0.021f, 0.017f, 0.016f));
        Part("Mouth", head, lump, furDark, new Vector3(0f, -0.044f, 0.15f), new Vector3(0f, 0f, 0f), new Vector3(0.022f, 0.004f, 0.035f));
        BuildEye(head, lump, new Vector3(-0.052f, 0.02f, 0.076f), 0.029f, true, eyeAmber);
        BuildEye(head, lump, new Vector3(0.052f, 0.02f, 0.076f), 0.029f, true, eyeAmber);

        // 입에 문 돈 주머니 (도망칠 때만 보인다): 끈을 물고, 졸라맨 주름 입구 + 불룩한 가죽 자루 + 삐져나온 금화
        GameObject pouch = Group("Pouch", head, new Vector3(0.04f, -0.05f, 0.16f)).gameObject;
        MonsterBlobMesh bag = new MonsterBlobMesh(0.006f, 0.012f);
        bag.Ellipsoid(new Vector3(0.02f, -0.11f, 0f), new Vector3(0.055f, 0.06f, 0.05f), Vector3.zero, 0);
        bag.Capsule(new Vector3(0.02f, -0.06f, 0f), new Vector3(0.017f, -0.042f, 0f), 0.022f, 0.012f, 0);   // 졸라맨 목
        bag.Ellipsoid(new Vector3(0.017f, -0.034f, 0f), new Vector3(0.022f, 0.01f, 0.02f), Vector3.zero, 0); // 주름진 입구
        BlobPart("Bag", pouch.transform, bag.Build("Blob_FoxPouch", 1, Vector3.up, 12f), new[] { leather });
        Part("Cord", pouch.transform, lump, furDark, new Vector3(-0.005f, -0.012f, 0f), new Vector3(0f, 0f, 35f), new Vector3(0.008f, 0.03f, 0.008f));
        Part("Tie", pouch.transform, lump, furDark, new Vector3(0.017f, -0.045f, 0f), Vector3.zero, new Vector3(0.024f, 0.008f, 0.024f));
        Part("Coin", pouch.transform, lump, gold, new Vector3(0.03f, -0.03f, 0.012f), new Vector3(70f, 0f, 20f), new Vector3(0.022f, 0.006f, 0.022f));
        pouch.SetActive(false);

        // 꼬리: 몸 뒤(엉덩이 속)에서 시작해 굵어지는 북슬한 꼬리, 끝은 흰색
        Transform tail = Group("Tail", body, new Vector3(0f, 0.09f, -0.3f));
        tail.localRotation = Quaternion.Euler(-15f, 0f, 0f);
        // 모양: 뿌리는 가늘고, 가운데가 가장 굵은 붓처럼 부풀었다가 흰 끝으로 모인다. 살짝 위로 휜다.
        //       예전 꼬리는 원기둥처럼 굵기가 고르고 끝만 둥글어 "막대"로 보였다 (테스트 지적: 여우 디자인이 이상해).
        MonsterBlobMesh tailBlob = new MonsterBlobMesh(0.014f, 0.05f);
        tailBlob.Capsule(new Vector3(0f, -0.01f, 0.08f), new Vector3(0f, 0f, -0.08f), 0.035f, 0.05f, 0);
        tailBlob.Ellipsoid(new Vector3(0f, 0.005f, -0.17f), new Vector3(0.075f, 0.072f, 0.12f), Vector3.zero, 0);
        tailBlob.Ellipsoid(new Vector3(0f, 0.02f, -0.31f), new Vector3(0.11f, 0.1f, 0.15f), new Vector3(-6f, 0f, 0f), 0);
        tailBlob.Ellipsoid(new Vector3(0f, 0.04f, -0.45f), new Vector3(0.08f, 0.075f, 0.1f), new Vector3(-10f, 0f, 0f), 0);
        tailBlob.Ellipsoid(new Vector3(0f, 0.058f, -0.55f), new Vector3(0.05f, 0.048f, 0.065f), new Vector3(-12f, 0f, 0f), 1);
        BlobPart("TailBrush", tail, tailBlob.Build("Blob_FoxTail", 2, Vector3.forward, 8f), new[] { fur, furLight });

        // 다리: 어깨·엉덩이 살 → 허벅지 → 검은 양말 → 발. 뒷다리는 발목(뒤꿈치)이 뒤로 꺾인다.
        Mesh frontLeg = FoxLeg("Blob_FoxLegFront", false);
        Mesh backLeg = FoxLeg("Blob_FoxLegBack", true);
        Vector3[] hips =
        {
            new Vector3(-0.062f, 0f, 0.19f), new Vector3(0.062f, 0f, 0.19f),
            new Vector3(-0.062f, 0f, -0.19f), new Vector3(0.062f, 0f, -0.19f),
        };
        string[] names = { "LegFL", "LegFR", "LegBL", "LegBR" };
        Transform[] legs = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            legs[i] = Group(names[i], body, hips[i]);
            BlobPart("Leg", legs[i], i < 2 ? frontLeg : backLeg, furSet);
        }

        FoxPose pose = root.AddComponent<FoxPose>();
        EditorAssetUtility.SetReference(pose, "body", body);
        EditorAssetUtility.SetReference(pose, "head", head);
        EditorAssetUtility.SetReference(pose, "tail", tail);
        EditorAssetUtility.SetReferenceArray(pose, "legs", legs);
        EditorAssetUtility.SetReference(pose, "pouch", pouch);
    }

    // 여우 다리 한 짝 (경첩 = 원점, 발바닥 = y -0.44). 위쪽 살덩이는 몸통 속까지 올라가 이음새를 감춘다.
    private static Mesh FoxLeg(string name, bool hindLeg)
    {
        MonsterBlobMesh leg = new MonsterBlobMesh(0.011f, 0.03f);
        float hock = hindLeg ? -0.035f : 0.005f; // 뒷다리 발목은 뒤로
        // 허벅지 살은 몸통 속으로 깊이 넣고(위로 높게, 옆으로 좁게) 다리 위쪽만 몸 밖으로 나오게 한다.
        // 예전에는 허벅지 덩어리가 몸통 옆으로 둥글게 튀어나와 다리마다 혹처럼 보였다 (테스트 지적: 여우 디자인이 이상해).
        leg.Ellipsoid(new Vector3(0f, 0.04f, hindLeg ? -0.01f : 0.005f), hindLeg ? new Vector3(0.033f, 0.11f, 0.07f) : new Vector3(0.03f, 0.1f, 0.052f), Vector3.zero, 0);
        // 굵기: 정면에서 막대처럼 가늘어 보이지 않게 하되, 실제 여우처럼 발목으로 갈수록 가늘게 (테스트 지적: 정면 디자인)
        leg.Capsule(new Vector3(0f, -0.03f, 0f), new Vector3(0f, -0.22f, hock), 0.038f, 0.026f, 0);
        leg.Capsule(new Vector3(0f, -0.22f, hock), new Vector3(0f, -0.41f, 0.008f), 0.025f, 0.02f, 2);
        leg.Ellipsoid(new Vector3(0f, -0.423f, 0.024f), new Vector3(0.027f, 0.017f, 0.04f), Vector3.zero, 2);
        return leg.Build(name, 3, Vector3.up, 10f);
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
        // 눈꺼풀 테: 눈 위를 덮는 얇은 털 띠 → 눈이 얼굴에 "박혀" 보이고 표정이 생긴다
        Part("Lid", head, lump, furDark, position + new Vector3(0f, size * 0.55f, -size * 0.1f), new Vector3(-10f, 0f, 0f), new Vector3(size * 1.15f, size * 0.35f, size * 0.95f));
    }

    // ---------------------------------------------------------------- 산양

    // 특징: 뒤로 크게 말린 굵은 뿔(마디 고리가 있는 한 줄기), 가로 동공의 호박색 눈, 턱수염, 밝은 주둥이,
    //       어깨 혹과 배 아래 덥수룩한 털술, 검은 발굽. 머리를 숙이면 뿔이 앞을 향해 "들이받을" 실루엣이 된다. 어깨높이 약 90cm.
    private static void BuildGoat(GameObject root, Transform visual)
    {
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Smooth", 2, 0.03f, 41);
        Mesh cone = ProceduralMeshLibrary.GetCone("Cone_Ear", 1f, 1f, 12);
        Material[] hairSet = { goatHair, goatLight, furDark };

        Transform body = Group("Body", visual, new Vector3(0f, 0.66f, 0f));
        MonsterBlobMesh torso = new MonsterBlobMesh(0.02f, 0.08f);
        torso.Ellipsoid(new Vector3(0f, 0.12f, 0f), new Vector3(0.23f, 0.24f, 0.44f), Vector3.zero, 0);
        torso.Ellipsoid(new Vector3(0f, 0.2f, 0.24f), new Vector3(0.22f, 0.24f, 0.22f), Vector3.zero, 0);
        torso.Ellipsoid(new Vector3(0f, 0.15f, -0.3f), new Vector3(0.2f, 0.2f, 0.2f), Vector3.zero, 0);
        torso.Ellipsoid(new Vector3(0f, -0.03f, 0.02f), new Vector3(0.16f, 0.1f, 0.3f), Vector3.zero, 1);
        torso.Capsule(new Vector3(0f, 0.2f, 0.3f), new Vector3(0f, 0.34f, 0.46f), 0.13f, 0.1f, 0);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 8; i++)
            {
                // 몸 옆구리를 따라 치마처럼 늘어진 덥수룩한 긴 털: 납작한 털 다발이 겹쳐 물결 진 아랫단을 만든다
                // (배 밑에 짧고 둥근 술을 달면 젖꼭지처럼 보여서, 옆구리에 넓적한 다발로 늘어뜨린다)
                float z = -0.36f + i * 0.1f;
                float drop = 0.11f + (i % 3) * 0.02f;
                torso.Ellipsoid(new Vector3(0.2f * side, -0.01f, z), new Vector3(0.035f, drop, 0.065f), new Vector3(0f, 0f, 8f * side), 0);
            }
            // 어깨 혹 위 갈기
            torso.Capsule(new Vector3(0.05f * side, 0.38f, 0.22f), new Vector3(0.09f * side, 0.42f, 0.05f), 0.05f, 0.01f, 0);
        }
        torso.Capsule(new Vector3(0f, 0.25f, -0.44f), new Vector3(0f, 0.33f, -0.52f), 0.04f, 0.012f, 1); // 짧게 선 꼬리
        BlobPart("Torso", body, torso.Build("Blob_GoatTorso", 3, Vector3.forward, 5f), hairSet);

        // 머리: 목 끝(앞 위)에 경첩. 고개를 숙이면 뿔이 앞을 향한다.
        Transform head = Group("Head", body, new Vector3(0f, 0.34f, 0.46f));
        MonsterBlobMesh skull = new MonsterBlobMesh(0.012f, 0.05f);
        skull.Capsule(new Vector3(0f, -0.02f, -0.02f), new Vector3(0f, -0.12f, -0.12f), 0.1f, 0.11f, 0);
        skull.Ellipsoid(new Vector3(0f, 0.08f, 0.1f), new Vector3(0.11f, 0.12f, 0.15f), new Vector3(25f, 0f, 0f), 0);
        skull.Capsule(new Vector3(0f, 0.06f, 0.15f), new Vector3(0f, 0.01f, 0.29f), 0.08f, 0.055f, 1);
        skull.Capsule(new Vector3(0f, -0.04f, 0.2f), new Vector3(0f, -0.2f, 0.22f), 0.035f, 0.006f, 1); // 턱수염
        skull.Capsule(new Vector3(0f, 0.17f, 0.12f), new Vector3(0f, 0.12f, 0.24f), 0.04f, 0.02f, 0);    // 이마 콧등
        BlobPart("Skull", head, skull.Build("Blob_GoatHead", 2, Vector3.forward, 6f), new[] { goatHair, goatLight });
        Part("Nose", head, lump, furDark, new Vector3(0f, 0.012f, 0.338f), Vector3.zero, new Vector3(0.04f, 0.022f, 0.018f));
        Part("Mouth", head, lump, furDark, new Vector3(0f, -0.035f, 0.3f), Vector3.zero, new Vector3(0.035f, 0.005f, 0.03f));
        BuildEye(head, lump, new Vector3(-0.095f, 0.12f, 0.15f), 0.034f, false, eyeAmber);
        BuildEye(head, lump, new Vector3(0.095f, 0.12f, 0.15f), 0.034f, false, eyeAmber);
        Part("EarL", head, cone, goatHair, new Vector3(-0.11f, 0.11f, 0.04f), new Vector3(0f, 0f, 80f), new Vector3(0.04f, 0.12f, 0.016f));
        Part("EarR", head, cone, goatHair, new Vector3(0.11f, 0.11f, 0.04f), new Vector3(0f, 0f, -80f), new Vector3(0.04f, 0.12f, 0.016f));
        // 뿔: 이마에서 위·뒤로 솟아 크게 말려 내려오는 한 줄기. 마디 고리(굵기 물결)로 산양 뿔 결을 낸다.
        for (int side = -1; side <= 1; side += 2)
        {
            Transform hornRoot = Group(side < 0 ? "HornL" : "HornR", head, new Vector3(0.055f * side, 0.17f, 0.08f));
            hornRoot.localRotation = Quaternion.Euler(-10f, 0f, -22f * side);
            BlobPart("Horn", hornRoot, GoatHorn(side < 0 ? "Blob_GoatHornL" : "Blob_GoatHornR", side), new[] { horn });
        }

        Mesh frontLeg = GoatLeg("Blob_GoatLegFront", false);
        Mesh backLeg = GoatLeg("Blob_GoatLegBack", true);
        Vector3[] hips =
        {
            new Vector3(-0.14f, 0f, 0.3f), new Vector3(0.14f, 0f, 0.3f),
            new Vector3(-0.14f, 0f, -0.32f), new Vector3(0.14f, 0f, -0.32f),
        };
        string[] names = { "LegFL", "LegFR", "LegBL", "LegBR" };
        Transform[] legs = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            legs[i] = Group(names[i], body, hips[i]);
            BlobPart("Leg", legs[i], i < 2 ? frontLeg : backLeg, hairSet);
        }

        GoatPose pose = root.AddComponent<GoatPose>();
        EditorAssetUtility.SetReference(pose, "body", body);
        EditorAssetUtility.SetReference(pose, "head", head);
        EditorAssetUtility.SetReferenceArray(pose, "legs", legs);
    }

    // 산양 뿔 한 쪽: 뿌리(원점)에서 위로 솟아 뒤로 말려 내려온다. 짝수 마디마다 조금 굵게 해서 고리 결을 낸다.
    private static Mesh GoatHorn(string name, int side)
    {
        MonsterBlobMesh blob = new MonsterBlobMesh(0.009f, 0.02f);
        const int steps = 12;
        Vector3 previous = Vector3.zero;
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            float angle = t * 250f * Mathf.Deg2Rad;              // 위로 솟았다가 뒤로, 아래로 말린다
            float radius = 0.16f - t * 0.06f;                    // 말릴수록 작은 원
            Vector3 point = new Vector3(side * 0.06f * t, Mathf.Sin(angle) * radius, (Mathf.Cos(angle) - 1f) * radius);
            float thickness = Mathf.Lerp(0.058f, 0.012f, t) * (i % 2 == 0 ? 1.08f : 0.96f);
            float previousThickness = Mathf.Lerp(0.058f, 0.012f, (i - 1) / (float)steps);
            blob.Capsule(previous, point, previousThickness, thickness, 0);
            previous = point;
        }
        return blob.Build(name, 1, Vector3.up, 8f);
    }

    // 산양 다리 한 짝 (경첩 = 원점, 발바닥 = y -0.66): 허벅지 살 → 밝은 정강이 → 검은 발굽. 뒷다리는 발목이 뒤로.
    private static Mesh GoatLeg(string name, bool hindLeg)
    {
        MonsterBlobMesh leg = new MonsterBlobMesh(0.014f, 0.045f);
        float hock = hindLeg ? -0.06f : 0f;
        leg.Ellipsoid(new Vector3(0f, 0f, 0f), hindLeg ? new Vector3(0.085f, 0.16f, 0.12f) : new Vector3(0.075f, 0.14f, 0.1f), Vector3.zero, 0);
        leg.Capsule(new Vector3(0f, -0.05f, 0f), new Vector3(0f, -0.35f, hock), 0.065f, 0.042f, 0);
        leg.Capsule(new Vector3(0f, -0.35f, hock), new Vector3(0f, -0.58f, 0.01f), 0.04f, 0.033f, 1);
        leg.Capsule(new Vector3(0f, -0.59f, 0.012f), new Vector3(0f, -0.615f, 0.02f), 0.04f, 0.045f, 2);
        return leg.Build(name, 3, Vector3.up, 6f);
    }

    // ---------------------------------------------------------------- 빛먹이 무리

    // 특징: 손바닥만 한 먼지빛 나방 떼. 한 마리마다 털 많은 통통한 몸(가슴·배 마디가 이어진 한 덩어리), 넓게 펼친 두 쌍의 날개
    //       (살짝 빛나고, 날개마다 어두운 눈무늬), 빛나는 두 눈, 깃털 더듬이.
    //       어두운 동굴에서 랜턴을 향해 몰려오는 "눈 달린 날벌레 무리"로 읽히게 한다.
    private static void BuildLightEaters(GameObject root, Transform visual)
    {
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Smooth", 2, 0.03f, 41);
        Mesh wingMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_Moth", 2, 0.05f, 57);
        Mesh antenna = NatureMeshLibrary.GetTaperedCylinder("Taper_Antenna", 0.003f, 0.0015f, 0.06f, 5);
        // 몸 한 덩어리는 모든 나방이 같이 쓴다 (메시 하나 → 비용이 작다)
        MonsterBlobMesh bodyBlob = new MonsterBlobMesh(0.004f, 0.006f); // 손바닥만 한 몸이라 칸을 키워 점 수를 줄인다 (14마리가 같은 메시를 쓴다)
        bodyBlob.Ellipsoid(Vector3.zero, new Vector3(0.019f, 0.019f, 0.026f), Vector3.zero, 0);                        // 가슴 (털 많은 목둘레)
        bodyBlob.Capsule(new Vector3(0f, -0.002f, -0.015f), new Vector3(0f, -0.006f, -0.062f), 0.017f, 0.006f, 0);   // 배 (끝으로 가늘게)
        bodyBlob.Ellipsoid(new Vector3(0f, 0.004f, 0.04f), new Vector3(0.014f, 0.013f, 0.012f), Vector3.zero, 0);     // 머리
        for (int ring = 0; ring < 3; ring++)
        {
            // 배 마디: 살짝 부푼 고리 세 개
            bodyBlob.Ellipsoid(new Vector3(0f, -0.003f, -0.025f - ring * 0.012f), new Vector3(0.016f - ring * 0.003f, 0.015f - ring * 0.003f, 0.005f), Vector3.zero, 0);
        }
        Mesh mothBodyMesh = bodyBlob.Build("Blob_MothBody", 1, Vector3.forward, 30f);
        // 10마리: 예전 14마리 + 넓은 궤도는 길목을 꽉 막아 보였다 (테스트 지적: "덩치가 너무 커서 길목을 틀어막는 수준")
        const int count = 10;
        Transform[] critters = new Transform[count];
        List<Renderer> wings = new List<Renderer>(count * 4);
        for (int i = 0; i < count; i++)
        {
            // 한 마리 = 빈 부모 하나. 자세 스크립트가 부모의 자리·방향·폭(날갯짓)을 바꾼다.
            float size = 1f + (i % 3) * 0.12f;
            Transform critter = Group("Critter_" + (i + 1), visual, new Vector3(0f, 1.3f, 0f));
            critter.localScale = Vector3.one * size;
            BlobPart("Body", critter, mothBodyMesh, new[] { mothBody });
            Part("EyeL", critter, lump, mothEye, new Vector3(-0.01f, 0.007f, 0.047f), Vector3.zero, Vector3.one * 0.0075f);
            Part("EyeR", critter, lump, mothEye, new Vector3(0.01f, 0.007f, 0.047f), Vector3.zero, Vector3.one * 0.0075f);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject front = Part("WingFront", critter, wingMesh, mothWing, new Vector3(0.058f * side, 0.006f, 0.012f), new Vector3(0f, -20f * side, 8f * side), new Vector3(0.062f, 0.004f, 0.038f));
                GameObject back = Part("WingBack", critter, wingMesh, mothWing, new Vector3(0.042f * side, 0.003f, -0.03f), new Vector3(0f, 25f * side, 8f * side), new Vector3(0.042f, 0.004f, 0.028f));
                wings.Add(front.GetComponent<Renderer>()); // 빛을 먹은 뒤 날개가 빛난다 (LightEatersPose)
                wings.Add(back.GetComponent<Renderer>());
                // 날개 눈무늬: 앞날개 위의 어두운 점 (날개 면 바로 위에 얹는다)
                Part("WingSpot", critter, lump, mothBody, new Vector3(0.068f * side, 0.0115f, 0.012f), new Vector3(0f, -20f * side, 8f * side), new Vector3(0.016f, 0.0015f, 0.012f));
                Part("Antenna", critter, antenna, mothBody, new Vector3(0.005f * side, 0.012f, 0.046f), new Vector3(55f, 0f, -25f * side), Vector3.one);
                Part("AntennaPlume", critter, lump, mothBody, new Vector3(0.016f * side, 0.039f, 0.082f), new Vector3(55f, 0f, -25f * side), new Vector3(0.006f, 0.014f, 0.003f));
            }
            foreach (MeshRenderer renderer in critter.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 작아서 그림자는 비용만 든다
            }
            critters[i] = critter;
        }
        // 빛을 먹은 뒤 켜는 작은 불빛 (무리 가운데, 그림자 없음). 평소엔 꺼져 있다.
        GameObject glowObject = new GameObject("FedGlow");
        glowObject.transform.SetParent(visual, false);
        glowObject.transform.localPosition = new Vector3(0f, 1.3f, 0f);
        Light glow = glowObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = TestMapMaterials.HexColor("#F2A85A");
        glow.range = 3.5f;
        glow.intensity = 0f;
        glow.shadows = LightShadows.None;
        glow.enabled = false;

        BuildSwarmBurnSparks(root.transform);

        LightEatersPose pose = root.AddComponent<LightEatersPose>();
        EditorAssetUtility.SetReferenceArray(pose, "critters", critters);
        EditorAssetUtility.SetReferenceArray(pose, "glowRenderers", wings.ToArray());
        EditorAssetUtility.SetReference(pose, "glowLight", glow);
    }

    // 무리가 화로 불에 날아들어 탈 때 한 번 터지는 불티: 작은 주황 불똥이 위로 흩날리다 사그라든다.
    // 몸(visual) 밖 루트에 둬서 몸이 줄어 사라져도 불티는 끝까지 보인다. 번쩍이지 않게 보통 색(HDR 아님), 개수는 적게.
    private static void BuildSwarmBurnSparks(Transform root)
    {
        GameObject go = new GameObject("BurnSparks");
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(0f, 1.3f, 0f);
        ParticleSystem particles = go.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = particles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 1.3f; // 무리가 한 마리씩 타는 시간 동안 불똥이 이어서 난다 (LightEatersPose.burnSpreadSeconds)
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.0f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
        main.startColor = new ParticleSystem.MinMaxGradient(TestMapMaterials.HexColor("#FFC27A"), TestMapMaterials.HexColor("#E8783E"));
        main.gravityModifier = -0.15f; // 뜨거운 불똥이라 살짝 떠오른다
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 48;
        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 26f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) }); // 맨 처음 불똥이 확 퍼진다 (번쩍임 없는 작은 점)
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.35f;
        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(TestMapMaterials.HexColor("#8A5A3A"), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = TrapEffectsSetup.CreateOrLoadParticleMaterial();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        BuildSwarmBurnAsh(go.transform);
    }

    // 타고 남은 재 연기: 옅은 회갈색 덩이가 천천히 피어올라 흩어진다 (불똥 시스템의 자식이라 같이 한 번 난다).
    // 투명도를 낮게(최대 0.22) 해서 눈이 편하고, 큰 덩이 몇 개뿐이라 비용이 작다.
    private static void BuildSwarmBurnAsh(Transform parent)
    {
        GameObject go = new GameObject("BurnAsh");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0.2f, 0f);
        ParticleSystem ash = go.AddComponent<ParticleSystem>();
        ash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ash.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 1.2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
        main.startColor = new ParticleSystem.MinMaxGradient(TestMapMaterials.HexColor("#9A8F8A"), TestMapMaterials.HexColor("#6E6560"));
        main.gravityModifier = -0.05f; // 가볍게 위로
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 12;
        ParticleSystem.EmissionModule emission = ash.emission;
        emission.rateOverTime = 7f;
        ParticleSystem.ShapeModule shape = ash.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.3f;
        ParticleSystem.SizeOverLifetimeModule size = ash.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.5f))); // 피어오르며 퍼진다
        ParticleSystem.ColorOverLifetimeModule color = ash.colorOverLifetime;
        color.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.22f, 0.25f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = TrapEffectsSetup.CreateOrLoadParticleMaterial();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    // ---------------------------------------------------------------- 석상

    // 특징: 무덤을 지키는 문지기 석상. 투구를 쓰고 넓은 소매 옷을 입은 채, 몸 앞에 세운 칼자루에 두 손을 포갠 곧은 자세.
    //       깊은 눈구멍 속 희미한 불씨. 움직이는 몬스터라 이끼·흙·붙은 돌은 두지 않는다.
    //       유적의 다른 석상(CreateStatueDecoy)과 똑같이 생겨서, 어느 것이 움직이는지 의심하게 만든다.
    private static void BuildStatue(GameObject root, Transform visual)
    {
        Transform body = Group("Body", visual, Vector3.zero);
        BuildStatueShape(body);
        StatuePose pose = root.AddComponent<StatuePose>();
        EditorAssetUtility.SetReference(pose, "body", body);
    }

    // 석상 모양 (움직이는 석상과 장식 석상이 함께 쓴다 → 늘 똑같이 생긴다)
    // 참고한 자료 (docs/design-references.md): 왕릉 앞 무인석·수·당 무덤 문지기상 — 넓은 소매 옷에 투구, 칼을 몸 앞에
    // 세우고 두 손을 칼자루에 얹은 곧은 자세. 사람이 "무덤을 지키는 석상"으로 바로 읽는 자세라서 골랐다.
    // 예전의 "두 팔을 앞으로 뻗은" 자세는 조각상이 아니라 좀비처럼 보였다 (테스트 지적: 팔이 부자연스럽다).
    // 사람 비율(머리 약 0.3m, 어깨 폭 0.6m, 키 약 2m)로 만들고, 칼 끝은 받침돌에 닿는다.
    // 돌은 한 덩어리로 깎은 것처럼 옷·갑옷·소매·투구를 모두 한 메시로 녹여 붙인다 (판을 덧붙이면 종이처럼 보였다).
    // 칼만 모서리가 선 판으로 따로 붙인다.
    private static void BuildStatueShape(Transform body)
    {
        Mesh smooth = NatureMeshLibrary.GetLumpySphere("Lumpy_StatueHead", 2, 0.03f, 63);
        Mesh plate = ProceduralMeshLibrary.GetRoundedBox("RBox_StatuePlate", new Vector3(1f, 1f, 1f), 0.15f, 2);
        Mesh blade = ProceduralMeshLibrary.GetRoundedBox("RBox_StatueBlade", new Vector3(1f, 1f, 1f), 0.04f, 2);

        // 한 덩어리 돌: 이음 폭(blend)을 작게 둬서 주름·갑옷·소매의 모서리가 또렷하게 선다 (테스트 지적: 말랑해 보였다)
        MonsterBlobMesh stone = new MonsterBlobMesh(0.02f, 0.03f);

        // ---- 옷자락: 발등까지 내려오는 긴 옷. 허리(반지름 0.22)에서 밑단(0.33)으로 고르게 넓어지는 원뿔 하나 +
        //      바닥이 평평한 밑단 띠 (타원을 층층이 쌓으면 층마다 골이 생겨 주름 대신 줄무늬처럼 보였다)
        stone.Capsule(new Vector3(0f, 0.3f, 0f), new Vector3(0f, 1.0f, 0f), 0.31f, 0.22f, 0);
        stone.Box(new Vector3(0f, 0.09f, 0f), new Vector3(0.33f, 0.09f, 0.29f), Vector3.zero, 0.07f, 0);
        for (int i = 0; i < 9; i++)
        {
            // 세로 주름: 허리에서는 몸에 붙고 아래로 갈수록 바깥으로 벌어지는 굵은 골 (끌로 판 듯 또렷하게)
            float angle = -120f + i * 30f;
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            Vector3 top = new Vector3(dir.x * 0.21f, 0.98f, dir.z * 0.21f);
            Vector3 bottom = new Vector3(dir.x * 0.33f, 0.03f, dir.z * 0.3f);
            stone.Capsule(top, bottom, 0.02f, 0.04f, 0);
        }
        // 밑단 아래로 나온 두 발끝 (신발 코)
        for (int side = -1; side <= 1; side += 2)
        {
            stone.Ellipsoid(new Vector3(0.1f * side, 0.045f, 0.27f), new Vector3(0.065f, 0.045f, 0.09f), Vector3.zero, 0);
        }
        // 허리띠: 옷과 갑옷 사이를 두른 띠 (몸에 붙어 살짝 솟은 테)
        stone.Ellipsoid(new Vector3(0f, 1.06f, 0f), new Vector3(0.26f, 0.05f, 0.19f), Vector3.zero, 0);
        stone.Carve(new Vector3(0.38f, 0.05f, 0.25f), 0.1f); // 밑단 귀퉁이가 떨어져 나간 자리

        // ---- 윗몸: 갑옷 입은 가슴, 넓은 소매, 칼자루 위에 포갠 두 손, 목과 머리
        stone.Ellipsoid(new Vector3(0f, 1.3f, 0f), new Vector3(0.27f, 0.3f, 0.18f), Vector3.zero, 0);      // 가슴·배
        stone.Box(new Vector3(0f, 1.32f, 0.07f), new Vector3(0.2f, 0.2f, 0.12f), Vector3.zero, 0.06f, 0);  // 가슴 갑옷판
        stone.Capsule(new Vector3(0f, 1.55f, 0f), new Vector3(0f, 1.66f, 0.02f), 0.075f, 0.07f, 0);         // 목
        stone.Ellipsoid(new Vector3(0f, 1.78f, 0.02f), new Vector3(0.115f, 0.15f, 0.13f), Vector3.zero, 0); // 머리
        stone.Ellipsoid(new Vector3(0f, 1.69f, 0.09f), new Vector3(0.08f, 0.05f, 0.06f), Vector3.zero, 0);  // 턱
        stone.Box(new Vector3(0f, 1.77f, 0.15f), new Vector3(0.018f, 0.045f, 0.025f), new Vector3(-12f, 0f, 0f), 0.012f, 0); // 코
        stone.Box(new Vector3(0f, 1.84f, 0.12f), new Vector3(0.09f, 0.018f, 0.03f), Vector3.zero, 0.012f, 0); // 이마 눈썹 뼈
        // 투구: 머리 위·뒤를 덮는 둥근 투구 + 목 뒤 드림
        stone.Ellipsoid(new Vector3(0f, 1.86f, -0.01f), new Vector3(0.135f, 0.11f, 0.145f), Vector3.zero, 0);
        stone.Box(new Vector3(0f, 1.7f, -0.09f), new Vector3(0.13f, 0.09f, 0.05f), new Vector3(-10f, 0f, 0f), 0.03f, 0);
        stone.Box(new Vector3(0f, 1.845f, -0.01f), new Vector3(0.14f, 0.018f, 0.15f), Vector3.zero, 0.012f, 0);           // 투구 테
        stone.Box(new Vector3(0f, 1.98f, -0.02f), new Vector3(0.016f, 0.04f, 0.12f), Vector3.zero, 0.01f, 0);             // 투구 볏
        for (int side = -1; side <= 1; side += 2)
        {
            // 볼 가리개: 투구 테에서 귀 옆으로 내려와 얼굴을 감싼다
            stone.Box(new Vector3(0.112f * side, 1.74f, 0.03f), new Vector3(0.012f, 0.07f, 0.06f), new Vector3(0f, 15f * side, 0f), 0.01f, 0);
        }

        // 칼자루 끝(손이 얹히는 자리)
        Vector3 pommel = new Vector3(0f, 1.06f, 0.33f);
        for (int side = -1; side <= 1; side += 2)
        {
            // 어깨: 둥근 어깨 + 겹친 어깨 갑옷 두 장 (모서리가 선 판)
            Vector3 shoulder = new Vector3(0.27f * side, 1.46f, 0f);
            stone.Ellipsoid(shoulder, new Vector3(0.12f, 0.1f, 0.12f), Vector3.zero, 0);
            stone.Box(shoulder + new Vector3(0.04f * side, 0.03f, 0f), new Vector3(0.11f, 0.03f, 0.13f), new Vector3(0f, 0f, -24f * side), 0.015f, 0);
            stone.Box(shoulder + new Vector3(0.07f * side, -0.05f, 0f), new Vector3(0.09f, 0.03f, 0.12f), new Vector3(0f, 0f, -38f * side), 0.015f, 0);
            // 팔: 위팔은 몸 옆으로 자연스럽게 내려오고(팔꿈치는 몸 옆 조금 앞), 아래팔이 안쪽 앞으로 꺾여 손이 칼자루에 모인다
            Vector3 elbow = new Vector3(0.31f * side, 1.13f, 0.08f);
            Vector3 wrist = new Vector3(0.07f * side, 1.08f, 0.3f);
            stone.Capsule(shoulder + new Vector3(0.01f * side, -0.04f, 0f), elbow, 0.085f, 0.075f, 0);
            // 넓은 소매: 팔꿈치에서 손목으로 갈수록 넓어지고, 소매 끝 아래로 천이 늘어진다
            stone.Capsule(elbow, wrist, 0.08f, 0.1f, 0);
            stone.Ellipsoid(Vector3.Lerp(elbow, wrist, 0.65f) + new Vector3(0f, -0.11f, -0.01f), new Vector3(0.09f, 0.13f, 0.07f), new Vector3(0f, -40f * side, 0f), 0);
            stone.Box(wrist + new Vector3(0f, -0.01f, -0.01f), new Vector3(0.1f, 0.1f, 0.018f), new Vector3(0f, -48f * side, 0f), 0.012f, 0); // 소매 끝단
        }
        // 손: 왼손이 칼자루 끝을 감싸고, 오른손이 그 위에 포개졌다. 손가락은 아래 손등을 넘어 앞으로 굽는다
        stone.Ellipsoid(pommel + new Vector3(-0.025f, 0.0f, 0f), new Vector3(0.065f, 0.045f, 0.07f), new Vector3(0f, 0f, 8f), 0);
        stone.Ellipsoid(pommel + new Vector3(0.02f, 0.05f, -0.005f), new Vector3(0.065f, 0.04f, 0.07f), new Vector3(0f, 0f, -6f), 0);
        for (int finger = 0; finger < 4; finger++)
        {
            float x = 0.055f - finger * 0.028f;
            Vector3 knuckle = pommel + new Vector3(x, 0.07f, 0.045f);
            stone.Capsule(knuckle, knuckle + new Vector3(0f, -0.015f, 0.035f), 0.014f, 0.013f, 0);
            stone.Capsule(knuckle + new Vector3(0f, -0.015f, 0.035f), knuckle + new Vector3(0f, -0.06f, 0.045f), 0.013f, 0.011f, 0);
        }
        stone.Carve(new Vector3(-0.38f, 1.52f, 0.1f), 0.06f);  // 왼쪽 어깨 갑옷 끝이 떨어져 나간 자리
        stone.Carve(new Vector3(0.13f, 1.97f, 0.08f), 0.05f);  // 투구 오른쪽 위 이 빠진 자리
        BlobPart("Carved", body, stone.Build("Blob_StatueBody", 1, Vector3.up, 1.5f), new[] { statueStone });

        // ---- 깎아 붙인 부품: 칼 (모서리가 선 판)
        Part("BeltBuckle", body, plate, statueStone, new Vector3(0f, 1.06f, 0.185f), Vector3.zero, new Vector3(0.08f, 0.07f, 0.03f));
        // 칼: 칼끝이 받침돌에 닿고, 코등이 위 손잡이는 두 손 속으로 들어간다
        Part("SwordBlade", body, blade, statueStone, new Vector3(0f, 0.47f, 0.34f), Vector3.zero, new Vector3(0.085f, 0.86f, 0.025f));
        Part("SwordRidge", body, blade, statueStone, new Vector3(0f, 0.5f, 0.353f), Vector3.zero, new Vector3(0.018f, 0.78f, 0.008f));
        Part("SwordTip", body, blade, statueStone, new Vector3(0f, 0.04f, 0.34f), new Vector3(0f, 0f, 45f), new Vector3(0.06f, 0.06f, 0.024f));
        Part("SwordGuard", body, plate, statueStone, new Vector3(0f, 0.92f, 0.34f), Vector3.zero, new Vector3(0.3f, 0.045f, 0.07f));
        Part("SwordGrip", body, blade, statueStone, new Vector3(0f, 0.99f, 0.33f), Vector3.zero, new Vector3(0.045f, 0.12f, 0.045f));
        Part("Emblem", body, plate, statueDark, new Vector3(0f, 1.36f, 0.197f), new Vector3(0f, 0f, 45f), new Vector3(0.06f, 0.06f, 0.015f));

        Transform head = Group("Head", body, new Vector3(0f, 1.78f, 0.02f));
        for (int side = -1; side <= 1; side += 2)
        {
            // 깊은 눈구멍 + 그 속의 희미한 불씨 (석상이 "보고 있다"는 느낌)
            Part(side < 0 ? "EyeHollowL" : "EyeHollowR", head, smooth, statueDark, new Vector3(0.045f * side, 0.025f, 0.118f), Vector3.zero, new Vector3(0.032f, 0.018f, 0.022f));
            Part(side < 0 ? "EyeEmberL" : "EyeEmberR", head, smooth, statueGlow, new Vector3(0.045f * side, 0.025f, 0.13f), Vector3.zero, new Vector3(0.012f, 0.008f, 0.008f));
        }
        Part("Mouth", head, plate, statueDark, new Vector3(0f, -0.075f, 0.118f), Vector3.zero, new Vector3(0.045f, 0.006f, 0.01f));

        // 금 간 자국: 가슴·옷자락·투구에 난 가는 홈
        Part("Crack", body, plate, statueDark, new Vector3(-0.12f, 1.3f, 0.188f), new Vector3(0f, 0f, 70f), new Vector3(0.005f, 0.14f, 0.01f));
        Part("Crack", body, plate, statueDark, new Vector3(-0.2f, 0.35f, 0.25f), new Vector3(0f, -35f, -20f), new Vector3(0.005f, 0.22f, 0.01f));
        Part("Crack", body, plate, statueDark, new Vector3(-0.08f, 1.93f, 0.1f), new Vector3(-40f, 0f, 35f), new Vector3(0.004f, 0.08f, 0.01f));
    }

    /// <summary>
    /// 움직이지 않는 장식 석상 (받침돌 포함). 진짜 수호 석상과 똑같이 생겨서 "셋 중 어느 것이 움직이나"를 의심하게 한다.
    /// 몬스터가 아니라 유적 장식이라 두뇌·자세 스크립트가 없다.
    /// </summary>
    public static void CreateStatueDecoy(Transform parent, Vector3 groundPosition, float yaw, TestMapMaterials materials)
    {
        LoadMaterials(materials);
        GameObject root = new GameObject("GuardianStatue");
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(groundPosition, Quaternion.Euler(0f, yaw, 0f));
        Transform body = Group("Body", root.transform, Vector3.zero);
        BuildStatueShape(body);
        SetLayerRecursively(root, IgnoreRaycastLayer); // 진짜 석상과 같은 레이어 (돌·시선 검사에서 똑같이 다뤄진다)
        AddStatueSolid(root, false);
        CreateStatuePlinth(parent, groundPosition + Vector3.down * 0.18f, yaw, materials);
    }

    /// <summary>
    /// 석상의 단단한 몸 (사람이 뚫고 지나가지 못한다). 진짜 석상과 장식 석상이 같은 크기를 써서, 부딪혀 보는 것으로는 구별되지 않는다.
    /// 레이어는 Ignore Raycast 그대로 둔다 → 몬스터 길 찾기·시선 검사·돌 던지기 광선은 석상에 막히지 않는다 (예전과 같은 판정).
    /// moving: 움직이는 진짜 석상이면 Kinematic Rigidbody를 붙인다. 움직이는 충돌체에 Rigidbody가 없으면
    /// Unity가 매번 정적 충돌 구조를 다시 짓느라 느려지기 때문이다 (물리로 밀리지는 않고 두뇌가 정한 자리로만 옮겨진다).
    /// 환각 가짜 석상에는 붙이지 않는다 (가짜는 닿으면 사라지는 것이 규칙).
    /// </summary>
    public static void AddStatueSolid(GameObject statue, bool moving)
    {
        CapsuleCollider solid = statue.AddComponent<CapsuleCollider>();
        solid.center = new Vector3(0f, 1.04f, 0.03f); // 밑이 받침돌 윗면(+0.05)에 1cm만 닿게 (겹침 검사 허용 6cm 안)
        solid.height = 2.0f;
        solid.radius = 0.36f; // 칼 끝(앞 0.35m)과 넓은 밑단(반지름 0.33m)까지 덮는다
        if (moving)
        {
            Rigidbody body = statue.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
        }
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

    // 겉모습은 진짜 상자(RewardSystemBuilder.BuildChestShell)를 그대로 쓰고, 크기는 곁의 진짜 상자를 따른다 → 메시·재질·크기가 늘 같다 (구별되면 안 된다).
    // 상자 옆 땅의 작은 돌은 몬스터에 붙이지 않고 MonsterSystemBuilder가 땅 장식으로 따로 놓는다 (움직이는 것에 돌이 붙지 않게).
    // 열면: 위·아래 잇몸에 박힌 이빨 줄, 뚜껑 안쪽의 두 눈, 상자 바닥에서 말려 올라오는 혀.
    private static void BuildMimic(GameObject root, Transform visual, TestMapMaterials m, float size)
    {
        Transform shell = Group("Body", visual, Vector3.zero);
        shell.localScale = Vector3.one * size;
        Transform lid = RewardSystemBuilder.BuildChestShell(shell, m);

        // 입 속 (뚜껑이 열릴 때만 보인다, MimicPose): 아래 잇몸 + 이빨, 혀. 좌표는 상자 기본 크기(폭 0.8m) 기준.
        GameObject mouth = Group("Mouth", shell, Vector3.zero).gameObject;
        Mesh toothMesh = ProceduralMeshLibrary.GetCone("Cone_Tooth", 1f, 1f, 8);
        Mesh eyeLump = NatureMeshLibrary.GetLumpySphere("Lumpy_Smooth", 2, 0.03f, 41);
        MonsterBlobMesh lowerGum = new MonsterBlobMesh(0.006f, 0.02f);
        lowerGum.Capsule(new Vector3(-0.33f, 0.4f, 0.2f), new Vector3(0.33f, 0.4f, 0.2f), 0.022f, 0.022f, 0);
        lowerGum.Capsule(new Vector3(-0.34f, 0.4f, 0.19f), new Vector3(-0.34f, 0.4f, -0.1f), 0.02f, 0.012f, 0);
        lowerGum.Capsule(new Vector3(0.34f, 0.4f, 0.19f), new Vector3(0.34f, 0.4f, -0.1f), 0.02f, 0.012f, 0);
        BlobPart("GumLow", mouth.transform, lowerGum.Build("Blob_MimicGumLow", 1, Vector3.right, 10f), new[] { tongue });
        MonsterBlobMesh tongueBlob = new MonsterBlobMesh(0.006f, 0.04f);
        tongueBlob.Ellipsoid(new Vector3(0f, 0.11f, -0.06f), new Vector3(0.2f, 0.05f, 0.15f), Vector3.zero, 0);
        tongueBlob.Capsule(new Vector3(0f, 0.13f, 0.02f), new Vector3(0f, 0.3f, 0.15f), 0.085f, 0.05f, 0);
        tongueBlob.Ellipsoid(new Vector3(0f, 0.33f, 0.16f), new Vector3(0.06f, 0.03f, 0.05f), new Vector3(-30f, 0f, 0f), 0);
        BlobPart("Tongue", mouth.transform, tongueBlob.Build("Blob_MimicTongue", 1, Vector3.forward, 8f), new[] { tongue });
        for (int i = 0; i < 9; i++)
        {
            float x = -0.32f + i * 0.08f;
            float length = (i % 2 == 0) ? 0.085f : 0.06f; // 크고 작은 이빨을 번갈아 (들쭉날쭉한 입)
            Part("ToothLow", mouth.transform, toothMesh, tooth, new Vector3(x, 0.41f, 0.2f), new Vector3(-6f, 0f, 0f), new Vector3(0.026f, length, 0.026f));
            // 위 이빨: 뚜껑 안쪽 앞 잇몸에서 아래로. 닫혀 있을 때는 상자 속에 들어가 밖에서 안 보인다.
            Part("ToothUp", lid, toothMesh, tooth, new Vector3(x + 0.04f, -0.005f, 0.47f), new Vector3(186f, 0f, 0f), new Vector3(0.026f, length, 0.026f));
        }
        MonsterBlobMesh upperGum = new MonsterBlobMesh(0.006f, 0.02f);
        upperGum.Capsule(new Vector3(-0.33f, 0f, 0.47f), new Vector3(0.33f, 0f, 0.47f), 0.02f, 0.02f, 0);
        BlobPart("GumUp", lid, upperGum.Build("Blob_MimicGumUp", 1, Vector3.right, 10f), new[] { tongue });
        // 뚜껑 안쪽의 두 눈: 열렸을 때만 보인다. 눈꺼풀이 반쯤 덮어 노려보는 표정
        for (int side = -1; side <= 1; side += 2)
        {
            Part("Eye", lid, eyeLump, eyeAmber, new Vector3(0.18f * side, -0.02f, 0.3f), Vector3.zero, new Vector3(0.055f, 0.03f, 0.055f));
            Part("Pupil", lid, eyeLump, eyePupil, new Vector3(0.18f * side, -0.046f, 0.31f), Vector3.zero, new Vector3(0.012f, 0.008f, 0.034f));
            Part("EyeLid", lid, eyeLump, m.plankDark, new Vector3(0.18f * side, -0.012f, 0.31f), new Vector3(0f, -12f * side, 0f), new Vector3(0.062f, 0.02f, 0.035f));
        }

        BoxCollider solid = root.AddComponent<BoxCollider>();
        solid.center = new Vector3(0f, 0.25f, 0f) * size;
        solid.size = new Vector3(0.82f, 0.5f, 0.52f) * size;

        MimicPose pose = root.AddComponent<MimicPose>();
        EditorAssetUtility.SetReference(pose, "lid", lid);
        EditorAssetUtility.SetReference(pose, "mouthParts", mouth);
    }

    /// <summary>
    /// 여우 굴 (땅 장식): 파낸 흙으로 솟은 둔덕 + 비스듬히 내려가는 굴 입구 + 앞에 흘린 흙. 굴 속 끝은 어둡다.
    /// 여우가 나오고 숨는 자리가 "여우가 사는 곳"으로 읽히게 한다 (테스트 지적: 출몰 위치가 배경과 어울려야 한다).
    /// 루트 = 땅 위 점, 입구는 루트의 앞(+z)을 본다. size = 크기 배율 (빈 굴은 작게).
    /// </summary>
    public static void CreateFoxBurrow(string name, Transform parent, Vector3 groundPosition, float yaw, float size, TestMapMaterials materials)
    {
        LoadMaterials(materials);
        MonsterBlobMesh soil = new MonsterBlobMesh(0.03f, 0.12f);
        soil.Ellipsoid(new Vector3(0f, -0.08f, 0f), new Vector3(0.65f, 0.26f, 0.55f), Vector3.zero, 0);           // 둔덕
        soil.Ellipsoid(new Vector3(0.1f, -0.1f, 0.7f), new Vector3(0.4f, 0.13f, 0.35f), new Vector3(0f, 20f, 0f), 0); // 앞에 흘린 흙
        soil.Ellipsoid(new Vector3(-0.45f, -0.08f, -0.25f), new Vector3(0.3f, 0.16f, 0.3f), Vector3.zero, 0);      // 옆으로 퍼진 흙
        // 굴 입구: 앞에서 둔덕 속으로 비스듬히 내려가는 굴 (구 셋으로 파낸다)
        soil.Carve(new Vector3(0f, 0.06f, 0.42f), 0.17f);
        soil.Carve(new Vector3(0f, -0.02f, 0.25f), 0.16f);
        soil.Carve(new Vector3(0f, -0.1f, 0.08f), 0.15f);
        Mesh mound = soil.Build("Blob_FoxBurrow", 1, Vector3.up, 2f);
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Smooth", 2, 0.03f, 41);

        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(groundPosition, Quaternion.Euler(0f, yaw, 0f));
        root.transform.localScale = Vector3.one * size;
        BlobPart("Mound", root.transform, mound, new[] { materials.path });
        root.AddComponent<FoxDen>(); // 여우가 숨었다 다시 나올 수 있는 굴로 표시 (MonsterDirector가 모은다)
        // 굴 맨 안쪽 흙: 둔덕과 같은 흙인데 주변광을 거의 받지 않아 어둡다 (하늘이 안 보이는 굴 속).
        // 예전에는 거의 검은 재질 덩어리였다 (CLAUDE.md 11번: 어둠은 칠이 아니라 빛으로).
        GameObject burrowBack = Part("BurrowBack", root.transform, lump, materials.path, new Vector3(0f, -0.1f, 0.05f), Vector3.zero, new Vector3(0.14f, 0.13f, 0.1f));
        burrowBack.AddComponent<AmbientShade>().SetFraction(0.08f);
    }

    /// <summary>흉내 상자 옆 땅의 작은 돌 (진짜 상자와 같은 모양). 몬스터 밖 땅 장식이라 움직여도 따라가지 않는다.</summary>
    public static void CreateMimicGroundStones(Transform parent, Vector3 groundPosition, float yaw, TestMapMaterials materials, int seed, float chestScale)
    {
        Transform group = new GameObject("MimicGroundStones").transform;
        group.SetParent(parent, false);
        group.SetPositionAndRotation(groundPosition, Quaternion.Euler(0f, yaw, 0f));
        group.localScale = Vector3.one * chestScale;
        RewardSystemBuilder.AddGroundStones(group, materials, 0.45f, 0.3f, seed);
    }

    // ---------------------------------------------------------------- 돌, 돈 주머니

    // 던지는 돌 색: 지역 바위(붉은 사암, 이끼 바위, 젖은 동굴 바위)보다 밝은 바랜 회백색 강돌.
    // 테스트 지적: 돌무더기가 바위 질감·크기 그대로라 땅에 묻혀 "어디 있는지 안 보였다". 밝기 차이로 눈에 띄게 하되
    // 빛나거나 채도가 높지 않게 둔다 (눈 피로 규칙). 같은 색을 날아가는 돌·손에 쥔 돌에도 써서 "이 돌 = 던지는 돌"로 외워지게.
    private static Material riverStone;

    private static Material RiverStone()
    {
        if (riverStone == null)
        {
            riverStone = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "ThrowingStone", TestMapMaterials.HexColor("#9A948A"), 0.3f, null);
        }
        return riverStone;
    }

    /// <summary>던지는 돌 하나의 모양 (주먹만 한 매끈한 강돌, 지름 약 10cm). 날아가는 돌과 1인칭 손에 쥔 돌이 같이 쓴다.</summary>
    // 테스트 지적(2026-12-13): 매끈한 타원 돌이 한 무더기로 모이면 "알"처럼 보였다. 각진 면(flatShaded)의 깨진 돌로 만들고
    // (돌탑과 같은 방식), 모서리를 파내 이 빠지게 한다. 던지는 돌·손에 쥔 돌·돌무더기가 같은 모양 계열을 쓴다.
    private static Mesh ThrowingStoneMesh()
    {
        MonsterBlobMesh blob = new MonsterBlobMesh(0.006f, 0.008f);
        blob.flatShaded = true;
        blob.Box(Vector3.zero, new Vector3(0.05f, 0.032f, 0.04f), new Vector3(8f, 25f, 6f), 0.01f, 0);
        blob.Box(new Vector3(0.01f, 0.012f, 0.004f), new Vector3(0.036f, 0.03f, 0.034f), new Vector3(-6f, 70f, -5f), 0.01f, 0);
        blob.Carve(new Vector3(0.06f, 0.035f, 0.03f), 0.022f);
        blob.Carve(new Vector3(-0.05f, 0.03f, -0.035f), 0.02f);
        return blob.Build("Blob_ThrowingStone", 1, Vector3.up, 6f);
    }

    /// <summary>날아가는 돌 하나. 땅에 떨어진 뒤 깨지지 않았으면 E로 다시 줍는다 (ThrownStonePickup은 만들기 도구가 붙인다). 그림자는 끈다 (작고 빠르다).</summary>
    public static Transform CreateThrownStone(Transform parent, TestMapMaterials materials, int index)
    {
        GameObject go = NatureDecorator.CreateMeshObject("Stone_" + (index + 1), parent, ThrowingStoneMesh(), RiverStone(),
            Vector3.zero, Quaternion.identity, Vector3.one, local: true);
        go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.layer = IgnoreRaycastLayer;
        return go.transform;
    }

    /// <summary>1인칭 오른손에 쥔 돌 (힘을 모으는 동안만 보인다). 손바닥 앞에 손가락이 감싸는 자리.</summary>
    public static GameObject CreateHeldStone(Transform rightHand)
    {
        GameObject go = NatureDecorator.CreateMeshObject("HeldStone", rightHand, ThrowingStoneMesh(), RiverStone(),
            new Vector3(0f, 0.035f, 0.045f), Quaternion.Euler(10f, 20f, 0f), Vector3.one * 0.85f, local: true);
        go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    /// <summary>
    /// 돌무더기 모양: 깨진 납작돌 넷을 엇갈려 쌓은 작은 길표 돌탑(약 0.5m) + 그 앞과 옆에 모아 둔 밝은 강돌 아홉 개.
    /// 돌탑은 "누가 돌을 모아 둔 곳"이라는 사람의 표시라 멀리서도 보이고(CLAUDE.md 11번: 확실한 안내), 강돌은 밝은 색으로 바위와 구분된다.
    /// 한 메시(칸 0 = 지역 바위 = 돌탑, 칸 1 = 강돌)로 만들어 돌끼리 맞닿은 자리에 틈이나 뜬 곳이 없다. 모든 돌무더기가 같은 메시를 함께 쓴다.
    /// </summary>
    private const float CairnScale = 1.25f;

    public static void BuildStonePileShape(Transform root, Material rock, Material river)
    {
        // 돌탑: 쪼개진 납작돌 넷을 엇갈려 쌓은 길표 돌탑. 판마다 각도가 다른 상자 둘을 겹쳐 모서리가 여럿인 깨진 돌판 윤곽을 만들고,
        // 위 모서리를 파내(Carve) 이 빠지게 한다. 각진 면(flatShaded)으로 그려 매끈한 조약돌·찰흙처럼 보이지 않게 한다 (석상과 같은 방식).
        MonsterBlobMesh cairn = new MonsterBlobMesh(0.014f, 0.01f);
        cairn.flatShaded = true;
        cairn.Box(new Vector3(0f, 0.06f, -0.08f), new Vector3(0.28f, 0.07f, 0.2f), new Vector3(3f, 14f, 4f), 0.015f, 0);
        cairn.Box(new Vector3(-0.05f, 0.055f, -0.04f), new Vector3(0.22f, 0.065f, 0.22f), new Vector3(-2f, 52f, 2f), 0.015f, 0);
        cairn.Box(new Vector3(0.04f, 0.195f, -0.1f), new Vector3(0.2f, 0.055f, 0.14f), new Vector3(-6f, -24f, -5f), 0.012f, 0);
        cairn.Box(new Vector3(0.0f, 0.19f, -0.07f), new Vector3(0.15f, 0.05f, 0.16f), new Vector3(-4f, 20f, -3f), 0.012f, 0);
        cairn.Box(new Vector3(-0.02f, 0.315f, -0.06f), new Vector3(0.14f, 0.05f, 0.1f), new Vector3(7f, 38f, 6f), 0.01f, 0);
        cairn.Box(new Vector3(0.0f, 0.31f, -0.08f), new Vector3(0.1f, 0.045f, 0.12f), new Vector3(5f, 80f, 4f), 0.01f, 0);
        cairn.Box(new Vector3(0.015f, 0.42f, -0.085f), new Vector3(0.08f, 0.045f, 0.065f), new Vector3(-9f, 8f, -10f), 0.01f, 0);
        cairn.Box(new Vector3(0.0f, 0.425f, -0.08f), new Vector3(0.06f, 0.04f, 0.08f), new Vector3(-6f, 60f, -6f), 0.01f, 0);
        cairn.Carve(new Vector3(0.27f, 0.14f, 0.02f), 0.06f);   // 맨 아래 판 앞 위 모서리 이 빠짐
        cairn.Carve(new Vector3(-0.21f, 0.25f, -0.2f), 0.05f);  // 둘째 판 뒤 모서리
        cairn.Carve(new Vector3(0.12f, 0.36f, 0.02f), 0.035f);  // 셋째 판 앞 모서리
        // 1.25배: 0.5m는 8m 밖에서 작아 보였다 (시안 확인). 약 0.6m면 길가에서 눈에 들어오고 무릎 높이 바위보다 확실히 크다.
        GameObject cairnPart = BlobPart("Cairn", root, cairn.Build("Blob_StoneCairn", 1, Vector3.up, 2f), new[] { rock });
        cairnPart.transform.localScale = Vector3.one * CairnScale;

        // 던지는 돌: 돌탑 앞(+z)에 낮게 모은 더미 + 옆·뒤에 흩어진 몇 개.
        // 테스트 지적(2026-12-13): 크기 같은 매끈한 타원이 모이니 "알 둥지"처럼 보였다. 그래서
        // (1) 각진 깨진 돌(flatShaded Box + 이 빠짐), (2) 크기·납작함·방향을 제각각, (3) 반쯤 땅에 묻어(밑을 0 아래로),
        // (4) 한 곳에 동그랗게 모으지 않고 돌탑 기슭을 따라 줄지어 흩뿌린다.
        // 칸: x z 위치, 반쪽 크기(가로 높이 세로), 방향 yaw/기울임
        MonsterBlobMesh stones = new MonsterBlobMesh(0.008f, 0.006f);
        stones.flatShaded = true;
        float[,] pieces =
        {
            // x, y, z, hx, hy, hz, yaw, tiltX, tiltZ
            {  0.06f, 0.006f, 0.30f, 0.070f, 0.030f, 0.045f,  25f,  4f, -5f },
            { -0.10f, 0.004f, 0.27f, 0.045f, 0.022f, 0.060f, -40f, -6f,  3f },
            {  0.22f, 0.003f, 0.20f, 0.040f, 0.020f, 0.035f,  70f,  5f,  8f },
            {  0.00f, 0.030f, 0.31f, 0.042f, 0.024f, 0.038f,  95f, 10f, -9f },
            { -0.26f, 0.002f, 0.12f, 0.035f, 0.018f, 0.050f,  15f,  0f,  6f },
            {  0.16f, 0.004f, 0.40f, 0.030f, 0.020f, 0.030f, -20f, -7f,  4f },
            { -0.45f, 0.003f, -0.05f, 0.055f, 0.026f, 0.038f, -65f,  4f, -7f },
            {  0.28f, 0.003f, -0.40f, 0.038f, 0.019f, 0.046f,  50f, -5f,  5f },
            { -0.12f, 0.002f, -0.47f, 0.032f, 0.016f, 0.030f,  10f,  6f, -4f },
        };
        for (int i = 0; i < pieces.GetLength(0); i++)
        {
            stones.Box(new Vector3(pieces[i, 0], pieces[i, 1], pieces[i, 2]), new Vector3(pieces[i, 3], pieces[i, 4], pieces[i, 5]),
                new Vector3(pieces[i, 7], pieces[i, 6], pieces[i, 8]), 0.008f, 0);
            // 돌마다 한 모서리를 파내 이 빠진 깨진 돌로 (위 바깥 모서리)
            stones.Carve(new Vector3(pieces[i, 0] + pieces[i, 3] * 0.9f, pieces[i, 1] + pieces[i, 4] * 0.9f, pieces[i, 2] + pieces[i, 5] * 0.5f), 0.018f);
        }
        // 그림자는 켜 둔다: 땅에 닿은 그늘이 있어야 돌이 땅에 놓여 보이고 눈에 띈다 (돌무더기는 맵에 몇 개뿐이라 비용이 작다)
        BlobPart("ThrowingStones", root, stones.Build("Blob_PileStones", 1, Vector3.up, 6f), new[] { river });
    }

    /// <summary>땅에 놓인 돌무더기 (돌탑 + 던지는 강돌). 루트 = 땅 위 점. seed로 방향만 바꾼다 (모양은 모두 같은 메시).</summary>
    public static GameObject CreateStonePile(string name, Transform parent, Vector3 groundPosition, TestMapMaterials materials, int seed)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(groundPosition, Quaternion.Euler(0f, (seed * 137) % 360, 0f));
        BuildStonePileShape(root.transform, materials.boulder, RiverStone());
        // 돌탑은 무릎(0.25m)보다 높아 막는 물체다 (CLAUDE.md 11번). 강돌 무리는 낮아서 지나갈 수 있다.
        CapsuleCollider solid = root.AddComponent<CapsuleCollider>();
        solid.center = new Vector3(0f, 0.3f * CairnScale, -0.08f * CairnScale);
        solid.height = 0.56f * CairnScale;
        solid.radius = 0.28f * CairnScale;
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

    // 이보다 작은 조각(눈, 동공, 이빨, 손톱, 금 자국)은 그림자를 끈다 (m, 실제 크기의 가장 긴 변)
    private const float SmallPartShadowLimit = 0.08f;

    private static GameObject Part(string name, Transform parent, Mesh mesh, Material material, Vector3 localPosition, Vector3 euler, Vector3 scale)
    {
        GameObject go = NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, Quaternion.Euler(euler), scale, local: true);
        // 최적화: 작은 조각의 그림자는 화면에서 거의 안 보이는데 그림자 그리기 비용(조각마다 한 번 더 그림)은 똑같이 든다.
        // 몬스터 한 마리에 작은 조각이 수십 개라, 끄면 그림자 단계의 그리기 횟수가 크게 준다. 큰 몸통·다리 그림자는 그대로.
        // 크기는 부모 배율까지 곱한 실제 크기로 잰다 (흉내 상자는 상자째 1.25~2.1배로 커진다).
        Vector3 size = Vector3.Scale(mesh.bounds.size, go.transform.lossyScale);
        if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < SmallPartShadowLimit)
        {
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return go;
    }

    // 여러 재질 칸을 가진 메시(MonsterBlobMesh 결과) 하나를 붙인다. 재질 순서 = 메시의 조각 재질 번호.
    private static GameObject BlobPart(string name, Transform parent, Mesh mesh, Material[] materials)
    {
        GameObject go = NatureDecorator.CreateMeshObject(name, parent, mesh, materials[0], Vector3.zero, Quaternion.identity, Vector3.one, local: true);
        go.GetComponent<MeshRenderer>().sharedMaterials = materials;
        return go;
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
