// =============================================================================
// WideSaltFlatsLayout.cs  (에디터 전용)
// 역할: "G 소금 사막 — 신기루 호수" 지역(약 15분, 300m x 300m)의 설계도.
//       말라붙은 소금 호수 바닥, 어두운 바위섬, 소금 기둥 숲, 진짜 짠물 웅덩이와 신기루 물, 길(본길·갈림길) 자리를 숫자로 정한다.
//       WideSaltFlatsRegionBuilder가 이 값으로 땅·장식·보물·함정을 놓는다.
// 붙이는 곳: 어디에도 붙이지 않는다.
//
// 지도 (위가 북쪽 +z, 한 칸 약 50m):
//   ┌──────────────────────────────┐  가장자리: 먼 산 능선 (넘을 수 없는 비탈)
//   │ 소금 기둥 숲(막다른 길, 큰 상자)  ▲출구 굴│
//   │      ▲바위섬          좌초된 배 ⌂     │
//   │   ~~신기루~~     ▲모루 바위(가운데 표지) │
//   │  ▲바위섬     쉼터(모닥불)  광부 야영지▲  │
//   │ ~~신기루~~          (막다른 길)          │
//   │  ▲바위섬 시작 캠프   짠물 웅덩이들 ~~~ │
//   └──────────────────────────────┘
//
// 심리전 (CLAUDE.md 0번): 평평해서 멀리까지 보이지만, 멀리 보이는 "물"은 진짜 짠물일 수도, 다가가면 사라지는 신기루일 수도 있다.
// 모두 같은 신기루를 보지만 진짜인지는 직접 가 봐야 안다 = "가 볼까, 남의 말을 믿을까". 소금 기둥 숲과 바위섬 뒤는
// 시야가 끊겨서 몰래 함정·방해를 할 수 있는 곳이다 (CLAUDE.md 11번: 맵은 조금 넓게, 몰래 할 여유).
// 숫자를 바꾸고 메뉴 Mirage Crew → Region Test Maps → Q 를 다시 누르면 맵이 새로 만들어진다.
// =============================================================================
using UnityEngine;

public static class WideSaltFlatsLayout
{
    public const float BorderStart = 128f;     // 이 거리부터 먼 산 능선이 솟는다
    public const float BorderHeight = 30f;

    // ---------------------------------------------------------------- 길 (x, z)
    // 본길: 시작 캠프(남서) → 짠물 웅덩이 옆 → 쉼터 → 모루 바위 서쪽 → 출구 굴(북)
    public static readonly Vector2[] MainPath =
    {
        new Vector2(-104f, -114f), new Vector2(-84f, -98f), new Vector2(-58f, -86f), new Vector2(-30f, -74f),
        new Vector2(-8f, -52f), new Vector2(8f, -26f), new Vector2(14f, 0f), new Vector2(-2f, 24f),
        new Vector2(-24f, 40f), new Vector2(-30f, 64f), new Vector2(-16f, 86f), new Vector2(12f, 100f),
        new Vector2(34f, 112f), new Vector2(40f, 126f),
    };

    // 갈림길 1 (막다른 길): 남동쪽 짠물 웅덩이 지대. 진짜 웅덩이와 신기루가 섞여 있다.
    public static readonly Vector2[] BrineBranch =
    {
        new Vector2(-8f, -52f), new Vector2(26f, -62f), new Vector2(58f, -82f), new Vector2(84f, -106f),
    };

    // 갈림길 2 (막다른 길): 동쪽 바위섬 발치의 버려진 소금 광부 야영지.
    public static readonly Vector2[] MinerBranch =
    {
        new Vector2(14f, 0f), new Vector2(44f, -8f), new Vector2(72f, -4f), new Vector2(90f, 0f),
    };

    // 갈림길 3 (돌아오는 길): 좌초된 배를 지나 북쪽에서 본길로 다시 들어온다.
    public static readonly Vector2[] BargeLoop =
    {
        new Vector2(-2f, 24f), new Vector2(30f, 30f), new Vector2(58f, 44f), new Vector2(70f, 72f),
        new Vector2(50f, 94f), new Vector2(12f, 100f),
    };

    // 갈림길 4 (막다른 길): 북서쪽 소금 기둥 숲. 시야가 끊기는 미로 같은 곳, 끝에 큰 보물상자.
    public static readonly Vector2[] PillarBranch =
    {
        new Vector2(-24f, 40f), new Vector2(-56f, 44f), new Vector2(-84f, 58f), new Vector2(-104f, 84f),
    };

    public static readonly Vector2[][] AllPaths = { MainPath, BrineBranch, MinerBranch, BargeLoop, PillarBranch };

    // 길을 부드러운 곡선으로 다듬은 점들 (Catmull-Rom: 원래 점을 모두 지나면서 모서리를 둥글게).
    // 왜: 직선 구간을 이은 길은 위에서 보면 각진 다각형 같고, 땅 점이 1m 간격이라 가장자리가 톱니로 보였다 (2026-12-13 테스트 지적).
    // 땅 높이·길 칠하기·장식 피하기(거리 계산)는 이 곡선을 쓰고, 보물·상자·표지판 자리와 길 검사는 원래 점(AllPaths)을 그대로 쓴다.
    public static readonly Vector2[][] SmoothPaths = BuildSmoothPaths();

    private static Vector2[][] BuildSmoothPaths()
    {
        Vector2[][] result = new Vector2[AllPaths.Length][];
        for (int i = 0; i < AllPaths.Length; i++)
        {
            result[i] = WideRegionKit.SmoothLine(AllPaths[i], 6);
        }
        return result;
    }

    // ---------------------------------------------------------------- 장소
    public static Vector2 StartCamp => MainPath[0];
    public static Vector2 ExitMouth => MainPath[MainPath.Length - 1];
    public const float ExitTunnelDepth = 7f;
    public static readonly Vector2 RestCamp = new Vector2(22f, -14f);
    public const float CampClearRadius = 7f;
    public static Vector2 BrineEnd => BrineBranch[BrineBranch.Length - 1];
    public static Vector2 MinerCamp => MinerBranch[MinerBranch.Length - 1];
    public static Vector2 PillarEnd => PillarBranch[PillarBranch.Length - 1];
    public static readonly Vector2 BargeSpot = new Vector2(80f, 64f);      // 좌초된 배 (돌아오는 길 옆)
    public const float BargeYaw = 32f;
    public static readonly Vector2 PillarFieldCenter = new Vector2(-82f, 64f);
    public const float PillarFieldRadius = 30f;

    // ---------------------------------------------------------------- 바위섬 (x, z, 반지름, 높이)
    // 소금 바닥에서 솟은 어두운 바위 언덕. 옆면은 가팔라 못 오른다. 시야를 끊고 멀리서 길잡이가 된다.
    public static readonly Vector4[] Islands =
    {
        new Vector4(-130f, -100f, 20f, 12f),   // 시작 캠프 뒤
        new Vector4(-62f, -12f, 17f, 20f),
        new Vector4(112f, 6f, 15f, 16f),       // 광부 야영지 뒤
        new Vector4(22f, 62f, 13f, 24f),       // 모루 바위: 가장 높은 가운데 표지
        new Vector4(-44f, 112f, 12f, 12f),
        new Vector4(108f, -70f, 10f, 10f),
    };

    // ---------------------------------------------------------------- 물 (x, z, 반지름)
    // 진짜 짠물 웅덩이: 땅이 0.35m 파이고 물이 고여 있다. 들어가면 걸음이 느려진다.
    public static readonly Vector3[] BrinePools =
    {
        new Vector3(40f, -58f, 5.5f),
        new Vector3(50f, -100f, 7f),
        new Vector3(80f, -82f, 4.5f),
        new Vector3(-40f, -98f, 5f),
        new Vector3(44f, 50f, 4f),
    };
    public const float BrineDepth = 0.35f;
    public const float BrineSurfaceBelowRim = 0.08f;

    // 신기루 호수 (x, z, 땅을 고르는 반지름): 크고 길쭉한 은빛 호수 넷.
    // 눈높이에서 평평한 물을 멀리서 보면 땅의 잔 굴곡에 가려 얇은 띠로만 보인다. 그래서 호수 자리는 완만하게 솟은 둔덕(LakeRise) 위에 둔다.
    public static readonly Vector3[] MiragePools =
    {
        new Vector3(-6f, -108f, 35f),
        new Vector3(-96f, 10f, 29f),
        new Vector3(92f, 96f, 31f),
        new Vector3(92f, -44f, 27f),
    };

    // 호수 모양 (MiragePools와 같은 순서): x = 긴 반지름, y = 짧은 반지름, z = 길게 누운 방향(도). 땅 고르는 반지름보다 작아야 물 판이 땅 속에 묻히지 않는다.
    public static readonly Vector3[] LakeShapes =
    {
        new Vector3(34f, 12f, 10f),
        new Vector3(28f, 12f, -20f),
        new Vector3(30f, 13f, 25f),
        new Vector3(26f, 10f, -15f),
    };

    public const float LakeRiseHeight = 1.3f;   // 호수 둔덕 높이 (m). 반지름 안은 평평, 반지름 2배까지 천천히 내려간다

    /// <summary>호수 i번의 둘레 위 점. angleDegrees = 호수 안 타원 각도, scale = 1이면 물가 (1보다 크면 바깥)</summary>
    public static Vector2 LakeEdgePoint(int index, float angleDegrees, float scale)
    {
        Vector3 pool = MiragePools[index];
        Vector3 shape = LakeShapes[index];
        float a = angleDegrees * Mathf.Deg2Rad;
        float t = shape.z * Mathf.Deg2Rad;
        float px = Mathf.Cos(a) * shape.x * scale, py = Mathf.Sin(a) * shape.y * scale;
        return new Vector2(pool.x + px * Mathf.Cos(t) - py * Mathf.Sin(t), pool.y + px * Mathf.Sin(t) + py * Mathf.Cos(t));
    }

    /// <summary>호수 둔덕 높이 (0 ~ LakeRiseHeight)</summary>
    public static float LakeRise(float x, float z)
    {
        float best = 0f;
        for (int i = 0; i < MiragePools.Length; i++)
        {
            Vector3 p = MiragePools[i];
            float distance = new Vector2(x - p.x, z - p.y).magnitude;
            float rise = LakeRiseHeight * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(p.z, p.z * 2f, distance)));
            best = Mathf.Max(best, rise);
        }
        return best;
    }

    // ---------------------------------------------------------------- 높이

    /// <summary>(x, z)의 땅 높이. 길은 가장 가까운 길 점 높이로 고르게, 출구 굴 밑은 굴 바닥 아래로 판다.</summary>
    public static float Height(float x, float z)
    {
        float natural = NaturalHeight(x, z);
        float distance = DistanceFromPaths(x, z, out Vector2 nearest);
        float blend = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WideRegionKit.PathHalfWidth + 0.5f, WideRegionKit.PathHalfWidth + 4.5f, distance));
        float height = blend > 0f ? Mathf.Lerp(natural, NaturalHeight(nearest.x, nearest.y), blend) : natural;
        return WideRegionKit.CarveExitTunnel(x, z, height, ExitMouth, ExitFloorHeight(), ExitTunnelDepth);
    }

    /// <summary>소금 바닥의 아주 완만한 기복 (능선·섬 빼고). 웅덩이 둘레 높이를 정할 때도 쓴다.</summary>
    public static float FlatHeight(float x, float z)
    {
        return (Mathf.PerlinNoise(x * 0.01f + 3.1f, z * 0.01f + 7.7f) - 0.5f) * 1.2f
             + (Mathf.PerlinNoise(x * 0.04f + 1.3f, z * 0.04f + 2.9f) - 0.5f) * 0.3f;
    }

    public static float NaturalHeight(float x, float z)
    {
        float height = FlatHeight(x, z);

        // 압력 능선: 소금 껍질이 밀려 솟은 낮은 줄 (최대 0.45m, 폭 몇 m라 걸어서 넘는다)
        float ridgeNoise = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x * 0.028f + 9.2f, z * 0.028f + 4.4f) - 1f);
        float ridges = Mathf.Pow(ridgeNoise, 6f) * 0.45f;

        // 물 자리(진짜·신기루)는 능선을 지워 평평하게: 물 판이 능선 위에 떠 보이지 않게
        float pool = PoolInfluence(x, z, out float poolBase, out bool real, out float inside);
        height = Mathf.Lerp(height + ridges + LakeRise(x, z), poolBase, pool);
        if (real)
        {
            // 웅덩이 가운데로 갈수록 0.35m까지 파인다 (가장자리는 완만한 물가)
            height -= BrineDepth * Mathf.SmoothStep(0f, 1f, inside);
        }

        // 바위섬: 가파른 옆면 + 발치의 완만한 돌 비탈(너덜)
        float island = 0f;
        for (int i = 0; i < Islands.Length; i++)
        {
            Vector4 s = Islands[i];
            float dx = x - s.x, dz = z - s.y;
            float distance = Mathf.Sqrt(dx * dx + dz * dz);
            float angle = Mathf.Atan2(dz, dx);
            float ragged = 2.5f * Mathf.Sin(angle * 3f + i * 1.7f) + 1.2f * Mathf.Sin(angle * 7f + i);
            // 탁자 바위(메사)처럼 평평한 머리가 아니라 둥근 돔: 가장자리 3m는 가파른 바위 벽, 그 안은 가운데로 둥글게 솟는다
            float rise = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.z + ragged - 6f, s.z + ragged + 1.5f, distance));
            float dome = Mathf.Sqrt(Mathf.Clamp01(1f - (distance / (s.z + ragged + 1.5f)) * (distance / (s.z + ragged + 1.5f))));
            float top = s.w * (0.45f + 0.55f * dome) + (Mathf.PerlinNoise(x * 0.07f + i * 3f, z * 0.07f) - 0.5f) * 3f;
            float apron = 1.6f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.z, s.z + 11f, distance)));
            island = Mathf.Max(island, rise * top + apron);
        }

        // 가장자리 먼 산: 거리가 들쭉날쭉한 능선 (CLAUDE.md 11번: 규칙적인 벽 금지)
        // 경계 능선: 일정한 높이의 벽으로 보이지 않게 (CLAUDE.md §11)
        //  - 시작선은 큰 굽이(±6m)와 작은 굽이(±1.5m)로 들쭉날쭉
        //  - 높이는 자리마다 15~39m로 다르다 (낮은 안부와 높은 봉우리)
        //  - 오르막에 약한 층(사인 물결)을 얹어 무너진 층리처럼 턱이 진다. 기울기는 늘 0 이상이라 거꾸로 파이지 않는다
        float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z))
            + 12f * (Mathf.PerlinNoise(x * 0.012f + 5f, z * 0.012f + 1f) - 0.5f)
            + 3f * (Mathf.PerlinNoise(x * 0.05f + 11f, z * 0.05f + 3f) - 0.5f);
        float ridgeHeight = BorderHeight * (0.5f + 0.8f * Mathf.PerlinNoise(x * 0.02f + 21f, z * 0.02f + 8f));
        float ridgeRise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BorderStart, WideRegionKit.HalfSize - 2f, edge));
        float border = ridgeHeight * Mathf.Clamp01(ridgeRise + 0.018f * Mathf.Sin(ridgeRise * 18.85f)); // 계단 진폭 0.05 → 0.018: 위에서 볼 때 동심원 줄무늬가 덜 규칙적이게

        // 출구 굴을 감싸는 산: 입구 양옆은 가파른 절벽, 굴 바위 위는 바위 꼭대기보다 낮게 (PassageMouthBuilder.HillAroundMouth).
        // 예전 "9m 뒤까지 천천히 솟는 언덕"은 굴 바위 옆·위가 상자처럼 튀어나와 보였다 (원정 맵 테스트 지적 두 번).
        float exitHill = PassageMouthBuilder.HillAroundMouth(Mathf.Abs(x - ExitMouth.x), z - ExitMouth.y, 5.6f, 6.8f, ExitTunnelDepth, true);

        return height + island + border + exitHill;
    }

    /// <summary>
    /// 물 자리 영향 (0~1). 물 둘레 2m 바깥부터 0. poolBase = 그 물의 둘레 높이, real = 진짜 웅덩이인지,
    /// inside = 물 안쪽으로 들어간 정도 (가장자리 0 → 가운데 1).
    /// </summary>
    public static float PoolInfluence(float x, float z, out float poolBase, out bool real, out float inside)
    {
        poolBase = 0f;
        real = false;
        inside = 0f;
        float best = 0f;
        for (int k = 0; k < 2; k++)
        {
            Vector3[] pools = k == 0 ? BrinePools : MiragePools;
            for (int i = 0; i < pools.Length; i++)
            {
                Vector3 p = pools[i];
                float distance = new Vector2(x - p.x, z - p.y).magnitude;
                float influence = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(p.z + 0.5f, p.z + 3f, distance));
                if (influence > best)
                {
                    best = influence;
                    poolBase = FlatHeight(p.x, p.y) + LakeRise(p.x, p.y); // 호수 둔덕 높이를 포함 (물 판이 둔덕 위에 놓이게)
                    real = k == 0;
                    inside = Mathf.Clamp01(1f - distance / p.z);
                }
            }
        }
        return best;
    }

    /// <summary>웅덩이 물 표면 높이 (진짜 웅덩이 i번)</summary>
    public static float BrineSurface(int index)
    {
        Vector3 p = BrinePools[index];
        return FlatHeight(p.x, p.y) + LakeRise(p.x, p.y) - BrineSurfaceBelowRim;
    }

    private static float exitFloorCache = float.NaN;
    public static float ExitFloorHeight()
    {
        if (float.IsNaN(exitFloorCache))
        {
            exitFloorCache = NaturalHeight(ExitMouth.x, ExitMouth.y);
        }
        return exitFloorCache;
    }

    // ---------------------------------------------------------------- 도움 함수

    public static float DistanceFromPaths(float x, float z)
    {
        return WideRegionKit.DistanceFromPaths(SmoothPaths, x, z, out _);
    }

    public static float DistanceFromPaths(float x, float z, out Vector2 nearest)
    {
        return WideRegionKit.DistanceFromPaths(SmoothPaths, x, z, out nearest);
    }

    /// <summary>바위섬 위·옆면인지 (나무·소품 자리 고를 때 피한다)</summary>
    public static bool IsOnIsland(float x, float z, float margin)
    {
        for (int i = 0; i < Islands.Length; i++)
        {
            Vector4 s = Islands[i];
            if (new Vector2(x - s.x, z - s.y).magnitude < s.z + 4f + margin)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>물(진짜·신기루) 자리 안인지</summary>
    public static bool IsInPool(float x, float z, float margin)
    {
        return NearestPoolDistance(x, z) < margin;
    }

    // 가장 가까운 물 가장자리까지 거리 (물 안이면 음수)
    public static float NearestPoolDistance(float x, float z)
    {
        float best = float.MaxValue;
        foreach (Vector3[] pools in new[] { BrinePools, MiragePools })
        {
            for (int i = 0; i < pools.Length; i++)
            {
                best = Mathf.Min(best, new Vector2(x - pools[i].x, z - pools[i].y).magnitude - pools[i].z);
            }
        }
        return best;
    }
}
