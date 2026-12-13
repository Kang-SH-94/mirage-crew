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

public static partial class RuinsPuzzleBuilder
{
    // 다이얼 3개의 사당 기준 x 위치. 보는 사람(사당을 마주 봄 = 사당의 -z 방향)의 왼쪽이 사당의 +x라서 0번이 +x다.
    private static readonly float[] DialLocalX = { 0.9f, 0f, -0.9f };

    // 단지 지하 사당용 치수 (끝 값이 없으면 옛 구덩이 사당 값). 단지 지하는 천장이 낮아 벽을 2.5m로 한다.
    private static float? shrineFloorOverride;
    private static float shrineWallHeightOverride, shrineDoorHeightOverride;

    private const float SymbolDepth = 0.025f; // 새긴 무늬가 돌 면에서 튀어나온 두께

    private static TestMapMaterials m;
    private static Material paint;

    // 땅 높이를 재는 함수. 기본은 지역 땅 공식, 확대 유적 단지 안에서는 방 바닥(평평한 돌판) 높이로 바꾼다
    // (단지 방 바닥은 지역 땅 공식과 상관없이 평평해서, 공식을 쓰면 판이 엉뚱하게 기운다). RuinsPuzzleBuilder.Compound.cs가 바꾼다.
    private static System.Func<float, float, float> groundHeightFunction = RuinsRegionBuilder.GroundHeight;
    private static float GroundAt(float x, float z) { return groundHeightFunction(x, z); }

    // 만드는 동안 모아 두었다가 마지막에 RuinsPuzzleSync(여럿이 할 때 맞추기)에 연결한다
    private static SlidingStoneDoor gateDoor;
    private static SlidingStoneDoor shrineDoor;
    private static PuzzleWeight pushStone;
    private static PressurePlateDoorLock gateLock;
    private static MaskDialPuzzle dialPuzzle;
    private static MaskDial[] dialList;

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
        ConnectSync(puzzles);
    }

    // 여럿이 할 때 문·다이얼·미는 돌을 모든 PC에서 똑같이 보이게 맞추는 RuinsPuzzleSync를 붙이고 연결한다.
    // (정답 판정과 힌트는 방장 PC만 한다. 자세한 설명은 RuinsPuzzleSync.cs 맨 위)
    private static void ConnectSync(Transform puzzles)
    {
        RuinsPuzzleSync sync = puzzles.gameObject.AddComponent<RuinsPuzzleSync>();
        // 문 번호는 RuinsPuzzleSync.GateDoorId(0), ShrineDoorId(1)와 순서가 같아야 한다
        EditorAssetUtility.SetReferenceArray(sync, "doors", new[] { gateDoor, shrineDoor });
        EditorAssetUtility.SetReference(sync, "dialPuzzle", dialPuzzle);
        EditorAssetUtility.SetReferenceArray(sync, "weights", new[] { pushStone });
        EditorAssetUtility.SetReference(gateLock, "sync", sync);
        EditorAssetUtility.SetReference(dialPuzzle, "sync", sync);
        for (int i = 0; i < dialList.Length; i++)
        {
            EditorAssetUtility.SetReference(dialList[i], "sync", sync);
        }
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
        gateDoor = door;
        // 돌판 가운데의 가면 문양 (이 문이 퍼즐이라는 표시). 앞(계단 쪽 -z)을 본다.
        Transform emblem = CreateFace("Emblem", slab.transform, RuinsRegionBuilder.W(0f, top + 2.3f, 7.24f), 180f);
        CreateMaskEmblem(emblem, 0.9f);

        // 발판 두 개: 계단 양옆 아래 땅. 두 발판 사이 9m → 한 사람이 둘 다 밟을 수 없다.
        PressurePlate left = CreatePlate(puzzles, "PressurePlate_Left", RuinsRegionBuilder.Ground(-5.6f, 1.2f));
        PressurePlate right = CreatePlate(puzzles, "PressurePlate_Right", RuinsRegionBuilder.Ground(5.6f, 1.2f));

        // 혼자 할 때 쓰는 미는 돌: 왼쪽 발판에서 2.5m. 네모나고 가면 문양이 있어서 "쓰는 물건"으로 보인다.
        pushStone = CreatePushStone(puzzles, RuinsRegionBuilder.Ground(-7.8f, -0.4f), RuinsRegionBuilder.Ground(-5.6f, 1.2f));

        GameObject lockObject = new GameObject("EntranceLock");
        lockObject.transform.SetParent(puzzles, false);
        lockObject.transform.position = RuinsRegionBuilder.W(0f, top, 7f);
        PressurePlateDoorLock doorLock = lockObject.AddComponent<PressurePlateDoorLock>();
        EditorAssetUtility.SetReferenceArray(doorLock, "plates", new[] { left, right });
        EditorAssetUtility.SetReference(doorLock, "door", door);
        gateLock = doorLock;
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

    // 발판: 땅에 박힌 테두리 돌 + 눌리는 윗돌 + 밟는 범위(Trigger).
    // 윗돌 위면은 땅보다 3cm, 테두리는 5cm만 높다: 사람 발과 미는 돌이 발판 속에 잠겨 보이지 않게 (발판 윗돌은 충돌체가 없어
    // 사람은 땅을 밟고 선다. 예전 8cm는 발이 돌 속에 묻혀 보였다).
    // 계단 옆 땅이 약 11도 기울어 있어서, 다 만든 뒤 발판 전체를 비탈에 맞춰 눕힌다 (평평하게 두면 아래쪽 모서리가 20cm 떴다).
    private static PressurePlate CreatePlate(Transform parent, string name, Vector3 groundPoint)
    {
        GameObject plate = new GameObject(name);
        plate.transform.SetParent(parent, false);
        plate.transform.position = groundPoint;

        // 테두리 (4조각, 땅속 0.3m부터)
        Vector3[] rimCenters = { new Vector3(0f, -0.15f, 0.72f), new Vector3(0f, -0.15f, -0.72f), new Vector3(0.72f, -0.15f, 0f), new Vector3(-0.72f, -0.15f, 0f) };
        Vector3[] rimSizes = { new Vector3(1.6f, 0.4f, 0.16f), new Vector3(1.6f, 0.4f, 0.16f), new Vector3(0.16f, 0.4f, 1.3f), new Vector3(0.16f, 0.4f, 1.3f) };
        for (int i = 0; i < rimCenters.Length; i++)
        {
            RegionMeshKit.Place("Rim", plate.transform, RegionMeshKit.Box(rimSizes[i]), m.cliffRock, groundPoint + rimCenters[i], Quaternion.identity, RegionMeshKit.ColliderKind.None);
        }

        // 눌리는 윗돌 (충돌체 없음: 사람은 아래 땅을 밟고 서고, 돌은 눈으로만 내려간다)
        GameObject top = RegionMeshKit.Place("Top", plate.transform, RegionMeshKit.Box(new Vector3(1.28f, 0.4f, 1.28f)), m.boulder,
            groundPoint + new Vector3(0f, -0.17f, 0f), Quaternion.identity, RegionMeshKit.ColliderKind.None);
        ClearStatic(top);
        Transform face = CreateFace("Mark", top.transform, groundPoint + new Vector3(0f, 0.031f, 0f), 0f);
        face.rotation = Quaternion.Euler(-90f, 0f, 0f); // 위를 보게 눕힌다
        CreateMaskEmblem(face, 0.6f);
        // 닳은 발자국 두 개: 많이 밟힌 돌이라 "올라서는 곳"으로 읽힌다 (글자 안내보다 모양이 먼저, CLAUDE.md 11번).
        // 윗돌의 자식이라 눌릴 때 같이 내려간다. 무늬 양옆에 어깨너비로.
        for (int s = -1; s <= 1; s += 2)
        {
            GameObject foot = RegionMeshKit.Place("WornFootprint", top.transform, OrganicMeshKit.FlatBlob(7 + s), WornMaterial(),
                groundPoint + new Vector3(s * 0.4f, 0.032f, s * 0.05f), Quaternion.Euler(0f, s * 8f, 0f), RegionMeshKit.ColliderKind.None, false);
            foot.transform.localScale = new Vector3(0.11f, 1f, 0.26f); // 발바닥 모양 (좁고 긴 얼룩)
            ClearStatic(foot);
        }

        BoxCollider trigger = plate.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.6f, 0f);
        trigger.size = new Vector3(1.3f, 1.2f, 1.3f);
        plate.layer = 2; // Ignore Raycast: 카메라 벽 검사·상호작용 검사에 걸리지 않게

        PressurePlate pressurePlate = plate.AddComponent<PressurePlate>();
        EditorAssetUtility.SetReference(pressurePlate, "top", top.transform);

        // 비탈에 맞춰 눕힌다 (어느 모서리도 뜨지 않게. 테두리는 땅속 0.35m까지 있어 틈이 안 보인다)
        plate.transform.SetPositionAndRotation(
            new Vector3(groundPoint.x, SlopeGround(groundPoint, 0.8f), groundPoint.z),
            SlopeRotation(groundPoint, 0f, 0.8f));
        return pressurePlate;
    }

    private static PuzzleWeight CreatePushStone(Transform parent, Vector3 groundPoint, Vector3 scrapeTarget)
    {
        const float size = 0.9f;
        // 비탈(약 11도)에 맞춰 눕혀 놓는다. 똑바로 세워 두면 아래쪽 모서리가 18cm 떠 보였다.
        Quaternion slope = SlopeRotation(groundPoint, 12f, size * 0.5f);
        Vector3 bottom = new Vector3(groundPoint.x, SlopeGround(groundPoint, size * 0.5f), groundPoint.z);
        GameObject stone = RegionMeshKit.Place("PushStone", parent, RegionMeshKit.Box(new Vector3(size, size, size)), m.boulder,
            bottom + slope * Vector3.up * (size * 0.5f + 0.01f), slope, RegionMeshKit.ColliderKind.Box);
        ClearStatic(stone);
        // 네 옆면에 가면 문양: 어느 쪽에서 봐도 발판의 문양과 같은 돌인 걸 알 수 있다
        for (int k = 0; k < 4; k++)
        {
            Quaternion side = slope * Quaternion.Euler(0f, k * 90f, 0f);
            Transform face = CreateFace("Mark", stone.transform, stone.transform.position + side * new Vector3(0f, 0f, size * 0.5f + 0.001f), 0f);
            face.rotation = side;
            CreateMaskEmblem(face, 0.5f);
        }

        // 미는 돌이라는 표시 (모양으로 읽히게): 옆면마다 손바닥으로 닳은 자국 두 개 (어깨 높이 아래, 밀기 좋은 자리)
        for (int k = 0; k < 4; k++)
        {
            Quaternion side = slope * Quaternion.Euler(0f, k * 90f, 0f);
            for (int h = -1; h <= 1; h += 2)
            {
                Vector3 local = new Vector3(h * 0.27f, 0.12f, size * 0.5f + 0.003f);
                GameObject palm = RegionMeshKit.Place("HandWear", stone.transform, OrganicMeshKit.FlatBlob(3 + h), WornMaterial(),
                    stone.transform.position + side * local, side * Quaternion.Euler(90f, 0f, 0f), RegionMeshKit.ColliderKind.None, false);
                palm.transform.localScale = new Vector3(0.09f, 1f, 0.12f);
                ClearStatic(palm);
            }
        }
        // 땅에 끌린 자국: 돌 밑에서 왼쪽 발판 쪽으로 두 줄 긁힌 홈 (예전에 누군가 이 돌을 발판까지 밀었다)
        AddDragScrapes(parent, groundPoint, scrapeTarget);

        Rigidbody body = stone.AddComponent<Rigidbody>();
        body.mass = 150f;
        // 기울기 회전을 막지 않는다: 막으면 비탈에서 모서리 하나로 서서 떠 보인다. 대신 무게중심을 낮춰(PuzzleWeight) 넘어지지 않게 한다.
        // (밀 때 바닥 마찰 0.6 × 무게중심 높이가 반 폭 0.45m보다 작아야 넘어지지 않는다 → 0.25m × 0.6 = 0.15m라 안전)
        body.angularDamping = 2f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; // 얇은 발판 테두리를 뚫고 지나가지 않게
        return stone.AddComponent<PuzzleWeight>();
    }

    // 지역 땅 공식(RuinsRegionBuilder.GroundHeight)으로 그 자리 비탈 방향을 구해, yaw만큼 돈 물체를 비탈에 눕히는 회전.
    // 물리 광선 대신 공식을 쓴다: 근처 계단·바위에 광선이 걸려 엉뚱하게 기우는 일이 없다 (땅 메시는 같은 공식의 1m 격자).
    private static Quaternion SlopeRotation(Vector3 center, float yaw, float radius)
    {
        float east = GroundAt(center.x + radius, center.z);
        float west = GroundAt(center.x - radius, center.z);
        float north = GroundAt(center.x, center.z + radius);
        float south = GroundAt(center.x, center.z - radius);
        Vector3 normal = Vector3.Cross(new Vector3(0f, north - south, 2f * radius), new Vector3(2f * radius, east - west, 0f)).normalized;
        return Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, yaw, 0f);
    }

    // 비탈에 눕힌 판을 놓을 높이: 중심 땅과 네 방향 땅의 평균 중 낮은 쪽 (GroundAlign과 같은 방식).
    // 오목한 땅에서는 평균이 낮아 판이 뜨지 않고, 볼록한 땅에서는 중심에 맞춘다.
    private static float SlopeGround(Vector3 center, float radius)
    {
        float middle = GroundAt(center.x, center.z);
        float average = (GroundAt(center.x + radius, center.z) + GroundAt(center.x - radius, center.z)
            + GroundAt(center.x, center.z + radius) + GroundAt(center.x, center.z - radius)) * 0.25f;
        return Mathf.Min(middle, average);
    }

    // ------------------------------------------------------------------ 2) 가면 무늬 사당

    private static void BuildMaskDialShrine(Transform puzzles, Transform shrine)
    {
        // 사당 앞벽 (문 자리를 남기고) + 오른쪽 벽 끝을 막는 조각. 사당 기준 좌표, 앞이 +z.
        // 높이는 사당 바닥(RuinsRegionBuilder.ShrineFloorTop)에 맞춘다: 문 2.5m (2.2m 대원이 지나간다), 벽은 지붕 밑까지.
        float floor = shrineFloorOverride.HasValue ? shrineFloorOverride.Value : RuinsRegionBuilder.ShrineFloorTop;
        float wallTop = floor + (shrineWallHeightOverride > 0f ? shrineWallHeightOverride : RuinsRegionBuilder.ShrineWallTop);
        float doorTop = floor + (shrineDoorHeightOverride > 0f ? shrineDoorHeightOverride : 2.5f);
        float bottom = shrineFloorOverride.HasValue ? floor - 0.45f : -0.45f; // 단지에서는 바닥 0.45m 아래부터 벽을 박는다
        PlaceLocal(shrine, "ShrineFrontLeft", new Vector3(-1.15f, (bottom + wallTop) * 0.5f, 1.45f), new Vector3(0.9f, wallTop - bottom, 0.4f), m.cliffRock);
        PlaceLocal(shrine, "ShrineFrontRight", new Vector3(1.15f, (bottom + wallTop) * 0.5f, 1.45f), new Vector3(0.9f, wallTop - bottom, 0.4f), m.cliffRock);
        PlaceLocal(shrine, "ShrineRightEnd", new Vector3(1.45f, (bottom + wallTop) * 0.5f, 1.05f), new Vector3(0.4f, wallTop - bottom, 0.6f), m.cliffRock);
        PlaceLocal(shrine, "ShrineDoorLintel", new Vector3(0f, (doorTop + wallTop) * 0.5f, 1.45f), new Vector3(1.5f, wallTop - doorTop, 0.44f), m.boulder);

        // 사당 돌문 (문 폭 1.4m, 높이 2.55m: 바닥 5cm 아래부터 들보까지). 다 열리면 바닥 속으로 2.75m.
        float slabBottom = floor - 0.05f;
        GameObject slab = PlaceLocal(shrine, "ShrineDoorSlab", new Vector3(0f, (slabBottom + doorTop) * 0.5f, 1.45f), new Vector3(1.4f, doorTop - slabBottom, 0.24f), m.boulder);
        SlidingStoneDoor door = MakeMovingDoor(slab, 2.75f);
        shrineDoor = door;
        Transform emblem = CreateFace("Emblem", slab.transform, shrine.TransformPoint(new Vector3(0f, floor + 1.6f, 1.575f)), 0f);
        emblem.rotation = shrine.rotation;
        CreateMaskEmblem(emblem, 0.55f);

        // 다이얼 받침돌: 사당 문 앞 1.5m 떨어진 곳 (z 3.35). 받침 뒤와 사당 앞벽 사이 1.5m가 비어 있어 문이 열리면 받침을
        // 돌아 들어갈 수 있다. (예전에는 받침이 문 바로 앞 0.7m에 있어서 몸(폭 1m)이 못 지나가 문이 열려도 못 들어갔다)
        // 구덩이 비탈(약 25~30도)이라 높이를 두 군데에서 잰다:
        //   - 서는 자리 땅: 다이얼 높이의 기준. 다이얼 가운데가 서는 땅보다 1.15m 위 (2.2m 대원의 가슴~배 높이, 손이 편한 곳)
        //   - 받침 밑 땅의 가장 낮은 곳: 받침이 땅속 0.35m까지 묻히게 (어느 쪽에서 봐도 뜬 틈이 없게)
        const float panelZ = 3.35f;
        const float panelHalfDepth = 0.225f;
        const float mountZ = panelZ + panelHalfDepth + 0.005f; // 받침 앞면에 붙는다
        const float standOut = 0.85f;                          // 다이얼 앞 서는 자리 거리
        const float dialAboveStand = 1.15f;
        Vector3 standWorld = shrine.TransformPoint(new Vector3(0f, 0f, mountZ + standOut));
        float standGroundY = GroundAt(standWorld.x, standWorld.z) - shrine.position.y;
        float dialY = standGroundY + dialAboveStand;
        float panelBottom = float.MaxValue;
        for (int sx = -1; sx <= 1; sx++)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 corner = shrine.TransformPoint(new Vector3(sx * 1.35f, 0f, panelZ + sz * panelHalfDepth));
                panelBottom = Mathf.Min(panelBottom, GroundAt(corner.x, corner.z) - shrine.position.y);
            }
        }
        panelBottom -= 0.35f;
        float panelTop = dialY + 0.45f; // 홈 표시(V)가 다이얼 위 0.32m에 새겨진다
        PlaceLocal(shrine, "DialPanel", new Vector3(0f, (panelBottom + panelTop) * 0.5f, panelZ), new Vector3(2.7f, panelTop - panelBottom, panelHalfDepth * 2f), m.cliffRock);
        Vector3 panelGround = shrine.TransformPoint(new Vector3(0f, 0f, panelZ));

        GameObject puzzleObject = new GameObject("MaskDialPuzzle");
        puzzleObject.transform.SetParent(puzzles, false);
        puzzleObject.transform.position = panelGround;
        MaskDialPuzzle puzzle = puzzleObject.AddComponent<MaskDialPuzzle>();

        MaskDial[] dials = new MaskDial[DialLocalX.Length];
        Mesh disc = RegionMeshKit.Cylinder(0.3f, 0.3f, 0.1f, 24);
        Mesh notch = RegionMeshKit.Box(new Vector3(0.035f, 0.07f, 0.05f));
        for (int i = 0; i < DialLocalX.Length; i++)
        {
            // 받침 앞면에 붙은 원판. 원판 기준점이 밑면이라 앞쪽(+z)으로 0.1m 나온다.
            Transform mount = new GameObject("DialMount_" + i).transform;
            mount.SetParent(shrine, false);
            mount.localPosition = new Vector3(DialLocalX[i], dialY, mountZ);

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

            // 손잡이: 원판 가운데 튀어나온 둥근 꼭지 + 손가락이 걸리는 돌기 4개. "잡고 돌리는 것"으로 읽힌다. 원판과 같이 돈다.
            GameObject knob = RegionMeshKit.Place("GripKnob", dialObject.transform, RegionMeshKit.Cylinder(0.075f, 0.065f, 0.13f, 12), m.boulder,
                dialObject.transform.TransformPoint(new Vector3(0f, 0f, 0.09f)), dialObject.transform.rotation * Quaternion.Euler(90f, 0f, 0f),
                RegionMeshKit.ColliderKind.None, false);
            ClearStatic(knob);
            for (int g = 0; g < 4; g++)
            {
                Quaternion spin = Quaternion.Euler(0f, 0f, g * 90f + 45f);
                GameObject ridge = RegionMeshKit.Place("GripRidge", dialObject.transform, RegionMeshKit.Box(new Vector3(0.03f, 0.05f, 0.1f)), m.boulder,
                    dialObject.transform.TransformPoint(spin * new Vector3(0f, 0.085f, 0.15f)), dialObject.transform.rotation * spin,
                    RegionMeshKit.ColliderKind.None, false);
                ClearStatic(ridge);
            }

            // 홈 표시 (받침 윗면 0.35m 안쪽): 원판 위 받침에 새긴 아래를 가리키는 황토색 화살촉(V). 이 아래 무늬가 "고른 무늬"다.
            for (int v = -1; v <= 1; v += 2)
            {
                GameObject notchObject = RegionMeshKit.Place("Notch", mount, notch, paint,
                    mount.TransformPoint(new Vector3(v * 0.022f, 0.32f, 0.02f)), mount.rotation * Quaternion.Euler(0f, 0f, v * 35f),
                    RegionMeshKit.ColliderKind.None, false);
                ClearStatic(notchObject);
            }
            // 돌리는 방향 화살표: 원판 둘레(반지름 0.36m) 보는 사람 오른쪽에 새긴 휜 화살표 (E를 누르면 이 방향으로 한 칸)
            AddTurnArrow(mount);

            Transform standPoint = new GameObject("StandPoint").transform;
            standPoint.SetParent(mount, false);
            // 서는 자리는 그 다이얼 앞 실제 땅 높이 (예전에는 비탈 아래 받침 밑 높이를 써서 땅속 0.5m였다).
            // 비탈이 옆으로도 조금 기울어 다이얼마다 따로 잰다.
            standPoint.localPosition = new Vector3(0f, 0f, standOut);
            Vector3 standHere = standPoint.position;
            standPoint.position = new Vector3(standHere.x, GroundAt(standHere.x, standHere.z), standHere.z);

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
        dialPuzzle = puzzle;
        dialList = dials;
        // hallucination(환각 서버 역할)은 씬을 만드는 쪽이 환각 시스템을 만든 뒤 연결한다 (RegionTestSceneBuilder)
    }

    // 힌트 석판: 신전 단 위, 뒷벽 왼쪽 앞. 계단을 올라온 사람 쪽(-z)을 본다.
    // tabletBase: 석판 밑 가운데 (월드). 기본(옛 신전 단) = 신전 단 위 뒷벽 왼쪽 앞.
    private static Vector3? tabletBaseOverride;
    private static PuzzleHintTablet BuildHintTablet(Transform puzzles)
    {
        Vector3 baseCenter = tabletBaseOverride.HasValue ? tabletBaseOverride.Value : RuinsRegionBuilder.W(-3.2f, RuinsRegionBuilder.PlatformTop, 25.6f);
        GameObject stela = RegionMeshKit.Block("HintTablet", puzzles, baseCenter + new Vector3(-0.8f, -0.2f, -0.2f), baseCenter + new Vector3(0.8f, 2.1f, 0.2f), m.cliffRock);
        RegionMeshKit.Block("HintTabletFoot", puzzles, baseCenter + new Vector3(-1.1f, -0.05f, -0.4f), baseCenter + new Vector3(1.1f, 0.25f, 0.4f), m.boulder);

        // 앞면(-z)에 세 칸. 보는 사람 왼쪽(-x)이 0번 칸.
        Transform face = CreateFace("Face", stela.transform, baseCenter + new Vector3(0f, 1.35f, -0.201f), 180f);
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

    // ------------------------------------------------------------------ 모양으로 읽히는 표시 (글자 안내보다 먼저)

    // 오래 밟히고 만져져 닳은 자리: 주변 돌보다 조금 어둡고 매끈하다
    private static Material WornMaterial()
    {
        return EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Ruins_Worn",
            TestMapMaterials.HexColor("#4A4640"), 0.35f, null);
    }

    // 미는 돌이 끌려간 홈 두 줄: from(돌 자리)에서 to(발판) 쪽으로 약 1.1m. 조각마다 실제 땅에 붙인다 (비탈에서 뜨지 않게).
    private static void AddDragScrapes(Transform parent, Vector3 from, Vector3 to)
    {
        Transform group = new GameObject("DragScrapes").transform;
        group.SetParent(parent, false);
        Vector3 direction = to - from;
        direction.y = 0f;
        direction.Normalize();
        Vector3 across = Vector3.Cross(Vector3.up, direction);
        Quaternion facing = Quaternion.LookRotation(direction, Vector3.up);
        Mesh piece = RegionMeshKit.Box(new Vector3(0.05f, 0.03f, 0.32f));
        for (int line = -1; line <= 1; line += 2)
        {
            for (float d = 0.7f; d < 1.8f; d += 0.3f) // 돌 가장자리 밖부터 발판 테두리 앞까지
            {
                Vector3 p = from + direction * d + across * (line * 0.3f);
                if (!RegionMeshKit.CastToSurface(p + Vector3.up * 1.0f, Vector3.down, 3f, out RaycastHit hit))
                {
                    continue;
                }
                // 홈은 절반이 땅 속 (어두운 줄로만 보인다)
                // 비탈을 따라 눕힌다 (평평하게 두면 내리막 쪽 끝이 떠 보인다)
                Quaternion along = Quaternion.FromToRotation(Vector3.up, hit.normal) * facing;
                RegionMeshKit.Place("Scrape", group, piece, WornMaterial(), hit.point, along, RegionMeshKit.ColliderKind.None, false);
            }
        }
    }

    // 다이얼 둘레의 휜 화살표: 맨 위에서 보는 사람 오른쪽 아래로 도는 호(짧은 조각 5개) + 끝 화살촉. 받침 면에 새긴 황토색.
    // MaskDial은 원판을 z축으로 +90도씩 돌린다. 앞에서 보면 맨 위 무늬가 보는 사람 오른쪽으로 가는 방향(시계 방향)이다.
    // 받침의 +x는 보는 사람 왼쪽이라, 보는 사람 오른쪽은 각도 90~180도(-x 쪽)다. 120도에서 시작한다 (더 위는 받침 윗면을 넘는다).
    private static void AddTurnArrow(Transform mount)
    {
        const float radius = 0.36f; // 받침 윗면(다이얼 가운데 위 0.35m) 안에 들어오게
        Mesh segment = RegionMeshKit.Box(new Vector3(0.025f, 0.08f, 0.03f));
        float endAngle = 0f;
        for (int k = 0; k < 5; k++)
        {
            float angle = (120f + k * 15f) * Mathf.Deg2Rad; // 위에서 시작해 각도가 커지는 쪽 = 원판이 도는 쪽
            Vector3 local = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0.015f);
            // 조각의 긴 축(y)을 angle만큼 돌리면 호의 접선 방향이 된다
            GameObject part = RegionMeshKit.Place("TurnArrow", mount, segment, paint, mount.TransformPoint(local),
                mount.rotation * Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg), RegionMeshKit.ColliderKind.None, false);
            ClearStatic(part);
            endAngle = angle;
        }
        // 화살촉: 호 끝 조금 앞(tip)에서 뒤로 벌어진 두 획 (V가 도는 쪽을 가리킨다)
        float tipAngle = endAngle + 0.2f;
        Vector3 tip = new Vector3(Mathf.Cos(tipAngle) * radius, Mathf.Sin(tipAngle) * radius, 0.015f);
        for (int v = -1; v <= 1; v += 2)
        {
            Quaternion stroke = Quaternion.Euler(0f, 0f, tipAngle * Mathf.Rad2Deg + v * 35f);
            Vector3 center = tip - stroke * Vector3.up * 0.04f; // 획 가운데는 끝점에서 뒤로 4cm
            GameObject head = RegionMeshKit.Place("TurnArrowHead", mount, RegionMeshKit.Box(new Vector3(0.025f, 0.09f, 0.03f)), paint,
                mount.TransformPoint(center), mount.rotation * stroke, RegionMeshKit.ColliderKind.None, false);
            ClearStatic(head);
        }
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
