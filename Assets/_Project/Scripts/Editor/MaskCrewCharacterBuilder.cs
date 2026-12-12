// =============================================================================
// MaskCrewCharacterBuilder.cs  (에디터 전용)
// 역할: "가면 원정대" 대원 한 명의 모양(몸, 옷, 깎은 나무 가면, 나무 프레임 배낭과 장비)을 만들고
//       팔다리를 움직이는 CharacterLimbAnimator를 붙여 연결한다.
// 사용법: TestMapBuilder가 플레이어를 만들 때 MaskCrewCharacterBuilder.Build(플레이어, 생김새, 발 높이)를 부른다.
//
// 체형 기준 (CLAUDE.md 11번, 시안 art-mock/explore-*.png 이후 재디자인):
//   키 약 1.85m, 머리 약 6개 키. 인형처럼 조각을 붙이지 않고, 몸·팔·다리를 이음매 없는 관(CrewBodyMeshLibrary)으로 만든다.
//   컨셉: 후드를 쓴 "가면 원정대" (2026-12 처음 디자인으로 되돌림). 허벅지 위까지 오는 긴 재킷, 후드,
//   얼굴을 덮는 깎은 나무 가면(밝은 나무색, 대원마다 모양이 다름), 목도리, 나무 프레임 배낭, 조금 긴 팔.
//   후드는 가면보다 한 겹 바깥에 있는 천 껍데기라서(CrewBodyMeshLibrary.GetHood) 가면과 겹치거나 뚫고 나오지 않는다.
//   흔들리는 부품(배낭, 랜턴, 목도리 꼬리)은 CharacterSecondaryMotion이 움직인다.
//   뒤에서 봐도 누군지 알 수 있게: 배낭 뒤 문장, 대원 색 목도리·가면 무늬, 침낭 색.
//
// 뼈대(움직이는 묶음)는 예전과 같다: Visual → LeftLeg, RightLeg, UpperBody(→ Head, LeftArm, RightArm, Backpack).
// 그래서 걷기·피격·쓰러짐·매달림·유물 들기 동작 스크립트는 그대로 쓴다.
//
// 모든 크기는 미터 단위이고 "발바닥 = 0" 기준이다. 숫자를 고친 뒤 Build Test Map을 다시 누르면 반영된다.
// =============================================================================
using UnityEngine;
using UnityEngine.Rendering;

public static class MaskCrewCharacterBuilder
{
    // 예전 파스텔 머티리얼이 다시 쓰이지 않도록 새 폴더에 만든다.
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Character/Expedition";

    // 카메라 벽 검사에서 캐릭터 조각을 빼려고 "Ignore Raycast"(2번) 레이어에 둔다.
    private const int IgnoreRaycastLayer = 2;

    // 엉덩이(다리가 매달리는 곳) 높이. 허리 위(몸통·머리·팔·배낭)는 여기서 기울어진다.
    private const float HipHeight = 0.95f;
    // 어깨 높이 (UpperBody 기준). 팔이 여기에 매달린다.
    private const float ShoulderHeight = 0.49f;
    private const float ShoulderWidth = 0.21f;
    // 머리 중심 높이 (UpperBody 기준) = 발에서 약 1.67m
    private const float HeadHeight = 0.72f;

    /// <summary>가면에 칠한 무늬. 멀리서도 누군지 구분하게 해 준다 (입처럼 보이지 않게 모두 눈 위·옆에 둔다).</summary>
    public enum MaskMark { EyeBand, CheekLines, EyeRing }

    /// <summary>대원마다 다른 생김새(색과 가면 무늬).</summary>
    public struct CrewLook
    {
        public string id;            // 머티리얼 이름에 붙는 구분자 (예: "Rust")
        public Color coatColor;      // 긴 재킷
        public Color markColor;      // 가면 무늬·목도리 (대원 색). 신기루용 연보라는 쓰지 않는다
        public Color hoodColor;      // 후드 (얼굴 아래 천도 같은 색)
        public Color patchColor;     // 덧댄 천
        public Color bedrollColor;   // 배낭 위 침낭
        public MaskMark mark;
        public CrewBodyMeshLibrary.MaskShape maskShape; // 가면 모양 (대원마다 다르게)
    }

    /// <summary>첫 번째 대원(녹슨 붉은 재킷, 이마 띠). 이름은 예전 호출 코드와 맞추려고 그대로 둔다.</summary>
    public static CrewLook CoralCrew()
    {
        return new CrewLook
        {
            id = "Rust",
            coatColor = Hex("#8A4A34"),
            markColor = Hex("#A8452E"),
            hoodColor = Hex("#6E3C2C"),
            patchColor = Hex("#5E5A44"),
            bedrollColor = Hex("#4E5A46"),
            mark = MaskMark.EyeBand,
            maskShape = CrewBodyMeshLibrary.HollowMask(),
        };
    }

    /// <summary>두 번째 대원: 청회색 재킷, 부리 반가면, 눈물 자국</summary>
    public static CrewLook SlateCrew()
    {
        return new CrewLook
        {
            id = "Slate",
            coatColor = Hex("#4E6468"),
            markColor = Hex("#C49A4A"),
            hoodColor = Hex("#3E4C50"),
            patchColor = Hex("#7A5E44"),
            bedrollColor = Hex("#7A4A34"),
            mark = MaskMark.CheekLines,
            maskShape = CrewBodyMeshLibrary.BeakMask(),
        };
    }

    /// <summary>세 번째 대원: 황토색 재킷, 각진 판 가면, 한쪽 눈 고리</summary>
    public static CrewLook OchreCrew()
    {
        return new CrewLook
        {
            id = "Ochre",
            coatColor = Hex("#9A7A42"),
            markColor = Hex("#4E7480"),
            hoodColor = Hex("#6E5634"),
            patchColor = Hex("#5A4E5A"),
            bedrollColor = Hex("#5E5446"),
            mark = MaskMark.EyeRing,
            maskShape = CrewBodyMeshLibrary.BlockMask(),
        };
    }

    /// <summary>네 번째 대원: 이끼색 재킷, 가로 틈 가면, 눈물 자국</summary>
    public static CrewLook MossCrew()
    {
        return new CrewLook
        {
            id = "Moss",
            coatColor = Hex("#5E6A48"),
            markColor = Hex("#C8B27A"),
            hoodColor = Hex("#4A503A"),
            patchColor = Hex("#6E5A44"),
            bedrollColor = Hex("#8A6A3A"),
            mark = MaskMark.CheekLines,
            maskShape = CrewBodyMeshLibrary.SlitMask(),
        };
    }

    /// <summary>모든 대원 생김새. 멀티플레이에서 들어온 순서(번호)대로 돌아가며 쓴다.</summary>
    public static CrewLook[] AllLooks()
    {
        return new[] { CoralCrew(), SlateCrew(), OchreCrew(), MossCrew() };
    }

    // 여러 조각이 같이 쓰는 머티리얼 묶음
    private class Palette
    {
        public Material coat, mark, hood, patch, bedroll;
        public Material pants, boot, sole, leather, glove, skin, mask, eyeShade, brass;
        public Material pack, rope, canteen, frameWood, metal, emblem, lanternGlass;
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
    /// 몸은 looks[0] 색으로 한 번만 만들고, 얼굴(가면·무늬)은 생김새마다 하나씩 만들어 하나만 켠다.
    /// 실행 중에 CrewAppearance.ApplyLook(번호)로 가면을 바꾸고 옷 색 머티리얼을 갈아 끼운다.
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
            faces[i] = BuildFace(head, looks[i], palettes[i]);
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

    // 1인칭 손 하나. 기준점 = 손바닥 가운데, +Z = 손끝 방향. 소매는 뒤(-Z, 어깨 쪽)로 뻗어 화면 밖으로 나간다.
    private static Transform BuildFirstPersonHand(string name, Transform parent, float side, Palette p)
    {
        Transform hand = CreatePivot(name, parent, Vector3.zero);
        string id = side < 0f ? "L" : "R";
        // 소매: 손목에서 팔꿈치 쪽으로 (살짝 아래로 처지게). 1인칭에서는 손등 쪽을 보게 되므로
        // 손목을 가늘게 하고 장갑을 몸의 장갑보다 조금 크게 만들어 소매 끝에 손이 가려지지 않게 한다.
        Mesh sleeve = CrewBodyMeshLibrary.GetSweptTube("Crew_FPSleeve_" + id,
            new[] { new Vector3(0f, 0f, -0.05f), new Vector3(side * 0.01f, -0.02f, -0.25f), new Vector3(side * 0.02f, -0.05f, -0.48f) },
            new[] { new Vector2(0.045f, 0.042f), new Vector2(0.056f, 0.054f), new Vector2(0.066f, 0.064f) });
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
        Transform leg = CreatePivot(name, visual, new Vector3(side * 0.1f, HipHeight, 0f));
        string id = side < 0f ? "L" : "R";

        // 바지: 엉덩이 → 무릎(살짝 앞) → 발목. 넉넉한 작업복 바지 굵기.
        Mesh pants = CrewBodyMeshLibrary.GetSweptTube("Crew_Pants_" + id,
            new[] { new Vector3(0f, 0.04f, 0f), new Vector3(side * 0.01f, -0.43f, 0.035f), new Vector3(side * 0.015f, -0.8f, 0f) },
            new[] { new Vector2(0.115f, 0.12f), new Vector2(0.095f, 0.1f), new Vector2(0.085f, 0.085f) });
        AddMesh(pants, "Pants", leg, Vector3.zero, Vector3.zero, Vector3.one, p.pants);

        // 장화: 발목 → 발등 → 앞코 (앞이 +Z). 밑창은 따로.
        Mesh boot = CrewBodyMeshLibrary.GetSweptTube("Crew_Boot_" + id,
            new[] { new Vector3(side * 0.015f, -0.7f, 0f), new Vector3(side * 0.015f, -0.86f, 0.01f), new Vector3(side * 0.015f, -0.89f, 0.15f) },
            new[] { new Vector2(0.092f, 0.095f), new Vector2(0.088f, 0.092f), new Vector2(0.066f, 0.05f) });
        AddMesh(boot, "Boot", leg, Vector3.zero, Vector3.zero, Vector3.one, p.boot);
        AddMesh(RoundedBox("RBox_CrewSole", 0.14f, 0.035f, 0.3f, 0.012f), "Sole", leg, new Vector3(side * 0.015f, -0.932f, 0.05f), Vector3.zero, Vector3.one, p.sole);
        // 장화 위로 접힌 바지 끝
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_PantsCuff", 0.092f, 0.022f, 20, 8), "Cuff", leg, new Vector3(side * 0.015f, -0.69f, 0f), Vector3.zero, Vector3.one, p.pants, false);
        return leg;
    }

    // ------------------------------------------------------------------ 몸통

    private static void BuildTorso(Transform upperBody, Palette p)
    {
        // 재킷 몸통: 허리 → 가슴 → 어깨선 → 목. 앞뒤가 옆보다 얇은 타원 (사람 몸통처럼).
        Mesh torso = CrewBodyMeshLibrary.GetSweptTube("Crew_Torso",
            new[] { new Vector3(0f, -0.06f, 0f), new Vector3(0f, 0.05f, 0f), new Vector3(0f, 0.2f, 0.005f), new Vector3(0f, 0.4f, 0f), new Vector3(0f, 0.47f, -0.01f), new Vector3(0f, 0.57f, 0f) },
            new[] { new Vector2(0.17f, 0.145f), new Vector2(0.172f, 0.145f), new Vector2(0.168f, 0.138f), new Vector2(0.19f, 0.142f), new Vector2(0.2f, 0.13f), new Vector2(0.09f, 0.085f) });
        AddMesh(torso, "Torso", upperBody, Vector3.zero, Vector3.zero, Vector3.one, p.coat);

        // 재킷 자락: 허리에서 넓게 퍼져 허벅지 위를 덮는다 (끝이 열린 관). 달릴 때 다리와 덜 겹치게 짧게 둔다.
        Mesh skirt = CrewBodyMeshLibrary.GetSweptTube("Crew_CoatSkirt",
            new[] { new Vector3(0f, 0.02f, 0f), new Vector3(0f, -0.12f, -0.005f), new Vector3(0f, -0.24f, -0.015f) },
            new[] { new Vector2(0.176f, 0.15f), new Vector2(0.2f, 0.168f), new Vector2(0.215f, 0.18f) }, false);
        AddMesh(skirt, "CoatSkirt", upperBody, Vector3.zero, Vector3.zero, Vector3.one, p.coat);

        // 가슴 주머니, 덧댄 천 (낡은 원정복)
        AddMesh(RoundedBox("RBox_ChestPocket", 0.1f, 0.1f, 0.03f, 0.012f), "ChestPocket", upperBody, new Vector3(-0.085f, 0.36f, 0.135f), new Vector3(-8f, -12f, 0f), Vector3.one, p.coat);
        AddMesh(RoundedBox("RBox_Patch", 0.11f, 0.09f, 0.012f, 0.006f), "Patch", upperBody, new Vector3(0.1f, 0.17f, 0.138f), new Vector3(0f, 18f, -6f), Vector3.one, p.patch);

        // 허리띠, 버클, 주머니
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_CrewBelt", 0.178f, 0.024f, 32, 8), "Belt", upperBody, new Vector3(0f, 0.05f, 0f), Vector3.zero, new Vector3(1f, 1f, 0.84f), p.leather);
        AddMesh(RoundedBox("RBox_CrewBuckle", 0.05f, 0.045f, 0.02f, 0.006f), "Buckle", upperBody, new Vector3(0f, 0.05f, 0.152f), Vector3.zero, Vector3.one, p.brass, false);
        AddMesh(RoundedBox("RBox_CrewPouch", 0.09f, 0.1f, 0.06f, 0.02f), "Pouch", upperBody, new Vector3(0.15f, -0.01f, 0.09f), new Vector3(0f, 55f, 0f), Vector3.one, p.leather);
        AddPrimitive(PrimitiveType.Cylinder, "Canteen", upperBody, new Vector3(-0.19f, -0.04f, 0.02f), Vector3.zero, new Vector3(0.1f, 0.08f, 0.1f), p.canteen);

        // 배낭 어깨끈: 배낭 위 가로대 → 어깨 위(목도리 아래) → 가슴 앞 → 허리띠.
        // 몸통 표면에서 1cm쯤 바깥을 따라가게 높이마다 위치를 계산해 두었다 (옆에서 봐도 끈이 몸에서 뜨지 않게).
        for (int i = -1; i <= 1; i += 2)
        {
            Mesh strap = CrewBodyMeshLibrary.GetSweptTube(i < 0 ? "Crew_StrapL" : "Crew_StrapR",
                new[] { new Vector3(i * 0.11f, 0.56f, -0.15f), new Vector3(i * 0.11f, 0.575f, -0.07f), new Vector3(i * 0.11f, 0.565f, 0f),
                        new Vector3(i * 0.11f, 0.525f, 0.075f), new Vector3(i * 0.105f, 0.44f, 0.124f), new Vector3(i * 0.1f, 0.3f, 0.127f),
                        new Vector3(i * 0.105f, 0.18f, 0.12f), new Vector3(i * 0.11f, 0.07f, 0.125f) },
                new[] { new Vector2(0.026f, 0.01f), new Vector2(0.026f, 0.01f), new Vector2(0.026f, 0.01f), new Vector2(0.026f, 0.01f),
                        new Vector2(0.026f, 0.01f), new Vector2(0.026f, 0.01f), new Vector2(0.026f, 0.01f), new Vector2(0.024f, 0.01f) });
            AddMesh(strap, "Strap", upperBody, Vector3.zero, Vector3.zero, Vector3.one, p.leather, false);
        }

        // 목도리 (대원 색): 목을 두툼하게 감싼다. 머리가 돌아도 목도리는 몸에 붙어 있다.
        Mesh scarf = CrewBodyMeshLibrary.GetSweptTube("Crew_Scarf",
            new[] { new Vector3(0f, 0.52f, 0.005f), new Vector3(0f, 0.6f, -0.005f) },
            new[] { new Vector2(0.13f, 0.12f), new Vector2(0.112f, 0.102f) });
        GameObject scarfObject = AddMesh(scarf, "Scarf", upperBody, Vector3.zero, Vector3.zero, Vector3.one, p.mark);

        // 목도리 꼬리: 가슴 왼쪽으로 늘어진 천. 매듭 지점(ScarfTail)이 기준이라 CharacterSecondaryMotion이 흔든다.
        // 목도리의 자식이라 1인칭에서 목도리와 같이 숨는다.
        Transform tail = CreatePivot("ScarfTail", scarfObject.transform, new Vector3(-0.06f, 0.535f, 0.115f));
        AddMesh(RoundedBox("RBox_ScarfKnot", 0.05f, 0.045f, 0.035f, 0.015f), "ScarfKnot", tail, Vector3.zero, Vector3.zero, Vector3.one, p.mark, false);
        Mesh tailMesh = CrewBodyMeshLibrary.GetSweptTube("Crew_ScarfTail",
            new[] { new Vector3(0f, -0.01f, 0.012f), new Vector3(-0.005f, -0.1f, 0.022f), new Vector3(-0.01f, -0.2f, 0.025f) },
            new[] { new Vector2(0.03f, 0.008f), new Vector2(0.034f, 0.008f), new Vector2(0.036f, 0.007f) });
        AddMesh(tailMesh, "ScarfTailCloth", tail, Vector3.zero, Vector3.zero, Vector3.one, p.mark);
    }

    // ------------------------------------------------------------------ 머리

    private static Transform BuildHead(Transform upperBody, Palette p)
    {
        Transform head = CreatePivot("Head", upperBody, new Vector3(0f, HeadHeight, 0f));

        // 머리 천: 가면 아래(반가면이면 입 쪽)에 보이는 어두운 천. 가면은 이 표면을 따라 붙는다 (CrewBodyMeshLibrary.HeadRadius).
        Vector3 headRadius = CrewBodyMeshLibrary.HeadRadius;
        AddPrimitive(PrimitiveType.Sphere, "HeadWrap", head, Vector3.zero, Vector3.zero, headRadius * 2f, p.hood);
        // 목 (천으로 감쌈): 머리와 목도리 사이 틈을 메운다
        Mesh neck = CrewBodyMeshLibrary.GetSweptTube("Crew_Neck",
            new[] { new Vector3(0f, -0.22f, -0.01f), new Vector3(0f, -0.1f, -0.015f) },
            new[] { new Vector2(0.07f, 0.068f), new Vector2(0.085f, 0.085f) }, false);
        AddMesh(neck, "Neck", head, Vector3.zero, Vector3.zero, Vector3.one, p.hood);

        // 후드: 가면보다 한 겹 바깥 천. 얼굴 쪽은 이마 위에서 열리고, 옆·뒤는 어깨로 퍼진다.
        // 예전처럼 공 모양 후드를 놓으면 가면과 겹쳐 보였다 → 가면 4종보다 항상 바깥에 있게 크기를 계산한 메시를 쓴다.
        AddMesh(CrewBodyMeshLibrary.GetHood("Crew_Hood"), "Hood", head, Vector3.zero, Vector3.zero, Vector3.one, p.hood);
        AddMesh(CrewBodyMeshLibrary.GetHoodHem("Crew_HoodHem"), "HoodHem", head, Vector3.zero, Vector3.zero, Vector3.one, p.hood, false);
        return head;
    }

    // 얼굴 묶음 하나: 눈 그늘 + 가면 + 가면 끈 + 칠 무늬. 대원 생김새마다 하나씩 만든다.
    private static GameObject BuildFace(Transform head, CrewLook look, Palette p)
    {
        CrewBodyMeshLibrary.MaskShape shape = look.maskShape;
        if (string.IsNullOrEmpty(shape.id))
        {
            shape = CrewBodyMeshLibrary.HollowMask(); // 모양을 안 정한 생김새는 기본 가면
        }
        Transform face = CreatePivot("Face_" + look.id, head, Vector3.zero);
        Vector3 headRadius = CrewBodyMeshLibrary.HeadRadius;

        // 눈구멍 뒤 어두운 그늘 (뚫린 눈으로 속이 보이지 않는 섬뜩한 인상). 눈 모양 크기에 맞춘다
        float eyeX = headRadius.x * Mathf.Sin(shape.eyeAngle);
        float eyeZ = headRadius.z * Mathf.Cos(shape.eyeAngle) * 0.88f;
        Vector3 shadeSize = new Vector3(Mathf.Max(0.05f, shape.eyeHalfWidth * 0.26f), shape.eyeHalfHeight * 1.6f + 0.008f, 0.03f);
        for (int i = -1; i <= 1; i += 2)
        {
            AddPrimitive(PrimitiveType.Sphere, "EyeShade", face, new Vector3(i * eyeX, shape.eyeHeight, eyeZ), Vector3.zero, shadeSize, p.eyeShade, false);
        }

        // 깎은 나무 가면 (모양은 MaskShape 프리셋)
        Mesh mask = CrewBodyMeshLibrary.GetFaceMask("Crew_FaceMask_" + shape.id, shape, shape.bottom, shape.top, -1f, 1f, 0f, true, 0f, 64, 56);
        AddMesh(mask, "Mask", face, Vector3.zero, Vector3.zero, Vector3.one, p.mask);

        // 가면 끈: 머리 천에 딱 붙는 납작한 띠. 앞쪽은 가면 안쪽에 숨는다
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_UnitStrap", 1f, 0.008f, 40, 6), "MaskStrap", face,
            new Vector3(0f, shape.eyeHeight + 0.01f, -0.004f), Vector3.zero, new Vector3(headRadius.x * 1.03f, 1f, headRadius.z * 1.03f), p.leather, false);

        BuildMaskMark(face, look.mark, shape, p);
        return face.gameObject;
    }

    // 가면 위에 칠한 대원 무늬. 가면과 같은 곡면 계산으로 만들어 가면에 딱 붙는다.
    // 이마 문장은 쓰지 않는다 (예전 피드백: 이마 무늬가 어색했다). 모두 눈 주변에만 둔다.
    private static void BuildMaskMark(Transform face, MaskMark mark, CrewBodyMeshLibrary.MaskShape shape, Palette p)
    {
        float eye = shape.eyeHeight;
        float eyeHalf = shape.eyeHalfHeight;
        string suffix = "_" + shape.id;
        const float paintLift = 0.0015f; // 칠이 가면 표면 바로 위에 오게 (깜빡임 방지로 아주 조금 띄움)
        if (mark == MaskMark.EyeBand)
        {
            // 두 눈을 가로지르는 칠 띠
            Mesh band = CrewBodyMeshLibrary.GetFaceMask("Crew_MarkEyeBand" + suffix, shape, eye - eyeHalf - 0.002f, eye + eyeHalf + 0.002f, -0.8f, 0.8f, paintLift, false, 0f, 40, 4);
            AddMesh(band, "MarkEyeBand", face, Vector3.zero, Vector3.zero, Vector3.one, p.mark, false);
        }
        else if (mark == MaskMark.CheekLines)
        {
            // 눈 밑으로 흘러내린 눈물 자국 (좌우 한 줄씩). 짧은 반가면이면 가면 아래 끝에서 멈춘다
            float low = Mathf.Max(shape.bottom + 0.008f, -0.09f);
            float high = eye - eyeHalf - 0.004f;
            Mesh left = CrewBodyMeshLibrary.GetFaceMask("Crew_MarkTearL" + suffix, shape, low, high, -0.5f, -0.36f, paintLift, false, 0f, 3, 8);
            Mesh right = CrewBodyMeshLibrary.GetFaceMask("Crew_MarkTearR" + suffix, shape, low, high, 0.36f, 0.5f, paintLift, false, 0f, 3, 8);
            AddMesh(left, "MarkTear", face, Vector3.zero, Vector3.zero, Vector3.one, p.mark, false);
            AddMesh(right, "MarkTear", face, Vector3.zero, Vector3.zero, Vector3.one, p.mark, false);
        }
        else
        {
            // 한쪽 눈 둘레 고리 (비대칭이라 멀리서도 눈에 띈다)
            Mesh ring = CrewBodyMeshLibrary.GetFaceMask("Crew_MarkEyeRing" + suffix, shape, eye - eyeHalf * 1.9f, eye + eyeHalf * 1.9f, -0.95f, -0.02f, paintLift, false, 1.6f, 32, 20);
            AddMesh(ring, "MarkEyeRing", face, Vector3.zero, Vector3.zero, Vector3.one, p.mark, false);
        }
    }

    // ------------------------------------------------------------------ 배낭

    private static void BuildBackpack(Transform upperBody, Palette p)
    {
        Transform pack = CreatePivot("Backpack", upperBody, new Vector3(0f, 0f, 0f));

        // 나무 프레임: 세로 기둥 둘 + 가로대 둘. 짐을 묶는 원정대 배낭 (뒤에서 봐도 "짐꾼" 실루엣)
        for (int i = -1; i <= 1; i += 2)
        {
            AddPrimitive(PrimitiveType.Cylinder, "FramePole", pack, new Vector3(i * 0.17f, 0.2f, -0.17f), new Vector3(-3f, 0f, 0f), new Vector3(0.032f, 0.43f, 0.032f), p.frameWood);
        }
        AddPrimitive(PrimitiveType.Cylinder, "FrameBarLow", pack, new Vector3(0f, -0.15f, -0.18f), new Vector3(0f, 0f, 90f), new Vector3(0.028f, 0.18f, 0.028f), p.frameWood);
        AddPrimitive(PrimitiveType.Cylinder, "FrameBarHigh", pack, new Vector3(0f, 0.56f, -0.15f), new Vector3(0f, 0f, 90f), new Vector3(0.028f, 0.18f, 0.028f), p.frameWood);

        // 천 가방 (프레임에 묶인 큰 자루)
        Mesh sack = CrewBodyMeshLibrary.GetSweptTube("Crew_PackSack",
            new[] { new Vector3(0f, -0.08f, -0.25f), new Vector3(0f, 0.18f, -0.27f), new Vector3(0f, 0.46f, -0.26f) },
            new[] { new Vector2(0.16f, 0.11f), new Vector2(0.18f, 0.13f), new Vector2(0.16f, 0.11f) });
        AddMesh(sack, "Sack", pack, Vector3.zero, Vector3.zero, Vector3.one, p.pack);
        AddMesh(RoundedBox("RBox_PackPocket", 0.24f, 0.18f, 0.07f, 0.03f), "Pocket", pack, new Vector3(0f, 0.08f, -0.39f), Vector3.zero, Vector3.one, p.pack);
        AddMesh(RoundedBox("RBox_PackStrap", 0.27f, 0.03f, 0.04f, 0.008f), "PackStrap", pack, new Vector3(0f, 0.25f, -0.395f), Vector3.zero, Vector3.one, p.leather, false);

        // 원정대 문장: 주머니 뒤에 붙인 판. 뒤에서도 우리 편인지 알아본다. (Quad는 원래 -Z를 보므로 돌리지 않는다)
        AddPrimitive(PrimitiveType.Quad, "CrewEmblem", pack, new Vector3(0f, 0.1f, -0.427f), Vector3.zero, new Vector3(0.14f, 0.11f, 1f), p.emblem, false);

        // 침낭 (가방 위에 가로로) + 묶은 끈 (대원마다 색이 달라 뒤에서도 구분된다)
        AddPrimitive(PrimitiveType.Cylinder, "Bedroll", pack, new Vector3(0f, 0.64f, -0.25f), new Vector3(0f, 0f, 90f), new Vector3(0.16f, 0.2f, 0.16f), p.bedroll);
        for (int i = -1; i <= 1; i += 2)
        {
            AddPrimitive(PrimitiveType.Cylinder, "BedrollTie", pack, new Vector3(i * 0.11f, 0.64f, -0.25f), new Vector3(0f, 0f, 90f), new Vector3(0.168f, 0.01f, 0.168f), p.leather, false);
        }

        // 옆에 건 밧줄 꾸러미 (구멍이 옆을 보게)
        Mesh coil = ProceduralMeshLibrary.GetTorus("Torus_CrewRopeCoil", 0.11f, 0.03f, 24, 8);
        AddMesh(coil, "RopeCoil", pack, new Vector3(-0.22f, 0.15f, -0.25f), new Vector3(0f, 0f, 90f), Vector3.one, p.rope);

        // 꺼진 랜턴: 프레임 아래 고리(LanternHook)에 매달림. 고리가 기준점이라 걸을 때 고리를 중심으로 흔들린다 (CharacterSecondaryMotion).
        Transform lanternHook = CreatePivot("LanternHook", pack, new Vector3(0.21f, -0.12f, -0.23f));
        Transform lantern = CreatePivot("Lantern", lanternHook, new Vector3(0f, -0.08f, 0f));
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_LanternHandle", 0.03f, 0.004f, 16, 6), "LanternHandle", lanternHook, new Vector3(0f, -0.015f, 0f), new Vector3(90f, 0f, 0f), Vector3.one, p.metal, false);
        AddPrimitive(PrimitiveType.Cylinder, "LanternGlass", lantern, Vector3.zero, Vector3.zero, new Vector3(0.08f, 0.055f, 0.08f), p.lanternGlass, false);
        AddPrimitive(PrimitiveType.Cylinder, "LanternCap", lantern, new Vector3(0f, 0.07f, 0f), Vector3.zero, new Vector3(0.095f, 0.015f, 0.095f), p.metal, false);
        AddPrimitive(PrimitiveType.Cylinder, "LanternBase", lantern, new Vector3(0f, -0.06f, 0f), Vector3.zero, new Vector3(0.09f, 0.01f, 0.09f), p.metal, false);

        // 얼음도끼: 가방 오른쪽에 비스듬히 꽂음
        Transform axe = CreatePivot("IceAxe", pack, new Vector3(0.14f, 0.32f, -0.35f));
        axe.localRotation = Quaternion.Euler(8f, 0f, -14f);
        AddPrimitive(PrimitiveType.Cylinder, "Shaft", axe, Vector3.zero, Vector3.zero, new Vector3(0.03f, 0.34f, 0.03f), p.frameWood);
        AddMesh(RoundedBox("RBox_CrewAxeHead", 0.24f, 0.035f, 0.025f, 0.008f), "AxeHead", axe, new Vector3(0f, 0.34f, 0f), Vector3.zero, Vector3.one, p.metal);
    }

    // ------------------------------------------------------------------ 팔

    private static Transform BuildArm(string name, Transform upperBody, float side, Palette p)
    {
        Transform arm = CreatePivot(name, upperBody, new Vector3(side * ShoulderWidth, ShoulderHeight, 0f));
        string id = side < 0f ? "L" : "R";

        // 소매: 어깨 → 팔꿈치(살짝 바깥·앞) → 손목. 팔꿈치가 조금 굽어 있어 막대처럼 뻣뻣해 보이지 않는다.
        Mesh sleeve = CrewBodyMeshLibrary.GetSweptTube("Crew_Sleeve_" + id,
            new[] { new Vector3(0f, 0f, 0f), new Vector3(side * 0.05f, -0.28f, -0.01f), new Vector3(side * 0.06f, -0.52f, 0.05f) },
            new[] { new Vector2(0.078f, 0.078f), new Vector2(0.064f, 0.064f), new Vector2(0.058f, 0.058f) });
        AddMesh(sleeve, "Sleeve", arm, Vector3.zero, Vector3.zero, Vector3.one, p.coat);
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_SleeveCuff", 0.06f, 0.016f, 20, 6), "SleeveCuff", arm, new Vector3(side * 0.06f, -0.51f, 0.05f), new Vector3(-10f, 0f, 0f), Vector3.one, p.patch, false);

        // 장갑: 손바닥 덩어리 + 엄지 (손이 공처럼 보이지 않게 납작하고 길쭉하게)
        AddPrimitive(PrimitiveType.Sphere, "Glove", arm, new Vector3(side * 0.065f, -0.6f, 0.06f), new Vector3(-10f, 0f, 0f), new Vector3(0.07f, 0.12f, 0.09f), p.glove);
        AddPrimitive(PrimitiveType.Sphere, "Thumb", arm, new Vector3(side * 0.045f, -0.575f, 0.1f), new Vector3(-30f, 0f, 0f), new Vector3(0.035f, 0.06f, 0.035f), p.glove, false);
        return arm;
    }

    // ------------------------------------------------------------------ 머티리얼

    private static Palette CreatePalette(CrewLook look)
    {
        Texture2D grain = ProceduralTextureLibrary.GetGrain();
        Texture2D emblem = ProceduralTextureLibrary.GetCrewEmblem();
        string f = MaterialFolder;
        string id = look.id;

        // 천은 사진 질감(canvas)에 색을 곱한다 → 실제 천 결이 보인다. 가죽·나무·밧줄도 사진 질감.
        Palette p = new Palette
        {
            coat = Photo(f, "M_Crew_Coat_" + id, "canvas", look.coatColor, 0.05f, 2f),
            mark = Photo(f, "M_Crew_Mark_" + id, "canvas", look.markColor, 0.05f, 2f),
            hood = Photo(f, "M_Crew_Hood_" + id, "canvas", look.hoodColor, 0.05f, 2f),
            patch = Photo(f, "M_Crew_Patch_" + id, "canvas", look.patchColor, 0.05f, 2f),
            bedroll = Photo(f, "M_Crew_Bedroll_" + id, "canvas", look.bedrollColor, 0.05f, 2f),
        };

        // 모든 대원이 같이 쓰는 것
        p.pants = Photo(f, "M_Crew_Pants", "canvas", Hex("#4A4640"), 0.05f, 2f);
        p.boot = Photo(f, "M_Crew_Boot", "leather", Hex("#6A5A50"), 0.25f, 1f);
        p.sole = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Sole", Hex("#221C18"), 0.1f, null);
        p.leather = Photo(f, "M_Crew_Leather", "leather", Hex("#C8A890"), 0.3f, 1f);
        p.glove = Photo(f, "M_Crew_Glove", "leather", Hex("#A08878"), 0.2f, 1f);
        p.skin = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Skin", Hex("#8A6450"), 0.2f, null);
        // 가면: 밝은 나무색(멀리서도 얼굴이 읽히게). 고운 나뭇결 무늬.
        p.mask = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Mask", Hex("#CDB898"), 0.25f, grain);
        p.eyeShade = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_EyeShade", Hex("#120E0C"), 0f, null);
        p.brass = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Brass", Hex("#A8884E"), 0.5f, null);
        p.pack = Photo(f, "M_Crew_Pack", "canvas", Hex("#8E7A5C"), 0.05f, 2f);
        p.rope = Photo(f, "M_Crew_Rope", "rope", Hex("#E0D0B0"), 0.05f, 3f);
        p.canteen = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Canteen", Hex("#4E5A50"), 0.45f, null);
        p.frameWood = Photo(f, "M_Crew_FrameWood", "weathered-wood", Hex("#B8A088"), 0.1f, 1f);
        p.metal = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Metal", Hex("#6E6A66"), 0.55f, null);
        p.lanternGlass = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_LanternGlass", Hex("#8A6A3A"), 0.7f, null);
        p.emblem = EditorAssetUtility.CreateOrLoadCutoutMaterial(f, "M_Crew_Emblem", emblem);

        p.metal.SetFloat("_Metallic", 0.7f);
        p.brass.SetFloat("_Metallic", 0.7f);
        return p;
    }

    private static Material Photo(string folder, string name, string textureSet, Color tint, float smoothness, float tiling)
    {
        return EditorAssetUtility.CreateOrLoadPhotoMaterial(folder, name, textureSet, tint, smoothness, tiling, 0.8f);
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
