// =============================================================================
// RuinsRegionBuilder.cs  (에디터 전용)
// 역할: F 숲속 유적 지역을 만든다. 바깥(하늘이 보이는) 지역이라 랜턴은 필요 없다.
//       남쪽 숲길로 들어와 언덕을 오르고 → 넓은 돌계단으로 3m 높이의 신전 단에 올라선다 → 부러진 기둥 두 줄 사이를 지나
//       → 무너진 뒷벽의 문을 지나 뒤뜰(출구).
//       갈림길: 숲길 중간에서 서쪽 오솔길로 빠지면 움푹 꺼진 구덩이(2.5m 아래)의 무너진 작은 사당 = 막다른 길 (보물).
//       퍼즐: 계단 꼭대기 돌문은 계단 양옆 발판 둘을 동시에 밟아야 열린다(혼자면 미는 돌). 사당은 돌문으로 닫혀 있고,
//             신전 위 석판의 무늬대로 사당 앞 가면 다이얼 3개를 돌리면 열린다 (RuinsPuzzleBuilder.cs).
//       길잡이: 갈림길과 계단 앞의 돌무더기. 숨을 곳: 부러진 기둥·쓰러진 기둥 토막 뒤, 사당 안, 나무 사이.
// 붙이는 곳: 어디에도 붙이지 않는다. RegionContentBuilder.Build(RegionStyle.Ruins, ...)가 부른다.
// 시안: 프로젝트 파일 art-mock/region-ruins-*.png
//
// 지형 규칙 (CLAUDE.md 11번): 나무·풀은 흙 위에만 (신전 돌바닥·계단 위에는 없다). 길은 비워 둔다.
//   쓰러진 기둥 토막과 무너진 벽돌은 땅·단 위에 눕혀 놓고 아래를 조금 묻는다.
// 성능: 땅은 1m 간격 격자 메시 하나, 풀·돌은 Static으로 묶여 그려진다. 나무는 40그루 안팎.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class RuinsRegionBuilder
{
    private const float HalfWidth = 32f;           // 땅 격자 x 범위 (-32 ~ 32)
    private const float MinZ = -16f, MaxZ = 44f;   // 땅 격자 z 범위
    internal const float PlatformTop = 3f;          // 신전 단 윗면 높이
    private static readonly Rect PlatformArea = Rect.MinMaxRect(-7f, 7f, 7f, 27f);  // 신전 단 (x, z)
    private static readonly Rect TerraceArea = Rect.MinMaxRect(-4.5f, 27f, 4.5f, 33f); // 뒷벽 너머 뒤뜰 (같은 높이)
    internal static readonly Vector2 PitCenter = new Vector2(-18f, 19f);              // 서쪽 구덩이 사당
    private const float PitDepth = 2.5f;
    private const float PitRadius = 8f;
    private const float ArrivalPadHalfWidth = 5f;   // 도착 굴 앞 평평한 자리의 절반 폭 (굴 바위 폭 4.6m보다 넓게)
    private const float ArrivalPadEndZ = -12f;      // 이 z보다 남쪽(굴 쪽)은 평평하다. 입구 점(Ground(0, -12))과 같은 높이

    // 길 (지역 기준 x, z). 숲길: 남쪽 입구 → 계단 앞. 오솔길: 갈림길 → 구덩이 사당.
    private static readonly Vector2[] MainPath = { new Vector2(0f, -14f), new Vector2(0.5f, -6f), new Vector2(0f, 3.5f) };
    private static readonly Vector2[] SidePath = { new Vector2(0.2f, -4f), new Vector2(-7f, 2f), new Vector2(-13f, 9f), new Vector2(-17f, 15.5f) };

    // 확대 유적 단지 뼈대 미리보기 스위치. 메뉴 "F2 Ruins Compound"만 잠시 켠다 (기본은 꺼짐: 다른 맵은 그대로).
    // 켜면 지역 북쪽 빈 땅(z +50)에 단지 뼈대를 짓고 시작 자리를 그 정문 앞으로 옮긴다. 퍼즐·땅 연결은 다음 단계.
    internal static bool PreviewCompound;
    private static float CompoundOffsetZ = 50f; // 미리보기는 50, 넓은 맵에 넣을 때는 0 (BuildCompoundPrecinct)

    private static Vector3 origin;
    private static TestMapMaterials m;

    // 구덩이 사당 바닥 윗면 높이 (사당 기준). BuildPitShrine이 정하고, 사당 앞벽·문(RuinsPuzzleBuilder)과 보물 자리가 쓴다.
    internal static float ShrineFloorTop { get; private set; }
    internal const float ShrineWallTop = 2.95f;  // 바닥 윗면에서 벽 꼭대기(= 지붕 밑면)까지. 2.2m 대원이 안에서 설 수 있게

    public static RegionBuildResult Build(Transform parent, Vector3 regionOrigin, TestMapMaterials materials)
    {
        RegionMeshKit.ResetCache();
        origin = regionOrigin;
        m = materials;
        CompoundOffsetZ = 50f;
        Transform root = new GameObject("Region_Ruins").transform;
        root.SetParent(parent, false);
        root.position = origin;

        BuildGround(root);
        BuildBounds(root);
        Transform temple = new GameObject("Temple").transform;
        temple.SetParent(root, false);
        BuildPlatformAndStairs(temple);
        BuildColumns(temple);
        BuildBackWall(temple);
        Transform shrine = BuildPitShrine(temple);
        // 퍼즐: 계단 위 발판 돌문(두 사람 또는 미는 돌), 구덩이 사당의 가면 무늬 다이얼 (RuinsPuzzleBuilder.cs)
        if (!PreviewCompound) { RuinsPuzzleBuilder.Build(temple, shrine, materials); } // 단지 미리보기에서는 단지 안 퍼즐만 쓴다 (옛 퍼즐 동기화와 겹치지 않게)

        if (PreviewCompound)
        {
            // 단지 전용 평평한 땅 (지역 땅 격자 밖이라 따로 깐다). 윗면 y = 지역 기준 0.
            BuildCompoundGround(root);
            Transform compound = RuinsCompoundBuilder.Build(root, W(0f, 0f, CompoundOffsetZ), materials, 20261213);
            RuinsPuzzleBuilder.BuildInCompound(root, W(0f, 0f, CompoundOffsetZ), materials); // 압력판 문, 지하 다이얼, 서고 힌트 비석
            RuinsCompoundAging.Build(compound, W(0f, 0f, CompoundOffsetZ), materials, 20261214); // 금, 이끼, 덩굴 (뼈대에 광선으로 붙인다)
        }

        Transform nature = new GameObject("Nature").transform;
        nature.SetParent(root, false);
        BuildTrees(nature);
        BuildGrass(nature);
        BuildWayMarkers(nature);

        RegionBuildResult result = new RegionBuildResult
        {
            style = RegionStyle.Ruins,
            root = root,
            entrance = PreviewCompound ? W(0f, 0f, CompoundOffsetZ - 2f) : Ground(0f, -12f),
            exit = W(0f, PlatformTop, 30.5f),
            groundHeight = GroundHeight,
            look = RegionLightingSetup.CreateLook(RegionStyle.Ruins, materials),
        };
        // 함정은 흙길 위에만 (덮개가 흙·솔잎으로 덮여 있어서 돌바닥에선 너무 티가 난다)
        result.traps = RegionContentBuilder.BuildSpikeTraps(root, materials,
            new[] { Ground(0.7f, -2f), Ground(-10.5f, 6.2f) },
            new[] { 5f, -40f });
        result.treasureKinds = new[] { LootKind.OldCoins, LootKind.RoughGem, LootKind.ExplorerPouch, LootKind.IdolFragment };
        if (PreviewCompound)
        {
            // 단지 안: 지하 사당 작은 방(다이얼), 옆방 B, 위층 서고, 성소 (큰 보물). 가짜 보물은 옆방 A, 홀, 신전 단.
            result.exit = CompoundPoint(0f, RuinsCompoundLayout.PlatformFloorY, 117f);
            result.treasures = RegionContentBuilder.BuildTreasures(root, materials,
                new[]
                {
                    CompoundPoint(RuinsCompoundLayout.CryptTreasure[0], RuinsCompoundLayout.CryptFloorY, RuinsCompoundLayout.CryptTreasure[1]),
                    CompoundPoint(RuinsCompoundLayout.SideCellBItem[0], 0f, RuinsCompoundLayout.SideCellBItem[1]),
                    CompoundPoint(RuinsCompoundLayout.LibraryTreasure[0], RuinsCompoundLayout.PlatformFloorY, RuinsCompoundLayout.LibraryTreasure[1]),
                    CompoundPoint(RuinsCompoundLayout.BigTreasure[0], RuinsCompoundLayout.PlatformFloorY, RuinsCompoundLayout.BigTreasure[1]),
                },
                result.treasureKinds);
            result.fakeTrapSpots = RegionContentBuilder.CreateSpots(root, "FakeTrapSpot", new Vector3[0]);
            result.fakeTreasureSpots = RegionContentBuilder.CreateSpots(root, "FakeTreasureSpot",
                new[]
                {
                    CompoundPoint(RuinsCompoundLayout.SideCellAItem[0], 0f, RuinsCompoundLayout.SideCellAItem[1]),
                    CompoundPoint(RuinsCompoundLayout.HallFakeSpot[0], 0f, RuinsCompoundLayout.HallFakeSpot[1]),
                    CompoundPoint(RuinsCompoundLayout.PlatformFakeSpot[0], RuinsCompoundLayout.PlatformFloorY, RuinsCompoundLayout.PlatformFakeSpot[1]),
                });
            return result;
        }
        result.treasures = RegionContentBuilder.BuildTreasures(root, materials,
            new[] { Ground(-2.6f, -7f), W(5.6f, PlatformTop, 21.8f), Ground(-12.5f, 13.5f), ShrineTreasurePoint() },
            result.treasureKinds);
        result.fakeTrapSpots = RegionContentBuilder.CreateSpots(root, "FakeTrapSpot",
            new[] { Ground(0.3f, -8f), Ground(-7.5f, 3f), Ground(-14f, 11.5f) });
        result.fakeTreasureSpots = RegionContentBuilder.CreateSpots(root, "FakeTreasureSpot",
            new[] { W(-5.6f, PlatformTop, 9.2f), Ground(4.2f, -3.5f), Ground(-21f, 23.5f) });
        return result;
    }

    /// <summary>
    /// 넓은 유적 맵의 "신전 구역" 자리에 확대 유적 단지만 짓는다 (옛 신전·옛 땅·옛 퍼즐은 만들지 않는다).
    /// regionOrigin = 단지 좌표 (0, 0, 0)이 놓일 월드 위치. 단지 좌표 z 6~108이 그대로 이 원점 기준 z 6~108이 된다.
    /// 왜 따로: Build()는 옛 신전과 옛 땅까지 같이 지어서 넓은 맵의 땅·길과 겹친다.
    /// </summary>
    public static RegionBuildResult BuildCompoundPrecinct(Transform parent, Vector3 regionOrigin, TestMapMaterials materials)
    {
        RegionMeshKit.ResetCache();
        origin = regionOrigin;
        m = materials;
        CompoundOffsetZ = 0f;
        Transform root = new GameObject("Region_RuinsCompound").transform;
        root.SetParent(parent, false);
        root.position = origin;

        BuildCompoundGround(root);
        Transform compound = RuinsCompoundBuilder.Build(root, W(0f, 0f, 0f), materials, 20261213);
        RuinsPuzzleBuilder.BuildInCompound(root, W(0f, 0f, 0f), materials);
        RuinsCompoundAging.Build(compound, W(0f, 0f, 0f), materials, 20261214);

        RegionBuildResult result = new RegionBuildResult
        {
            style = RegionStyle.Ruins,
            root = root,
            entrance = W(0f, 0f, 4f),
            exit = CompoundPoint(0f, RuinsCompoundLayout.PlatformFloorY, 117f),
            groundHeight = (x, z) => origin.y,
            look = RegionLightingSetup.CreateLook(RegionStyle.Ruins, materials),
            traps = new Trap[0],
        };
        result.treasureKinds = new[] { LootKind.OldCoins, LootKind.RoughGem, LootKind.ExplorerPouch, LootKind.IdolFragment };
        result.treasures = RegionContentBuilder.BuildTreasures(root, materials,
            new[]
            {
                CompoundPoint(RuinsCompoundLayout.CryptTreasure[0], RuinsCompoundLayout.CryptFloorY, RuinsCompoundLayout.CryptTreasure[1]),
                CompoundPoint(RuinsCompoundLayout.SideCellBItem[0], 0f, RuinsCompoundLayout.SideCellBItem[1]),
                CompoundPoint(RuinsCompoundLayout.LibraryTreasure[0], RuinsCompoundLayout.PlatformFloorY, RuinsCompoundLayout.LibraryTreasure[1]),
                CompoundPoint(RuinsCompoundLayout.BigTreasure[0], RuinsCompoundLayout.PlatformFloorY, RuinsCompoundLayout.BigTreasure[1]),
            },
            result.treasureKinds);
        result.fakeTrapSpots = RegionContentBuilder.CreateSpots(root, "FakeTrapSpot", new Vector3[0]);
        result.fakeTreasureSpots = RegionContentBuilder.CreateSpots(root, "FakeTreasureSpot",
            new[]
            {
                CompoundPoint(RuinsCompoundLayout.SideCellAItem[0], 0f, RuinsCompoundLayout.SideCellAItem[1]),
                CompoundPoint(RuinsCompoundLayout.HallFakeSpot[0], 0f, RuinsCompoundLayout.HallFakeSpot[1]),
                CompoundPoint(RuinsCompoundLayout.PlatformFakeSpot[0], RuinsCompoundLayout.PlatformFloorY, RuinsCompoundLayout.PlatformFakeSpot[1]),
            });
        return result;
    }

    // 단지 전용 땅. 통짜 상자로 깔면 지하 사당(바닥 -3.5m)과 내려가는 계단이 땅 속에 묻혀 들어갈 수 없다.
    // 그래서 지하 사당과 계단 자리를 비운 조각들로 깔고, 그 구멍 밑에만 얇은 바닥 상자를 둔다.
    private static void BuildCompoundGround(Transform root)
    {
        RuinsCompoundLayout.Room crypt = RuinsCompoundLayout.FindRoom("Crypt");
        float sx0 = RuinsCompoundLayout.CryptStairX0, sx1 = RuinsCompoundLayout.CryptStairX1;
        float sz0 = RuinsCompoundLayout.CryptStairZ0, sz1 = RuinsCompoundLayout.CryptStairZ1;
        const float west = -60f, east = 60f, south = -10f, north = 135f, bottom = -6f;
        // 구멍 둘레 조각 (x0, z0, x1, z1)
        float[][] pieces =
        {
            new[] { west, south, east, crypt.z0 },        // 사당 남쪽 전부
            new[] { west, crypt.z0, crypt.x0, sz0 },      // 사당 서쪽
            new[] { crypt.x1, crypt.z0, east, sz0 },      // 사당 동쪽
            new[] { west, sz0, sx0, sz1 },                // 계단 서쪽
            new[] { sx1, sz0, east, sz1 },                // 계단 동쪽
            new[] { west, sz1, east, north },             // 계단 북쪽 전부
        };
        for (int i = 0; i < pieces.Length; i++)
        {
            float[] q = pieces[i];
            RegionMeshKit.Block("CompoundGround" + i, root, W(q[0], bottom, q[1] + CompoundOffsetZ), W(q[2], 0f, q[3] + CompoundOffsetZ), m.grass);
        }
        // 구멍 밑: 지하 사당 바닥 밑과 계단 밑을 막는다 (아래에서 봐도 뚫리지 않게)
        RegionMeshKit.Block("CompoundCryptUnder", root, W(crypt.x0, bottom, crypt.z0 + CompoundOffsetZ), W(crypt.x1, crypt.floorY - 0.05f, crypt.z1 + CompoundOffsetZ), m.grass);
        RegionMeshKit.Block("CompoundStairUnder", root, W(sx0, bottom, sz0 + CompoundOffsetZ), W(sx1, crypt.floorY - 0.05f, sz1 + CompoundOffsetZ), m.grass);
    }

    // 단지 좌표(x, 바닥 높이, z)를 월드 위치로 (단지는 지역 북쪽 z +CompoundOffsetZ에 있다)
    private static Vector3 CompoundPoint(float x, float floorY, float z)
    {
        return W(x, floorY, z + CompoundOffsetZ);
    }

    // ------------------------------------------------------------------ 땅

    // 지역 기준 땅 높이. 완만한 둔덕 + 신전 둘레가 솟은 언덕 + 서쪽 구덩이.
    internal static float LocalHeight(float x, float z)
    {
        // 남쪽 도착 굴 앞은 한 높이로 고른다: 굴 바닥 판과 땅 사이에 턱이 생기거나 땅이 굴 바닥을 뚫지 않게.
        // (도착 굴은 ExpeditionMapBuilder가 입구 땅 높이(Ground(0, -12))에 놓는다)
        float padX = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ArrivalPadHalfWidth, ArrivalPadHalfWidth + 2f, Mathf.Abs(x)));
        float padZ = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ArrivalPadEndZ, ArrivalPadEndZ + 3f, z));
        float pad = padX * padZ;
        float height = NaturalHeight(x, z);
        return pad > 0f ? Mathf.Lerp(height, NaturalHeight(0f, ArrivalPadEndZ), pad) : height;
    }

    // 고르기 전의 자연 땅 높이
    private static float NaturalHeight(float x, float z)
    {
        float hills = (Mathf.PerlinNoise(x * 0.045f + 3.1f, z * 0.045f + 7.7f) - 0.5f) * 2.4f;
        // 신전 단 둘레: 단에서 멀어질수록 낮아지는 언덕 (단 가장자리에서는 단 윗면보다 0.8m 낮다 → 돌 옹벽이 보인다)
        float dx = Mathf.Max(PlatformArea.xMin - x, 0f, x - PlatformArea.xMax);
        float dz = Mathf.Max(PlatformArea.yMin - z, 0f, z - PlatformArea.yMax);
        float fromPlatform = Mathf.Sqrt(dx * dx + dz * dz);
        float mound = (PlatformTop - 0.8f) * (1f - Mathf.SmoothStep(0f, 1f, fromPlatform / 16f));
        // 서쪽 구덩이: 가운데가 PitDepth만큼 꺼진다
        float pit = Vector2.Distance(new Vector2(x, z), PitCenter);
        float hollow = -PitDepth * (1f - Mathf.SmoothStep(0f, 1f, pit / PitRadius));
        return hills * 0.5f + mound + hollow;
    }

    internal static float GroundHeight(float x, float z)
    {
        return origin.y + LocalHeight(x - origin.x, z - origin.z);
    }

    internal static Vector3 W(float x, float y, float z)
    {
        return origin + new Vector3(x, y, z);
    }

    // 땅 위 점 (지역 기준 x, z)
    internal static Vector3 Ground(float x, float z)
    {
        return W(x, LocalHeight(x, z), z);
    }

    private static void BuildGround(Transform root)
    {
        int countX = Mathf.RoundToInt(HalfWidth * 2f);
        int countZ = Mathf.RoundToInt(MaxZ - MinZ);
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        for (int iz = 0; iz <= countZ; iz++)
        {
            for (int ix = 0; ix <= countX; ix++)
            {
                float x = -HalfWidth + ix, z = MinZ + iz;
                vertices.Add(W(x, LocalHeight(x, z), z) - origin);
                uvs.Add(new Vector2(x, z) * 0.25f); // 4m에 한 번
            }
        }
        // 흙길 위 삼각형은 "길" 머티리얼로 (삼각형 가운데가 길에서 1.3m 안이면)
        List<int> grassTriangles = new List<int>();
        List<int> trailTriangles = new List<int>();
        for (int iz = 0; iz < countZ; iz++)
        {
            for (int ix = 0; ix < countX; ix++)
            {
                int i00 = iz * (countX + 1) + ix, i10 = i00 + 1, i01 = i00 + countX + 1, i11 = i01 + 1;
                float cx = -HalfWidth + ix + 0.5f, cz = MinZ + iz + 0.5f;
                List<int> target = DistanceToPaths(cx, cz) < 1.3f ? trailTriangles : grassTriangles;
                // 위에서 봤을 때 시계 방향 = 앞면이 위를 본다
                target.Add(i00); target.Add(i11); target.Add(i10);
                target.Add(i00); target.Add(i01); target.Add(i11);
            }
        }
        Mesh mesh = new Mesh { name = "Ruins_Ground" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(grassTriangles, 0);
        mesh.SetTriangles(trailTriangles, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        mesh = RegionMeshKit.SaveMesh(mesh);

        Material trail = EditorAssetUtility.CreateOrLoadPhotoMaterial("Assets/_Project/Art/Materials/Map/Ruins", "M_Ruins_Trail",
            "gravel-path", TestMapMaterials.HexColor("#D8CCBA"), 0.08f, 1.4f, 1f);
        GameObject ground = RegionMeshKit.Place("Ground", root, mesh, m.grass, origin, Quaternion.identity, RegionMeshKit.ColliderKind.Mesh);
        ground.GetComponent<MeshRenderer>().sharedMaterials = new[] { m.grass, trail };
    }

    private static float DistanceToPaths(float x, float z)
    {
        return Mathf.Min(DistanceToPolyline(MainPath, x, z), DistanceToPolyline(SidePath, x, z));
    }

    private static float DistanceToPolyline(Vector2[] line, float x, float z)
    {
        Vector2 p = new Vector2(x, z);
        float best = float.MaxValue;
        for (int i = 0; i < line.Length - 1; i++)
        {
            Vector2 a = line[i], b = line[i + 1];
            float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
            best = Mathf.Min(best, Vector2.Distance(p, a + (b - a) * t));
        }
        return best;
    }

    private static void BuildBounds(Transform root)
    {
        // 땅 가장자리 보이지 않는 벽 (숲이 가려서 끝이 잘 안 보인다)
        float midZ = (MinZ + MaxZ) * 0.5f;
        // 남쪽 벽은 가운데(도착 굴 자리)를 비우고 둘로 나눈다. 굴 바위와 무너진 돌이 그 자리를 막는다.
        // (예전엔 한 장이라 굴 안 도착 자리(z -14.9)가 벽 속이었다 → 지역 전환 점검)
        float sideWidth = HalfWidth - ArrivalPadHalfWidth;
        RegionMeshKit.InvisibleWall(root, W(-(ArrivalPadHalfWidth + sideWidth * 0.5f), 5f, MinZ + 1f), new Vector3(sideWidth, 30f, 1f));
        RegionMeshKit.InvisibleWall(root, W(ArrivalPadHalfWidth + sideWidth * 0.5f, 5f, MinZ + 1f), new Vector3(sideWidth, 30f, 1f));
        RegionMeshKit.InvisibleWall(root, W(0f, 5f, MaxZ - 1f), new Vector3(HalfWidth * 2f, 30f, 1f));
        RegionMeshKit.InvisibleWall(root, W(-HalfWidth + 1f, 5f, midZ), new Vector3(1f, 30f, MaxZ - MinZ));
        RegionMeshKit.InvisibleWall(root, W(HalfWidth - 1f, 5f, midZ), new Vector3(1f, 30f, MaxZ - MinZ));
        // 뒤뜰 끝 (출구 너머는 다음 지역)
        RegionMeshKit.InvisibleWall(root, W(0f, PlatformTop + 2f, TerraceArea.yMax), new Vector3(TerraceArea.width, 4f, 0.5f));
    }

    // ------------------------------------------------------------------ 신전

    private static void BuildPlatformAndStairs(Transform temple)
    {
        // 단: 땅속 2m부터 윗면까지 꽉 찬 돌 (옹벽이 땅에 박혀 있다)
        RegionMeshKit.Block("Platform", temple, W(PlatformArea.xMin, -2.5f, PlatformArea.yMin), W(PlatformArea.xMax, PlatformTop, PlatformArea.yMax), m.path);
        RegionMeshKit.Block("Terrace", temple, W(TerraceArea.xMin, -2.5f, TerraceArea.yMin), W(TerraceArea.xMax, PlatformTop, TerraceArea.yMax), m.path);
        // 옹벽 위 가장자리 돌 (단 둘레를 한 단 두껍게)
        RegionMeshKit.Block("Curb", temple, W(PlatformArea.xMin - 0.3f, PlatformTop - 0.6f, PlatformArea.yMin), W(PlatformArea.xMin, PlatformTop + 0.1f, PlatformArea.yMax), m.boulder);
        RegionMeshKit.Block("Curb", temple, W(PlatformArea.xMax, PlatformTop - 0.6f, PlatformArea.yMin), W(PlatformArea.xMax + 0.3f, PlatformTop + 0.1f, PlatformArea.yMax), m.boulder);

        // 넓은 돌계단: 계단 앞 땅 높이에서 단 윗면까지. 한 단 0.22m 이하가 되게 단 수를 정한다.
        float stairFront = 7f - 0.01f;
        float bottomY = LocalHeight(0f, 3.2f);
        int count = Mathf.Max(3, Mathf.CeilToInt((PlatformTop - bottomY) / 0.22f));
        float depth = 0.34f;
        float startZ = stairFront - depth * count;
        float rise = (PlatformTop - bottomY) / count;
        for (int k = 0; k < count; k++)
        {
            float top = bottomY + rise * (k + 1);
            RegionMeshKit.Block("Step", temple, W(-2.6f, bottomY - 1.5f, startZ + depth * k), W(2.6f, top, stairFront), m.boulder);
        }
        // 계단 양옆 난간 돌 (땅에 박힌다)
        for (int s = -1; s <= 1; s += 2)
        {
            RegionMeshKit.Block("StairSide", temple, W(s * 2.6f - 0.35f, bottomY - 1.5f, startZ), W(s * 2.6f + 0.35f, PlatformTop + 0.5f, stairFront), m.boulder);
        }
    }

    private static void BuildColumns(Transform temple)
    {
        // 기둥 높이: 온전한 기둥 5.2m, 나머지는 부러졌다. 부러진 기둥 옆에는 떨어진 토막이 눕혀져 있다 (숨을 곳).
        float[] heights = { 5.2f, 3.1f, 5.2f, 1.6f, 5.2f, 4.0f, 2.2f, 5.2f };
        float[] rows = { 10f, 14f, 18f, 22f };
        Mesh drum = RegionMeshKit.Cylinder(0.44f, 0.44f, 0.75f, 16);
        int k = 0;
        for (int r = 0; r < rows.Length; r++)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                float h = heights[k++];
                float x = s * 4.2f, z = rows[r];
                RegionMeshKit.Block("ColumnBase", temple, W(x - 0.6f, PlatformTop - 0.02f, z - 0.6f), W(x + 0.6f, PlatformTop + 0.34f, z + 0.6f), m.boulder);
                RegionMeshKit.Place("Column", temple, RegionMeshKit.Cylinder(0.45f, 0.41f, h, 18), m.cliffRock, W(x, PlatformTop + 0.33f, z), Quaternion.identity, RegionMeshKit.ColliderKind.Box);
                if (h > 5f)
                {
                    RegionMeshKit.Block("ColumnCap", temple, W(x - 0.6f, PlatformTop + 0.33f + h, z - 0.6f), W(x + 0.6f, PlatformTop + 0.63f + h, z + 0.6f), m.boulder);
                }
                else
                {
                    // 떨어진 토막: 옆으로 누워(원기둥을 Z축으로 90도) 단 위에 놓인다. 반지름만큼 올려야 바닥에 닿는다.
                    for (int d = 0; d < 2; d++)
                    {
                        Vector3 p = W(x + s * (1.1f + d * 0.85f), PlatformTop + 0.42f, z + (d == 0 ? 0.4f : -0.5f));
                        Quaternion lying = Quaternion.Euler(0f, 20f + d * 50f + r * 30f, 90f);
                        // 원기둥 기준점이 밑면이라, 눕히면 한쪽 끝이 p가 된다. 가운데로 옮겨 놓는다.
                        Vector3 axis = lying * Vector3.up;
                        RegionMeshKit.Place("FallenDrum", temple, drum, m.cliffRock, p - axis * 0.375f, lying, RegionMeshKit.ColliderKind.Box);
                    }
                }
            }
        }
        // 왼쪽 줄 위에 얹힌 들보 (온전한 기둥 10, 14, 18 위에만 걸친다)
        RegionMeshKit.Block("Lintel", temple, W(-4.75f, PlatformTop + 5.83f, 9.4f), W(-3.65f, PlatformTop + 6.53f, 18.6f), m.boulder);
    }

    // 뒷벽: 가운데 문(폭 3.2m, 높이 4.2m), 윗부분은 층층이 무너졌다. 오른쪽 아래에는 무너진 벽돌 더미.
    private static void BuildBackWall(Transform temple)
    {
        float z0 = 26.4f, z1 = 27.6f;
        float[] leftHeights = { 6.6f, 6.8f, 6.2f, 6.9f, 5.2f, 4.0f, 3.0f };
        float[] rightHeights = { 6.7f, 5.8f, 4.9f, 3.9f, 3.0f, 2.0f, 1.2f };
        for (int i = 0; i < leftHeights.Length; i++)
        {
            float xa = -1.6f - (i + 1) * 0.78f, xb = -1.6f - i * 0.78f;
            RegionMeshKit.Block("WallPiece", temple, W(xa, PlatformTop - 0.3f, z0), W(xb, PlatformTop + leftHeights[i], z1), m.cliffRock);
            float ra = 1.6f + i * 0.78f, rb = 1.6f + (i + 1) * 0.78f;
            RegionMeshKit.Block("WallPiece", temple, W(ra, PlatformTop - 0.3f, z0), W(rb, PlatformTop + rightHeights[i], z1), m.cliffRock);
        }
        RegionMeshKit.Block("DoorLintel", temple, W(-1.9f, PlatformTop + 4.2f, z0 - 0.1f), W(1.9f, PlatformTop + 5.1f, z1 + 0.1f), m.boulder);

        // 무너진 벽돌: 오른쪽 무너진 벽 밑 (단 위와 그 아래 땅)
        Mesh block = RegionMeshKit.Box(new Vector3(0.75f, 0.5f, 0.6f));
        System.Random random = new System.Random(23);
        for (int i = 0; i < 9; i++)
        {
            float x = 2.8f + (float)random.NextDouble() * 4f;
            float z = 23.2f + (float)random.NextDouble() * 2.8f;
            Quaternion tumble = Quaternion.Euler((float)random.NextDouble() * 18f - 9f, (float)random.NextDouble() * 360f, (float)random.NextDouble() * 18f - 9f);
            RegionMeshKit.Place("FallenBlock", temple, block, m.cliffRock, W(x, PlatformTop + 0.18f, z), tumble, RegionMeshKit.ColliderKind.Box);
        }
    }

    // 서쪽 구덩이의 작은 사당: 네 벽(앞벽과 문은 RuinsPuzzleBuilder) + 평평한 지붕 돌판. 입구는 오솔길 쪽(남동).
    // 퍼즐 점검 때 고친 점:
    //   - 예전 바닥판은 구덩이 비탈 땅에 대부분 묻혀 안이 흙 비탈로 보였다 → 바닥 윗면을 안쪽 땅의 가장 높은 곳보다 위로.
    //   - 예전 문 높이(1.9m)와 지붕이 2.2m 대원보다 낮아 문이 열려도 들어가지 못했고, 안의 보물에 손이 닿지 않았다
    //     → 문 2.5m, 지붕 밑 2.95m. 기울어진 지붕은 벽 위에 틈이 생겨 평평하게 바꿨다.
    private static Transform BuildPitShrine(Transform temple)
    {
        Transform shrine = new GameObject("PitShrine").transform;
        shrine.SetParent(temple, false);
        float floorY = LocalHeight(PitCenter.x, PitCenter.y);
        shrine.position = W(PitCenter.x, floorY, PitCenter.y);
        shrine.rotation = Quaternion.Euler(0f, 145f, 0f); // 앞(+z)이 오솔길 쪽

        // 바닥 높이: 벽 안쪽(가로세로 2.5m)의 땅 높이를 25cm 간격으로 재서 가장 높은 곳보다 3cm 위
        float highest = float.MinValue;
        for (float x = -1.25f; x <= 1.251f; x += 0.25f)
        {
            for (float z = -1.25f; z <= 1.251f; z += 0.25f)
            {
                Vector3 p = shrine.TransformPoint(new Vector3(x, 0f, z));
                highest = Mathf.Max(highest, GroundHeight(p.x, p.z) - shrine.position.y);
            }
        }
        ShrineFloorTop = highest + 0.03f;
        float top = ShrineFloorTop + ShrineWallTop;
        const float bottom = -0.45f; // 벽·바닥 아래는 땅에 묻는다

        // 사당 기준 좌표의 상자
        PlaceLocal(shrine, "ShrineFloor", new Vector3(0f, (bottom + ShrineFloorTop) * 0.5f, 0f), new Vector3(3.2f, ShrineFloorTop - bottom, 3.2f), m.path);
        PlaceLocal(shrine, "ShrineBack", new Vector3(0f, (bottom + top) * 0.5f, -1.45f), new Vector3(3.2f, top - bottom, 0.4f), m.cliffRock);
        PlaceLocal(shrine, "ShrineLeft", new Vector3(-1.45f, (bottom + top) * 0.5f, 0f), new Vector3(0.4f, top - bottom, 3.2f), m.cliffRock);
        PlaceLocal(shrine, "ShrineRight", new Vector3(1.45f, (bottom + top) * 0.5f, -0.4f), new Vector3(0.4f, top - bottom, 2.4f), m.cliffRock);
        // 지붕 돌판: 네 벽 위에 얹힌다 (벽 꼭대기 = 지붕 밑면, 틈 없음). 사방으로 조금 튀어나와 처마가 된다.
        PlaceLocal(shrine, "ShrineRoof", new Vector3(0.1f, top + 0.15f, -0.05f), new Vector3(3.6f, 0.3f, 3.5f), m.boulder);
        return shrine;
    }

    // 사당 안 보물 자리: 사당 바닥 위 (사당 가운데에서 북쪽 0.6m). 문 안쪽에서 손이 닿는 거리.
    private static Vector3 ShrineTreasurePoint()
    {
        return W(PitCenter.x, LocalHeight(PitCenter.x, PitCenter.y) + ShrineFloorTop, PitCenter.y + 0.6f);
    }

    private static GameObject PlaceLocal(Transform parent, string name, Vector3 localCenter, Vector3 size, Material material)
    {
        return RegionMeshKit.Place(name, parent, RegionMeshKit.Box(size), material,
            parent.TransformPoint(localCenter), parent.rotation, RegionMeshKit.ColliderKind.Box);
    }

    // ------------------------------------------------------------------ 자연

    // 나무가 자랄 수 있는 곳: 돌 위·길·구덩이 바닥이 아니고, 비탈이 완만한 곳
    private static bool CanGrowTree(float x, float z)
    {
        Rect keepOut = Rect.MinMaxRect(PlatformArea.xMin - 3f, -1f, PlatformArea.xMax + 3f, TerraceArea.yMax + 2f);
        // 남쪽 도착 굴 바위(폭 ±4.6m, z -13.5 남쪽) 둘레는 비운다 (나무가 굴 바위를 뚫지 않게)
        bool nearArrivalMouth = Mathf.Abs(x) < ArrivalPadHalfWidth + 2.5f && z < ArrivalPadEndZ + 3f;
        if (nearArrivalMouth || keepOut.Contains(new Vector2(x, z)) || DistanceToPaths(x, z) < 2.8f || Vector2.Distance(new Vector2(x, z), PitCenter) < 5.5f)
        {
            return false;
        }
        float slope = Mathf.Abs(LocalHeight(x + 1f, z) - LocalHeight(x - 1f, z)) + Mathf.Abs(LocalHeight(x, z + 1f) - LocalHeight(x, z - 1f));
        return slope < 1.4f;
    }

    private static void BuildTrees(Transform nature)
    {
        Mesh trunk = RegionMeshKit.Cylinder(0.22f, 0.12f, 6f, 8);
        Mesh crownLow = RegionMeshKit.Cylinder(2.2f, 0.05f, 3.6f, 10);
        Mesh crownMid = RegionMeshKit.Cylinder(1.7f, 0.05f, 3.0f, 10);
        Mesh crownTop = RegionMeshKit.Cylinder(1.1f, 0.02f, 2.4f, 10);
        System.Random random = new System.Random(31);
        // 숲 덩어리 중심 (나무는 덩어리로 모인다)
        Vector2[] groves = { new Vector2(-16f, -8f), new Vector2(14f, -9f), new Vector2(-24f, 8f), new Vector2(18f, 8f),
                             new Vector2(-12f, 32f), new Vector2(14f, 34f), new Vector2(24f, 22f), new Vector2(-26f, 28f) };
        int planted = 0;
        // 심은 나무 (x, z, 아래 가지층 반지름). 가지층끼리 서로 뚫고 들어가지 않게 간격을 잰다 (테스트 지적: 나무 겹침)
        List<Vector3> placed = new List<Vector3>();
        for (int attempt = 0; attempt < 600 && planted < 44; attempt++)
        {
            Vector2 g = groves[attempt % groves.Length];
            float x = g.x + ((float)random.NextDouble() - 0.5f) * 11f;
            float z = g.y + ((float)random.NextDouble() - 0.5f) * 11f;
            if (Mathf.Abs(x) > HalfWidth - 2f || z < MinZ + 2f || z > MaxZ - 2f || !CanGrowTree(x, z))
            {
                continue;
            }
            float scale = 0.8f + (float)random.NextDouble() * 0.5f;
            // 이웃 소나무와 가까우면 이 나무를 작게(아래층 나무) 키워 가지층이 이웃 가지 가장자리까지만 닿게 한다.
            // 간격을 벌리지 않고 크기를 바꿔서, 촘촘한 숲이어도 서로 꿰뚫어 보이지 않는다 (테스트 지적: 나무 겹침)
            scale = Mathf.Min(scale, FitScale(placed, x, z));
            if (scale < 0.55f)
            {
                continue; // 줄기가 너무 붙었다 (1.8m 안)
            }
            float crownRadius = 2.2f * scale; // crownLow 원뿔 밑면 반지름
            placed.Add(new Vector3(x, z, crownRadius));
            Transform tree = new GameObject("Pine").transform;
            tree.SetParent(nature, false);
            // 줄기는 땅에 0.3m 박힌다 (비탈에서도 뜨지 않게 가장 낮은 쪽 기준)
            Vector3 foot = Ground(x, z) - Vector3.up * 0.3f;
            tree.SetPositionAndRotation(foot, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f));
            tree.localScale = Vector3.one * scale;
            AddTreePart(tree, "Trunk", trunk, m.bark, 0f);
            AddTreePart(tree, "CrownLow", crownLow, m.pineNeedles, 2.2f);
            AddTreePart(tree, "CrownMid", crownMid, m.pineNeedles, 3.8f);
            AddTreePart(tree, "CrownTop", crownTop, m.pineNeedles, 5.2f);
            CapsuleCollider trunkCollider = tree.gameObject.AddComponent<CapsuleCollider>();
            trunkCollider.radius = 0.25f;
            trunkCollider.height = 6f;
            trunkCollider.center = new Vector3(0f, 3f, 0f);
            planted++;
        }
    }

    // 이웃 가지층 가장자리의 75%까지만 닿는 크기 배율. 줄기 사이가 1.8m보다 가까우면 0 (심지 않는다).
    private static float FitScale(List<Vector3> placed, float x, float z)
    {
        float scale = 1.3f;
        for (int i = 0; i < placed.Count; i++)
        {
            float dx = placed[i].x - x;
            float dz = placed[i].y - z;
            float distance = Mathf.Sqrt(dx * dx + dz * dz);
            if (distance < 1.8f)
            {
                return 0f;
            }
            scale = Mathf.Min(scale, (distance - placed[i].z * 0.75f) / 2.2f);
        }
        return scale;
    }

    private static void AddTreePart(Transform tree, string name, Mesh mesh, Material material, float height)
    {
        GameObject part = RegionMeshKit.Place(name, tree, mesh, material, tree.TransformPoint(new Vector3(0f, height, 0f)), tree.rotation, RegionMeshKit.ColliderKind.None);
        part.transform.localScale = Vector3.one;
    }

    // 풀: 옹벽 밑, 기둥 밑동 둘레(돌 틈), 나무 근처에 덩어리로. 길과 돌바닥 가운데는 비운다.
    private static void BuildGrass(Transform nature)
    {
        Transform group = new GameObject("Grass").transform;
        group.SetParent(nature, false);
        Mesh tuft = NatureMeshLibrary.GetGrassTuft("Grass_Tuft", 7, 0.45f, 0.07f, 41);
        System.Random random = new System.Random(37);
        List<Vector3> anchors = new List<Vector3>();
        for (float z = PlatformArea.yMin; z <= PlatformArea.yMax; z += 2.5f)
        {
            anchors.Add(Ground(PlatformArea.xMin - 0.9f, z));
            anchors.Add(Ground(PlatformArea.xMax + 0.9f, z));
        }
        float[] rows = { 10f, 14f, 18f, 22f };
        for (int r = 0; r < rows.Length; r++)
        {
            anchors.Add(W(-4.2f, PlatformTop, rows[r]));
            anchors.Add(W(4.2f, PlatformTop, rows[r]));
        }
        for (int i = 0; i < 30; i++)
        {
            float x = ((float)random.NextDouble() - 0.5f) * 44f;
            float z = MinZ + 3f + (float)random.NextDouble() * 40f;
            if (CanGrowTree(x, z) || (DistanceToPaths(x, z) > 1.8f && !PlatformArea.Contains(new Vector2(x, z))))
            {
                anchors.Add(Ground(x, z));
            }
        }
        for (int a = 0; a < anchors.Count; a++)
        {
            bool onStone = anchors[a].y - origin.y > PlatformTop - 0.05f;
            int count = onStone ? 3 : 7;
            for (int k = 0; k < count; k++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                // 돌 위(기둥 밑동)에서는 밑동 둘레 틈에만: 0.65~0.85m
                float distance = onStone ? 0.65f + (float)random.NextDouble() * 0.2f : Mathf.Sqrt((float)random.NextDouble()) * 1.4f;
                float x = anchors[a].x - origin.x + Mathf.Cos(angle) * distance;
                float z = anchors[a].z - origin.z + Mathf.Sin(angle) * distance;
                if (!onStone && (DistanceToPaths(x, z) < 1.4f || PlatformArea.Contains(new Vector2(x, z))))
                {
                    continue;
                }
                Vector3 p = onStone ? W(x, PlatformTop, z) : Ground(x, z);
                GameObject part = RegionMeshKit.Place("GrassTuft", group, tuft, m.grassTuft, p - Vector3.up * 0.02f,
                    Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), RegionMeshKit.ColliderKind.None, false);
                part.transform.localScale = Vector3.one * (0.7f + (float)random.NextDouble() * 0.6f);
            }
        }
    }

    // 길잡이: 갈림길(숲길 쪽)과 계단 앞의 돌무더기. 오솔길 쪽에는 없다 (그쪽은 막다른 길).
    private static void BuildWayMarkers(Transform nature)
    {
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        Vector3[] cairns = { Ground(1.9f, -3.2f), Ground(-3.2f, 3.4f) };
        float[] sizes = { 0.36f, 0.28f, 0.21f, 0.14f };
        for (int c = 0; c < cairns.Length; c++)
        {
            float y = cairns[c].y - 0.05f;
            for (int k = 0; k < sizes.Length; k++)
            {
                float flat = sizes[k] * 0.55f;
                y += flat;
                GameObject piece = RegionMeshKit.Place("CairnStone", nature, stone, m.boulderMoss, new Vector3(cairns[c].x, y, cairns[c].z),
                    Quaternion.Euler(0f, k * 67f + c * 20f, 0f), RegionMeshKit.ColliderKind.None, k == 0);
                piece.transform.localScale = new Vector3(sizes[k], flat, sizes[k] * 0.9f);
                y += flat * 0.8f;
            }
        }
    }
}
