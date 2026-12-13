// =============================================================================
// ExpeditionCampSiteBuilder.cs  (에디터 전용)
// 역할: 15분 원정 맵의 "목적지 캠프" 한 곳을 만든다. 지역 하나를 끝내고 모두 모여 쉬고, 투표하고, 출발을 정하는 곳.
//       길 중간의 보통 야영지와 확실히 다르게 보이도록 (CLAUDE.md 11번):
//         - 땅: 지름 약 22m의 평평한 빈터를 자연 암벽(협곡 절벽과 같은 사암 질감)이 둘러싼다. 벽 높이는 방향마다 조금씩 다르다.
//         - 가운데: 돌을 깐 둥근 광장 + 둘레의 선돌 8개 + 캠프(모닥불, 통나무 의자 8개, 투표 돌판, 천막) = CampBuilder
//         - 봉화: 돌을 쌓은 높은 기둥 위의 불 그릇. 멀리서도 "저기가 목적지"로 보인다.
//         - 남쪽: 앞 지역에서 건너와 걸어 나오는 굴 (돌아보면 무너진 굴 = 지나온 길)
//         - 북쪽: 다음 지역으로 가는 길. 나무 문(출발 전엔 닫힘)과 길 끝의 굴 입구(등불 기둥, 깃발)
// 붙이는 곳: 어디에도 붙이지 않는다. ExpeditionMapBuilder가 불러 쓴다.
//
// 좌표: origin = 빈터 가운데 바닥. 북쪽 = +Z. 땅 높이 공식(GetHeight)은 지형 메시와 캠프 물건 놓기에 같이 쓴다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class ExpeditionCampSiteBuilder
{
    // ---- 크기 (미터). 캐릭터 키 약 1.85m, 점프 높이 1.2m 기준 ----
    private const float FlatRadius = 11f;     // 평평한 빈터 반지름 (8명이 둘러앉고도 남는다)
    private const float WallWidth = 2.6f;     // 빈터 끝에서 암벽 위까지의 거리 (짧을수록 가파르다)
    private const float RimHeight = 7f;       // 암벽 평균 높이. 걸어서 못 넘는다
    private const float GridHalfSize = 22f;   // 지형 메시 절반 크기
    private const float GridStep = 0.75f;     // 지형 점 간격 (암벽 모양이 각지지 않을 만큼)
    private const float TrailHalfWidth = 2f;  // 남북 길의 절반 폭
    private const float GateZ = 11.5f;        // 나무 문 위치 (빈터 끝)
    private const float MouthZ = 16.5f;       // 남북 굴 입구 위치 (빈터 가운데에서의 거리)
    private const float MouthDepth = 6f;      // 굴 길이
    private const float SteepNormalY = 0.75f; // 이보다 가파른 면은 암벽 질감

    private const float PlazaRadius = 4.6f;       // 돌 깐 광장 반지름 (모닥불 기준)
    private const float StandingStoneRadius = 7f; // 선돌이 서는 원의 반지름

    private readonly TestMapMaterials materials;
    private readonly Vector3 origin;
    private readonly System.Random random;
    private readonly float wallPhase;  // 암벽 모양을 캠프마다 다르게 하는 값
    private Mesh rockMesh;

    // ---- 만든 뒤 원정 맵이 연결할 것들 ----
    public Vector2 CampCenter { get; private set; }     // CampBuilder 기준점 (월드 x, z)
    public Vector3 GatherCenter { get; private set; }   // 모이는 곳 중심 = 모닥불 (월드)
    public Transform ArrivalPoint { get; private set; } // 앞 지역에서 건너와 서는 자리 (남쪽 굴 안, 북쪽을 본다)
    public KnotFence ForwardFence { get; private set; }  // 출구 매듭 울타리. 모두 모여 출발하면 매듭을 풀 수 있다
    public Transform PassageTrigger { get; private set; } // 북쪽 굴 안 통로 (RegionPassage를 붙일 Trigger 상자)
    public Transform ReturnPoint { get; private set; }    // 다음 지역에서 되돌아오면 서는 자리 (북쪽 굴 입구 안쪽, 캠프를 본다)

    public ExpeditionCampSiteBuilder(TestMapMaterials materials, Vector3 origin, int seed)
    {
        this.materials = materials;
        this.origin = origin;
        random = new System.Random(seed);
        wallPhase = (float)random.NextDouble() * 10f;
    }

    /// <summary>월드 (x, z)의 땅 높이. 빈터는 평평하고, 둘레는 암벽, 남북 길만 굴 입구까지 평평하게 뚫려 있다.</summary>
    public float GetHeight(float x, float z)
    {
        float localX = x - origin.x;
        float localZ = z - origin.z;
        float distance = Mathf.Sqrt(localX * localX + localZ * localZ);
        float angle = Mathf.Atan2(localX, localZ);

        // 방향마다 암벽이 시작하는 거리와 높이를 조금씩 다르게 (둥근 그릇이 아니라 자연 암벽처럼).
        // 사인 두 개를 섞은 단순한 모양이라 같은 값이면 늘 같은 땅이 나온다.
        float wallStart = FlatRadius + 0.7f * Mathf.Sin(angle * 3f + wallPhase) + 0.4f * Mathf.Sin(angle * 7f + wallPhase * 2f);
        float height = RimHeight + 1.4f * Mathf.Sin(angle * 4f + wallPhase * 1.7f) + 0.6f * Mathf.Sin(angle * 11f + wallPhase);
        // 암벽: 아래는 거의 수직, 위로 갈수록 살짝 눕는다 (깎아지른 사암 벽). 0.3m 높이의 바닥 턱부터 시작.
        float t = Mathf.Clamp01((distance - wallStart) / WallWidth);
        float rim = Mathf.Pow(t, 0.55f) * height;

        // 남북 길: 굴 끝(MouthZ + MouthDepth)까지 평평하게 뚫는다. 굴 바위(PassageMouthBuilder)가 이 골을 덮는다.
        // (예전엔 굴 입구 1m 뒤에서 암벽 높이로 솟아, 땅이 굴 속을 꽉 채웠다. 그래서 북쪽 굴 안의 통로 상자에
        //  닿을 수 없었고, 남쪽 굴 안 도착 자리는 땅속이었다 → 테스트 지적 "다음 지역 넘어가는 쪽 버그")
        float along = Mathf.Abs(localZ);
        float trailEnd = MouthZ + MouthDepth;
        if (along < trailEnd + 1f)
        {
            float across = 1f - Mathf.InverseLerp(TrailHalfWidth, TrailHalfWidth + 0.6f, Mathf.Abs(localX));
            float lengthwise = 1f - Mathf.InverseLerp(trailEnd, trailEnd + 1f, along);
            rim *= 1f - across * lengthwise;
        }
        // 북쪽(떠나는) 굴은 안쪽에서 땅속으로 내려간다: 굴 밑 땅을 같이 판다 (PassageMouthBuilder.FloorDrop)
        // 굴 끝 뒤 0.5m(지형 칸 하나)까지 판다: 덜 파면 칸 사이 비스듬한 땅이 굴 끝 바닥을 뚫고 올라온다. 그 뒤는 바위 어깨가 덮는다.
        if (localZ > MouthZ && localZ < MouthZ + MouthDepth + 0.5f && Mathf.Abs(localX) < PassageMouthBuilder.CutHalfWidth)
        {
            float drop = PassageMouthBuilder.FloorDrop(Mathf.Clamp01((localZ - MouthZ) / MouthDepth));
            if (drop > 0f)
            {
                return origin.y + Mathf.Min(rim, -drop - 0.08f);
            }
        }
        // 북쪽 굴 끝에서 왼쪽으로 꺾여 더 내려가는 굴(PassageMouthDeepBend) 밑도 판다 (뒤 산 비탈이 꺾인 굴 안을 가로지르지 않게)
        if (PassageMouthDeepBend.TryGetFloor(localX, localZ - MouthZ, MouthDepth, -1f, out float bendFloor))
        {
            return origin.y + Mathf.Min(rim, bendFloor);
        }
        return origin.y + rim;
    }

    /// <summary>
    /// 보호할 길 (ProtectedZoneCheck가 사람 몸으로 걸어 본다): 지역 이동 굴은 진행에 꼭 필요한 길이라 아무것도 막으면 안 된다.
    ///   - 남쪽 도착 굴 입구 안쪽 → 빈터 끝 (무너진 돌은 굴 더 안쪽이라 넣지 않는다)
    ///   - 매듭 문 바로 뒤 → 북쪽 떠나는 굴 안 통로 상자 (닫힌 문은 막이라 넣지 않는다)
    /// 2026-12-13 테스트: 굴 뒤 받침 바위가 떠나는 굴 안을 채워 구석으로만 들어갈 수 있었는데, 캠프 길이 검사 목록에 없어 못 잡았다.
    /// </summary>
    public ProtectedZoneCheck.Route[] ProtectedRoutes(string label)
    {
        return new[]
        {
            new ProtectedZoneCheck.Route
            {
                name = label + " 도착 굴",
                points = new[] { World(0f, -(MouthZ + 0.5f)), World(0f, -(FlatRadius - 1.5f)) },
                halfWidth = 1.2f,
            },
            new ProtectedZoneCheck.Route
            {
                name = label + " 떠나는 굴",
                points = new[] { World(0f, GateZ + 1f), World(0f, MouthZ + MouthDepth * 0.6f) },
                halfWidth = 1.2f,
            },
        };
    }

    // 캠프 기준(빈터 가운데)의 x, z를 월드 x, z로
    private Vector2 World(float localX, float localZ)
    {
        return new Vector2(origin.x + localX, origin.z + localZ);
    }

    public void Build(Transform parent, string name)
    {
        rockMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        Transform site = new GameObject(name).transform;
        site.SetParent(parent, false);

        BuildGround(site, name);
        BuildWallBaseRocks(site);

        // 캠프: 모닥불이 빈터 가운데 오도록 캠프 기준점을 옮긴다
        Vector2 middle = new Vector2(origin.x, origin.z);
        CampCenter = middle - CampBuilder.FireCenter(Vector2.zero);
        new CampBuilder(materials, GetHeight).Build(site, CampCenter);
        GatherCenter = new Vector3(middle.x, origin.y, middle.y);
        BuildPlaza(site);
        BuildBeacon(site);

        // 남쪽: 앞 지역에서 걸어 나오는 굴 (굴 안쪽은 무너져 있다). 북쪽 굴과 같은 모양이라 "저 굴로 왔다"가 읽힌다.
        PassageMouthBuilder.Result arrival = PassageMouthBuilder.Build(site, "ArrivalMouth", MouthRole.Arrival,
            origin + new Vector3(0f, 0f, -MouthZ), 180f, materials, materials.cliffRock, 4.4f, 8f, MouthDepth, 11);
        ArrivalPoint = arrival.arrivalPoint;

        BuildGate(site);
        PassageMouthBuilder.Result departure = PassageMouthBuilder.Build(site, "DepartureMouth", MouthRole.Departure,
            origin + new Vector3(0f, 0f, MouthZ), 0f, materials, materials.cliffRock, 4.4f, 8f, MouthDepth, 12);
        PassageTrigger = departure.passageTrigger;
        ReturnPoint = departure.returnPoint;

        NatureDecorator.MarkStatic(site.gameObject);
    }

    // ---------------------------------------------------------------- 땅

    // 격자 지형 메시. 평평한 곳은 흙길 질감(칸 0), 가파른 암벽은 사암 절벽 질감(칸 1).
    // 암벽 삼각형은 점을 따로 떼어 옆에서 비추는 UV를 준다 (위에서 비추면 질감이 세로로 길게 늘어난다).
    private void BuildGround(Transform site, string name)
    {
        int count = Mathf.RoundToInt(GridHalfSize * 2f / GridStep) + 1;
        Vector3[] grid = new Vector3[count * count];
        for (int z = 0; z < count; z++)
        {
            for (int x = 0; x < count; x++)
            {
                float localX = -GridHalfSize + x * GridStep;
                float localZ = -GridHalfSize + z * GridStep;
                grid[z * count + x] = new Vector3(localX, GetHeight(origin.x + localX, origin.z + localZ) - origin.y, localZ);
            }
        }

        List<Vector3> vertices = new List<Vector3>(grid);
        List<Vector2> uvs = new List<Vector2>(grid.Length);
        for (int i = 0; i < grid.Length; i++)
        {
            uvs.Add(new Vector2(grid[i].x, grid[i].z) * 0.25f); // 4m마다 질감 반복
        }
        List<int> floorTriangles = new List<int>();
        List<int> wallTriangles = new List<int>();
        for (int z = 0; z < count - 1; z++)
        {
            for (int x = 0; x < count - 1; x++)
            {
                int a = z * count + x;
                int b = a + 1;
                int c = a + count;
                int d = c + 1;
                // 위에서 봤을 때 시계 방향 = 위를 보는 면
                AddGroundTriangle(grid, vertices, uvs, floorTriangles, wallTriangles, a, c, b);
                AddGroundTriangle(grid, vertices, uvs, floorTriangles, wallTriangles, b, c, d);
            }
        }

        Mesh mesh = new Mesh { name = "CampSiteGround_" + name };
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; // 점이 65,535개를 넘을 수 있다
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(floorTriangles, 0);
        mesh.SetTriangles(wallTriangles, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents(); // 사진 질감의 노멀맵이 보이려면 필요하다
        mesh = EditorAssetUtility.SaveOrLoadMesh(ProceduralMeshLibrary.MeshFolder, mesh);

        GameObject ground = NatureDecorator.CreateMeshObject("Ground", site, mesh, materials.path, origin, Quaternion.identity, Vector3.one);
        ground.GetComponent<MeshRenderer>().sharedMaterials = new[] { materials.path, materials.cliffRock };
        ground.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    private static void AddGroundTriangle(Vector3[] grid, List<Vector3> vertices, List<Vector2> uvs,
        List<int> floor, List<int> wall, int a, int b, int c)
    {
        Vector3 pa = grid[a], pb = grid[b], pc = grid[c];
        Vector3 normal = Vector3.Cross(pb - pa, pc - pa).normalized;
        if (normal.y >= SteepNormalY)
        {
            floor.Add(a);
            floor.Add(b);
            floor.Add(c);
            return;
        }
        // 암벽: 점을 따로 만든다 (면이 각지게 보이는 것이 깎아지른 바위 느낌에 어울린다)
        bool facesX = Mathf.Abs(normal.x) > Mathf.Abs(normal.z);
        Vector3[] points = { pa, pb, pc };
        for (int k = 0; k < 3; k++)
        {
            Vector3 p = points[k];
            wall.Add(vertices.Count);
            vertices.Add(p);
            uvs.Add((facesX ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) * 0.25f);
        }
    }

    // 암벽 밑동에 떨어져 쌓인 바위 덩어리 (높이 맵만 있으면 벽이 회반죽처럼 보인다).
    // 평평한 바닥 끝에 놓고, 서로 겹치지 않게 간격을 재며, 길 자리는 비운다 (CLAUDE.md 11번: 메시끼리 뚫지 않는다).
    private void BuildWallBaseRocks(Transform site)
    {
        Transform rocks = new GameObject("WallBaseRocks").transform;
        rocks.SetParent(site, false);
        List<Vector3> placed = new List<Vector3>(); // (x, z, 반지름)
        for (int attempt = 0; attempt < 40 && placed.Count < 10; attempt++)
        {
            float angle = NextRange(0f, Mathf.PI * 2f);
            float x = Mathf.Sin(angle);
            float z = Mathf.Cos(angle);
            // 길(남북) 쪽은 비운다
            if (Mathf.Abs(x * FlatRadius) < TrailHalfWidth + 2.5f)
            {
                continue;
            }
            float size = NextRange(0.7f, 1.3f);
            // 바닥 끝 바로 안쪽 (벽에 거의 닿게)
            float wallStart = FindWallStart(x, z);
            float radius = wallStart - size * 0.55f;
            Vector3 candidate = new Vector3(x * radius, z * radius, size * 0.6f);
            if (Overlaps(placed, candidate))
            {
                continue;
            }
            placed.Add(candidate);
            float ground = GetHeight(origin.x + candidate.x, origin.z + candidate.y);
            GameObject baseRock = NatureDecorator.CreateMeshObject("BaseRock", rocks, rockMesh, materials.boulder,
                new Vector3(origin.x + candidate.x, ground + size * 0.25f, origin.z + candidate.y),
                Quaternion.Euler(NextRange(-8f, 8f), NextRange(0f, 360f), NextRange(-8f, 8f)),
                new Vector3(size * 1.3f, size * 0.8f, size * 1.1f));
            NatureDecorator.AddSolidCollider(baseRock); // 무릎보다 큰 바위는 안 뚫린다
        }
    }

    // 이 방향에서 땅이 올라가기 시작하는 거리 (빈터 끝)
    private float FindWallStart(float directionX, float directionZ)
    {
        for (float r = FlatRadius - 1.5f; r < FlatRadius + 3f; r += 0.1f)
        {
            if (GetHeight(origin.x + directionX * r, origin.z + directionZ * r) - origin.y > 0.05f)
            {
                return r;
            }
        }
        return FlatRadius;
    }

    // 둥근 물건끼리 겹치는지: 중심 거리 < 반지름 합이면 겹친다. (Vector3를 (x, z, 반지름) 묶음으로 쓴다)
    private static bool Overlaps(List<Vector3> placed, Vector3 candidate)
    {
        for (int i = 0; i < placed.Count; i++)
        {
            float dx = placed[i].x - candidate.x;
            float dz = placed[i].y - candidate.y;
            float minDistance = placed[i].z + candidate.z;
            if (dx * dx + dz * dz < minDistance * minDistance)
            {
                return true;
            }
        }
        return false;
    }

    // ---------------------------------------------------------------- 목적지 표시: 돌 광장, 선돌, 봉화

    // 모닥불 둘레의 둥근 돌바닥 + 바깥 둘레 선돌 8개. 선돌은 남북 길 방향을 비우고 의자 사이 방향에 선다.
    private void BuildPlaza(Transform site)
    {
        Transform plaza = new GameObject("Plaza").transform;
        plaza.SetParent(site, false);
        Vector3 fire = GatherCenter;

        // 돌바닥: 아주 납작한 원기둥 (땅 위 2cm). 충돌체는 땅이 맡는다.
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        floor.name = "PlazaStones";
        floor.transform.SetParent(plaza, false);
        floor.transform.position = fire + new Vector3(0f, 0.02f, 0f);
        floor.transform.localScale = new Vector3(PlazaRadius * 2f, 0.02f, PlazaRadius * 2f);
        floor.GetComponent<MeshRenderer>().sharedMaterial = materials.boulder;
        Object.DestroyImmediate(floor.GetComponent<Collider>());
        // 광장 테두리 돌: 작은 돌을 원으로 (서로 겹치지 않게 간격 1.1m)
        int edgeCount = Mathf.RoundToInt(Mathf.PI * 2f * PlazaRadius / 1.1f);
        // 천막·상자 자리와 겹치는 테두리 돌은 뺀다 (CampBuilder가 놓는 자리 기준)
        Vector2 tent = CampCenter + CampBuilder.TentOffset;
        Vector2 crates = CampCenter + CampBuilder.CrateOffset;
        for (int i = 0; i < edgeCount; i++)
        {
            float angle = i * Mathf.PI * 2f / edgeCount;
            Vector3 p = fire + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * PlazaRadius;
            Vector2 flat = new Vector2(p.x, p.z);
            if (Vector2.Distance(flat, tent) < 2.6f || Vector2.Distance(flat, crates) < 1.5f)
            {
                continue;
            }
            NatureDecorator.CreateMeshObject("PlazaEdge", plaza, rockMesh, materials.boulder,
                p + new Vector3(0f, 0.04f, 0f), Quaternion.Euler(0f, i * 37f, 0f), new Vector3(0.55f, 0.18f, 0.45f));
        }

        // 선돌: 키 1.7~2.4m, 아래 0.3m는 땅에 박는다. 8개 = 최대 인원 수.
        for (int i = 0; i < 8; i++)
        {
            float angle = (i + 0.5f) * Mathf.PI * 2f / 8f;
            float height = NextRange(1.7f, 2.4f);
            Vector3 p = fire + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * StandingStoneRadius;
            GameObject stone = NatureDecorator.CreateMeshObject("StandingStone", plaza, rockMesh, materials.cliffRock,
                p + new Vector3(0f, height * 0.5f - 0.3f, 0f), Quaternion.Euler(NextRange(-4f, 4f), angle * Mathf.Rad2Deg, NextRange(-4f, 4f)),
                new Vector3(0.75f, height, 0.5f));
            CapsuleCollider body = stone.AddComponent<CapsuleCollider>();
            body.radius = 0.4f;
            body.height = 2f;
        }
    }

    // 봉화: 납작한 돌을 쌓은 기둥(약 3.8m) 위에 세 발 쇠 화로와 장작불. 따뜻한 점 조명 (그림자 없음, 깜빡임 없음).
    // 남쪽 굴에서 나오자마자 정면 오른쪽 위에 보이도록 광장 북동쪽에 둔다.
    private void BuildBeacon(Transform site)
    {
        Transform beacon = new GameObject("Beacon").transform;
        beacon.SetParent(site, false);
        beacon.position = GatherCenter + new Vector3(5.6f, 0f, 5.2f);

        float y = -0.2f; // 맨 아래 돌은 땅에 조금 박는다
        for (int i = 0; i < 6; i++)
        {
            float width = 1.3f - i * 0.1f;
            float thickness = 0.62f;
            NatureDecorator.CreateMeshObject("BeaconStone", beacon, rockMesh, materials.cliffRock,
                new Vector3(0f, y + thickness * 0.5f, 0f), Quaternion.Euler(0f, i * 47f, 0f),
                new Vector3(width, thickness, width * 0.9f), local: true);
            y += thickness * 0.85f; // 돌끼리 조금 겹쳐 눌러 앉은 듯이 (위아래로만 겹친다)
        }
        CapsuleCollider pillar = beacon.gameObject.AddComponent<CapsuleCollider>();
        pillar.center = new Vector3(0f, y * 0.5f, 0f);
        pillar.height = y;
        pillar.radius = 0.6f;

        // 쇠 화로 + 진짜 불 (장작, 숯, 불꽃, 불티, 연기). 예전엔 빛나는 공 하나라 "알"처럼 보였다 (테스트 지적).
        // 연기는 멀리서도 "저기가 목적지 캠프"로 보이게 해 준다.
        FireBuilder.BuildBrazier(beacon, new Vector3(0f, y - 0.05f, 0f), materials, 3f, 16f);
    }

    // ---------------------------------------------------------------- 출발 문과 길 끝 입구

    // 출구 문: 밧줄 매듭으로 묶은 나무 울타리 문 (FenceBuilder.BuildKnot). 예전 통나무 문은 저절로 사라져서
    // 사용자가 "못 넘는 나무"로만 느꼈다. 이제 모두 모여 출발한 뒤 누군가 E를 길게 눌러 매듭을 풀어야 열린다.
    // 사람은 남쪽(모닥불)에서 다가오므로 울타리 앞(+Z)이 남쪽을 보게 180도 돌린다. 문은 북쪽으로 젖혀진다.
    private void BuildGate(Transform site)
    {
        // 폭: 기둥이 평평한 길 안쪽에 서게 한다. 예전엔 길보다 0.3m 넓어 기둥과 큰 매듭이 길 옆 암벽 비탈 속에
        // 묻혀서, 매듭 울타리 모양을 고친 뒤에도 "매듭이 안 보인다"는 지적이 다시 나왔다 (2026-12-13).
        // 2026-12-13 다시 지적: 기둥이 벽 발치에 바로 붙어 매듭이 "벽과 겹쳐" 보였다 → 기둥을 길 가장자리에서 0.4m 안쪽에 세운다.
        // 기둥 바깥 0.4m 틈은 몸 폭(1m)보다 좁고, FenceBuilder가 그 틈에 보이지 않는 막이(GapStop)를 둔다 (GateSwingMathTests).
        float width = TrailHalfWidth * 2f - 0.8f;
        ForwardFence = FenceBuilder.BuildKnot(site, "ForwardFence", origin + new Vector3(0f, 0f, GateZ), 180f, width, materials, random.Next());
    }

    // ---------------------------------------------------------------- 도움 함수

    private static void CreateCylinder(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Quaternion localRotation, Material material)
    {
        GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cylinder.name = name;
        cylinder.transform.SetParent(parent, false);
        cylinder.transform.localPosition = localPosition;
        cylinder.transform.localRotation = localRotation;
        cylinder.transform.localScale = localScale;
        cylinder.GetComponent<MeshRenderer>().sharedMaterial = material;
        Object.DestroyImmediate(cylinder.GetComponent<Collider>()); // 문 전체를 상자 하나로 막는다
    }

    private float NextRange(float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }
}
