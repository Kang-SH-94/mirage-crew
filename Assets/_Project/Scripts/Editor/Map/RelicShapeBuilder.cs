// =============================================================================
// RelicShapeBuilder.cs  (에디터 전용)
// 역할: 유물 네 가지의 겉모습을 코드로 만든다. 모두 고대 유적에서 나온 낡고 신비로운 물건이고,
//       멀리서 실루엣만 봐도 서로 다르게 보이게 모양·재질·문양을 달리했다.
//         뾰족한 관의 청동 가면 / 아치형 석비(태양 문양, 문자 칸) / 깃털관 우상 / 속이 뚫린 별자리 천문 고리
//       재질: 닳은 사암빛 돌, 푸르게 녹슨 청동, 금 상감, 이끼. 모두 균열과 이 빠진 조각이 있다.
// 붙이는 곳: 붙이지 않는다. RewardSystemBuilder.BuildRelic이 유물을 만들 때 부른다.
//
// 규칙(CLAUDE.md 11번): 단순 도형(큐브, 원기둥)을 그대로 쓰지 않는다 → 둥근 모서리, 금, 이 빠진 조각, 새긴 홈, 받침돌을 단다.
//   크기는 두 팔로 안을 수 있는 정도(높이 약 0.5m). 모양의 기준점은 물건의 한가운데다 (받침·단상 없음, 밑이 납작하지 않다).
//   땅에서는 눕거나 기댄 자세, 안으면 세워진 자세 (RelicRestPose). 얼굴이 있는 유물은 안았을 때 안은 사람 쪽을 본다.
//   빛: 은은한 따뜻한 점광원 하나 (그림자 없음, 깜빡임 없음). "빛이 나는 유물"을 눈에 부담 없이.
// =============================================================================
using UnityEngine;

public static class RelicShapeBuilder
{
    /// <summary>만든 모양의 충돌체 크기·중심 (유물 루트 기준).</summary>
    public struct Result
    {
        public Vector3 colliderCenter;
        public Vector3 colliderSize;
        public float gripHeight;
        public float heldWidth;       // 안았을 때(세운 자세) 폭 — 두 손 간격 계산용
        public float restHeight;      // 땅에 놓였을 때 모양 한가운데의 높이
        public Vector3 restEuler;     // 땅에 놓였을 때 기울기 (눕거나 기댄 모양)
        public RelicRestPose restPose;  // 만든 뒤 채워진다 (HeavyRelic이 들고 놓을 때 부른다)
        public bool facesCarrier;     // 안았을 때 얼굴이 안은 사람 쪽을 보게 돌릴지
    }

    /// <summary>유물 재질 묶음: 닳은 돌, 푸르게 녹슨 청동, 구운 흙. 금과 어둠(새긴 홈)은 맵 재질을 쓴다.</summary>
    public struct RelicMaterials
    {
        public Material stone;   // 오래 묻혀 있던 닳은 사암빛 돌
        public Material bronze;  // 푸른 녹이 슨 청동
        public Material clay;    // 구운 흙
    }

    public static Result Build(RelicKind kind, Transform visual, TestMapMaterials m, RelicMaterials r)
    {
        Result result;
        switch (kind)
        {
            case RelicKind.InscribedTablet: result = BuildStele(visual, m, r); break;
            case RelicKind.IdolHead: result = BuildIdol(visual, m, r); break;
            case RelicKind.StarDisc: result = BuildAstrolabe(visual, m, r); break;
            default: result = BuildRitualMask(visual, m, r); break;
        }
        // 땅 자세 / 안은 자세를 겉모습에 붙인다 (밑이 납작한 받침 대신, 눕거나 기댄 채 놓여 있다)
        RelicRestPose pose = visual.gameObject.AddComponent<RelicRestPose>();
        pose.Configure(new Vector3(0f, result.restHeight, 0f), result.restEuler,
            new Vector3(0f, result.gripHeight, 0f), new Vector3(0f, result.facesCarrier ? 180f : 0f, 0f));
        result.restPose = pose;
        AddGlow(visual.parent, new Vector3(0f, 0.45f, 0f));
        return result;
    }

    // ---------------------------------------------------------------- 1. 의식용 청동 가면 (뾰족한 관을 쓴 갸름한 얼굴)

    private static Result BuildRitualMask(Transform v, TestMapMaterials m, RelicMaterials r)
    {
        // 얼굴 판: 길쭉하게 휜 청동 껍데기, 뒤로 살짝 젖힘
        Transform mask = Group("Mask", v, Vector3.zero, Vector3.zero);
        Place(mask, "Shell", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicMaskShell2", 1, 0.02f, 63), r.bronze,
            Vector3.zero, Vector3.zero, new Vector3(0.14f, 0.24f, 0.075f));
        // 턱: 아래로 뾰족하게 내려온 긴 턱과 수염 판
        Place(mask, "Chin", ProceduralMeshLibrary.GetCone("Cone_RelicMaskChin", 0.08f, 0.14f, 8), r.bronze,
            new Vector3(0f, -0.2f, 0.01f), new Vector3(180f, 0f, 0f), new Vector3(1f, 1f, 0.55f));
        // 이마의 관: 부채꼴로 뻗은 다섯 갈래 (실루엣을 위로 뾰족하게)
        for (int i = -2; i <= 2; i++)
        {
            float length = 0.17f - Mathf.Abs(i) * 0.035f;
            Place(mask, "CrestFin", ProceduralMeshLibrary.GetCone("Cone_RelicMaskFin", 0.03f, length, 6), r.bronze,
                new Vector3(i * 0.055f, 0.2f + (2 - Mathf.Abs(i)) * 0.01f, 0.0f), new Vector3(0f, 0f, -i * 16f), new Vector3(1f, 0.5f, 1f));
        }
        // 금 이마띠와 이마 한가운데의 둥근 금 장식
        Place(mask, "GoldBand", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicMaskGold2", new Vector3(0.2f, 0.022f, 0.035f), 0.008f, 2), m.treasure,
            new Vector3(0f, 0.15f, 0.055f), Vector3.zero, Vector3.one);
        Place(mask, "GoldBoss", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicMaskBoss", 1, 0.01f, 64), m.treasure,
            new Vector3(0f, 0.15f, 0.085f), Vector3.zero, new Vector3(0.024f, 0.024f, 0.012f));
        // 눈: 비스듬히 뚫린 눈구멍 + 금 테두리 + 안쪽 어둠
        Mesh slit = ProceduralMeshLibrary.GetRoundedBox("RBox_RelicMaskSlit2", new Vector3(0.075f, 0.03f, 0.03f), 0.01f, 2);
        Mesh eyeRim = ProceduralMeshLibrary.GetRoundedBox("RBox_RelicMaskEyeRim", new Vector3(0.092f, 0.044f, 0.02f), 0.012f, 2);
        Mesh cheek = ProceduralMeshLibrary.GetRoundedBox("RBox_RelicMaskCheekLine", new Vector3(0.012f, 0.09f, 0.014f), 0.004f, 2);
        for (int side = -1; side <= 1; side += 2)
        {
            Place(mask, "EyeRim", eyeRim, m.treasure, new Vector3(side * 0.06f, 0.07f, 0.064f), new Vector3(0f, 0f, side * -18f), Vector3.one);
            Place(mask, "Eye", slit, m.trapHole, new Vector3(side * 0.06f, 0.07f, 0.074f), new Vector3(0f, 0f, side * -18f), Vector3.one);
            // 광대의 줄무늬 세 줄 (눈물 자국처럼 아래로)
            for (int line = 0; line < 3; line++)
            {
                Place(mask, "CheekLine", cheek, m.plankDark, new Vector3(side * (0.07f + line * 0.016f), -0.06f, 0.062f - line * 0.004f),
                    new Vector3(0f, 0f, side * (8f + line * 6f)), Vector3.one);
            }
            // 귀 날개: 옆으로 펼쳐진 둥근 판 (구멍 하나)
            Place(mask, "EarFlange", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicMaskEar", 1, 0.03f, 65 + side), r.bronze,
                new Vector3(side * 0.15f, 0.0f, -0.01f), new Vector3(0f, 0f, side * 8f), new Vector3(0.025f, 0.075f, 0.05f));
        }
        // 코: 길고 날카로운 능선
        Place(mask, "NoseRidge", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicMaskNose2", new Vector3(0.036f, 0.14f, 0.045f), 0.014f, 2), r.bronze,
            new Vector3(0f, 0.0f, 0.075f), Vector3.zero, Vector3.one);
        // 입: 어두운 틈과 이빨 일곱 개
        Place(mask, "Mouth", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicMaskMouth2", new Vector3(0.1f, 0.026f, 0.03f), 0.008f, 2), m.trapHole,
            new Vector3(0f, -0.105f, 0.062f), Vector3.zero, Vector3.one);
        Mesh tooth = ProceduralMeshLibrary.GetRoundedBox("RBox_RelicMaskTooth", new Vector3(0.01f, 0.022f, 0.012f), 0.003f, 2);
        for (int i = -3; i <= 3; i++)
        {
            Place(mask, "Tooth", tooth, m.plankDark, new Vector3(i * 0.013f, -0.1f, 0.078f), Vector3.zero, Vector3.one);
        }
        // 균열과 떨어져 나온 파편
        Place(mask, "Crack", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicMaskCrack2", new Vector3(0.012f, 0.26f, 0.016f), 0.004f, 2), m.trapHole,
            new Vector3(0.05f, 0.02f, 0.078f), new Vector3(0f, 0f, 14f), Vector3.one);
        Place(mask, "Chip", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicMaskChip2", 1, 0.05f, 77), r.bronze,
            new Vector3(0.17f, -0.1f, -0.06f), new Vector3(0f, 40f, 0f), new Vector3(0.06f, 0.03f, 0.04f));

        // 얼굴을 위로 향해 거의 눕힌 자세 (뒤통수가 땅에 닿는다)
        return new Result { colliderCenter = new Vector3(0f, 0.13f, 0f), colliderSize = new Vector3(0.42f, 0.26f, 0.62f), gripHeight = 0.3f,
            heldWidth = 0.42f, restHeight = 0.11f, restEuler = new Vector3(-78f, 0f, 0f), facesCarrier = true };
    }

    // ---------------------------------------------------------------- 2. 아치형 석비 (테두리, 칸칸이 새긴 문자, 가운데 태양 문양)

    private static Result BuildStele(Transform v, TestMapMaterials m, RelicMaterials r)
    {
        Transform slab = Group("Slab", v, new Vector3(0f, -0.25f, 0f), Vector3.zero);
        // 아래쪽은 부러진 자국: 뾰족하게 깨진 돌덩이들 (평평한 받침이 아니다)
        Place(slab, "BrokenLow", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicSteleBroken", 1, 0.16f, 81), r.stone,
            new Vector3(0.02f, 0.0f, 0f), new Vector3(0f, 12f, 8f), new Vector3(0.15f, 0.06f, 0.05f));
        Place(slab, "BrokenLow", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicSteleBroken2", 1, 0.2f, 82), r.stone,
            new Vector3(-0.09f, 0.01f, 0.01f), new Vector3(0f, -20f, -14f), new Vector3(0.07f, 0.05f, 0.04f));
        // 몸통: 네모 판 + 위쪽 반원 (눕힌 원기둥이 아치가 된다)
        Place(slab, "Body", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicSteleBody", new Vector3(0.32f, 0.34f, 0.07f), 0.015f, 3), r.stone,
            new Vector3(0f, 0.17f, 0f), Vector3.zero, Vector3.one);
        Place(slab, "Arch", NatureMeshLibrary.GetTaperedCylinder("Taper_RelicSteleArch", 0.16f, 0.16f, 0.066f, 20), r.stone, // 몸통 두께보다 살짝 얇게 해서 앞면이 겹쳐 깜빡이지 않게 한다
            new Vector3(0f, 0.34f, 0.033f), new Vector3(-90f, 0f, 0f), Vector3.one);
        // 돋을새김 테두리: 좌우 기둥 줄 두 개와 아치를 따라 도는 고리
        for (int side = -1; side <= 1; side += 2)
        {
            Place(slab, "Frame", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicSteleFrame", new Vector3(0.018f, 0.32f, 0.02f), 0.006f, 2), r.bronze,
                new Vector3(side * 0.138f, 0.17f, 0.04f), Vector3.zero, Vector3.one);
        }
        // 아치 가장자리를 따라 청동 징 아홉 개 (전체 고리를 두르면 아래쪽 문자 칸을 가리므로 위쪽 반원에만 박는다)
        Mesh rivet = NatureMeshLibrary.GetLumpySphere("Lumpy_RelicSteleRivet", 1, 0.01f, 70);
        for (int i = 0; i < 9; i++)
        {
            float angle = (i - 4) * 20f;
            Vector3 dir = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad), 0f);
            Place(slab, "Rivet", rivet, r.bronze, new Vector3(0f, 0.34f, 0.04f) + dir * 0.138f, Vector3.zero, new Vector3(0.012f, 0.012f, 0.008f));
        }
        // 아치 한가운데 태양 문양: 금 고리 + 가운데 점 + 둘레 햇살 여덟
        Place(slab, "SunRing", ProceduralMeshLibrary.GetTorus("Torus_RelicSteleSun", 0.05f, 0.009f, 20, 6), m.treasure,
            new Vector3(0f, 0.37f, 0.042f), new Vector3(90f, 0f, 0f), Vector3.one);
        Place(slab, "SunCore", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicSteleSunCore", 1, 0.01f, 71), m.treasure,
            new Vector3(0f, 0.37f, 0.046f), Vector3.zero, new Vector3(0.022f, 0.022f, 0.012f));
        Mesh ray = ProceduralMeshLibrary.GetRoundedBox("RBox_RelicSteleRay", new Vector3(0.008f, 0.03f, 0.01f), 0.003f, 2);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * 45f;
            Vector3 dir = new Vector3(-Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad), 0f);
            Place(slab, "SunRay", ray, m.treasure, new Vector3(0f, 0.37f, 0.042f) + dir * 0.078f, new Vector3(0f, 0f, angle), Vector3.one);
        }
        // 문자 칸: 3줄 × 4행. 칸마다 모양(가로줄, 세로줄, 점, 갈고리)이 달라 글자처럼 읽힌다.
        Mesh bar = ProceduralMeshLibrary.GetRoundedBox("RBox_RelicGlyphBar", new Vector3(0.05f, 0.011f, 0.012f), 0.003f, 2);
        Mesh stroke = ProceduralMeshLibrary.GetRoundedBox("RBox_RelicGlyphStroke", new Vector3(0.011f, 0.045f, 0.012f), 0.003f, 2);
        Mesh dot = ProceduralMeshLibrary.GetRoundedBox("RBox_RelicGlyphDot2", new Vector3(0.016f, 0.016f, 0.012f), 0.005f, 2);
        for (int row = 0; row < 4; row++)
        {
            for (int col = -1; col <= 1; col++)
            {
                float x = col * 0.08f;
                float y = 0.265f - row * 0.065f;
                int pattern = (row * 3 + col + 1) % 4;
                Vector3 pos = new Vector3(x, y, 0.036f);
                if (pattern == 0) { Place(slab, "GlyphBar", bar, m.trapHole, pos, Vector3.zero, Vector3.one); Place(slab, "GlyphDot", dot, m.trapHole, pos + new Vector3(0f, 0.022f, 0f), Vector3.zero, Vector3.one); }
                else if (pattern == 1) { Place(slab, "GlyphStroke", stroke, m.trapHole, pos, Vector3.zero, Vector3.one); Place(slab, "GlyphBar", bar, m.trapHole, pos + new Vector3(0f, -0.016f, 0f), Vector3.zero, Vector3.one); }
                else if (pattern == 2) { Place(slab, "GlyphStroke", stroke, m.trapHole, pos + new Vector3(-0.015f, 0f, 0f), new Vector3(0f, 0f, 12f), Vector3.one); Place(slab, "GlyphStroke", stroke, m.trapHole, pos + new Vector3(0.015f, 0f, 0f), new Vector3(0f, 0f, -12f), Vector3.one); }
                else { Place(slab, "GlyphDot", dot, m.trapHole, pos + new Vector3(-0.012f, 0.012f, 0f), Vector3.zero, Vector3.one); Place(slab, "GlyphDot", dot, m.trapHole, pos + new Vector3(0.012f, -0.012f, 0f), Vector3.zero, Vector3.one); }
            }
        }
        // 오래된 흔적: 비스듬한 균열, 이 빠진 오른쪽 윗부분, 아래 모서리의 이끼
        Place(slab, "Crack", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicSteleCrack", new Vector3(0.01f, 0.22f, 0.014f), 0.003f, 2), m.trapHole,
            new Vector3(0.09f, 0.17f, 0.037f), new Vector3(0f, 0f, 22f), Vector3.one);
        Place(slab, "Moss", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicSteleMoss", 1, 0.1f, 72), m.leavesOlive,
            new Vector3(-0.1f, 0.02f, 0.03f), Vector3.zero, new Vector3(0.07f, 0.035f, 0.04f));
        Place(v, "Chip", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicSteleChip", 1, 0.05f, 83), r.stone,
            new Vector3(-0.2f, -0.22f, 0.12f), new Vector3(0f, 25f, 0f), new Vector3(0.06f, 0.03f, 0.045f));

        // 앞면을 위로 하고 한쪽으로 기울어 누운 자세
        return new Result { colliderCenter = new Vector3(0f, 0.12f, 0f), colliderSize = new Vector3(0.36f, 0.16f, 0.56f), gripHeight = 0.3f,
            heldWidth = 0.34f, restHeight = 0.12f, restEuler = new Vector3(-70f, 0f, 8f), facesCarrier = true };
    }

    // ---------------------------------------------------------------- 3. 깃털관 우상 (넓은 부채꼴 머리 장식, 큰 귀고리, 송곳니)

    private static Result BuildIdol(Transform v, TestMapMaterials m, RelicMaterials r)
    {
        Transform head = Group("Head", v, Vector3.zero, Vector3.zero);
        // 목: 몸에서 거칠게 부러진 짧은 그루터기 (몸통·받침은 없다)
        Place(head, "NeckStump", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicIdolNeck", 1, 0.14f, 91), r.stone,
            new Vector3(0f, -0.14f, 0f), new Vector3(8f, 0f, 6f), new Vector3(0.085f, 0.06f, 0.08f));
        // 머리: 네모진 큰 얼굴 (돌) + 이끼
        Place(head, "Skull", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicIdolSkull2", 1, 0.03f, 92), r.stone,
            Vector3.zero, Vector3.zero, new Vector3(0.14f, 0.15f, 0.13f));
        Place(head, "Brow", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicIdolBrow2", new Vector3(0.24f, 0.045f, 0.075f), 0.016f, 2), r.stone,
            new Vector3(0f, 0.05f, 0.08f), Vector3.zero, Vector3.one);
        // 눈: 네모난 구멍 속에 금 눈동자
        Mesh socket = ProceduralMeshLibrary.GetRoundedBox("RBox_RelicIdolSocket", new Vector3(0.06f, 0.04f, 0.03f), 0.01f, 2);
        for (int side = -1; side <= 1; side += 2)
        {
            Place(head, "EyeSocket", socket, m.trapHole, new Vector3(side * 0.055f, 0.01f, 0.115f), new Vector3(0f, 0f, side * -6f), Vector3.one);
            Place(head, "EyeGold", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicIdolEyeGold", 1, 0.01f, 94), m.treasure,
                new Vector3(side * 0.055f, 0.01f, 0.122f), Vector3.zero, new Vector3(0.016f, 0.016f, 0.01f));
            // 큰 귀고리: 둥근 청동 고리 (실루엣이 옆으로 넓어진다)
            Place(head, "EarRing", ProceduralMeshLibrary.GetTorus("Torus_RelicIdolEar", 0.045f, 0.01f, 20, 6), r.bronze,
                new Vector3(side * 0.155f, -0.04f, 0f), new Vector3(0f, 0f, 90f), Vector3.one); // 옆에서 보이게 세운 고리
            Place(head, "Ear", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicIdolEar2", 1, 0.05f, 95 + side), r.stone,
                new Vector3(side * 0.14f, 0.0f, 0f), Vector3.zero, new Vector3(0.025f, 0.05f, 0.03f));
        }
        Place(head, "Nose", ProceduralMeshLibrary.GetCone("Cone_RelicIdolNose2", 0.036f, 0.07f, 6), r.stone,
            new Vector3(0f, -0.025f, 0.105f), new Vector3(90f, 0f, 0f), Vector3.one);
        // 입: 어두운 틈과 아래로 난 송곳니 둘
        Place(head, "Mouth", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicIdolMouth2", new Vector3(0.1f, 0.025f, 0.02f), 0.007f, 2), m.trapHole,
            new Vector3(0f, -0.085f, 0.113f), Vector3.zero, Vector3.one);
        for (int side = -1; side <= 1; side += 2)
        {
            Place(head, "Fang", ProceduralMeshLibrary.GetCone("Cone_RelicIdolFang", 0.012f, 0.04f, 5), r.clay,
                new Vector3(side * 0.03f, -0.1f, 0.12f), new Vector3(180f, 0f, 0f), Vector3.one);
        }
        // 머리 장식: 금띠 + 부채꼴로 펼쳐진 아홉 갈래 (뒤쪽이 아니라 위로 활짝 펴서 멀리서도 읽힌다)
        Place(head, "HeadBand", ProceduralMeshLibrary.GetTorus("Torus_RelicIdolBand2", 0.12f, 0.014f, 28, 6), m.treasure,
            new Vector3(0f, 0.1f, 0f), Vector3.zero, Vector3.one);
        for (int i = -4; i <= 4; i++)
        {
            float length = 0.12f - Mathf.Abs(i) * 0.01f;
            Material material = i % 2 == 0 ? r.bronze : r.stone;
            Place(head, "Plume", ProceduralMeshLibrary.GetCone("Cone_RelicIdolPlume", 0.02f, length, 5), material,
                new Vector3(i * 0.032f, 0.115f + (4 - Mathf.Abs(i)) * 0.005f, -0.01f), new Vector3(0f, 0f, -i * 15f), new Vector3(1f, 0.5f, 1f));
        }
        Place(head, "Moss", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicIdolMoss2", 1, 0.1f, 97), m.leavesOlive,
            new Vector3(-0.09f, 0.11f, 0.04f), Vector3.zero, new Vector3(0.05f, 0.03f, 0.045f));

        // 옆으로 쓰러져 누운 머리 (귀고리 쪽이 땅에 닿는다)
        return new Result { colliderCenter = new Vector3(0f, 0.21f, 0f), colliderSize = new Vector3(0.62f, 0.42f, 0.34f), gripHeight = 0.3f,
            heldWidth = 0.44f, restHeight = 0.2f, restEuler = new Vector3(0f, 0f, 78f), facesCarrier = true };
    }

    // ---------------------------------------------------------------- 4. 별자리 천문 고리 (속이 뚫린 청동 고리 + 가운데 태양구)

    private static Result BuildAstrolabe(Transform v, TestMapMaterials m, RelicMaterials r)
    {
        Transform ring = Group("Ring", v, Vector3.zero, Vector3.zero);
        // 부러진 기둥 토막: 받침에서 뜯겨 나온 거친 끝이 고리 아래에 붙어 있다
        Place(v, "PostStub", NatureMeshLibrary.GetTaperedCylinder("Taper_RelicAstroPost", 0.035f, 0.028f, 0.12f, 8), r.bronze,
            new Vector3(0f, -0.3f, 0f), Vector3.zero, Vector3.one);
        Place(v, "PostBreak", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicAstroBreak", 1, 0.2f, 108), r.bronze,
            new Vector3(0f, -0.3f, 0f), Vector3.zero, new Vector3(0.05f, 0.03f, 0.045f));
        // 큰 바깥 고리 (청동) + 눈금 열두 개
        Place(ring, "OuterRing", ProceduralMeshLibrary.GetTorus("Torus_RelicAstroOuter", 0.2f, 0.018f, 36, 8), r.bronze,
            Vector3.zero, new Vector3(90f, 0f, 0f), Vector3.one);
        Mesh tick = ProceduralMeshLibrary.GetRoundedBox("RBox_RelicAstroTick", new Vector3(0.012f, 0.03f, 0.02f), 0.004f, 2);
        for (int i = 0; i < 12; i++)
        {
            float angle = i * 30f;
            Vector3 dir = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad), 0f);
            Place(ring, "Tick", tick, i % 3 == 0 ? m.treasure : r.bronze, dir * 0.2f, new Vector3(0f, 0f, -angle), Vector3.one);
        }
        // 안쪽 고리는 비스듬히 기울어 있다 (별자리 궤도처럼) — 속이 뚫려 있어 실루엣이 다른 유물과 확 다르다
        Transform tilted = Group("InnerRingGroup", ring, Vector3.zero, new Vector3(0f, 55f, 0f));
        Place(tilted, "InnerRing", ProceduralMeshLibrary.GetTorus("Torus_RelicAstroInner", 0.14f, 0.011f, 32, 6), m.treasure,
            Vector3.zero, new Vector3(90f, 0f, 0f), Vector3.one);
        // 가로·세로 살대 (바깥 고리와 가운데를 잇는다)
        Mesh spoke = ProceduralMeshLibrary.GetRoundedBox("RBox_RelicAstroSpoke", new Vector3(0.012f, 0.18f, 0.012f), 0.004f, 2);
        for (int i = 0; i < 4; i++)
        {
            float angle = i * 90f + 45f;
            Vector3 dir = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad), 0f);
            Place(ring, "Spoke", spoke, r.bronze, dir * 0.1f, new Vector3(0f, 0f, -angle), Vector3.one);
        }
        // 가운데 태양구 (금) + 지시침 (비스듬히 가리킨다)
        Place(ring, "Sun", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicAstroSun", 1, 0.02f, 105), m.treasure,
            Vector3.zero, Vector3.zero, new Vector3(0.04f, 0.04f, 0.04f));
        Place(ring, "Pointer", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicAstroPointer", new Vector3(0.012f, 0.36f, 0.01f), 0.004f, 2), r.bronze,
            Vector3.zero, new Vector3(0f, 0f, 28f), Vector3.one);
        // 작은 별 구슬 일곱 (큰곰자리처럼 비뚤게, 안쪽 고리 둘레)
        Mesh star = NatureMeshLibrary.GetLumpySphere("Lumpy_RelicAstroStar", 1, 0.03f, 106);
        Vector2[] stars = { new Vector2(-0.1f, 0.06f), new Vector2(-0.05f, 0.09f), new Vector2(0.0f, 0.07f), new Vector2(0.05f, 0.1f),
            new Vector2(0.1f, 0.05f), new Vector2(0.08f, -0.03f), new Vector2(0.03f, -0.07f) };
        for (int i = 0; i < stars.Length; i++)
        {
            Place(ring, "Star", star, m.treasure, new Vector3(stars[i].x, stars[i].y, 0.02f), Vector3.zero, Vector3.one * (0.009f + (i % 3) * 0.004f));
        }
        // 오래된 흔적: 고리 한쪽이 끊겨 이 빠진 조각이 받침에 떨어져 있다
        Place(v, "Chip", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicAstroChip", new Vector3(0.09f, 0.02f, 0.02f), 0.007f, 2), r.bronze,
            new Vector3(0.12f, -0.2f, 0.09f), new Vector3(0f, 35f, 0f), Vector3.one);
        Place(v, "Moss", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicAstroMoss", 1, 0.1f, 107), m.leavesOlive,
            new Vector3(-0.1f, -0.19f, 0.04f), Vector3.zero, new Vector3(0.05f, 0.025f, 0.04f));

        // 고리가 비스듬히 기대어 누운 자세 (기둥 토막이 땅을 짚는다)
        return new Result { colliderCenter = new Vector3(0f, 0.2f, 0f), colliderSize = new Vector3(0.44f, 0.36f, 0.36f), gripHeight = 0.36f,
            heldWidth = 0.44f, restHeight = 0.2f, restEuler = new Vector3(-60f, 0f, 0f), facesCarrier = false };
    }

    // ---------------------------------------------------------------- 도움 함수

    // 은은한 따뜻한 점광원. 그림자 없고 깜빡이지 않는다 (CLAUDE.md 11번: 눈 피로, 의도하지 않은 발광 금지).
    private static void AddGlow(Transform relicRoot, Vector3 localPosition)
    {
        GameObject glowObject = new GameObject("Glow");
        glowObject.transform.SetParent(relicRoot, false);
        glowObject.transform.localPosition = localPosition;
        Light glow = glowObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.82f, 0.55f);
        glow.intensity = 0.7f;
        glow.range = 3.2f;
        glow.shadows = LightShadows.None;
    }

    private static Transform Group(string name, Transform parent, Vector3 localPosition, Vector3 localEuler)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        group.localPosition = localPosition;
        group.localRotation = Quaternion.Euler(localEuler);
        return group;
    }

    private static void Place(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition, Vector3 localEuler, Vector3 scale)
    {
        NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, Quaternion.Euler(localEuler), scale, local: true);
    }
}
