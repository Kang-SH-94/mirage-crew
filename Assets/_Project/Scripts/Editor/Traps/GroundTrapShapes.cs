// =============================================================================
// GroundTrapShapes.cs  (에디터 전용)
// 역할: 땅에 숨는 함정 세 종류의 모양을 만든다: 가시 발판, 올가미, 꺼지는 땅.
// 붙이는 곳: 어디에도 붙이지 않는다. TrapShapeBuilder.CreateTrapShape가 부른다.
//
// 숨기는 원칙 (CLAUDE.md 11번):
//   - 색은 주변 풀·흙과 거의 같게. 덮개 가장자리에 풀 몇 포기를 둘러 맨땅 경계를 흐린다.
//   - 대신 자세히 보면 알 수 있는 단서를 하나씩 남긴다:
//       가시 발판 = 엇갈린 나뭇가지와 그 자리만 낙엽이 쌓임
//       올가미   = 덤불에서 길게 뻗어 휜 가는 가지와 땅에 박힌 말뚝
//       꺼지는 땅 = 격자로 엮은 가지가 낙엽 사이로 살짝 보임, 둘레가 아주 조금 꺼져 있음
//   - 모든 부품은 땅에 닿아 있다. 공중에 뜬 부품이 없다.
// =============================================================================
using UnityEngine;

public static class GroundTrapShapes
{
    // ------------------------------------------------------------------ 가시 발판

    /// <param name="indoor">
    /// true = 동굴·던전 같은 실내 바닥용. 흙·풀·낙엽 대신 바닥과 같은 재질의 금 간 돌판 한 장으로 덮는다.
    /// (CLAUDE.md 11번: 모든 배치물은 지역 재질에 맞춘다. 던전 돌바닥 위 풀 덮개가 테스트에서 바로 티가 났다)
    /// </param>
    public static void BuildSpikePlate(GameObject root, Transform visual, TestMapMaterials materials, bool indoor = false)
    {
        Transform cover = TrapShapeBuilder.CreateGroup("Cover", visual, Vector3.zero);
        if (indoor)
        {
            BuildIndoorCover(cover, materials.path);
        }
        else
        {
            BuildOutdoorCover(cover, materials);
            TrapShapeBuilder.AddGrassRing(visual, materials, 4, 0.6f, 0.7f, 102); // 둘레 풀 몇 포기가 경계를 흐린다
        }

        Transform spikes = BuildSpikes(visual, materials);
        TrapShapeBuilder.AddTrigger(root, new Vector3(1.2f, 1f, 1.1f), new Vector3(0f, 0.5f, 0f)); // 덮개보다 조금 넓게 (가시판 크기)

        SpikePlateMotion motion = root.AddComponent<SpikePlateMotion>();
        EditorAssetUtility.SetReference(motion, "spikes", spikes);
        EditorAssetUtility.SetReference(motion, "cover", cover);
    }

    // 땅 지형의 UV는 "월드 x, z × 0.25" (흙 사진 한 장 = 4m)다.
    private const float GroundUvPerMeter = 0.25f;

    /// <summary>
    /// 야외 덮개 흙더미 메시. 울퉁불퉁한 공(반지름 1) 메시를 그대로 쓰면 UV가 공 크기(-1~1) 기준이라,
    /// 0.62배로 눌러 놓으면 흙 사진 한 장이 0.62m마다 반복된다 (땅은 4m). 그러면 덮개만 무늬가 6배 잘게 보이고,
    /// 땅 잔무늬(디테일 텍스처, PR 256)를 건 뒤에는 알갱이 크기가 땅 33cm, 덮개 5cm로 달라져 "여기만 다른 땅"이 티 났다.
    /// 그래서 UV를 실제 크기(미터) × 0.25로 줄인 복사본을 따로 저장해 쓴다. 이름이 달라 다른 소품의 공 메시는 그대로다.
    /// </summary>
    private static Mesh GetGroundScaledCoverMesh(Vector3 scale)
    {
        Mesh source = NatureMeshLibrary.GetLumpySphere("Lumpy_TrapCover", 1, 0.1f, 61);
        Mesh mesh = Object.Instantiate(source); // 복사본 (원본 에셋은 건드리지 않는다)
        mesh.name = "Lumpy_TrapCover_GroundUv";
        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        Vector2[] uvs = new Vector2[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            // 원본과 같은 상자 투영(면이 바라보는 쪽으로 비추기)에 실제 크기를 곱한다
            Vector3 p = Vector3.Scale(vertices[i], scale) * GroundUvPerMeter;
            Vector3 n = normals[i];
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ay >= ax && ay >= az)
            {
                uvs[i] = new Vector2(p.x, p.z);
            }
            else if (ax >= az)
            {
                uvs[i] = new Vector2(p.z, p.y);
            }
            else
            {
                uvs[i] = new Vector2(p.x, p.y);
            }
        }
        mesh.uv = uvs;
        mesh.RecalculateTangents(); // UV가 바뀌면 노멀맵 방향(탄젠트)도 다시 계산해야 한다
        return EditorAssetUtility.SaveOrLoadMesh("Assets/_Project/Art/Meshes/Generated", mesh);
    }

    // 야외 덮개: 거의 평평한 흙 덮개 + 낙엽 + 반쯤 묻힌 가지 두 개. 밟으면 같이 꺼지도록 한 그룹(cover)에 넣는다.
    // 예전엔 지름 1.9m, 높이 14cm 흙더미라 멀리서도 "여기 함정"이 보였다 (테스트 지적).
    // 지금은 땅 위로 2cm만 나오고 크기도 발판만 하다. 단서는 "그 자리만 낙엽이 몰려 있고, 가지가 엇갈려 묻힘".
    private static void BuildOutdoorCover(Transform cover, TestMapMaterials materials)
    {
        Vector3 moundScale = new Vector3(0.62f, 0.032f, 0.56f);
        Mesh coverMesh = GetGroundScaledCoverMesh(moundScale);
        TrapShapeBuilder.CreatePart("Mound", cover, coverMesh, materials.trapCover,
            new Vector3(0f, -0.012f, 0f), Quaternion.identity, moundScale);
        // 낙엽판 대신 눕힌 마른 풀줄기 (맵 풀과 같은 머티리얼). 어두운 둥근 판이 흙 덩어리처럼 튀었다 (턱덫 테스트 지적, 같은 방식으로 통일).
        TrapShapeBuilder.AddLyingStalks(cover, materials, 110, 0.5f, 10f, 101);
        for (int s = 0; s < 2; s++)
        {
            // 가지를 엇갈리게 눕히고 반쯤 묻는다 (높이 1.5cm). 자세히 봐야 보이는 단서
            Vector3 center = new Vector3((s - 0.5f) * 0.18f, 0.012f, (s - 0.5f) * 0.06f);
            Quaternion yaw = Quaternion.Euler(0f, s * 63f + 15f, 0f);
            Vector3 half = yaw * new Vector3(0.26f, 0f, 0f);
            TrapShapeBuilder.CreateStick("Stick", cover, materials.trapStick, center - half, center + half, 0.018f, false);
        }
    }

    /// <summary>
    /// 실내 덮개: 바닥과 같은 재질의 얇은 돌판 한 장 + 바닥 줄눈과 비슷한 가는 가장자리 선 + 옅은 금 한 줄.
    /// 돌판 윗면은 바닥보다 3mm 높다 (실내 바닥은 속이 꽉 찬 돌판이라 아래로 묻으면 바닥에 가려 안 보인다).
    /// 테스트 지적(2026-12-13): "함정 테두리가 너무 티나". 예전엔 바닥 줄눈보다 두 배 굵은 먹색 띠를 네 변에 둘렀다.
    /// 지금은 바닥 줄눈(Box 면마다 미터 UV)과 같은 굵기·비슷한 색의 선이라, 다른 타일 줄눈 사이에서 자세히 봐야 "이 판만 따로 놓였다"가 보인다.
    /// 풀·흙·낙엽은 쓰지 않는다. 가짜 함정(환각)도 이 함수로 실내용 겉모습을 만든다. 그래서 바닥 재질을 따로 받는다.
    /// </summary>
    public static MeshRenderer BuildIndoorCover(Transform cover, Material floor)
    {
        const float top = 0.003f;           // 돌판 윗면 높이 (바닥 위 3mm)
        const float thickness = 0.03f;      // 나머지 2.7cm는 바닥 속에 묻혀 옆면이 안 보인다
        Vector3 slabSize = new Vector3(1.0f, thickness, 0.9f);
        // 상자 메시는 면마다 미터 단위 UV를 깐다 (벽·바닥 상자와 같은 RegionMeshKit.Box). 예전 둥근 상자(GetRoundedBox)는
        // 윗면 UV가 한 줄로 눌려서 바닥 돌 질감이 나뭇결 같은 줄무늬로 보였다 (테스트 지적: "함정 색이 너무 티나").
        Mesh slabMesh = RegionMeshKit.Box(slabSize);
        GameObject slab = TrapShapeBuilder.CreatePart("Slab", cover, slabMesh, floor,
            new Vector3(0f, top - thickness * 0.5f, 0f), Quaternion.identity, Vector3.one);

        // 줄눈 색: 바닥 줄눈과 거의 같은 어둡고 탁한 돌색 (깊은 그림자색을 쓰면 먹선처럼 튄다)
        Material seamSoft = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Region_TrapSeamSoft",
            TestMapMaterials.HexColor("#2B2624"), 0.9f, null);

        // 가장자리 선: 돌판 네 변을 따라 가는 띠 (폭 6mm, 높이 1.5mm)
        Mesh strip = ProceduralMeshLibrary.GetRoundedBox("Trap_SeamStripSoft", new Vector3(1f, 0.0015f, 0.006f), 0.0005f, 1);
        float seamY = top + 0.0008f;
        TrapShapeBuilder.CreatePart("Seam", cover, strip, seamSoft, new Vector3(0f, seamY, slabSize.z * 0.5f), Quaternion.identity, new Vector3(slabSize.x, 1f, 1f));
        TrapShapeBuilder.CreatePart("Seam", cover, strip, seamSoft, new Vector3(0f, seamY, -slabSize.z * 0.5f), Quaternion.identity, new Vector3(slabSize.x, 1f, 1f));
        TrapShapeBuilder.CreatePart("Seam", cover, strip, seamSoft, new Vector3(slabSize.x * 0.5f, seamY, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector3(slabSize.z, 1f, 1f));
        TrapShapeBuilder.CreatePart("Seam", cover, strip, seamSoft, new Vector3(-slabSize.x * 0.5f, seamY, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector3(slabSize.z, 1f, 1f));

        // 금: 한쪽 모서리에서 가운데로 꺾이며 들어오는 가는 선 두 토막 (판 위에 납작하게 붙는다). 가장자리 선보다 가늘다.
        Vector3[] crack = { new Vector3(0.46f, 0f, 0.3f), new Vector3(0.18f, 0f, 0.12f), new Vector3(0.05f, 0f, -0.1f) };
        for (int i = 0; i < crack.Length - 1; i++)
        {
            Vector3 from = crack[i];
            Vector3 to = crack[i + 1];
            Vector3 middle = (from + to) * 0.5f + Vector3.up * seamY;
            float length = Vector3.Distance(from, to);
            float yaw = Mathf.Atan2(to.z - from.z, to.x - from.x) * -Mathf.Rad2Deg; // 띠의 긴 축(x)을 금 방향으로 돌린다
            TrapShapeBuilder.CreatePart("Crack", cover, strip, seamSoft, middle, Quaternion.Euler(0f, yaw, 0f),
                new Vector3(length, 1f, 0.5f));
        }
        return slab.GetComponent<MeshRenderer>();
    }

    // 가시 묶음: 판 하나에 깎은 나무 가시 9개. 평소에는 땅속에 있다 (SpikePlateMotion이 내려 둔다).
        // 에디터 화면에서도 숨은 모습으로 보이게 처음부터 땅속에 둔다 (SpikePlateMotion의 hiddenHeight와 같은 값).
    private static Transform BuildSpikes(Transform visual, TestMapMaterials materials)
    {
        Transform spikes = TrapShapeBuilder.CreateGroup("Spikes", visual, new Vector3(0f, -0.62f, 0f));
        Mesh board = ProceduralMeshLibrary.GetRoundedBox("Trap_SpikeBoard", new Vector3(1.1f, 0.06f, 0.95f), 0.02f, 1);
        TrapShapeBuilder.CreatePart("Board", spikes, board, materials.trapSpikeWood,
            new Vector3(0f, -0.03f, 0f), Quaternion.identity, Vector3.one);
        Mesh spikeMesh = ProceduralMeshLibrary.GetCone("Trap_Spike", 0.045f, 0.5f, 6);
        for (int x = -1; x <= 1; x++)
        {
            for (int z = -1; z <= 1; z++)
            {
                // 줄을 딱 맞추지 않고 조금씩 기울여 손으로 깎아 박은 느낌을 낸다. (원뿔은 가운데가 기준점이라 0.25 올린다)
                Quaternion tilt = Quaternion.Euler(z * 5f + x * 2f, 0f, -x * 5f + z * 3f);
                TrapShapeBuilder.CreatePart("Spike", spikes, spikeMesh, materials.trapSpikeWood,
                    new Vector3(x * 0.32f + z * 0.03f, 0.25f, z * 0.28f), tilt, Vector3.one);
            }
        }

        // 숨은 동안에는 꺼 둔다. 던전 바닥은 두께 0.4m라 땅속 0.62m에 둔 가시가 바닥 아래로 삐져나와 "다리"처럼 보였다 (테스트 지적).
        // SpikePlateMotion이 솟을 때만 켠다.
        spikes.gameObject.SetActive(false);
        return spikes;
    }

    // ------------------------------------------------------------------ 올가미

    public static void BuildSnare(GameObject root, Transform visual, TestMapMaterials materials)
    {
        // 고리: 풀 속에 놓인 밧줄 고리. 풀 포기가 반쯤 가린다.
        Mesh loopMesh = ProceduralMeshLibrary.GetTorus("Trap_SnareLoop", 0.3f, 0.02f, 20, 6);
        GameObject loop = TrapShapeBuilder.CreatePart("Loop", visual, loopMesh, materials.rope,
            new Vector3(0f, 0.025f, 0f), Quaternion.Euler(0f, 20f, 0f), Vector3.one);
        TrapShapeBuilder.AddGrassRing(visual, materials, 4, 0.32f, 0.75f, 201);

        // 말뚝: 고리 옆에 비스듬히 박힌 짧은 나무 (단서). 반쯤 땅에 묻는다.
        Transform stake = TrapShapeBuilder.CreateCylinder("Stake", visual, materials.trapStick, false);
        stake.localPosition = new Vector3(0.45f, 0.08f, 0.08f);
        stake.localRotation = Quaternion.Euler(0f, 0f, -10f);
        stake.localScale = new Vector3(0.045f, 0.18f, 0.045f);
        // 말뚝과 고리를 잇는 짧은 줄 (장전된 동안만). 발동하면 끊어지고 말뚝에 짧은 끝만 늘어진다.
        // 예전엔 발동 뒤에도 이 줄이 땅바닥 모양 그대로 남아 있었다 (테스트 지적).
        Transform stakeTie = TrapShapeBuilder.CreateStick("StakeTie", visual, materials.rope,
            new Vector3(0.43f, 0.2f, 0.08f), new Vector3(0.29f, 0.03f, 0.05f), 0.015f, false);
        Transform stakeTieEnd = TrapShapeBuilder.CreateStick("StakeTieEnd", visual, materials.rope,
            new Vector3(0.43f, 0.2f, 0.08f), new Vector3(0.4f, 0.07f, 0.12f), 0.015f, false);
        stakeTieEnd.gameObject.SetActive(false);

        // 나무 가지에서 발목까지 곧게 당겨지는 밧줄: 발동한 뒤에만 보인다.
        // 장전된 동안 밧줄은 땅을 따라 나무 밑동까지 가서 줄기를 타고 올라간다 (BuildSnareSupport가 만든다).
        Transform rope = TrapShapeBuilder.CreateCylinder("Rope", visual, materials.rope, false);
        rope.gameObject.SetActive(false);

        TrapShapeBuilder.AddTrigger(root, new Vector3(0.9f, 1f, 0.9f), new Vector3(0f, 0.5f, 0f));

        SnareMotion motion = root.AddComponent<SnareMotion>();
        EditorAssetUtility.SetReference(motion, "loop", loop.transform);
        EditorAssetUtility.SetReference(motion, "rope", rope);
        EditorAssetUtility.SetReferenceArray(motion, "armedOnlyParts", new[] { stakeTie.gameObject });
        EditorAssetUtility.SetReferenceArray(motion, "sprungOnlyParts", new[] { stakeTieEnd.gameObject, rope.gameObject });
    }

    // 올가미 나무 치수 (함정 기준 좌표). 나무는 고리에서 +X 쪽으로 2.6m.
    private static readonly Vector3 SnareTreeLocal = new Vector3(2.6f, 0f, 0.3f);
    private const float SnareTrunkHeight = 3.6f;   // 숲의 둥근 나무(2.7~3.7m)와 같은 키
    private const float SnareBranchHeight = 3.0f;  // 고리 쪽으로 뻗은 가지가 줄기에서 나오는 높이
    private static readonly Vector3 SnareTipLocal = new Vector3(0.85f, 3.25f, 0.2f); // 가지 끝 (사람이 매달리는 곳)

    /// <summary>
    /// 올가미 옆의 나무 한 그루. 숲의 둥근 나무와 같은 메시·재질로 만들어 "여기만 있는 이상한 나무"가 없다 (테스트 지적).
    /// 고리 쪽으로 뻗은 가지 하나가 도르래 역할을 하고, 줄기 반대편 갈래에 얹어 둔 추(밧줄로 묶은 돌)가
    /// 밟는 순간 떨어지며 사람을 거꾸로 끌어올린다.
    /// 나무는 받침(환각과 상관없이 늘 보임)에, 밧줄·추는 함정(Visual)에 둔다: 환각으로 함정이 안 보이는 사람에겐 밧줄도 안 보인다.
    /// </summary>
    public static void BuildSnareSupport(Transform trapRoot, Transform parent, TestMapMaterials materials)
    {
        Transform support = new GameObject(trapRoot.name + "_Tree").transform;
        support.SetParent(parent, false);
        // 함정은 비탈에 맞춰 조금 기울어 있다. 나무는 똑바로 서야 하므로 방향(yaw)만 따른다.
        support.SetPositionAndRotation(trapRoot.position, Quaternion.Euler(0f, trapRoot.eulerAngles.y, 0f));

        // ---- 나무: NatureDecorator의 둥근 나무와 같은 줄기 메시·껍질·잎 메시
        Vector3 treeWorld = support.TransformPoint(SnareTreeLocal);
        float treeGround = TrapGround.HeightAt(treeWorld.x, treeWorld.z);
        // 나무 기준점 = 땅 0.3m 아래 (비탈에서도 뿌리가 떠 보이지 않게). 아래 높이는 모두 함정 루트 기준이다.
        float baseY = treeGround - trapRoot.position.y - 0.3f;
        Vector3 trunkBase = SnareTreeLocal + new Vector3(0f, baseY, 0f);
        Mesh trunkMesh = NatureMeshLibrary.GetTaperedCylinder("Trunk_Tree", 0.26f, 0.15f, 1f, 7);
        GameObject trunk = NatureDecorator.CreateMeshObject("Trunk", support, trunkMesh, materials.bark,
            trunkBase, Quaternion.identity, new Vector3(1f, SnareTrunkHeight + 0.3f, 1f), local: true);
        CapsuleCollider trunkBody = trunk.AddComponent<CapsuleCollider>();
        trunkBody.radius = 0.25f;
        trunkBody.height = 1f;                       // 줄기 메시는 1m라 늘린 배율(Y)이 실제 높이가 된다
        trunkBody.center = new Vector3(0f, 0.5f, 0f);

        Mesh[] canopyMeshes =
        {
            NatureMeshLibrary.GetLumpySphere("Lumpy_Canopy_A", 1, 0.12f, 11),
            NatureMeshLibrary.GetLumpySphere("Lumpy_Canopy_B", 1, 0.12f, 12),
            NatureMeshLibrary.GetLumpySphere("Lumpy_Canopy_C", 1, 0.12f, 13),
        };
        float top = baseY + SnareTrunkHeight + 0.3f;
        // 가지 셋 + 잎 덩어리 셋 + 꼭대기 하나 (숲 나무와 같은 짜임). 0번 가지가 고리 쪽으로 뻗은 "올가미 가지".
        Vector3[] leafCenters =
        {
            new Vector3(1.05f, top + 0.35f, 0.25f),   // 올가미 가지 위 (가지 끝보다 높아서 매달린 발이 잎에 묻히지 않는다)
            new Vector3(3.3f, top + 0.15f, 0.95f),
            new Vector3(3.2f, top + 0.25f, -0.45f),
        };
        float[] leafSizes = { 0.85f, 0.95f, 0.9f };
        Material[] leafMaterials = { materials.leavesSage, materials.leavesOlive, materials.leavesSage };
        for (int i = 0; i < leafCenters.Length; i++)
        {
            Vector3 branchStart = new Vector3(SnareTreeLocal.x, top - (i == 0 ? 0.55f : 0.75f), SnareTreeLocal.z);
            Vector3 branchEnd = leafCenters[i] - Vector3.up * (leafSizes[i] * 0.3f);
            Vector3 along = branchEnd - branchStart;
            NatureDecorator.CreateMeshObject("Branch_" + i, support, trunkMesh, materials.bark,
                branchStart, Quaternion.FromToRotation(Vector3.up, along.normalized), new Vector3(0.35f, along.magnitude, 0.35f), local: true);
            NatureDecorator.CreateMeshObject("Leaves_" + i, support, canopyMeshes[i], leafMaterials[i],
                leafCenters[i], Quaternion.Euler(0f, i * 70f, 0f), new Vector3(leafSizes[i], leafSizes[i] * 0.8f, leafSizes[i] * 0.92f), local: true);
        }
        NatureDecorator.CreateMeshObject("Leaves_Top", support, canopyMeshes[1], materials.leavesSage,
            new Vector3(SnareTreeLocal.x + 0.1f, top + 0.8f, SnareTreeLocal.z), Quaternion.Euler(0f, 40f, 0f), new Vector3(1f, 0.85f, 1f), local: true);

        // 올가미 가지: 줄기 중간에서 고리 쪽으로 거의 수평으로 뻗은 굵은 가지 (사람 무게를 버틴다)
        Vector3 branchBase = new Vector3(SnareTreeLocal.x - 0.15f, baseY + 0.3f + SnareBranchHeight, SnareTreeLocal.z);
        Vector3 tipLocal = new Vector3(SnareTipLocal.x, baseY + 0.3f + SnareTipLocal.y, SnareTipLocal.z);
        Vector3 branchAlong = tipLocal + new Vector3(-0.15f, 0.05f, 0f) - branchBase;
        NatureDecorator.CreateMeshObject("SnareBranch", support, trunkMesh, materials.bark,
            branchBase, Quaternion.FromToRotation(Vector3.up, branchAlong.normalized), new Vector3(0.3f, branchAlong.magnitude, 0.3f), local: true);
        // 추를 얹어 둔 갈래: 줄기 반대편(+X)의 짧은 가지
        Vector3 forkStart = new Vector3(SnareTreeLocal.x + 0.1f, baseY + 0.3f + 2.75f, SnareTreeLocal.z);
        Vector3 forkEnd = forkStart + new Vector3(0.7f, 0.3f, 0f);
        NatureDecorator.CreateMeshObject("WeightFork", support, trunkMesh, materials.bark,
            forkStart, Quaternion.FromToRotation(Vector3.up, (forkEnd - forkStart).normalized), new Vector3(0.28f, (forkEnd - forkStart).magnitude, 0.28f), local: true);
        TrapShapeBuilder.AddGrassRing(TrapShapeBuilder.CreateGroup("RootGrass", support, SnareTreeLocal + new Vector3(0f, treeGround - trapRoot.position.y, 0f)),
            materials, 5, 0.55f, 0.85f, 213);
        TrapShapeBuilder.MarkStatic(support.gameObject);

        // ---- 밧줄과 추: 함정(Visual) 쪽에 둔다. 위치는 월드로 계산해 Visual 기준으로 바꾼다.
        Transform visual = trapRoot.Find("Visual");
        SnareMotion motion = trapRoot.GetComponent<SnareMotion>();
        if (visual == null || motion == null)
        {
            return;
        }
        Transform tip = new GameObject("SnareBranchTip").transform;
        tip.SetParent(visual, false);
        tip.position = support.TransformPoint(tipLocal);

        // 장전된 동안의 밧줄 길: 고리 → 풀 속 땅 → 줄기를 타고 올라 → 가지를 따라 끝까지.
        // 땅 위 구간은 0.5m마다 실제 땅 높이를 따라가서 뜨거나 묻히지 않는다.
        System.Collections.Generic.List<GameObject> restParts = new System.Collections.Generic.List<GameObject>();
        Vector3 loopEdge = trapRoot.TransformPoint(new Vector3(0.3f, 0f, 0.02f));
        Vector3 trunkFoot = support.TransformPoint(new Vector3(SnareTreeLocal.x - 0.27f, 0f, SnareTreeLocal.z));
        int groundSteps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(loopEdge, trunkFoot) / 0.5f));
        Vector3 previous = OnGround(loopEdge, 0.02f);
        for (int i = 1; i <= groundSteps; i++)
        {
            Vector3 next = OnGround(Vector3.Lerp(loopEdge, trunkFoot, i / (float)groundSteps), 0.02f);
            restParts.Add(RopeSegment("GroundRope", visual, materials, previous, next).gameObject);
            previous = next;
        }
        Vector3 trunkRopeTop = support.TransformPoint(new Vector3(SnareTreeLocal.x - 0.24f, baseY + 0.3f + SnareBranchHeight - 0.05f, SnareTreeLocal.z));
        restParts.Add(RopeSegment("TrunkRope", visual, materials, previous, trunkRopeTop).gameObject);
        // 가지 위를 따라가는 밧줄은 발동 전후 모두 보인다 (가지에 묶여 있다)
        RopeSegment("BranchRope", visual, materials, trunkRopeTop + Vector3.up * 0.1f, tip.position + Vector3.up * 0.05f);
        TrapShapeBuilder.AddGrassRing(TrapShapeBuilder.CreateGroup("RopeGrass", visual,
            visual.InverseTransformPoint(Vector3.Lerp(loopEdge, trunkFoot, 0.5f))), materials, 6, 0.5f, 0.85f, 214);

        // 추: 밧줄로 감은 둥근 돌. 갈래 위에 얹혀 있다가 발동하면 줄기 옆으로 떨어진다.
        Mesh stoneMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_C", 1, 0.16f, 23);
        Mesh wrapMesh = ProceduralMeshLibrary.GetTorus("Trap_WeightWrap", 0.27f, 0.025f, 14, 5);
        Transform weight = new GameObject("Counterweight").transform;
        weight.SetParent(visual, false);
        weight.position = support.TransformPoint(forkStart + new Vector3(0.45f, 0.48f, 0f));
        TrapShapeBuilder.CreatePart("Stone", weight, stoneMesh, materials.boulder, Vector3.zero, Quaternion.identity, new Vector3(0.3f, 0.26f, 0.3f));
        TrapShapeBuilder.CreatePart("Wrap", weight, wrapMesh, materials.rope, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), Vector3.one);
        TrapShapeBuilder.CreatePart("Wrap", weight, wrapMesh, materials.rope, Vector3.zero, Quaternion.Euler(90f, 90f, 0f), Vector3.one);
        Transform weightAnchor = new GameObject("WeightAnchor").transform;
        weightAnchor.SetParent(visual, false);
        weightAnchor.position = support.TransformPoint(new Vector3(SnareTreeLocal.x + 0.2f, baseY + 0.3f + SnareBranchHeight + 0.1f, SnareTreeLocal.z));
        Transform weightRope = TrapShapeBuilder.CreateCylinder("WeightRope", visual, materials.rope, false);
        TrapMotion.StretchBetween(weightRope, weightAnchor.position, weight.position + Vector3.up * 0.25f, 0.025f);
        // 떨어진 추는 땅 위 0.3m (돌 반지름)에 멈춘다
        float weightGround = TrapGround.HeightAt(weight.position.x, weight.position.z) + 0.28f;

        EditorAssetUtility.SetReference(motion, "saplingTip", tip);
        EditorAssetUtility.SetReference(motion, "counterweight", weight);
        EditorAssetUtility.SetReference(motion, "counterweightAnchor", weightAnchor);
        EditorAssetUtility.SetReference(motion, "counterweightRope", weightRope);
        SerializedFloat(motion, "counterweightDrop", Mathf.Max(0.5f, weight.position.y - weightGround));
        // 장전 때만 보이는 것 = 말뚝 줄(이미 있음) + 땅·줄기 밧줄
        UnityEditor.SerializedObject data = new UnityEditor.SerializedObject(motion);
        UnityEditor.SerializedProperty armed = data.FindProperty("armedOnlyParts");
        for (int i = 0; i < restParts.Count; i++)
        {
            armed.InsertArrayElementAtIndex(armed.arraySize);
            armed.GetArrayElementAtIndex(armed.arraySize - 1).objectReferenceValue = restParts[i];
        }
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Vector3 OnGround(Vector3 world, float lift)
    {
        return new Vector3(world.x, TrapGround.HeightAt(world.x, world.z) + lift, world.z);
    }

    private static Transform RopeSegment(string name, Transform parent, TestMapMaterials materials, Vector3 fromWorld, Vector3 toWorld)
    {
        Transform segment = TrapShapeBuilder.CreateCylinder(name, parent, materials.rope, false);
        TrapMotion.StretchBetween(segment, fromWorld, toWorld, 0.022f);
        return segment;
    }

    // ------------------------------------------------------------------ 꺼지는 땅

    /// <summary>
    /// 구덩이 덮개. 구덩이 자체는 지형에 파여 있으므로(TestMapLayout.PitfallCenters) 함정 루트는
    /// 구덩이 가운데, 파기 전 땅 높이에 놓아야 한다.
    /// </summary>
    public static void BuildPitfall(GameObject root, Transform visual, TestMapMaterials materials)
    {
        float radius = TestMapLayout.PitRimRadius;

        // 덮개: 주변 땅과 "같은 재질, 같은 높이, 같은 무늬"로 이어진 얇은 흙 껍질.
        // 예전엔 평평한 판이라 비탈에서 한쪽은 땅에 묻히고 한쪽은 떠서 가장자리·구덩이 벽이 들쭉날쭉 보였다 (테스트 지적).
        // 지금은 함정을 제자리에 옮긴 뒤 BuildPitfallSupport가 땅 높이를 따라 휘는 메시(FitCoverToGround)로 바꾼다.
        // 여기서는 자리만 만들어 둔다 (함정 모양은 (0,0,0)에서 만들어지고, 아직 어느 구덩이인지 모른다).
        Transform cover = TrapShapeBuilder.CreateGroup("Cover", visual, Vector3.zero);
        GameObject mat = new GameObject("Mat");
        mat.transform.SetParent(cover, false);
        mat.AddComponent<MeshFilter>();
        mat.AddComponent<MeshRenderer>().sharedMaterial = materials.grass; // 땅과 똑같은 재질 (색 차이 없음)

        // 단서는 아주 작게만 (자세히 봐야 안다): 덮개 위에는 둘레보다 풀이 드물고, 낙엽 몇 장과 흙에 거의 묻힌 가지 끝 둘.
        for (int i = 0; i < 2; i++)
        {
            Quaternion turn = Quaternion.Euler(0f, 40f + i * 95f, 0f);
            TrapShapeBuilder.CreateStick("BuriedStickTip", cover, materials.trapStick,
                turn * new Vector3(radius * 0.55f, 0.012f, 0f), turn * new Vector3(radius * 0.8f, 0.018f, 0.04f), 0.018f, false);
        }
        // 구덩이는 덮개가 넓으니 줄기를 성기게 (단서는 "풀이 조금 드물다" 정도). 낙엽판 대신 눕힌 풀줄기로 통일.
        TrapShapeBuilder.AddLyingStalks(cover, materials, 70, radius * 0.85f, 10f, 301);
        TrapShapeBuilder.AddGrassRing(cover, materials, 3, radius * 0.6f, 0.6f, 302);

        // 둘레의 풀: 덮개 바깥 땅에 있으므로 무너지지 않는다. 주변 풀밭과 같은 밀도.
        TrapShapeBuilder.AddGrassRing(visual, materials, 13, radius + 0.25f, 0.85f, 303);

        // 감지 범위: 세운 원기둥(캡슐) 모양. 상자 모양이면 모서리가 구덩이 밖까지 튀어나와,
        // 가장자리를 스치기만 해도 발동한다. 반지름 = 구덩이 반지름 - 캐릭터 몸 반지름(0.55) - 여유 0.25.
        // 그래서 몸 가운데가 구덩이 안쪽에 들어와야(= 정말 빠질 자리) 발동한다. 높이는 구덩이 깊이를 안 뒤에 맞춘다 (FitPitDepth).
        CapsuleCollider trigger = root.AddComponent<CapsuleCollider>();
        trigger.isTrigger = true;
        trigger.direction = 1; // 1 = Y축 (세로로 세운다)
        trigger.radius = radius - 0.8f;

        PitfallMotion motion = root.AddComponent<PitfallMotion>();
        EditorAssetUtility.SetReference(motion, "cover", cover);
    }

    // 덮개 메시: 가운데에서 바깥으로 동심원 점들. 높이는 "파기 전 땅 높이 + 2.5cm"라 땅과 붙어 있고,
    // 맨 바깥 고리는 땅 밑 4cm로 내려가 땅 속으로 스며든다 (경계 선이 보이지 않게).
    // UV는 지형과 같은 공식(월드 x, z × 0.25)이라 흙 무늬가 이음매 없이 이어진다.
    private static void FitCoverToGround(Transform trapRoot, int pitIndex)
    {
        Transform mat = trapRoot.Find("Visual/Cover/Mat");
        if (mat == null)
        {
            return;
        }
        mat.localPosition = Vector3.zero;
        mat.localRotation = Quaternion.identity;
        mat.localScale = Vector3.one;

        const int rings = 9;
        const int segments = 32;
        // 지형 칸(0.5m)이 구덩이 가장자리에 걸친 삼각형까지 덮도록 가장자리보다 0.6m 넓게
        float outerRadius = TestMapLayout.PitRimRadius + 0.6f;
        Vector2 center = TestMapLayout.PitfallCenters[pitIndex];

        System.Collections.Generic.List<Vector3> vertices = new System.Collections.Generic.List<Vector3>();
        System.Collections.Generic.List<Vector3> normals = new System.Collections.Generic.List<Vector3>();
        System.Collections.Generic.List<Vector2> uvs = new System.Collections.Generic.List<Vector2>();
        System.Collections.Generic.List<int> triangles = new System.Collections.Generic.List<int>();

        AddCoverVertex(mat, center, 0f, 0f, outerRadius, vertices, normals, uvs); // 가운데 점
        for (int ring = 1; ring <= rings; ring++)
        {
            float r = outerRadius * ring / rings;
            for (int s = 0; s < segments; s++)
            {
                float angle = s * Mathf.PI * 2f / segments;
                AddCoverVertex(mat, center, r, angle, outerRadius, vertices, normals, uvs);
            }
        }
        // 삼각형: 위에서 봤을 때 시계 방향 (Unity에서 앞면이 위를 본다)
        for (int s = 0; s < segments; s++)
        {
            int next = (s + 1) % segments;
            triangles.Add(0); triangles.Add(1 + next); triangles.Add(1 + s);
        }
        for (int ring = 1; ring < rings; ring++)
        {
            int inner = 1 + (ring - 1) * segments;
            int outer = 1 + ring * segments;
            for (int s = 0; s < segments; s++)
            {
                int next = (s + 1) % segments;
                triangles.Add(inner + s); triangles.Add(inner + next); triangles.Add(outer + next);
                triangles.Add(inner + s); triangles.Add(outer + next); triangles.Add(outer + s);
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = "PitCover_" + pitIndex;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        mat.GetComponent<MeshFilter>().sharedMesh = EditorAssetUtility.SaveOrLoadMesh("Assets/_Project/Art/Meshes/Generated", mesh);
    }

    private static void AddCoverVertex(Transform mat, Vector2 center, float r, float angle, float outerRadius,
        System.Collections.Generic.List<Vector3> vertices, System.Collections.Generic.List<Vector3> normals,
        System.Collections.Generic.List<Vector2> uvs)
    {
        float x = center.x + Mathf.Cos(angle) * r;
        float z = center.y + Mathf.Sin(angle) * r;
        // 가장자리 안쪽은 땅 위 2.5cm, 바깥 0.6m 동안 땅 밑 4cm까지 내려간다
        float blend = Mathf.InverseLerp(TestMapLayout.PitRimRadius, outerRadius, r);
        float lift = Mathf.Lerp(0.025f, -0.04f, blend);
        Vector3 world = new Vector3(x, TestMapLayout.GetHeightBeforePits(x, z) + lift, z);
        vertices.Add(mat.InverseTransformPoint(world));

        // 법선: 땅 기울기를 옆 점과의 높이 차로 구한다 (빛 받는 방향이 주변 땅과 같게)
        const float step = 0.25f;
        float dx = TestMapLayout.GetHeightBeforePits(x + step, z) - TestMapLayout.GetHeightBeforePits(x - step, z);
        float dz = TestMapLayout.GetHeightBeforePits(x, z + step) - TestMapLayout.GetHeightBeforePits(x, z - step);
        Vector3 normal = new Vector3(-dx, step * 2f, -dz).normalized;
        normals.Add(mat.InverseTransformDirection(normal));
        uvs.Add(new Vector2(x, z) * 0.25f);
    }

    // 구덩이 깊이에 맞춰 감지 범위 높이와 덮개가 떨어지는 거리를 정한다
    private static void FitPitDepth(Transform trapRoot, float depth)
    {
        CapsuleCollider trigger = trapRoot.GetComponent<CapsuleCollider>();
        if (trigger != null)
        {
            trigger.height = depth + 1.6f;
            trigger.center = new Vector3(0f, -depth * 0.5f + 0.3f, 0f);
        }
        PitfallMotion motion = trapRoot.GetComponent<PitfallMotion>();
        if (motion != null)
        {
            SerializedFloat(motion, "pitDepth", depth);
        }
    }

    private static void SerializedFloat(Object component, string field, float value)
    {
        UnityEditor.SerializedObject serialized = new UnityEditor.SerializedObject(component);
        serialized.FindProperty(field).floatValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>
    /// 구덩이 안의 고정된 것들: 바닥의 깎은 말뚝(떨어지면 아픈 이유가 보이게), 무너진 덮개 잔해(가지·흙),
    /// 한쪽 벽의 튀어나온 바위 턱(점프로 한 칸씩 기어 올라와야 한다). 환각과 상관없이 늘 보인다.
    /// 예전 통나무 경사로는 "빠진 사람을 친절하게 올려보내 주는 장치"라 지웠다 (테스트 지적: 함정은 벌이다).
    /// 바위 턱 충돌체는 "EscapeRamp" 묶음에 모으고, 함정이 숨어 있을 때는 꺼 둔다 (덮개 위를 걷다 턱에 걸리지 않게).
    /// </summary>
    public static Transform BuildPitfallSupport(Transform trapRoot, Transform parent, TestMapMaterials materials)
    {
        // 받침은 회전 없이 함정 가운데에 둔다. 아래 계산은 모두 월드 방향(동서남북) 기준이다.
        Transform support = new GameObject(trapRoot.name + "_PitInside").transform;
        support.SetParent(parent, false);
        support.position = trapRoot.position;

        Vector3 center = trapRoot.position;
        Vector3 exit = new Vector3(TestMapLayout.PitExitDirection.x, 0f, TestMapLayout.PitExitDirection.y).normalized;
        Vector3 side = new Vector3(-exit.z, 0f, exit.x); // 바위 턱 줄의 옆 방향 (exit에 수직)

        // 어느 구덩이인지 찾아 깊이를 맞춘다 (구덩이마다 깊이가 다르다)
        int pitIndex = TestMapLayout.FindPitfallIndex(new Vector2(center.x, center.z));
        float depth = TestMapLayout.PitfallDepths[pitIndex];
        FitCoverToGround(trapRoot, pitIndex);
        FitPitDepth(trapRoot, depth);

        BuildPitStakes(support, center, exit, side, depth, materials);
        BuildClimbLedges(support, center, exit, side, depth, materials);

        TrapShapeBuilder.MarkStatic(support.gameObject);
        return support;
    }

    // 바닥 말뚝: 끝을 뾰족하게 깎은 나무 11~12개. 바위 턱 아래 자리는 비운다.
    // 테스트 지적 "뚜껑이 떨어지면 아래 가시가 안 보인다": 예전 말뚝은 가늘고 짧은데(0.35~0.5m) 바닥 가운데에
    // 무너진 잔해(낙엽 22장, 가지, 흙덩이)가 덮여 있어, 위에서 보면 "떨어진 뚜껑"만 보였다.
    // 지금은 말뚝을 굵고 길게(깊이의 45% 이상, 최소 0.55m), 끝은 밝은 깎은 면으로 하고, 잔해는 벽 밑으로만 밀어 둔다.
    private static void BuildPitStakes(Transform support, Vector3 center, Vector3 exit, Vector3 side, float depth, TestMapMaterials materials)
    {
        // 위 반지름을 아주 작게 해서 끝이 뾰족한 원뿔에 가까운 말뚝.
        Mesh stakeMesh = NatureMeshLibrary.GetTaperedCylinder("Trap_PitStake", 0.075f, 0.006f, 0.6f, 6);
        // 깎은 끝: 말뚝 끝 0.2m를 밝은 생나무 색(깎은 면)으로 덮는다. 몸통은 어두운 껍질 색 (어두운 구덩이 바닥에서도 가시가 보이게)
        Mesh tipMesh = NatureMeshLibrary.GetTaperedCylinder("Trap_PitStakeTip", 0.05f, 0.004f, 0.2f, 6);
        System.Random random = new System.Random(304);
        int placed = 0;
        for (int i = 0; i < 18 && placed < 12; i++)
        {
            float angle = (i + (float)random.NextDouble() * 0.5f) / 18f * Mathf.PI * 2f;
            // 가운데(0.2m)부터 벽 밑(1.2m)까지. 두 겹으로 나눠 위에서 봤을 때 바닥 전체에 가시가 보이게
            float distance = (i % 2 == 0 ? 0.2f : 0.7f) + (float)random.NextDouble() * 0.5f;
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;

            // 바위 턱 쪽(폭 ±0.75m) 안이면 건너뛴다. 턱으로 뛰어오를 때 말뚝이 뚫고 나오지 않게.
            bool onLedgeSide = Vector3.Dot(offset, exit) > 0.3f;
            if (onLedgeSide && Mathf.Abs(Vector3.Dot(offset, side)) < 0.75f)
            {
                continue;
            }

            Vector3 world = center + offset;
            float floor = TestMapLayout.GetSurfaceHeight(world.x, world.z);
            // 0.12m는 땅에 묻는다 (박힌 느낌). 조금씩 기울여 손으로 박은 느낌을 낸다.
            Quaternion tilt = Quaternion.Euler((float)random.NextDouble() * 16f - 8f, (float)random.NextDouble() * 360f, (float)random.NextDouble() * 16f - 8f);
            // 얕은 구덩이는 말뚝도 짧다 (깊이의 1/3 정도). 깊은 구덩이는 0.8~1.15m
            // 높이(메시 0.6m 기준 배율): 1m 구덩이 = 0.55~0.65m, 1.8m = 0.8~1.0m, 3m = 1.0~1.35m. 0.1m는 땅에 묻힌다
            float length = Mathf.Max(0.55f, Mathf.Min(1.0f, depth * 0.45f)) + (float)random.NextDouble() * 0.35f * Mathf.Min(1f, depth / 2.4f) + 0.1f;
            float heightScale = length / 0.6f;
            Vector3 stakeBase = support.InverseTransformPoint(new Vector3(world.x, floor - 0.1f, world.z));
            TrapShapeBuilder.CreatePart("Stake", support, stakeMesh, materials.trapStick, stakeBase, tilt, new Vector3(1f, heightScale, 1f));
            // 깎은 끝: 같은 축 위 끝부분 (말뚝 겉면보다 아주 조금 굵게 덮어 깎인 면처럼)
            Vector3 tipBase = stakeBase + tilt * (Vector3.up * (length - 0.2f));
            // 말뚝은 아래 0.075m → 끝 0.006m로 곧게 가늘어진다. 깎은 끝이 시작하는 높이의 말뚝 굵기에 맞춰 넓이를 줄인다
            float stakeRadiusThere = Mathf.Lerp(0.075f, 0.006f, (length - 0.2f) / length);
            float tipWidth = (stakeRadiusThere + 0.003f) / 0.05f;
            TrapShapeBuilder.CreatePart("StakeTip", support, tipMesh, materials.trapSpikeWood, tipBase, tilt, new Vector3(tipWidth, 1f, tipWidth));
            placed++;
        }

        // 바닥: 무너진 덮개 잔해 (부러진 가지, 흙덩이, 낙엽). 덮개 자체는 떨어진 뒤 사라지고 이 잔해가 남은 것처럼 보인다.
        // 발동 전에는 덮개 아래라 보이지 않는다. 잔해는 벽 밑 둘레(바닥 반지름의 80~100%)에만 둬서 가시를 가리지 않는다.
        Vector3 floorCenter = new Vector3(center.x, TestMapLayout.GetSurfaceHeight(center.x, center.z), center.z);
        Transform floorGroup = TrapShapeBuilder.CreateGroup("CollapsedDebris", support, support.InverseTransformPoint(floorCenter));
        System.Random debris = new System.Random(306);
        Mesh leaf = NatureMeshLibrary.GetLumpySphere("Lumpy_Leaf", 0, 0.1f, 71);
        for (int i = 0; i < 9; i++)
        {
            float angle = (float)debris.NextDouble() * Mathf.PI * 2f;
            float distance = TestMapLayout.PitFloorRadius * (0.8f + (float)debris.NextDouble() * 0.2f);
            Vector3 spot = new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
            spot.y = FloorOffset(floorCenter, spot) + 0.02f;
            TrapShapeBuilder.CreatePart("Leaf", floorGroup, leaf, materials.trapLeafLitter, spot,
                Quaternion.Euler(0f, (float)debris.NextDouble() * 360f, 0f), new Vector3(0.13f, 0.012f, 0.08f));
        }
        for (int i = 0; i < 3; i++)
        {
            // 부러진 가지: 벽을 따라 누운 방향(둘레 방향)으로, 한쪽 끝이 벽에 기대 살짝 들려 있다
            float angle = (i * 2.1f + 0.7f);
            Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
            Vector3 mid = radial * (TestMapLayout.PitFloorRadius * 0.88f);
            Vector3 half = tangent * (0.25f + (float)debris.NextDouble() * 0.2f);
            Vector3 from = mid - half;
            Vector3 to = mid + half;
            from.y = FloorOffset(floorCenter, from) + 0.03f;
            to.y = FloorOffset(floorCenter, to) + 0.1f;
            TrapShapeBuilder.CreateStick("BrokenStick", floorGroup, materials.trapStick, from, to, 0.03f, false);
        }
        Mesh clod = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_A", 1, 0.16f, 21);
        for (int i = 0; i < 3; i++)
        {
            float angle = i * 2.3f + 0.4f;
            Vector3 spot = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (TestMapLayout.PitFloorRadius * 0.92f);
            spot.y = FloorOffset(floorCenter, spot);
            TrapShapeBuilder.CreatePart("DirtClod", floorGroup, clod, materials.trapCover,
                spot, Quaternion.Euler(0f, i * 50f, 0f), new Vector3(0.3f, 0.11f, 0.26f));
        }
    }

    // 구덩이 바닥 가운데 기준으로, 그 자리 바닥 높이가 얼마나 높은지 (벽 쪽은 조금 올라간다)
    private static float FloorOffset(Vector3 floorCenter, Vector3 localSpot)
    {
        float x = floorCenter.x + localSpot.x;
        float z = floorCenter.z + localSpot.z;
        return TestMapLayout.GetSurfaceHeight(x, z) - floorCenter.y;
    }

    // 바위 턱: 바닥에서 가장자리까지 벽에서 튀어나온 바위들. 한 칸 0.6m라 점프(1.2m)로 한 칸씩 오른다.
    // 걸어서는 못 오르니 시간이 걸린다 (빠진 벌). 얕은 구덩이(1.2m 이하)는 점프로 바로 나오므로 턱을 만들지 않는다.
    // 동료가 손을 내밀어 끌어올리는 기능은 LATER.md.
    private static void BuildClimbLedges(Transform support, Vector3 center, Vector3 exit, Vector3 side, float depth, TestMapMaterials materials)
    {
        float floorY = TestMapLayout.GetSurfaceHeight(center.x, center.z);
        Mesh rockMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        GameObject colliders = new GameObject("EscapeRamp"); // Trap이 이 이름으로 찾아 켜고 끈다 (턱이 없어도 묶음은 만든다)
        colliders.transform.SetParent(support, false);

        int count = depth <= TestMapLayout.PitJumpOutDepth ? 0 : Mathf.CeilToInt((depth - TestMapLayout.PitLedgeStep) / TestMapLayout.PitLedgeStep - 0.01f);
        float[] distances = new float[count];
        float[] tops = new float[count];
        float[] sideShift = new float[count];
        for (int i = 0; i < count; i++)
        {
            // 마지막 턱이 가장자리 가까이(1.95m), 앞 턱은 0.42m씩 안쪽. 윗면은 0.6m씩 높아진다
            distances[i] = 1.95f - (count - 1 - i) * 0.42f;
            tops[i] = (i + 1) * TestMapLayout.PitLedgeStep;
            sideShift[i] = (i % 2 == 0 ? 0.22f : -0.18f); // 일직선이 아니게 조금씩 엇갈린다
        }
        for (int i = 0; i < distances.Length; i++)
        {
            Vector3 top = center + exit * distances[i] + side * sideShift[i];
            top.y = floorY + tops[i];
            // 보이는 바위: 윗면이 턱 높이에 오도록 가운데를 내리고, 벽 쪽으로 반쯤 묻는다
            // 바닥 쪽 턱은 바닥에서 솟은 바위 기둥이 된다: 바위 아래 끝이 땅 밑 0.1m까지 내려가게 키를 늘린다 (공중에 뜨지 않게)
            Vector3 rockCenter = top + exit * 0.15f;
            float groundBelow = TestMapLayout.GetSurfaceHeight(rockCenter.x, rockCenter.z);
            float halfHeight = Mathf.Max(0.5f, (top.y - groundBelow + 0.1f) * 0.5f);
            Vector3 size = new Vector3(0.8f, halfHeight, 0.7f);
            TrapShapeBuilder.CreatePart("LedgeRock", support, rockMesh, materials.cliffRock,
                support.InverseTransformPoint(rockCenter - Vector3.up * size.y * 0.9f),
                Quaternion.LookRotation(exit) * Quaternion.Euler(0f, i * 40f, 0f), size);
            // 밟는 면: 보이지 않는 얇은 상자 (윗면 = 턱 높이)
            GameObject step = new GameObject("LedgeStep_" + (i + 1));
            step.transform.SetParent(colliders.transform, false);
            step.transform.SetPositionAndRotation(top - Vector3.up * 0.15f, Quaternion.LookRotation(exit));
            step.AddComponent<BoxCollider>().size = new Vector3(0.7f, 0.3f, 0.55f);
        }
    }
}
