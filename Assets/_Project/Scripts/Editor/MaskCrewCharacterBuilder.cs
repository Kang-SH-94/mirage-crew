// =============================================================================
// MaskCrewCharacterBuilder.cs  (에디터 전용)
// 역할: "가면 원정대" 대원 한 명의 모양을 조각(몸통, 머리, 팔, 다리, 배낭, 장비)으로 조립하고
//       팔다리를 움직이는 CharacterLimbAnimator를 붙여 연결한다.
// 사용법: TestMapBuilder가 플레이어를 만들 때 MaskCrewCharacterBuilder.Build(플레이어, 생김새)를 부른다.
//
// 체형 기준 (CLAUDE.md 11번, 승인된 시안 art-mock/body-poses-v2.png):
//   키 약 2m, 머리(가면) 약 3개 키, 통통한 몸통, 큰 가면, 허벅지 중간까지 오는 조금 긴 팔.
//
// 모든 크기는 미터 단위이고 "발바닥 = 0" 기준이다. 숫자를 고친 뒤 Build Test Map을 다시 누르면 반영된다.
// 유니티 기본 도형 크기: 구(Sphere) 지름 1, 캡슐(Capsule) 높이 2·지름 1, 원기둥(Cylinder) 높이 2·지름 1.
// =============================================================================
using UnityEngine;
using UnityEngine.Rendering;

public static class MaskCrewCharacterBuilder
{
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Character";

    // 카메라 벽 검사에서 캐릭터 조각을 빼려고 "Ignore Raycast"(2번) 레이어에 둔다.
    private const int IgnoreRaycastLayer = 2;

    // 허리 높이. 다리는 여기에 매달리고, 허리 위(몸통·머리·팔·배낭)는 여기서 기울어진다.
    private const float HipHeight = 0.44f;

    /// <summary>가면 장식 종류. 멀리서도 실루엣으로 누군지 알아보게 해 준다.</summary>
    public enum MaskOrnament { None, Ears, Horns, SunCrest }

    /// <summary>대원마다 다른 생김새(색과 장식).</summary>
    public struct CrewLook
    {
        public string id;            // 머티리얼 이름에 붙는 구분자 (예: "Coral")
        public Color bodyColor;      // 윗옷
        public Color rimColor;       // 가면 테두리·스카프 (대원 색). 신기루용 연보라는 쓰지 않는다
        public Color hoodColor;      // 두건
        public Color patchColor;     // 덧댄 천·소매
        public Color bedrollColor;   // 배낭 위 침낭
        public MaskOrnament ornament;
    }

    /// <summary>첫 번째 대원(산호색, 귀 장식). 시안의 빨간 대원.</summary>
    public static CrewLook CoralCrew()
    {
        return new CrewLook
        {
            id = "Coral",
            bodyColor = Hex("#E79A8A"),
            rimColor = Hex("#E8A598"),
            hoodColor = Hex("#D9C4AE"),
            patchColor = Hex("#D9B38F"),
            bedrollColor = Hex("#9DB7C9"),
            ornament = MaskOrnament.Ears,
        };
    }

    // 여러 조각이 같이 쓰는 머티리얼 묶음
    private class Palette
    {
        public Material body, rim, hood, patch, bedroll;
        public Material pants, boot, sole, leather, glove, mask, ink, eyeShine, brass;
        public Material pack, packFlap, rope, canteen, wood, metal, emblem;
    }

    /// <summary>
    /// player 아래에 "Visual" 묶음을 만들고 캐릭터를 조립한다.
    /// visualOffsetY: 플레이어 기준점에서 발바닥까지의 높이 (CharacterController 가운데가 기준이면 -키/2).
    /// </summary>
    public static CharacterLimbAnimator Build(Transform player, CrewLook look, float visualOffsetY)
    {
        Palette palette = CreatePalette(look);

        Transform visual = CreatePivot("Visual", player, new Vector3(0f, visualOffsetY, 0f));

        Transform leftLeg = BuildLeg("LeftLeg", visual, -1f, palette);
        Transform rightLeg = BuildLeg("RightLeg", visual, 1f, palette);

        Transform upperBody = CreatePivot("UpperBody", visual, new Vector3(0f, HipHeight, 0f));
        BuildTorso(upperBody, palette);
        Transform head = BuildHead(upperBody, look, palette);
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
        return animator;
    }

    // ------------------------------------------------------------------ 몸 조각

    // side: 왼쪽 -1, 오른쪽 +1
    private static Transform BuildLeg(string name, Transform visual, float side, Palette p)
    {
        Transform leg = CreatePivot(name, visual, new Vector3(side * 0.19f, HipHeight, 0f));
        // 짧고 굵은 다리 (캡슐 반지름 0.135, 전체 길이 0.39)
        AddPrimitive(PrimitiveType.Capsule, "Thigh", leg, new Vector3(0f, -0.17f, 0f), Vector3.zero, new Vector3(0.27f, 0.195f, 0.27f), p.pants);
        AddMesh(RoundedBox("RBox_Boot", 0.27f, 0.16f, 0.36f, 0.05f), "Boot", leg, new Vector3(0f, -0.34f, 0.05f), Vector3.zero, Vector3.one, p.boot);
        AddMesh(RoundedBox("RBox_Sole", 0.28f, 0.05f, 0.37f, 0.02f), "Sole", leg, new Vector3(0f, -0.42f, 0.05f), Vector3.zero, Vector3.one, p.sole);
        return leg;
    }

    private static void BuildTorso(Transform upperBody, Palette p)
    {
        // 통통한 몸통: 반지름 0.4 캡슐을 옆으로 조금 넓힌다.
        AddPrimitive(PrimitiveType.Capsule, "Torso", upperBody, new Vector3(0f, 0.42f, 0f), Vector3.zero, new Vector3(0.864f, 0.5f, 0.76f), p.body);
        AddMesh(RoundedBox("RBox_Patch", 0.16f, 0.16f, 0.02f, 0.01f), "Patch", upperBody, new Vector3(-0.2f, 0.3f, 0.355f), new Vector3(0f, -25f, 0f), Vector3.one, p.patch);

        // 허리띠, 버클, 주머니
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_Belt", 0.42f, 0.035f, 32, 8), "Belt", upperBody, new Vector3(0f, 0.22f, 0f), Vector3.zero, new Vector3(1.03f, 1f, 0.92f), p.leather);
        AddMesh(RoundedBox("RBox_Buckle", 0.11f, 0.09f, 0.03f, 0.01f), "Buckle", upperBody, new Vector3(0f, 0.22f, 0.38f), Vector3.zero, Vector3.one, p.brass, false);
        AddMesh(RoundedBox("RBox_Pouch", 0.17f, 0.16f, 0.10f, 0.03f), "Pouch", upperBody, new Vector3(0.33f, 0.16f, 0.24f), new Vector3(0f, 45f, 0f), Vector3.one, p.leather);

        // 목에 두른 스카프 (대원 색)
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_Scarf", 0.27f, 0.08f, 24, 10), "Scarf", upperBody, new Vector3(0f, 0.8f, 0f), Vector3.zero, Vector3.one, p.rim);
    }

    private static Transform BuildHead(Transform upperBody, CrewLook look, Palette p)
    {
        Transform head = CreatePivot("Head", upperBody, new Vector3(0f, 1.17f, 0f));

        // 두건 (뒤통수) + 큰 흰 가면 (앞)
        AddPrimitive(PrimitiveType.Sphere, "Hood", head, new Vector3(0f, 0f, -0.05f), Vector3.zero, Vector3.one * 0.8f, p.hood);
        AddPrimitive(PrimitiveType.Sphere, "Mask", head, new Vector3(0f, 0f, 0.28f), Vector3.zero, new Vector3(0.703f, 0.814f, 0.311f), p.mask);

        // 가면 테두리: 눕힌 도넛을 세워서(X축 90도) 가면 가장자리에 두른다. 세로로 1.17배 길게.
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_MaskRim", 0.35f, 0.03f, 48, 10), "MaskRim", head, new Vector3(0f, 0f, 0.32f), new Vector3(90f, 0f, 0f), new Vector3(1f, 1f, 1.17f), p.rim);

        // 눈 두 개 + 반짝임 (작은 조각은 그림자를 끄면 그리는 비용이 줄어든다)
        for (int i = -1; i <= 1; i += 2)
        {
            AddPrimitive(PrimitiveType.Sphere, i < 0 ? "LeftEye" : "RightEye", head, new Vector3(i * 0.135f, 0f, 0.43f), Vector3.zero, new Vector3(0.168f, 0.147f, 0.056f), p.ink, false);
            AddPrimitive(PrimitiveType.Sphere, "EyeShine", head, new Vector3(i * 0.135f + 0.025f, 0.03f, 0.455f), Vector3.zero, Vector3.one * 0.032f, p.eyeShine, false);
        }
        AddMesh(ProceduralMeshLibrary.GetCone("Cone_Nose", 0.035f, 0.1f, 10), "Nose", head, new Vector3(0f, -0.08f, 0.44f), new Vector3(90f, 0f, 0f), Vector3.one, p.mask, false);

        BuildOrnament(head, look.ornament, p);
        return head;
    }

    private static void BuildOrnament(Transform head, MaskOrnament ornament, Palette p)
    {
        if (ornament == MaskOrnament.Ears)
        {
            Mesh ear = ProceduralMeshLibrary.GetCone("Cone_Ear", 0.12f, 0.3f, 12);
            Mesh innerEar = ProceduralMeshLibrary.GetCone("Cone_EarInner", 0.06f, 0.16f, 12);
            for (int i = -1; i <= 1; i += 2)
            {
                // 왼쪽 귀(-x)는 Z축 +20도로 바깥으로 기울인다.
                Vector3 tilt = new Vector3(0f, 0f, -i * 20f);
                AddMesh(ear, "Ear", head, new Vector3(i * 0.25f, 0.4f, 0.18f), tilt, new Vector3(1f, 1f, 0.5f), p.mask);
                AddMesh(innerEar, "EarInner", head, new Vector3(i * 0.25f, 0.38f, 0.22f), tilt, new Vector3(1f, 1f, 0.4f), p.rim, false);
            }
        }
        else if (ornament == MaskOrnament.Horns)
        {
            Mesh horn = ProceduralMeshLibrary.GetCone("Cone_Horn", 0.06f, 0.36f, 12);
            for (int i = -1; i <= 1; i += 2)
            {
                AddMesh(horn, "Horn", head, new Vector3(i * 0.3f, 0.36f, 0.05f), new Vector3(-15f, 0f, -i * 40f), Vector3.one, p.mask);
            }
        }
        else if (ornament == MaskOrnament.SunCrest)
        {
            // 가면 위쪽 가장자리를 따라 짧은 원뿔 9개를 부채꼴로 세운다.
            Mesh ray = ProceduralMeshLibrary.GetCone("Cone_SunRay", 0.05f, 0.2f, 8);
            for (int k = 0; k < 9; k++)
            {
                float angle = Mathf.PI * (0.1f + 0.8f * k / 8f);
                Vector3 position = new Vector3(Mathf.Cos(angle) * 0.42f, Mathf.Sin(angle) * 0.48f, 0.2f);
                float rollDegrees = angle * Mathf.Rad2Deg - 90f;
                AddMesh(ray, "SunRay", head, position, new Vector3(0f, 0f, rollDegrees), new Vector3(1f, 1f, 0.5f), p.rim);
            }
        }
    }

    private static void BuildBackpack(Transform upperBody, Palette p)
    {
        Transform pack = CreatePivot("Backpack", upperBody, new Vector3(0f, 0.5f, -0.5f));
        AddMesh(RoundedBox("RBox_Pack", 0.62f, 0.7f, 0.36f, 0.12f), "Sack", pack, Vector3.zero, Vector3.zero, Vector3.one, p.pack);
        AddMesh(RoundedBox("RBox_PackFlap", 0.64f, 0.24f, 0.38f, 0.08f), "Flap", pack, new Vector3(0f, 0.28f, 0.01f), Vector3.zero, Vector3.one, p.packFlap);

        // 원정대 문장: 배낭 덮개 뒤쪽에 붙인 사각 판(Quad). Quad는 원래 -z(뒤)쪽을 향해 보이므로 돌릴 필요가 없다.
        AddPrimitive(PrimitiveType.Quad, "CrewEmblem", pack, new Vector3(0f, 0.25f, -0.2f), Vector3.zero, new Vector3(0.2f, 0.15f, 1f), p.emblem, false);

        // 침낭 (배낭 위에 가로로)
        AddPrimitive(PrimitiveType.Cylinder, "Bedroll", pack, new Vector3(0f, 0.48f, 0.02f), new Vector3(0f, 0f, 90f), new Vector3(0.26f, 0.36f, 0.26f), p.bedroll);
        // 옆에 건 밧줄 꾸러미 (구멍이 옆을 보게 Z축 90도)
        Mesh coil = ProceduralMeshLibrary.GetTorus("Torus_RopeCoil", 0.17f, 0.04f, 24, 8);
        AddMesh(coil, "RopeCoil", pack, new Vector3(0.35f, -0.05f, 0f), new Vector3(0f, 0f, 90f), Vector3.one, p.rope);
        AddMesh(coil, "RopeCoil2", pack, new Vector3(0.38f, -0.05f, 0f), new Vector3(0f, 0f, 90f), Vector3.one * 0.85f, p.rope);
        // 반대쪽 수통
        AddPrimitive(PrimitiveType.Cylinder, "Canteen", pack, new Vector3(-0.35f, -0.12f, 0.02f), new Vector3(0f, 0f, 90f), new Vector3(0.2f, 0.065f, 0.2f), p.canteen);
        // 지도 통 (비스듬히 꽂음)
        AddPrimitive(PrimitiveType.Cylinder, "MapTube", pack, new Vector3(-0.22f, 0.33f, -0.12f), new Vector3(0f, 0f, 20f), new Vector3(0.11f, 0.35f, 0.11f), p.patch);
        // 얼음도끼: 자루 + 머리
        Transform axe = CreatePivot("IceAxe", pack, new Vector3(0.2f, 0.2f, -0.2f));
        axe.localRotation = Quaternion.Euler(0f, 0f, -17f);
        AddPrimitive(PrimitiveType.Cylinder, "Shaft", axe, Vector3.zero, Vector3.zero, new Vector3(0.048f, 0.425f, 0.048f), p.wood);
        AddMesh(RoundedBox("RBox_AxeHead", 0.34f, 0.06f, 0.04f, 0.015f), "AxeHead", axe, new Vector3(0f, 0.42f, 0f), Vector3.zero, Vector3.one, p.metal);
    }

    private static Transform BuildArm(string name, Transform upperBody, float side, Palette p)
    {
        Transform arm = CreatePivot(name, upperBody, new Vector3(side * 0.5f, 0.68f, 0f));
        // 허벅지 중간까지 오는 조금 긴 팔 (전체 길이 약 0.72m)
        AddPrimitive(PrimitiveType.Capsule, "UpperArm", arm, new Vector3(0f, -0.3f, 0f), Vector3.zero, new Vector3(0.21f, 0.315f, 0.21f), p.body);
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_Cuff", 0.105f, 0.026f, 20, 8), "Cuff", arm, new Vector3(0f, -0.5f, 0f), Vector3.zero, Vector3.one, p.patch, false);
        AddPrimitive(PrimitiveType.Sphere, "Glove", arm, new Vector3(0f, -0.6f, 0f), Vector3.zero, Vector3.one * 0.23f, p.glove);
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
            body = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Body_" + id, look.bodyColor, 0.1f, fabric),
            rim = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Rim_" + id, look.rimColor, 0.15f, null),
            hood = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Hood_" + id, look.hoodColor, 0.08f, fabric),
            patch = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Patch_" + id, look.patchColor, 0.08f, fabric),
            bedroll = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Bedroll_" + id, look.bedrollColor, 0.08f, fabric),
        };

        // 모든 대원이 같이 쓰는 색
        p.pants = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Pants", Hex("#8F8AA8"), 0.08f, fabric);
        p.boot = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Boot", Hex("#7A6458"), 0.15f, grain);
        p.sole = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Sole", Hex("#5E4C45"), 0.1f, null);
        p.leather = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Leather", Hex("#B98A68"), 0.2f, grain);
        p.glove = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Glove", Hex("#9C7A62"), 0.15f, grain);
        p.mask = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Mask", Hex("#F6F0E4"), 0.25f, grain);
        p.ink = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_EyeInk", Hex("#4A4060"), 0.4f, null);
        p.eyeShine = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_EyeShine", Color.white, 0.6f, null);
        p.brass = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Brass", Hex("#D8C48A"), 0.45f, null);
        p.pack = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Pack", Hex("#B78F6A"), 0.08f, fabric);
        p.packFlap = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_PackFlap", Hex("#A57F5D"), 0.08f, fabric);
        p.rope = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Rope", Hex("#D6C39A"), 0.05f, fabric);
        p.canteen = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Canteen", Hex("#9DB7C9"), 0.45f, null);
        p.wood = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Wood", Hex("#A2826B"), 0.15f, grain);
        p.metal = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_Metal", Hex("#C5C1CC"), 0.55f, null);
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
