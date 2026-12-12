// =============================================================================
// MaskCrewCharacterBuilder.cs  (에디터 전용)
// 역할: "가면 원정대" 대원 한 명의 모양(몸, 옷, 깎은 나무 가면, 나무 프레임 배낭과 장비)을 만들고
//       팔다리를 움직이는 CharacterLimbAnimator를 붙여 연결한다.
// 사용법: TestMapBuilder가 플레이어를 만들 때 MaskCrewCharacterBuilder.Build(플레이어, 생김새, 발 높이)를 부른다.
//
// 체형 기준 (CLAUDE.md 11번, 시안 art-mock/explore-*.png 이후 재디자인):
//   키 약 1.85m, 머리 약 6개 키. 인형처럼 조각을 붙이지 않고, 몸·팔·다리를 이음매 없는 관(CrewBodyMeshLibrary)으로 만든다.
//   컨셉: 신기루를 쫓는 "측량 탐험대". 챙 넓은 가죽 모자(띠 위에 황동 고글), 머리 천, 먼지막이 어깨 망토,
//   허벅지 위까지 오는 긴 재킷, 정강이 각반과 튼튼한 장화, 얼굴을 덮는 깎은 나무 가면(밝은 나무색), 조금 긴 팔.
//   가면은 머리 천보다 앞에만 있고, 천·끈·모자가 가면을 뚫고 나오지 않게 위치를 맞췄다.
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
        public Color wrapColor;      // 머리 천·어깨 망토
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
            wrapColor = Hex("#6E3C2C"),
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
            wrapColor = Hex("#3E4C50"),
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
            wrapColor = Hex("#6E5634"),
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
            wrapColor = Hex("#4A503A"),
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
        public Material coat, mark, wrap, patch, bedroll;
        public Material pants, boot, sole, leather, glove, skin, mask, eyeShade, brass;
        public Material pack, rope, canteen, frameWood, metal, emblem, lanternGlass, hat, lens;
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
        System.Collections.Generic.List<Renderer> wrap = new System.Collections.Generic.List<Renderer>();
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
            else if (material == first.wrap) wrap.Add(renderer);
            else if (material == first.patch) patch.Add(renderer);
            else if (material == first.bedroll) bedroll.Add(renderer);
        }

        Material[] coatByLook = new Material[palettes.Length];
        Material[] markByLook = new Material[palettes.Length];
        Material[] wrapByLook = new Material[palettes.Length];
        Material[] patchByLook = new Material[palettes.Length];
        Material[] bedrollByLook = new Material[palettes.Length];
        for (int i = 0; i < palettes.Length; i++)
        {
            coatByLook[i] = palettes[i].coat;
            markByLook[i] = palettes[i].mark;
            wrapByLook[i] = palettes[i].wrap;
            patchByLook[i] = palettes[i].patch;
            bedrollByLook[i] = palettes[i].bedroll;
        }

        CrewAppearance appearance = visual.gameObject.AddComponent<CrewAppearance>();
        EditorAssetUtility.SetReferenceArray(appearance, "faceVariants", faces);
        EditorAssetUtility.SetReferenceArray(appearance, "coatRenderers", coat.ToArray());
        EditorAssetUtility.SetReferenceArray(appearance, "markRenderers", mark.ToArray());
        EditorAssetUtility.SetReferenceArray(appearance, "wrapRenderers", wrap.ToArray());
        EditorAssetUtility.SetReferenceArray(appearance, "patchRenderers", patch.ToArray());
        EditorAssetUtility.SetReferenceArray(appearance, "bedrollRenderers", bedroll.ToArray());
        EditorAssetUtility.SetReferenceArray(appearance, "coatByLook", coatByLook);
        EditorAssetUtility.SetReferenceArray(appearance, "markByLook", markByLook);
        EditorAssetUtility.SetReferenceArray(appearance, "wrapByLook", wrapByLook);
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
            new[] { new Vector2(0.1f, 0.104f), new Vector2(0.096f, 0.1f), new Vector2(0.074f, 0.056f) });
        AddMesh(boot, "Boot", leg, Vector3.zero, Vector3.zero, Vector3.one, p.boot);
        AddMesh(RoundedBox("RBox_CrewSole", 0.155f, 0.04f, 0.31f, 0.012f), "Sole", leg, new Vector3(side * 0.015f, -0.932f, 0.05f), Vector3.zero, Vector3.one, p.sole);
        // 장화 위로 접힌 바지 끝
        // 정강이에 감은 각반(천 띠) 네 줄: 오래 걷는 탐험대 느낌
        for (int k = 0; k < 4; k++)
        {
            AddMesh(ProceduralMeshLibrary.GetTorus("Torus_Puttee" + k, 0.094f - k * 0.002f, 0.016f, 20, 6), "Puttee", leg,
                new Vector3(side * 0.015f, -0.66f + k * 0.055f, 0.01f), new Vector3(6f - k * 4f, 0f, 0f), Vector3.one, p.patch, false);
        }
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

        // 배낭 어깨끈 (가슴 앞으로 내려와 허리띠에 걸린다)
        for (int i = -1; i <= 1; i += 2)
        {
            // 어깨끈 윗부분: 가방 위 → 어깨 위(망토 위로) → 가슴 앞 망토 끝까지. 몸에 붙어 지나가게 망토 표면 바로 바깥을 따라간다
            Mesh strap = CrewBodyMeshLibrary.GetSweptTube(i < 0 ? "Crew_PackStrapL" : "Crew_PackStrapR",
                new[] { new Vector3(i * 0.12f, 0.5f, -0.17f), new Vector3(i * 0.12f, 0.6f, -0.08f), new Vector3(i * 0.12f, 0.61f, 0f), new Vector3(i * 0.115f, 0.57f, 0.09f),
                        new Vector3(i * 0.11f, 0.5f, 0.168f), new Vector3(i * 0.105f, 0.4f, 0.195f), new Vector3(i * 0.1f, 0.36f, 0.2f) },
                new[] { new Vector2(0.026f, 0.01f), new Vector2(0.026f, 0.01f), new Vector2(0.026f, 0.01f), new Vector2(0.026f, 0.01f),
                        new Vector2(0.026f, 0.01f), new Vector2(0.026f, 0.01f), new Vector2(0.026f, 0.01f) });
            AddMesh(strap, "Strap", upperBody, Vector3.zero, Vector3.zero, Vector3.one, p.leather, false);
            // 어깨끈 아랫부분: 망토 아래 가슴에 붙어 허리띠까지
            Mesh lowerStrap = CrewBodyMeshLibrary.GetSweptTube(i < 0 ? "Crew_ChestStrapL" : "Crew_ChestStrapR",
                new[] { new Vector3(i * 0.1f, 0.36f, 0.128f), new Vector3(i * 0.1f, 0.2f, 0.123f), new Vector3(i * 0.11f, 0.06f, 0.13f) },
                new[] { new Vector2(0.026f, 0.01f), new Vector2(0.026f, 0.01f), new Vector2(0.026f, 0.01f) });
            AddMesh(lowerStrap, "Strap", upperBody, Vector3.zero, Vector3.zero, Vector3.one, p.leather, false);
        }

        // 어깨 망토: 먼지·모래를 막는 짧은 천. 어깨를 덮어 실루엣을 넓고 묵직하게 만든다 (머리 천과 같은 색).
        Mesh cape = CrewBodyMeshLibrary.GetSweptTube("Crew_ShoulderCape",
            new[] { new Vector3(0f, 0.6f, -0.005f), new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0.36f, -0.01f) },
            new[] { new Vector2(0.1f, 0.095f), new Vector2(0.25f, 0.17f), new Vector2(0.29f, 0.2f) }, false);
        AddMesh(cape, "ShoulderCape", upperBody, Vector3.zero, Vector3.zero, Vector3.one, p.wrap);

        // 목도리 (대원 색): 목을 두툼하게 감싼다. 머리가 돌아도 목도리는 몸에 붙어 있다.
        Mesh scarf = CrewBodyMeshLibrary.GetSweptTube("Crew_Scarf",
            new[] { new Vector3(0f, 0.53f, 0.01f), new Vector3(0f, 0.61f, 0f) },
            new[] { new Vector2(0.14f, 0.125f), new Vector2(0.115f, 0.105f) });
        AddMesh(scarf, "Scarf", upperBody, Vector3.zero, Vector3.zero, Vector3.one, p.mark);
    }

    // ------------------------------------------------------------------ 머리

    private static Transform BuildHead(Transform upperBody, Palette p)
    {
        Transform head = CreatePivot("Head", upperBody, new Vector3(0f, HeadHeight, 0f));

        // 머리 천: 머리 전체를 감싼 천. 가면은 이 표면을 그대로 따라가며 붙는다 (CrewBodyMeshLibrary.HeadRadius).
        // 예전처럼 판 모양 가면을 앞에 세우면 옆에서 떠 보이고 천·끈과 겹쳐서, 머리와 가면을 같은 타원체 기준으로 맞췄다.
        Vector3 headRadius = CrewBodyMeshLibrary.HeadRadius;
        AddPrimitive(PrimitiveType.Sphere, "HeadWrap", head, Vector3.zero, Vector3.zero, headRadius * 2f, p.wrap);
        // 목 (천으로 감쌈): 머리와 목도리 사이 틈을 메운다
        Mesh neck = CrewBodyMeshLibrary.GetSweptTube("Crew_Neck",
            new[] { new Vector3(0f, -0.22f, -0.01f), new Vector3(0f, -0.1f, -0.015f) },
            new[] { new Vector2(0.07f, 0.068f), new Vector2(0.085f, 0.085f) }, false);
        AddMesh(neck, "Neck", head, Vector3.zero, Vector3.zero, Vector3.one, p.wrap);
        // 뒷목 햇빛 가리개: 모자 아래에서 어깨로 늘어뜨린 천. 옆·뒤에서 모자와 몸이 자연스럽게 이어진다 (얼굴 쪽은 열림)
        Mesh curtain = CrewBodyMeshLibrary.GetSweptTube("Crew_NeckCurtain",
            new[] { new Vector3(0f, 0.07f, -0.01f), new Vector3(0f, -0.05f, -0.035f), new Vector3(0f, -0.16f, -0.06f) },
            new[] { new Vector2(0.108f, 0.122f), new Vector2(0.112f, 0.128f), new Vector2(0.122f, 0.13f) }, false, true);
        AddMesh(curtain, "NeckCurtain", head, Vector3.zero, Vector3.zero, Vector3.one, p.wrap);

        BuildHat(head, p);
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

    // 챙 넓은 가죽 모자 + 모자 띠(대원 색) + 띠 위에 올려 둔 황동 고글.
    // 모자 바닥은 머리 천 윗부분을 덮고, 챙은 가면 윗선(MaskShape.top, 모든 모양 0.07)보다 위에 있어 가면과 겹치지 않는다.
    private static void BuildHat(Transform head, Palette p)
    {
        Transform hat = CreatePivot("Hat", head, new Vector3(0f, 0.09f, -0.005f));
        hat.localRotation = Quaternion.Euler(-5f, 0f, 0f); // 챙 앞이 살짝 내려가게
        AddPrimitive(PrimitiveType.Cylinder, "Brim", hat, Vector3.zero, Vector3.zero, new Vector3(0.4f, 0.007f, 0.42f), p.hat);
        Mesh crown = CrewBodyMeshLibrary.GetSweptTube("Crew_HatCrown",
            new[] { new Vector3(0f, 0f, 0f), new Vector3(0f, 0.075f, 0f), new Vector3(0f, 0.125f, 0.004f) },
            new[] { new Vector2(0.098f, 0.11f), new Vector2(0.095f, 0.106f), new Vector2(0.066f, 0.074f) });
        AddMesh(crown, "Crown", hat, Vector3.zero, Vector3.zero, Vector3.one, p.hat);
        AddMesh(ProceduralMeshLibrary.GetTorus("Torus_UnitHatBand", 1f, 0.014f, 40, 6), "HatBand", hat, new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(0.099f, 1f, 0.111f), p.mark, false);

        for (int i = -1; i <= 1; i += 2)
        {
            Vector3 lensPosition = new Vector3(i * 0.04f, 0.052f, 0.104f);
            AddMesh(ProceduralMeshLibrary.GetTorus("Torus_GoggleRim", 0.03f, 0.008f, 16, 6), "GoggleRim", hat, lensPosition, new Vector3(78f, 0f, 0f), Vector3.one, p.brass, false);
            AddPrimitive(PrimitiveType.Sphere, "GoggleLens", hat, lensPosition + new Vector3(0f, 0f, 0.001f), new Vector3(78f, 0f, 0f), new Vector3(0.05f, 0.011f, 0.05f), p.lens, false);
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
        AddPrimitive(PrimitiveType.Cylinder, "Bedroll", pack, new Vector3(0f, 0.64f, -0.23f), new Vector3(0f, 0f, 90f), new Vector3(0.16f, 0.2f, 0.16f), p.bedroll);
        for (int i = -1; i <= 1; i += 2)
        {
            AddPrimitive(PrimitiveType.Cylinder, "BedrollTie", pack, new Vector3(i * 0.11f, 0.64f, -0.23f), new Vector3(0f, 0f, 90f), new Vector3(0.168f, 0.01f, 0.168f), p.leather, false);
        }

        // 옆에 건 밧줄 꾸러미 (구멍이 옆을 보게)
        Mesh coil = ProceduralMeshLibrary.GetTorus("Torus_CrewRopeCoil", 0.11f, 0.03f, 24, 8);
        AddMesh(coil, "RopeCoil", pack, new Vector3(-0.22f, 0.15f, -0.25f), new Vector3(0f, 0f, 90f), Vector3.one, p.rope);

        // 꺼진 랜턴 (프레임 아래 고리에 매달림). 유리는 어둑한 호박색.
        Transform lantern = CreatePivot("Lantern", pack, new Vector3(0.21f, -0.2f, -0.23f));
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
            wrap = Photo(f, "M_Crew_Wrap_" + id, "canvas", look.wrapColor, 0.05f, 2f),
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
        p.hat = Photo(f, "M_Crew_Hat", "leather", Hex("#7A6650"), 0.2f, 1f);
        p.lens = EditorAssetUtility.CreateOrLoadLitMaterial(f, "M_Crew_GoggleLens", Hex("#3A4A48"), 0.8f, null);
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
