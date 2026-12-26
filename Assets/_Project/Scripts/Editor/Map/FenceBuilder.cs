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
using System.Collections.Generic;
using UnityEngine;

public static class FenceBuilder
{
    private const float PostSink = 0.35f;     // 기둥이 땅에 박히는 깊이
    private const float BlockHeight = 2.0f;   // 막는 충돌체 높이 (점프 1.2m로 못 넘는다)
    private const float OpenSwing = 75f;      // 매듭 문이 열릴 때 젖히는 각도. 90도 넘으면 문 끝이 옆 벽에 박힌다 (GateSwingMath 테스트)
    private const float KnotInset = 0.12f;    // 매듭 가운데를 오른쪽 기둥에서 길 안쪽으로 옮기는 거리 (진짜·가짜 같게)
    private const float SideStopLength = 1.2f; // 기둥 바깥 틈 막이 길이 (벽 비탈 속까지)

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

        // 문짝: 왼쪽 기둥에 경첩. 닫힘 = 길을 가로지름, 열림 = 안쪽(-Z)으로 OpenSwing만큼 젖혀짐.
        // 예전엔 100도까지 젖혀 문 끝이 기둥 바깥으로 넘어가 옆 암벽 속에 박혔다 (2026-12-13 테스트 지적: "열고 난 뒤 나무가 벽에 들어가").
        // 90도보다 덜 열면 문 끝이 경첩보다 길 안쪽에 남아 벽에 닿지 않는다. 벽에 안 닿는지와 지나갈 틈은 GateSwingMath(엔진 없는 계산 + 테스트)로 잰다.
        Vector3 hinge = new Vector3(-half + 0.12f, 0f, 0f);
        float panelLength = width - 0.24f;
        Transform closedPanel = GatePanel(closed.transform, "GatePanel", hinge, 0f, panelLength, m, random);
        Transform openPanel = GatePanel(open.transform, "GatePanelOpen", hinge, OpenSwing, panelLength, m, random);
        // 열린 문짝도 단단한 나무라 몸이 뚫고 지나가면 안 된다 → 얇은 충돌 상자 (열림 묶음과 함께 켜진다)
        BoxCollider openBox = openPanel.gameObject.AddComponent<BoxCollider>();
        openBox.center = new Vector3(panelLength * 0.5f, 0.8f, 0f);
        openBox.size = new Vector3(panelLength, 1.0f, 0.12f);
        // 문 끝 세로 살과 오른쪽 기둥을 함께 감아 묶은 굵은 밧줄 + 앞쪽의 큰 매듭 (닫힘).
        // 예전 매듭은 주먹보다 작아 "매듭 풀기" 안내만 뜨고 매듭이 안 보였다 (테스트 지적).
        // 지금은 손 높이(1.05m)에 굵은 감김 다섯 바퀴 + 머리만 한 매듭 + 늘어진 끈 두 가닥이라 멀리서도 "묶여 있다"가 보인다.
        // 감김이 기둥(반지름 0.11)과 문 끝 세로 살을 함께 두르는 자리: 둘의 가운데보다 조금 문 쪽(길 안쪽).
        // 기둥 바깥쪽으로 감김이 나가면 옆 암벽에 붙어 "벽과 겹친다"로 보인다 (2026-12-13 테스트 지적).
        Vector3 knotCenter = new Vector3(half - KnotInset, 1.05f, 0f);
        Transform knot = BigKnot(closed.transform, knotCenter, m);
        // 열림: 풀린 밧줄이 기둥에 느슨하게 감겨 늘어진 모양
        RopeCoil(open.transform, new Vector3(half, 1.0f, 0f), m, 0.13f);
        Hanging(open.transform, new Vector3(half + 0.05f, 0.98f, 0.12f), 0.7f, m);
        Hanging(open.transform, new Vector3(half - 0.04f, 0.96f, 0.14f), 0.55f, m);
        BlockCollider(closed, width);
        // 기둥과 암벽 사이 틈 막이: 울타리를 길보다 좁게 세워 기둥이 벽에서 떨어져 있으므로,
        // 그 틈(몸보다 좁다)과 벽 비탈로 비집고 지나가지 못하게 기둥 바깥으로 보이지 않는 막이를 둔다 (벽 비탈 속에 묻힌다).
        SideStop(root, -half, -1f);
        SideStop(root, half, 1f);

        // 손잡이(안내·손 위치)는 매듭 바로 앞: 안내가 뜨는 자리와 매듭이 같은 곳에 보인다
        KnotFence fence = CreateHandle<KnotFence>(root, closedPanel, knotCenter + new Vector3(0f, 0f, 0.3f));
        EditorAssetUtility.SetReference(fence, "knotVisual", knot);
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
            if (i == planks / 2 - 1)
            {
                // 부러져 꺾인 널빤지: 아래 토막은 서 있고 위 토막은 비스듬히 걸쳐 있다. "썩어서 약하다 → 차면 부서진다"가 모양으로 보인다
                float bx = -half + step * (i + 0.5f);
                Place(panel, RegionMeshKit.Box(new Vector3(step * 0.8f, 0.55f, 0.035f)), m.plankDark,
                    new Vector3(bx, 0.335f, 0.13f), Quaternion.Euler(0f, 0f, 3f));
                Place(panel, RegionMeshKit.Box(new Vector3(step * 0.8f, 0.5f, 0.035f)), m.plankDark,
                    new Vector3(bx + 0.06f, 0.86f, 0.16f), Quaternion.Euler(-12f, 0f, -18f));
                continue;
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
        // 잔해 널빤지는 울타리 자리 근처(뒤쪽~바로 앞)에만 둔다. 앞으로 튀어나온 밝은 나무 조각(줍는 것)과 섞이지 않게
        for (int i = 0; i < 5; i++)
        {
            float length = Next(random, 0.35f, 0.9f);
            Place(open.transform, RegionMeshKit.Box(new Vector3(step * 0.8f, length, 0.035f)), m.plankDark,
                new Vector3(Next(random, -half, half), 0.03f, Next(random, -0.9f, 0.3f)),
                Quaternion.Euler(90f + Next(random, -6f, 6f), Next(random, 0f, 360f), 0f));
        }
        // 주울 수 있는 나무 조각 두 개가 놓일 자리: 길 쪽(+Z, 앞)으로 잔해보다 멀리. 부서지는 순간 판 가운데에서
        // 이 자리로 튀어나와 떨어진다 (BreakableFence). 밝은 색 묶음이라 잔해와 구별된다. 부서지기 전에는 Open 묶음과 같이 꺼져 있다.
        BuildWoodPiece(open.transform, new Vector3(-half * 0.35f, 0f, 1.35f), 25f, m);
        BuildWoodPiece(open.transform, new Vector3(half * 0.4f, 0f, 1.6f), -50f, m);
        open.SetActive(false);
        BlockCollider(closed, width);

        BreakableFence fence = CreateHandle<BreakableFence>(root, panel, new Vector3(0f, 0.8f, 0.2f));
        Wire(fence, closed, open);
        EditorAssetUtility.SetReference(fence, "shakingPanel", panel);
        return fence;
    }

    // 줍는 나무 조각 하나: 부러진 널빤지 두 장이 겹쳐 놓인 모양. 부러진 끝이 비스듬히 뾰족하다.
    // 부스러기(작은 나무토막, 나뭇가지 같은 막대)와 못은 두지 않는다 (2026-12-13 사용자: 부스러기는 없애 달라).
    // 널빤지는 볼록한 윤곽을 두께만큼 늘린 닫힌 덩어리라 위·아래·옆 어디서 봐도 속이 비지 않는다.
    // 기준점은 땅 표면. WoodPiecePickup이 붙어 E로 줍는다 (가방 "나무 조각 +1", 줍는 소리).
    private static void BuildWoodPiece(Transform parent, Vector3 basePoint, float yaw, TestMapMaterials m)
    {
        Transform piece = new GameObject("WoodPiece").transform;
        piece.SetParent(parent, false);
        piece.localPosition = basePoint;
        piece.localRotation = Quaternion.Euler(0f, yaw, 0f);
        // 윤곽은 (길이 x, 폭 y), 두께는 z. 눕히려고 X로 90도 돌리면 폭이 땅 위 Z 방향이 된다.
        // 큰 널빤지: 한쪽은 톱으로 자른 듯 곧고, 반대쪽이 부러져 비스듬히 뾰족하다
        Mesh plankA = SignpostBuilder.ExtrudeConvex("Fence_WoodPlankA", new[]
        {
            new Vector2(-0.31f, -0.065f), new Vector2(0.25f, -0.065f), new Vector2(0.31f, 0.02f),
            new Vector2(0.22f, 0.065f), new Vector2(-0.31f, 0.065f),
        }, 0.045f);
        // 작은 널빤지: 양 끝이 다 부러졌다. 큰 것 위에 비스듬히 걸친다
        Mesh plankB = SignpostBuilder.ExtrudeConvex("Fence_WoodPlankB", new[]
        {
            new Vector2(-0.23f, -0.057f), new Vector2(0.16f, -0.057f), new Vector2(0.23f, -0.01f),
            new Vector2(0.2f, 0.057f), new Vector2(-0.17f, 0.057f), new Vector2(-0.23f, 0.0f),
        }, 0.04f);
        Place(piece, plankA, m.plankLight, new Vector3(0f, 0.0225f, 0f), Quaternion.Euler(90f, 0f, 0f));
        Place(piece, plankB, m.plankLight, new Vector3(0.05f, 0.065f, 0.03f), Quaternion.Euler(90f, 36f, 0f));

        // 놓일 자리는 울타리에서 1.3m 넘게 앞이라 땅 높이가 울타리 밑과 다를 수 있다: 실제 땅에 광선으로 붙인다 (떠 보이지 않게)
        Vector3 world = piece.position;
        piece.position = new Vector3(world.x, TrapGround.HeightAt(world.x, world.z), world.z);

        // 줍기 스크립트. 상호작용 거리는 기본 1.6m (PlayerInteractor가 맵 빌더가 모은 목록에서 찾는다)
        piece.gameObject.AddComponent<WoodPiecePickup>();
        // 중력: 울타리가 부서지면 BreakableFence가 튀겨 내보내고, 이 부품이 땅까지 떨어뜨려 납작하게 눕힌다.
        // 시작할 때 저절로 내려앉지는 않는다 (부서지기 전에는 Open 묶음과 같이 꺼져 있다).
        GravityDrop drop = piece.gameObject.AddComponent<GravityDrop>();
        SerializedObject dropSettings = new SerializedObject(drop);
        dropSettings.FindProperty("settleOnStart").boolValue = false;
        dropSettings.ApplyModifiedPropertiesWithoutUndo();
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
        BigKnot(visual, new Vector3(half - KnotInset, 1.05f, 0f), m); // 진짜와 같은 자리·크기의 큰 매듭 (겉모습이 단서가 되지 않게)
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
        // 손잡이에는 모양이 없어서 조준 범위를 직접 정한다: 땅(손잡이 아래 localPosition.y)부터 울타리 위까지, 폭 대부분.
        // 울타리 어디를 봐도 골라지게 (PlayerInteractor 조준 고르기)
        so.FindProperty("measureAimFromShape").boolValue = false;
        so.FindProperty("aimBottom").floatValue = -localPosition.y;
        so.FindProperty("aimTop").floatValue = 1.6f - localPosition.y;
        so.FindProperty("aimRadius").floatValue = 1.1f;
        so.ApplyModifiedPropertiesWithoutUndo();
        return fence;
    }

    private static void Wire(FenceGimmick fence, GameObject closed, GameObject open)
    {
        EditorAssetUtility.SetReference(fence, "closedParts", closed);
        EditorAssetUtility.SetReference(fence, "openParts", open);
        open.SetActive(false);
    }

    // 기둥 바깥 틈 막이 (늘 켜져 있다). side = -1 왼쪽, +1 오른쪽
    private static void SideStop(Transform root, float postX, float side)
    {
        GameObject stop = new GameObject("GapStop");
        stop.transform.SetParent(root, false);
        BoxCollider box = stop.AddComponent<BoxCollider>();
        box.center = new Vector3(postX + side * (SideStopLength * 0.5f + 0.1f), BlockHeight * 0.5f, 0f);
        box.size = new Vector3(SideStopLength, BlockHeight, 0.35f);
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

    // 큰 매듭 묶음 (사용자가 OK한 시안 art-mock/fix-renders/knot-fence-mock.jpg 그대로, 2026-12-13).
    // 세 가닥 꼰 밧줄로: 기둥과 문 끝 세로 살을 함께 두른 감김 다섯 바퀴 → 감김에서 나온 줄 → 앞쪽의 세잎 매듭 → 해진 두 끝.
    // 예전엔 고리 몇 개 + 울퉁불퉁한 공이라 "뭉친 덩어리"로 보였다 (테스트 지적: "매듭이라는 게 아직 명확해 보이진 않아").
    // 푸는 동안 KnotFence가 이 묶음을 느슨하게 벌리고 비튼다 (그래서 한 그룹·한 메시로 만든다: 그리기 호출 1번).
    // center = 감김 가운데 (울타리 기준 x = 기둥 - KnotInset, y = 1.05). 좌표는 이 묶음 기준, +z = 길 앞쪽(매듭이 보이는 쪽).
    private static Transform BigKnot(Transform parent, Vector3 center, TestMapMaterials m)
    {
        Transform knot = new GameObject("Knot").transform;
        knot.SetParent(parent, false);
        knot.localPosition = center;

        RopeMeshKit rope = new RopeMeshKit();

        // 1) 감김: 타원 나선 다섯 바퀴. 가로 반지름 0.27·앞뒤 0.19 = 밧줄 안쪽 면이 기둥(반지름 0.11)·세로 살 겉면보다 바깥.
        //    높이 0.74~1.02m: 위 가로대(1.10m부터)와 겹치지 않게 그 아래만 감는다.
        const int turns = 5, stepsPerTurn = 24;
        const float wrapHalfWidth = 0.27f, wrapHalfDepth = 0.19f, wrapBottom = -0.31f, wrapRise = 0.28f;
        List<Vector3> wrap = new List<Vector3>();
        for (int i = 0; i <= turns * stepsPerTurn; i++)
        {
            float t = (float)i / stepsPerTurn * Mathf.PI * 2f;
            float progress = (float)i / (turns * stepsPerTurn);
            wrap.Add(new Vector3(Mathf.Cos(t) * wrapHalfWidth, wrapBottom + progress * wrapRise, -Mathf.Sin(t) * wrapHalfDepth));
        }
        rope.AddTwistedRope(wrap, 0.03f);

        // 2) 세잎 매듭(trefoil knot): 밧줄이 세 번 서로 꿰여 지나가는 매듭 모양. 폭 약 0.34m, 감김 앞(길 쪽)에 둔다.
        //    공식: x = sin t + 2 sin 2t, y = cos t - 2 cos 2t, 깊이 = -sin 3t (앞뒤로 엇갈려 꿰인 곳이 보인다).
        Vector3 knotMiddle = new Vector3(-0.02f, -0.02f, wrapHalfDepth + 0.13f);
        const float knotScale = 0.058f;
        List<Vector3> trefoil = new List<Vector3>();
        for (int i = 0; i <= 240; i++)
        {
            float t = i / 240f * Mathf.PI * 2f;
            float x = Mathf.Sin(t) + 2f * Mathf.Sin(2f * t);
            float y = Mathf.Cos(t) - 2f * Mathf.Cos(2f * t);
            float depth = Mathf.Sin(3f * t);
            trefoil.Add(knotMiddle + new Vector3(x * knotScale, y * knotScale, depth * knotScale * 1.25f));
        }
        rope.AddTwistedRope(trefoil, 0.036f); // 감김보다 조금 굵게: 매듭이 먼저 눈에 들어오게

        // 3) 감김 끝에서 매듭으로 들어가는 줄
        rope.AddTwistedRope(RopeMeshKit.Smooth(new List<Vector3>
        {
            wrap[wrap.Count - 1],
            new Vector3(-0.06f, 0f, wrapHalfDepth + 0.06f),
            trefoil[30],
        }, 6), 0.03f);

        // 4) 매듭에서 늘어진 두 끝 + 해진 끝 가닥 (끝이 풀려 흩어진 가는 가닥 다섯 개)
        for (int k = 0; k < 2; k++)
        {
            float side = k == 0 ? -0.07f : 0.06f;
            float length = k == 0 ? 0.55f : 0.42f;
            Vector3 start = trefoil[k == 0 ? 120 : 200];
            List<Vector3> tail = RopeMeshKit.Smooth(new List<Vector3>
            {
                start,
                start + new Vector3(side * 0.6f, -0.12f, 0.05f),
                start + new Vector3(side, -length * 0.6f, 0.07f),
                start + new Vector3(side * 1.2f, -length, 0.05f),
            }, 8);
            rope.AddTwistedRope(tail, 0.03f);
            Vector3 end = tail[tail.Count - 1];
            for (int f = 0; f < 5; f++)
            {
                float a = f / 5f * Mathf.PI * 2f;
                rope.AddTube(new List<Vector3>
                {
                    end,
                    end + new Vector3(Mathf.Cos(a) * 0.025f, -0.07f - (f % 2) * 0.02f, Mathf.Sin(a) * 0.02f),
                }, 0.007f, 5);
            }
        }

        Mesh mesh = RegionMeshKit.SaveMesh(rope.Build("Rope_BigKnot"));
        NatureDecorator.CreateMeshObject("KnotRope", knot, mesh, m.rope, Vector3.zero, Quaternion.identity, Vector3.one, local: true);
        return knot;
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
