// =============================================================================
// RelicShapeBuilder.cs  (에디터 전용)
// 역할: 유물 네 가지의 겉모습을 코드로 만든다. 모두 고대 유적에서 나온 낡고 신비로운 물건이고,
//       멀리서 실루엣만 봐도 서로 다르게 보이게 모양·재질·문양을 달리했다.
//         금이 간 가면 조각 / 문자가 새겨진 석판 / 이끼 낀 우상 머리 / 별자리 원반
// 붙이는 곳: 붙이지 않는다. RewardSystemBuilder.BuildRelic이 유물을 만들 때 부른다.
//
// 규칙(CLAUDE.md 11번): 단순 도형(큐브, 원기둥)을 그대로 쓰지 않는다 → 둥근 모서리, 금, 이 빠진 조각, 새긴 홈, 받침돌을 단다.
//   크기는 두 팔로 안을 수 있는 정도(높이 약 0.5m). 바닥 가운데가 기준점(땅에 닿는 곳)이다.
//   얼굴이 있는 유물은 들었을 때 안은 사람 쪽을 보게(Visual을 180도 돌려) 1인칭에서도 문양이 보인다.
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
    }

    public static Result Build(RelicKind kind, Transform visual, TestMapMaterials m, Material clay)
    {
        Result result;
        switch (kind)
        {
            case RelicKind.InscribedTablet: result = BuildTablet(visual, m); break;
            case RelicKind.IdolHead: result = BuildIdolHead(visual, m); break;
            case RelicKind.StarDisc: result = BuildStarDisc(visual, m); break;
            default: result = BuildCrackedMask(visual, m, clay); break;
        }
        if (kind != RelicKind.StarDisc)
        {
            visual.localRotation = Quaternion.Euler(0f, 180f, 0f); // 얼굴이 안은 사람 쪽을 본다
        }
        AddGlow(visual.parent, new Vector3(0f, result.gripHeight + 0.1f, 0f));
        return result;
    }

    // ---------------------------------------------------------------- 금이 간 가면 조각

    private static Result BuildCrackedMask(Transform v, TestMapMaterials m, Material clay)
    {
        // 받침돌: 가면을 세워 두는 낮은 돌
        Place(v, "Stand", NatureMeshLibrary.GetTaperedCylinder("Taper_RelicMaskStand", 0.17f, 0.13f, 0.12f, 10), m.boulder,
            Vector3.zero, Vector3.zero, Vector3.one);
        // 가면 얼굴: 둥글게 부푼 껍데기. 위로 갸름하고 조금 뒤로 젖혔다.
        Transform mask = Group("Mask", v, new Vector3(0f, 0.31f, 0f), new Vector3(-8f, 0f, 0f));
        Place(mask, "Shell", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicMaskShell", 1, 0.025f, 61), clay,
            Vector3.zero, Vector3.zero, new Vector3(0.16f, 0.21f, 0.085f));
        Mesh slit = ProceduralMeshLibrary.GetRoundedBox("RBox_RelicMaskSlit", new Vector3(0.07f, 0.022f, 0.03f), 0.008f, 2);
        for (int side = -1; side <= 1; side += 2)
        {
            // 뚫린 눈 (기울어진 홈) — 안쪽이 어둡다
            Place(mask, "Eye", slit, m.trapHole, new Vector3(side * 0.062f, 0.04f, 0.072f), new Vector3(0f, 0f, side * -16f), Vector3.one);
            // 볼의 가는 줄무늬
            Place(mask, "CheekLine", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicMaskLine", new Vector3(0.01f, 0.07f, 0.012f), 0.004f, 2),
                m.plankDark, new Vector3(side * 0.085f, -0.05f, 0.062f), new Vector3(0f, 0f, side * 12f), Vector3.one);
        }
        // 콧대와 입 (길쭉한 틈)
        Place(mask, "NoseRidge", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicMaskNose", new Vector3(0.035f, 0.11f, 0.04f), 0.012f, 2),
            clay, new Vector3(0f, -0.01f, 0.078f), Vector3.zero, Vector3.one);
        Place(mask, "Mouth", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicMaskMouth", new Vector3(0.075f, 0.016f, 0.03f), 0.006f, 2),
            m.trapHole, new Vector3(0f, -0.1f, 0.068f), Vector3.zero, Vector3.one);
        // 이마의 금빛 띠 (낡아서 폭이 좁다)
        Place(mask, "GoldBand", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicMaskGold", new Vector3(0.15f, 0.014f, 0.03f), 0.005f, 2),
            m.treasure, new Vector3(0f, 0.125f, 0.066f), Vector3.zero, Vector3.one);
        // 가로지르는 큰 금: 어둡고 가는 홈이 비스듬히 간다
        Place(mask, "Crack", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicMaskCrack", new Vector3(0.012f, 0.24f, 0.016f), 0.004f, 2),
            m.trapHole, new Vector3(0.035f, 0.01f, 0.083f), new Vector3(0f, 0f, 16f), Vector3.one);
        // 떨어져 나온 파편이 받침 앞에 놓여 있다 (이 빠진 느낌)
        Place(v, "Chip", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicMaskChip", 1, 0.05f, 77), clay,
            new Vector3(0.15f, 0.03f, -0.07f), new Vector3(0f, 40f, 0f), new Vector3(0.07f, 0.035f, 0.05f));

        return new Result { colliderCenter = new Vector3(0f, 0.27f, 0f), colliderSize = new Vector3(0.4f, 0.54f, 0.34f), gripHeight = 0.3f };
    }

    // ---------------------------------------------------------------- 문자가 새겨진 석판

    private static Result BuildTablet(Transform v, TestMapMaterials m)
    {
        // 받침: 석판이 꽂힌 낮은 돌 받침
        Place(v, "Plinth", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicTabletPlinth", new Vector3(0.42f, 0.08f, 0.17f), 0.02f, 2), m.boulder,
            new Vector3(0f, 0.04f, 0f), Vector3.zero, Vector3.one);
        // 석판 본체: 둥근 모서리, 살짝 기울어 선 돌판
        Transform slab = Group("Slab", v, new Vector3(0f, 0.08f, 0f), new Vector3(-6f, 0f, 0f));
        Place(slab, "Body", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicTablet", new Vector3(0.34f, 0.44f, 0.07f), 0.02f, 3), m.cliffRock,
            new Vector3(0f, 0.22f, 0f), Vector3.zero, Vector3.one);
        // 새긴 글자 줄: 길이가 제각각인 어두운 홈을 위에서 아래로
        float[] widths = { 0.22f, 0.15f, 0.24f, 0.18f, 0.2f };
        for (int row = 0; row < widths.Length; row++)
        {
            float y = 0.36f - row * 0.052f;
            Place(slab, "GlyphRow", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicGlyphRow", new Vector3(widths[row], 0.014f, 0.012f), 0.004f, 2),
                m.trapHole, new Vector3((row % 2 == 0 ? -0.02f : 0.02f), y, 0.036f), Vector3.zero, Vector3.one);
            // 줄 사이의 작은 글자 덩어리
            Place(slab, "GlyphDot", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicGlyphDot", new Vector3(0.02f, 0.02f, 0.012f), 0.005f, 2),
                m.trapHole, new Vector3(-0.12f + row * 0.05f, y - 0.022f, 0.036f), Vector3.zero, Vector3.one);
        }
        // 맨 위 금빛 문장 (둥근 고리)
        Place(slab, "SealRing", ProceduralMeshLibrary.GetTorus("Torus_RelicTabletSeal", 0.05f, 0.009f, 20, 6), m.treasure,
            new Vector3(0f, 0.38f, 0.04f), new Vector3(90f, 0f, 0f), Vector3.one);
        // 금: 모서리에서 내려오는 가는 균열, 그리고 이 빠진 오른쪽 윗모서리
        Place(slab, "Crack", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicTabletCrack", new Vector3(0.01f, 0.2f, 0.014f), 0.003f, 2),
            m.trapHole, new Vector3(0.1f, 0.3f, 0.037f), new Vector3(0f, 0f, 24f), Vector3.one);
        Place(v, "Chip", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicTabletChip", 1, 0.05f, 83), m.cliffRock,
            new Vector3(-0.18f, 0.03f, 0.1f), new Vector3(0f, 25f, 0f), new Vector3(0.06f, 0.035f, 0.05f));

        return new Result { colliderCenter = new Vector3(0f, 0.26f, 0f), colliderSize = new Vector3(0.44f, 0.52f, 0.24f), gripHeight = 0.3f };
    }

    // ---------------------------------------------------------------- 우상 머리

    private static Result BuildIdolHead(Transform v, TestMapMaterials m)
    {
        Place(v, "Base", NatureMeshLibrary.GetTaperedCylinder("Taper_RelicIdolBase", 0.17f, 0.13f, 0.1f, 10), m.boulder, Vector3.zero, Vector3.zero, Vector3.one);
        Place(v, "Neck", NatureMeshLibrary.GetTaperedCylinder("Taper_RelicIdolNeck", 0.1f, 0.085f, 0.1f, 10), m.boulderMoss,
            new Vector3(0f, 0.1f, 0f), Vector3.zero, Vector3.one);
        Transform head = Group("Head", v, new Vector3(0f, 0.3f, 0f), Vector3.zero);
        Place(head, "Skull", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicIdolSkull", 1, 0.03f, 91), m.boulderMoss,
            Vector3.zero, Vector3.zero, new Vector3(0.14f, 0.16f, 0.135f));
        // 무거운 이마 능선과 감은 눈, 뭉툭한 코, 굳게 다문 입
        Place(head, "Brow", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicIdolBrow", new Vector3(0.21f, 0.04f, 0.07f), 0.015f, 2), m.boulderMoss,
            new Vector3(0f, 0.04f, 0.085f), Vector3.zero, Vector3.one);
        Mesh closedEye = ProceduralMeshLibrary.GetRoundedBox("RBox_RelicIdolEye", new Vector3(0.055f, 0.012f, 0.02f), 0.005f, 2);
        for (int side = -1; side <= 1; side += 2)
        {
            Place(head, "ClosedEye", closedEye, m.trapHole, new Vector3(side * 0.05f, 0.005f, 0.122f), new Vector3(0f, 0f, side * -8f), Vector3.one);
            Place(head, "Ear", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicIdolEar", 1, 0.05f, 93 + side), m.boulderMoss,
                new Vector3(side * 0.138f, -0.01f, 0f), Vector3.zero, new Vector3(0.025f, 0.05f, 0.03f));
        }
        Place(head, "Nose", ProceduralMeshLibrary.GetCone("Cone_RelicIdolNose", 0.032f, 0.07f, 6), m.boulderMoss,
            new Vector3(0f, -0.02f, 0.1f), new Vector3(90f, 0f, 0f), Vector3.one);
        Place(head, "Mouth", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicIdolMouth", new Vector3(0.08f, 0.014f, 0.02f), 0.005f, 2), m.trapHole,
            new Vector3(0f, -0.085f, 0.115f), Vector3.zero, Vector3.one);
        // 금빛 관 띠와 뾰족한 세 가닥
        Place(head, "GoldBand", ProceduralMeshLibrary.GetTorus("Torus_RelicIdolBand", 0.115f, 0.012f, 28, 6), m.treasure,
            new Vector3(0f, 0.095f, 0f), Vector3.zero, Vector3.one);
        for (int i = -1; i <= 1; i++)
        {
            Place(head, "Spike", ProceduralMeshLibrary.GetCone("Cone_RelicIdolSpike", 0.022f, i == 0 ? 0.1f : 0.07f, 6), m.boulder,
                new Vector3(i * 0.06f, 0.13f, 0f), new Vector3(0f, 0f, -i * 14f), Vector3.one);
        }
        // 얼굴 한쪽에 이끼 덩어리 (오래 묻혀 있던 흔적)
        Place(head, "Moss", NatureMeshLibrary.GetLumpySphere("Lumpy_RelicIdolMoss", 1, 0.1f, 97), m.leavesOlive,
            new Vector3(-0.09f, 0.1f, 0.05f), Vector3.zero, new Vector3(0.05f, 0.03f, 0.045f));

        return new Result { colliderCenter = new Vector3(0f, 0.27f, 0f), colliderSize = new Vector3(0.38f, 0.54f, 0.36f), gripHeight = 0.3f };
    }

    // ---------------------------------------------------------------- 별자리 원반

    private static Result BuildStarDisc(Transform v, TestMapMaterials m)
    {
        // 받침돌과 기둥 위에 원반이 비스듬히 세워져 있다
        Place(v, "Base", NatureMeshLibrary.GetTaperedCylinder("Taper_RelicDiscBase", 0.16f, 0.12f, 0.08f, 10), m.boulder, Vector3.zero, Vector3.zero, Vector3.one);
        Place(v, "Post", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicDiscPost", new Vector3(0.06f, 0.12f, 0.06f), 0.015f, 2), m.boulder,
            new Vector3(0f, 0.14f, 0f), Vector3.zero, Vector3.one);
        Transform disc = Group("Disc", v, new Vector3(0f, 0.36f, 0f), new Vector3(-12f, 0f, 0f));
        // 원반 몸체(돌)와 바깥 금테
        Place(disc, "Plate", NatureMeshLibrary.GetTaperedCylinder("Taper_RelicDiscPlate", 0.17f, 0.17f, 0.035f, 24), m.cliffRock,
            new Vector3(0f, 0f, -0.0175f), new Vector3(90f, 0f, 0f), Vector3.one);
        Place(disc, "OuterRing", ProceduralMeshLibrary.GetTorus("Torus_RelicDiscOuter", 0.172f, 0.014f, 32, 6), m.treasure,
            Vector3.zero, new Vector3(90f, 0f, 0f), Vector3.one);
        Place(disc, "InnerRing", ProceduralMeshLibrary.GetTorus("Torus_RelicDiscInner", 0.1f, 0.008f, 28, 6), m.treasure,
            new Vector3(0f, 0f, 0.02f), new Vector3(90f, 0f, 0f), Vector3.one);
        // 별자리: 크기가 다른 금빛 점 일곱 개 (큰곰자리처럼 비뚤게)
        Vector2[] stars =
        {
            new Vector2(-0.09f, 0.06f), new Vector2(-0.04f, 0.075f), new Vector2(0.01f, 0.05f), new Vector2(0.05f, 0.075f),
            new Vector2(0.09f, 0.03f), new Vector2(0.065f, -0.025f), new Vector2(0.03f, -0.06f),
        };
        Mesh star = NatureMeshLibrary.GetLumpySphere("Lumpy_RelicDiscStar", 1, 0.03f, 101);
        for (int i = 0; i < stars.Length; i++)
        {
            float size = 0.01f + (i % 3) * 0.004f;
            Place(disc, "Star", star, m.treasure, new Vector3(stars[i].x, stars[i].y, 0.022f), Vector3.zero, Vector3.one * size);
        }
        // 가장자리의 뾰족한 여덟 방위 톱니
        Mesh tooth = ProceduralMeshLibrary.GetCone("Cone_RelicDiscTooth", 0.018f, 0.05f, 6);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * 45f;
            Vector3 dir = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad), 0f);
            Place(disc, "Tooth", tooth, m.treasure, dir * 0.185f, new Vector3(0f, 0f, -angle), Vector3.one);
        }
        // 금: 원반을 가로지르는 균열 하나
        Place(disc, "Crack", ProceduralMeshLibrary.GetRoundedBox("RBox_RelicDiscCrack", new Vector3(0.008f, 0.16f, 0.012f), 0.003f, 2),
            m.trapHole, new Vector3(-0.06f, -0.07f, 0.02f), new Vector3(0f, 0f, 30f), Vector3.one);

        return new Result { colliderCenter = new Vector3(0f, 0.3f, 0f), colliderSize = new Vector3(0.42f, 0.6f, 0.3f), gripHeight = 0.36f };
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
