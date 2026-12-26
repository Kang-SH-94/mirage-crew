// =============================================================================
// TraderNpcBuilder.cs  (에디터 전용)
// 역할: 야영지의 보물 상인 "저울지기"를 코드로 만든다. 키 약 2.4m(삿갓 꼭대기)로 대원(2.2m)보다 크고 가늘며,
//       대원의 둥근 흰 가면과 확실히 다른 세로로 긴 놋쇠 가면, 갈대 삿갓, 자두색 긴 겉옷과 황토 숄,
//       허리에 매단 놋쇠 저울추 셋, 왼손의 장부, 오른손 지팡이 끝에 매단 천칭 저울, 등에 진 나무 지게(깔개 꾸러미·상자·항아리·자루·작은 등).
// 사용법: CampActivityBuilder가 중간 야영지마다 Build()를 부른다.
//         시안: 프로젝트 파일 art-mock/trader-npc/trader-v1-sheet.png (Blender 원본 src/trader.py, 2026-12-13 사용자 승인).
//
// 좌표: 시안(Blender)은 앞 = -Y, 위 = +Z. 여기서는 B(x, y, z) = (x, z, -y)로 옮겨 앞 = +Z(모닥불 쪽), 위 = +Y로 쓴다.
// 묶음 (TraderNpc가 움직인다):
//   - 뿌리: 겉옷·장화·허리띠·지팡이·지게 (땅에 닿는 것은 움직이지 않는다: 숨 쉴 때 옷자락이 땅에서 뜨지 않게)
//   - UpperBody: 숄·팔·장부·목·두건 자락·지게 어깨끈 (숨쉬기로 1cm 남짓 오르내린다. 숄이 허리띠를 덮어 틈이 안 보인다)
//   - Head: 두건·가면·삿갓·방울 (가까운 대원 쪽으로 돈다, 기준점 = 목 위)
//   - Scale: 지팡이 가지 끝에 매단 저울 (기준점 = 매단 점, 흔들린다)
// 성능: 작은 부품(방울, 술, 리벳, 사슬)은 그림자를 끈다. 같은 모양은 메시 하나를 같이 쓴다.
// 모양 규칙 (CLAUDE.md 11번): 메시는 모두 닫힌 모양(돌림 모양은 위·아래 꼭지까지, 관은 둥근 마개), 단순 도형 없이 주름·리벳·끈을 나눠 만든다.
// =============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class TraderNpcBuilder
{
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Map/Props";
    private const string MeshFolder = "Assets/_Project/Art/Meshes/Generated/Camp";
    private const float PackY = TraderBodyLayout.PackBack; // 지게 틀이 등 뒤로 떨어진 거리 (시안 FY)

    private struct Palette
    {
        public Material robe, robe2, shawl, stripe, hood, hat, leather, glove, wood, rope, jar, sack, rug;
        public Material brass, brassDark, mask, slit, glass;
    }

    private static Palette p;
    private static Mesh unitSphere;

    /// <summary>시안 좌표(Blender: 앞 -Y, 위 +Z)를 유니티 좌표(앞 +Z, 위 +Y)로 옮긴다.</summary>
    private static Vector3 B(float x, float y, float z)
    {
        return new Vector3(x, z, -y);
    }

    /// <summary>저울지기 하나를 root(이미 자리·방향을 잡은 빈 오브젝트, 앞 = 모닥불 쪽) 아래에 만든다.</summary>
    public static TraderNpc Build(GameObject root, TraderSellMenu menu)
    {
        LoadMaterials();
        unitSphere = ThemeMeshKit.Revolve("Trader_UnitSphere", SphereProfile(), 24, null);

        Transform rootT = root.transform;
        Transform upper = Group("UpperBody", rootT, new Vector3(0f, 1.1f, 0f));
        // 고개 기준점 = 목 꼭대기 (TraderBodyLayout). Group이 뿌리 기준 자리를 묶음 안 자리로 바꿔 둔다.
        Transform head = Group("Head", upper, new Vector3(0f, TraderBodyLayout.HeadPivotHeight, TraderBodyLayout.HeadPivotForward));

        BuildRobe(rootT);
        BuildBelt(rootT);
        BuildShawlAndArms(upper);
        BuildHead(head);
        Transform scale = BuildStaffAndScale(rootT);
        BuildPack(rootT, upper);

        // ---- 충돌체: 몸(캡슐), 지게(상자), 지팡이(가는 캡슐). 대원이 몸을 뚫고 지나가지 않게 ----
        CapsuleCollider bodyCollider = root.AddComponent<CapsuleCollider>();
        bodyCollider.center = new Vector3(0f, 1.2f, 0f);
        bodyCollider.height = 2.4f;
        bodyCollider.radius = 0.45f;
        BoxCollider packCollider = root.AddComponent<BoxCollider>();
        packCollider.center = new Vector3(0f, 1.2f, -0.55f);
        packCollider.size = new Vector3(0.72f, 1.55f, 0.42f);
        CapsuleCollider staffCollider = root.AddComponent<CapsuleCollider>();
        staffCollider.center = new Vector3(TraderBodyLayout.StaffSide, 1.18f, TraderBodyLayout.StaffForward);
        staffCollider.height = 2.36f;
        staffCollider.radius = 0.05f;

        TraderNpc npc = root.AddComponent<TraderNpc>();
        SerializedObject serialized = new SerializedObject(npc);
        serialized.FindProperty("interactRange").floatValue = 2.4f; // 몸이 커서 상자(2.1)보다 조금 멀리서
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorAssetUtility.SetReference(npc, "menu", menu);
        EditorAssetUtility.SetReference(npc, "body", upper);
        EditorAssetUtility.SetReference(npc, "head", head);
        EditorAssetUtility.SetReference(npc, "scale", scale);
        return npc;
    }

    // ---------------------------------------------------------------- 재질

    private static void LoadMaterials()
    {
        p.robe = Photo("M_Trader_Robe", "canvas", "#3E2C3A", 0.08f, 2f);    // 짙은 자두색 겉옷
        p.robe2 = Photo("M_Trader_Robe2", "canvas", "#5A3E46", 0.08f, 2f);  // 덧댄 앞자락
        p.shawl = Photo("M_Trader_Shawl", "canvas", "#9A7442", 0.08f, 2.5f); // 바랜 황토 숄
        p.stripe = Photo("M_Trader_Stripe", "canvas", "#6E2E28", 0.08f, 3f); // 녹슨 붉은 띠
        p.hood = Photo("M_Trader_Hood", "canvas", "#2A2226", 0.05f, 2f);
        p.hat = Photo("M_Trader_Hat", "weathered-wood", "#C8AC74", 0.12f, 1.5f); // 엮은 갈대
        p.leather = Photo("M_Trader_Leather", "leather", "#6A4A34", 0.3f, 2f);
        p.glove = Photo("M_Trader_Glove", "leather", "#3C2C24", 0.3f, 2.5f);
        p.wood = Photo("M_Trader_Wood", "weathered-wood", "#8A6A4A", 0.15f, 1.5f);
        p.rope = Photo("M_Trader_Rope", "rope", "#B09870", 0.05f, 4f);
        p.jar = Photo("M_Trader_Jar", "red-cracked-ground", "#B07A55", 0.2f, 1.5f);
        p.sack = Photo("M_Trader_Sack", "canvas", "#A08A66", 0.05f, 2.5f);
        p.rug = Photo("M_Trader_Rug", "canvas", "#7A3A30", 0.05f, 1.5f);
        p.brass = Metal("M_Trader_Brass", "#B08A48", 0.6f, 0.8f);
        p.brassDark = Metal("M_Trader_BrassDark", "#6E5430", 0.45f, 0.7f);
        // 가면: 금빛 놋쇠. 반짝이되 번쩍이지 않게 너무 매끈하게 하지 않는다 (눈 피로 규칙)
        p.mask = Metal("M_Trader_Mask", "#C9A45C", 0.55f, 0.75f);
        p.slit = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Trader_Slit", TestMapMaterials.HexColor("#120C0A"), 0.1f, null);
        p.glass = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Trader_Glass", TestMapMaterials.HexColor("#E8B870"), 0.7f, null);
    }

    private static Material Photo(string name, string set, string hex, float smoothness, float tiling)
    {
        return EditorAssetUtility.CreateOrLoadPhotoMaterial(MaterialFolder, name, set, TestMapMaterials.HexColor(hex), smoothness, tiling, 0.8f);
    }

    private static Material Metal(string name, string hex, float smoothness, float metallic)
    {
        Material material = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, name, TestMapMaterials.HexColor(hex), smoothness, null);
        material.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(material);
        return material;
    }

    // ---------------------------------------------------------------- 몸

    // 겉옷: 발목까지 내려오는 긴 옷 (아랫단 물결 주름, 앞뒤로 조금 납작) + 덧댄 앞자락 + 장화 앞코
    private static void BuildRobe(Transform root)
    {
        Mesh robe = Lathe("Trader_Robe", new[] { 0.52f, 0.03f, 0.5f, 0.12f, 0.44f, 0.5f, 0.38f, 0.9f, 0.36f, 1.2f, 0.34f, 1.42f, 0.28f, 1.56f, 0.16f, 1.66f },
            40, 0.82f, 0.05f, 9, 0f);
        Part("Robe", root, robe, p.robe, B(0f, 0.02f, 0f), Quaternion.identity, Vector3.one, true);
        Mesh flap = Lathe("Trader_RobeFlap", new[] { 0.2f, 0.05f, 0.19f, 0.5f, 0.16f, 1.0f, 0.1f, 1.4f }, 20, 0.25f, 0.04f, 7, 0f, 0.9f);
        Part("RobeFlap", root, flap, p.robe2, B(0f, -0.3f, 0f), Quaternion.identity, Vector3.one, false);

        // 장화: 겉옷 아래로 살짝 보이는 앞코 + 밑창 (밑창 바닥 = 땅 높이 0)
        Mesh sole = ProceduralMeshLibrary.GetRoundedBox("Trader_Sole", new Vector3(0.16f, 0.024f, 0.3f), 0.01f, 2);
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 0.15f;
            Ellipsoid("Boot", root, B(x, -0.36f, 0.045f), new Vector3(0.085f, 0.05f, 0.16f), p.leather, true);
            Part("Sole", root, sole, p.glove, B(x, -0.36f, 0.012f), Quaternion.identity, Vector3.one, false);
        }
    }

    // 허리띠 + 작은 주머니 둘 + 놋쇠 저울추 셋 ("무게를 다는 사람"을 실루엣으로)
    private static void BuildBelt(Transform root)
    {
        Mesh belt = Lathe("Trader_Belt", new[] { 0.385f, 1.08f, 0.392f, 1.12f, 0.39f, 1.17f }, 40, 0.82f, 0f, 1, 0f);
        Part("Belt", root, belt, p.leather, B(0f, 0.02f, 0f), Quaternion.identity, Vector3.one, true);
        Ellipsoid("Pouch", root, B(0.3f, -0.18f, 0.97f), new Vector3(0.09f, 0.11f, 0.06f), p.leather, false);
        Ellipsoid("Pouch", root, B(-0.33f, -0.08f, 0.98f), new Vector3(0.07f, 0.09f, 0.06f), p.sack, false);
        Mesh tie = NatureMeshLibrary.GetTaperedCylinder("Trader_PouchTie", 0.035f, 0.032f, 0.03f, 10);
        Part("PouchTie", root, tie, p.rope, B(-0.33f, -0.08f, 1.055f), Quaternion.identity, Vector3.one, false);

        Mesh weight = Lathe("Trader_Weight", new[] { 0.035f, -0.055f, 0.04f, -0.02f, 0.028f, 0.02f, 0.012f, 0.045f }, 14, 1f, 0f, 1, 0f);
        float[] xs = { -0.12f, 0f, 0.12f };
        for (int i = 0; i < xs.Length; i++)
        {
            float z = 0.93f - (i % 2) * 0.04f;
            Tube("Trader_WeightCord" + i, root, p.rope, 0.006f, false, B(xs[i], -0.33f, 1.1f), B(xs[i], -0.335f, z + 0.05f));
            Part("Weight", root, weight, p.brass, B(xs[i], -0.335f, z), Quaternion.identity, Vector3.one, false);
        }
    }

    // 숄(어깨를 덮고 술이 늘어진 두꺼운 천) + 목 + 두건 자락 + 넓은 소매 두 팔 + 왼손 장부
    private static void BuildShawlAndArms(Transform upper)
    {
        // 숄 모양은 TraderBodyLayout과 같이 쓴다 (인사할 때 가면이 숄에 닿는지 자동 테스트가 이 값으로 잰다)
        Mesh shawl = Lathe("Trader_Shawl", TraderBodyLayout.ShawlProfile, 40, TraderBodyLayout.ShawlDepth, 0.07f, 6, 0f);
        Part("Shawl", upper, shawl, p.shawl, B(0f, TraderBodyLayout.ShawlBack, 0f), Quaternion.identity, Vector3.one, true);
        // 술: 같은 모양 셋(길이만 다름)을 숄 아랫단을 따라 돌려 쓴다
        Mesh[] fringe = new Mesh[3];
        for (int k = 0; k < 3; k++)
        {
            float length = 0.09f + k * 0.015f;
            fringe[k] = CrewBodyMeshLibrary.GetSweptTube("Trader_Fringe" + k, new[] { Vector3.zero, new Vector3(0f, -length, 0f) },
                new[] { new Vector2(0.009f, 0.009f), new Vector2(0.008f, 0.008f) });
        }
        for (int k = 0; k < 28; k++)
        {
            float a = k / 28f * Mathf.PI * 2f;
            float r = 0.43f * (1f + 0.07f * Mathf.Sin(a * 6f));
            Vector3 at = B(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.8f + 0.03f, 1.23f);
            Part("Fringe", upper, fringe[k % 3], p.shawl, at, Quaternion.identity, Vector3.one, false);
        }

        Mesh neck = Lathe("Trader_Neck", new[] { 0.11f, 1.6f, 0.1f, 1.75f, 0.1f, 1.82f }, 16, 1f, 0f, 1, 0f);
        Part("Neck", upper, neck, p.hood, B(0f, -0.05f, 0f), Quaternion.identity, Vector3.one, false);
        // 두건 뒤로 늘어진 자락 (머리가 돌아도 숄을 뚫지 않게 몸 쪽 묶음에 둔다)
        // 등에 붙여 늘어뜨린다: 더 뒤로 나오면 지게 가로대·깔개 꾸러미를 뚫는다
        Tube("Trader_HoodTail", upper, p.hood, true,
            new[] { B(0f, 0.15f, 1.95f), B(0f, 0.24f, 1.8f), B(0f, 0.26f, 1.62f), B(0f, 0.25f, 1.48f) },
            new[] { 0.13f, 0.09f, 0.07f, 0.045f });

        // 팔: 넓은 소매 → 숄 색 소맷부리 → 장갑 팔 → 손. 오른손은 지팡이, 왼손은 허리 앞 장부
        // 오른손은 지팡이를 쥔다: 손 = 지팡이 자리 (TraderBodyLayout.StaffSide/StaffForward)
        Arm(upper, "R", B(0.36f, 0f, 1.55f), B(0.48f, -0.06f, 1.3f), B(0.51f, -0.23f, 1.14f),
            B(TraderBodyLayout.StaffSide, -TraderBodyLayout.StaffForward, 1.18f));
        Arm(upper, "L", B(-0.36f, 0f, 1.55f), B(-0.42f, -0.1f, 1.32f), B(-0.28f, -0.3f, 1.15f), B(-0.1f, -0.42f, 1.18f));

        // 장부: 끈으로 묶은 나무판 + 종이. 저울지기 쪽으로 위가 기울어 있다 (읽는 사람 쪽)
        Quaternion tilt = Quaternion.Euler(-25f, -8f, 0f);
        Mesh board = ProceduralMeshLibrary.GetRoundedBox("Trader_Ledger", new Vector3(0.24f, 0.17f, 0.04f), 0.01f, 2);
        Part("Ledger", upper, board, p.wood, B(-0.07f, -0.47f, 1.17f), tilt, Vector3.one, false);
        Mesh sheet = ProceduralMeshLibrary.GetRoundedBox("Trader_LedgerPaper", new Vector3(0.2f, 0.13f, 0.012f), 0.004f, 2);
        Part("LedgerPaper", upper, sheet, p.sack, B(-0.07f, -0.494f, 1.18f), tilt, Vector3.one, false);
        Tube("Trader_LedgerTie", upper, p.rope, 0.006f, false, B(-0.17f, -0.48f, 1.2f), B(0.03f, -0.5f, 1.15f));
    }

    private static void Arm(Transform parent, string side, Vector3 shoulder, Vector3 elbow, Vector3 wrist, Vector3 hand)
    {
        Tube("Trader_Sleeve" + side, parent, p.robe, true, new[] { shoulder, elbow, wrist }, new[] { 0.085f, 0.095f, 0.115f });
        Vector3 cuffEnd = wrist + (hand - wrist) * 0.25f;
        Tube("Trader_Cuff" + side, parent, p.shawl, true, new[] { wrist, cuffEnd }, new[] { 0.115f, 0.112f });
        Tube("Trader_Forearm" + side, parent, p.glove, true, new[] { wrist, hand }, new[] { 0.06f, 0.055f });
        Ellipsoid("Hand" + side, parent, hand, new Vector3(0.065f, 0.075f, 0.06f), p.glove, false);
    }

    // ---------------------------------------------------------------- 머리

    // 두건 + 세로로 긴 놋쇠 가면(짝짝이 가는 눈 틈, 세로 새김, 테두리 리벳, 입·코 없음) + 갈대 삿갓(끈, 옆·뒤 방울) + 턱끈
    private static void BuildHead(Transform head)
    {
        Vector3 headCenter = B(0f, -0.1f, 1.9f);
        Ellipsoid("Hood", head, headCenter + B(0f, 0.04f, 0.02f), new Vector3(0.25f, 0.27f, 0.26f), p.hood, true);

        // 가면: 아래로 좁아지는 방패 모양, 앞으로 볼록. 위가 살짝 뒤로 기운다 (-8도)
        Quaternion maskTilt = Quaternion.Euler(-8f, 0f, 0f);
        Vector3 maskCenter = headCenter + B(0f, -0.215f, -0.05f);
        Part("Mask", head, BuildMaskMesh(), p.mask, maskCenter, maskTilt, Vector3.one, true);
        // 눈 틈: 왼쪽이 조금 길다 (대원 가면의 짝짝이 눈과 같은 "조금 기괴함")
        float[] slitLength = { 0.085f, 0.065f };
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            Mesh slit = ProceduralMeshLibrary.GetRoundedBox("Trader_EyeSlit" + i, new Vector3(slitLength[i] * 0.8f, 0.014f, 0.03f), 0.006f, 2);
            Vector3 at = maskCenter + maskTilt * B(side * 0.058f, -0.06f, 0.04f);
            Part("EyeSlit", head, slit, p.slit, at, maskTilt * Quaternion.Euler(0f, 0f, side * 6f), Vector3.one, false);
        }
        Mesh groove = ProceduralMeshLibrary.GetRoundedBox("Trader_MaskGroove", new Vector3(0.008f, 0.13f, 0.02f), 0.004f, 2);
        Part("MaskGroove", head, groove, p.brassDark, maskCenter + maskTilt * B(0.03f, -0.062f, -0.08f), maskTilt, Vector3.one, false);
        for (int k = 0; k < 10; k++)
        {
            float a = k / 10f * Mathf.PI * 2f + 0.3f;
            Vector3 at = maskCenter + maskTilt * B(Mathf.Cos(a) * 0.125f, -0.045f, Mathf.Sin(a) * 0.165f);
            Ellipsoid("Rivet", head, at, Vector3.one * 0.012f, p.brassDark, false);
        }

        // 삿갓: 넓고 얕은 갈대 모자 (위아래 면이 있는 닫힌 모양) + 붉은 띠
        // 옆모습: 아랫면 가운데(두건 꼭대기에 얹힘) → 아랫면 → 챙 끝 → 윗면 → 꼭지. 아랫면 가운데가 두건 꼭대기(약 2.18m)에 닿는다
        Mesh hat = Lathe("Trader_Hat", new[] { 0.12f, 2.155f, 0.3f, 2.1f, 0.555f, 2.015f, 0.56f, 2.03f, 0.5f, 2.06f, 0.32f, 2.16f, 0.12f, 2.27f },
            48, 1f, 0.015f, 11, 0f, 1f, 2.17f, 2.30f);
        Part("Hat", head, hat, p.hat, B(0f, -0.07f, 0f), Quaternion.identity, Vector3.one, true);
        Mesh band = Lathe("Trader_HatBand", new[] { 0.2f, 2.19f, 0.205f, 2.215f, 0.19f, 2.235f }, 32, 1f, 0f, 1, 0f);
        Part("HatBand", head, band, p.stripe, B(0f, -0.07f, 0f), Quaternion.identity, Vector3.one, false);
        // 방울: 가면 앞을 가리지 않게 옆·옆앞 가장자리에만 단다. 뒤쪽은 비운다:
        // 고개를 돌리면 방울도 같이 돌아서, 뒤쪽 방울은 등 뒤 지게를 뚫고 지나간다 (2026-12-13 테스트 지적, TraderBodyLayoutTests)
        float[] charmDegrees = TraderBodyLayout.CharmDegrees;
        for (int k = 0; k < charmDegrees.Length; k++)
        {
            float a = charmDegrees[k] * Mathf.Deg2Rad;
            float x = Mathf.Cos(a) * TraderBodyLayout.CharmRadius;
            float y = Mathf.Sin(a) * TraderBodyLayout.CharmRadius - TraderBodyLayout.HatCenterForward;
            float drop = (k % 2) * 0.04f;
            Tube("Trader_CharmCord" + k, head, p.rope, 0.004f, false, B(x, y, 2.02f), B(x, y, 1.94f - drop));
            Ellipsoid("Charm", head, B(x, y, 1.93f - drop), new Vector3(0.022f, 0.026f, 0.022f), p.brass, false);
        }
        // 턱끈 (삿갓에서 턱 아래로)
        Tube("Trader_HatTieL", head, p.rope, 0.008f, false, B(-0.2f, -0.05f, 2.04f), B(-0.2f, -0.16f, 1.85f), B(-0.05f, -0.28f, 1.68f));
        Tube("Trader_HatTieR", head, p.rope, 0.008f, false, B(0.2f, -0.05f, 2.04f), B(0.2f, -0.16f, 1.85f), B(0.05f, -0.28f, 1.68f));
    }

    // 가면 메시: 앞면 격자(볼록) + 뒷면(2.5cm 뒤) + 가장자리 막기 = 닫힌 모양. 앞 = +Z.
    private static Mesh BuildMaskMesh()
    {
        const int cols = 20;
        const int rows = 24;
        const float width = 0.15f;
        const float height = 0.2f;
        const float bulge = 0.06f;
        const float thickness = 0.025f;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        for (int face = 0; face < 2; face++)
        {
            for (int j = 0; j <= rows; j++)
            {
                float v = j / (float)rows * 2f - 1f; // -1 아래 .. 1 위
                for (int i = 0; i <= cols; i++)
                {
                    float u = i / (float)cols * 2f - 1f;
                    // 아래로 갈수록 좁아지는 방패 모양
                    float widthScale = Mathf.Sqrt(Mathf.Max(0f, 1f - (v * 0.92f) * (v * 0.92f))) * (1f - 0.25f * Mathf.Max(0f, -v));
                    float forward = bulge * (1f - u * u) * (1f - 0.6f * v * v) - face * thickness;
                    vertices.Add(new Vector3(u * width * widthScale, v * height, forward));
                    uvs.Add(new Vector2((u + 1f) * 0.5f, (v + 1f) * 0.5f));
                }
            }
        }
        int row = cols + 1;
        int back = vertices.Count / 2;
        for (int j = 0; j < rows; j++)
        {
            for (int i = 0; i < cols; i++)
            {
                int a = j * row + i, b = a + 1, c = a + row, d = c + 1;
                // 앞면은 +Z 쪽에서 봤을 때 시계 방향(유니티 앞면), 뒷면은 반대
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(b); triangles.Add(d); triangles.Add(c);
                triangles.Add(back + a); triangles.Add(back + c); triangles.Add(back + b);
                triangles.Add(back + b); triangles.Add(back + c); triangles.Add(back + d);
            }
        }
        // 가장자리 둘레 (아래 → 오른쪽 → 위 → 왼쪽)
        List<int> ring = new List<int>();
        for (int i = 0; i <= cols; i++) ring.Add(i);
        for (int j = 1; j <= rows; j++) ring.Add(j * row + cols);
        for (int i = cols - 1; i >= 0; i--) ring.Add(rows * row + i);
        for (int j = rows - 1; j >= 1; j--) ring.Add(j * row);
        for (int k = 0; k < ring.Count; k++)
        {
            int a = ring[k];
            int b = ring[(k + 1) % ring.Count];
            triangles.Add(a); triangles.Add(back + a); triangles.Add(b);
            triangles.Add(b); triangles.Add(back + a); triangles.Add(back + b);
        }
        Mesh mesh = new Mesh { name = "Trader_Mask" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        FaceOutward(mesh, new Vector3(0f, 0f, 1f), (rows / 2) * row + cols / 2); // 앞면 한가운데 점
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return EditorAssetUtility.SaveOrLoadMesh(MeshFolder, mesh);
    }

    // 감은 방향(앞면)을 맞춘다: 가운데 앞 점의 면 방향이 expected 쪽이 아니면 모든 삼각형을 뒤집는다.
    // 손으로 정한 감은 방향이 틀려도 안팎이 뒤집힌 메시(안이 비어 보임)가 나오지 않게 하는 안전장치.
    private static void FaceOutward(Mesh mesh, Vector3 expected, int probeVertex)
    {
        mesh.RecalculateNormals();
        if (Vector3.Dot(mesh.normals[probeVertex], expected) >= 0f)
        {
            return;
        }
        int[] tris = mesh.triangles;
        for (int i = 0; i < tris.Length; i += 3)
        {
            int swap = tris[i + 1];
            tris[i + 1] = tris[i + 2];
            tris[i + 2] = swap;
        }
        mesh.triangles = tris;
    }

    // ---------------------------------------------------------------- 지팡이와 저울

    // 오른손 지팡이 (가죽 감김, 놋쇠 꼭지) + 꼭대기 옆 가지에 매단 천칭. 돌려주는 값: 흔들리는 저울 묶음
    private static Transform BuildStaffAndScale(Transform root)
    {
        // 지팡이는 삿갓 챙 밖에 세운다 (예전 자리는 챙을 뚫었다. TraderBodyLayoutTests가 확인)
        Vector3 foot = B(TraderBodyLayout.StaffSide, -TraderBodyLayout.StaffForward, 0f);
        Tube("Trader_Staff", root, p.wood, true, new[] { foot, foot + B(0f, 0f, 1.2f), foot + B(0.01f, 0f, 2.35f) }, new[] { 0.032f, 0.03f, 0.026f });
        Ellipsoid("StaffKnob", root, foot + B(0.01f, 0f, 2.37f), new Vector3(0.045f, 0.05f, 0.045f), p.brass, false);
        Mesh wrap = Lathe("Trader_StaffWrap", new[] { 0.034f, 0f, 0.036f, 0.03f, 0.034f, 0.06f }, 12, 1f, 0f, 1, 0f);
        Part("StaffWrap", root, wrap, p.leather, foot + B(0f, 0f, 1.6f), Quaternion.identity, Vector3.one, false);
        Part("StaffWrap", root, wrap, p.leather, foot + B(0f, 0f, 1.68f), Quaternion.identity, Vector3.one, false);

        Vector3 hook = foot + B(0.01f, 0f, 2.3f);
        Vector3 armEnd = hook + B(0.22f, 0f, 0f);
        Tube("Trader_ScaleArm", root, p.wood, 0.012f, false, hook, hook + B(0.12f, 0f, 0.03f), armEnd);

        // 저울 묶음: 매단 점(armEnd)이 기준점. 이 아래 모든 것이 같이 흔들린다
        Transform scale = Group("Scale", root, armEnd);
        Vector3 pivot = armEnd + B(0f, 0f, -0.12f);
        Tube("Trader_ScaleHang", scale, p.rope, 0.005f, false, armEnd, pivot);
        Vector3 beamLeft = pivot + B(-0.2f, 0f, -0.025f);   // 살짝 기운 저울대 (동전 쪽이 무겁다)
        Vector3 beamRight = pivot + B(0.2f, 0f, 0.025f);
        Tube("Trader_ScaleBeam", scale, p.brass, 0.01f, false, beamLeft, pivot, beamRight);
        Ellipsoid("ScalePivot", scale, pivot, new Vector3(0.022f, 0.03f, 0.022f), p.brassDark, false);
        Mesh pan = Lathe("Trader_Pan", new[] { 0.06f, -0.018f, 0.095f, 0.01f, 0.09f, 0.02f, 0.05f, -0.004f }, 20, 1f, 0f, 1, 0f, 1f, -0.02f, -0.006f);
        Vector3[] tops = { beamLeft, beamRight };
        float[] drops = { 0.24f, 0.2f };
        for (int s = 0; s < 2; s++)
        {
            Vector3 panCenter = tops[s] + B(0f, 0f, -drops[s]);
            for (int k = 0; k < 3; k++)
            {
                float a = k / 3f * Mathf.PI * 2f;
                Tube("Trader_Chain" + s + k, scale, p.brassDark, 0.003f, false, tops[s], panCenter + B(Mathf.Cos(a) * 0.08f, Mathf.Sin(a) * 0.08f, 0.02f));
            }
            Part("Pan", scale, pan, p.brass, panCenter, Quaternion.identity, Vector3.one, false);
        }
        // 무거운 쪽 접시에 놓인 동전 셋
        Mesh coin = NatureMeshLibrary.GetTaperedCylinder("Trader_Coin", 0.025f, 0.025f, 0.006f, 12);
        for (int k = 0; k < 3; k++)
        {
            Vector3 at = beamLeft + B(0.015f * k - 0.01f, 0.01f * k, -0.24f + 0.009f + k * 0.007f);
            Part("Coin", scale, coin, p.brass, at, Quaternion.Euler(0f, k * 40f, 0f), Vector3.one, false);
        }
        return scale;
    }

    // ---------------------------------------------------------------- 등짐

    // 나무 지게 틀(기둥 둘, 가로대 넷) + 어깨끈 + 말아 묶은 깔개 + 쇠띠 상자 + 항아리 + 자루 + 매단 작은 등
    // 높이는 TraderBodyLayout과 같이 쓴다: 지게 꼭대기·깔개 꾸러미가 삿갓 챙 밑에 들어가야 한다 (예전 2.05m 기둥이 챙을 뚫었다)
    private static void BuildPack(Transform root, Transform upper)
    {
        float fy = PackY;
        float postTop = TraderBodyLayout.FramePostTop;
        for (int s = -1; s <= 1; s += 2)
        {
            float sx = s * 0.26f;
            Tube("Trader_FramePost" + (s < 0 ? "L" : "R"), root, p.wood, 0.028f, false,
                B(sx, fy, 0.45f), B(sx * 0.95f, fy + 0.03f, 1.35f), B(sx * 0.9f, fy + 0.02f, postTop));
        }
        // 1.05m: 숄 술 끝(1.11m)보다 아래. 1.6m: 상자 바로 위. 맨 위: 깔개 꾸러미 앞
        float[] barHeights = { 0.62f, 1.05f, 1.6f, TraderBodyLayout.FrameTopBarHeight };
        for (int i = 0; i < barHeights.Length; i++)
        {
            Tube("Trader_FrameBar" + i, root, p.wood, 0.022f, false, B(-0.27f, fy + 0.01f, barHeights[i]), B(0.27f, fy + 0.01f, barHeights[i]));
        }
        // 어깨끈: 지게 위 → 어깨 너머 → 가슴 앞 → 옆구리 → 지게 아래 (숄 위로 지나간다).
        // 숄과 같이 숨쉬기로 오르내려야 숄이 끈을 뚫지 않는다: 상체 묶음(upper)에 넣는다 (지게 쪽 끝 1cm 차이는 안 보인다)
        for (int s = -1; s <= 1; s += 2)
        {
            float sx = s * 0.18f;
            Tube("Trader_Strap" + (s < 0 ? "L" : "R"), upper, p.leather, 0.02f, false,
                B(sx, fy - 0.02f, 1.65f), B(sx * 1.2f, 0.1f, 1.72f), B(sx * 1.5f, -0.2f, 1.5f), B(sx * 1.6f, -0.27f, 1.2f),
                B(s * 0.45f, 0f, 1.1f), B(s * 0.33f, 0.28f, 1.04f), B(sx, fy - 0.02f, 1.0f)); // 옆구리는 허리띠 바깥으로 돌아간다 (몸통을 뚫지 않게)
        }
        // 깔개 꾸러미: 눕힌 원통 + 묶은 끈 셋. 상자 바로 위, 삿갓 챙 밑에 얹는다
        float bh = TraderBodyLayout.BundleHeight;
        float bo = TraderBodyLayout.BundleOut;
        Mesh bundle = Lathe("Trader_Bundle", new[] { 0.17f, -0.3f, 0.19f, 0f, 0.17f, 0.3f }, 20, 1f, 0f, 1, 0f, 1f, -0.33f, 0.33f);
        Part("Bundle", root, bundle, p.rug, B(0f, fy + bo, bh), Quaternion.Euler(0f, 0f, 90f), Vector3.one, true);
        float[] tieX = { -0.2f, 0f, 0.2f };
        for (int k = 0; k < tieX.Length; k++)
        {
            float x = tieX[k];
            Tube("Trader_BundleTie" + k, root, p.rope, 0.012f, false,
                B(x, fy + bo, bh - 0.195f), B(x, fy + bo + 0.205f, bh), B(x, fy + bo, bh + 0.195f), B(x, fy + bo - 0.205f, bh), B(x, fy + bo - 0.01f, bh - 0.195f));
        }
        // 상자 + 쇠띠 둘
        Mesh crate = ProceduralMeshLibrary.GetRoundedBox("Trader_Crate", new Vector3(0.5f, 0.38f, 0.34f), 0.03f, 2);
        Part("Crate", root, crate, p.wood, B(0.02f, fy + 0.2f, 1.38f), Quaternion.identity, Vector3.one, true);
        Mesh crateBand = ProceduralMeshLibrary.GetRoundedBox("Trader_CrateBand", new Vector3(0.52f, 0.035f, 0.36f), 0.01f, 2);
        Part("CrateBand", root, crateBand, p.brassDark, B(0.02f, fy + 0.2f, 1.22f), Quaternion.identity, Vector3.one, false);
        Part("CrateBand", root, crateBand, p.brassDark, B(0.02f, fy + 0.2f, 1.54f), Quaternion.identity, Vector3.one, false);
        // 항아리 (끈으로 지게 기둥에 매단다)
        Mesh jar = Lathe("Trader_Jar", new[] { 0.09f, 0.01f, 0.15f, 0.1f, 0.15f, 0.2f, 0.1f, 0.3f, 0.06f, 0.34f, 0.075f, 0.38f }, 24, 1f, 0f, 1, 0f, 1f, 0f, 0.38f);
        Part("Jar", root, jar, p.jar, B(-0.36f, fy + 0.18f, 0.78f), Quaternion.identity, Vector3.one, true);
        Tube("Trader_JarTie", root, p.rope, 0.01f, false, B(-0.26f, fy + 0.05f, 1.12f), B(-0.36f, fy + 0.12f, 1.12f), B(-0.36f, fy + 0.18f, 1.15f));
        // 자루
        Ellipsoid("Sack", root, B(0.35f, fy + 0.15f, 0.88f), new Vector3(0.15f, 0.2f, 0.13f), p.sack, true);
        Tube("Trader_SackNeck", root, p.sack, true, new[] { B(0.35f, fy + 0.15f, 1.05f), B(0.33f, fy + 0.12f, 1.15f) }, new[] { 0.05f, 0.035f });
        BuildLantern(root, B(0.33f, fy + 0.05f, 1.6f));
    }

    // 지게에 매단 작은 등: 놋쇠 뚜껑·받침 + 따뜻한 유리 + 아주 약한 점 조명 (그림자 없음, 깜빡임 없음: 눈 피로 규칙)
    private static void BuildLantern(Transform root, Vector3 at)
    {
        Tube("Trader_LanternHook", root, p.brassDark, 0.005f, false, B(0.27f, PackY, 1.72f), at + new Vector3(0f, 0.12f, 0f));
        Mesh cap = Lathe("Trader_LanternCap", new[] { 0.055f, 0.07f, 0.05f, 0.09f }, 14, 1f, 0f, 1, 0f, 1f, 0.07f, 0.12f);
        Part("LanternCap", root, cap, p.brassDark, at, Quaternion.identity, Vector3.one, false);
        Mesh glass = Lathe("Trader_LanternGlass", new[] { 0.042f, -0.06f, 0.045f, 0.07f }, 14, 1f, 0f, 1, 0f, 1f, -0.07f, 0.07f);
        Part("LanternGlass", root, glass, p.glass, at, Quaternion.identity, Vector3.one, false);
        Mesh baseMesh = Lathe("Trader_LanternBase", new[] { 0.052f, -0.09f, 0.05f, -0.06f }, 14, 1f, 0f, 1, 0f, 1f, -0.09f, -0.06f);
        Part("LanternBase", root, baseMesh, p.brassDark, at, Quaternion.identity, Vector3.one, false);

        GameObject lightObject = new GameObject("LanternLight");
        lightObject.transform.SetParent(root, false);
        lightObject.transform.localPosition = at;
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.72f, 0.45f);
        light.intensity = 0.6f; // 발밑을 조금 밝히는 정도 (모닥불보다 훨씬 약하게)
        light.range = 2.5f;
        light.shadows = LightShadows.None;
    }

    // ---------------------------------------------------------------- 도움 함수

    // 묶음 하나. pivot은 저울지기 뿌리 기준 자리라서, 묶음 안 묶음(Head는 UpperBody 안)이면 부모 기준 자리로 바꿔 둔다.
    // (예전에는 뿌리 기준 값을 그대로 localPosition에 넣어 고개 기준점이 목이 아니라 머리 위 1.1m 허공에 잡혔다.
    //  그래서 인사로 고개를 숙이면 머리가 통째로 가슴 속으로 밀려 들어갔다: 2026-12-13 테스트 지적)
    private static Transform Group(string name, Transform parent, Vector3 pivot)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        group.localPosition = parent.InverseTransformPoint(RootOf(parent).TransformPoint(pivot));
        return group;
    }

    // 부품 하나. at은 저울지기 뿌리 기준 자리라서, 묶음(Group) 안에 넣을 때는 묶음 기준점을 빼서 둔다.
    private static GameObject Part(string name, Transform parent, Mesh mesh, Material material, Vector3 at, Quaternion rotation, Vector3 scale, bool castShadows)
    {
        Vector3 local = parent.InverseTransformPoint(RootOf(parent).TransformPoint(at));
        GameObject part = NatureDecorator.CreateMeshObject(name, parent, mesh, material, local, rotation, scale, true);
        part.GetComponent<MeshRenderer>().shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return part;
    }

    // 묶음의 맨 위(저울지기 뿌리) = TraderNpcBuilder가 만든 묶음 이름이 아닌 첫 부모
    private static Transform RootOf(Transform t)
    {
        while (t.parent != null && (t.name == "UpperBody" || t.name == "Head" || t.name == "Scale"))
        {
            t = t.parent;
        }
        return t;
    }

    private static void Ellipsoid(string name, Transform parent, Vector3 at, Vector3 radii, Material material, bool castShadows)
    {
        Part(name, parent, unitSphere, material, at, Quaternion.identity, radii, castShadows);
    }

    // 같은 굵기 관 (끈, 막대). points는 저울지기 뿌리 기준 자리.
    private static void Tube(string meshName, Transform parent, Material material, float radius, bool castShadows, params Vector3[] points)
    {
        float[] radii = new float[points.Length];
        for (int i = 0; i < radii.Length; i++) radii[i] = radius;
        Tube(meshName, parent, material, castShadows, points, radii);
    }

    // 굵기가 바뀌는 관 (소매, 지팡이). 메시는 첫 점을 원점으로 만들어 저장하고, 부품 자리를 첫 점에 둔다.
    private static void Tube(string meshName, Transform parent, Material material, bool castShadows, Vector3[] points, float[] radii)
    {
        Vector3 origin = points[0];
        Vector3[] local = new Vector3[points.Length];
        Vector2[] sizes = new Vector2[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            local[i] = points[i] - origin;
            sizes[i] = new Vector2(radii[i], radii[i]);
        }
        Mesh mesh = CrewBodyMeshLibrary.GetSweptTube(meshName, local, sizes);
        Part(meshName.Replace("Trader_", string.Empty), parent, mesh, material, origin, Quaternion.identity, Vector3.one, castShadows);
    }

    /// <summary>
    /// 돌림 모양 (시안의 lathe). pairs = 반지름, 높이 번갈아. sz = 앞뒤 납작함(1 = 동그라미),
    /// wobble = 아랫단 물결 세기, freq = 물결 수, sx = 옆 배율. bottomY/topY = 위·아래 꼭지 높이 (없으면 첫·끝 점 높이).
    /// 반지름 0인 꼭지를 위·아래에 붙여 닫힌 모양으로 만든다 (CLAUDE.md 11번: 구멍 없는 메시).
    /// </summary>
    private static Mesh Lathe(string name, float[] pairs, int sides, float sz, float wobble, int freq, float phase,
        float sx = 1f, float bottomY = float.NaN, float topY = float.NaN)
    {
        int count = pairs.Length / 2;
        List<Vector2> profile = new List<Vector2>();
        profile.Add(new Vector2(0f, float.IsNaN(bottomY) ? pairs[1] : bottomY));
        for (int i = 0; i < count; i++)
        {
            profile.Add(new Vector2(pairs[i * 2], pairs[i * 2 + 1]));
        }
        profile.Add(new Vector2(0f, float.IsNaN(topY) ? pairs[pairs.Length - 1] : topY));
        // Revolve는 (cos, sin)을 (x, z)에 쓴다. 시안의 앞뒤(y) 납작함 = 유니티 z 배율.
        return ThemeMeshKit.Revolve(name, profile, sides, (ring, angle) =>
        {
            float c = Mathf.Cos(angle);
            float s = Mathf.Sin(angle);
            float ellipse = 1f / Mathf.Sqrt(c * c / (sx * sx) + s * s / (sz * sz)); // 타원 둘레까지의 거리
            int index = ring - 1; // 붙인 아래 꼭지를 뺀 시안의 고리 번호
            float hem = index < 0 ? 0f : Mathf.Max(0f, 1f - index / (float)Mathf.Max(1, count - 1) * 3f); // 아래쪽일수록 주름이 크다
            float wave = 1f + wobble * hem * Mathf.Sin(angle * freq + phase) + wobble * 0.4f * hem * Mathf.Sin(angle * 3f + 1.3f);
            return new Vector2(ellipse * wave, 0f);
        });
    }

    // 반지름 1 공의 옆모습 (아래 꼭지 → 위 꼭지)
    private static List<Vector2> SphereProfile()
    {
        List<Vector2> profile = new List<Vector2>();
        const int steps = 14;
        for (int i = 0; i <= steps; i++)
        {
            float a = i / (float)steps * Mathf.PI;
            profile.Add(new Vector2(Mathf.Sin(a), -Mathf.Cos(a)));
        }
        profile[0] = new Vector2(0f, -1f);
        profile[steps] = new Vector2(0f, 1f);
        return profile;
    }
}
