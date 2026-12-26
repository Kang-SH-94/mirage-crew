// =============================================================================
// MaskCrewCharacterBuilder.cs  (에디터 전용)
// 역할: "가면 원정대" 대원 한 명의 모양을 조각(몸통, 큰 가면, 팔, 다리, 배낭, 장비)으로 조립하고
//       팔다리를 움직이는 CharacterLimbAnimator, 짐이 따라 흔들리는 CharacterSecondaryMotion을 붙여 연결한다.
// 사용법: TestMapBuilder가 플레이어를 만들 때 MaskCrewCharacterBuilder.Build(플레이어, 생김새, 발 높이)를 부른다.
//         네트워크 대원은 BuildWithLooks(…, AllLooks(), …)로 생김새 4가지를 넣어 두고 사람마다 하나를 고른다.
//
// 체형 기준 (2026-12 사용자가 고른 "저녁 시안" art-mock/dusk-crew.png, detailed-crew-front.png 의 대원):
//   키 약 2.2m(후드 꼭대기), 머리(가면) 약 3개 키, 통통한 몸통, 동글납작한 흰 가면에 짝짝이 까만 눈과 금 간 자국, 두건, 허벅지 중간까지 오는 조금 긴 팔.
//   대원마다 가면 장식(귀, 뿔, 해 왕관, 없음)과 옷 색이 달라 멀리서도 누군지 알아본다.
//   큰 배낭에 탐험 장비: 침낭, 밧줄 꾸러미, 수통, 지도 통, 얼음도끼, 랜턴. 옷에는 덧댄 천.
//   (그 뒤에 만든 키 큰 후드·모자 대원은 사용자가 마음에 들지 않아 이 모양으로 되돌렸다)
//
// 뼈대(움직이는 묶음): Visual → LeftLeg, RightLeg, UpperBody(→ Head, LeftArm, RightArm, Backpack, Scarf).
// 1인칭 숨김(UpperBody 통째로), 흔들림(Backpack/LanternHook, Scarf/ScarfTail)이 이 이름을 찾는다.
//
// 모든 크기는 미터 단위이고 "발바닥 = 0" 기준이다. 숫자를 고친 뒤 Build Test Map을 다시 누르면 반영된다.
// 유니티 기본 도형 크기: 구(Sphere) 지름 1, 캡슐(Capsule) 높이 2·지름 1, 원기둥(Cylinder) 높이 2·지름 1.
// =============================================================================
using UnityEngine;
using UnityEngine.Rendering;

public static class MaskCrewCharacterBuilder
{
    // 예전(키 큰 대원) 머티리얼과 섞이지 않게 새 폴더에 만든다. 색을 바꾸면 이 폴더를 지우고 다시 만들면 된다.
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Character/MaskCrew";

    // 카메라 벽 검사에서 캐릭터 조각을 빼려고 "Ignore Raycast"(2번) 레이어에 둔다.
    private const int IgnoreRaycastLayer = 2;

    // 허리 높이. 다리는 여기에 매달리고, 허리 위(몸통·머리·팔·배낭)는 여기서 기울어진다.
    private const float HipHeight = 0.54f;
    // 어깨(팔 기준점)의 옆 거리. 몸통 캡슐 옆면이 0.45m라 팔 반지름 0.11만큼 몸통에 묻혀 붙어 보인다.
    private const float ShoulderX = 0.47f;

    // 배낭 크기 배율 (1 = 처음 시안 크기). 몸보다 큰 배낭이 PEAK와 닮아 보여 0.7로 줄였다.
    private const float PackScale = 0.7f;

    /// <summary>가면 장식 종류. 멀리서도 실루엣으로 누군지 알아보게 해 준다.</summary>
    public enum MaskOrnament { None, Ears, Horns, SunCrest }

    /// <summary>대원마다 다른 생김새(색과 장식).</summary>
    public struct CrewLook
    {
        public string id;            // 머티리얼 이름에 붙는 구분자 (예: "Rust")
        public Color bodyColor;      // 윗옷
        public Color rimColor;       // 가면 테두리·목도리 (대원 색). 신기루용 연보라는 쓰지 않는다
        public Color hoodColor;      // 두건
        public Color patchColor;     // 덧댄 천·소매 끝
        public Color bedrollColor;   // 배낭 위 침낭
        public MaskOrnament ornament;
    }

    /// <summary>첫 번째 대원: 녹슨 주황 옷, 귀 장식</summary>
    public static CrewLook RustCrew()
    {
        return new CrewLook
        {
            id = "Rust",
            bodyColor = Hex("#8E4630"),
            rimColor = Hex("#A86448"),
            hoodColor = Hex("#A89A82"),
            patchColor = Hex("#6E5A44"),
            bedrollColor = Hex("#4E5A5E"),
            ornament = MaskOrnament.Ears,
        };
    }

    /// <summary>두 번째 대원: 쪽빛 옷, 뿔 장식</summary>
    public static CrewLook IndigoCrew()
    {
        return new CrewLook
        {
            id = "Indigo",
            bodyColor = Hex("#37476A"),
            rimColor = Hex("#56688E"),
            hoodColor = Hex("#A4987F"),
            patchColor = Hex("#6A5640"),
            bedrollColor = Hex("#7A4A36"),
            ornament = MaskOrnament.Horns,
        };
    }

    /// <summary>세 번째 대원: 황토색 옷, 해 왕관 장식</summary>
    public static CrewLook OchreCrew()
    {
        return new CrewLook
        {
            id = "Ochre",
            bodyColor = Hex("#9C7430"),
            rimColor = Hex("#B8924A"),
            hoodColor = Hex("#AA9C80"),
            patchColor = Hex("#5E4A38"),
            bedrollColor = Hex("#4A5E50"),
            ornament = MaskOrnament.SunCrest,
        };
    }

    /// <summary>네 번째 대원: 녹청(청록)색 옷, 장식 없는 동그란 가면</summary>
    public static CrewLook VerdigrisCrew()
    {
        return new CrewLook
        {
            id = "Verdigris",
            bodyColor = Hex("#3C6660"),
            rimColor = Hex("#5E8A80"),
            hoodColor = Hex("#A29882"),
            patchColor = Hex("#6A5440"),
            bedrollColor = Hex("#8A6A3A"),
            ornament = MaskOrnament.None,
        };
    }

    /// <summary>모든 대원 생김새. 멀티플레이에서 들어온 순서(번호)대로 돌아가며 쓴다.</summary>
    public static CrewLook[] AllLooks()
    {
        return new[] { RustCrew(), IndigoCrew(), OchreCrew(), VerdigrisCrew() };
    }

    // 여러 조각이 같이 쓰는 머티리얼 묶음.
    // coat = 윗옷, mark = 대원 색(가면 테두리·목도리). 생김새 바꾸기(CrewAppearance)가 이 다섯 칸을 갈아 끼운다.
    private class Palette
    {
        public Material coat, mark, hood, patch, bedroll;
        public Material pants, boot, sole, leather, glove, mask, ink, eyeShine, brass, gold;
        public Material pack, packFlap, rope, canteen, wood, metal, emblem, lanternGlass;
    }

    /// <summary>
    /// player 아래에 "Visual" 묶음을 만들고 캐릭터를 조립한다.
    /// visualOffsetY: 플레이어 기준점에서 발바닥까지의 높이 (CharacterController 가운데가 기준이면 -키/2).
    /// </summary>
    public static CharacterLimbAnimator Build(Transform player, CrewLook look, float visualOffsetY)
    {
        return BuildWithLooks(player, new[] { look }, visualOffsetY);
    }

    /// <summary>
    /// 생김새 여러 개를 고를 수 있는 대원을 만든다 (네트워크 대원용).
    /// 몸은 looks[0] 색으로 한 번만 만들고, 가면 장식은 생김새마다 하나씩 만들어 하나만 켠다.
    /// 실행 중에 CrewAppearance.ApplyLook(번호)로 장식을 바꾸고 옷 색 머티리얼을 갈아 끼운다.
    /// </summary>
    public static CharacterLimbAnimator BuildWithLooks(Transform player, CrewLook[] looks, float visualOffsetY)
    {
        Palette[] palettes = new Palette[looks.Length];
        for (int i = 0; i < looks.Length; i++)
        {
            palettes[i] = CreatePalette(looks[i]);
        }
        Palette palette = palettes[0];

        Transform visual = CreatePivot("Visual", player, new Vector3(0f, visualOffsetY, 0f));

        Transform leftLeg = BuildLeg("LeftLeg", visual, -1f, palette);
        Transform rightLeg = BuildLeg("RightLeg", visual, 1f, palette);

        Transform upperBody = CreatePivot("UpperBody", visual, new Vector3(0f, HipHeight, 0f));
        BuildTorso(upperBody, palette);
        Transform head = BuildHead(upperBody, palette);
        GameObject[] faces = new GameObject[looks.Length];
        for (int i = 0; i < looks.Length; i++)
        {
            faces[i] = BuildOrnament(head, looks[i], palettes[i]);
            faces[i].SetActive(i == 0);
        }
        BuildBackpack(upperBody, palette);
        Transform leftArm = BuildArm("LeftArm", upperBody, -1f, palette);
        Transform rightArm = BuildArm("RightArm", upperBody, 1f, palette);

        SetLayerRecursively(visual.gameObject, IgnoreRaycastLayer);

        CharacterLimbAnimator animator = visual.gameObject.AddComponent<CharacterLimbAnimator>();
        EditorAssetUtility.SetReference(animator, "upperBody", upperBody);
        EditorAssetUtility.SetReference(animator, "head", head);
        EditorAssetUtility.SetReference(animator, "leftArm", leftArm);
        EditorAssetUtility.SetReference(animator, "rightArm", rightArm);
        EditorAssetUtility.SetReference(animator, "leftLeg", leftLeg);
        EditorAssetUtility.SetReference(animator, "rightLeg", rightLeg);

        // 따라 흔들리는 부품 (배낭 출렁임, 랜턴 흔들림, 목도리 꼬리)
        CharacterSecondaryMotion secondary = visual.gameObject.AddComponent<CharacterSecondaryMotion>();
        EditorAssetUtility.SetReference(secondary, "backpack", upperBody.Find("Backpack"));
        EditorAssetUtility.SetReference(secondary, "lanternHook", upperBody.Find("Backpack/LanternHook"));
        EditorAssetUtility.SetReference(secondary, "scarfTail", upperBody.Find("Scarf/ScarfTail"));

        if (looks.Length > 1)
        {
            AddAppearanceSwitcher(visual, faces, palettes);
        }
        return animator;
    }

    // 생김새 바꾸기 부품(CrewAppearance)을 붙이고, 색을 바꿀 조각을 머티리얼 종류별로 모아 넣는다.
    // 얼굴 묶음 안의 조각은 생김새마다 따로 만들었으니 빼고 모은다.
    private static void AddAppearanceSwitcher(Transform visual, GameObject[] faces, Palette[] palettes)
    {
        System.Collections.Generic.List<Renderer> coat = new System.Collections.Generic.List<Renderer>();
        System.Collections.Generic.List<Renderer> mark = new System.Collections.Generic.List<Renderer>();
        System.Collections.Generic.List<Renderer> hood = new System.Collections.Generic.List<Renderer>();
        System.Collections.Generic.List<Renderer> patch = new System.Collections.Generic.List<Renderer>();
        System.Collections.Generic.List<Renderer> bedroll = new System.Collections.Generic.List<Renderer>();
        Palette first = palettes[0];
        foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
        {
            if (IsInsideAny(renderer.transform, faces))
            {
                continue;
            }
            Material material = renderer.sharedMaterial;
            if (material == first.coat) coat.Add(renderer);
            else if (material == first.mark) mark.Add(renderer);
            else if (material == first.hood) hood.Add(renderer);
            else if (material == first.patch) patch.Add(renderer);
            else if (material == first.bedroll) bedroll.Add(renderer);
        }

        Material[] coatByLook = new Material[palettes.Length];
        Material[] markByLook = new Material[palettes.Length];
        Material[] hoodByLook = new Material[palettes.Length];
        Material[] patchByLook = new Material[palettes.Length];
        Material[] bedrollByLook = new Material[palettes.Length];
        for (int i = 0; i < palettes.Length; i++)
        {
            coatByLook[i] = palettes[i].coat;
            markByLook[i] = palettes[i].mark;
            hoodByLook[i] = palettes[i].hood;
            patchByLook[i] = palettes[i].patch;
            bedrollByLook[i] = palettes[i].bedroll;
        }

        CrewAppearance appearance = visual.gameObject.AddComponent<CrewAppearance>();
        EditorAssetUtility.SetReferenceArray(appearance, "faceVariants", faces);
        EditorAssetUtility.SetReferenceArray(appearance, "coatRenderers", coat.ToArray());
        EditorAssetUtility.SetReferenceArray(appearance, "markRenderers", mark.ToArray());
        EditorAssetUtility.SetReferenceArray(appearance, "hoodRenderers", hood.ToArray());
        EditorAssetUtility.SetReferenceArray(appearance, "patchRenderers", patch.ToArray());
        EditorAssetUtility.SetReferenceArray(appearance, "bedrollRenderers", bedroll.ToArray());
        EditorAssetUtility.SetReferenceArray(appearance, "coatByLook", coatByLook);
        EditorAssetUtility.SetReferenceArray(appearance, "markByLook", markByLook);
        EditorAssetUtility.SetReferenceArray(appearance, "hoodByLook", hoodByLook);
        EditorAssetUtility.SetReferenceArray(appearance, "patchByLook", patchByLook);
        EditorAssetUtility.SetReferenceArray(appearance, "bedrollByLook", bedrollByLook);
    }

    private static bool IsInsideAny(Transform child, GameObject[] roots)
    {
        foreach (GameObject root in roots)
        {
            if (child.IsChildOf(root.transform))
            {
                return true;
            }
        }
        return false;
    }

    // ------------------------------------------------------------------ 1인칭 손

    /// <summary>
    /// 1인칭 화면용 손 두 개(소매 + 장갑)와 왼손에 드는 랜턴을 카메라 아래에 만들고 FirstPersonHands를 붙인다.
    /// 몸의 팔과 같은 머티리얼을 써서 다른 사람이 보는 내 모습과 색이 같다.
    /// 화면 앞 가까이 있는 손이라 그림자는 그리지 않는다 (몸의 팔이 그림자를 대신 그린다).
    /// </summary>
    public static FirstPersonHands BuildFirstPersonHands(Transform camera, Transform player, CrewLook look)
    {
        Palette p = CreatePalette(look);
        Transform root = CreatePivot("FirstPersonHands", camera, Vector3.zero);
        Transform left = BuildFirstPersonHand("LeftHand", root, -1f, p);
        Transform right = BuildFirstPersonHand("RightHand", root, 1f, p);

        // 왼손에 드는 랜턴: 손잡이를 쥐고 몸통은 손 아래에 매달린다
        Transform lantern = CreatePivot("HeldLantern", left, new Vector3(0f, -0.03f, 0.06f));
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_LanternHandle", 0.03f, 0.004f, 16, 6), "Handle", lantern, new Vector3(0f, -0.01f, 0f), new Vector3(0f, 0f, 90f), Vector3.one, p.metal, false);
        AddPrimitive(PrimitiveType.Cylinder, "LanternCap", lantern, new Vector3(0f, -0.05f, 0f), Vector3.zero, new Vector3(0.095f, 0.015f, 0.095f), p.metal, false);
        AddPrimitive(PrimitiveType.Cylinder, "LanternGlass", lantern, new Vector3(0f, -0.115f, 0f), Vector3.zero, new Vector3(0.08f, 0.055f, 0.08f), p.lanternGlass, false);
        AddPrimitive(PrimitiveType.Cylinder, "LanternBase", lantern, new Vector3(0f, -0.175f, 0f), Vector3.zero, new Vector3(0.09f, 0.01f, 0.09f), p.metal, false);

        SetLayerRecursively(root.gameObject, IgnoreRaycastLayer);
        FirstPersonHands hands = root.gameObject.AddComponent<FirstPersonHands>();
        EditorAssetUtility.SetReference(hands, "player", player);
        EditorAssetUtility.SetReference(hands, "leftHand", left);
        EditorAssetUtility.SetReference(hands, "rightHand", right);
        EditorAssetUtility.SetReference(hands, "heldLantern", lantern.gameObject);
        return hands;
    }

    /// <summary>
    /// 손에 든 랜턴(LanternRaise)의 손잡이를 쥔 손을 만든다 (side: 왼손 -1, 오른손 +1). 1인칭 손과 같은 모양·색이라
    /// 같은 사람의 손으로 보인다. 손 자리와 방향은 LanternRaise가 매 프레임 어깨 쪽을 보게 정한다.
    /// 손잡이는 손 기준 (0, -0.012, 0.02)에 오고, 손가락이 그 앞·아래를 감싼다.
    /// 테스트 지적: 손 없이 고리와 판만 떠 있었다 → 손을 붙였지만 주먹이 고리 위에 떠 있었다 → 손가락이 고리를 감싸게.
    /// </summary>
    public static Transform BuildLanternGripHand(Transform lantern, Vector3 handleTop, float side)
    {
        Palette p = CreatePalette(RustCrew());
        Transform hand = BuildFirstPersonHand("GripHand", lantern, side, p);
        hand.localPosition = handleTop;
        // 손잡이를 감싸 쥔 손가락: 손바닥 앞쪽에서 아래로 말려 내려와 손잡이 아래쪽까지 덮는다
        AddPrimitive(PrimitiveType.Sphere, "GripFingers", hand, new Vector3(0f, -0.038f, 0.05f), new Vector3(-30f, 0f, 0f), new Vector3(0.09f, 0.055f, 0.05f), p.glove, false);
        SetLayerRecursively(hand.gameObject, IgnoreRaycastLayer);
        return hand;
    }

    /// <summary>
    /// 첫 장면(가면 쓰기)에서 가면을 잡는 1인칭 손. 평소 1인칭 손과 같은 모양·색이라 같은 사람의 손으로 보인다.
    /// </summary>
    public static Transform BuildOpeningHand(Transform parent, string name, float side)
    {
        Palette p = CreatePalette(RustCrew());
        Transform hand = BuildFirstPersonHand(name, parent, side, p);
        SetLayerRecursively(hand.gameObject, IgnoreRaycastLayer);
        return hand;
    }

    // 1인칭 손 하나. 기준점 = 손바닥 가운데, +Z = 손끝 방향. 소매는 뒤(-Z, 어깨 쪽)로 뻗어 화면 밖으로 나간다.
    private static Transform BuildFirstPersonHand(string name, Transform parent, float side, Palette p)
    {
        Transform hand = CreatePivot(name, parent, Vector3.zero);
        string id = side < 0f ? "L" : "R";
        // 소매: 손목에서 팔꿈치 쪽으로 (살짝 아래로 처지게). 1인칭에서는 손등 쪽을 보게 되므로
        // 손목을 가늘게 하고 장갑을 몸의 장갑보다 조금 크게 만들어 소매 끝에 손이 가려지지 않게 한다.
        Mesh sleeve = CrewBodyMeshLibrary.GetSweptTube("Crew_FPSleeve_" + id,
            new[] { new Vector3(0f, 0f, -0.05f), new Vector3(side * 0.01f, -0.02f, -0.25f), new Vector3(side * 0.02f, -0.05f, -0.48f) },
            new[] { new Vector2(0.05f, 0.048f), new Vector2(0.065f, 0.063f), new Vector2(0.08f, 0.078f) });
        AddMesh(sleeve, "Sleeve", hand, Vector3.zero, Vector3.zero, Vector3.one, p.coat, false);
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_FPSleeveCuff", 0.046f, 0.011f, 20, 6), "SleeveCuff", hand, new Vector3(0f, 0f, -0.05f), new Vector3(90f, 0f, 0f), Vector3.one, p.patch, false);
        // 장갑: 손등(납작하고 넓게) + 살짝 말아 쥔 손가락 + 안쪽(몸 쪽)의 엄지
        AddPrimitive(PrimitiveType.Sphere, "Glove", hand, new Vector3(0f, 0f, 0.03f), Vector3.zero, new Vector3(0.1f, 0.055f, 0.13f), p.glove, false);
        AddPrimitive(PrimitiveType.Sphere, "Fingers", hand, new Vector3(0f, -0.012f, 0.095f), new Vector3(25f, 0f, 0f), new Vector3(0.092f, 0.045f, 0.075f), p.glove, false);
        AddPrimitive(PrimitiveType.Sphere, "Thumb", hand, new Vector3(-side * 0.048f, -0.008f, 0.04f), new Vector3(0f, -side * 35f, 0f), new Vector3(0.036f, 0.036f, 0.075f), p.glove, false);
        return hand;
    }

    // ------------------------------------------------------------------ 다리

    // side: 왼쪽 -1, 오른쪽 +1. 다리 묶음의 기준점은 엉덩이 관절이다 (애니메이터가 여기서 앞뒤로 흔든다).
    private static Transform BuildLeg(string name, Transform visual, float side, Palette p)
    {
        Transform leg = CreatePivot(name, visual, new Vector3(side * 0.19f, HipHeight, 0f));
        // 짧고 굵은 다리 (캡슐 반지름 0.135, 전체 길이 0.49). 2026-12 덩치를 키우며 0.1m 늘렸다
        AddPrimitive(PrimitiveType.Capsule, "Thigh", leg, new Vector3(0f, -0.22f, 0f), Vector3.zero, new Vector3(0.27f, 0.245f, 0.27f), p.pants);
        AddMesh(RoundedBox("RBox_Boot", 0.27f, 0.16f, 0.36f, 0.05f), "Boot", leg, new Vector3(0f, -0.44f, 0.05f), Vector3.zero, Vector3.one, p.boot);
        AddMesh(RoundedBox("RBox_Sole", 0.28f, 0.05f, 0.37f, 0.02f), "Sole", leg, new Vector3(0f, -0.52f, 0.05f), Vector3.zero, Vector3.one, p.sole);
        // 장화 위로 접힌 털 안감 (시안의 밝은 장화 테두리)
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_BootCuff", 0.135f, 0.022f, 20, 8), "BootCuff", leg, new Vector3(0f, -0.36f, 0.0f), Vector3.zero, Vector3.one, p.hood, false);
        return leg;
    }

    // ------------------------------------------------------------------ 몸통

    private static void BuildTorso(Transform upperBody, Palette p)
    {
        // 통통한 몸통: 반지름 0.4 캡슐을 옆으로 조금 넓힌다.
        AddPrimitive(PrimitiveType.Capsule, "Torso", upperBody, new Vector3(0f, 0.47f, 0f), Vector3.zero, new Vector3(0.9f, 0.55f, 0.78f), p.coat);
        // 덧댄 천 두 장 (오래 쓴 원정복)
        AddMesh(RoundedBox("RBox_Patch", 0.16f, 0.16f, 0.02f, 0.01f), "Patch", upperBody, new Vector3(-0.2f, 0.33f, 0.365f), new Vector3(0f, -25f, 0f), Vector3.one, p.patch);
        AddMesh(RoundedBox("RBox_PatchSmall", 0.1f, 0.09f, 0.02f, 0.008f), "Patch", upperBody, new Vector3(0.24f, 0.56f, 0.34f), new Vector3(0f, 30f, 8f), Vector3.one, p.patch);

        // 허리띠, 버클, 주머니
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_Belt", 0.42f, 0.035f, 32, 8), "Belt", upperBody, new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(1.075f, 1f, 0.945f), p.leather);
        AddMesh(RoundedBox("RBox_Buckle", 0.11f, 0.09f, 0.03f, 0.01f), "Buckle", upperBody, new Vector3(0f, 0.24f, 0.39f), Vector3.zero, Vector3.one, p.brass, false);
        AddMesh(RoundedBox("RBox_Pouch", 0.17f, 0.16f, 0.10f, 0.03f), "Pouch", upperBody, new Vector3(0.35f, 0.18f, 0.24f), new Vector3(0f, 45f, 0f), Vector3.one, p.leather);

        // 배낭 어깨끈 두 줄: 허리띠에서 가슴 앞을 타고 올라가 어깨를 넘어 등 뒤 배낭 윗부분으로 들어간다.
        // 점들은 몸통 캡슐 표면에서 1.5cm 바깥에 찍었다 (x = ±0.2 단면). 판을 세우면 몸에서 튀어나와 보여서 몸을 따라 휘는 끈으로 만든다.
        for (int i = -1; i <= 1; i += 2)
        {
            float x = i * 0.2f;
            Mesh strap = CrewBodyMeshLibrary.GetSweptTube(i < 0 ? "Crew_StrapL" : "Crew_StrapR",
                new[]
                {
                    new Vector3(x, 0.24f, 0.364f), new Vector3(x, 0.48f, 0.364f), new Vector3(x, 0.745f, 0.364f),
                    new Vector3(x, 0.895f, 0.298f), new Vector3(x, 0.991f, 0.125f), new Vector3(x, 1.002f, -0.063f),
                    new Vector3(x, 0.945f, -0.234f), new Vector3(x, 0.9f, -0.32f),
                },
                // (가로 반폭, 두께 반) — 폭 7cm, 두께 1.6cm 납작한 끈
                new[] { new Vector2(0.035f, 0.008f), new Vector2(0.035f, 0.008f), new Vector2(0.035f, 0.008f), new Vector2(0.035f, 0.008f),
                        new Vector2(0.035f, 0.008f), new Vector2(0.035f, 0.008f), new Vector2(0.035f, 0.008f), new Vector2(0.035f, 0.008f) });
            AddMesh(strap, "Strap", upperBody, Vector3.zero, Vector3.zero, Vector3.one, p.leather, false);
        }

        // 목에 두른 목도리 (대원 색). 머리가 돌아도 목도리는 몸에 붙어 있다.
        GameObject scarf = AddMesh(ProceduralMeshLibrary.GetTorus("Torus_Scarf", 0.27f, 0.08f, 24, 10), "Scarf", upperBody, new Vector3(0f, 0.9f, 0f), Vector3.zero, Vector3.one, p.mark);
        // 목도리 꼬리: 가슴 왼쪽으로 늘어진 천. 매듭(ScarfTail)이 기준이라 CharacterSecondaryMotion이 흔든다.
        // 목도리의 자식이라 1인칭에서 목도리와 같이 숨는다.
        Transform tail = CreatePivot("ScarfTail", scarf.transform, new Vector3(-0.16f, -0.04f, 0.26f));
        AddMesh(RoundedBox("RBox_ScarfKnot", 0.09f, 0.08f, 0.06f, 0.025f), "ScarfKnot", tail, Vector3.zero, Vector3.zero, Vector3.one, p.mark, false);
        AddMesh(RoundedBox("RBox_ScarfTail", 0.08f, 0.26f, 0.025f, 0.012f), "ScarfTailCloth", tail, new Vector3(0f, -0.15f, 0.02f), new Vector3(-6f, 0f, 4f), Vector3.one, p.mark);
    }

    // ------------------------------------------------------------------ 머리

    // 두건 + 큰 흰 가면 + 테두리 + 까만 눈. 대원마다 다른 장식은 BuildOrnament가 따로 붙인다.
    // 가면 타원체: 가운데와 반지름 (머리 기준점 기준, 미터). 눈·금 자국을 이 표면에 붙인다.
    private static readonly Vector3 MaskCenter = new Vector3(0f, 0f, 0.28f);
    private static readonly Vector3 MaskRadius = new Vector3(0.38f, 0.345f, 0.16f);

    // 가면 앞면 위의 점 (x 좌우, y 위아래). lift만큼 표면 바깥(+z)으로 띄운다. 음수면 표면 안으로 묻는다.
    private static Vector3 MaskSurface(float x, float y, float lift)
    {
        float nx = x / MaskRadius.x;
        float ny = y / MaskRadius.y;
        float inside = Mathf.Max(0f, 1f - nx * nx - ny * ny);
        return new Vector3(x, y, MaskCenter.z + MaskRadius.z * Mathf.Sqrt(inside) + lift);
    }

    private static Transform BuildHead(Transform upperBody, Palette p)
    {
        Transform head = CreatePivot("Head", upperBody, new Vector3(0f, 1.27f, 0f));

        // 두건 (뒤통수) + 큰 흰 가면 (앞)
        AddPrimitive(PrimitiveType.Sphere, "Hood", head, new Vector3(0f, 0f, -0.05f), Vector3.zero, Vector3.one * 0.8f, p.hood);
        // 가면: 동글동글하게 가로가 조금 더 넓은 납작한 타원 (세로로 길면 무섭기만 하고 귀엽지 않았다)
        AddPrimitive(PrimitiveType.Sphere, "Mask", head, MaskCenter, Vector3.zero, MaskRadius * 2f, p.mask);

        // 가면 테두리 (대원 색): 눕힌 도넛을 세워서(X축 90도) 가면 가장자리에 두른다. 세로는 가면 비율만큼 줄인다.
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_MaskRim2", MaskRadius.x - 0.005f, 0.03f, 48, 10), "MaskRim", head, new Vector3(0f, 0f, 0.32f), new Vector3(90f, 0f, 0f), new Vector3(1f, 1f, MaskRadius.y / MaskRadius.x), p.mark);

        // 눈: 크고 까만 구멍 같은 눈. 귀여우면서도 조금 기괴하게 왼쪽 눈이 조금 크고 높고, 오른쪽 눈은 작고 낮다.
        // 반짝임은 왼쪽 눈에만 넣는다 (한쪽 눈이 빛이 없어 멍하고 공허해 보인다).
        AddPrimitive(PrimitiveType.Sphere, "LeftEye", head, MaskSurface(-0.145f, 0.02f, -0.008f), Vector3.zero, new Vector3(0.2f, 0.18f, 0.06f), p.ink, false);
        AddPrimitive(PrimitiveType.Sphere, "RightEye", head, MaskSurface(0.14f, -0.012f, -0.008f), Vector3.zero, new Vector3(0.165f, 0.15f, 0.056f), p.ink, false);
        AddPrimitive(PrimitiveType.Sphere, "EyeShine", head, MaskSurface(-0.115f, 0.055f, 0.018f), Vector3.zero, Vector3.one * 0.03f, p.eyeShine, false);

        // 금 간 자국: 가면 오른쪽 위 가장자리에서 오른쪽 눈 쪽으로 내려오는 가는 금 + 짧은 갈래. 코와 입은 없다 (표정 없는 얼굴).
        // 2026-12 (시안 A, 사용자 선택): 깨진 가면을 금으로 메워 쓴 자국. 먹색 금 밑에 조금 더 넓은 금색 띠를 깔아
        // 금의 가장자리만 금빛으로 보인다. 먹색 금은 띠보다 2mm 위에 둬서 두 면이 겹쳐 깜빡이지 않게 한다.
        Vector3[] crackPoints = { MaskSurface(0.21f, 0.28f, 0.002f), MaskSurface(0.19f, 0.2f, 0.002f), MaskSurface(0.215f, 0.14f, 0.002f), MaskSurface(0.185f, 0.085f, 0.002f) };
        Vector3[] branchPoints = { MaskSurface(0.212f, 0.15f, 0.002f), MaskSurface(0.24f, 0.135f, 0.002f), MaskSurface(0.265f, 0.105f, 0.002f) };
        Mesh crackGold = CrewBodyMeshLibrary.GetSweptTube("Crew_MaskCrackGold", crackPoints,
            new[] { new Vector2(0.013f, 0.004f), new Vector2(0.014f, 0.004f), new Vector2(0.013f, 0.004f), new Vector2(0.008f, 0.003f) });
        AddMesh(crackGold, "CrackGold", head, Vector3.zero, Vector3.zero, Vector3.one, p.gold, false);
        Mesh branchGold = CrewBodyMeshLibrary.GetSweptTube("Crew_MaskCrackBranchGold", branchPoints,
            new[] { new Vector2(0.011f, 0.003f), new Vector2(0.009f, 0.003f), new Vector2(0.005f, 0.003f) });
        AddMesh(branchGold, "CrackBranchGold", head, Vector3.zero, Vector3.zero, Vector3.one, p.gold, false);

        Mesh crack = CrewBodyMeshLibrary.GetSweptTube("Crew_MaskCrack",
            new[] { MaskSurface(0.21f, 0.28f, 0.004f), MaskSurface(0.19f, 0.2f, 0.004f), MaskSurface(0.215f, 0.14f, 0.004f), MaskSurface(0.185f, 0.085f, 0.004f) },
            new[] { new Vector2(0.006f, 0.003f), new Vector2(0.007f, 0.003f), new Vector2(0.006f, 0.003f), new Vector2(0.003f, 0.002f) });
        AddMesh(crack, "Crack", head, Vector3.zero, Vector3.zero, Vector3.one, p.ink, false);
        Mesh crackBranch = CrewBodyMeshLibrary.GetSweptTube("Crew_MaskCrackBranch",
            new[] { MaskSurface(0.212f, 0.15f, 0.004f), MaskSurface(0.24f, 0.135f, 0.004f), MaskSurface(0.265f, 0.105f, 0.004f) },
            new[] { new Vector2(0.005f, 0.003f), new Vector2(0.004f, 0.002f), new Vector2(0.002f, 0.002f) });
        AddMesh(crackBranch, "CrackBranch", head, Vector3.zero, Vector3.zero, Vector3.one, p.ink, false);
        return head;
    }

    // 가면 장식 묶음 하나 ("Face_생김새"). 생김새마다 하나씩 만들어 하나만 켠다.
    private static GameObject BuildOrnament(Transform head, CrewLook look, Palette p)
    {
        Transform face = CreatePivot("Face_" + look.id, head, Vector3.zero);
        if (look.ornament == MaskOrnament.Ears)
        {
            Mesh ear = ProceduralMeshLibrary.GetCone("Cone_Ear", 0.12f, 0.3f, 12);
            Mesh innerEar = ProceduralMeshLibrary.GetCone("Cone_EarInner", 0.06f, 0.16f, 12);
            for (int i = -1; i <= 1; i += 2)
            {
                // 왼쪽 귀(-x)는 Z축 +20도로 바깥으로 기울인다.
                Vector3 tilt = new Vector3(0f, 0f, -i * 20f);
                AddMesh(ear, "Ear", face, new Vector3(i * 0.25f, 0.4f, 0.18f), tilt, new Vector3(1f, 1f, 0.5f), p.mask);
                AddMesh(innerEar, "EarInner", face, new Vector3(i * 0.25f, 0.38f, 0.22f), tilt, new Vector3(1f, 1f, 0.4f), p.mark, false);
            }
        }
        else if (look.ornament == MaskOrnament.Horns)
        {
            Mesh horn = ProceduralMeshLibrary.GetCone("Cone_Horn", 0.06f, 0.36f, 12);
            for (int i = -1; i <= 1; i += 2)
            {
                AddMesh(horn, "Horn", face, new Vector3(i * 0.3f, 0.36f, 0.05f), new Vector3(-15f, 0f, -i * 40f), Vector3.one, p.mask);
                // 뿔 밑동에 감은 대원 색 띠
                AddMesh(ProceduralMeshLibrary.GetTorus("Torus_HornBand", 0.06f, 0.018f, 16, 6), "HornBand", face, new Vector3(i * 0.31f, 0.37f, 0.05f), new Vector3(-15f, 0f, -i * 40f), Vector3.one, p.mark, false);
            }
        }
        else if (look.ornament == MaskOrnament.SunCrest)
        {
            // 가면 위쪽 가장자리를 따라 짧은 원뿔 9개를 부채꼴로 세운다.
            Mesh ray = ProceduralMeshLibrary.GetCone("Cone_SunRay", 0.05f, 0.2f, 8);
            for (int k = 0; k < 9; k++)
            {
                float angle = Mathf.PI * (0.1f + 0.8f * k / 8f);
                Vector3 position = new Vector3(Mathf.Cos(angle) * 0.45f, Mathf.Sin(angle) * 0.42f, 0.2f);
                float rollDegrees = angle * Mathf.Rad2Deg - 90f;
                AddMesh(ray, "SunRay", face, position, new Vector3(0f, 0f, rollDegrees), new Vector3(1f, 1f, 0.5f), p.mark);
            }
        }
        return face.gameObject;
    }

    // ------------------------------------------------------------------ 배낭

    private static void BuildBackpack(Transform upperBody, Palette p)
    {
        // 배낭 묶음의 기준점 = 어깨끈이 걸리는 배낭 윗부분. 출렁일 때 여기를 중심으로 매달린 것처럼 기운다.
        // 2026-12: PEAK처럼 보이지 않게 배낭을 몸통 크기로 30% 줄였다 (모든 부품을 같은 비율로 줄이려고 기준점에 크기를 준다).
        // 줄어든 만큼 등에 붙도록 기준점을 앞·아래로 옮겼다 (배낭 앞면이 어깨끈 끝(-0.32)에 닿는다).
        Transform pack = CreatePivot("Backpack", upperBody, new Vector3(0f, 0.9f, -0.47f));
        pack.localScale = Vector3.one * PackScale;
        Vector3 c = new Vector3(0f, -0.35f, 0f); // 배낭 가운데 (기준점에서 아래로)

        AddMesh(RoundedBox("RBox_Pack", 0.62f, 0.7f, 0.36f, 0.12f), "Sack", pack, c, Vector3.zero, Vector3.one, p.pack);
        AddMesh(RoundedBox("RBox_PackFlap", 0.64f, 0.24f, 0.38f, 0.08f), "Flap", pack, c + new Vector3(0f, 0.28f, 0.01f), Vector3.zero, Vector3.one, p.packFlap);
        // 바깥 주머니
        AddMesh(RoundedBox("RBox_PackPocket", 0.34f, 0.22f, 0.1f, 0.04f), "Pocket", pack, c + new Vector3(0f, -0.12f, -0.21f), Vector3.zero, Vector3.one, p.packFlap);

        // 원정대 문장: 배낭 덮개 뒤쪽에 붙인 사각 판(Quad). Quad는 원래 -z(뒤)쪽을 향해 보이므로 돌릴 필요가 없다.
        AddPrimitive(PrimitiveType.Quad, "CrewEmblem", pack, c + new Vector3(0f, 0.25f, -0.2f), Vector3.zero, new Vector3(0.2f, 0.15f, 1f), p.emblem, false);

        // 침낭 (배낭 위에 가로로) + 묶은 끈
        AddPrimitive(PrimitiveType.Cylinder, "Bedroll", pack, c + new Vector3(0f, 0.48f, 0.02f), new Vector3(0f, 0f, 90f), new Vector3(0.26f, 0.36f, 0.26f), p.bedroll);
        for (int i = -1; i <= 1; i += 2)
        {
            AddPrimitive(PrimitiveType.Cylinder, "BedrollTie", pack, c + new Vector3(i * 0.2f, 0.48f, 0.02f), new Vector3(0f, 0f, 90f), new Vector3(0.27f, 0.012f, 0.27f), p.leather, false);
        }
        // 옆에 건 밧줄 꾸러미 (구멍이 옆을 보게 Z축 90도)
        Mesh coil = ProceduralMeshLibrary.GetTorus("Torus_RopeCoil", 0.17f, 0.04f, 24, 8);
        AddMesh(coil, "RopeCoil", pack, c + new Vector3(0.35f, -0.05f, 0f), new Vector3(0f, 0f, 90f), Vector3.one, p.rope);
        AddMesh(coil, "RopeCoil2", pack, c + new Vector3(0.38f, -0.05f, 0f), new Vector3(0f, 0f, 90f), Vector3.one * 0.85f, p.rope);
        // 반대쪽 수통
        AddPrimitive(PrimitiveType.Cylinder, "Canteen", pack, c + new Vector3(-0.35f, -0.12f, 0.02f), new Vector3(0f, 0f, 90f), new Vector3(0.2f, 0.065f, 0.2f), p.canteen);
        // 지도 통 (비스듬히 꽂음)
        AddPrimitive(PrimitiveType.Cylinder, "MapTube", pack, c + new Vector3(-0.22f, 0.33f, -0.12f), new Vector3(0f, 0f, 20f), new Vector3(0.11f, 0.35f, 0.11f), p.patch);
        // 얼음도끼: 자루 + 머리
        Transform axe = CreatePivot("IceAxe", pack, c + new Vector3(0.2f, 0.2f, -0.2f));
        axe.localRotation = Quaternion.Euler(0f, 0f, -17f);
        AddPrimitive(PrimitiveType.Cylinder, "Shaft", axe, Vector3.zero, Vector3.zero, new Vector3(0.048f, 0.425f, 0.048f), p.wood);
        AddMesh(RoundedBox("RBox_AxeHead", 0.34f, 0.06f, 0.04f, 0.015f), "AxeHead", axe, new Vector3(0f, 0.42f, 0f), Vector3.zero, Vector3.one, p.metal);

        // 꺼진 랜턴: 배낭 아래 오른쪽 고리(LanternHook)에 매달림. 고리가 기준점이라 걸을 때 흔들린다 (CharacterSecondaryMotion).
        Transform lanternHook = CreatePivot("LanternHook", pack, c + new Vector3(0.3f, -0.36f, 0.04f));
        Transform lantern = CreatePivot("Lantern", lanternHook, new Vector3(0f, -0.11f, 0f));
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_LanternHandle", 0.04f, 0.006f, 16, 6), "LanternHandle", lanternHook, new Vector3(0f, -0.02f, 0f), new Vector3(90f, 0f, 0f), Vector3.one, p.metal, false);
        AddPrimitive(PrimitiveType.Cylinder, "LanternGlass", lantern, Vector3.zero, Vector3.zero, new Vector3(0.11f, 0.07f, 0.11f), p.lanternGlass, false);
        AddPrimitive(PrimitiveType.Cylinder, "LanternCap", lantern, new Vector3(0f, 0.085f, 0f), Vector3.zero, new Vector3(0.13f, 0.02f, 0.13f), p.metal, false);
        AddPrimitive(PrimitiveType.Cylinder, "LanternBase", lantern, new Vector3(0f, -0.075f, 0f), Vector3.zero, new Vector3(0.125f, 0.012f, 0.125f), p.metal, false);
    }

    // ------------------------------------------------------------------ 팔

    private static Transform BuildArm(string name, Transform upperBody, float side, Palette p)
    {
        // 어깨 기준점을 몸통 옆면(0.45) 바로 바깥 0.47에 둔다: 위팔이 몸통에 붙어 어깨부터 이어져 보인다.
        // 예전 0.52는 가만히 서서 팔을 8도 벌리면 팔과 몸통 사이가 떠서 그림자에서 팔이 허공에 뜬 것처럼 보였다 (2026-12-13 테스트 지적).
        Transform arm = CreatePivot(name, upperBody, new Vector3(side * ShoulderX, 0.76f, 0f));
        // 허벅지 중간까지 오는 조금 긴 팔 (전체 길이 약 0.78m)
        AddPrimitive(PrimitiveType.Capsule, "UpperArm", arm, new Vector3(0f, -0.33f, 0f), Vector3.zero, new Vector3(0.22f, 0.34f, 0.22f), p.coat);
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_Cuff", 0.105f, 0.026f, 20, 8), "Cuff", arm, new Vector3(0f, -0.55f, 0f), Vector3.zero, Vector3.one, p.patch, false);
        AddPrimitive(PrimitiveType.Sphere, "Glove", arm, new Vector3(0f, -0.66f, 0f), Vector3.zero, Vector3.one * 0.24f, p.glove);
        return arm;
    }

    // ------------------------------------------------------------------ 머티리얼

    private static Palette CreatePalette(CrewLook look)
    {
        Texture2D fabric = ProceduralTextureLibrary.GetFabric();
        Texture2D grain = ProceduralTextureLibrary.GetGrain();
        Texture2D emblem = ProceduralTextureLibrary.GetCrewEmblem();
        string f = MaterialFolder;
        string id = look.id;

        // 대원마다 다른 색 (이름에 id를 붙여 따로 만든다)
        Palette p = new Palette
        {
            coat = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Body_" + id, look.bodyColor, 0.1f, fabric),
            mark = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Rim_" + id, look.rimColor, 0.15f, null),
            hood = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Hood_" + id, look.hoodColor, 0.08f, fabric),
            patch = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Patch_" + id, look.patchColor, 0.08f, fabric),
            bedroll = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Bedroll_" + id, look.bedrollColor, 0.08f, fabric),
        };

        // 모든 대원이 같이 쓰는 색
        p.pants = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Pants", Hex("#4C4852"), 0.08f, fabric);
        p.boot = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Boot", Hex("#6E5548"), 0.15f, grain);
        p.sole = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Sole", Hex("#4E3E38"), 0.1f, null);
        p.leather = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Leather", Hex("#A87A58"), 0.2f, grain);
        p.glove = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Glove", Hex("#8E6C55"), 0.15f, grain);
        p.mask = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Mask", Hex("#F0E8DA"), 0.25f, grain);
        p.ink = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_EyeInk", Hex("#2E2840"), 0.4f, null);
        p.eyeShine = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_EyeShine", Color.white, 0.6f, null);
        p.brass = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Brass", Hex("#C8B078"), 0.45f, null);
        // 가면 금 메움 자국. 반짝이되 번쩍이지 않게 너무 매끈하게 하지 않는다 (눈 피로 규칙)
        p.gold = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Gold", Hex("#C9A04A"), 0.6f, null);
        p.pack = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Pack", Hex("#6A4C36"), 0.08f, fabric);
        p.packFlap = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_PackFlap", Hex("#5A3F2C"), 0.08f, fabric);
        p.rope = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Rope", Hex("#D0BC92"), 0.05f, fabric);
        p.canteen = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Canteen", Hex("#7E9CB2"), 0.45f, null);
        p.wood = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Wood", Hex("#94735C"), 0.15f, grain);
        p.metal = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Metal", Hex("#A8A4AE"), 0.55f, null);
        p.lanternGlass = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_LanternGlass", Hex("#C89A5A"), 0.7f, null);
        p.emblem = EditorAssetUtility.CreateOrLoadCutoutMaterial(f, "M_Crew_Emblem", emblem);
        return p;
    }

    // ------------------------------------------------------------------ 조립 도움 함수

    private static Transform CreatePivot(string name, Transform parent, Vector3 localPosition)
    {
        Transform pivot = new GameObject(name).transform;
        pivot.SetParent(parent, false);
        pivot.localPosition = localPosition;
        return pivot;
    }

    private static GameObject AddPrimitive(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 euler, Vector3 scale, Material material, bool castShadows = true)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        // 기본 도형에 딸려 오는 충돌체는 지운다. 충돌은 플레이어의 CharacterController 하나로 충분하다.
        Object.DestroyImmediate(part.GetComponent<Collider>());
        Place(part, name, parent, position, euler, scale, material, castShadows);
        return part;
    }

    private static GameObject AddMesh(Mesh mesh, string name, Transform parent, Vector3 position, Vector3 euler, Vector3 scale, Material material, bool castShadows = true)
    {
        GameObject part = new GameObject(name);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        part.AddComponent<MeshRenderer>();
        Place(part, name, parent, position, euler, scale, material, castShadows);
        return part;
    }

    private static void Place(GameObject part, string name, Transform parent, Vector3 position, Vector3 euler, Vector3 scale, Material material, bool castShadows)
    {
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localRotation = Quaternion.Euler(euler);
        part.transform.localScale = scale;
        MeshRenderer renderer = part.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        // 작은 조각(끈, 무늬)은 그림자를 끈다: 그림자 그리기 비용이 줄고 눈에 띄는 차이는 없다.
        renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
    }

    private static Mesh RoundedBox(string meshName, float x, float y, float z, float radius)
    {
        return ProceduralMeshLibrary.GetRoundedBox(meshName, new Vector3(x, y, z), radius, 4);
    }

    private static void SetLayerRecursively(GameObject root, int layer)
    {
        root.layer = layer;
        foreach (Transform child in root.transform)
        {
            SetLayerRecursively(child.gameObject, layer);
        }
    }

    // "#RRGGBB" 글자를 색으로 바꾼다. 시안에서 고른 색 번호를 그대로 옮겨 쓰기 위해서다.
    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color color);
        return color;
    }
}
