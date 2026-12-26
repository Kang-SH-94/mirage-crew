// =============================================================================
// CoopStatueBuilder.cs  (에디터 전용)
// 역할: 협동 석상 들것(CoopStatue)과 "내려놓는 자리" 표시의 모양을 만든다.
//         석상 들것 : 굵은 막대 두 개 위에 널을 깔고, 그 위에 금빛 가면 우상(대원 가면을 닮은 옛 석상)이 앉아 있다.
//                     막대는 양쪽으로 길게 나와 있어 두 사람이 앞뒤 끝을 잡는다 (막대에 밧줄 감김, 발받침 네 개).
//         내려놓는 자리 : 낮은 돌을 둥글게 두른 빈터, 가운데 금띠를 두른 세운 돌 (멀리서도 "여기 놓는 곳"으로 보인다).
// 붙이는 곳: 어디에도 붙이지 않는다. ExpeditionMapBuilder가 불러 쓴다.
//
// 읽기 규칙 (CLAUDE.md 11번): 기믹은 모양만 봐도 뜻이 보여야 한다. 양끝이 길게 나온 막대 = "둘이 들어야 하는 것".
// 크기: 막대 길이 3m (한 명이 양쪽을 다 못 잡는다), 석상 높이 약 1.2m. 땅에 닿는 곳(발받침)은 바닥에 얹힌다.
// =============================================================================
using UnityEditor;
using UnityEngine;

public static class CoopStatueBuilder
{
    private const float PoleLength = 3f;
    private const float PoleHeight = 0.25f;   // 막대 높이 (땅에서). 들리면 허리 높이가 된다
    private const float PoleSpacing = 0.3f;   // 막대 두 개의 z 위치 (±)
    private const float GripEnd = 1.35f;      // 손이 가는 막대 끝 (루트에서 ±)

    /// <summary>석상 들것을 만든다. groundPosition은 땅 표면, yaw는 들것 긴 쪽(+X)이 향하는 방향의 기준 회전.</summary>
    public static CoopStatue BuildStatue(Transform parent, string name, Vector3 groundPosition, float yaw, TestMapMaterials m)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(groundPosition, Quaternion.Euler(0f, yaw, 0f));
        Transform body = root.transform;

        // ---- 막대 두 개 (X축 방향, 양쪽으로 길게). 원기둥은 +Y로 서 있어서 Z축으로 90도 돌리면 -X를 향한다.
        Mesh pole = RegionMeshKit.Cylinder(0.055f, 0.05f, PoleLength, 8);
        for (int side = -1; side <= 1; side += 2)
        {
            Place(body, "Pole", pole, m.bark, new Vector3(PoleLength * 0.5f, PoleHeight, side * PoleSpacing), Quaternion.Euler(0f, 0f, 90f));
            // 막대 끝 마개 (잘린 단면): 닫힌 모양으로
            Mesh cap = RegionMeshKit.Cylinder(0.05f, 0.05f, 0.03f, 8);
            Place(body, "PoleCap", cap, m.plankLight, new Vector3(PoleLength * 0.5f + 0.0f, PoleHeight, side * PoleSpacing), Quaternion.Euler(0f, 0f, -90f));
            Place(body, "PoleCap", cap, m.plankLight, new Vector3(-PoleLength * 0.5f - 0.03f, PoleHeight, side * PoleSpacing), Quaternion.Euler(0f, 0f, -90f));
            // 발받침 네 개: 땅에서 막대까지 (내려놓았을 때 막대가 땅에 닿지 않게 받친다)
            Mesh leg = RegionMeshKit.Cylinder(0.05f, 0.045f, PoleHeight - 0.04f, 7);
            Place(body, "Leg", leg, m.bark, new Vector3(-0.95f, 0f, side * PoleSpacing), Quaternion.identity);
            Place(body, "Leg", leg, m.bark, new Vector3(0.95f, 0f, side * PoleSpacing), Quaternion.identity);
        }

        // ---- 널 깔개와 가로대
        Mesh deck = ProceduralMeshLibrary.GetRoundedBox("RBox_CoopDeck", new Vector3(1.7f, 0.08f, 1.0f), 0.02f, 2);
        Place(body, "Deck", deck, m.plankLight, new Vector3(0f, PoleHeight + 0.09f, 0f), Quaternion.identity);
        Mesh beam = ProceduralMeshLibrary.GetRoundedBox("RBox_CoopBeam", new Vector3(0.12f, 0.07f, 0.9f), 0.02f, 1);
        Place(body, "Beam", beam, m.plankDark, new Vector3(-0.55f, PoleHeight + 0.04f, 0f), Quaternion.identity);
        Place(body, "Beam", beam, m.plankDark, new Vector3(0.55f, PoleHeight + 0.04f, 0f), Quaternion.identity);

        // ---- 밧줄 감김: 막대 둘레 (막대 방향이 X라 도넛을 Z축으로 90도)
        Mesh ring = ProceduralMeshLibrary.GetTorus("Torus_CoopLash", 0.065f, 0.014f, 12, 5);
        for (int side = -1; side <= 1; side += 2)
        {
            foreach (float x in new[] { -0.55f, 0.55f, -GripEnd + 0.25f, GripEnd - 0.25f })
            {
                Place(body, "Lash", ring, m.rope, new Vector3(x, PoleHeight, side * PoleSpacing), Quaternion.Euler(0f, 0f, 90f));
            }
        }

        // ---- 석상: 받침돌 + 앉은 가면 우상 (얼굴이 +Z)
        float deckTop = PoleHeight + 0.13f;
        Mesh plinth = ProceduralMeshLibrary.GetRoundedBox("RBox_CoopPlinth", new Vector3(1.0f, 0.2f, 0.7f), 0.04f, 2);
        Place(body, "Plinth", plinth, m.boulder, new Vector3(0f, deckTop + 0.1f, 0f), Quaternion.identity);
        float figureBase = deckTop + 0.2f;
        Mesh torso = NatureMeshLibrary.GetTaperedCylinder("Taper_CoopTorso", 0.3f, 0.2f, 0.5f, 10);
        Place(body, "Torso", torso, m.boulder, new Vector3(0f, figureBase, 0f), Quaternion.identity);
        Mesh belt = ProceduralMeshLibrary.GetTorus("Torus_CoopBelt", 0.26f, 0.03f, 16, 6);
        Place(body, "GoldBelt", belt, m.treasure, new Vector3(0f, figureBase + 0.18f, 0f), Quaternion.identity);
        Mesh head = NatureMeshLibrary.GetLumpySphere("Lumpy_CoopHead", 2, 0.01f, 17);
        float headY = figureBase + 0.68f;
        Place(body, "Head", head, m.boulder, new Vector3(0f, headY, 0f), Quaternion.identity, new Vector3(0.21f, 0.24f, 0.2f));
        // 가면 얼굴: 둥글납작한 금빛 가면 + 뚫린 눈 둘 (대원 가면과 닮은 옛 유물)
        Place(body, "Mask", head, m.treasure, new Vector3(0f, headY, 0.12f), Quaternion.identity, new Vector3(0.17f, 0.2f, 0.07f));
        Place(body, "Eye", head, m.trapHole, new Vector3(-0.065f, headY + 0.03f, 0.185f), Quaternion.identity, new Vector3(0.04f, 0.03f, 0.015f));
        Place(body, "Eye", head, m.trapHole, new Vector3(0.065f, headY + 0.03f, 0.185f), Quaternion.identity, new Vector3(0.04f, 0.03f, 0.015f));
        // 관: 머리 위 금빛 뿔 세 개
        Mesh crown = ProceduralMeshLibrary.GetCone("Cone_CoopCrown", 0.045f, 0.22f, 6);
        Place(body, "Crown", crown, m.treasure, new Vector3(0f, headY + 0.34f, 0f), Quaternion.identity);
        Place(body, "Crown", crown, m.treasure, new Vector3(-0.12f, headY + 0.29f, 0f), Quaternion.Euler(0f, 0f, 24f), Vector3.one * 0.8f);
        Place(body, "Crown", crown, m.treasure, new Vector3(0.12f, headY + 0.29f, 0f), Quaternion.Euler(0f, 0f, -24f), Vector3.one * 0.8f);
        // 가슴에 모은 두 팔
        Mesh arm = NatureMeshLibrary.GetTaperedCylinder("Taper_CoopArm", 0.06f, 0.05f, 0.32f, 8);
        Place(body, "Arm", arm, m.boulder, new Vector3(-0.2f, figureBase + 0.26f, 0.12f), Quaternion.Euler(60f, 0f, -35f));
        Place(body, "Arm", arm, m.boulder, new Vector3(0.2f, figureBase + 0.26f, 0.12f), Quaternion.Euler(60f, 0f, 35f));

        // ---- 걸어 다니는 사람이 부딪히는 충돌체 (석상·깔개·받침 전체). 들리면 CoopStatue가 끈다.
        GameObject solidObject = new GameObject("Solid");
        solidObject.transform.SetParent(body, false);
        BoxCollider solid = solidObject.AddComponent<BoxCollider>();
        solid.center = new Vector3(0f, 0.75f, 0f);
        solid.size = new Vector3(1.7f, 1.5f, 1.0f);

        // ---- 손 목표 (막대 끝, 두 막대의 가운데)
        Transform gripA = CreatePoint("GripA", body, new Vector3(-GripEnd, PoleHeight, 0f));
        Transform gripB = CreatePoint("GripB", body, new Vector3(GripEnd, PoleHeight, 0f));

        CoopStatue statue = root.AddComponent<CoopStatue>();
        EditorAssetUtility.SetReference(statue, "gripA", gripA);
        EditorAssetUtility.SetReference(statue, "gripB", gripB);
        EditorAssetUtility.SetReference(statue, "solidCollider", solid);
        // E 안내가 막대 끝에서도 뜨게 닿는 거리를 넓힌다 (기본 1.6m는 루트 가운데 기준이라 막대 끝에 못 닿는다)
        SerializedObject serialized = new SerializedObject(statue);
        serialized.FindProperty("interactRange").floatValue = 3.2f;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return statue;
    }

    /// <summary>
    /// 석상을 내려놓는 자리: 낮은 돌을 둥글게 두르고 가운데에 금띠 세운 돌을 둔다. 돌 높이는 각자 땅 표면에 맞춘다.
    /// </summary>
    public static Transform BuildDeliverySpot(Transform parent, string name, Vector2 center, float radius, TestMapMaterials m)
    {
        float centerHeight = TestMapLayout.GetSurfaceHeight(center.x, center.y);
        Transform root = new GameObject(name).transform;
        root.SetParent(parent, false);
        root.position = new Vector3(center.x, centerHeight, center.y);

        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        int count = 14;
        for (int i = 0; i < count; i++)
        {
            float angle = i * Mathf.PI * 2f / count;
            float x = center.x + Mathf.Cos(angle) * radius;
            float z = center.y + Mathf.Sin(angle) * radius;
            float y = TestMapLayout.GetSurfaceHeight(x, z);
            float size = 0.22f + 0.08f * ((i * 37) % 5) / 4f;
            // 둥근 바위는 반 정도 땅에 묻어 앉힌다 (떠 보이지 않게)
            Place(root, "RingStone", stone, m.boulder, new Vector3(x, y + size * 0.35f, z) - root.position,
                Quaternion.Euler(0f, i * 53f, 0f), new Vector3(size * 1.3f, size * 0.9f, size));
        }

        // 가운데 세운 돌 (사람 허리 높이) + 금띠 + 위에 얹은 둥근 돌
        Mesh pillar = NatureMeshLibrary.GetTaperedCylinder("Taper_DeliveryPillar", 0.32f, 0.26f, 1.0f, 8);
        Place(root, "Pillar", pillar, m.boulder, new Vector3(0f, -0.05f, 0f), Quaternion.identity);
        Mesh band = ProceduralMeshLibrary.GetTorus("Torus_DeliveryBand", 0.3f, 0.035f, 16, 6);
        Place(root, "GoldBand", band, m.treasure, new Vector3(0f, 0.6f, 0f), Quaternion.identity);
        Place(root, "PillarTop", stone, m.boulder, new Vector3(0f, 1.0f, 0f), Quaternion.identity, new Vector3(0.3f, 0.2f, 0.3f));
        return root;
    }

    private static Transform CreatePoint(string name, Transform parent, Vector3 localPosition)
    {
        Transform point = new GameObject(name).transform;
        point.SetParent(parent, false);
        point.localPosition = localPosition;
        return point;
    }

    private static void Place(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition, Quaternion localRotation)
    {
        NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, localRotation, Vector3.one, local: true);
    }

    private static void Place(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition, Quaternion localRotation, Vector3 scale)
    {
        NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, localRotation, scale, local: true);
    }
}
