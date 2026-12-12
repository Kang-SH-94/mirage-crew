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
            BuildIndoorCover(cover, materials.path, materials.trapHole);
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

    // 야외 덮개: 거의 평평한 흙 덮개 + 낙엽 + 반쯤 묻힌 가지 두 개. 밟으면 같이 꺼지도록 한 그룹(cover)에 넣는다.
    // 예전엔 지름 1.9m, 높이 14cm 흙더미라 멀리서도 "여기 함정"이 보였다 (테스트 지적).
    // 지금은 땅 위로 2cm만 나오고 크기도 발판만 하다. 단서는 "그 자리만 낙엽이 몰려 있고, 가지가 엇갈려 묻힘".
    private static void BuildOutdoorCover(Transform cover, TestMapMaterials materials)
    {
        Mesh coverMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_TrapCover", 1, 0.1f, 61);
        TrapShapeBuilder.CreatePart("Mound", cover, coverMesh, materials.trapCover,
            new Vector3(0f, -0.012f, 0f), Quaternion.identity, new Vector3(0.62f, 0.032f, 0.56f));
        TrapShapeBuilder.AddLeafLitter(cover, materials, 7, 0.55f, 0.03f, 101);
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
    /// 실내 덮개: 바닥과 같은 재질의 얇은 돌판 한 장 + 가장자리 줄눈 + 가는 금.
    /// 돌판 윗면은 바닥보다 6mm 높다 (실내 바닥은 속이 꽉 찬 돌판이라 아래로 묻으면 바닥에 가려 안 보인다).
    /// 단서는 "타일 하나만 줄눈이 진하고 금이 가 있다" 정도. 풀·흙·낙엽은 쓰지 않는다.
    /// 가짜 함정(환각)도 이 함수로 실내용 겉모습을 만든다. 그래서 바닥 재질을 따로 받는다.
    /// </summary>
    public static MeshRenderer BuildIndoorCover(Transform cover, Material floor, Material seamDark)
    {
        const float top = 0.006f;           // 돌판 윗면 높이 (바닥 위 6mm)
        const float thickness = 0.03f;      // 나머지 2.4cm는 바닥 속에 묻혀 옆면이 안 보인다
        Vector3 slabSize = new Vector3(1.0f, thickness, 0.9f);
        Mesh slabMesh = ProceduralMeshLibrary.GetRoundedBox("Trap_FloorSlab", slabSize, 0.008f, 1);
        GameObject slab = TrapShapeBuilder.CreatePart("Slab", cover, slabMesh, floor,
            new Vector3(0f, top - thickness * 0.5f, 0f), Quaternion.identity, Vector3.one);

        // 줄눈: 돌판 네 변을 따라 진한 띠. 다른 바닥 타일 사이 줄눈보다 조금 넓어서 자세히 보면 "이 판만 따로 놓였다"가 보인다.
        Mesh strip = ProceduralMeshLibrary.GetRoundedBox("Trap_SeamStrip", new Vector3(1f, 0.004f, 0.014f), 0.001f, 1);
        float seamY = top + 0.0015f;
        TrapShapeBuilder.CreatePart("Seam", cover, strip, seamDark, new Vector3(0f, seamY, slabSize.z * 0.5f), Quaternion.identity, new Vector3(slabSize.x, 1f, 1f));
        TrapShapeBuilder.CreatePart("Seam", cover, strip, seamDark, new Vector3(0f, seamY, -slabSize.z * 0.5f), Quaternion.identity, new Vector3(slabSize.x, 1f, 1f));
        TrapShapeBuilder.CreatePart("Seam", cover, strip, seamDark, new Vector3(slabSize.x * 0.5f, seamY, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector3(slabSize.z, 1f, 1f));
        TrapShapeBuilder.CreatePart("Seam", cover, strip, seamDark, new Vector3(-slabSize.x * 0.5f, seamY, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector3(slabSize.z, 1f, 1f));

        // 금: 한쪽 모서리에서 가운데로 꺾이며 들어오는 가는 선 세 토막 (판 위에 납작하게 붙는다)
        Vector3[] crack = { new Vector3(0.46f, 0f, 0.3f), new Vector3(0.18f, 0f, 0.12f), new Vector3(0.05f, 0f, -0.1f), new Vector3(-0.22f, 0f, -0.18f) };
        for (int i = 0; i < crack.Length - 1; i++)
        {
            Vector3 from = crack[i];
            Vector3 to = crack[i + 1];
            Vector3 middle = (from + to) * 0.5f + Vector3.up * seamY;
            float length = Vector3.Distance(from, to);
            float yaw = Mathf.Atan2(to.z - from.z, to.x - from.x) * -Mathf.Rad2Deg; // 띠의 긴 축(x)을 금 방향으로 돌린다
            TrapShapeBuilder.CreatePart("Crack", cover, strip, seamDark, middle, Quaternion.Euler(0f, yaw, 0f),
                new Vector3(length, 1f, i == 0 ? 0.7f : 0.5f)); // 모서리 쪽이 조금 더 벌어져 있다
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
        TrapShapeBuilder.CreateStick("StakeTie", visual, materials.rope,
            new Vector3(0.43f, 0.2f, 0.08f), new Vector3(0.29f, 0.03f, 0.05f), 0.015f, false);

        // 휜 가지(용수철 장대): 덤불 속에서 뻗어 나온 잎 없는 가는 가지. 뿌리가 기준점이고 Z축으로 78도 휘어 끝이 고리 위로 온다.
        // 예전엔 잎 달린 3.6m 어린나무가 눕혀져 있어 "여기만 누운 나무"로 바로 티가 났다 (테스트 지적).
        // 지금은 밑동이 덤불에 묻히고, 가지는 손가락 굵기라 풀 사이로 잘 안 보인다. 단서 = 덤불에서 이상하게 길게 뻗은 가지 하나.
        // 길이 2.9m: 매달렸을 때(22도) 끝 높이 약 2.7m → 거꾸로 매달린 사람(1.85m) 머리가 땅에 닿지 않는다.
        Vector3 saplingBase = new Vector3(2.8f, 0f, 0.2f);
        Transform sapling = TrapShapeBuilder.CreateGroup("Sapling", visual, saplingBase);
        Mesh trunk = NatureMeshLibrary.GetTaperedCylinder("Trap_SpringPole", 0.04f, 0.014f, 2.9f, 6);
        // 줄기는 땅속 0.1m부터 시작해 뿌리가 떠 보이지 않게 한다.
        TrapShapeBuilder.CreatePart("Trunk", sapling, trunk, materials.trapStick,
            new Vector3(0f, -0.1f, 0f), Quaternion.identity, Vector3.one);
        Transform tip = TrapShapeBuilder.CreateGroup("Tip", sapling, new Vector3(0f, 2.8f, 0f));
        sapling.localRotation = Quaternion.Euler(0f, 0f, 78f);

        // 밑동을 덮는 덤불 (길가 덤불과 같은 모양이라 덤불만 보고는 구별할 수 없다)
        BushBuilder.CreateBush(visual, "CoverBush", saplingBase + new Vector3(0.15f, 0f, 0f), 1.05f, materials, 211);
        // 가지가 지나가는 풀밭 (가지 아래쪽을 가린다)
        TrapShapeBuilder.AddGrassRing(TrapShapeBuilder.CreateGroup("PoleGrass", visual, new Vector3(1.5f, 0f, 0.15f)), materials, 5, 0.7f, 0.85f, 212);

        // 나무 끝과 고리를 잇는 밧줄
        Transform rope = TrapShapeBuilder.CreateCylinder("Rope", visual, materials.rope, false);
        TrapMotion.StretchBetween(rope, tip.position, loop.transform.position, 0.025f);

        TrapShapeBuilder.AddTrigger(root, new Vector3(0.9f, 1f, 0.9f), new Vector3(0f, 0.5f, 0f));

        SnareMotion motion = root.AddComponent<SnareMotion>();
        EditorAssetUtility.SetReference(motion, "sapling", sapling);
        EditorAssetUtility.SetReference(motion, "saplingTip", tip);
        EditorAssetUtility.SetReference(motion, "loop", loop.transform);
        EditorAssetUtility.SetReference(motion, "rope", rope);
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
        TrapShapeBuilder.AddLeafLitter(cover, materials, 7, radius * 0.85f, 0.03f, 301);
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

    // 바닥 말뚝: 끝을 뾰족하게 깎은 짧은 나무 8~9개. 바위 턱 아래 자리는 비운다.
    private static void BuildPitStakes(Transform support, Vector3 center, Vector3 exit, Vector3 side, float depth, TestMapMaterials materials)
    {
        // 위 반지름을 아주 작게 해서 끝이 뾰족한 원뿔에 가까운 말뚝.
        Mesh stakeMesh = NatureMeshLibrary.GetTaperedCylinder("Trap_PitStake", 0.06f, 0.006f, 0.6f, 6);
        System.Random random = new System.Random(304);
        int placed = 0;
        for (int i = 0; i < 14 && placed < 9; i++)
        {
            float angle = (i + (float)random.NextDouble() * 0.5f) / 14f * Mathf.PI * 2f;
            float distance = 0.35f + (float)random.NextDouble() * 0.9f;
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
            float height = Mathf.Min(0.8f, depth * 0.35f) + (float)random.NextDouble() * 0.35f * Mathf.Min(1f, depth / 2.4f);
            TrapShapeBuilder.CreatePart("Stake", support, stakeMesh, materials.trapSpikeWood,
                support.InverseTransformPoint(new Vector3(world.x, floor - 0.12f, world.z)), tilt, new Vector3(1f, height, 1f));
            placed++;
        }

        // 바닥: 무너진 덮개 잔해 (부러진 가지, 흙덩이, 낙엽). 덮개 자체는 떨어진 뒤 사라지고 이 잔해가 남은 것처럼 보인다.
        // 발동 전에는 덮개 아래라 보이지 않는다.
        Vector3 floorCenter = new Vector3(center.x, TestMapLayout.GetSurfaceHeight(center.x, center.z), center.z);
        Transform floorGroup = TrapShapeBuilder.CreateGroup("CollapsedDebris", support, support.InverseTransformPoint(floorCenter));
        TrapShapeBuilder.AddLeafLitter(floorGroup, materials, 22, TestMapLayout.PitFloorRadius * 0.95f, 0.04f, 305);
        System.Random debris = new System.Random(306);
        for (int i = 0; i < 6; i++)
        {
            float angle = (float)debris.NextDouble() * Mathf.PI * 2f;
            float yaw = (float)debris.NextDouble() * 180f;
            Vector3 mid = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ((float)debris.NextDouble() * 0.9f);
            Vector3 half = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.25f + (float)debris.NextDouble() * 0.3f, 0f, 0f);
            // 부러진 가지는 한쪽 끝이 살짝 들려 있다 (흙더미에 얹힘)
            TrapShapeBuilder.CreateStick("BrokenStick", floorGroup, materials.trapStick,
                mid - half + new Vector3(0f, 0.03f, 0f), mid + half + new Vector3(0f, 0.09f, 0f), 0.03f, false);
        }
        Mesh clod = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_A", 1, 0.16f, 21);
        for (int i = 0; i < 4; i++)
        {
            float angle = i * 1.7f + 0.4f;
            TrapShapeBuilder.CreatePart("DirtClod", floorGroup, clod, materials.trapCover,
                new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (0.4f + i * 0.18f), Quaternion.Euler(0f, i * 50f, 0f), new Vector3(0.35f, 0.12f, 0.3f));
        }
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
