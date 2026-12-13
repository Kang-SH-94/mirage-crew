// =============================================================================
// WideCanyonLayout.cs  (에디터 전용)
// 역할: "넓은 협곡" 지역(약 15분 플레이용, 300m x 300m)의 설계도. 땅 높이 공식, 길(본길·갈림길), 메사(탁자 바위),
//       마른 개울(와시), 랜드마크·쉼터·막다른 길 자리를 숫자로 정한다.
//       WideCanyonRegionBuilder가 이 값으로 땅·장식·보물·함정을 놓는다.
// 붙이는 곳: 어디에도 붙이지 않는다.
//
// 지도 (위가 북쪽 +z, 한 칸 약 50m):
//   ┌──────────────────────────────┐  가장자리: 넘을 수 없는 가파른 능선
//   │  막다른길2(큰 보물상자)  ▲출구 굴   │
//   │       ∩ 바위 아치                     │
//   │ ~~~~~~~~~ 마른 개울 ~~~~~~~ ▲바위 첨탑│
//   │   ■메사      쉼터(모닥불)   망루(돌아오는 길) │
//   │ 막다른길1(버려진 야영지)               │
//   │            ■메사          ■메사       │
//   │              시작 캠프                 │
//   └──────────────────────────────┘
//
// 왜 길을 크게 굽이치게 했나: 본길만 걸어도 약 450m (걷기 약 2분)이고, 갈림길 넷(막다른 길 셋, 돌아오는 길 하나)을
// 다 돌면 약 1km. 보물·상자·함정·쉼터를 들르며 15분쯤 걸리게 잡았다 (CLAUDE.md 11번: 지역 하나 약 15분).
// 숫자를 바꾸고 메뉴 Mirage Crew → Region Test Maps → W 를 다시 누르면 맵이 새로 만들어진다.
// =============================================================================
using UnityEngine;

public static class WideCanyonLayout
{
    // ---------------------------------------------------------------- 크기
    public const float HalfSize = 150f;          // 맵은 300m x 300m
    public const float BorderStart = 130f;       // 이 거리(가운데에서 가로·세로 중 먼 쪽)부터 능선이 솟는다
    public const float BorderHeight = 32f;       // 능선 높이 (경사 약 70도라 못 오른다)
    public const float PathHalfWidth = 1.5f;     // 흙길 폭의 절반 (둘이 나란히 걸을 정도)
    public const float ChunkSize = 50f;          // 땅 메시 한 조각 크기. 카메라 밖 조각은 통째로 그리지 않는다
    public const float GridStep = 1f;            // 땅 점 간격 (미터)

    // ---------------------------------------------------------------- 길 (x, z)
    // 본길: 시작 캠프(남) → 메사 사이 → 쉼터 → 마른 개울 건너기 → 바위 아치 → 출구 굴(북)
    public static readonly Vector2[] MainPath =
    {
        new Vector2(0f, -122f), new Vector2(12f, -106f), new Vector2(-8f, -90f), new Vector2(-40f, -74f),
        new Vector2(-64f, -55f), new Vector2(-56f, -35f), new Vector2(-24f, -18f), new Vector2(16f, -5f),
        new Vector2(44f, 12f), new Vector2(60f, 32f), new Vector2(48f, 52f), new Vector2(16f, 68f),
        new Vector2(-20f, 82f), new Vector2(-44f, 100f), new Vector2(-28f, 114f), new Vector2(0f, 126f),
    };

    // 갈림길 1 (막다른 길): 서쪽 버려진 야영지. 보물·상자·유물이 있다.
    public static readonly Vector2[] WestCampBranch =
    {
        new Vector2(-64f, -55f), new Vector2(-90f, -62f), new Vector2(-112f, -48f), new Vector2(-118f, -26f),
    };

    // 갈림길 2 (돌아오는 길): 동쪽 언덕을 돌아 망루를 지나 마른 개울에서 본길로 다시 들어온다.
    public static readonly Vector2[] EastLoopBranch =
    {
        new Vector2(16f, -5f), new Vector2(50f, -20f), new Vector2(84f, -12f), new Vector2(100f, 12f),
        new Vector2(88f, 40f), new Vector2(60f, 32f),
    };

    // 갈림길 3 (막다른 길): 바위 첨탑 밑 전망대.
    public static readonly Vector2[] SpireBranch =
    {
        new Vector2(48f, 52f), new Vector2(80f, 62f), new Vector2(104f, 80f),
    };

    // 갈림길 4 (막다른 길): 북서쪽 메사 틈의 숨은 공터. 큰 보물상자가 있다.
    public static readonly Vector2[] HiddenNookBranch =
    {
        new Vector2(-20f, 82f), new Vector2(-55f, 72f), new Vector2(-85f, 86f), new Vector2(-104f, 108f),
    };

    public static readonly Vector2[][] AllPaths = { MainPath, WestCampBranch, EastLoopBranch, SpireBranch, HiddenNookBranch };

    // ---------------------------------------------------------------- 장소
    public static Vector2 StartCamp => MainPath[0];
    public static Vector2 ExitMouth => MainPath[MainPath.Length - 1];
    public const float ExitTunnelDepth = 7f;
    public static readonly Vector2 RestCamp = new Vector2(36f, -1f);       // 본길 옆 쉼터 (모닥불)
    public const float CampClearRadius = 7f;
    public static readonly Vector2 TowerSpot = new Vector2(104f, 16f);     // 돌아오는 길의 망루
    public static readonly Vector2 SpireSpot = new Vector2(114f, 88f);     // 바위 첨탑 (멀리서 보이는 표지)
    public static Vector2 WestCampEnd => WestCampBranch[WestCampBranch.Length - 1];
    public static Vector2 NookEnd => HiddenNookBranch[HiddenNookBranch.Length - 1];

    // 바위 아치: 본길 (-44,100) → (-28,114) 가운데를 덮는다
    public static Vector2 ArchCenter => (MainPath[13] + MainPath[14]) * 0.5f;

    // ---------------------------------------------------------------- 메사 (탁자 바위)
    // 시야를 가리고 길을 굽게 만드는 큰 바위 언덕. 옆면은 70도 넘어 못 오른다.
    // (x, z, 반지름, 높이)
    public static readonly Vector4[] Mesas =
    {
        new Vector4(-100f, -100f, 18f, 14f),
        new Vector4(60f, -80f, 22f, 12f),
        new Vector4(-82f, 18f, 20f, 16f),
        new Vector4(100f, 112f, 18f, 13f),
        new Vector4(44f, 100f, 13f, 10f),
        new Vector4(-34f, 40f, 11f, 11f),
        new Vector4(-12f, -60f, 10f, 8f),
    };

    // ---------------------------------------------------------------- 마른 개울
    public const float WashDepth = 5f;
    public const float WashFloorHalfWidth = 4f;
    public const float WashTopHalfWidth = 13f;   // 둑 경사 약 30도: 걸어서 내려갔다 올라온다

    public static float WashCenterZ(float x)
    {
        return 40f + 8f * Mathf.Sin(x * 0.02f + 0.5f);
    }

    // ---------------------------------------------------------------- 높이

    /// <summary>(x, z)의 땅 높이. 길 근처는 길 가운데 높이로 고르게, 출구 굴 밑은 굴 바닥 아래로 판다.</summary>
    public static float Height(float x, float z)
    {
        float natural = NaturalHeight(x, z);
        // 길: 가장 가까운 길 점의 높이로 고른다 (옆으로 기울지 않게). 4m 바깥부터는 자연 지형.
        Vector2 nearest;
        float distance = DistanceFromPaths(x, z, out nearest);
        float blend = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PathHalfWidth + 0.5f, PathHalfWidth + 4.5f, distance));
        float height = blend > 0f ? Mathf.Lerp(natural, NaturalHeight(nearest.x, nearest.y), blend) : natural;
        return CarveExitTunnel(x, z, height);
    }

    // 길 고르기 전의 땅: 완만한 언덕 + 메사 + 마른 개울 + 가장자리 능선
    public static float NaturalHeight(float x, float z)
    {
        float hills = (Mathf.PerlinNoise(x * 0.008f + 11.3f, z * 0.008f + 4.7f) - 0.5f) * 12f
                    + (Mathf.PerlinNoise(x * 0.025f + 2.1f, z * 0.025f + 8.9f) - 0.5f) * 4f;

        float mesa = 0f;
        for (int i = 0; i < Mesas.Length; i++)
        {
            Vector4 m = Mesas[i];
            float dx = x - m.x, dz = z - m.y;
            float distance = Mathf.Sqrt(dx * dx + dz * dz);
            // 둘레가 들쭉날쭉하게: 방향에 따라 반지름이 3m쯤 달라진다
            float angle = Mathf.Atan2(dz, dx);
            float ragged = 3f * Mathf.Sin(angle * 3f + i) + 1.5f * Mathf.Sin(angle * 7f + i * 2.3f);
            float rise = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(m.z + ragged - 3f, m.z + ragged + 3f, distance));
            // 윗면은 평평하지 않게 조금 울퉁불퉁
            float top = m.w + (Mathf.PerlinNoise(x * 0.06f + i, z * 0.06f) - 0.5f) * 1.5f;
            mesa = Mathf.Max(mesa, rise * top);
        }

        float washDistance = Mathf.Abs(z - WashCenterZ(x));
        float wash = -WashDepth * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WashFloorHalfWidth, WashTopHalfWidth, washDistance)));

        float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) + 5f * (Mathf.PerlinNoise(x * 0.03f + 5f, z * 0.03f + 1f) - 0.5f);
        float border = BorderHeight * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BorderStart, HalfSize - 3f, edge));

        // 출구 굴을 감싸는 산: 입구 양옆은 가파른 절벽, 굴 바위 위는 바위 꼭대기보다 낮게 (PassageMouthBuilder.HillAroundMouth).
        // 예전 "9m 뒤까지 천천히 솟는 언덕"은 굴 바위 옆·위가 상자처럼 튀어나와 보였다 (원정 맵 테스트 지적 두 번).
        float exitHill = PassageMouthBuilder.HillAroundMouth(Mathf.Abs(x - ExitMouth.x), z - ExitMouth.y, 5.6f, 6.8f, ExitTunnelDepth, true);

        return hills + mesa + wash + border + exitHill;
    }

    // 출구 굴 밑: 굴 바닥보다 낮게 판다 (땅이 굴 바닥을 뚫고 올라오지 않게)
    private static float exitFloorCache = float.NaN;
    public static float ExitFloorHeight()
    {
        if (float.IsNaN(exitFloorCache))
        {
            exitFloorCache = NaturalHeight(ExitMouth.x, ExitMouth.y);
        }
        return exitFloorCache;
    }

    private static float CarveExitTunnel(float x, float z, float height)
    {
        float along = z - ExitMouth.y; // 굴은 정북(+z)으로 뚫린다
        // 굴 바위 몸통 위: 땅(가장자리 능선 등)이 바위 꼭대기를 넘어 바위를 덮지 않게 누른다 (PassageMouthBuilder.HillAroundMouth와 짝)
        if (PassageMouthBuilder.TryGetOuterTop(Mathf.Abs(x - ExitMouth.x), along, 5.6f, 6.8f, ExitTunnelDepth, true, out float rockTop))
        {
            height = Mathf.Min(height, ExitFloorHeight() + rockTop - 0.5f);
        }
        // 굴 끝에서 왼쪽으로 꺾여 더 내려가는 굴(PassageMouthDeepBend) 밑도 판다 (뒤 산 비탈이 꺾인 굴 안을 가로지르지 않게)
        if (PassageMouthDeepBend.TryGetFloor(x - ExitMouth.x, along, ExitTunnelDepth, -1f, out float bendFloor))
        {
            height = Mathf.Min(height, ExitFloorHeight() + bendFloor);
        }
        if (along < -1f || along > ExitTunnelDepth + 1.5f || Mathf.Abs(x - ExitMouth.x) > PassageMouthBuilder.CutHalfWidth + 1f)
        {
            return height;
        }
        float ratio = Mathf.Clamp01(along / ExitTunnelDepth);
        float floor = ExitFloorHeight() - PassageMouthBuilder.FloorDrop(ratio) - 0.15f;
        return along < 0f ? Mathf.Min(height, ExitFloorHeight()) : Mathf.Min(height, floor);
    }

    // ---------------------------------------------------------------- 거리 도움 함수

    public static float DistanceFromPaths(float x, float z)
    {
        return DistanceFromPaths(x, z, out _);
    }

    /// <summary>가장 가까운 길까지 거리와 그 점 (out = 함수가 값을 하나 더 돌려주는 칸)</summary>
    public static float DistanceFromPaths(float x, float z, out Vector2 nearest)
    {
        Vector2 p = new Vector2(x, z);
        float best = float.MaxValue;
        nearest = p;
        for (int k = 0; k < AllPaths.Length; k++)
        {
            Vector2[] line = AllPaths[k];
            for (int i = 0; i < line.Length - 1; i++)
            {
                Vector2 a = line[i], b = line[i + 1];
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                Vector2 c = a + ab * t;
                float d = (p - c).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    nearest = c;
                }
            }
        }
        return Mathf.Sqrt(best);
    }

    /// <summary>
    /// 길 위 점: line의 segment번째 구간에서 t(0~1)만큼 간 자리에서, 진행 방향 오른쪽으로 side미터 옆 (왼쪽은 음수).
    /// 보물·함정·상자를 "길에서 조금 벗어난 자리"에 놓을 때 쓴다.
    /// </summary>
    public static Vector2 BesidePath(Vector2[] line, int segment, float t, float side)
    {
        Vector2 a = line[segment], b = line[segment + 1];
        Vector2 direction = (b - a).normalized;
        Vector2 right = new Vector2(direction.y, -direction.x);
        return Vector2.Lerp(a, b, t) + right * side;
    }

    /// <summary>점에서 가장 가까운 길 쪽을 보는 방향 (도). 상자·함정이 길을 보게 돌릴 때 쓴다.</summary>
    public static float YawTowardPath(Vector2 position)
    {
        DistanceFromPaths(position.x, position.y, out Vector2 nearest);
        Vector2 toward = nearest - position;
        return toward.sqrMagnitude < 0.0001f ? 0f : Mathf.Atan2(toward.x, toward.y) * Mathf.Rad2Deg;
    }

    /// <summary>메사 위나 옆면인지 (나무·바위·보물 자리 고를 때 피한다)</summary>
    public static bool IsOnMesa(float x, float z, float margin)
    {
        for (int i = 0; i < Mesas.Length; i++)
        {
            Vector4 m = Mesas[i];
            if (new Vector2(x - m.x, z - m.y).magnitude < m.z + 5f + margin)
            {
                return true;
            }
        }
        return false;
    }
}
