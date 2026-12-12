// =============================================================================
// RuinsPuzzleBuilder.cs  (에디터 전용)
// 역할: 숲속 유적(F)의 퍼즐 두 개를 만든다.
//   1) 입구 발판 문: 신전 계단 꼭대기를 돌문이 막고 있다. 계단 양옆 아래의 발판 두 개를 "동시에" 밟아야 열린다.
//      두 발판은 9m 떨어져 있어 혼자서는 둘 다 못 밟는다. 혼자 할 때는 근처의 네모난 돌을 밀어 한쪽에 올려 둔다.
//   2) 가면 무늬 사당: 구덩이 사당 앞 돌 다이얼 3개를 신전 위 석판에 새겨진 무늬대로 돌리면 사당 돌문이 열리고,
//      안의 우상 조각(보물)을 꺼낼 수 있다. 석판과 사당이 20m쯤 떨어져 있어서 한 사람이 읽어 주고 한 사람이 돌리면 빠르다.
//      환각에 걸린 사람의 석판은 무늬 2개가 다르게 보인다 (MaskDialPuzzle).
// 붙이는 곳: 어디에도 붙이지 않는다. RuinsRegionBuilder가 신전과 사당을 만든 뒤 부른다.
//
// 움직이는 것(문 돌판, 발판 윗돌, 다이얼, 미는 돌)은 정적(Static) 표시를 지운다. 정적 묶음에 들어가면 움직이지 않는다.
// =============================================================================
using UnityEditor;
using UnityEngine;

public static class RuinsPuzzleBuilder
{
    // 다이얼 3개의 사당 기준 x 위치. 보는 사람(사당을 마주 봄 = 사당의 -z 방향)의 왼쪽이 사당의 +x라서 0번이 +x다.
    private static readonly float[] DialLocalX = { 0.9f, 0f, -0.9f };

    private const float SymbolDepth = 0.025f; // 새긴 무늬가 돌 면에서 튀어나온 두께

    private static TestMapMaterials m;
    private static Material paint;

    /// <summary>퍼즐 두 개를 만든다. 사당 문 돌판과 다이얼 판도 여기서 만든다.</summary>
    public static void Build(Transform temple, Transform shrine, TestMapMaterials materials)
    {
        m = materials;
        // 무늬 물감: 바랜 황토색 (채도 낮게). 어두운 숲 그늘에서도 읽히게 아주 약하게만 스스로 빛난다.
        paint = RegionMeshKit.GlowMaterial("M_Ruins_SymbolPaint", "#B8784A", 0.12f);

        Transform puzzles = new GameObject("Puzzles").transform;
        puzzles.SetParent(temple, false);
        BuildEntrancePlateDoor(puzzles);
        BuildMaskDialShrine(puzzles, shrine);
    }

    // ------------------------------------------------------------------ 1) 입구 발판 문

    private static void BuildEntrancePlateDoor(Transform puzzles)
    {
        float top = RuinsRegionBuilder.PlatformTop;
        Transform gate = new GameObject("EntranceGate").transform;
        gate.SetParent(puzzles, false);

        // 단 가장자리 담: 단은 둘레 땅보다 0.8m쯤만 높아서 그냥 뛰어오를 수 있다. 문으로만 들어가게 담을 두른다.
        EnclosePlatform(gate);

        // 문틀: 계단 꼭대기 양옆 넓은 기둥 + 위 들보. 기둥은 단 안으로 0.3m 박힌다.
        // 기둥 폭을 넓게(2.4m) 해서 계단 옆 난간돌 위에서 뛰어 문 옆으로 넘어가지 못하게 한다.
        for (int s = -1; s <= 1; s += 2)
        {
            float inner = s * 2.6f, outer = s * 5.0f;
            RegionMeshKit.Block("GatePost", gate, RuinsRegionBuilder.W(Mathf.Min(inner, outer), top - 0.3f, 7.0f),
                RuinsRegionBuilder.W(Mathf.Max(inner, outer), top + 3.7f, 8.0f), m.cliffRock);
        }
        RegionMeshKit.Block("GateLintel", gate, RuinsRegionBuilder.W(-5.1f, top + 3.7f, 6.9f), RuinsRegionBuilder.W(5.1f, top + 4.4f, 8.1f), m.boulder);

        // 문 돌판: 다 열리면 단 속으로 3.7m 내려간다
        GameObject slab = RegionMeshKit.Block("GateSlab", gate, RuinsRegionBuilder.W(-2.6f, top - 0.05f, 7.25f), RuinsRegionBuilder.W(2.6f, top + 3.7f, 7.7f), m.boulder);
        SlidingStoneDoor door = MakeMovingDoor(slab, 3.8f);
        // 돌판 가운데의 가면 문양 (이 문이 퍼즐이라는 표시). 앞(계단 쪽 -z)을 본다.
        Transform emblem = CreateFace("Emblem", slab.transform, RuinsRegionBuilder.W(0f, top + 2.3f, 7.24f), 180f);
        CreateMaskEmblem(emblem, 0.9f);

        // 발판 두 개: 계단 양옆 아래 땅. 두 발판 사이 9m → 한 사람이 둘 다 밟을 수 없다.
        PressurePlate left = CreatePlate(puzzles, "PressurePlate_Left", RuinsRegionBuilder.Ground(-5.6f, 1.2f));
        PressurePlate right = CreatePlate(puzzles, "PressurePlate_Right", RuinsRegionBuilder.Ground(5.6f, 1.2f));

        // 혼자 할 때 쓰는 미는 돌: 왼쪽 발판에서 2.5m. 네모나고 가면 문양이 있어서 "쓰는 물건"으로 보인다.
        CreatePushStone(puzzles, RuinsRegionBuilder.Ground(-7.8f, -0.4f));

        GameObject lockObject = new GameObject("EntranceLock");
        lockObject.transform.SetParent(puzzles, false);
        lockObject.transform.position = RuinsRegionBuilder.W(0f, top, 7f);
        PressurePlateDoorLock doorLock = lockObject.AddComponent<PressurePlateDoorLock>();
        EditorAssetUtility.SetReferenceArray(doorLock, "plates", new[] { left, right });
        EditorAssetUtility.SetReference(doorLock, "door", door);
    }

    // 단(과 뒤뜰) 둘레의 낮은 돌담. 바깥 땅에서 2m 넘게 높아 뛰어 넘을 수 없다.
    // 무너진 담처럼 조각마다 높이를 조금씩 다르게 하고, 위에는 보이지 않는 벽을 더 세워 담 위로 올라타지 못하게 한다.
    private static void EnclosePlatform(Transform parent)
    {
        float top = RuinsRegionBuilder.PlatformTop;
        // (x0, z0, x1, z1): 담이 지나가는 직선 구간 (지역 기준). 앞 가운데(x -5~5)는 문틀이 막는다.
        Vector4[] runs =
        {
            new Vector4(-7.3f, 7.0f, -7.3f, 27.0f),  // 서쪽
            new Vector4(7.3f, 7.0f, 7.3f, 27.0f),    // 동쪽
            new Vector4(-7.3f, 7.0f, -5.0f, 7.0f),   // 앞 왼쪽
            new Vector4(5.0f, 7.0f, 7.3f, 7.0f),     // 앞 오른쪽
            new Vector4(-4.8f, 27.6f, -4.8f, 33.3f), // 뒤뜰 서쪽
            new Vector4(4.8f, 27.6f, 4.8f, 33.3f),   // 뒤뜰 동쪽
            new Vector4(-4.8f, 33.3f, 4.8f, 33.3f),  // 뒤뜰 뒤
        };
        float[] pieceHeights = { 1.7f, 1.5f, 1.9f, 1.6f, 1.8f }; // 무너진 담: 조각마다 높이가 다르다
        int piece = 0;
        for (int r = 0; r < runs.Length; r++)
        {
            Vector2 a = new Vector2(runs[r].x, runs[r].y);
            Vector2 b = new Vector2(runs[r].z, runs[r].w);
            float length = Vector2.Distance(a, b);
            int count = Mathf.Max(1, Mathf.RoundToInt(length / 2f));
            for (int k = 0; k < count; k++)
            {
                Vector2 p0 = Vector2.Lerp(a, b, k / (float)count);
                Vector2 p1 = Vector2.Lerp(a, b, (k + 1) / (float)count);
                float h = pieceHeights[piece++ % pieceHeights.Length];
                Vector2 min = Vector2.Min(p0, p1) - new Vector2(0.25f, 0.25f);
                Vector2 max = Vector2.Max(p0, p1) + new Vector2(0.25f, 0.25f);
                RegionMeshKit.Block("Parapet", parent, RuinsRegionBuilder.W(min.x, top - 1.2f, min.y), RuinsRegionBuilder.W(max.x, top + h, max.y), m.cliffRock);
            }
            Vector2 mid = (a + b) * 0.5f;
            Vector2 extent = new Vector2(Mathf.Abs(b.x - a.x) + 0.5f, Mathf.Abs(b.y - a.y) + 0.5f);
            RegionMeshKit.InvisibleWall(parent, RuinsRegionBuilder.W(mid.x, top + 3.0f, mid.y), new Vector3(extent.x, 2.6f, extent.y));
        }
    }

    // 발판: 땅에 박힌 테두리 돌 + 눌리는 윗돌 + 밟는 범위(Trigger). 윗돌 위면은 땅보다 8cm 높다 (걸어 올라가는 턱 없이).
    private static PressurePlate CreatePlate(Transform parent, string name, Vector3 groundPoint)
    {
        GameObject plate = new GameObject(name);
        plate.transform.SetParent(parent, false);
        plate.transform.position = groundPoint;

        // 테두리 (4조각, 땅속 0.3m부터)
        Vector3[] rimCenters = { new Vector3(0f, -0.1f, 0.72f), new Vector3(0f, -0.1f, -0.72f), new Vector3(0.72f, -0.1f, 0f), new Vector3(-0.72f, -0.1f, 0f) };
        Vector3[] rimSizes = { new Vector3(1.6f, 0.4f, 0.16f), new Vector3(1.6f, 0.4f, 0.16f), new Vector3(0.16f, 0.4f, 1.3f), new Vector3(0.16f, 0.4f, 1.3f) };
        for (int i = 0; i < rimCenters.Length; i++)
        {
            RegionMeshKit.Place("Rim", plate.transform, RegionMeshKit.Box(rimSizes[i]), m.cliffRock, groundPoint + rimCenters[i], Quaternion.identity, RegionMeshKit.ColliderKind.None);
        }

        // 눌리는 윗돌 (충돌체 없음: 사람은 아래 땅을 밟고 서고, 돌은 눈으로만 내려간다)
        GameObject top = RegionMeshKit.Place("Top", plate.transform, RegionMeshKit.Box(new Vector3(1.28f, 0.4f, 1.28f)), m.boulder,
            groundPoint + new Vector3(0f, -0.12f, 0f), Quaternion.identity, RegionMeshKit.ColliderKind.None);
        ClearStatic(top);
        Transform face = CreateFace("Mark", top.transform, groundPoint + new Vector3(0f, 0.081f, 0f), 0f);
        face.rotation = Quaternion.Euler(-90f, 0f, 0f); // 위를 보게 눕힌다
        CreateMaskEmblem(face, 0.6f);

        BoxCollider trigger = plate.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.6f, 0f);
        trigger.size = new Vector3(1.3f, 1.2f, 1.3f);
        plate.layer = 2; // Ignore Raycast: 카메라 벽 검사·상호작용 검사에 걸리지 않게

        PressurePlate pressurePlate = plate.AddComponent<PressurePlate>();
        EditorAssetUtility.SetReference(pressurePlate, "top", top.transform);
        return pressurePlate;
    }

    private static void CreatePushStone(Transform parent, Vector3 groundPoint)
    {
        const float size = 0.9f;
        GameObject stone = RegionMeshKit.Place("PushStone", parent, RegionMeshKit.Box(new Vector3(size, size, size)), m.boulder,
            groundPoint + Vector3.up * (size * 0.5f + 0.02f), Quaternion.Euler(0f, 12f, 0f), RegionMeshKit.ColliderKind.Box);
        ClearStatic(stone);
        // 네 옆면에 가면 문양: 어느 쪽에서 봐도 발판의 문양과 같은 돌인 걸 알 수 있다
        for (int k = 0; k < 4; k++)
        {
            Quaternion side = Quaternion.Euler(0f, 12f + k * 90f, 0f);
            Transform face = CreateFace("Mark", stone.transform, stone.transform.position + side * new Vector3(0f, 0f, size * 0.5f + 0.001f), 0f);
            face.rotation = side;
            CreateMaskEmblem(face, 0.5f);
        }

        Rigidbody body = stone.AddComponent<Rigidbody>();
        body.mass = 150f;
        // 넘어지거나 굴러가지 않게 기울기 회전은 막는다 (밀면 미끄러지기만 한다)
        body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; // 얇은 발판 테두리를 뚫고 지나가지 않게
        stone.AddComponent<PuzzleWeight>();
    }

    // ------------------------------------------------------------------ 2) 가면 무늬 사당

    private static void BuildMaskDialShrine(Transform puzzles, Transform shrine)
    {
        // 사당 앞벽 (문 자리를 남기고) + 무너진 오른쪽 벽 끝을 막는 조각. 사당 기준 좌표, 앞이 +z.
        PlaceLocal(shrine, "ShrineFrontLeft", new Vector3(-1.15f, 0.9f, 1.45f), new Vector3(0.9f, 2.6f, 0.4f), m.cliffRock);
        PlaceLocal(shrine, "ShrineFrontRight", new Vector3(1.15f, 0.6f, 1.45f), new Vector3(0.9f, 2.0f, 0.4f), m.cliffRock);
        PlaceLocal(shrine, "ShrineRightEnd", new Vector3(1.45f, 0.6f, 1.05f), new Vector3(0.4f, 2.0f, 0.6f), m.cliffRock);
        PlaceLocal(shrine, "ShrineDoorLintel", new Vector3(0f, 2.15f, 1.45f), new Vector3(1.5f, 0.5f, 0.44f), m.boulder);

        // 사당 돌문 (문 폭 1.4m, 높이 1.9m). 다 열리면 땅속으로 2.1m.
        GameObject slab = PlaceLocal(shrine, "ShrineDoorSlab", new Vector3(0f, 0.95f, 1.45f), new Vector3(1.4f, 1.9f, 0.24f), m.boulder);
        SlidingStoneDoor door = MakeMovingDoor(slab, 2.1f);
        Transform emblem = CreateFace("Emblem", slab.transform, shrine.TransformPoint(new Vector3(0f, 1.25f, 1.575f)), 0f);
        emblem.rotation = shrine.rotation;
        CreateMaskEmblem(emblem, 0.55f);

        // 다이얼 받침돌: 사당 앞 1.1m. 구덩이 비탈이라 받침 밑을 그 자리 땅 높이에 맞춘다.
        Vector3 panelGround = shrine.TransformPoint(new Vector3(0f, 0f, 2.55f));
        float baseY = RuinsRegionBuilder.GroundHeight(panelGround.x, panelGround.z) - shrine.position.y;
        PlaceLocal(shrine, "DialPanel", new Vector3(0f, baseY + 0.35f, 2.55f), new Vector3(2.7f, 1.6f, 0.45f), m.cliffRock);

        GameObject puzzleObject = new GameObject("MaskDialPuzzle");
        puzzleObject.transform.SetParent(puzzles, false);
        puzzleObject.transform.position = panelGround;
        MaskDialPuzzle puzzle = puzzleObject.AddComponent<MaskDialPuzzle>();

        MaskDial[] dials = new MaskDial[DialLocalX.Length];
        Mesh disc = RegionMeshKit.Cylinder(0.3f, 0.3f, 0.1f, 24);
        Mesh notch = RegionMeshKit.Box(new Vector3(0.08f, 0.1f, 0.05f));
        for (int i = 0; i < DialLocalX.Length; i++)
        {
            // 받침 앞면(z 2.775)에 붙은 원판. 원판 기준점이 밑면이라 앞쪽(+z)으로 0.1m 나온다.
            Transform mount = new GameObject("DialMount_" + i).transform;
            mount.SetParent(shrine, false);
            mount.localPosition = new Vector3(DialLocalX[i], baseY + 0.8f, 2.78f);

            GameObject dialObject = new GameObject("MaskDial_" + i);
            dialObject.transform.SetParent(mount, false);
            GameObject discObject = RegionMeshKit.Place("Disc", dialObject.transform, disc, m.boulder,
                dialObject.transform.position, dialObject.transform.rotation * Quaternion.Euler(90f, 0f, 0f), RegionMeshKit.ColliderKind.None);
            ClearStatic(discObject);

            // 무늬 4개: 무늬 n은 원판 위 "위에서 n*90도" 자리. MaskDial이 원판을 symbol*90도 돌리면 무늬 symbol이 맨 위에 온다.
            for (int n = 0; n < MaskDialRules.SymbolCount; n++)
            {
                Transform face = new GameObject("Symbol_" + n).transform;
                face.SetParent(dialObject.transform, false);
                face.localPosition = Quaternion.Euler(0f, 0f, -n * 90f) * new Vector3(0f, 0.19f, 0.1f);
                face.localRotation = Quaternion.Euler(0f, 0f, -n * 90f);
                CreateSymbol(face, n, 0.13f);
            }

            // 홈 표시: 원판 위에 박힌 작은 황토색 쐐기. 이 아래 무늬가 "고른 무늬"다.
            GameObject notchObject = RegionMeshKit.Place("Notch", mount, notch, paint, mount.TransformPoint(new Vector3(0f, 0.37f, 0.02f)), mount.rotation, RegionMeshKit.ColliderKind.None, false);
            ClearStatic(notchObject);

            Transform standPoint = new GameObject("StandPoint").transform;
            standPoint.SetParent(mount, false);
            standPoint.localPosition = new Vector3(0f, -0.8f, 0.85f);

            MaskDial dial = dialObject.AddComponent<MaskDial>();
            SetInt(dial, "slotIndex", i);
            EditorAssetUtility.SetReference(dial, "puzzle", puzzle);
            EditorAssetUtility.SetReference(dial, "standPoint", standPoint);
            SetFloat(dial, "interactRange", 1.3f); // 다이얼 사이가 0.9m라서 조금 좁게 (옆 다이얼과 헷갈리지 않게)
            dials[i] = dial;
        }

        PuzzleHintTablet tablet = BuildHintTablet(puzzles);
        EditorAssetUtility.SetReferenceArray(puzzle, "dials", dials);
        EditorAssetUtility.SetReference(puzzle, "localTablet", tablet);
        EditorAssetUtility.SetReference(puzzle, "door", door);
        // hallucination(환각 서버 역할)은 씬을 만드는 쪽이 환각 시스템을 만든 뒤 연결한다 (RegionTestSceneBuilder)
    }

    // 힌트 석판: 신전 단 위, 뒷벽 왼쪽 앞. 계단을 올라온 사람 쪽(-z)을 본다.
    private static PuzzleHintTablet BuildHintTablet(Transform puzzles)
    {
        float top = RuinsRegionBuilder.PlatformTop;
        GameObject stela = RegionMeshKit.Block("HintTablet", puzzles, RuinsRegionBuilder.W(-4.0f, top - 0.2f, 25.4f), RuinsRegionBuilder.W(-2.4f, top + 2.1f, 25.8f), m.cliffRock);
        RegionMeshKit.Block("HintTabletFoot", puzzles, RuinsRegionBuilder.W(-4.3f, top - 0.05f, 25.2f), RuinsRegionBuilder.W(-2.1f, top + 0.25f, 26.0f), m.boulder);

        // 앞면(-z)에 세 칸. 보는 사람 왼쪽(-x)이 0번 칸.
        Transform face = CreateFace("Face", stela.transform, RuinsRegionBuilder.W(-3.2f, top + 1.35f, 25.399f), 180f);
        GameObject[] symbols = new GameObject[MaskDialRules.SlotCount * MaskDialRules.SymbolCount];
        for (int slot = 0; slot < MaskDialRules.SlotCount; slot++)
        {
            for (int n = 0; n < MaskDialRules.SymbolCount; n++)
            {
                Transform symbol = new GameObject("Slot" + slot + "_Symbol" + n).transform;
                symbol.SetParent(face, false);
                // 얼굴이 180도 돌아 있어서 얼굴 기준 +x = 월드 -x = 석판을 마주 본 사람의 왼쪽. 그래서 0번 칸이 +x다.
                symbol.localPosition = new Vector3((1 - slot) * 0.5f, 0f, 0f);
                CreateSymbol(symbol, n, 0.32f);
                symbol.gameObject.SetActive(false); // 서버 역할이 보낼 무늬만 켠다
                symbols[slot * MaskDialRules.SymbolCount + n] = symbol.gameObject;
            }
        }
        // 칸 테두리 홈 (세 칸을 나누는 세로 줄 2개)
        for (int k = 0; k < 2; k++)
        {
            GameObject divider = RegionMeshKit.Place("Divider", face, RegionMeshKit.Box(new Vector3(0.03f, 0.5f, SymbolDepth)), paint,
                face.TransformPoint(new Vector3(-0.25f + k * 0.5f, 0f, SymbolDepth * 0.5f)), face.rotation, RegionMeshKit.ColliderKind.None, false);
            ClearStatic(divider);
        }

        PuzzleHintTablet tablet = stela.AddComponent<PuzzleHintTablet>();
        EditorAssetUtility.SetReferenceArray(tablet, "symbolObjects", symbols);
        return tablet;
    }

    // ------------------------------------------------------------------ 무늬 모양

    /// <summary>
    /// 무늬 하나를 face 앞면(+z)에 새긴다. size = 무늬 한 변 크기(미터).
    /// 0 해(동그라미), 1 두 줄, 2 십자, 3 세 점. 모양이 확실히 달라서 말로 설명하기 쉽다 ("동그라미, 십자, 점 세 개").
    /// </summary>
    private static void CreateSymbol(Transform face, int symbol, float size)
    {
        switch (symbol)
        {
            case 0:
                AddDisc(face, Vector2.zero, size * 0.42f);
                break;
            case 1:
                AddBar(face, new Vector2(0f, size * 0.2f), new Vector2(size * 0.9f, size * 0.16f));
                AddBar(face, new Vector2(0f, -size * 0.2f), new Vector2(size * 0.9f, size * 0.16f));
                break;
            case 2:
                AddBar(face, Vector2.zero, new Vector2(size * 0.9f, size * 0.16f));
                AddBar(face, Vector2.zero, new Vector2(size * 0.16f, size * 0.9f));
                break;
            default:
                AddDisc(face, new Vector2(0f, size * 0.25f), size * 0.15f);
                AddDisc(face, new Vector2(-size * 0.24f, -size * 0.18f), size * 0.15f);
                AddDisc(face, new Vector2(size * 0.24f, -size * 0.18f), size * 0.15f);
                break;
        }
    }

    // 문과 발판에 새기는 가면 문양: 갸름한 테두리 + 두 눈 구멍 자리 (입 모양은 넣지 않는다, CLAUDE.md 11번)
    private static void CreateMaskEmblem(Transform face, float size)
    {
        AddBar(face, new Vector2(-size * 0.4f, 0f), new Vector2(size * 0.06f, size * 0.8f));
        AddBar(face, new Vector2(size * 0.4f, 0f), new Vector2(size * 0.06f, size * 0.8f));
        AddBar(face, new Vector2(0f, size * 0.4f), new Vector2(size * 0.86f, size * 0.06f));
        AddDisc(face, new Vector2(-size * 0.17f, size * 0.1f), size * 0.09f);
        AddDisc(face, new Vector2(size * 0.17f, size * 0.1f), size * 0.09f);
        AddBar(face, new Vector2(0f, -size * 0.3f), new Vector2(size * 0.06f, size * 0.22f)); // 콧대 (아래로 길게 = 뾰족한 턱 느낌)
    }

    private static void AddBar(Transform face, Vector2 center, Vector2 size)
    {
        GameObject bar = RegionMeshKit.Place("Bar", face, RegionMeshKit.Box(new Vector3(size.x, size.y, SymbolDepth)), paint,
            face.TransformPoint(new Vector3(center.x, center.y, SymbolDepth * 0.5f)), face.rotation, RegionMeshKit.ColliderKind.None, false);
        ClearStatic(bar);
    }

    private static void AddDisc(Transform face, Vector2 center, float radius)
    {
        // 원기둥은 위(+y)로 서 있으므로 x축으로 90도 눕혀 앞(+z)으로 나오게 한다
        GameObject disc = RegionMeshKit.Place("Dot", face, RegionMeshKit.Cylinder(radius, radius, SymbolDepth, 16), paint,
            face.TransformPoint(new Vector3(center.x, center.y, 0f)), face.rotation * Quaternion.Euler(90f, 0f, 0f), RegionMeshKit.ColliderKind.None, false);
        ClearStatic(disc);
    }

    // ------------------------------------------------------------------ 도움 함수

    // 무늬를 붙일 빈 "면" 오브젝트. yaw 0이면 +z를 본다.
    private static Transform CreateFace(string name, Transform parent, Vector3 position, float yaw)
    {
        Transform face = new GameObject(name).transform;
        face.SetParent(parent, true);
        face.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        return face;
    }

    private static SlidingStoneDoor MakeMovingDoor(GameObject slab, float sinkDepth)
    {
        ClearStatic(slab);
        SlidingStoneDoor door = slab.AddComponent<SlidingStoneDoor>();
        SetFloat(door, "sinkDepth", sinkDepth);
        return door;
    }

    private static GameObject PlaceLocal(Transform parent, string name, Vector3 localCenter, Vector3 size, Material material)
    {
        return RegionMeshKit.Place(name, parent, RegionMeshKit.Box(size), material,
            parent.TransformPoint(localCenter), parent.rotation, RegionMeshKit.ColliderKind.Box);
    }

    // 움직이는 물체는 정적 표시를 지운다 (정적 묶음 그리기·가림 계산에 들어가면 움직일 수 없다)
    private static void ClearStatic(GameObject go)
    {
        GameObjectUtility.SetStaticEditorFlags(go, 0);
    }

    private static void SetInt(Object component, string field, int value)
    {
        SerializedObject so = new SerializedObject(component);
        so.FindProperty(field).intValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetFloat(Object component, string field, float value)
    {
        SerializedObject so = new SerializedObject(component);
        so.FindProperty(field).floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
