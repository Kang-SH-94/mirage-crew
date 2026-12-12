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

    public static void BuildSpikePlate(GameObject root, Transform visual, TestMapMaterials materials)
    {
        // 덮개 묶음: 거의 평평한 흙 덮개 + 낙엽 + 반쯤 묻힌 가지 두 개. 밟으면 같이 꺼지도록 한 그룹에 넣는다.
        // 예전엔 지름 1.9m, 높이 14cm 흙더미라 멀리서도 "여기 함정"이 보였다 (테스트 지적).
        // 지금은 땅 위로 2cm만 나오고 크기도 발판만 하다. 단서는 "그 자리만 낙엽이 몰려 있고, 가지가 엇갈려 묻힘".
        Transform cover = TrapShapeBuilder.CreateGroup("Cover", visual, Vector3.zero);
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

        // 가시 묶음: 판 하나에 깎은 나무 가시 9개. 평소에는 땅속에 있다 (SpikePlateMotion이 내려 둔다).
        // 에디터 화면에서도 숨은 모습으로 보이게 처음부터 땅속에 둔다 (SpikePlateMotion의 hiddenHeight와 같은 값).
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

        TrapShapeBuilder.AddGrassRing(visual, materials, 4, 0.6f, 0.7f, 102); // 둘레 풀 몇 포기가 경계를 흐린다
        TrapShapeBuilder.AddTrigger(root, new Vector3(1.2f, 1f, 1.1f), new Vector3(0f, 0.5f, 0f)); // 덮개보다 조금 넓게 (가시판 크기)

        SpikePlateMotion motion = root.AddComponent<SpikePlateMotion>();
        EditorAssetUtility.SetReference(motion, "spikes", spikes);
        EditorAssetUtility.SetReference(motion, "cover", cover);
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

        // 덮개: 가지를 격자로 엮고 그 위에 흙과 낙엽, 풀을 얹었다. 무너질 때 한 덩어리로 떨어진다.
        Transform cover = TrapShapeBuilder.CreateGroup("Cover", visual, Vector3.zero);
        Mesh coverMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_PitCover", 2, 0.05f, 62);
        TrapShapeBuilder.CreatePart("Mat", cover, coverMesh, materials.trapCover,
            new Vector3(0f, 0f, 0f), Quaternion.identity, new Vector3(radius + 0.05f, 0.05f, radius + 0.05f));
        for (int i = 0; i < 5; i++)
        {
            float offset = (i - 2) * 0.8f;
            // 원 안에 들어가는 가지 길이 (가장자리로 갈수록 짧다). 피타고라스: 반현 = √(r² - d²)
            float halfLength = Mathf.Sqrt(radius * radius - offset * offset) * 0.9f;
            // 가로 가지와 세로 가지 (격자). 낙엽 사이로 조금 보이는 것이 단서.
            TrapShapeBuilder.CreateStick("LatticeStick", cover, materials.trapStick,
                new Vector3(-halfLength, 0.045f, offset), new Vector3(halfLength, 0.045f, offset + 0.08f), 0.04f, false);
            TrapShapeBuilder.CreateStick("LatticeStick", cover, materials.trapStick,
                new Vector3(offset, 0.05f, -halfLength), new Vector3(offset - 0.06f, 0.05f, halfLength), 0.04f, false);
        }
        TrapShapeBuilder.AddLeafLitter(cover, materials, 34, radius * 0.95f, 0.06f, 301);
        TrapShapeBuilder.AddGrassRing(cover, materials, 7, radius * 0.55f, 0.7f, 302);

        // 둘레의 풀: 덮개 바깥 땅에 있으므로 무너지지 않는다. 덮개 가장자리 경계를 가린다.
        TrapShapeBuilder.AddGrassRing(visual, materials, 13, radius + 0.15f, 0.85f, 303);

        // 감지 범위: 세운 원기둥(캡슐) 모양. 상자 모양이면 모서리가 구덩이 밖까지 튀어나와,
        // 가장자리를 스치기만 해도 발동한다. 반지름 = 구덩이 반지름 - 캐릭터 몸 반지름(0.55) - 여유 0.25.
        // 그래서 몸 가운데가 구덩이 안쪽에 들어와야(= 정말 빠질 자리) 발동한다.
        CapsuleCollider trigger = root.AddComponent<CapsuleCollider>();
        trigger.isTrigger = true;
        trigger.direction = 1; // 1 = Y축 (세로로 세운다)
        trigger.radius = radius - 0.8f;
        trigger.height = TestMapLayout.PitDepth + 1.6f;
        trigger.center = new Vector3(0f, -TestMapLayout.PitDepth * 0.5f + 0.3f, 0f);

        PitfallMotion motion = root.AddComponent<PitfallMotion>();
        EditorAssetUtility.SetReference(motion, "cover", cover);
    }

    /// <summary>
    /// 구덩이 안의 고정된 것들: 바닥의 깎은 말뚝(떨어지면 아픈 이유가 보이게)과
    /// 빠져나오는 통나무 경사로(벽이 가팔라 점프로는 못 나온다). 환각과 상관없이 늘 보인다.
    /// 경사로 충돌체는 "EscapeRamp"라는 이름으로 만들고, Trap이 숨어 있을 때 꺼 둔다 (TrapShapeBuilder.LinkSupport).
    /// </summary>
    public static Transform BuildPitfallSupport(Transform trapRoot, Transform parent, TestMapMaterials materials)
    {
        // 받침은 회전 없이 함정 가운데에 둔다. 아래 계산은 모두 월드 방향(동서남북) 기준이다.
        Transform support = new GameObject(trapRoot.name + "_PitInside").transform;
        support.SetParent(parent, false);
        support.position = trapRoot.position;

        Vector3 center = trapRoot.position;
        Vector3 exit = new Vector3(TestMapLayout.PitExitDirection.x, 0f, TestMapLayout.PitExitDirection.y).normalized;
        Vector3 side = new Vector3(-exit.z, 0f, exit.x); // 경사로의 옆 방향 (exit에 수직)

        BuildPitStakes(support, center, exit, side, materials);
        BuildEscapeRamp(support, center, exit, side, materials);

        TrapShapeBuilder.MarkStatic(support.gameObject);
        return support;
    }

    // 바닥 말뚝: 끝을 뾰족하게 깎은 짧은 나무 8~9개. 경사로가 지나가는 자리는 비운다.
    private static void BuildPitStakes(Transform support, Vector3 center, Vector3 exit, Vector3 side, TestMapMaterials materials)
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

            // 경사로 띠(경사로 쪽, 폭 ±0.75m) 안이면 건너뛴다. 경사로를 걸을 때 말뚝이 뚫고 나오지 않게.
            bool onRampSide = Vector3.Dot(offset, exit) > -1.0f;
            if (onRampSide && Mathf.Abs(Vector3.Dot(offset, side)) < 0.75f)
            {
                continue;
            }

            Vector3 world = center + offset;
            float floor = TestMapLayout.GetSurfaceHeight(world.x, world.z);
            // 0.12m는 땅에 묻는다 (박힌 느낌). 조금씩 기울여 손으로 박은 느낌을 낸다.
            Quaternion tilt = Quaternion.Euler((float)random.NextDouble() * 16f - 8f, (float)random.NextDouble() * 360f, (float)random.NextDouble() * 16f - 8f);
            float height = 0.8f + (float)random.NextDouble() * 0.35f;
            TrapShapeBuilder.CreatePart("Stake", support, stakeMesh, materials.trapSpikeWood,
                support.InverseTransformPoint(new Vector3(world.x, floor - 0.12f, world.z)), tilt, new Vector3(1f, height, 1f));
            placed++;
        }

        // 바닥의 흙과 마른 가지 몇 개 (말뚝 사이가 휑하지 않게)
        Transform floorGroup = TrapShapeBuilder.CreateGroup("FloorLitter", support,
            support.InverseTransformPoint(new Vector3(center.x, TestMapLayout.GetSurfaceHeight(center.x, center.z), center.z)));
        TrapShapeBuilder.AddLeafLitter(floorGroup, materials, 10, TestMapLayout.PitFloorRadius * 0.9f, 0.02f, 305);
    }

    // 통나무 경사로: 통나무 두 개를 밧줄로 묶어 바닥에서 가장자리까지 비스듬히 걸쳐 놓았다.
    // 기울기 약 37도 (CharacterController가 오를 수 있는 45도보다 완만하다).
    private static void BuildEscapeRamp(Transform support, Vector3 center, Vector3 exit, Vector3 side, TestMapMaterials materials)
    {
        // 아래 끝: 가운데 너머 바닥 (0.8m 반대쪽). 위 끝: 구덩이 가장자리 바로 바깥 땅.
        Vector3 bottom = center - exit * 0.8f;
        bottom.y = TestMapLayout.GetSurfaceHeight(bottom.x, bottom.z) + 0.05f;
        Vector3 top = center + exit * (TestMapLayout.PitRimRadius + 0.05f);
        top.y = TestMapLayout.GetSurfaceHeight(top.x, top.z) + 0.05f;
        Vector3 along = (top - bottom).normalized;
        // 통나무 끝은 가장자리 밖으로 0.35m 더 나온다 (위에서 보면 살짝 보이는 단서).
        Vector3 logEnd = top + along * 0.35f;

        const float logThickness = 0.24f;
        for (int i = -1; i <= 1; i += 2)
        {
            Vector3 shift = side * (0.24f * i);
            TrapShapeBuilder.CreateStick("RampLog", support, materials.bark,
                support.InverseTransformPoint(bottom + shift), support.InverseTransformPoint(logEnd + shift), logThickness, true);
        }
        // 묶은 밧줄 세 군데
        for (int k = 1; k <= 3; k++)
        {
            Vector3 tiePoint = Vector3.Lerp(bottom, top, k / 4f) + Vector3.up * 0.06f;
            TrapShapeBuilder.CreateStick("RampTie", support, materials.rope,
                support.InverseTransformPoint(tiePoint - side * 0.42f), support.InverseTransformPoint(tiePoint + side * 0.42f), 0.05f, false);
        }

        // 걷는 면: 통나무 윗면 높이에 맞춘 얇은 상자. 보이지 않고 충돌만 한다.
        // 상자의 앞(z)을 경사 방향으로 돌리고, 가운데를 통나무 축보다 조금 아래에 둬서 윗면 = 통나무 윗면.
        GameObject ramp = new GameObject("EscapeRamp");
        ramp.transform.SetParent(support, false);
        Vector3 rampUp = Vector3.Cross(along, side).normalized;
        if (rampUp.y < 0f)
        {
            rampUp = -rampUp; // 위를 향하게
        }
        ramp.transform.SetPositionAndRotation((bottom + top) * 0.5f, Quaternion.LookRotation(along, rampUp));
        BoxCollider box = ramp.AddComponent<BoxCollider>();
        box.size = new Vector3(0.95f, 0.2f, Vector3.Distance(bottom, top) + 0.2f);
        box.center = new Vector3(0f, logThickness * 0.5f - 0.1f, 0f);
    }
}
