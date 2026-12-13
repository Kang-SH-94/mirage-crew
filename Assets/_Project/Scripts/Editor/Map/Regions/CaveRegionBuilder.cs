// =============================================================================
// CaveRegionBuilder.cs  (에디터 전용)
// 역할: D 어두운 동굴 지역을 만든다. 구불구불 내려가는 굴(입구 방 → 좁은 굴 → 큰 방 → 좁은 굴 → 출구 방).
//       큰 방에서 동쪽으로 막다른 곁굴이 갈라진다 (끝에 보물). 갈림길 벽에는 출구 쪽을 가리키는 분필 화살표와 돌무더기.
//       입구와 출구 천장에는 틈이 뚫려 저녁빛이 내려오고, 출구 틈에는 사다리가 걸쳐 있다.
//       종유석(천장)·석순(벽 밑), 굴러 떨어진 바위, 희미하게 빛나는 버섯, 가시 발판 함정, 보물, 환각 후보 자리.
// 붙이는 곳: 어디에도 붙이지 않는다. RegionContentBuilder.Build(RegionStyle.Cave, ...)가 부른다.
// 시안: 프로젝트 파일 art-mock/region-cave-*.png
//
// 굴 만드는 법 (튜브):
//   중심선(PathPoints)을 부드러운 곡선으로 0.6m마다 나누고, 점마다 가로로 넓적한 타원 고리를 세운다.
//   고리 아래쪽(바닥보다 낮은 부분)은 바닥 높이로 눌러서 평평한 길이 된다. 벽·천장은 노이즈로 울퉁불퉁하게.
//   고리들을 이어 붙이면 안쪽을 보는 굴 하나가 된다. 바닥은 걷기 쉽게 노이즈를 넣지 않는다.
//
// 성능: 굴은 여러 토막(메시)으로 나눠서, 카메라에 안 보이는 토막은 그리지 않게 한다 (화면 밖 잘라내기).
//       조명은 그림자 없는 점 조명만 쓴다. 대원 랜턴이 주된 빛이다.
// 그래픽 규칙 (CLAUDE.md 11번): 풀은 천장 틈 빛이 닿는 곳에만, 바위·석순은 벽 밑에 덩어리로, 길 가운데는 비운다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class CaveRegionBuilder
{
    // 굴 중심선 (기준점 기준, 미터). y = 그 자리 바닥 높이.
    // 평지만 걷지 않게 오르내림을 넣었다: 입구에서 가파르게 내려갔다(-3m) → 큰 방으로 다시 올라가고(+1.5m)
    // → 출구 쪽으로 길게 내려간다(-5m). 가장 가파른 곳은 약 20도 (CharacterController가 오를 수 있는 기울기 안).
    // 곁굴은 큰 방에서 위로 3m 올라가며, 중간에 바위 턱(점프 0.9m)이 있다.
    private static readonly Vector3[] PathPoints =
    {
        new Vector3(0f, 0f, -4f),
        new Vector3(0f, 0f, 2f),       // 입구 방 (천장 틈 아래로 내려왔다)
        new Vector3(0.5f, -3f, 11f),   // 내리막 굴
        new Vector3(6f, -1.5f, 20f),   // 큰 방 (오르막 끝, 빛 버섯, 바위)
        new Vector3(6f, -3.5f, 31f),   // 다시 내리막
        new Vector3(0.5f, -6.5f, 40f), // 출구 방 (사다리)
        new Vector3(0f, -6.5f, 46f),
    };

    // 중심선 점마다 굴 크기 (반지름, 미터). 바닥 폭은 대략 반지름 × 2.
    private static readonly float[] PathRadii = { 3.2f, 3.4f, 2.6f, 4.6f, 2.7f, 3.6f, 3.4f };

    // 곁굴(막다른 길): 큰 방 동쪽 벽에서 갈라져 길게(약 37m) 굽이쳐 올라가다 끝 방에서 끝난다. 끝에는 자주(전부는 아님) 무언가 있다.
    // 2026-12-13 사용자: "갈라지는 굴은 입구가 부자연스럽다, 높이를 맞춰라", "굴이 너무 짧다".
    // 시작 두 점은 큰 방 바닥(-1.5)과 같은 높이로 두어 입구에서 바닥이 뜨거나 갈라진 틈이 생기지 않게 한다.
    // 그 뒤로 천천히 3m 올라가서 끝 방은 큰 방보다 높다 (한 걸음에 0.5m 넘는 턱 없이 비탈로만 오른다).
    private static readonly Vector3[] BranchPoints =
    {
        new Vector3(5f, -1.5f, 21f),
        new Vector3(9.5f, -1.5f, 22f),  // 입구: 큰 방 바닥과 같은 높이
        new Vector3(15f, -1.4f, 24.5f),
        new Vector3(21f, -0.8f, 23f),   // 오르막 시작
        new Vector3(27f, 0.2f, 26f),
        new Vector3(32f, 1.2f, 31f),
        new Vector3(35f, 1.5f, 37f),    // 끝 방 (큰 방보다 3m 높다)
    };
    private static readonly float[] BranchRadii = { 2.4f, 2.3f, 2.1f, 2.0f, 2.3f, 2.2f, 3.2f };

    // 곁굴 끝 내용물을 고르는 씨앗 (CaveBranchEnd). 같은 값이면 같은 맵이다.
    private const int BranchEndSeed = 5;

    private const int RingSides = 32;          // 고리 하나의 점 수. 많을수록 매끈하지만 무겁다
    private const float RingSpacing = 0.6f;    // 고리 사이 거리 (미터)
    private const int RingsPerChunk = 24;      // 토막 하나에 든 고리 수 (약 14m)
    private const float WidthScale = 1.25f;    // 굴을 가로로 넓적하게 (사람이 지나다니는 굴)
    private const float NoiseStrength = 1.1f;  // 벽·천장 울퉁불퉁함 (미터)

    // 천장 틈: 입구 쪽 거리, 출구 쪽 거리 (중심선을 따라 잰 미터), 틈 반지름
    private const float EntranceHoleDistance = 6f;
    private const float ExitHoleDistance = 45f;
    private const float HoleRadius = 1.3f;

    /// <summary>굴 하나 (본굴 또는 곁굴): 중심선을 고르게 나눈 점들과 그 자리의 크기.</summary>
    private class Tunnel
    {
        public string name;
        public readonly List<Vector3> centers = new List<Vector3>();   // 바닥 가운데 점
        public readonly List<Vector3> sides = new List<Vector3>();     // 오른쪽 방향 (수평)
        public readonly List<float> radii = new List<float>();
        public readonly List<float> distances = new List<float>();     // 시작점부터 중심선을 따라 잰 거리
        public Vector3[,] ring;                                          // 고리 점 [고리, 둘레]
    }

    private static Tunnel main;
    private static Tunnel branch;
    private static Vector3[] ceilingHoles; // 일부러 뚫은 천장 구멍 (점검에서 뺀다)

    public static RegionBuildResult Build(Transform parent, Vector3 origin, TestMapMaterials materials)
    {
        RegionMeshKit.ResetCache();
        RegionDeadEnds.Clear();
        RegionDeadEnds.Add("동쪽 곁굴", DeadEndReason.ChalkMarked); // 들머리에 분필 X, 끝에는 자주 보상
        Transform root = new GameObject("Region_Cave").transform;
        root.SetParent(parent, false);
        root.position = origin;

        main = SamplePath("Main", PathPoints, PathRadii, origin);
        branch = SamplePath("Branch", BranchPoints, BranchRadii, origin);
        Vector3 entranceHole = PointAt(main, EntranceHoleDistance, 0f);
        Vector3 exitHole = PointAt(main, ExitHoleDistance - 4f, 0f);
        Vector3[] holes = { entranceHole, exitHole };
        ceilingHoles = holes;

        // 1) 굴 (벽·천장·바닥). 본굴과 곁굴이 만나는 곳은 서로의 벽을 뚫어 이어 준다.
        main.ring = BuildRingPoints(main, branch);
        branch.ring = BuildRingPoints(branch, main);
        BuildTubeMeshes(root, main, branch, holes, materials);
        BuildTubeMeshes(root, branch, main, holes, materials);
        BuildEndPlugs(root, main, true, true, materials);
        BuildEndPlugs(root, branch, false, true, materials); // 곁굴은 끝만 막는다 (시작은 큰 방과 이어짐)

        // 2) 빛: 천장 틈 두 곳, 빛 버섯
        float entranceCeiling = CeilingHeightAt(main, EntranceHoleDistance);
        float exitCeiling = CeilingHeightAt(main, ExitHoleDistance - 4f);
        RegionMeshKit.LightShaft(root, entranceHole, entranceCeiling - entranceHole.y + 1.5f, 1.4f);
        AddShaftMoss(root, entranceHole, materials, 11);
        // 천장 구멍 테두리: 바위 덩어리 고리 + 위로 이어지는 바위 굴뚝 (잘린 천장 면이 종이처럼 보이지 않게)
        BuildHoleRim(root, entranceHole, entranceCeiling, materials, 21);
        // 나가는 구멍은 하늘로 뚫리지 않고 던전 바닥 구멍과 같은 마름돌 테로 닫힌다 (테스트 지적: 올라오기 전후 디자인이 달랐고 아래에서 하늘이 보였다)
        BuildHoleRim(root, exitHole, exitCeiling, materials, 22, CaveShaftCap.ExitShaftHeight);
        CaveShaftCap.Build(root, exitHole, exitCeiling, TestMapMaterials.CreateOrLoad(RegionStyle.Dungeon).cliffRock);
        BuildHoleLadder(root, "ExitLadder", ExitHoleDistance - 4f, exitHole, exitCeiling, materials, true, CaveShaftCap.ExitShaftHeight - 0.5f - 0.4f);
        // 들어온 구멍에도 사다리: 도착한 뒤 돌아보면(올려다보면) "저 구멍으로 내려왔다"가 보인다 (CLAUDE.md 11번).
        // 예전엔 부러진 사다리로 되돌아가기를 막았지만, 여기는 막을 이유가 없다 (2026-12-13 테스트: "되돌아갈 수도 있게 해 줘").
        // 이제 멀쩡한 사다리라 다시 올라가면 캠프 1의 굴로 돌아간다 (통로 상자는 원정 맵이 returnExit에 세운다).
        BuildHoleLadder(root, "EntranceLadder", EntranceHoleDistance, entranceHole, entranceCeiling, materials, true);

        // 3) 바위 장식: 종유석, 석순, 굴러 떨어진 바위 (벽 밑에 덩어리로)
        BuildStalactites(root, main, branch, holes, 5, 26);
        BuildStalactites(root, branch, main, holes, 6, 8);
        BuildWallBaseRocks(root, materials);
        BuildGlowMushrooms(root);

        // 3-1) 길잡이 표지와 숨을 곳
        BuildWayMarkers(root, materials);
        BuildHidingBoulders(root, materials);
        BuildBranchLedge(root, materials);
        BuildBranchMouthStones(root, materials);

        // 4) 놀이 요소
        RegionBuildResult result = new RegionBuildResult
        {
            style = RegionStyle.Cave,
            root = root,
            // 도착 자리는 입구 사다리의 오르내리는 구역(구멍 앞뒤 약 1.8m)에서 몸 반지름 + 여유만큼 떨어뜨린다.
            // 사다리를 오를 수 있게 바꾼 뒤, 예전 자리(1.5m)면 도착하자마자 사다리 구역 안에 서게 된다.
            entrance = PointAt(main, EntranceHoleDistance + 2.8f, 0f),
            // 출구 = 나가는 구멍 바로 아래, 천장 근처. 사다리를 다 올라가야 통로 상자(바닥이 이 높이)에 닿는다.
            exit = new Vector3(exitHole.x, exitCeiling - 0.3f, exitHole.z),
            // 되돌아가기 = 들어온 구멍 바로 아래, 천장 근처 (나가는 구멍과 같은 방식: 사다리를 다 올라가야 닿는다)
            hasReturn = true,
            // 던전에서 되돌아오면 나가는 구멍 사다리 아래, 사다리 구역(구멍 앞뒤 1.6m)을 벗어난 3m 앞에 선다
            hasArrivalFromNext = true,
            arrivalFromNext = PointAt(main, ExitHoleDistance - 4f - 3f, 0f),
            returnExit = new Vector3(entranceHole.x, entranceCeiling - 0.3f, entranceHole.z),
            groundHeight = GroundHeight,
            look = RegionLightingSetup.CreateLook(RegionStyle.Cave, materials),
        };
        result.traps = RegionContentBuilder.BuildSpikeTraps(root, materials,
            new[] { PointAt(main, 13f, 0.3f), PointAt(main, 29f, -0.6f), PointAt(branch, BranchLength() - 6.5f, 0.2f) }, // 곁굴 함정은 끝 방 들머리 (끝이 비어도 놓인다: 아무것도 안 지키는 함정)
            new[] { 10f, 75f, 40f }, true); // 실내: 동굴 바닥 돌 덮개
        // 막다른 곁굴 끝 보물이 가장 비싸다 (우상 조각). 길 위 보물은 싸게.
        // 땅에 놓이는 보물은 여행 중 떨어뜨렸을 법한 것(동전, 주머니, 원석)만 둔다. 우상 조각은 유적 신전에서만 (2026-12-13 테스트 지적).
        // 곁굴 끝 내용물은 CaveBranchEnd가 고른다. 빈 끝이면 그 보물은 큰 방 서쪽 벽 쪽으로 옮겨 보물 개수는 그대로 둔다 (다른 계산이 4개를 기대한다).
        CaveBranchEndKind endKind = CaveBranchEnd.Pick(BranchEndSeed, 0);
        Vector3 endTreasure = endKind == CaveBranchEndKind.Empty ? PointAt(main, 31f, -1.8f) : PointAt(branch, BranchLength() - 3.5f, 0.4f);
        LootKind endLoot = endKind == CaveBranchEndKind.CoinsRemains ? LootKind.OldCoins
            : endKind == CaveBranchEndKind.PouchRemains ? LootKind.ExplorerPouch : LootKind.RoughGem;
        result.treasureKinds = new[] { LootKind.OldCoins, LootKind.RoughGem, LootKind.ExplorerPouch, endLoot };
        result.treasures = RegionContentBuilder.BuildTreasures(root, materials,
            new[] { PointAt(main, 10f, -1.5f), PointAt(main, 26f, -3.0f), PointAt(main, 37f, 1.6f), endTreasure },
            result.treasureKinds);
        result.fakeTrapSpots = RegionContentBuilder.CreateSpots(root, "FakeTrapSpot",
            new[] { PointAt(main, 9f, 0.5f), PointAt(main, 18f, -0.8f), PointAt(main, 33f, 0.4f), PointAt(branch, 5f, -0.4f) });
        result.fakeTreasureSpots = RegionContentBuilder.CreateSpots(root, "FakeTreasureSpot",
            new[] { PointAt(main, 16f, 1.6f), PointAt(main, 23f, -2.6f), PointAt(main, 35f, -1.4f) });
        return result;
    }

    // ------------------------------------------------------------------ 중심선

    // 중심선을 RingSpacing 간격으로 나눈다. 곡선은 Catmull-Rom(점들을 지나가는 부드러운 곡선).
    private static Tunnel SamplePath(string name, Vector3[] points, float[] pointRadii, Vector3 origin)
    {
        Tunnel tunnel = new Tunnel { name = name };
        List<Vector3> centers = tunnel.centers;
        float travelled = 0f;
        for (int s = 0; s < points.Length - 1; s++)
        {
            Vector3 p0 = points[Mathf.Max(0, s - 1)];
            Vector3 p1 = points[s];
            Vector3 p2 = points[s + 1];
            Vector3 p3 = points[Mathf.Min(points.Length - 1, s + 2)];
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(p1, p2) / RingSpacing));
            bool last = s == points.Length - 2;
            for (int k = 0; k < steps + (last ? 1 : 0); k++)
            {
                float t = k / (float)steps;
                Vector3 point = origin + CatmullRom(p0, p1, p2, p3, t);
                if (centers.Count > 0)
                {
                    travelled += Vector3.Distance(point, centers[centers.Count - 1]);
                }
                centers.Add(point);
                tunnel.distances.Add(travelled);
                // 반지름은 부드럽게 (SmoothStep: 끝에서 천천히 바뀐다)
                tunnel.radii.Add(Mathf.Lerp(pointRadii[s], pointRadii[s + 1], Mathf.SmoothStep(0f, 1f, t)));
            }
        }
        // 굴이 향하는 방향의 오른쪽 (수평). 앞뒤 점으로 방향을 잰다.
        for (int i = 0; i < centers.Count; i++)
        {
            Vector3 ahead = centers[Mathf.Min(centers.Count - 1, i + 1)] - centers[Mathf.Max(0, i - 1)];
            ahead.y = 0f;
            tunnel.sides.Add(Vector3.Cross(Vector3.up, ahead.normalized).normalized);
        }
        return tunnel;
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
    }

    /// <summary>
    /// 빛먹이 무리를 태울 꺼진 화로 자리 둘 (바닥 위 점, 월드 좌표). Build 뒤에 MonsterSystemBuilder가 부른다.
    /// 하나는 큰 방으로 올라오는 길 오른쪽(무리를 만나기 전, 쉽게 붙일 수 있게), 하나는 큰 방 서쪽 끝.
    /// 보물(26, -3)·숨을 바위(20.5, -3.6 / 25, 3.6)·돌탑(23.5, -2.6)·곁굴 입구(동쪽 27m쯤)와 2m 넘게 떨어진 벽 쪽 자리다.
    /// </summary>
    public static Vector3[] GetBrazierSpots()
    {
        if (main == null)
        {
            return new Vector3[0];
        }
        return new[] { PointAt(main, 20f, 2.2f), PointAt(main, 29.5f, -2.8f) };
    }

    // 중심선을 따라 distance미터 간 곳에서 오른쪽으로 lateral미터 떨어진 바닥 위 점.
    private static Vector3 PointAt(Tunnel tunnel, float distance, float lateral)
    {
        int i = IndexAt(tunnel, distance);
        Vector3 p = tunnel.centers[i] + tunnel.sides[i] * lateral;
        p.y = tunnel.centers[i].y;
        return p;
    }

    private static int IndexAt(Tunnel tunnel, float distance)
    {
        for (int i = 0; i < tunnel.distances.Count; i++)
        {
            if (tunnel.distances[i] >= distance)
            {
                return i;
            }
        }
        return tunnel.distances.Count - 1;
    }

    // 가장 가까운 중심선 점 번호 (수평 거리)
    private static int NearestIndex(Tunnel tunnel, float x, float z, out float squaredDistance)
    {
        squaredDistance = float.MaxValue;
        int best = 0;
        for (int i = 0; i < tunnel.centers.Count; i++)
        {
            float dx = tunnel.centers[i].x - x, dz = tunnel.centers[i].z - z;
            float d = dx * dx + dz * dz;
            if (d < squaredDistance)
            {
                squaredDistance = d;
                best = i;
            }
        }
        return best;
    }

    // 월드 (x, z)의 바닥 높이: 본굴·곁굴 중 더 가까운 중심선 점의 바닥 높이 (굴 바닥은 가로로 평평하다)
    private static float GroundHeight(float x, float z)
    {
        int a = NearestIndex(main, x, z, out float da);
        int b = NearestIndex(branch, x, z, out float db);
        return da <= db ? main.centers[a].y : branch.centers[b].y;
    }

    // 다른 굴 가까이(그 굴 반지름의 1.0배 안)는 0, 1.8배 밖은 1. 그 사이는 부드럽게.
    private static float JunctionNoiseFade(Tunnel other, Vector3 p)
    {
        int i = NearestIndex(other, p.x, p.z, out float squared);
        float reach = other.radii[i] * WidthScale;
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(reach * 1.0f, reach * 1.8f, Mathf.Sqrt(squared)));
    }

    // 벽 칸을 지울 때 다른 굴 타원을 이만큼(미터) 줄여서 잰다.
    // 벽 칸 크기가 약 0.6m라서, 칸 가운데로만 판단하면 이음매에 반 칸(0.3m)짜리 틈이 생긴다.
    // 0.45m 줄이면 양쪽 벽이 조금씩 겹쳐서(바위 턱처럼) 틈이 남지 않는다.
    private const float JunctionOverlap = 0.45f;

    // 점이 다른 굴 속(벽 안쪽)에 있는지. 두 굴이 만나는 곳에서 서로의 벽을 뚫을 때 쓴다.
    private static bool IsInsideTunnel(Tunnel tunnel, Vector3 p)
    {
        int i = NearestIndex(tunnel, p.x, p.z, out float squared);
        float rx = tunnel.radii[i] * WidthScale - JunctionOverlap;
        float ry = tunnel.radii[i] - JunctionOverlap;
        Vector3 axis = tunnel.centers[i] + Vector3.up * (tunnel.radii[i] * 0.6f);
        float lateral = Mathf.Sqrt(squared);
        float up = p.y - axis.y;
        // 끝점 바깥쪽은 굴 속이 아니다 (곁굴 시작점 뒤쪽 벽은 남긴다)
        if (i == 0 || i == tunnel.centers.Count - 1)
        {
            return false;
        }
        return (lateral / rx) * (lateral / rx) + (up / ry) * (up / ry) < 1f;
    }

    // ------------------------------------------------------------------ 굴 메시

    // 고리 점들 [고리 번호, 둘레 번호]. 둘레 마지막 점(RingSides)은 첫 점과 같은 자리 (텍스처 이음매용).
    private static Vector3[,] BuildRingPoints(Tunnel tunnel, Tunnel other)
    {
        List<Vector3> centers = tunnel.centers;
        List<Vector3> sides = tunnel.sides;
        List<float> radii = tunnel.radii;
        Vector3[,] points = new Vector3[centers.Count, RingSides + 1];
        for (int i = 0; i < centers.Count; i++)
        {
            float rx = radii[i] * WidthScale;
            float ry = radii[i];
            Vector3 floor = centers[i];
            Vector3 axis = floor + Vector3.up * (ry * 0.6f); // 타원 가운데는 바닥보다 위 (아래쪽은 바닥으로 눌린다)
            for (int j = 0; j <= RingSides; j++)
            {
                float a = (j % RingSides) / (float)RingSides * Mathf.PI * 2f; // 0 = 오른쪽 벽, 위로 돌아간다
                Vector3 p = axis + sides[i] * (Mathf.Cos(a) * rx) + Vector3.up * (Mathf.Sin(a) * ry);
                if (p.y <= floor.y)
                {
                    p.y = floor.y; // 바닥: 평평하게 (노이즈 없음 = 걷기 편함)
                }
                else
                {
                    // 벽·천장: 바닥 가까이는 노이즈를 줄여 바닥과 벽이 자연스럽게 만난다
                    float weight = Mathf.Clamp01((p.y - floor.y) / 0.9f);
                    // 두 굴이 만나는 곳 근처는 울퉁불퉁함을 없앤다. 벽 모양이 매끈한 타원이어야 서로의 벽을 잘라 낸 자리가
                    // 정확히 맞물려서 틈(바깥 허공이 보이는 구멍)이 생기지 않는다.
                    weight *= JunctionNoiseFade(other, p);
                    float n = (Mathf.PerlinNoise(p.x * 0.3f + p.y * 0.17f, p.z * 0.3f) - 0.5f) * 2f
                              + (Mathf.PerlinNoise(p.x * 1.1f + 7f, p.z * 1.1f + p.y * 0.9f) - 0.5f) * 0.4f;
                    p += (p - axis).normalized * (n * NoiseStrength * weight);
                    p.y = Mathf.Max(p.y, floor.y);
                }
                points[i, j] = p;
            }
        }
        return points;
    }

    private static void BuildTubeMeshes(Transform root, Tunnel tunnel, Tunnel other, Vector3[] holes, TestMapMaterials materials)
    {
        Vector3[,] ring = tunnel.ring;
        int rings = ring.GetLength(0);
        int cols = RingSides + 1;

        // 1) 점 노멀을 굴 전체에서 한 번에 계산한다. 토막마다 따로 계산하면 토막 경계에 빛 이음매가 보인다.
        Vector3[,] normals = new Vector3[rings, cols];
        for (int i = 0; i < rings - 1; i++)
        {
            for (int j = 0; j < RingSides; j++)
            {
                Vector3 n = Vector3.Cross(ring[i + 1, j] - ring[i, j], ring[i, j + 1] - ring[i, j]);
                normals[i, j] += n; normals[i + 1, j] += n; normals[i, j + 1] += n; normals[i + 1, j + 1] += n;
            }
        }
        for (int i = 0; i < rings; i++)
        {
            // 둘레의 첫 점과 마지막 점은 같은 자리 → 노멀을 합쳐 이음매가 안 보이게
            Vector3 seam = normals[i, 0] + normals[i, RingSides];
            normals[i, 0] = seam; normals[i, RingSides] = seam;
            for (int j = 0; j < cols; j++)
            {
                normals[i, j] = normals[i, j].normalized;
            }
        }

        // 2) 토막마다 메시 하나 (바닥 / 벽 두 칸)
        Transform tube = new GameObject("CaveTube_" + tunnel.name).transform;
        tube.SetParent(root, false);
        int chunk = 0;
        for (int start = 0; start < rings - 1; start += RingsPerChunk)
        {
            int end = Mathf.Min(rings - 1, start + RingsPerChunk);
            Mesh mesh = BuildChunk(tunnel, other, normals, start, end, holes, "CaveTube_" + tunnel.name + "_" + chunk);
            Material[] mats = { materials.path, materials.cliffRock };
            GameObject piece = RegionMeshKit.Place("Chunk_" + chunk, tube, mesh, mats[0], Vector3.zero, Quaternion.identity, RegionMeshKit.ColliderKind.Mesh);
            piece.GetComponent<MeshRenderer>().sharedMaterials = mats;
            chunk++;
        }
    }

    private static Mesh BuildChunk(Tunnel tunnel, Tunnel other, Vector3[,] normals, int start, int end, Vector3[] holes, string name)
    {
        Vector3[,] ring = tunnel.ring;
        List<Vector3> centers = tunnel.centers;
        int cols = RingSides + 1;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> vertexNormals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> floorTriangles = new List<int>();
        List<int> wallTriangles = new List<int>();

        for (int i = start; i <= end; i++)
        {
            float perimeter = Mathf.PI * 2f * tunnel.radii[i] * Mathf.Sqrt((WidthScale * WidthScale + 1f) * 0.5f);
            for (int j = 0; j < cols; j++)
            {
                vertices.Add(ring[i, j]);
                vertexNormals.Add(normals[i, j]);
                // UV: 둘레 방향 / 굴 방향 모두 미터 × 0.25 (4m에 한 번)
                uvs.Add(new Vector2(j / (float)RingSides * perimeter * 0.25f, tunnel.distances[i] * 0.25f));
            }
        }

        for (int i = start; i < end; i++)
        {
            for (int j = 0; j < RingSides; j++)
            {
                Vector3 quadCenter = (ring[i, j] + ring[i + 1, j + 1]) * 0.5f;
                if (IsInHole(quadCenter, centers[i].y, holes))
                {
                    continue; // 천장 틈: 이 칸은 비워 둔다 (위로 하늘이 보인다)
                }
                // 안쪽(굴 속)에서 봤을 때 시계 방향 = 앞면. 그래서 굴 안에서 벽이 보인다.
                bool isFloor = Mathf.Abs(ring[i, j].y - centers[i].y) < 0.01f && Mathf.Abs(ring[i, j + 1].y - centers[i].y) < 0.01f;
                if (isFloor ? IsCoveredByOtherFloor(tunnel, other, quadCenter) : IsInsideTunnel(other, quadCenter))
                {
                    continue; // 다른 굴과 만나는 곳: 벽을 뚫어 이어 준다 (바닥은 아래 규칙)
                }
                int v00 = (i - start) * cols + j;
                int v01 = v00 + 1;
                int v10 = v00 + cols;
                int v11 = v10 + 1;
                List<int> target = isFloor ? floorTriangles : wallTriangles;
                target.Add(v00); target.Add(v10); target.Add(v01);
                target.Add(v01); target.Add(v10); target.Add(v11);
            }
        }

        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetNormals(vertexNormals);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(floorTriangles, 0);
        mesh.SetTriangles(wallTriangles, 1);
        mesh.RecalculateTangents(); // 사진 질감의 노멀맵(울퉁불퉁함)에 필요
        mesh.RecalculateBounds();
        return RegionMeshKit.SaveMesh(mesh);
    }

    // 바닥 칸을 지울지: 본굴 바닥은 절대 지우지 않는다 (구멍이 생기면 떨어진다).
    // 곁굴 바닥은 본굴 바닥이 이미 깔린 자리(본굴 바닥 폭 안, 높이가 비슷한 곳)만 지운다 → 두 바닥이 이어지고 겹쳐 깜빡이지 않는다.
    private static bool IsCoveredByOtherFloor(Tunnel tunnel, Tunnel other, Vector3 p)
    {
        if (tunnel == main)
        {
            return false;
        }
        int i = NearestIndex(other, p.x, p.z, out float squared);
        // 본굴 바닥 반폭: 타원 가운데가 바닥 위 0.6r이라, 바닥 높이에서 타원 폭은 rx × 0.8
        float floorHalfWidth = other.radii[i] * WidthScale * 0.8f - 0.1f;
        return squared < floorHalfWidth * floorHalfWidth && Mathf.Abs(p.y - other.centers[i].y) < 0.4f;
    }

    private static bool IsInHole(Vector3 point, float floorY, Vector3[] holes)
    {
        if (point.y < floorY + 2.5f)
        {
            return false; // 천장만 뚫는다
        }
        for (int h = 0; h < holes.Length; h++)
        {
            float dx = point.x - holes[h].x, dz = point.z - holes[h].z;
            if (dx * dx + dz * dz < HoleRadius * HoleRadius)
            {
                return true;
            }
        }
        return false;
    }

    // 중심선 distance 자리의 천장 높이 (고리 맨 위 점)
    private static float CeilingHeightAt(Tunnel tunnel, float distance)
    {
        return tunnel.ring[IndexAt(tunnel, distance), RingSides / 4].y;
    }

    // 굴 양 끝: 무너진 큰 바위로 막고, 보이지 않는 벽을 세운다.
    private static void BuildEndPlugs(Transform root, Tunnel tunnel, bool plugStart, bool plugEnd, TestMapMaterials materials)
    {
        Transform plugs = new GameObject("EndRockfalls_" + tunnel.name).transform;
        plugs.SetParent(root, false);
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_Big", 2, 0.18f, 61);
        List<Vector3> centers = tunnel.centers;
        List<Vector3> sides = tunnel.sides;
        int[] ends = { 1, centers.Count - 2 };
        for (int e = 0; e < ends.Length; e++)
        {
            if ((e == 0 && !plugStart) || (e == 1 && !plugEnd))
            {
                continue;
            }
            int i = ends[e];
            float r = tunnel.radii[i];
            Vector3 ahead = e == 0 ? -(centers[2] - centers[0]).normalized : (centers[centers.Count - 1] - centers[centers.Count - 3]).normalized;
            for (int k = -1; k <= 1; k++)
            {
                Vector3 p = centers[i] + sides[i] * (k * r * 0.9f) + ahead * 0.6f + Vector3.up * (r * 0.5f);
                GameObject boulder = RegionMeshKit.Place("PlugRock", plugs, rock, materials.boulder, p,
                    Quaternion.Euler(0f, k * 47f + e * 90f, 0f), RegionMeshKit.ColliderKind.None);
                boulder.transform.localScale = new Vector3(r * 1.1f, r * 1.2f, r * 0.9f);
            }
            RegionMeshKit.InvisibleWall(plugs, centers[i] + Vector3.up * r, new Vector3(r * 4f, r * 3f, 1f),
                Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg);
        }
    }

    // ------------------------------------------------------------------ 장식

    // 천장 틈 빛이 닿는 바닥에만 낮은 이끼가 낀다 (지형 규칙: 빛 없는 동굴 바닥엔 식물이 없다).
    // 예전엔 야외 풀 포기를 써서 "동굴인데 여기만 풀밭"으로 보였다 (테스트 지적).
    // 지금은 바닥에 납작하게 붙은 이끼 방석 + 위에서 떨어진 돌 부스러기. 풀잎처럼 서 있는 것은 없다.
    private static void AddShaftMoss(Transform root, Vector3 floorPoint, TestMapMaterials materials, int seed)
    {
        Transform moss = new GameObject("ShaftMoss").transform;
        moss.SetParent(root, false);
        moss.position = floorPoint;
        Mesh cushion = NatureMeshLibrary.GetLumpySphere("Lumpy_CaveMoss", 1, 0.25f, 47);
        Mesh pebble = NatureMeshLibrary.GetLumpySphere("Lumpy_CavePebble", 1, 0.2f, 53);
        Material green = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Region_CaveMoss",
            TestMapMaterials.HexColor("#4E5A3C"), 0.05f, null); // 젖은 바위 위 어두운 이끼색 (빛 받으면 조금 밝아진다)
        System.Random random = new System.Random(seed);
        for (int i = 0; i < 7; i++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = Mathf.Sqrt((float)random.NextDouble()) * 1.1f; // 빛 동그라미 안에만
            Vector3 p = floorPoint + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            // 이끼 방석: 넓고 아주 낮게 (높이 3~5cm). 반은 바닥 속에 묻어 가장자리가 바닥에 스며든다.
            float width = 0.25f + (float)random.NextDouble() * 0.3f;
            GameObject part = RegionMeshKit.Place("Moss", moss, cushion, green, p - Vector3.up * 0.015f,
                Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None, false);
            part.transform.localScale = new Vector3(width, 0.04f + (float)random.NextDouble() * 0.02f, width * 0.8f);
        }
        for (int i = 0; i < 6; i++)
        {
            // 천장 틈에서 떨어진 작은 돌 부스러기 (반쯤 묻힘, 밟고 지나갈 수 있는 크기)
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = 0.3f + (float)random.NextDouble() * 1.0f;
            Vector3 p = floorPoint + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            float size = 0.06f + (float)random.NextDouble() * 0.08f;
            GameObject part = RegionMeshKit.Place("Pebble", moss, pebble, materials.boulder, p - Vector3.up * size * 0.3f,
                Quaternion.Euler((float)random.NextDouble() * 360f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None, false);
            part.transform.localScale = new Vector3(size, size * 0.6f, size * 0.85f);
        }
    }

    // 굴뚝 아래쪽 반지름: 천장을 자른 들쭉날쭉한 가장자리(구멍 반지름 + 사각 반 칸)를 다 덮을 만큼
    private const float ChimneyRadius = HoleRadius + 0.5f;

    // 천장 구멍 테두리. (1) 위로 3.5m 이어지는 울퉁불퉁한 바위 굴뚝 (안·밖 면 모두 있음, 위로 갈수록 넓어져 하늘이 보인다)
    // (2) 구멍 둘레에 천장에 반쯤 박힌 바위 덩어리 고리: 잘린 천장 가장자리와 굴뚝 아래 끝을 가린다.
    private static void BuildHoleRim(Transform root, Vector3 holeFloor, float ceilingY, TestMapMaterials materials, int seed, float chimneyHeight = 3.6f)
    {
        Transform rim = new GameObject("HoleRim").transform;
        rim.SetParent(root, false);
        System.Random random = new System.Random(seed);
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_Big", 2, 0.18f, 61);
        const int rocks = 10;
        for (int k = 0; k < rocks; k++)
        {
            float angle = (k + (float)random.NextDouble() * 0.4f) / rocks * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 below = holeFloor + dir * (ChimneyRadius - 0.1f) + Vector3.up * 1.2f;
            // 그 자리 천장 높이를 실제 메시로 잰다 (아치 모양이라 가장자리는 가운데보다 낮다)
            float y = RegionMeshKit.CastToSurface(below, Vector3.up, 8f, out RaycastHit hit) ? hit.point.y : ceilingY;
            float size = 0.55f + (float)random.NextDouble() * 0.3f;
            GameObject piece = RegionMeshKit.Place("RimRock", rim, rock, materials.cliffRock, new Vector3(below.x, y + 0.08f, below.z),
                Quaternion.Euler((float)random.NextDouble() * 30f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None, false);
            piece.transform.localScale = new Vector3(size * 1.3f, size * 0.7f, size);
        }
        Vector3 chimneyBase = new Vector3(holeFloor.x, ceilingY - 0.5f, holeFloor.z);
        RegionMeshKit.Place("HoleChimney", rim, OrganicMeshKit.Chimney(seed, ChimneyRadius, chimneyHeight), materials.cliffRock,
            chimneyBase, Quaternion.identity, RegionMeshKit.ColliderKind.Mesh);
    }

    // 천장 구멍 사다리: 아래 끝은 바닥 돌 위, 위 끝은 굴뚝 벽에 기대고 말뚝에 밧줄로 묶였다.
    // climbable = false면 보이기만 한다 (들어온 구멍: 뒤를 돌아보면 "저기로 내려왔다"가 보이게).
    private static void BuildHoleLadder(Transform root, string name, float holeDistance, Vector3 holeFloor, float ceilingY, TestMapMaterials materials, bool climbable, float topHeightAboveCeiling = 0.7f)
    {
        Transform ladder = new GameObject(name).transform;
        ladder.SetParent(root, false);
        List<Vector3> sides = main.sides;
        int i = IndexAt(main, holeDistance);
        Vector3 forward = Vector3.Cross(sides[i], Vector3.up).normalized; // 굴이 향하는 쪽 (방향만 쓰므로 부호는 상관없다)
        Vector3 bottom = RegionMeshKit.SnapToFloor(holeFloor - forward * 1.2f);
        // 위 끝: 굴뚝 안쪽 벽(반지름 - 울퉁불퉁함)에 닿는 자리, 천장 위 0.7m
        Vector3 top = new Vector3(holeFloor.x, ceilingY + topHeightAboveCeiling, holeFloor.z) + forward * (ChimneyRadius - 0.3f);
        if (RegionMeshKit.CastToSurface(new Vector3(holeFloor.x, top.y, holeFloor.z), forward, ChimneyRadius + 1f, out RaycastHit wall))
        {
            top = wall.point - forward * 0.08f; // 벽에 기댄다 (레일 두께만큼 띄운다)
        }
        Vector3 up = (top - bottom).normalized;
        float length = Vector3.Distance(bottom, top) + 0.15f; // 레일 끝이 기댄 곳보다 조금 위로 나온다
        Quaternion along = Quaternion.FromToRotation(Vector3.up, up);
        Quaternion across = Quaternion.FromToRotation(Vector3.up, sides[i]);
        Mesh rung = RegionMeshKit.Cylinder(0.03f, 0.03f, 0.5f, 6);
        // 들어온 구멍의 사다리는 오를 수 없다 (지나온 지역으로 돌아가지 않는다). 예전엔 멀쩡한 사다리인데 안 올라가져서
        // "버그"처럼 보였다 (테스트 지적). 이제 아래 절반이 부러져 바닥에 쓰러져 있어 "못 올라가는 이유"가 보인다
        // (CLAUDE.md 11번: 되돌아가기를 막을 때는 보이는 이유를 둔다).
        float startD = climbable ? 0f : length * 0.55f;
        Mesh rail = RegionMeshKit.Cylinder(0.045f, 0.04f, length - startD, 8);
        Mesh peg = RegionMeshKit.Cylinder(0.05f, 0.03f, 0.4f, 6);
        Mesh lash = RegionMeshKit.Cylinder(0.06f, 0.06f, 0.1f, 8);
        Material rope = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Region_Rope",
            TestMapMaterials.HexColor("#8A7656"), 0.05f, null);
        for (int s = -1; s <= 1; s += 2)
        {
            RegionMeshKit.Place("Rail", ladder, rail, materials.plankDark, bottom + up * startD + sides[i] * (s * 0.24f) - Vector3.up * 0.05f, along, RegionMeshKit.ColliderKind.None);
            // 위 끝 고정: 벽에 박은 나무 말뚝 + 레일과 말뚝을 감은 밧줄 매듭 (부러진 사다리도 위 토막은 매달려 있다)
            Vector3 railTop = top + sides[i] * (s * 0.24f);
            RegionMeshKit.Place("WallPeg", ladder, peg, materials.plankDark, railTop + forward * 0.25f + Vector3.up * 0.05f,
                Quaternion.FromToRotation(Vector3.up, -forward), RegionMeshKit.ColliderKind.None, false);
            RegionMeshKit.Place("RopeLash", ladder, lash, rope, railTop - up * 0.05f, along, RegionMeshKit.ColliderKind.None, false);
        }
        if (climbable)
        {
            // 아래 끝 받침돌 두 개 (사다리가 미끄러지지 않게 괸 돌)
            Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject chock = RegionMeshKit.Place("LadderChock", ladder, stone, materials.boulder, bottom + sides[i] * (s * 0.34f) - forward * 0.12f,
                    Quaternion.Euler(0f, s * 50f, 0f), RegionMeshKit.ColliderKind.None, false);
                chock.transform.localScale = new Vector3(0.16f, 0.1f, 0.14f);
            }
        }
        for (float d = 0.35f; d < length - 0.3f; d += 0.35f)
        {
            if (d < startD + 0.1f)
            {
                continue;
            }
            RegionMeshKit.Place("Rung", ladder, rung, materials.plankLight, bottom + up * d - sides[i] * 0.25f, across, RegionMeshKit.ColliderKind.None, false);
        }
        if (!climbable)
        {
            BuildFallenLadderPiece(ladder, bottom, forward, sides[i], startD - 0.15f, materials, rung);
            return;
        }
        // 오르내리는 구역: 사다리 밑에서 구멍 위 0.6m까지. 들어오면 W/S로 오르내린다 (LadderZone, 망루와 같은 방식).
        GameObject zone = new GameObject("LadderZone");
        zone.transform.SetParent(ladder, false);
        Vector3 middle = (bottom + top) * 0.5f;
        float height = top.y - bottom.y + 0.6f;
        zone.transform.SetPositionAndRotation(new Vector3(middle.x, bottom.y + height * 0.5f, middle.z), Quaternion.LookRotation(forward, Vector3.up));
        BoxCollider box = zone.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(1.0f, height, Mathf.Abs(Vector3.Dot(top - bottom, forward)) + 0.8f);
        zone.AddComponent<LadderZone>();
    }

    // 부러져 쓰러진 사다리 아래 토막: 바닥에 비스듬히 눕고, 가로대 두어 개는 빠져 옆에 떨어져 있다.
    private static void BuildFallenLadderPiece(Transform ladder, Vector3 bottom, Vector3 forward, Vector3 side, float pieceLength,
        TestMapMaterials materials, Mesh rung)
    {
        // 사다리 밑동 옆에서 굴 앞쪽으로 쓰러졌다. 바닥에서 레일 반지름만큼 띄운다 (바닥에 얹힘, 뚫지 않음).
        Vector3 lieDirection = (forward * 0.95f + side * 0.2f).normalized; // 굴 길이 방향(구멍 밑 빈 바닥)으로 눕혀 벽을 뚫지 않게
        Vector3 start = bottom + side * 0.35f + Vector3.up * 0.045f;
        Vector3 across = Vector3.Cross(Vector3.up, lieDirection).normalized; // 누운 사다리의 가로 방향 (바닥과 평행)
        Quaternion along = Quaternion.FromToRotation(Vector3.up, lieDirection);
        Mesh rail = RegionMeshKit.Cylinder(0.045f, 0.04f, pieceLength, 8);
        for (int s = -1; s <= 1; s += 2)
        {
            RegionMeshKit.Place("FallenRail", ladder, rail, materials.plankDark, start + across * (s * 0.24f), along, RegionMeshKit.ColliderKind.None);
        }
        Quaternion rungRotation = Quaternion.FromToRotation(Vector3.up, across);
        int index = 0;
        for (float d = 0.35f; d < pieceLength - 0.1f; d += 0.35f, index++)
        {
            if (index == 2)
            {
                continue; // 하나는 빠져서 옆에 굴러가 있다
            }
            RegionMeshKit.Place("FallenRung", ladder, rung, materials.plankLight, start + lieDirection * d - across * 0.25f, rungRotation,
                RegionMeshKit.ColliderKind.None, false);
        }
        Vector3 loose = start + lieDirection * 0.9f + across * 0.7f;
        RegionMeshKit.Place("LooseRung", ladder, rung, materials.plankLight, loose - Vector3.up * 0.015f,
            Quaternion.FromToRotation(Vector3.up, (lieDirection + across * 0.6f).normalized), RegionMeshKit.ColliderKind.None, false);
    }

    // 천장의 종유석: 천장에서 아래로. 틈 근처, 두 굴이 만나는 곳, 양 끝은 비운다. 머리에 닿지 않게 끝은 바닥 위 2.4m보다 높게.
    // 모양은 OrganicMeshKit.Dripstone (뿌리가 천장에 녹아 붙고, 마디와 흘러내린 골이 있는 모양). 큰 것 하나 곁에 작은 것들이 무리 짓는다.
    // 천장 높이는 실제 천장 메시에 광선을 쏘아 잰다 (점 사이 울퉁불퉁한 면에 정확히 붙이려고).
    private static void BuildStalactites(Transform root, Tunnel tunnel, Tunnel other, Vector3[] holes, int seed, int clusterCount)
    {
        Transform group = new GameObject("Stalactites_" + tunnel.name).transform;
        group.SetParent(root, false);
        System.Random random = new System.Random(seed);
        List<Vector3> centers = tunnel.centers;
        for (int c = 0; c < clusterCount; c++)
        {
            int i = 4 + random.Next(centers.Count - 8);
            Vector3 floor = centers[i];
            // 무리 가운데: 굴 가운데에서 옆으로 조금 비켜난 천장
            float lateral = ((float)random.NextDouble() - 0.5f) * tunnel.radii[i] * WidthScale * 0.9f;
            Vector3 clusterBase = floor + tunnel.sides[i] * lateral;
            int pieces = 2 + random.Next(4);
            for (int k = 0; k < pieces; k++)
            {
                Vector3 offset = k == 0 ? Vector3.zero : new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 1.4f;
                Vector3 start = clusterBase + offset + Vector3.up * 1.2f;
                if (IsNearHole(start, holes, HoleRadius + 1.4f) || IsNearJunction(other, start)
                    || !RegionMeshKit.CastToSurface(start, Vector3.up, 12f, out RaycastHit ceiling))
                {
                    continue;
                }
                float room = ceiling.point.y - (floor.y + 2.4f);
                if (room < 0.3f)
                {
                    continue;
                }
                // 무리의 첫째가 가장 크다. 나머지는 작다 (자연에서 큰 종유석 둘레에 작은 것이 자란다).
                float length = Mathf.Min(room, k == 0 ? 0.8f + (float)random.NextDouble() * 1.6f : 0.25f + (float)random.NextDouble() * 0.7f);
                float thickness = length * (0.13f + (float)random.NextDouble() * 0.07f) + 0.04f;
                // 뿌리는 천장 면보다 0.12m 위(바위 속)에서 시작해 떠 보이지 않는다
                GameObject drip = RegionMeshKit.Place("Stalactite", group, OrganicMeshKit.Dripstone(random.Next(8), true), DripstoneMaterial(),
                    ceiling.point + Vector3.up * 0.12f, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None, k == 0);
                drip.transform.localScale = new Vector3(thickness, length + 0.12f, thickness);
                if (k == 0 && length > 1.2f)
                {
                    AddDripMark(group, floor + tunnel.sides[i] * lateral + offset, random); // 큰 종유석 아래 바닥의 젖은 자국
                }
            }
        }
    }

    // 다른 굴과 만나는 곳 근처인지 (그곳은 벽을 잘라 이었으므로 장식을 두지 않는다)
    private static bool IsNearJunction(Tunnel other, Vector3 p)
    {
        int i = NearestIndex(other, p.x, p.z, out float squared);
        float reach = other.radii[i] * WidthScale + 1.0f;
        return squared < reach * reach;
    }

    // 종유석 재질: 굴 벽과 같은 바위 사진 질감에 석회의 밝은 빛을 조금 섞고, 물에 젖어 살짝 번들거린다.
    private static Material DripstoneMaterial()
    {
        return EditorAssetUtility.CreateOrLoadPhotoMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Cave_Dripstone",
            "cave-rock-wall", TestMapMaterials.HexColor("#B8B2A6"), 0.42f, 1f, 1.4f);
    }

    // 큰 종유석 아래 바닥: 떨어진 물이 고인 짙고 번들거리는 얼룩 (바닥에서 5mm 위, 그림자 없음)
    private static void AddDripMark(Transform parent, Vector3 approximateFloor, System.Random random)
    {
        if (!RegionMeshKit.CastToSurface(approximateFloor + Vector3.up * 1.0f, Vector3.down, 3f, out RaycastHit floor))
        {
            return;
        }
        Material wet = EditorAssetUtility.CreateOrLoadPhotoMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Cave_WetPatch",
            "dark-wet-rock", TestMapMaterials.HexColor("#5E5A56"), 0.75f, 1f, 1f);
        float radius = 0.18f + (float)random.NextDouble() * 0.15f;
        GameObject patch = RegionMeshKit.Place("DripMark", parent, OrganicMeshKit.FlatBlob(random.Next(4)), wet,
            floor.point + floor.normal * 0.005f, Quaternion.FromToRotation(Vector3.up, floor.normal), RegionMeshKit.ColliderKind.None, false);
        patch.transform.localScale = new Vector3(radius, 1f, radius * 0.85f);
    }

    private static bool IsNearHole(Vector3 p, Vector3[] holes, float radius)
    {
        for (int h = 0; h < holes.Length; h++)
        {
            float dx = p.x - holes[h].x, dz = p.z - holes[h].z;
            if (dx * dx + dz * dz < radius * radius)
            {
                return true;
            }
        }
        return false;
    }

    // 벽 밑: 석순과 굴러 떨어진 바위를 덩어리로 모은다. 길 가운데(바닥 폭의 가운데 60%)는 비운다.
    private static void BuildWallBaseRocks(Transform root, TestMapMaterials materials)
    {
        Transform group = new GameObject("WallBaseRocks").transform;
        group.SetParent(root, false);
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        System.Random random = new System.Random(9);
        List<Vector3> centers = main.centers;
        List<Vector3> sides = main.sides;
        List<float> radii = main.radii;
        // 큰 방 동쪽(오른쪽, 곁굴 입구)은 비운다: 19~22m 덩어리는 서쪽(왼쪽)에 둔다
        float[] clusterDistances = { 9f, 14f, 19f, 22f, 27f, 34f, 38f };
        float[] clusterSides = { 1f, -1f, -1f, -1f, 1f, -1f, 1f };
        for (int c = 0; c < clusterDistances.Length; c++)
        {
            int i = IndexAt(main, clusterDistances[c]);
            Vector3 anchor = centers[i] + sides[i] * (clusterSides[c] * radii[i] * 0.85f);
            for (int k = 0; k < 4; k++)
            {
                Vector3 p = anchor + new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 1.6f;
                p.y = centers[i].y;
                if (k < 2)
                {
                    // 석순: 바닥에서 위로 자란 돌 (종유석과 같은 모양·재질). 뿌리는 바닥 속 0.1m부터. 부딪히게 둥근 기둥 충돌체.
                    if (!RegionMeshKit.CastToSurface(p + Vector3.up * 1.0f, Vector3.down, 3f, out RaycastHit floorHit))
                    {
                        continue;
                    }
                    float height = 0.5f + (float)random.NextDouble() * 1.3f;
                    float thickness = height * 0.18f + 0.08f;
                    GameObject spike = RegionMeshKit.Place("Stalagmite", group, OrganicMeshKit.Dripstone(random.Next(8), false), DripstoneMaterial(),
                        StalagmiteBase(floorHit.point, thickness), Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None);
                    spike.transform.localScale = new Vector3(thickness, height + 0.1f, thickness);
                    CapsuleCollider capsule = spike.AddComponent<CapsuleCollider>();
                    capsule.radius = 0.7f;            // 메시 기준(배율 전) 값. 굵기 배율이 곱해진다
                    capsule.height = 1f;
                    capsule.center = new Vector3(0f, 0.5f, 0f);
                }
                else
                {
                    // 굴러 떨어진 바위: 반쯤 묻힌다 (뜨지 않게)
                    float size = 0.35f + (float)random.NextDouble() * 0.5f;
                    if (RegionMeshKit.CastToSurface(p + Vector3.up * 1.0f, Vector3.down, 3f, out RaycastHit rockFloor))
                    {
                        p = rockFloor.point;
                    }
                    GameObject boulder = RegionMeshKit.Place("FallenRock", group, rock, materials.boulder, LowestBase(p, size * 0.7f) + Vector3.up * (size * 0.3f),
                        Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None);
                    boulder.transform.localScale = new Vector3(size, size * 0.75f, size * 0.9f);
                    boulder.AddComponent<SphereCollider>().radius = 0.8f;
                }
            }
        }
    }

    // 큰 방 벽 밑의 희미한 빛 버섯: 채도 낮은 청록, 아주 약한 빛 (어둠 속 길잡이). 깜빡이지 않는다.
    private static void BuildGlowMushrooms(Transform root)
    {
        Transform group = new GameObject("GlowMushrooms").transform;
        group.SetParent(root, false);
        Material cap = RegionMeshKit.GlowMaterial("M_Region_GlowMushroom", "#8CC4BA", 0.9f);
        Material stem = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Region_MushroomStem",
            TestMapMaterials.HexColor("#A8A496"), 0.1f, null);
        Mesh capMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_Leaf", 0, 0.1f, 71);
        System.Random random = new System.Random(17);
        List<Vector3> centers = main.centers;
        List<Vector3> sides = main.sides;
        List<float> radii = main.radii;
        float[] clusterDistances = { 17f, 21.5f, 25f };
        for (int c = 0; c < clusterDistances.Length; c++)
        {
            int i = IndexAt(main, clusterDistances[c]);
            float side = c == 1 ? 1f : -1f; // 가운데 덩어리는 곁굴 입구 옆에 (어둠 속 갈림길 길잡이)
            Vector3 anchor = centers[i] + sides[i] * (side * radii[i] * 0.9f);
            for (int k = 0; k < 7; k++)
            {
                Vector3 p = anchor + new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 0.8f;
                p.y = centers[i].y;
                float h = 0.05f + (float)random.NextDouble() * 0.1f;
                RegionMeshKit.Place("Stem", group, RegionMeshKit.Cylinder(0.012f, 0.01f, h, 6), stem, p, Quaternion.identity, RegionMeshKit.ColliderKind.None, false);
                GameObject top = RegionMeshKit.Place("Cap", group, capMesh, cap, p + Vector3.up * h, Quaternion.identity, RegionMeshKit.ColliderKind.None, false);
                top.transform.localScale = new Vector3(0.05f, 0.022f, 0.05f);
            }
            GameObject glow = new GameObject("MushroomGlow");
            glow.transform.SetParent(group, false);
            glow.transform.position = anchor + Vector3.up * 0.3f;
            Light light = glow.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = TestMapMaterials.HexColor("#8CC4BA");
            light.intensity = 0.8f;
            light.range = 3.5f;
            light.shadows = LightShadows.None;
        }
    }

    // ------------------------------------------------------------------ 길잡이 표지와 숨을 곳

    // 앞선 탐험가가 남긴 표지: 벽의 분필 화살표(출구 쪽), 막다른 곁굴 입구의 분필 X, 갈림길 바닥의 돌무더기.
    // 어두워서 랜턴을 가까이 대야 보인다 (길 찾기 재미). 색은 밝은 회백색이지만 빛나지 않는다.
    private static void BuildWayMarkers(Transform root, TestMapMaterials materials)
    {
        Transform group = new GameObject("WayMarkers").transform;
        group.SetParent(root, false);
        Material chalk = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Region_Chalk",
            TestMapMaterials.HexColor("#D6D0C2"), 0f, null);

        // 확실한 안내(출구 쪽 화살표)는 크고 분명하게, 곁굴의 X는 "이미 가 본 막다른 길"이라는 앞선 탐험가의 표시.
        ChalkMark(group, main, 9f, false, chalk, false);   // 입구 방을 나서며: 왼쪽 벽 → 앞으로
        ChalkMark(group, main, 18.5f, false, chalk, false); // 큰 방 갈림길: 왼쪽 벽 → 앞(출구)으로
        ChalkMark(group, main, 31f, true, chalk, false);    // 출구 가는 좁은 굴: 오른쪽 벽 → 앞으로
        ChalkMark(group, branch, 5.5f, false, chalk, true); // 곁굴 들머리(이음매 지나서): 분필 X (막다른 길 표시)

        // 갈림길 바닥 돌무더기 (출구 쪽 길 가장자리)
        Cairn(group, PointAt(main, 23.5f, -2.6f), materials, 3);
        Cairn(group, PointAt(main, 36f, 2.2f), materials, 4);
    }

    // 굴 벽에 분필 표시 하나. rightWall = 오른쪽 벽, cross = X 표시 (아니면 굴 앞쪽을 가리키는 화살표).
    // 굴 가운데 눈높이(바닥 + 1.5m)에서 옆으로 광선을 쏘아 실제 벽 면을 찾고, 획을 짧은 조각으로 나눠
    // 조각마다 다시 벽 면에 붙인다 (울퉁불퉁한 벽에서 획 끝이 떠 보이지 않게). 두 굴이 만나는 곳은 피한다.
    private static void ChalkMark(Transform parent, Tunnel tunnel, float distance, bool rightWall, Material chalk, bool cross)
    {
        Tunnel other = tunnel == main ? branch : main;
        for (int attempt = 0; attempt < 6; attempt++, distance += 0.6f)
        {
            int i = IndexAt(tunnel, distance);
            Vector3 side = tunnel.sides[i] * (rightWall ? 1f : -1f);
            Vector3 eye = tunnel.centers[i] + Vector3.up * 1.5f;
            if (!RegionMeshKit.CastToSurface(eye, side, tunnel.radii[i] * WidthScale * 2f + 1f, out RaycastHit hit)
                || IsNearJunction(other, hit.point) || Mathf.Abs(hit.normal.y) > 0.5f)
            {
                continue; // 벽이 없거나(이음매) 천장·바닥에 맞았으면 조금 앞에서 다시
            }
            Transform mark = new GameObject(cross ? "ChalkCross" : "ChalkArrow").transform;
            mark.SetParent(parent, false);
            Vector3 normal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized; // 표시는 똑바로 선다
            mark.SetPositionAndRotation(hit.point, Quaternion.LookRotation(normal, Vector3.up));
            if (cross)
            {
                AddChalkStroke(mark, chalk, Vector3.zero, 45f, 0.45f);
                AddChalkStroke(mark, chalk, Vector3.zero, -45f, 0.45f);
                return;
            }
            // 화살표가 굴 앞쪽(출구)을 가리키게: 표시의 오른쪽이 앞쪽과 반대면 뒤집는다
            Vector3 forward = Vector3.Cross(tunnel.sides[i], Vector3.up);
            float d = Vector3.Dot(mark.right, forward) >= 0f ? 1f : -1f;
            AddChalkStroke(mark, chalk, Vector3.zero, 0f, 0.7f);                              // 몸통
            AddChalkStroke(mark, chalk, new Vector3(d * 0.25f, 0.075f, 0f), -d * 35f, 0.3f);  // 위 날개
            AddChalkStroke(mark, chalk, new Vector3(d * 0.25f, -0.075f, 0f), d * 35f, 0.3f);  // 아래 날개
            return;
        }
        Debug.LogWarning("[CaveRegionBuilder] 분필 표시를 붙일 벽을 찾지 못했습니다: " + tunnel.name + " " + distance + "m");
    }

    // 획 하나를 10cm 조각으로 나눠, 조각마다 벽 면을 다시 찾아 반쯤 묻어 붙인다 (긁어 칠한 분필 자국처럼).
    private static void AddChalkStroke(Transform mark, Material chalk, Vector3 localPosition, float angle, float length)
    {
        Quaternion rotation = mark.rotation * Quaternion.Euler(0f, 0f, angle);
        Vector3 along = rotation * Vector3.right;
        Vector3 center = mark.TransformPoint(localPosition);
        int pieces = Mathf.Max(2, Mathf.CeilToInt(length / 0.1f));
        float pieceLength = length / pieces;
        Mesh piece = RegionMeshKit.Box(new Vector3(pieceLength + 0.012f, 0.05f, 0.04f));
        for (int k = 0; k < pieces; k++)
        {
            Vector3 p = center + along * ((k + 0.5f) * pieceLength - length * 0.5f);
            // 벽 앞 30cm에서 벽 쪽으로 쏴서 그 자리 벽 면을 찾는다
            if (!RegionMeshKit.CastToSurface(p + mark.forward * 0.3f, -mark.forward, 0.8f, out RaycastHit hit))
            {
                continue;
            }
            // 두께 4cm 중 절반은 벽 속 (벽이 조금 휘어도 뜨지 않는다)
            RegionMeshKit.Place("Stroke", mark, piece, chalk, hit.point, rotation, RegionMeshKit.ColliderKind.None, false);
        }
    }

    // 돌무더기: 큰 돌부터 작은 돌까지 쌓는다. 맨 아래 돌은 바닥에 조금 묻는다.
    private static void Cairn(Transform parent, Vector3 floorPoint, TestMapMaterials materials, int seed)
    {
        Transform cairn = new GameObject("Cairn").transform;
        cairn.SetParent(parent, false);
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        float[] sizes = { 0.34f, 0.26f, 0.2f, 0.13f };
        float y = floorPoint.y - 0.04f;
        System.Random random = new System.Random(seed);
        for (int k = 0; k < sizes.Length; k++)
        {
            float flat = sizes[k] * 0.55f; // 납작한 돌이라 쌓인다
            y += flat;
            Vector3 jitter = new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 0.05f;
            GameObject piece = RegionMeshKit.Place("CairnStone", cairn, stone, materials.boulder, new Vector3(floorPoint.x, y, floorPoint.z) + jitter,
                Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None, k == 0);
            piece.transform.localScale = new Vector3(sizes[k], flat, sizes[k] * 0.9f);
            y += flat * 0.8f; // 다음 돌은 이 돌 위에 살짝 파묻혀 얹힌다
        }
    }

    // 시야가 가려지는 큰 바위: 몰래 함정을 놓거나 남의 배낭을 뒤질 수 있는 구석 (CLAUDE.md 11번: 맵에 숨을 여유).
    private static void BuildHidingBoulders(Transform root, TestMapMaterials materials)
    {
        Transform group = new GameObject("HidingBoulders").transform;
        group.SetParent(root, false);
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_Big", 2, 0.18f, 61);
        Vector3[] spots = { PointAt(main, 20.5f, -3.6f), PointAt(main, 25f, 3.6f), PointAt(branch, 12f, -1.2f) };
        float[] sizes = { 1.7f, 1.5f, 1.3f };
        for (int k = 0; k < spots.Length; k++)
        {
            // 높이 1.9m 안팎: 2m 캐릭터가 뒤에 숨으면 머리만 살짝 보인다. 아래 30%는 바닥에 묻힌다.
            GameObject boulder = RegionMeshKit.Place("HidingBoulder", group, rock, materials.boulder,
                spots[k] + Vector3.up * (sizes[k] * 0.7f), Quaternion.Euler(0f, k * 70f, 0f), RegionMeshKit.ColliderKind.None);
            boulder.transform.localScale = new Vector3(sizes[k] * 1.2f, sizes[k], sizes[k]);
            boulder.AddComponent<SphereCollider>().radius = 0.9f;
        }
    }

    /// <summary>
    /// 자동 점검: 굴 안 여러 자리(1.5m마다)에서 단면 방향으로 광선 16개 + 아래로 1개를 쏜다.
    /// 굴은 닫힌 관이라 모든 광선이 40m 안에서 벽·바닥·천장에 맞아야 한다 (곁굴 쪽으로 간 광선도 곁굴 벽이나 끝 바위에 맞는다).
    /// 맞지 않고 빠져나간 광선 = 메시가 뚫린 곳. 일부러 뚫은 천장 구멍 근처의 위쪽 광선은 뺀다.
    /// RegionSanityCheck가 동굴을 만든 직후 부른다. 돌려주는 값 = 뚫린 곳 수.
    /// </summary>
    public static int CountOpenings()
    {
        if (main == null || branch == null)
        {
            return 0;
        }
        int openings = 0;
        Tunnel[] tunnels = { main, branch };
        for (int t = 0; t < tunnels.Length; t++)
        {
            Tunnel tunnel = tunnels[t];
            float lastChecked = -10f;
            for (int i = 2; i < tunnel.centers.Count - 2; i++)
            {
                if (tunnel.distances[i] - lastChecked < 1.5f)
                {
                    continue;
                }
                lastChecked = tunnel.distances[i];
                Vector3 origin = tunnel.centers[i] + Vector3.up * 1.2f;
                bool nearHole = IsNearHole(origin, ceilingHoles, ChimneyRadius + 1.5f);
                for (int k = 0; k <= 16; k++)
                {
                    Vector3 dir;
                    if (k == 16)
                    {
                        dir = Vector3.down;
                    }
                    else
                    {
                        float a = k / 16f * Mathf.PI * 2f;
                        dir = tunnel.sides[i] * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
                    }
                    if (nearHole && dir.y > 0.2f)
                    {
                        continue; // 일부러 뚫은 천장 구멍
                    }
                    if (!RegionMeshKit.CastToSurface(origin, dir, 40f, out RaycastHit _))
                    {
                        openings++;
                        Debug.LogWarning("  뚫린 곳: " + tunnel.name + " " + tunnel.distances[i].ToString("F1") + "m, 방향 " + dir.ToString("F1"));
                    }
                }
            }
        }
        return openings;
    }

    // 곁굴 중심선 전체 길이 (미터)
    private static float BranchLength()
    {
        return branch.distances[branch.distances.Count - 1];
    }

    // 갈라지는 입구 바닥에 떨어진 작은 돌 몇 개. 바위로 입구 테두리를 두르면 인위적이라는 지적(2026-12-13) 때문에
    // 벽은 그대로 휘어 이어지게 두고, 돌은 바닥에만 몇 개 흩어 둔다 (무리 짓지 않고 길 한가운데는 비운다).
    private static void BuildBranchMouthStones(Transform root, TestMapMaterials materials)
    {
        Transform group = new GameObject("BranchMouthStones").transform;
        group.SetParent(root, false);
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_CavePebble", 1, 0.2f, 53);
        float[] distances = { 3.2f, 4.4f, 5.6f, 6.4f };
        float[] laterals = { 1.5f, -1.6f, 1.8f, -1.2f };
        float[] sizes = { 0.22f, 0.3f, 0.16f, 0.26f };
        for (int k = 0; k < distances.Length; k++)
        {
            Vector3 p = RegionMeshKit.SnapToFloor(PointAt(branch, distances[k], laterals[k]));
            GameObject part = RegionMeshKit.Place("MouthStone", group, stone, materials.boulder, p - Vector3.up * sizes[k] * 0.25f,
                Quaternion.Euler(k * 70f, k * 113f, k * 31f), RegionMeshKit.ColliderKind.None, false);
            part.transform.localScale = new Vector3(sizes[k], sizes[k] * 0.6f, sizes[k] * 0.85f); // 무릎 아래 크기라 밟고 지나간다
        }
    }

    // 곁굴 오르막 중간의 바위 턱: 윗면이 평평한 큰 바위 두 개를 계단처럼 (0.45m, 0.9m). 점프로 오른다 (점프 높이 1.2m 안).
    // 굴 바닥 자체는 비탈이라 걸어서도 오를 수 있지만, 턱이 있으면 "기어오르는" 느낌이 난다.
    // 예전에는 평평한 상자였는데, 비탈 위에서 한쪽 끝이 떠서 "공중에 걸친 판"으로 보였다 (테스트 지적).
    // 이제는 울퉁불퉁한 바위(굴 벽과 같은 질감)를 앞·뒤 바닥 중 낮은 쪽보다 더 아래까지 묻고, 발 딛는 면은 보이지 않는 상자 충돌체로 평평하게 한다.
    private static void BuildBranchLedge(Transform root, TestMapMaterials materials)
    {
        Transform group = new GameObject("BranchLedge").transform;
        group.SetParent(root, false);
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_Big", 2, 0.18f, 61);
        float[] distances = { 21.5f, 22.7f }; // 곁굴이 오르기 시작하는 곳 (입구 쪽은 큰 방과 같은 높이라 턱이 없다)
        float[] heights = { 0.45f, 0.9f };
        for (int k = 0; k < distances.Length; k++)
        {
            int i = IndexAt(branch, distances[k]);
            Vector3 forward = Vector3.Cross(branch.sides[i], Vector3.up).normalized;
            Quaternion facing = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 p = RegionMeshKit.SnapToFloor(PointAt(branch, distances[k], 0f));
            // 앞·뒤 끝 바닥 높이 중 낮은 쪽 (비탈이라 다르다)
            float lowFloor = Mathf.Min(RegionMeshKit.SnapToFloor(p - forward * 0.55f).y, RegionMeshKit.SnapToFloor(p + forward * 0.55f).y);
            float topY = p.y + heights[k];
            float halfWidth = branch.radii[i] * WidthScale * 0.8f; // 굴 바닥 폭을 거의 다 막는다 (끝은 벽 속에 묻힌다)
            float halfHeight = (topY - (lowFloor - 0.25f)) * 0.5f;
            GameObject ledge = RegionMeshKit.Place("LedgeRock", group, rock, materials.cliffRock,
                new Vector3(p.x, topY - halfHeight + 0.04f, p.z), facing * Quaternion.Euler(0f, k * 40f, 0f), RegionMeshKit.ColliderKind.None);
            // 둥근 바위의 꼭대기를 조금 눌러 평평하게 보이도록 위아래로 납작하게, 앞뒤로 두껍게
            ledge.transform.localScale = new Vector3(halfWidth, halfHeight, 0.75f);
            // 발 딛는 면: 바위 윗면 높이의 평평한 상자 (바위 모양보다 조금 작게, 모서리에서 미끄러지지 않게)
            GameObject step = new GameObject("LedgeStep");
            step.transform.SetParent(group, false);
            step.transform.SetPositionAndRotation(new Vector3(p.x, (topY + lowFloor - 0.25f) * 0.5f, p.z), facing);
            step.AddComponent<BoxCollider>().size = new Vector3(halfWidth * 1.7f, topY - (lowFloor - 0.25f), 1.1f);
        }
    }

    // 석순 밑동 자리: 밑면 둘레에서 가장 낮은 바닥보다 0.1m 아래 (비탈에서도 밑동이 뜨지 않게, RegionMeshKit.LowestFloorUnder)
    private static Vector3 StalagmiteBase(Vector3 floorPoint, float thickness)
    {
        return LowestBase(floorPoint, thickness) - Vector3.up * 0.1f;
    }

    // floorPoint 둘레 radius 안에서 가장 낮은 바닥 높이로 내린 자리
    private static Vector3 LowestBase(Vector3 floorPoint, float radius)
    {
        if (RegionMeshKit.LowestFloorUnder(floorPoint, radius, out float lowest))
        {
            floorPoint.y = Mathf.Min(floorPoint.y, lowest);
        }
        return floorPoint;
    }
}
