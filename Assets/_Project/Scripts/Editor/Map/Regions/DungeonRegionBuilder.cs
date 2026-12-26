// =============================================================================
// DungeonRegionBuilder.cs  (에디터 전용)
// 역할: E 지하 던전 지역을 만든다. 벽돌 방과 복도, 띄엄띄엄 벽 횃불, 통·상자, 창살 문.
//       오르내림이 있는 길: 입구 홀(0m) → 계단으로 3m 내려가는 복도 → 기둥 큰 방(-3m)
//       → 계단으로 1.5m 올라가는 복도(창살 문) → 보물 방(-1.5m) → 북쪽 계단으로 올라가 출구(+1m).
//       갈림길: 큰 방 서쪽 = 무너진 막다른 복도(돌무더기 뒤 숨을 곳), 동쪽 = 계단 위 창고 방(막다른 길, 상자 뒤 보물).
// 붙이는 곳: 어디에도 붙이지 않는다. RegionContentBuilder.Build(RegionStyle.Dungeon, ...)가 부른다.
// 시안: 프로젝트 파일 art-mock/region-dungeon-*.png
//
// 설계도 읽는 법: 모든 숫자는 지역 기준점(origin)에서 잰 미터. x = 오른쪽(동), z = 안쪽(북), y = 높이.
//   방 = 바닥 높이 + 천장 높이 + 네 벽. 방끼리 이어지는 벽에는 구멍(문)을 내고, 낮은 쪽 천장 위는 벽(상인방)으로 막는다.
// 성능: 벽·바닥은 상자 몇 개뿐이라 가볍다. 횃불 조명은 그림자 없음 (URP Forward+라 조명 수가 늘어도 괜찮다).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class DungeonRegionBuilder
{
    private const float WallThickness = 0.6f;
    private const float SlabThickness = 0.4f; // 바닥·천장 두께

    // 바닥 높이를 계산하는 구역 (테스트 씬이 물건을 놓을 때, 그리고 함정·보물 높이에 쓴다)
    private struct FloorZone
    {
        public Rect area;      // x, z 범위 (지역 기준)
        public float yStart;   // 시작 쪽 높이
        public float yEnd;     // 끝 쪽 높이 (평평하면 yStart와 같다)
        public bool alongX;    // 높이가 x 방향으로 바뀌는지 (아니면 z 방향)
    }

    private static readonly List<FloorZone> zones = new List<FloorZone>();
    private static Vector3 origin;
    private static Transform parentForParts;
    private static TestMapMaterials m;

    public static RegionBuildResult Build(Transform parent, Vector3 regionOrigin, TestMapMaterials materials)
    {
        RegionMeshKit.ResetCache();
        origin = regionOrigin;
        m = materials;
        zones.Clear();
        RegionDeadEnds.Clear();
        // 막다른 길과 그 이유 (DeadEndPolicy): 무너진 복도는 숨을 곳, 창고 방은 상자 뒤 보물
        RegionDeadEnds.Add("서쪽 무너진 복도", DeadEndReason.HidingPlace);
        RegionDeadEnds.Add("동쪽 창고 방", DeadEndReason.Treasure);
        Transform root = new GameObject("Region_Dungeon").transform;
        root.SetParent(parent, false);
        root.position = origin;
        parentForParts = new GameObject("Structure").transform;
        parentForParts.SetParent(root, false);

        BuildEntryHall();
        BuildStairCorridor();
        BuildPillarHall();
        BuildWestCollapsedCorridor();
        BuildEastStoreRoom();
        BuildGateCorridor();
        BuildTreasureRoomAndExit();

        Transform props = new GameObject("Props").transform;
        props.SetParent(root, false);
        BuildTorches(props);
        BuildFurniture(props);
        BuildWayMarkers(props);

        RegionBuildResult result = new RegionBuildResult
        {
            style = RegionStyle.Dungeon,
            root = root,
            entrance = W(0f, 0f, 3.2f), // 사다리 구멍(z 0.5~1.9) 바로 앞. 돌아보면 구멍과 사다리가 보인다
            exit = W(0f, 1f, 58.6f),
            // 도착 구멍 사다리를 내려가면 동굴로 되돌아간다 (통로 상자는 원정 맵이 returnExit에 세운다)
            hasReturn = true,
            returnExit = W(0f, HatchFillTop, 1.2f),
            groundHeight = GroundHeight,
            look = RegionLightingSetup.CreateLook(RegionStyle.Dungeon, materials),
        };
        result.traps = RegionContentBuilder.BuildSpikeTraps(root, materials,
            new[] { Floor(0.4f, 22f), Floor(0.6f, 38.2f), Floor(10.2f, 33f) },
            new[] { 0f, 0f, 90f }, true); // 실내: 바닥 돌판 덮개
        // 막다른 창고 방 상자 뒤 보물이 가장 비싸다. 무너진 복도 끝에도 하나 (숨을 곳).
        // 땅에 놓이는 보물은 여행 중 떨어뜨렸을 법한 것(동전, 주머니, 원석)만 둔다. 우상 조각은 유적 신전에서만 (2026-12-13 테스트 지적).
        result.treasureKinds = new[] { LootKind.OldCoins, LootKind.RoughGem, LootKind.RoughGem, LootKind.ExplorerPouch, LootKind.OldCoins };
        result.treasures = RegionContentBuilder.BuildTreasures(root, materials,
            new[] { Floor(3.5f, 8f), Floor(-5.8f, 38.6f), Floor(15f, 37f), Floor(2.8f, 52f), Floor(-12f, 33.6f) },
            result.treasureKinds);
        result.fakeTrapSpots = RegionContentBuilder.CreateSpots(root, "FakeTrapSpot",
            new[] { Floor(-0.5f, 20f), Floor(-4f, 28.5f), Floor(0.3f, 48f), Floor(-2f, 53.5f) });
        result.fakeTreasureSpots = RegionContentBuilder.CreateSpots(root, "FakeTreasureSpot",
            new[] { Floor(-3.8f, 8.5f), Floor(5.6f, 28.4f), Floor(12f, 30f) });
        return result;
    }

    // ------------------------------------------------------------------ 방들 (설계도)

    // 입구 홀: x -5~5, z 0~10, 바닥 0, 천장 4. 남쪽 구석 바닥에 들어온 구멍(사다리 구멍)이 있다.
    // 앞 지역(동굴)에서 사다리를 타고 올라와 이 구멍으로 나온다. 예전에는 남쪽 벽에 문과 올라가는 계단을 두었는데,
    // 사다리로 올라왔는데 뒤에 문과 계단이 있어 길이 말이 안 됐고(테스트 지적), 문짝에 문틀·경첩이 없고 구멍 크기도 안 맞았다.
    // 이제 돌아보면 "저 구멍으로 사다리를 타고 올라왔고, 아래 굴은 무너진 돌로 메워졌다"가 보인다
    // (CLAUDE.md 11번: 도착한 곳은 떠난 곳과 짝이 되는 모양, 되돌아가기를 막을 때는 보이는 이유).
    private const float HatchX = 0.8f;      // 구멍 가로 반폭 (사다리 폭 0.5m + 여유)
    private const float HatchZ0 = 0.5f;     // 구멍 남쪽 끝 (남쪽 벽 안쪽 면 z 0.3에서 20cm 띄운 돌 턱)
    private const float HatchZ1 = 1.9f;     // 구멍 북쪽 끝
    private const float HatchFillTop = -3.0f;  // 구멍 아래 바닥 높이 (사다리를 타고 내려가 동굴로 되돌아가는 자리)

    private static void BuildEntryHall()
    {
        // 바닥: 구멍 자리만 비우고 네 조각으로 깐다 (천장·벽은 보통 방과 같다)
        RegionMeshKit.Block("Floor", parentForParts, W(-5f, -SlabThickness, HatchZ1), W(5f, 0f, 10f), m.path);
        RegionMeshKit.Block("Floor", parentForParts, W(-5f, -SlabThickness, 0f), W(5f, 0f, HatchZ0), m.path);
        RegionMeshKit.Block("Floor", parentForParts, W(-5f, -SlabThickness, HatchZ0), W(-HatchX, 0f, HatchZ1), m.path);
        RegionMeshKit.Block("Floor", parentForParts, W(HatchX, -SlabThickness, HatchZ0), W(5f, 0f, HatchZ1), m.path);
        RegionMeshKit.Block("Ceiling", parentForParts, W(-5f, 4f, 0f), W(5f, 4f + SlabThickness, 10f), m.cliffRock);
        AddZone(-5f, 5f, 0f, 10f, 0f, 0f, false);

        WallAlongX("HallSouth", 0f, -5f, 5f, 0f, 4f);
        WallAlongZ("HallWest", -5f, 0f, 10f, 0f, 4f);
        WallAlongZ("HallEast", 5f, 0f, 10f, 0f, 4f);
        WallAlongX("HallNorth", 10f, -5f, 5f, 0f, 4f, new Gap(-2f, 2f, 4f));
        BuildArrivalHatch();
    }

    // 사다리 구멍: 둘레 돌 턱 + 아래로 이어지는 돌 굴(속이 보이는 벽) + 돌 바닥 + 위로 솟은 사다리.
    // 사다리는 남쪽 벽에 기대고 말뚝·밧줄로 묶였다 (동굴의 사다리와 같은 모양·재질). 멀쩡해서 내려가면 동굴로 되돌아간다.
    private static void BuildArrivalHatch()
    {
        float shaftBottom = HatchFillTop - 0.4f;
        float shaftWall = 0.5f;
        // 구멍 아래 굴 벽은 동굴의 나가는 굴뚝과 같은 바위 (사다리로 올라온 굴이 이어진다. 테스트 지적: 올라온 뒤 디자인이 안 맞았다).
        // 구멍 테(아래 HatchCurb)는 동굴 꼭대기 테와 같은 마름돌이다.
        Material shaftRock = TestMapMaterials.CreateOrLoad(RegionStyle.Cave).cliffRock;
        // 구멍 아래 굴 벽 네 면 (바닥 판 밑부터 무너진 돌 아래까지 꽉 찬 돌). 들여다봐도 빈 공간이 없다.
        RegionMeshKit.Block("HatchShaft", parentForParts, W(-HatchX - shaftWall, shaftBottom, HatchZ0 - shaftWall), W(-HatchX, -SlabThickness + 0.01f, HatchZ1 + shaftWall), shaftRock);
        RegionMeshKit.Block("HatchShaft", parentForParts, W(HatchX, shaftBottom, HatchZ0 - shaftWall), W(HatchX + shaftWall, -SlabThickness + 0.01f, HatchZ1 + shaftWall), shaftRock);
        RegionMeshKit.Block("HatchShaft", parentForParts, W(-HatchX, shaftBottom, HatchZ0 - shaftWall), W(HatchX, -SlabThickness + 0.01f, HatchZ0), shaftRock);
        RegionMeshKit.Block("HatchShaft", parentForParts, W(-HatchX, shaftBottom, HatchZ1), W(HatchX, -SlabThickness + 0.01f, HatchZ1 + shaftWall), shaftRock);
        // 바닥 판 두께 구간의 구멍 안쪽 면도 같은 돌 (판 단면이 길 바닥 재질로 보이지 않게 얇게 덧댄다)
        RegionMeshKit.Block("HatchLip", parentForParts, W(-HatchX, -SlabThickness, HatchZ0), W(-HatchX + 0.04f, 0f, HatchZ1), shaftRock, RegionMeshKit.ColliderKind.None, false);
        RegionMeshKit.Block("HatchLip", parentForParts, W(HatchX - 0.04f, -SlabThickness, HatchZ0), W(HatchX, 0f, HatchZ1), shaftRock, RegionMeshKit.ColliderKind.None, false);
        RegionMeshKit.Block("HatchLip", parentForParts, W(-HatchX, -SlabThickness, HatchZ0), W(HatchX, 0f, HatchZ0 + 0.04f), shaftRock, RegionMeshKit.ColliderKind.None, false);
        RegionMeshKit.Block("HatchLip", parentForParts, W(-HatchX, -SlabThickness, HatchZ1 - 0.04f), W(HatchX, 0f, HatchZ1), shaftRock, RegionMeshKit.ColliderKind.None, false);
        // 둘레 돌 턱: 낮은 마름돌 테 (발에 걸리지 않게 8cm). 구멍이 바닥 무늬 속에서도 눈에 띈다.
        float rim = 0.22f;
        RegionMeshKit.Block("HatchCurb", parentForParts, W(-HatchX - rim, 0f, HatchZ0 - 0.18f), W(-HatchX, 0.08f, HatchZ1 + rim), m.cliffRock);
        RegionMeshKit.Block("HatchCurb", parentForParts, W(HatchX, 0f, HatchZ0 - 0.18f), W(HatchX + rim, 0.08f, HatchZ1 + rim), m.cliffRock);
        RegionMeshKit.Block("HatchCurb", parentForParts, W(-HatchX, 0f, HatchZ1), W(HatchX, 0.08f, HatchZ1 + rim), m.cliffRock);

        // 구멍 아래 바닥: 사다리 아래 끝이 닿는 돌 바닥 (동굴 사다리 밑과 같은 바위). 예전엔 무너진 돌로 메워 길이 이유 없이 막혔다
        // (2026-12-13 테스트 지적: "길이 막힐 이유가 없어"). 이제 사다리를 내려가면 동굴로 되돌아간다.
        RegionMeshKit.Block("HatchLanding", parentForParts, W(-HatchX, shaftBottom, HatchZ0), W(HatchX, HatchFillTop, HatchZ1), shaftRock);

        // 사다리: 아래 끝은 무너진 돌 속(묻힘), 위 끝은 바닥 위 1m에서 남쪽 벽에 기댄다 (보통 구멍 사다리처럼 위로 솟는다)
        Vector3 bottom = W(0f, HatchFillTop - 0.03f, 0.86f);
        Vector3 top = W(0f, 1.05f, 0.38f);
        Vector3 up = (top - bottom).normalized;
        float length = Vector3.Distance(bottom, top);
        Quaternion along = Quaternion.FromToRotation(Vector3.up, up);
        Quaternion across = Quaternion.FromToRotation(Vector3.up, Vector3.right);
        Mesh rail = RegionMeshKit.Cylinder(0.045f, 0.04f, length, 8);
        Mesh rung = RegionMeshKit.Cylinder(0.03f, 0.03f, 0.5f, 6);
        Mesh peg = RegionMeshKit.Cylinder(0.05f, 0.03f, 0.4f, 6);
        Mesh lash = RegionMeshKit.Cylinder(0.06f, 0.06f, 0.1f, 8);
        Material rope = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Region_Rope",
            TestMapMaterials.HexColor("#8A7656"), 0.05f, null);
        Transform ladder = new GameObject("ArrivalLadder").transform;
        ladder.SetParent(parentForParts, false);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 offset = Vector3.right * (side * 0.24f);
            // 레일 원기둥은 밑동이 기준점이다 (Place가 메시 아래 끝을 위치에 둔다: 동굴 사다리와 같은 방식)
            RegionMeshKit.Place("Rail", ladder, rail, m.plankDark, bottom + offset, along, RegionMeshKit.ColliderKind.None);
            // 위 끝 고정: 남쪽 벽에 박은 나무 말뚝 + 밧줄 매듭
            Vector3 railTop = top + offset;
            RegionMeshKit.Place("WallPeg", ladder, peg, m.plankDark, railTop + Vector3.back * 0.2f + Vector3.down * 0.12f,
                Quaternion.FromToRotation(Vector3.up, Vector3.forward), RegionMeshKit.ColliderKind.None, false);
            RegionMeshKit.Place("RopeLash", ladder, lash, rope, railTop - up * 0.16f, along, RegionMeshKit.ColliderKind.None, false);
        }
        // 가로대: 무너진 돌 위로 보이는 칸만 (돌 속은 묻혀 있다)
        for (float d = 0.35f; d < length - 0.12f; d += 0.33f)
        {
            Vector3 p = bottom + up * d;
            if (p.y < origin.y + HatchFillTop + 0.1f)
            {
                continue;
            }
            RegionMeshKit.Place("Rung", ladder, rung, m.plankLight, p + Vector3.left * 0.25f, across, RegionMeshKit.ColliderKind.None, false);
        }
        // 오르내리는 구역: 사다리 밑에서 구멍 위 0.6m까지. 들어오면 W/S로 오르내린다 (LadderZone, 동굴 사다리와 같은 방식).
        // 상자의 z축이 사다리 앞뒤 방향(남쪽 벽 쪽)이다 (LadderClimbMath.KeepInsideVelocity가 그 축으로 붙잡는다).
        GameObject zone = new GameObject("LadderZone");
        zone.transform.SetParent(ladder, false);
        Vector3 toWall = Vector3.back;
        Vector3 middle = (bottom + top) * 0.5f;
        float zoneHeight = top.y - bottom.y + 0.6f;
        zone.transform.SetPositionAndRotation(new Vector3(middle.x, bottom.y + zoneHeight * 0.5f, middle.z), Quaternion.LookRotation(toWall, Vector3.up));
        BoxCollider box = zone.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(1.0f, zoneHeight, Mathf.Abs(Vector3.Dot(top - bottom, toWall)) + 0.8f);
        zone.AddComponent<LadderZone>();
    }

    // 계단 복도: x -2~2, z 10~26. z 11~17에서 12칸 계단으로 3m 내려간다 (한 칸 높이 0.25m, 깊이 0.5m).
    // 계단 위쪽은 천장이 높고(4m), 아래쪽은 낮다(0.8m = 바닥 -3 + 3.8). 천장이 바뀌는 곳은 벽으로 막는다.
    private static void BuildStairCorridor()
    {
        AddZone(-2f, 2f, 10f, 11f, 0f, 0f, false);
        Steps(-2f, 2f, 11f, 17f, 0f, -3f, 12);
        AddZone(-2f, 2f, 17f, 26f, -3f, -3f, false);
        RegionMeshKit.Block("Floor", parentForParts, W(-2f, -3f - SlabThickness, 17f), W(2f, -3f, 26f), m.path);
        RegionMeshKit.Block("Floor", parentForParts, W(-2f, -SlabThickness, 10f), W(2f, 0f, 11f), m.path);
        RegionMeshKit.Block("Ceiling", parentForParts, W(-2f, 4f, 10f), W(2f, 4f + SlabThickness, 18f), m.cliffRock);
        RegionMeshKit.Block("Ceiling", parentForParts, W(-2f, 0.8f, 18f), W(2f, 0.8f + SlabThickness, 26f), m.cliffRock);
        RegionMeshKit.Block("CeilingStep", parentForParts, W(-2f, 0.8f, 17.7f), W(2f, 4.4f, 18.3f), m.cliffRock);
        WallAlongZ("StairWest", -2f, 10f, 26f, -3f, 4f);
        WallAlongZ("StairEast", 2f, 10f, 26f, -3f, 4f);
    }

    // 기둥 큰 방: x -7~7, z 26~40, 바닥 -3, 천장 2 (5m 높이). 기둥 4개 뒤는 시야가 가려지는 곳.
    private static void BuildPillarHall()
    {
        Room(-7f, 7f, 26f, 40f, -3f, 2f);
        WallAlongX("HallSouth", 26f, -7f, 7f, -3f, 2f, new Gap(-2f, 2f, 0.8f));
        WallAlongX("HallNorth", 40f, -7f, 7f, -3f, 2f, new Gap(-2f, 2f, 1f));
        WallAlongZ("HallWest", -7f, 26f, 40f, -3f, 2f, new Gap(31f, 35f, 0.4f));
        WallAlongZ("HallEast", 7f, 26f, 40f, -3f, 2f, new Gap(31.5f, 34.5f, 0.6f));
        float[] xs = { -3.5f, 3.5f };
        float[] zs = { 30.5f, 35.5f };
        for (int i = 0; i < xs.Length; i++)
        {
            for (int k = 0; k < zs.Length; k++)
            {
                RegionMeshKit.Block("Pillar", parentForParts, W(xs[i] - 0.45f, -3f, zs[k] - 0.45f), W(xs[i] + 0.45f, 2f, zs[k] + 0.45f), m.cliffRock);
                RegionMeshKit.Block("PillarBase", parentForParts, W(xs[i] - 0.6f, -3.02f, zs[k] - 0.6f), W(xs[i] + 0.6f, -2.7f, zs[k] + 0.6f), m.cliffRock, RegionMeshKit.ColliderKind.Box, false);
            }
        }
        // 천장 들보 (나무): 벽에서 벽으로 걸친다. 끝은 벽 속에 묻힌다.
        for (float z = 28f; z < 40f; z += 3f)
        {
            RegionMeshKit.Block("Beam", parentForParts, W(-7.3f, 1.6f, z - 0.18f), W(7.3f, 2f, z + 0.18f), m.plankDark, RegionMeshKit.ColliderKind.None);
        }
    }

    // 서쪽 막다른 복도: x -13~-7, z 31~35, 바닥 -3, 천장 0.4. 끝은 무너진 돌무더기 (그 뒤가 숨을 곳 + 보물).
    private static void BuildWestCollapsedCorridor()
    {
        Room(-13f, -7f, 31f, 35f, -3f, 0.4f);
        WallAlongX("WestSouth", 31f, -13f, -7f, -3f, 0.4f);
        WallAlongX("WestNorth", 35f, -13f, -7f, -3f, 0.4f);
        WallAlongZ("WestEnd", -13f, 31f, 35f, -3f, 0.4f);
        // 무너진 돌덩이: 천장에서 떨어진 흙·돌 더미 + 깨진 마름돌. 더미는 바닥 속에 묻혀 시작한다.
        // 더미는 남쪽 벽에 붙여 쌓고, 북쪽은 1.6m 비워 둔다 (끝의 보물까지 지나갈 수 있게. 캐릭터 폭 1m)
        BuildCollapsePile(W(-10.6f, -3f + 0.5f, 32.2f), new Vector3(1.25f, 1.0f, 0.95f), 30f);
        MasonryChunk(W(-9.1f, -3f, 31.95f), 0.8f, 40f, 4);
        MasonryChunk(W(-12.1f, -3f, 31.9f), 0.6f, 160f, 5);
        MasonryChunk(W(-8.4f, -3f, 32.7f), 0.45f, 250f, 6);
    }

    // 무너진 흙·돌 더미 하나: 울퉁불퉁한 큰 덩어리(돌 질감) 아래쪽 25%가 바닥·계단 속에 묻힌다. 충돌체는 구.
    // halfSize = 덩어리 반지름 (x 너비, y 높이, z 깊이)
    private static void BuildCollapsePile(Vector3 center, Vector3 halfSize, float yaw)
    {
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_Big", 2, 0.18f, 61);
        GameObject pile = RegionMeshKit.Place("CollapsePile", parentForParts, rock, RubbleMaterial(), center,
            Quaternion.Euler(0f, yaw, 0f), RegionMeshKit.ColliderKind.None);
        pile.transform.localScale = halfSize;
        pile.AddComponent<SphereCollider>().radius = 0.85f;
    }

    // 깨진 마름돌 덩어리 하나 (바닥 점 위에 얹는다. 아래 조각은 바닥에 묻힌다)
    private static void MasonryChunk(Vector3 floorPoint, float scale, float yaw, int seed)
    {
        GameObject chunk = RegionMeshKit.Place("MasonryRubble", parentForParts, PropMeshKit.MasonryRubble(seed), m.path,
            floorPoint, Quaternion.Euler(0f, yaw, 0f), RegionMeshKit.ColliderKind.None);
        chunk.transform.localScale = Vector3.one * scale;
        // 충돌체: 무릎 높이를 넘는 돌무더기라 막는다 (조각 전체를 감싸는 낮은 상자)
        BoxCollider box = chunk.AddComponent<BoxCollider>();
        Bounds bounds = chunk.GetComponent<MeshFilter>().sharedMesh.bounds;
        box.center = bounds.center;
        box.size = bounds.size * 0.85f;
    }

    // 무너진 더미 질감: 벽돌이 아닌 거친 돌 (던전 흙빛에 맞춘 색)
    private static Material RubbleMaterial()
    {
        return EditorAssetUtility.CreateOrLoadPhotoMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Dungeon_Rubble",
            "cave-rock-wall", TestMapMaterials.HexColor("#9C8C80"), 0.12f, 1f, 1.2f);
    }

    // 동쪽 창고 방: 큰 방 동쪽 문 → 짧은 통로에서 4칸 계단으로 1.2m 올라간다 → 방 x 9~16, z 29~38, 바닥 -1.8, 천장 1.6.
    private static void BuildEastStoreRoom()
    {
        StepsAlongX(7f, 9f, 31.5f, 34.5f, -3f, -1.8f, 4);
        RegionMeshKit.Block("PassageCeiling", parentForParts, W(7f, 0.6f, 31.5f), W(9f, 0.6f + SlabThickness, 34.5f), m.cliffRock);
        WallAlongX("PassageSouth", 31.5f, 7f, 9f, -3f, 0.6f);
        WallAlongX("PassageNorth", 34.5f, 7f, 9f, -3f, 0.6f);

        Room(9f, 16f, 29f, 38f, -1.8f, 1.6f);
        WallAlongZ("StoreWest", 9f, 29f, 38f, -1.8f, 1.6f, new Gap(31.5f, 34.5f, 0.6f));
        WallAlongZ("StoreEast", 16f, 29f, 38f, -1.8f, 1.6f);
        WallAlongX("StoreSouth", 29f, 9f, 16f, -1.8f, 1.6f);
        WallAlongX("StoreNorth", 38f, 9f, 16f, -1.8f, 1.6f);
    }

    // 창살 문 복도: x -2~2, z 40~50. z 43~46에서 6칸 계단으로 1.5m 올라간다. 천장 1.0. z 49에 올려 둔 창살 문.
    private static void BuildGateCorridor()
    {
        AddZone(-2f, 2f, 40f, 43f, -3f, -3f, false);
        Steps(-2f, 2f, 43f, 46f, -3f, -1.5f, 6);
        AddZone(-2f, 2f, 46f, 50f, -1.5f, -1.5f, false);
        RegionMeshKit.Block("Floor", parentForParts, W(-2f, -3f - SlabThickness, 40f), W(2f, -3f, 43f), m.path);
        RegionMeshKit.Block("Floor", parentForParts, W(-2f, -1.5f - SlabThickness, 46f), W(2f, -1.5f, 50f), m.path);
        RegionMeshKit.Block("Ceiling", parentForParts, W(-2f, 1f, 40f), W(2f, 1f + SlabThickness, 50f), m.cliffRock);
        WallAlongZ("GateWest", -2f, 40f, 50f, -3f, 1f);
        WallAlongZ("GateEast", 2f, 40f, 50f, -3f, 1f);

        // 창살 문: 천장 홈 속으로 끌어올려 둔 상태라 아래 끝 40cm만 보인다. 바닥(-1.5)에서 2.1m 위라 머리에 닿지 않는다.
        Material iron = RegionMeshKit.IronMaterial();
        Mesh bar = RegionMeshKit.Cylinder(0.035f, 0.035f, 0.7f, 6);
        for (int i = 0; i < 9; i++)
        {
            float x = -1.8f + i * 0.45f;
            RegionMeshKit.Place("GateBar", parentForParts, bar, iron, W(x, 0.6f, 49f), Quaternion.identity, RegionMeshKit.ColliderKind.None, false);
        }
        RegionMeshKit.Block("GateRail", parentForParts, W(-2f, 0.64f, 48.95f), W(2f, 0.74f, 49.05f), iron, RegionMeshKit.ColliderKind.None, false);
    }

    // 보물 방: x -4~4, z 50~58, 바닥 -1.5. 북쪽 벽을 따라 10칸 계단으로 2.5m 올라가 출구(+1m) 층계참.
    // 출구 위 천장은 높게 터 두고(4m), 층계참 너머 북쪽 벽에 바깥으로 나가는 구멍.
    private static void BuildTreasureRoomAndExit()
    {
        AddZone(-4f, 4f, 50f, 54f, -1.5f, -1.5f, false);
        RegionMeshKit.Block("Floor", parentForParts, W(-4f, -1.5f - SlabThickness, 50f), W(4f, -1.5f, 54f), m.path);
        RegionMeshKit.Block("Floor", parentForParts, W(-4f, -1.5f - SlabThickness, 54f), W(-1.5f, -1.5f, 58f), m.path);
        RegionMeshKit.Block("Floor", parentForParts, W(1.5f, -1.5f - SlabThickness, 54f), W(4f, -1.5f, 58f), m.path);
        AddZone(-4f, -1.5f, 54f, 58f, -1.5f, -1.5f, false);
        AddZone(1.5f, 4f, 54f, 58f, -1.5f, -1.5f, false);
        Steps(-1.5f, 1.5f, 54f, 57.5f, -1.5f, 1f, 10);
        RegionMeshKit.Block("ExitLanding", parentForParts, W(-1.5f, 1f - SlabThickness, 57.5f), W(1.5f, 1f, 59.6f), m.path);
        AddZone(-1.5f, 1.5f, 57.5f, 59.6f, 1f, 1f, false);

        RegionMeshKit.Block("Ceiling", parentForParts, W(-4f, 2f, 50f), W(4f, 2f + SlabThickness, 54f), m.cliffRock);
        RegionMeshKit.Block("CeilingHigh", parentForParts, W(-4f, 4f, 54f), W(4f, 4f + SlabThickness, 58f), m.cliffRock);
        RegionMeshKit.Block("CeilingStep", parentForParts, W(-4f, 2f, 53.7f), W(4f, 4.4f, 54.3f), m.cliffRock);

        WallAlongX("TreasureSouth", 50f, -4f, 4f, -1.5f, 2f, new Gap(-2f, 2f, 1f));
        WallAlongZ("TreasureWest", -4f, 50f, 58f, -1.5f, 4f);
        WallAlongZ("TreasureEast", 4f, 50f, 58f, -1.5f, 4f);
        WallAlongX("TreasureNorth", 58f, -4f, 4f, -1.5f, 4f, new Gap(-1.5f, 1.5f, 3.4f));
        // 출구 너머: 짧은 통로 벽과 지붕, 그 끝은 보이지 않는 벽 (다음 지역으로 가는 통로 자리)
        WallAlongZ("ExitWest", -1.5f, 58f, 59.6f, 1f, 3.4f);
        WallAlongZ("ExitEast", 1.5f, 58f, 59.6f, 1f, 3.4f);
        RegionMeshKit.Block("ExitRoof", parentForParts, W(-1.8f, 3.4f, 58f), W(1.8f, 3.8f, 59.6f), m.cliffRock);
        RegionMeshKit.InvisibleWall(parentForParts, W(0f, 2f, 59.8f), new Vector3(3.4f, 4f, 0.4f));

        // 바깥에서 들어오는 저녁빛 (출구를 알려 준다). 그림자 없음.
        GameObject light = new GameObject("ExitDaylight");
        light.transform.SetParent(parentForParts, false);
        light.transform.SetPositionAndRotation(W(0f, 3f, 59.4f), Quaternion.Euler(35f, 180f, 0f));
        Light spot = light.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = TestMapMaterials.HexColor("#FFC49A");
        spot.intensity = 6f;
        spot.range = 12f;
        spot.spotAngle = 80f;
        spot.shadows = LightShadows.None;
    }

    // ------------------------------------------------------------------ 소품

    private static void BuildTorches(Transform props)
    {
        Material iron = RegionMeshKit.IronMaterial();
        Material flame = RegionMeshKit.GlowMaterial("M_Region_TorchFlame", "#FFB070", 2.2f);
        // (x, 바닥 높이, z, 벽에서 방 쪽 방향)
        Vector4[] torches =
        {
            new Vector4(-4.7f, 0f, 5f, 1f), new Vector4(4.7f, 0f, 7f, -1f),           // 입구 홀 (동서 벽)
            new Vector4(-1.7f, -1.5f, 14.5f, 1f), new Vector4(1.7f, -3f, 22f, -1f),    // 계단 복도
            new Vector4(-6.7f, -3f, 28.5f, 1f), new Vector4(6.7f, -3f, 37.5f, -1f),   // 큰 방
            new Vector4(-6.7f, -3f, 37.5f, 1f), new Vector4(6.7f, -3f, 28.5f, -1f),
            new Vector4(15.7f, -1.8f, 33.5f, -1f),                                     // 창고 방 (안쪽 벽)
            new Vector4(-3.7f, -1.5f, 52f, 1f), new Vector4(3.7f, -1.5f, 52f, -1f),   // 보물 방
        };
        for (int i = 0; i < torches.Length; i++)
        {
            Vector4 t = torches[i];
            Vector3 wallPoint = W(t.x, t.y + 1.9f, t.z); // 바닥에서 1.9m (손이 닿는 높이, 머리 위 아님)
            RegionMeshKit.Torch(props, wallPoint, new Vector3(t.w, 0f, 0f), m.plankDark, iron, flame);
        }
        // 계단 복도는 x벽에 붙였지만, 입구 홀 남쪽 벽(사다리 구멍 옆)에도 하나 (앞을 향해)
        RegionMeshKit.Torch(props, W(1.6f, 2f, 0.3f), Vector3.forward, m.plankDark, iron, flame);
    }

    private static void BuildFurniture(Transform props)
    {
        Material iron = RegionMeshKit.IronMaterial();
        // 입구 홀 구석: 통 세 개 모아서 (벽에 붙인다). 하나는 이웃에 살짝 기대고, 하나는 옆으로 눕혀 변화를 준다.
        RegionMeshKit.Barrel(props, W(-4.2f, 0f, 1f), 0.38f, m.crateWood, iron, 0, 20f);
        RegionMeshKit.Barrel(props, W(-4.2f, 0f, 1.85f), 0.36f, m.crateWood, iron, 1, 200f);
        RegionMeshKit.Barrel(props, W(-3.3f, 0f, 2.75f), 0.34f, m.crateWood, iron, 2, 15f);
        RegionMeshKit.Crate(props, W(4.1f, 0f, 9f), 0.7f, 10f, m.crateWood);
        // 큰 방 남동쪽 구석
        RegionMeshKit.Crate(props, W(6f, -3f, 27f), 0.8f, -8f, m.crateWood);
        RegionMeshKit.Crate(props, W(5.1f, -3f, 27.1f), 0.6f, 20f, m.crateWood);
        RegionMeshKit.Barrel(props, W(-6.2f, -3f, 27f), 0.38f, m.crateWood, iron, 0, 75f);
        // 창고 방: 상자 더미가 방 안쪽 구석을 가린다 (그 뒤에 보물 = 숨을 곳)
        RegionMeshKit.Crate(props, W(13.6f, -1.8f, 35.6f), 0.9f, 5f, m.crateWood);
        RegionMeshKit.Crate(props, W(13.6f, -1.8f, 36.6f), 0.9f, -4f, m.crateWood);
        RegionMeshKit.Crate(props, W(13.65f, -1.8f + 0.9f, 36.1f), 0.8f, 12f, m.crateWood, true); // 위에 얹은 상자
        RegionMeshKit.Crate(props, W(14.7f, -1.8f, 34.8f), 0.7f, 30f, m.crateWood);
        RegionMeshKit.Barrel(props, W(10f, -1.8f, 37.2f), 0.38f, m.crateWood, iron, 0, 140f);
        RegionMeshKit.Barrel(props, W(10.8f, -1.8f, 37.3f), 0.36f, m.crateWood, iron, 1, 10f);
        RegionMeshKit.Barrel(props, W(15f, -1.8f, 30.3f), 0.36f, m.crateWood, iron, 2, 95f);
    }

    // 길잡이: 바닥 돌에 새긴 화살 무늬 (출구 쪽). 큰 방 가운데와 보물 방 앞. 조금 어두운 홈이라 가까이 봐야 보인다.
    private static void BuildWayMarkers(Transform props)
    {
        Material groove = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Region_CarvedGroove",
            TestMapMaterials.HexColor("#3A322C"), 0f, null);
        FloorArrow(props, 0f, -3f, 33f, groove);
        FloorArrow(props, 0f, -3f, 41.2f, groove);
        FloorArrow(props, 0f, -1.5f, 53f, groove);
    }

    // 북쪽(+z)을 가리키는 화살 무늬 (바닥 위 1mm에 얇게)
    private static void FloorArrow(Transform parent, float x, float y, float z, Material groove)
    {
        Vector3 center = W(x, y + 0.004f, z);
        RegionMeshKit.Place("ArrowShaft", parent, RegionMeshKit.Box(new Vector3(0.09f, 0.008f, 0.8f)), groove, center, Quaternion.identity, RegionMeshKit.ColliderKind.None, false);
        RegionMeshKit.Place("ArrowHead", parent, RegionMeshKit.Box(new Vector3(0.09f, 0.008f, 0.38f)), groove,
            center + new Vector3(-0.1f, 0f, 0.27f), Quaternion.Euler(0f, 35f, 0f), RegionMeshKit.ColliderKind.None, false);
        RegionMeshKit.Place("ArrowHead", parent, RegionMeshKit.Box(new Vector3(0.09f, 0.008f, 0.38f)), groove,
            center + new Vector3(0.1f, 0f, 0.27f), Quaternion.Euler(0f, -35f, 0f), RegionMeshKit.ColliderKind.None, false);
    }

    // ------------------------------------------------------------------ 짓는 도구

    // 벽의 문 구멍: from~to 범위(벽 방향 좌표)를 비우고, lintelY(문 위쪽 높이)부터 벽 꼭대기까지는 막는다.
    private struct Gap
    {
        public float from, to, lintelY;
        public Gap(float from, float to, float lintelY)
        {
            this.from = from; this.to = to; this.lintelY = lintelY;
        }
    }

    // 지역 기준 좌표 → 월드 좌표
    private static Vector3 W(float x, float y, float z)
    {
        return origin + new Vector3(x, y, z);
    }

    // 바닥 위 점 (높이는 구역표에서 찾는다)
    private static Vector3 Floor(float x, float z)
    {
        return W(x, LocalGroundHeight(x, z), z);
    }

    // 방 하나의 바닥·천장 (벽은 따로 세운다. 문 구멍이 방마다 달라서)
    private static void Room(float x0, float x1, float z0, float z1, float floorY, float ceilingY)
    {
        RegionMeshKit.Block("Floor", parentForParts, W(x0, floorY - SlabThickness, z0), W(x1, floorY, z1), m.path);
        RegionMeshKit.Block("Ceiling", parentForParts, W(x0, ceilingY, z0), W(x1, ceilingY + SlabThickness, z1), m.cliffRock);
        AddZone(x0, x1, z0, z1, floorY, floorY, false);
    }

    // z가 일정한 벽 (동서로 뻗는다). 바닥 아래·천장 위까지 조금 더 세워 틈이 안 보이게.
    private static void WallAlongX(string name, float z, float x0, float x1, float floorY, float ceilingY, params Gap[] gaps)
    {
        float bottom = floorY - SlabThickness;
        float top = ceilingY + SlabThickness;
        float cursor = x0 - WallThickness * 0.5f;
        for (int i = 0; i <= gaps.Length; i++)
        {
            float segmentEnd = i < gaps.Length ? gaps[i].from : x1 + WallThickness * 0.5f;
            if (segmentEnd - cursor > 0.01f)
            {
                RegionMeshKit.Block(name, parentForParts, W(cursor, bottom, z - WallThickness * 0.5f), W(segmentEnd, top, z + WallThickness * 0.5f), m.cliffRock);
            }
            if (i < gaps.Length)
            {
                if (gaps[i].lintelY < top)
                {
                    RegionMeshKit.Block(name + "Lintel", parentForParts, W(gaps[i].from, gaps[i].lintelY, z - WallThickness * 0.5f), W(gaps[i].to, top, z + WallThickness * 0.5f), m.cliffRock);
                }
                cursor = gaps[i].to;
            }
        }
    }

    // x가 일정한 벽 (남북으로 뻗는다)
    private static void WallAlongZ(string name, float x, float z0, float z1, float floorY, float ceilingY, params Gap[] gaps)
    {
        float bottom = floorY - SlabThickness;
        float top = ceilingY + SlabThickness;
        float cursor = z0 - WallThickness * 0.5f;
        for (int i = 0; i <= gaps.Length; i++)
        {
            float segmentEnd = i < gaps.Length ? gaps[i].from : z1 + WallThickness * 0.5f;
            if (segmentEnd - cursor > 0.01f)
            {
                RegionMeshKit.Block(name, parentForParts, W(x - WallThickness * 0.5f, bottom, cursor), W(x + WallThickness * 0.5f, top, segmentEnd), m.cliffRock);
            }
            if (i < gaps.Length)
            {
                if (gaps[i].lintelY < top)
                {
                    RegionMeshKit.Block(name + "Lintel", parentForParts, W(x - WallThickness * 0.5f, gaps[i].lintelY, gaps[i].from), W(x + WallThickness * 0.5f, top, gaps[i].to), m.cliffRock);
                }
                cursor = gaps[i].to;
            }
        }
    }

    // 북쪽(+z)으로 가는 계단. 칸마다 바닥 아래부터 디딤면까지 꽉 찬 돌 상자 (계단 밑이 비어 보이지 않게).
    private static void Steps(float x0, float x1, float zStart, float zEnd, float yStart, float yEnd, int count)
    {
        float depth = (zEnd - zStart) / count;
        float rise = (yEnd - yStart) / count;
        float bottom = Mathf.Min(yStart, yEnd) - SlabThickness;
        for (int k = 0; k < count; k++)
        {
            // 첫 칸 디딤면 = 시작 높이 + 한 단. 내려가는 계단이면 한 단 낮고, 올라가는 계단이면 한 단 높다.
            float top = yStart + rise * (k + 1);
            RegionMeshKit.Block("Step", parentForParts, W(x0, bottom, zStart + depth * k), W(x1, top, zStart + depth * (k + 1)), m.path);
        }
        AddZone(x0, x1, zStart, zEnd, yStart, yEnd, false);
    }

    // 동쪽(+x)으로 가는 계단 (창고 방 통로)
    private static void StepsAlongX(float xStart, float xEnd, float z0, float z1, float yStart, float yEnd, int count)
    {
        float depth = (xEnd - xStart) / count;
        float rise = (yEnd - yStart) / count;
        float bottom = Mathf.Min(yStart, yEnd) - SlabThickness;
        for (int k = 0; k < count; k++)
        {
            float top = yStart + rise * (k + 1);
            RegionMeshKit.Block("Step", parentForParts, W(xStart + depth * k, bottom, z0), W(xStart + depth * (k + 1), top, z1), m.path);
        }
        AddZone(xStart, xEnd, z0, z1, yStart, yEnd, true);
    }

    private static void AddZone(float x0, float x1, float z0, float z1, float yStart, float yEnd, bool alongX)
    {
        zones.Add(new FloorZone { area = Rect.MinMaxRect(x0, z0, x1, z1), yStart = yStart, yEnd = yEnd, alongX = alongX });
    }

    private static float LocalGroundHeight(float x, float z)
    {
        Vector2 p = new Vector2(x, z);
        for (int i = 0; i < zones.Count; i++)
        {
            FloorZone zone = zones[i];
            if (!zone.area.Contains(p))
            {
                continue;
            }
            float t = zone.alongX
                ? Mathf.InverseLerp(zone.area.xMin, zone.area.xMax, x)
                : Mathf.InverseLerp(zone.area.yMin, zone.area.yMax, z);
            return Mathf.Lerp(zone.yStart, zone.yEnd, t);
        }
        return 0f;
    }

    // 월드 (x, z) → 바닥 높이 (월드)
    private static float GroundHeight(float x, float z)
    {
        return origin.y + LocalGroundHeight(x - origin.x, z - origin.z);
    }
}
