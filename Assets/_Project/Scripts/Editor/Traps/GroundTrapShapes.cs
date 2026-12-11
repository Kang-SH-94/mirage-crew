// =============================================================================
// GroundTrapShapes.cs  (에디터 전용)
// 역할: 땅에 숨는 함정 세 종류의 모양을 만든다: 가시 발판, 올가미, 꺼지는 땅.
// 붙이는 곳: 어디에도 붙이지 않는다. TrapShapeBuilder.CreateTrapShape가 부른다.
//
// 숨기는 원칙 (CLAUDE.md 11번):
//   - 색은 주변 풀·흙과 거의 같게. 덮개 가장자리에 풀 몇 포기를 둘러 맨땅 경계를 흐린다.
//   - 대신 자세히 보면 알 수 있는 단서를 하나씩 남긴다:
//       가시 발판 = 엇갈린 나뭇가지와 그 자리만 낙엽이 쌓임
//       올가미   = 이상하게 휘어 있는 어린나무와 땅에 박힌 말뚝
//       꺼지는 땅 = 격자로 엮은 가지가 낙엽 사이로 살짝 보임, 둘레가 아주 조금 꺼져 있음
//   - 모든 부품은 땅에 닿아 있다. 공중에 뜬 부품이 없다.
// =============================================================================
using UnityEngine;

public static class GroundTrapShapes
{
    // ------------------------------------------------------------------ 가시 발판

    public static void BuildSpikePlate(GameObject root, Transform visual, TestMapMaterials materials)
    {
        // 덮개 묶음: 흙더미 + 낙엽 + 나뭇가지. 밟으면 같이 꺼지도록 한 그룹에 넣는다.
        Transform cover = TrapShapeBuilder.CreateGroup("Cover", visual, Vector3.zero);
        Mesh coverMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_TrapCover", 1, 0.1f, 61);
        TrapShapeBuilder.CreatePart("Mound", cover, coverMesh, materials.trapCover,
            new Vector3(0f, 0.01f, 0f), Quaternion.identity, new Vector3(0.95f, 0.07f, 0.85f));
        TrapShapeBuilder.AddLeafLitter(cover, materials, 9, 0.7f, 0.06f, 101);
        for (int s = 0; s < 3; s++)
        {
            // 가지를 눕혀서 엇갈리게 놓는다 (단서)
            Vector3 center = new Vector3((s - 1f) * 0.2f, 0.075f, (s - 1f) * 0.05f);
            Quaternion yaw = Quaternion.Euler(0f, s * 53f + 15f, 0f);
            Vector3 half = yaw * new Vector3(0.3f - s * 0.04f, 0f, 0f);
            TrapShapeBuilder.CreateStick("Stick", cover, materials.trapStick, center - half, center + half, 0.03f, false);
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

        TrapShapeBuilder.AddGrassRing(visual, materials, 5, 0.85f, 0.8f, 102);
        TrapShapeBuilder.AddTrigger(root, new Vector3(1.4f, 1f, 1.3f), new Vector3(0f, 0.5f, 0f));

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

        // 어린나무: 뿌리가 기준점. Z축으로 70도 휘어서 끝이 고리 위로 온다 (SnareMotion이 각도를 맞춘다).
        Vector3 saplingBase = new Vector3(2f, 0f, 0.2f);
        Transform sapling = TrapShapeBuilder.CreateGroup("Sapling", visual, saplingBase);
        Mesh trunk = NatureMeshLibrary.GetTaperedCylinder("Trap_SaplingTrunk", 0.05f, 0.022f, 2.4f, 6);
        // 줄기는 땅속 0.1m부터 시작해 뿌리가 떠 보이지 않게 한다.
        TrapShapeBuilder.CreatePart("Trunk", sapling, trunk, materials.bark,
            new Vector3(0f, -0.1f, 0f), Quaternion.identity, Vector3.one);
        Mesh leaves = NatureMeshLibrary.GetLumpySphere("Lumpy_Canopy_A", 1, 0.12f, 11);
        TrapShapeBuilder.CreatePart("Leaves", sapling, leaves, materials.leavesSage,
            new Vector3(0f, 2.05f, 0f), Quaternion.identity, new Vector3(0.38f, 0.48f, 0.38f));
        TrapShapeBuilder.CreatePart("Leaves", sapling, leaves, materials.leavesOlive,
            new Vector3(0.06f, 1.65f, 0.05f), Quaternion.Euler(0f, 40f, 0f), new Vector3(0.3f, 0.36f, 0.3f));
        Transform tip = TrapShapeBuilder.CreateGroup("Tip", sapling, new Vector3(0f, 2.3f, 0f));
        sapling.localRotation = Quaternion.Euler(0f, 0f, 70f);

        // 뿌리 쪽 흙더미 (땅에 박힌 느낌)
        Mesh mound = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_A", 1, 0.16f, 21);
        TrapShapeBuilder.CreatePart("RootMound", visual, mound, materials.boulderMoss,
            saplingBase, Quaternion.identity, new Vector3(0.22f, 0.07f, 0.22f));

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
        for (int i = 0; i < 3; i++)
        {
            float offset = (i - 1) * 0.55f;
            // 가로 가지와 세로 가지 (격자). 낙엽 사이로 조금 보이는 것이 단서.
            TrapShapeBuilder.CreateStick("LatticeStick", cover, materials.trapStick,
                new Vector3(-radius * 0.9f, 0.045f, offset), new Vector3(radius * 0.9f, 0.045f, offset + 0.08f), 0.035f, false);
            TrapShapeBuilder.CreateStick("LatticeStick", cover, materials.trapStick,
                new Vector3(offset, 0.05f, -radius * 0.9f), new Vector3(offset - 0.06f, 0.05f, radius * 0.9f), 0.035f, false);
        }
        TrapShapeBuilder.AddLeafLitter(cover, materials, 16, radius * 0.95f, 0.06f, 301);
        TrapShapeBuilder.AddGrassRing(cover, materials, 4, radius * 0.5f, 0.7f, 302);

        // 둘레의 풀: 덮개 바깥 땅에 있으므로 무너지지 않는다. 덮개 가장자리 경계를 가린다.
        TrapShapeBuilder.AddGrassRing(visual, materials, 8, radius + 0.15f, 0.85f, 303);

        // 감지 범위: 구덩이 위쪽부터 바닥까지. 몸 가운데가 구덩이 안쪽(약 1.1m)에 들어와야 발동하도록
        // 구덩이보다 좁게 잡는다 (캐릭터 몸 반지름 0.55m가 더해지므로). 가장자리를 스치기만 하면 발동하지 않는다.
        TrapShapeBuilder.AddTrigger(root, new Vector3(1.2f, 2.4f, 1.2f), new Vector3(0f, -0.4f, 0f));

        PitfallMotion motion = root.AddComponent<PitfallMotion>();
        EditorAssetUtility.SetReference(motion, "cover", cover);
    }
}
