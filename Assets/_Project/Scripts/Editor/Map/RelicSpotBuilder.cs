// =============================================================================
// RelicSpotBuilder.cs  (에디터 전용)
// 역할: 유물이 "발견되는 자리"를 만든다. 유물이 평지에 덩그러니 놓여 있지 않고, 사연 있는 자리에 있게 한다.
//         0 반쯤 묻힌 흙더미 / 1 무너진 제단 / 2 쓰러진 탐험가 배낭 / 3 무너진 벽감
//       자리는 유물과 따로 만든다 (유물을 들어도 자리는 그대로 남고, 파헤친 흔적이 나타난다).
// 붙이는 곳: 붙이지 않는다. RewardSystemBuilder.BuildRelic이 부른다.
//
// 누가 무엇을 모르게 되나: 빈 자리를 본 사람은 "누가 먼저 가져갔다"는 것만 안다 (누가인지는 모른다).
// 규칙: 받침 없이 눕거나 기댄 유물, 큰 덩어리(무릎 높이 넘는 것)는 충돌체, 닫힌 메시, 접지(그림자·흙 자국).
//       유물 바로 주위(반지름 0.55m)는 비워 둔다 → 손이 닿고 안을 수 있다.
// =============================================================================
using UnityEngine;

public static class RelicSpotBuilder
{
    public const int SpotKindCount = 4;

    /// <summary>자리를 만들고, 유물 모양을 자리에 맞게 조정한다 (묻기 등). groundPosition = 유물 뿌리가 놓이는 땅 위 점.</summary>
    public static void Build(Transform parent, int relicId, Vector3 groundPosition, float yaw, Transform relic,
        RelicRestPose pose, TestMapMaterials m, RelicShapeBuilder.RelicMaterials r)
    {
        int kind = relicId % SpotKindCount;
        GameObject spot = new GameObject("RelicSpot_" + (relicId + 1) + "_" + KindName(kind));
        spot.transform.SetParent(parent, false);
        spot.transform.SetPositionAndRotation(groundPosition, Quaternion.Euler(0f, yaw, 0f));
        System.Random random = new System.Random(5000 + relicId * 31);

        switch (kind)
        {
            case 0: BuildMound(spot.transform, pose, m, r, random); break;
            case 1: BuildAltar(spot.transform, m, r, random); break;
            case 2: BuildPack(spot.transform, m, r, random); break;
            default: BuildNiche(spot.transform, m, r, random); break;
        }

        // 떠난 뒤의 흔적: 파헤친 어두운 흙 자국과 흩어진 돌 (처음엔 꺼져 있다)
        Transform mark = new GameObject("TakenMark").transform;
        mark.SetParent(spot.transform, false);
        Place(mark, "Scuff", NatureMeshLibrary.GetLumpySphere("Lumpy_SpotScuff", 1, 0.12f, 301), m.plankDark,
            new Vector3(0f, 0.005f, 0f), Vector3.zero, new Vector3(0.5f, 0.012f, 0.4f));
        for (int i = 0; i < 5; i++)
        {
            float angle = i * 72f + (float)random.NextDouble() * 30f;
            float radius = 0.45f + (float)random.NextDouble() * 0.25f;
            float size = 0.04f + (float)random.NextDouble() * 0.04f;
            Place(mark, "Scatter", NatureMeshLibrary.GetLumpySphere("Lumpy_SpotScatter", 1, 0.2f, 302 + i), m.boulder,
                new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * radius, size * 0.4f, Mathf.Cos(angle * Mathf.Deg2Rad) * radius),
                new Vector3(0f, angle, 0f), new Vector3(size, size * 0.7f, size * 0.9f));
        }
        RelicSpot component = spot.AddComponent<RelicSpot>();
        component.Configure(relic, mark.gameObject);
    }

    private static string KindName(int kind)
    {
        switch (kind)
        {
            case 0: return "BuriedMound";
            case 1: return "CollapsedAltar";
            case 2: return "FallenPack";
            default: return "WallNiche";
        }
    }

    // ---------------------------------------------------------------- 0. 반쯤 묻힌 흙더미
    // 여러 겹의 둥근 흙덩이로 쌓은 더미가 유물 뒤쪽에서 솟아 한쪽을 덮는다. 뿌리, 깨진 항아리 조각, 삭은 밧줄, 풀이 얽힌다.
    private static void BuildMound(Transform s, RelicRestPose pose, TestMapMaterials m, RelicShapeBuilder.RelicMaterials r, System.Random random)
    {
        pose.OffsetRestHeight(-0.07f); // 유물을 흙에 살짝 묻는다 (납작한 밑이 아니라서 자연스럽다)

        // 큰 더미: 뒤쪽에 낮은 언덕 + 양옆으로 흘러내린 흙 (반지름 0.55 안쪽은 비운다)
        GameObject main = Place(s, "MoundMain", NatureMeshLibrary.GetLumpySphere("Lumpy_MoundMain", 2, 0.14f, 311), m.path,
            new Vector3(0f, 0.05f, -0.72f), new Vector3(0f, 20f, 0f), new Vector3(0.62f, 0.34f, 0.5f));
        NatureDecorator.AddSolidCollider(main);
        Place(s, "MoundCrown", NatureMeshLibrary.GetLumpySphere("Lumpy_MoundCrown", 2, 0.16f, 312), m.path,
            new Vector3(-0.12f, 0.2f, -0.62f), new Vector3(0f, -30f, 0f), new Vector3(0.38f, 0.2f, 0.3f));
        Place(s, "MoundSideL", NatureMeshLibrary.GetLumpySphere("Lumpy_MoundSide", 2, 0.18f, 313), m.path,
            new Vector3(-0.62f, 0.0f, -0.28f), new Vector3(0f, 40f, 0f), new Vector3(0.3f, 0.12f, 0.2f));
        Place(s, "MoundSideR", NatureMeshLibrary.GetLumpySphere("Lumpy_MoundSide2", 2, 0.18f, 314), m.path,
            new Vector3(0.64f, 0.0f, -0.3f), new Vector3(0f, -35f, 0f), new Vector3(0.28f, 0.1f, 0.2f));
        // 유물 끝자락을 덮은 흙 (유물이 파묻혀 있던 흔적)
        Place(s, "SoilOverRelic", NatureMeshLibrary.GetLumpySphere("Lumpy_MoundOver", 1, 0.2f, 315), m.path,
            new Vector3(0.1f, 0.03f, -0.36f), new Vector3(0f, 10f, 0f), new Vector3(0.24f, 0.09f, 0.16f));
        // 흙 부스러기(덩이)와 자갈
        for (int i = 0; i < 9; i++)
        {
            float angle = (-70f + i * 17f + (float)random.NextDouble() * 8f) * Mathf.Deg2Rad;
            float radius = 0.62f + (float)random.NextDouble() * 0.28f;
            float size = 0.03f + (float)random.NextDouble() * 0.05f;
            Place(s, "Clod", NatureMeshLibrary.GetLumpySphere("Lumpy_MoundClod", 1, 0.3f, 320 + i), i % 3 == 0 ? m.boulder : m.path,
                new Vector3(Mathf.Sin(angle) * radius * 1.1f, size * 0.35f, -Mathf.Cos(angle) * radius * 0.8f),
                new Vector3(0f, i * 40f, 0f), new Vector3(size, size * 0.65f, size * 0.9f));
        }
        // 드러난 나무뿌리 두 가닥: 더미를 가로질러 흙 속으로 들어간다
        Place(s, "Root", NatureMeshLibrary.GetTaperedCylinder("Taper_MoundRoot", 0.035f, 0.012f, 0.7f, 6), m.bark,
            new Vector3(-0.3f, 0.2f, -0.55f), new Vector3(70f, 25f, 80f), Vector3.one);
        Place(s, "Root", NatureMeshLibrary.GetTaperedCylinder("Taper_MoundRoot2", 0.028f, 0.01f, 0.55f, 6), m.bark,
            new Vector3(0.28f, 0.17f, -0.5f), new Vector3(75f, -20f, -75f), Vector3.one);
        // 깨진 항아리 조각 (구운 흙) 과 삭은 밧줄 한 사리
        Mesh shard = ProceduralMeshLibrary.GetRoundedBox("RBox_MoundShard", new Vector3(0.1f, 0.016f, 0.07f), 0.005f, 2);
        Place(s, "Shard", shard, r.clay, new Vector3(0.5f, 0.03f, -0.2f), new Vector3(8f, 30f, 6f), Vector3.one);
        Place(s, "Shard", shard, r.clay, new Vector3(0.42f, 0.02f, -0.3f), new Vector3(-6f, -50f, 10f), new Vector3(0.7f, 1f, 0.8f));
        Place(s, "RopeCoil", ProceduralMeshLibrary.GetTorus("Torus_MoundRope", 0.1f, 0.016f, 16, 5), m.rope,
            new Vector3(-0.5f, 0.03f, -0.1f), new Vector3(8f, 0f, 0f), new Vector3(1f, 1f, 1f));
        // 풀 덤불: 더미 위와 가장자리에서 자란다
        Mesh tuft = NatureMeshLibrary.GetGrassTuft("Tuft_Mound", 9, 0.28f, 0.03f, 330);
        Vector3[] tufts = { new Vector3(-0.35f, 0.24f, -0.6f), new Vector3(0.3f, 0.2f, -0.66f), new Vector3(-0.68f, 0.06f, -0.2f), new Vector3(0.7f, 0.05f, -0.22f), new Vector3(0.05f, 0.3f, -0.72f) };
        for (int i = 0; i < tufts.Length; i++)
        {
            Place(s, "Tuft", tuft, m.grassTuft, tufts[i], new Vector3(0f, i * 70f, 0f), Vector3.one * (0.8f + i * 0.07f));
        }
    }

    // ---------------------------------------------------------------- 1. 무너진 제단
    // 돌 단상이 한쪽으로 주저앉아 기울고, 부러진 기둥 토막과 계단 조각, 잔해 더미가 둘러싼다.
    private static void BuildAltar(Transform s, TestMapMaterials m, RelicShapeBuilder.RelicMaterials r, System.Random random)
    {
        // 기울어진 제단 판: 한쪽이 무너져 땅에 닿은 두꺼운 돌판 (유물 뒤쪽)
        GameObject slab = Place(s, "AltarSlab", ProceduralMeshLibrary.GetRoundedBox("RBox_AltarSlab", new Vector3(1.3f, 0.26f, 0.8f), 0.04f, 3), r.stone,
            new Vector3(0.1f, 0.2f, -0.95f), new Vector3(0f, 8f, 11f), Vector3.one);
        NatureDecorator.AddSolidCollider(slab);
        // 판을 받치던 돌덩이(반쯤 부서진 기단)
        GameObject plinth = Place(s, "Plinth", NatureMeshLibrary.GetLumpySphere("Lumpy_AltarPlinth", 2, 0.12f, 341), r.stone,
            new Vector3(-0.4f, 0.12f, -0.95f), new Vector3(0f, 20f, 0f), new Vector3(0.38f, 0.2f, 0.4f));
        NatureDecorator.AddSolidCollider(plinth);
        // 쓰러진 기둥 토막: 옆으로 누운 둥근 돌기둥 (세로 홈 장식)
        GameObject drum = Place(s, "FallenColumn", NatureMeshLibrary.GetTaperedCylinder("Taper_AltarColumn", 0.19f, 0.17f, 0.8f, 14), r.stone,
            new Vector3(0.75f, 0.19f, 0.05f), new Vector3(90f, 0f, 74f), Vector3.one);
        NatureDecorator.AddSolidCollider(drum);
        for (int i = 0; i < 4; i++)
        {
            Place(s, "ColumnGroove", ProceduralMeshLibrary.GetRoundedBox("RBox_AltarGroove", new Vector3(0.02f, 0.6f, 0.02f), 0.006f, 2), m.trapHole,
                new Vector3(0.75f - 0.1f - i * 0.01f, 0.28f + i * 0.02f, 0.05f + (i - 1.5f) * 0.09f), new Vector3(90f, 0f, 74f), Vector3.one);
        }
        // 부러진 계단 두 토막 (앞쪽에 기울어진 채)
        GameObject step = Place(s, "BrokenStep", ProceduralMeshLibrary.GetRoundedBox("RBox_AltarStep", new Vector3(0.7f, 0.14f, 0.3f), 0.025f, 2), r.stone,
            new Vector3(-0.45f, 0.07f, -0.7f), new Vector3(0f, -12f, -6f), Vector3.one);
        NatureDecorator.AddSolidCollider(step);
        // 잔해 더미: 크기 제각각인 돌조각
        for (int i = 0; i < 10; i++)
        {
            float angle = (-120f + i * 26f + (float)random.NextDouble() * 12f) * Mathf.Deg2Rad;
            float radius = 0.62f + (float)random.NextDouble() * 0.3f;
            float size = 0.05f + (float)random.NextDouble() * 0.09f;
            Place(s, "Rubble", NatureMeshLibrary.GetLumpySphere("Lumpy_AltarRubble", 1, 0.3f, 350 + i), i % 4 == 0 ? m.boulderMoss : r.stone,
                new Vector3(Mathf.Sin(angle) * radius, size * 0.4f, -Mathf.Cos(angle) * radius * 0.9f - 0.15f),
                new Vector3(0f, i * 53f, 0f), new Vector3(size, size * 0.7f, size * 0.85f));
        }
        // 금 간 자리의 이끼와 덩굴 (판 위로 늘어진다)
        Place(s, "Moss", NatureMeshLibrary.GetLumpySphere("Lumpy_AltarMoss", 1, 0.1f, 360), m.leavesOlive,
            new Vector3(0.4f, 0.34f, -0.9f), new Vector3(0f, 0f, 10f), new Vector3(0.25f, 0.04f, 0.2f));
        Place(s, "Tuft", NatureMeshLibrary.GetGrassTuft("Tuft_Altar", 8, 0.25f, 0.03f, 361), m.grassTuft,
            new Vector3(-0.75f, 0.03f, -0.55f), Vector3.zero, Vector3.one);
    }

    // ---------------------------------------------------------------- 2. 쓰러진 탐험가 배낭
    // 오래전 이 자리에서 쓰러진 탐험가의 짐: 가죽 배낭, 말아 둔 침낭, 밧줄 사리, 물통, 부서진 랜턴, 곡괭이.
    private static void BuildPack(Transform s, TestMapMaterials m, RelicShapeBuilder.RelicMaterials r, System.Random random)
    {
        // 배낭 본체 + 덮개 + 가죽끈 + 버클 (옆으로 쓰러져 있다)
        Transform pack = new GameObject("Pack").transform;
        pack.SetParent(s, false);
        pack.localPosition = new Vector3(-0.1f, 0.22f, -0.8f);
        pack.localRotation = Quaternion.Euler(0f, 25f, 70f);
        GameObject body = Place(pack, "PackBody", ProceduralMeshLibrary.GetRoundedBox("RBox_PackBody", new Vector3(0.5f, 0.62f, 0.34f), 0.09f, 3), m.crateWood,
            Vector3.zero, Vector3.zero, Vector3.one);
        NatureDecorator.AddSolidCollider(body);
        Place(pack, "PackFlap", ProceduralMeshLibrary.GetRoundedBox("RBox_PackFlap", new Vector3(0.46f, 0.22f, 0.37f), 0.07f, 3), m.plankDark,
            new Vector3(0f, 0.25f, 0.01f), Vector3.zero, Vector3.one);
        for (int i = -1; i <= 1; i += 2)
        {
            Place(pack, "Strap", ProceduralMeshLibrary.GetRoundedBox("RBox_PackStrap", new Vector3(0.05f, 0.5f, 0.36f), 0.012f, 2), m.plankDark,
                new Vector3(i * 0.14f, 0.0f, 0.005f), Vector3.zero, Vector3.one);
            Place(pack, "Buckle", ProceduralMeshLibrary.GetRoundedBox("RBox_PackBuckle", new Vector3(0.05f, 0.04f, 0.03f), 0.01f, 2), r.bronze,
                new Vector3(i * 0.14f, 0.16f, 0.2f), Vector3.zero, Vector3.one);
        }
        // 옆 주머니 + 흘러나온 천 조각
        Place(pack, "SidePocket", ProceduralMeshLibrary.GetRoundedBox("RBox_PackPocket", new Vector3(0.14f, 0.26f, 0.2f), 0.05f, 2), m.crateWood,
            new Vector3(0.3f, -0.12f, 0f), Vector3.zero, Vector3.one);
        // 말아 둔 침낭: 배낭 위에 묶였던 둥근 통
        Place(s, "Bedroll", NatureMeshLibrary.GetTaperedCylinder("Taper_PackBedroll", 0.11f, 0.11f, 0.55f, 12), m.tentCanvas,
            new Vector3(0.45f, 0.11f, -0.55f), new Vector3(90f, 0f, 55f), Vector3.one);
        // 밧줄 사리 (두 겹)
        Place(s, "RopeCoil", ProceduralMeshLibrary.GetTorus("Torus_PackRope", 0.13f, 0.02f, 18, 6), m.rope,
            new Vector3(-0.65f, 0.03f, -0.35f), Vector3.zero, Vector3.one);
        Place(s, "RopeCoil", ProceduralMeshLibrary.GetTorus("Torus_PackRope2", 0.11f, 0.02f, 18, 6), m.rope,
            new Vector3(-0.65f, 0.065f, -0.35f), new Vector3(0f, 30f, 0f), Vector3.one);
        // 물통 (눕힌 통 + 마개)
        Place(s, "Canteen", NatureMeshLibrary.GetTaperedCylinder("Taper_PackCanteen", 0.07f, 0.07f, 0.2f, 10), r.bronze,
            new Vector3(0.62f, 0.07f, -0.1f), new Vector3(90f, 0f, 20f), Vector3.one);
        // 부서진 랜턴: 우그러진 틀과 깨진 유리 조각 자리
        Place(s, "BrokenLantern", ProceduralMeshLibrary.GetRoundedBox("RBox_PackLantern", new Vector3(0.12f, 0.18f, 0.12f), 0.03f, 2), m.trapStick,
            new Vector3(-0.55f, 0.07f, -0.7f), new Vector3(70f, 15f, 20f), Vector3.one);
        // 곡괭이: 나무 자루 + 쇠머리
        Place(s, "PickShaft", NatureMeshLibrary.GetTaperedCylinder("Taper_PackPick", 0.022f, 0.02f, 0.85f, 7), m.plankLight,
            new Vector3(0.15f, 0.03f, -1.1f), new Vector3(90f, 0f, 100f), Vector3.one);
        Place(s, "PickHead", ProceduralMeshLibrary.GetRoundedBox("RBox_PackPickHead", new Vector3(0.28f, 0.04f, 0.05f), 0.012f, 2), r.bronze,
            new Vector3(0.52f, 0.05f, -1.03f), new Vector3(0f, -20f, 8f), Vector3.one);
        // 낙엽처럼 쌓인 흙먼지 (오래 놓여 있던 흔적)
        Place(s, "Dust", NatureMeshLibrary.GetLumpySphere("Lumpy_PackDust", 1, 0.1f, 370), m.path,
            new Vector3(0f, 0.01f, -0.7f), Vector3.zero, new Vector3(1.0f, 0.02f, 0.65f));
    }

    // ---------------------------------------------------------------- 3. 무너진 벽감
    // 옛 건물 벽이 반쯤 무너지고 남은 아치형 오목한 칸. 유물은 그 발치 돌 턱 앞에 기대어 있다.
    private static void BuildNiche(Transform s, TestMapMaterials m, RelicShapeBuilder.RelicMaterials r, System.Random random)
    {
        // 벽: 가운데 오목한 칸이 있게 세 덩이 (왼 기둥, 오른 기둥, 위 아치돌) — 뒤쪽 0.8m
        GameObject left = Place(s, "WallLeft", ProceduralMeshLibrary.GetRoundedBox("RBox_NicheLeft", new Vector3(0.55f, 1.9f, 0.5f), 0.05f, 3), r.stone,
            new Vector3(-0.62f, 0.95f, -0.85f), new Vector3(0f, 4f, -2f), Vector3.one);
        NatureDecorator.AddSolidCollider(left);
        GameObject right = Place(s, "WallRight", ProceduralMeshLibrary.GetRoundedBox("RBox_NicheRight", new Vector3(0.55f, 1.35f, 0.5f), 0.05f, 3), r.stone,
            new Vector3(0.62f, 0.68f, -0.85f), new Vector3(0f, -3f, 3f), Vector3.one);
        NatureDecorator.AddSolidCollider(right);
        GameObject back = Place(s, "NicheBack", ProceduralMeshLibrary.GetRoundedBox("RBox_NicheBack", new Vector3(0.9f, 1.3f, 0.2f), 0.04f, 3), r.stone,
            new Vector3(0f, 0.65f, -1.05f), Vector3.zero, Vector3.one);
        NatureDecorator.AddSolidCollider(back);
        GameObject lintel = Place(s, "Lintel", ProceduralMeshLibrary.GetRoundedBox("RBox_NicheLintel", new Vector3(1.0f, 0.3f, 0.5f), 0.06f, 3), r.stone,
            new Vector3(-0.1f, 1.45f, -0.85f), new Vector3(0f, 0f, 9f), Vector3.one);
        NatureDecorator.AddSolidCollider(lintel);
        // 벽돌 줄눈 느낌의 홈 (벽면에 가로줄)
        Mesh joint = ProceduralMeshLibrary.GetRoundedBox("RBox_NicheJoint", new Vector3(0.5f, 0.016f, 0.012f), 0.004f, 2);
        for (int row = 0; row < 6; row++)
        {
            Place(s, "Joint", joint, m.trapHole, new Vector3(-0.62f, 0.25f + row * 0.28f, -0.595f), new Vector3(0f, 0f, -2f), Vector3.one);
            if (row < 4) { Place(s, "Joint", joint, m.trapHole, new Vector3(0.62f, 0.25f + row * 0.28f, -0.595f), new Vector3(0f, 0f, 3f), Vector3.one); }
        }
        // 발치의 돌 턱 (유물 뒤에서 살짝 올라온 단) 과 무너져 쌓인 돌무더기
        GameObject ledge = Place(s, "Ledge", ProceduralMeshLibrary.GetRoundedBox("RBox_NicheLedge", new Vector3(0.95f, 0.16f, 0.32f), 0.035f, 2), r.stone,
            new Vector3(0f, 0.08f, -0.62f), new Vector3(0f, 3f, 0f), Vector3.one);
        NatureDecorator.AddSolidCollider(ledge);
        for (int i = 0; i < 9; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            float size = 0.06f + (float)random.NextDouble() * 0.1f;
            Place(s, "Rubble", NatureMeshLibrary.GetLumpySphere("Lumpy_NicheRubble", 1, 0.3f, 380 + i), i % 3 == 0 ? m.boulderMoss : r.stone,
                new Vector3(side * (0.55f + (float)random.NextDouble() * 0.45f), size * 0.4f, -0.4f - (float)random.NextDouble() * 0.3f),
                new Vector3(0f, i * 47f, 0f), new Vector3(size, size * 0.7f, size * 0.85f));
        }
        // 벽 위로 늘어진 덩굴과 이끼
        Place(s, "Moss", NatureMeshLibrary.GetLumpySphere("Lumpy_NicheMoss", 1, 0.12f, 390), m.leavesOlive,
            new Vector3(-0.62f, 1.82f, -0.62f), Vector3.zero, new Vector3(0.28f, 0.12f, 0.1f));
        Place(s, "Tuft", NatureMeshLibrary.GetGrassTuft("Tuft_Niche", 8, 0.3f, 0.03f, 391), m.grassTuft,
            new Vector3(0.7f, 0.0f, -0.45f), Vector3.zero, Vector3.one);
    }

    private static GameObject Place(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition, Vector3 localEuler, Vector3 scale)
    {
        return NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, Quaternion.Euler(localEuler), scale, local: true);
    }
}
