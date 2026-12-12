// =============================================================================
// FenceBuilder.cs  (에디터 전용)
// 역할: 울타리 기믹 네 가지의 모양을 만들고 스크립트를 연결한다.
//         - 매듭 울타리 (KnotFence): 깎은 통나무 기둥 + 경첩 문. 가운데 밧줄 매듭을 풀면 문이 안쪽으로 젖혀진다.
//         - 무거운 울타리 (HeavyFence): 끝을 깎은 통나무를 밧줄로 엮은 판. 둘이 들어야 열린다. 혼자일 땐 쓰러진 판만.
//         - 썩은 울타리 (BreakableFence): 바랜 널빤지 울타리. 부수면 나무 조각이 흩어진다.
//         - 환각 울타리: 매듭 울타리와 같은 모양 (환각 풀에 넣어 환각자 눈에만 보인다). 충돌체는 몸이 닿았는지만 본다.
// 붙이는 곳: 어디에도 붙이지 않는다. ExpeditionMapBuilder가 불러 쓴다.
//
// 모양 원칙 (CLAUDE.md 11번): 단순 도형 그대로 쓰지 않는다. 기둥은 위가 가는 7각 통나무로 조금씩 기울고,
// 가로대는 가운데가 살짝 꺾여 처지고, 이음매마다 밧줄을 감는다. 기둥은 땅에 35cm 박고 밑동에 돌을 괸다.
// 좌표: 위치 기준점 = 울타리 가운데 바닥. 울타리는 로컬 X축을 따라 선다 (yaw로 돌린다). 앞(+Z) = 다가오는 쪽.
// =============================================================================
using UnityEditor;
using UnityEngine;

public static class FenceBuilder
{
    private const float PostSink = 0.35f;     // 기둥이 땅에 박히는 깊이
    private const float BlockHeight = 2.0f;   // 막는 충돌체 높이 (점프 1.2m로 못 넘는다)

    // ---------------------------------------------------------------- 매듭 울타리

    /// <summary>매듭 울타리. lockedBy는 나중에 ExpeditionMapBuilder가 캠프(RunWaypoint)를 넣는다.</summary>
    public static KnotFence BuildKnot(Transform parent, string name, Vector3 center, float yaw, float width, TestMapMaterials m, int seed)
    {
        System.Random random = new System.Random(seed);
        Transform root = CreateRoot(parent, name, center, yaw);
        GameObject closed = CreateGroup(root, "Closed");
        GameObject open = CreateGroup(root, "Open");

        float half = width * 0.5f;
        // 양쪽 기둥 (닫혀도 열려도 그대로 서 있다 → root 바로 아래)
        Post(root, new Vector3(-half, 0f, 0f), 1.55f, 0.11f, m, random);
        Post(root, new Vector3(half, 0f, 0f), 1.55f, 0.11f, m, random);

        // 문짝: 왼쪽 기둥에 경첩. 닫힘 = 길을 가로지름, 열림 = 안쪽(-Z)으로 100도 젖혀짐
        Transform closedPanel = GatePanel(closed.transform, "GatePanel", new Vector3(-half + 0.12f, 0f, 0f), 0f, width - 0.24f, m, random);
        GatePanel(open.transform, "GatePanelOpen", new Vector3(-half + 0.12f, 0f, 0f), 100f, width - 0.24f, m, random);
        // 오른쪽 기둥에 걸린 밧줄 매듭 (닫힘), 풀린 밧줄이 늘어진 모양 (열림)
        Vector3 knotPosition = new Vector3(half - 0.12f, 0.95f, 0.06f);
        RopeKnot(closed.transform, knotPosition, m);
        RopeCoil(open.transform, new Vector3(half - 0.05f, 0.95f, 0.1f), m, 0.07f);
        Hanging(open.transform, new Vector3(half - 0.02f, 0.9f, 0.12f), 0.45f, m);
        BlockCollider(closed, width);

        KnotFence fence = CreateHandle<KnotFence>(root, closedPanel, new Vector3(half - 0.35f, 0.95f, 0.15f));
        Wire(fence, closed, open);
        return fence;
    }

    // 경첩 문 한 짝: 위아래 가로대 + 세로 살 두 개 + 대각선 버팀대. hinge = 경첩 위치(로컬), swing = 젖힌 각도
    private static Transform GatePanel(Transform parent, string name, Vector3 hinge, float swing, float length, TestMapMaterials m, System.Random random)
    {
        Transform panel = new GameObject(name).transform;
        panel.SetParent(parent, false);
        panel.localPosition = hinge;
        panel.localRotation = Quaternion.Euler(0f, swing, 0f);
        Rail(panel, new Vector3(0f, 0.42f, 0f), new Vector3(length, 0.40f, 0f), 0.055f, m, random);
        Rail(panel, new Vector3(0f, 1.18f, 0f), new Vector3(length, 1.15f, 0f), 0.05f, m, random);
        Rail(panel, new Vector3(0.08f, 0.3f, 0.02f), new Vector3(0.08f, 1.3f, 0.02f), 0.045f, m, random);
        Rail(panel, new Vector3(length - 0.1f, 0.3f, 0.02f), new Vector3(length - 0.1f, 1.28f, 0.02f), 0.045f, m, random);
        Rail(panel, new Vector3(0.12f, 0.45f, 0.04f), new Vector3(length - 0.14f, 1.12f, 0.04f), 0.04f, m, random);
        // 이음매 밧줄 감기
        Lashing(panel, new Vector3(0.08f, 0.42f, 0.02f), Vector3.right, m);
        Lashing(panel, new Vector3(0.08f, 1.17f, 0.02f), Vector3.right, m);
        Lashing(panel, new Vector3(length - 0.1f, 0.41f, 0.02f), Vector3.right, m);
        Lashing(panel, new Vector3(length - 0.1f, 1.16f, 0.02f), Vector3.right, m);
        return panel;
    }

    // ---------------------------------------------------------------- 무거운 울타리 (협동)

    public static HeavyFence BuildHeavy(Transform parent, string name, Vector3 center, float yaw, float width, TestMapMaterials m, int seed)
    {
        System.Random random = new System.Random(seed);
        Transform root = CreateRoot(parent, name, center, yaw);
        GameObject closed = CreateGroup(root, "Closed");
        GameObject open = CreateGroup(root, "Open");
        GameObject solo = CreateGroup(root, "Solo");

        float half = width * 0.5f;
        // 판을 받치는 굵은 기둥 두 개 (늘 서 있다)
        Post(root, new Vector3(-half - 0.1f, 0f, -0.18f), 2.1f, 0.15f, m, random);
        Post(root, new Vector3(half + 0.1f, 0f, -0.18f), 2.1f, 0.15f, m, random);

        Transform closedPanel = Palisade(closed.transform, Vector3.zero, Quaternion.identity, width, m, random);
        // 열림: 둘이 들어 올려 오른쪽 기둥 옆에 비스듬히 세워 둔 모양
        Palisade(open.transform, new Vector3(half + 0.55f, 0f, -0.5f), Quaternion.Euler(0f, 80f, -12f), width, m, random);
        // 혼자: 판이 길 옆에 쓰러져 있다 (길은 열려 있다). 땅 위 0.12m에 눕힌다
        Palisade(solo.transform, new Vector3(-half - 0.4f, 0.12f, 0.9f), Quaternion.Euler(-90f, 70f, 0f), width, m, random);
        open.SetActive(false);
        solo.SetActive(false);
        BlockCollider(closed, width);

        HeavyFence fence = CreateHandle<HeavyFence>(root, closedPanel, new Vector3(0f, 0.9f, 0.2f));
        Wire(fence, closed, open);
        EditorAssetUtility.SetReference(fence, "soloParts", solo);
        return fence;
    }

    // 끝을 깎은 통나무를 나란히 세우고 가로 통나무 두 개에 밧줄로 묶은 판. 앞면 가운데에 손잡이 막대 두 개.
    private static Transform Palisade(Transform parent, Vector3 position, Quaternion rotation, float width, TestMapMaterials m, System.Random random)
    {
        Transform panel = new GameObject("Palisade").transform;
        panel.SetParent(parent, false);
        panel.localPosition = position;
        panel.localRotation = rotation;
        int count = Mathf.Max(4, Mathf.RoundToInt(width / 0.3f));
        float step = width / count;
        for (int i = 0; i < count; i++)
        {
            float x = -width * 0.5f + step * (i + 0.5f);
            float height = 1.6f + Next(random, -0.12f, 0.12f);
            float radius = 0.13f + Next(random, -0.015f, 0.015f);
            // 몸통 + 깎은 끝 (위로 갈수록 가늘다)
            Place(panel, RegionMeshKit.Cylinder(radius, radius * 0.9f, height, 7), m.bark,
                new Vector3(x, 0.02f, 0f), Quaternion.Euler(Next(random, -2f, 2f), Next(random, 0f, 360f), Next(random, -2f, 2f)));
            Place(panel, RegionMeshKit.Cylinder(radius * 0.9f, 0.015f, 0.28f, 7), m.plankLight,
                new Vector3(x, height, 0f), Quaternion.Euler(0f, Next(random, 0f, 360f), 0f));
        }
        for (int k = 0; k < 2; k++)
        {
            float y = k == 0 ? 0.45f : 1.25f;
            Rail(panel, new Vector3(-width * 0.5f, y, 0.16f), new Vector3(width * 0.5f, y + 0.02f, 0.16f), 0.07f, m, random);
            for (int i = 0; i < count; i += 2)
            {
                Lashing(panel, new Vector3(-width * 0.5f + step * (i + 0.5f), y, 0.12f), Vector3.right, m);
            }
        }
        // 손잡이 막대: 두 사람이 양쪽에서 잡는 자리
        Rail(panel, new Vector3(-width * 0.3f, 0.95f, 0.26f), new Vector3(-width * 0.12f, 0.95f, 0.26f), 0.035f, m, random);
        Rail(panel, new Vector3(width * 0.12f, 0.95f, 0.26f), new Vector3(width * 0.3f, 0.95f, 0.26f), 0.035f, m, random);
        return panel;
    }

    // ---------------------------------------------------------------- 썩은 울타리 (부수기)

    public static BreakableFence BuildBreakable(Transform parent, string name, Vector3 center, float yaw, float width, TestMapMaterials m, int seed)
    {
        System.Random random = new System.Random(seed);
        Transform root = CreateRoot(parent, name, center, yaw);
        GameObject closed = CreateGroup(root, "Closed");
        GameObject open = CreateGroup(root, "Open");
        float half = width * 0.5f;

        // 닫힘: 기둥 둘 + 가로대 둘 + 세로 널빤지 (높이가 들쭉날쭉, 하나는 빠져 있다 = 낡음)
        Transform panel = new GameObject("WeatheredPanel").transform;
        panel.SetParent(closed.transform, false);
        Post(panel, new Vector3(-half, 0f, 0f), 1.35f, 0.08f, m, random);
        Post(panel, new Vector3(half, 0f, 0f), 1.35f, 0.08f, m, random);
        Rail(panel, new Vector3(-half, 0.35f, 0.08f), new Vector3(half, 0.32f, 0.08f), 0.04f, m, random);
        Rail(panel, new Vector3(-half, 1.05f, 0.08f), new Vector3(half, 1.0f, 0.08f), 0.04f, m, random);
        int planks = Mathf.Max(4, Mathf.RoundToInt(width / 0.24f));
        float step = width / planks;
        for (int i = 0; i < planks; i++)
        {
            if (i == planks / 2 + 1)
            {
                continue; // 빠진 널빤지 하나
            }
            float x = -half + step * (i + 0.5f);
            float height = 1.05f + Next(random, -0.2f, 0.15f);
            Place(panel, RegionMeshKit.Box(new Vector3(step * 0.8f, height, 0.035f)), m.plankDark,
                new Vector3(x, height * 0.5f + 0.06f, 0.13f), Quaternion.Euler(0f, 0f, Next(random, -4f, 4f)));
        }

        // 열림: 기둥 밑동만 남고, 널빤지 조각이 바닥에 흩어져 있다
        for (int side = -1; side <= 1; side += 2)
        {
            Place(open.transform, RegionMeshKit.Cylinder(0.08f, 0.07f, 0.35f + PostSink, 7), m.bark,
                new Vector3(side * half, -PostSink, 0f), Quaternion.Euler(0f, Next(random, 0f, 360f), side * 6f));
        }
        for (int i = 0; i < 7; i++)
        {
            float length = Next(random, 0.35f, 0.9f);
            Place(open.transform, RegionMeshKit.Box(new Vector3(step * 0.8f, length, 0.035f)), m.plankDark,
                new Vector3(Next(random, -half, half), 0.03f, Next(random, -0.9f, 0.6f)),
                Quaternion.Euler(90f + Next(random, -6f, 6f), Next(random, 0f, 360f), 0f));
        }
        open.SetActive(false);
        BlockCollider(closed, width);

        BreakableFence fence = CreateHandle<BreakableFence>(root, panel, new Vector3(0f, 0.8f, 0.2f));
        Wire(fence, closed, open);
        EditorAssetUtility.SetReference(fence, "shakingPanel", panel);
        return fence;
    }

    // ---------------------------------------------------------------- 환각 울타리 (풀에 넣는 모양)

    /// <summary>
    /// 환각 풀에 넣을 울타리 모양. 뿌리에 Trigger 상자(몸이 닿으면 신기루처럼 사라진다) + 겉모습 "Visual".
    /// 진짜 매듭 울타리와 같은 모양이라 눈으로는 구별이 안 된다 (단서: 다른 사람은 그냥 지나간다).
    /// </summary>
    public static GameObject BuildPhantomShape(Transform parent, string name, float width, TestMapMaterials m, int seed)
    {
        System.Random random = new System.Random(seed);
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        BoxCollider touch = root.AddComponent<BoxCollider>();
        touch.isTrigger = true;
        touch.center = new Vector3(0f, 1f, 0f);
        touch.size = new Vector3(width, 2f, 0.8f);

        Transform visual = new GameObject("Visual").transform;
        visual.SetParent(root.transform, false);
        float half = width * 0.5f;
        Post(visual, new Vector3(-half, 0f, 0f), 1.55f, 0.11f, m, random);
        Post(visual, new Vector3(half, 0f, 0f), 1.55f, 0.11f, m, random);
        GatePanel(visual, "GatePanel", new Vector3(-half + 0.12f, 0f, 0f), 0f, width - 0.24f, m, random);
        RopeKnot(visual, new Vector3(half - 0.12f, 0.95f, 0.06f), m);
        return root;
    }

    // ---------------------------------------------------------------- 공통 조각

    private static Transform CreateRoot(Transform parent, string name, Vector3 center, float yaw)
    {
        Transform root = new GameObject(name).transform;
        root.SetParent(parent, false);
        root.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
        return root;
    }

    private static GameObject CreateGroup(Transform root, string name)
    {
        GameObject group = new GameObject(name);
        group.transform.SetParent(root, false);
        return group;
    }

    // 손잡는 곳 (Interactable이 붙는 오브젝트) + 손 목표(grip)
    private static T CreateHandle<T>(Transform root, Transform panel, Vector3 localPosition) where T : FenceGimmick
    {
        GameObject handle = new GameObject("Handle");
        handle.transform.SetParent(root, false);
        handle.transform.localPosition = localPosition;
        Transform grip = new GameObject("Grip").transform;
        grip.SetParent(handle.transform, false);
        T fence = handle.AddComponent<T>();
        EditorAssetUtility.SetReference(fence, "grip", grip);
        SerializedObject so = new SerializedObject(fence);
        so.FindProperty("interactRange").floatValue = 2.0f; // 울타리는 길어서 조금 멀리서도 잡게
        so.ApplyModifiedPropertiesWithoutUndo();
        return fence;
    }

    private static void Wire(FenceGimmick fence, GameObject closed, GameObject open)
    {
        EditorAssetUtility.SetReference(fence, "closedParts", closed);
        EditorAssetUtility.SetReference(fence, "openParts", open);
        open.SetActive(false);
    }

    // 길을 막는 상자 (닫힘 묶음 안). 울타리 폭 + 양끝 0.2m, 높이 2m.
    private static void BlockCollider(GameObject closed, float width)
    {
        BoxCollider box = closed.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, BlockHeight * 0.5f, 0f);
        box.size = new Vector3(width + 0.4f, BlockHeight, 0.35f);
    }

    // 깎은 통나무 기둥: 위가 조금 가늘고, 살짝 기울고, 35cm 땅에 박힌다. 밑동에 돌 세 개.
    private static void Post(Transform parent, Vector3 basePosition, float height, float radius, TestMapMaterials m, System.Random random)
    {
        Place(parent, RegionMeshKit.Cylinder(radius, radius * 0.82f, height + PostSink, 7), m.bark,
            basePosition - new Vector3(0f, PostSink, 0f), Quaternion.Euler(Next(random, -2.5f, 2.5f), Next(random, 0f, 360f), Next(random, -2.5f, 2.5f)));
        // 기둥 꼭대기를 비스듬히 자른 단면 (밝은 나무색)
        Place(parent, RegionMeshKit.Cylinder(radius * 0.8f, radius * 0.6f, 0.04f, 7), m.plankLight,
            basePosition + new Vector3(0f, height, 0f), Quaternion.Euler(8f, 0f, 0f));
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        for (int i = 0; i < 3; i++)
        {
            float angle = (i * 120f + Next(random, 0f, 40f)) * Mathf.Deg2Rad;
            NatureDecorator.CreateMeshObject("PostStone", parent, stone, m.boulder,
                basePosition + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (radius + 0.09f) + new Vector3(0f, 0.03f, 0f),
                Quaternion.Euler(0f, i * 70f, 0f), new Vector3(0.2f, 0.13f, 0.17f), local: true);
        }
    }

    // 가로대: a에서 b까지. 가운데가 살짝 꺾여 처진다 (곧은 원기둥 두 토막). 끝은 조금 가늘다.
    private static void Rail(Transform parent, Vector3 a, Vector3 b, float radius, TestMapMaterials m, System.Random random)
    {
        Vector3 middle = (a + b) * 0.5f + new Vector3(0f, -Next(random, 0.01f, 0.035f), Next(random, -0.015f, 0.015f));
        RailSegment(parent, a, middle, radius * 0.9f, radius, m);
        RailSegment(parent, middle, b, radius, radius * 0.88f, m);
    }

    private static void RailSegment(Transform parent, Vector3 from, Vector3 to, float fromRadius, float toRadius, TestMapMaterials m)
    {
        Vector3 direction = to - from;
        Place(parent, RegionMeshKit.Cylinder(fromRadius, toRadius, direction.magnitude + 0.02f, 7), m.bark,
            from, Quaternion.FromToRotation(Vector3.up, direction.normalized));
    }

    // 밧줄 감기: 막대 둘레에 고리 두 바퀴
    private static void Lashing(Transform parent, Vector3 position, Vector3 along, TestMapMaterials m)
    {
        Mesh ring = ProceduralMeshLibrary.GetTorus("Torus_Lashing", 0.06f, 0.012f, 12, 5);
        Quaternion around = Quaternion.FromToRotation(Vector3.up, along);
        Place(parent, ring, m.rope, position - along * 0.025f, around);
        Place(parent, ring, m.rope, position + along * 0.025f, around * Quaternion.Euler(8f, 0f, 0f));
    }

    // 매듭: 감긴 밧줄 뭉치 + 늘어진 두 끝
    private static void RopeKnot(Transform parent, Vector3 position, TestMapMaterials m)
    {
        RopeCoil(parent, position, m, 0.08f);
        NatureDecorator.CreateMeshObject("KnotLump", parent, NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22), m.rope,
            position + new Vector3(0f, 0f, 0.05f), Quaternion.identity, new Vector3(0.11f, 0.1f, 0.08f), local: true);
        Hanging(parent, position + new Vector3(-0.03f, -0.05f, 0.07f), 0.32f, m);
        Hanging(parent, position + new Vector3(0.04f, -0.05f, 0.06f), 0.24f, m);
    }

    private static void RopeCoil(Transform parent, Vector3 position, TestMapMaterials m, float radius)
    {
        Mesh ring = ProceduralMeshLibrary.GetTorus("Torus_RopeCoil", 1f, 0.2f, 14, 6);
        for (int i = 0; i < 3; i++)
        {
            NatureDecorator.CreateMeshObject("RopeCoil", parent, ring, m.rope,
                position + new Vector3(0f, (i - 1) * 0.035f, 0f), Quaternion.Euler(90f + (i - 1) * 6f, 0f, 0f),
                new Vector3(radius, radius, radius), local: true);
        }
    }

    // 늘어진 밧줄 끝 (가는 원기둥, 아래로)
    private static void Hanging(Transform parent, Vector3 top, float length, TestMapMaterials m)
    {
        Place(parent, RegionMeshKit.Cylinder(0.012f, 0.01f, length, 5), m.rope, top, Quaternion.Euler(180f + 6f, 0f, 4f));
    }

    // 로컬 좌표로 메시 하나 놓기 (그림자는 기둥·판만 의미가 있어 작은 조각도 켜 둔다. 수가 적다)
    private static void Place(Transform parent, Mesh mesh, Material material, Vector3 localPosition, Quaternion localRotation)
    {
        NatureDecorator.CreateMeshObject(mesh.name, parent, mesh, material, localPosition, localRotation, Vector3.one, local: true);
    }

    private static float Next(System.Random random, float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }
}
