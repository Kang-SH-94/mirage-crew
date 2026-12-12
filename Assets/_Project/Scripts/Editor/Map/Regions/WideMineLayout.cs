// =============================================================================
// WideMineLayout.cs  (에디터 전용)
// 역할: "I 버려진 노천 광산" 지역(약 15분, 300m x 300m)의 설계도.
//       땅 한가운데 파인 타원형 계단식 구덩이(층 넷 + 바닥), 층을 따라 나선으로 내려가는 운반로(본길),
//       구덩이 둘레 버력 더미(캐낸 돌을 쌓은 언덕), 서쪽 가장자리 수직갱 망루 야영지, 사다리 지름길,
//       구덩이 바닥 고인 물과 출구 갱도 자리를 숫자로 정한다.
//       WideMineRegionBuilder가 이 값으로 땅·구조물·보물·함정을 놓는다.
// 붙이는 곳: 어디에도 붙이지 않는다.
//
// 지도 (위가 북쪽 +z, 한 칸 약 50m):
//   ┌──────────────────────────────┐  가장자리: 버력 더미와 능선
//   │      ┌ 1층 수레 마당(막다른 길, 막힌 갱도) ┐     │
//   │ 수직갱  │   2층 쉼터 ─── 2층 ──┐           │     │
//   │ 망루    │   3층  ┌바닥: 출구 갱도┐  사다리 │     │
//   │ 야영지  │        └ 고인 물·유물 ┘  지름길  │     │
//   │ (막다른)└── 운반로가 동→북→서→남으로 감아 내려간다 ┘     │
//   │                시작 캠프 (남)                      │
//   └──────────────────────────────┘
//
// 층 높이: 가장자리 0m → 1층 -7m → 2층 -14m → 3층 -21m(북쪽은 -18m 턱) → 바닥 -27m.
// 층 사이 벽은 7m 높이의 가파른 바위(70~80도, 오를 수 없다). 운반로는 경사 8~15%.
//
// 심리전 (CLAUDE.md 0번): 위층에 선 사람은 아래층 대원이 무엇을 하는지 다 내려다보지만, 아래에서는 위가 잘 안 보인다
// (높은 자리 = 정보). 사다리 지름길은 빠르지만 한 사람씩만 오르내리고, 위아래 끝에서 무슨 일이 있었는지 서로 모른다.
// 운반로의 굴러오는 바위 함정은 밟은 사람보다 앞사람을 친다 → "누가 밟았지?"
// 숫자를 바꾸고 메뉴 Mirage Crew → Region Test Maps → S 를 다시 누르면 맵이 새로 만들어진다.
// =============================================================================
using UnityEngine;

public static class WideMineLayout
{
    // ---------------------------------------------------------------- 구덩이 모양
    // 구덩이는 가운데 PitCenter, 동서 반지름 PitRadiusX, 남북 반지름 PitRadiusZ인 타원이다.
    // 타원 안 "비율 거리" s (가운데 0, 타원 둘레 1)로 층을 나눈다.
    public static readonly Vector2 PitCenter = new Vector2(0f, 18f);
    public const float PitRadiusX = 78f;
    public const float PitRadiusZ = 64f;

    // 층 벽이 있는 비율 거리 (바깥 → 안쪽). 벽 바깥이 위층, 안쪽이 아래층.
    public static readonly float[] WallRatios = { 0.93f, 0.73f, 0.55f, 0.38f };
    // 층 높이 (1층, 2층, 3층, 바닥). 가장자리(0층)는 자연 땅 높이.
    public const float Bench1 = -7f;
    public const float Bench2 = -14f;
    public const float Bench3 = -21f;
    public const float Bench3North = -18f; // 북쪽 3층은 3m 높은 턱: 그 밑으로 출구 갱도가 뚫린다 (갱도 위 바위가 두껍게)
    public const float PitFloor = -27f;
    private const float WallHalfWidth = 0.02f;       // 벽 두께(비율): 0.04 ≈ 2.6~3.1m → 7m 높이면 70~80도
    private const float LadderWallHalfWidth = 0.007f; // 사다리 자리는 벽을 더 곧게 깎았다 (사다리가 기대어 선다)

    public const float BorderStart = 128f;
    public const float BorderHeight = 22f;

    // "자연 땅 높이를 쓴다"는 표시 (길 점의 y). 구덩이 밖 길은 땅을 따라간다.
    public const float Natural = -999f;

    // ---------------------------------------------------------------- 길 (x, 높이, z)
    // 본길: 시작 캠프(남) → 가장자리 → 운반로(동쪽으로 감아 1층) → 1층 → 2층 → 쉼터 → 3층 → 바닥 → 출구 갱도(북쪽 벽)
    // 운반로 점은 타원 각도와 비율 거리로 계산한 값이다 (계산: 각도 -100→-40도 1.06→0.83 등).
    public static readonly Vector3[] MainPath3 =
    {
        new Vector3(-20f, Natural, -122f),
        new Vector3(-8f, Natural, -102f),
        new Vector3(-20f, Natural, -80f),
        new Vector3(-15f, Natural, -62f),
        new Vector3(-14.4f, 0f, -48.8f),      // 4: 가장자리에서 운반로 시작
        new Vector3(6.8f, -1.75f, -45.9f),
        new Vector3(25.2f, -3.5f, -38.8f),
        new Vector3(39.7f, -5.25f, -28.5f),
        new Vector3(49.6f, -7f, -16.1f),      // 8: 1층 도착
        new Vector3(63.8f, -7f, 8.8f),
        new Vector3(60.8f, -7f, 36.2f),       // 10: 1층 갈림길 (수레 마당 / 2층 내려가는 길)
        new Vector3(50.7f, -8.75f, 45.8f),
        new Vector3(38.7f, -10.5f, 52.7f),
        new Vector3(25.8f, -12.25f, 56.6f),
        new Vector3(12.9f, -14f, 57.6f),      // 14: 2층 도착 (사다리 지름길 길이 합류)
        new Vector3(-12.9f, -14f, 57.6f),
        new Vector3(-35.3f, -14f, 47f),       // 16: 2층 쉼터 앞
        new Vector3(-48.2f, -14f, 28.6f),
        new Vector3(-47.2f, -15.4f, 18.7f),
        new Vector3(-43.3f, -16.8f, 9.8f),
        new Vector3(-37.2f, -18.2f, 2.5f),
        new Vector3(-29.4f, -19.6f, -3f),
        new Vector3(-20.8f, -21f, -6.4f),     // 22: 3층 도착
        new Vector3(-15.3f, -21f, -9f),
        new Vector3(-5f, -22f, -10f),
        new Vector3(4.7f, -23f, -8.6f),
        new Vector3(13.1f, -24f, -5.1f),
        new Vector3(19.4f, -25f, 0.1f),
        new Vector3(23.4f, -26f, 6.2f),
        new Vector3(24.9f, -27f, 12.5f),      // 29: 바닥 도착
        new Vector3(10f, -27f, 24f),          // 30: 바닥 갈림길 (고인 물 쪽)
        new Vector3(1f, -27f, 34f),
        new Vector3(0f, -27f, 40.5f),         // 32: 출구 갱도 입구
    };

    // 갈림길 1 (막다른 길): 1층을 따라 북서쪽 수레 마당. 끝은 판자로 막은 옛 갱도 입구와 큰 상자.
    public static readonly Vector3[] CartYardBranch3 =
    {
        new Vector3(60.8f, -7f, 36.2f),
        new Vector3(52f, -7f, 53.8f),
        new Vector3(34.4f, -7f, 66f),
        new Vector3(12.9f, -7f, 72.7f),
        new Vector3(-10f, -7f, 73.1f),
        new Vector3(-31.9f, -7f, 67.2f),
    };

    // 갈림길 2 (지름길): 1층 동쪽 사다리로 2층에 내려와, 2층 안쪽을 따라 본길 14번 점에 합류한다.
    // 운반로(본길 10~14)를 돌지 않아도 된다. 사다리 위 끝은 1층 본길 9번 점 바로 옆이다.
    public static readonly Vector3[] LadderFootPath3 =
    {
        new Vector3(51.5f, -14f, 18f),   // 사다리 발치에서 4m 안쪽 (더 가까우면 길 높이 맞춤이 사다리 벽을 깎아 내린다)
        new Vector3(45.2f, -14f, 27.9f),
        new Vector3(40.5f, -14f, 37.2f),
        new Vector3(33.1f, -14f, 45.2f),
        new Vector3(23.4f, -14f, 51.3f),
        new Vector3(12.9f, -14f, 57.6f),
    };

    // 갈림길 3 (막다른 길): 구덩이 밖 서쪽 가장자리를 따라 수직갱 망루와 버려진 광부 야영지.
    public static readonly Vector3[] HeadframeBranch3 =
    {
        new Vector3(-15f, Natural, -62f),
        new Vector3(-48f, Natural, -66f),
        new Vector3(-82f, Natural, -50f),
        new Vector3(-104f, Natural, -24f),
        new Vector3(-110f, Natural, 2f),
    };

    // 갈림길 4 (막다른 길): 바닥 고인 물 가장자리 (유물이 있는 곳).
    public static readonly Vector3[] SumpBranch3 =
    {
        new Vector3(10f, -27f, 24f),
        new Vector3(-2f, -27f, 17f),
        new Vector3(-5f, -27f, 13f),
    };

    public static readonly Vector3[][] AllPaths3 = { MainPath3, CartYardBranch3, LadderFootPath3, HeadframeBranch3, SumpBranch3 };

    // 공용 도구(WideRegionKit)는 2D 길(x, z)을 쓰므로 같은 길을 2D로도 만들어 둔다.
    public static readonly Vector2[] MainPath = Flatten(MainPath3);
    public static readonly Vector2[] CartYardBranch = Flatten(CartYardBranch3);
    public static readonly Vector2[] LadderFootPath = Flatten(LadderFootPath3);
    public static readonly Vector2[] HeadframeBranch = Flatten(HeadframeBranch3);
    public static readonly Vector2[] SumpBranch = Flatten(SumpBranch3);
    public static readonly Vector2[][] AllPaths = { MainPath, CartYardBranch, LadderFootPath, HeadframeBranch, SumpBranch };

    // ---------------------------------------------------------------- 장소
    public static Vector2 StartCamp => MainPath[0];
    public static Vector2 ExitMouth => MainPath[MainPath.Length - 1];
    public const float ExitTunnelDepth = 7f;
    public const float CampClearRadius = 7f;
    // 2층 쉼터: 운반로가 꺾이는 넓은 터(층보다 넓게 평평히 깎은 원). 쉼터 가운데.
    public static readonly Vector2 RestCamp = new Vector2(-33.5f, 41f);
    public const float LandingRadius = 10f;
    public static Vector2 CartYardEnd => CartYardBranch[CartYardBranch.Length - 1];
    public static Vector2 HeadframeCampEnd => HeadframeBranch[HeadframeBranch.Length - 1];
    public static Vector2 SumpEnd => SumpBranch[SumpBranch.Length - 1];
    // 수직갱 망루: 야영지 동쪽, 구덩이 가장자리 쪽 (구덩이 안에서도 하늘에 탑이 보인다 = 길잡이)
    public static readonly Vector2 Headframe = new Vector2(-96f, 12f);
    // 사다리: 1층 → 2층 벽 (동쪽, 타원 각도 0도). 윗끝은 1층 가장자리, 아래끝은 2층 바닥.
    public static readonly Vector2 LadderTop = new Vector2(58.1f, 18f);
    public static readonly Vector2 LadderFoot = new Vector2(55.8f, 18f);
    // 바닥 고인 물 (x, z, 반지름, 바닥 높이) — 물 높이 SumpWaterLevel
    public static readonly Vector4 SumpPool = new Vector4(-12f, 8f, 6.5f, -28.1f);
    public const float SumpWaterLevel = -27.35f;

    // 구덩이 밖 버력 더미 (x, z, 반지름, 높이): 캐낸 돌을 쌓은 납작한 언덕. 윗면이 평평하고 옆은 약 35도 (오를 수 있다).
    public static readonly Vector4[] SpoilHeaps =
    {
        new Vector4(96f, -86f, 24f, 8f),
        new Vector4(-100f, 92f, 26f, 11f),
        new Vector4(98f, 96f, 20f, 7f),
        new Vector4(-70f, -108f, 16f, 5f),
        new Vector4(108f, 10f, 14f, 6f),
    };

    // ---------------------------------------------------------------- 높이

    /// <summary>(x, z)의 땅 높이: 구덩이·버력 더미 위에 길(운반로)을 깎아 넣고, 출구 갱도 밑을 판다.</summary>
    public static float Height(float x, float z)
    {
        float baseHeight = PitHeight(x, z);
        // 길마다 "얼마나 가까운가(0~1)"와 "그 길이 원하는 높이"를 재서 가중 평균한다.
        // 가장 가까운 길 하나만 쓰면, 높이가 다른 두 길(운반로와 1층 길) 사이에서 땅이 계단처럼 툭 끊긴다.
        float weightSum = 0f, pull = 0f;
        for (int i = 0; i < AllPaths3.Length; i++)
        {
            float distance = NearestOnPath(AllPaths3[i], x, z, out Vector2 nearest, out float pathHeight);
            float weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WideRegionKit.PathHalfWidth + 0.5f, WideRegionKit.PathHalfWidth + 4.5f, distance));
            if (weight <= 0f)
            {
                continue;
            }
            if (pathHeight <= Natural + 1f)
            {
                pathHeight = PitHeight(nearest.x, nearest.y); // 구덩이 밖 길: 길 가운데 땅 높이로 고르게
            }
            weightSum += weight;
            pull += weight * (pathHeight - baseHeight);
        }
        float height = baseHeight + (weightSum > 0f ? pull / Mathf.Max(1f, weightSum) : 0f);
        return WideRegionKit.CarveExitTunnel(x, z, height, ExitMouth, PitFloor, ExitTunnelDepth);
    }

    /// <summary>타원 안 비율 거리 s (가운데 0, 둘레 1)와 타원 각도(도)</summary>
    public static float PitRatio(float x, float z, out float angleDegrees)
    {
        float u = (x - PitCenter.x) / PitRadiusX;
        float v = (z - PitCenter.y) / PitRadiusZ;
        angleDegrees = Mathf.Atan2(v, u) * Mathf.Rad2Deg;
        return Mathf.Sqrt(u * u + v * v);
    }

    /// <summary>타원 각도 angle(도), 비율 거리 ratio 자리의 (x, z)</summary>
    public static Vector2 PitPoint(float angleDegrees, float ratio)
    {
        float a = angleDegrees * Mathf.Deg2Rad;
        return new Vector2(PitCenter.x + PitRadiusX * Mathf.Cos(a) * ratio, PitCenter.y + PitRadiusZ * Mathf.Sin(a) * ratio);
    }

    /// <summary>길 빼고: 자연 땅 + 버력 더미 + 계단식 구덩이 + 쉼터 터 + 고인 물</summary>
    public static float PitHeight(float x, float z)
    {
        float natural = NaturalHeight(x, z);
        float ratio = PitRatio(x, z, out float angle);
        if (ratio > WallRatios[0] + 0.08f)
        {
            return natural;
        }
        // 벽 자리를 조금씩 흔든다 (자로 그은 타원처럼 보이지 않게): 큰 굽이 ±0.9m + 벽마다 잔 굴곡
        float sway = 0.012f * (Mathf.PerlinNoise(x * 0.045f + 3f, z * 0.045f + 7f) - 0.5f) * 2f;

        // 북쪽 3층 턱: 각도 90도(북) 둘레 ±22도는 -18m, ±36도 밖은 -21m. 사이는 완만한 비탈(약 27도).
        float north = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(22f, 36f, Mathf.Abs(Mathf.DeltaAngle(angle, 90f))));
        float bench3 = Mathf.Lerp(Bench3, Bench3North, north);
        float ladderMask = LadderMask(x, z);

        float upper = natural;
        float height = natural;
        for (int i = 0; i < WallRatios.Length; i++)
        {
            float lower = i == 0 ? Bench1 : i == 1 ? Bench2 : i == 2 ? bench3 : PitFloor;
            // 벽 굴곡 두 겹 (약 5m 굽이 + 약 2m 굽이): 깎아낸 바위 면이 매끈한 띠로 보이지 않게
            float jag = 0.006f * (Mathf.PerlinNoise(x * 0.2f + i * 5f, z * 0.2f + i * 3f) - 0.5f) * 2f
                + 0.006f * (Mathf.PerlinNoise(x * 0.45f + i * 9f, z * 0.45f + i * 2f) - 0.5f) * 2f;
            float halfWidth = i == 1 ? Mathf.Lerp(WallHalfWidth, LadderWallHalfWidth, ladderMask) : WallHalfWidth;
            float wall = WallRatios[i] + sway + jag;
            float below = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(wall + halfWidth, wall - halfWidth, ratio));
            height += (lower - upper) * below;
            upper = lower;
        }

        // 층 바닥의 얕은 기복 (자갈이 쓸려 내려온 자국). 구덩이 밖에는 없다.
        float inside = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WallRatios[0], WallRatios[0] - 0.03f, ratio));
        height += inside * 0.25f * (Mathf.PerlinNoise(x * 0.08f + 41f, z * 0.08f + 9f) - 0.5f);

        // 2층 쉼터 터: 층 폭보다 넓게 평평히 깎은 원 (안쪽은 3층 위로 내민 단)
        float landing = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LandingRadius - 1f, LandingRadius + 3f, (new Vector2(x, z) - RestCamp).magnitude));
        height = Mathf.Lerp(height, Bench2, landing);

        // 바닥 고인 물웅덩이
        float pool = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SumpPool.z - 2.5f, SumpPool.z + 1f, new Vector2(x - SumpPool.x, z - SumpPool.y).magnitude));
        height = Mathf.Lerp(height, SumpPool.w, pool);
        return height;
    }

    /// <summary>구덩이 밖 자연 땅: 얕은 기복 + 버력 더미 + 경계 능선</summary>
    public static float NaturalHeight(float x, float z)
    {
        float height = 0.35f + (Mathf.PerlinNoise(x * 0.018f + 2f, z * 0.018f + 6f) - 0.5f) * 1.4f
            + Mathf.Pow(Mathf.PerlinNoise(x * 0.09f + 5f, z * 0.09f + 1f), 3f) * 0.5f;

        // 버력 더미: 윗면 평평(반지름의 45%까지), 옆은 쌓인 돌 비탈. 윗면 가장자리에 계단처럼 한 번 더 쌓은 턱.
        for (int i = 0; i < SpoilHeaps.Length; i++)
        {
            Vector4 heap = SpoilHeaps[i];
            Vector2 offset = new Vector2(x - heap.x, z - heap.y);
            float angle = Mathf.Atan2(offset.y, offset.x);
            float radius = heap.z * (1f + 0.08f * Mathf.Sin(angle * 3f + i) + 0.04f * Mathf.Sin(angle * 7f + i * 2f));
            float d = offset.magnitude;
            float rise = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius * 0.45f, radius, d));
            float terrace = 0.82f + 0.18f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius * 0.4f, radius * 0.3f, d));
            height = Mathf.Max(height, height * 0.3f + heap.w * rise * terrace);
        }

        // 경계 능선: 높이·시작선이 들쭉날쭉 (CLAUDE.md 11번: 일정한 벽 금지)
        float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z))
            + 12f * (Mathf.PerlinNoise(x * 0.012f + 5f, z * 0.012f + 1f) - 0.5f)
            + 3f * (Mathf.PerlinNoise(x * 0.05f + 11f, z * 0.05f + 3f) - 0.5f);
        float ridgeHeight = BorderHeight * (0.5f + 0.8f * Mathf.PerlinNoise(x * 0.02f + 21f, z * 0.02f + 8f));
        float ridgeRise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BorderStart, WideRegionKit.HalfSize - 2f, edge));
        return height + ridgeHeight * Mathf.Clamp01(ridgeRise + 0.05f * Mathf.Sin(ridgeRise * 18.85f));
    }

    // 사다리 자리(1층→2층 벽, 동쪽) 둘레 1.5m 안 = 1, 3.5m 밖 = 0
    private static float LadderMask(float x, float z)
    {
        if (Mathf.Abs(x - LadderTop.x) > 8f)
        {
            return 0f;
        }
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.5f, 3.5f, Mathf.Abs(z - LadderTop.y)));
    }

    // ---------------------------------------------------------------- 도움 함수

    /// <summary>길(높이 있는 점들)에서 가장 가까운 점과 그 자리의 길 높이. 두 끝이 다 Natural인 구간은 Natural을 돌려준다.</summary>
    public static float NearestOnPath(Vector3[] line, float x, float z, out Vector2 nearest, out float pathHeight)
    {
        float best = float.MaxValue;
        nearest = Vector2.zero;
        pathHeight = Natural;
        Vector2 p = new Vector2(x, z);
        for (int i = 0; i < line.Length - 1; i++)
        {
            Vector2 a = new Vector2(line[i].x, line[i].z);
            Vector2 b = new Vector2(line[i + 1].x, line[i + 1].z);
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            Vector2 q = a + ab * t;
            float d = (p - q).sqrMagnitude;
            if (d < best)
            {
                best = d;
                nearest = q;
                bool naturalA = line[i].y <= Natural + 1f;
                bool naturalB = line[i + 1].y <= Natural + 1f;
                if (naturalA && naturalB)
                {
                    pathHeight = Natural; // 두 끝 다 자연 땅: 부르는 쪽이 길 가운데 땅 높이를 쓴다
                }
                else
                {
                    // 한 끝만 자연 땅(가장자리 → 운반로 시작): 자연 땅 끝은 그 자리 땅 높이로 보고 이어 준다 (턱이 생기지 않게)
                    float heightA = naturalA ? PitHeight(a.x, a.y) : line[i].y;
                    float heightB = naturalB ? PitHeight(b.x, b.y) : line[i + 1].y;
                    pathHeight = Mathf.Lerp(heightA, heightB, t);
                }
            }
        }
        return Mathf.Sqrt(best);
    }

    public static float DistanceFromPaths(float x, float z)
    {
        return WideRegionKit.DistanceFromPaths(AllPaths, x, z, out _);
    }

    /// <summary>구덩이 안(가장자리 벽 안쪽)인지</summary>
    public static bool InsidePit(float x, float z)
    {
        return PitRatio(x, z, out _) < WallRatios[0];
    }

    /// <summary>바닥 고인 물에 잠긴 자리인지</summary>
    public static bool IsWet(float x, float z, float margin)
    {
        return Height(x, z) < SumpWaterLevel + margin;
    }

    private static Vector2[] Flatten(Vector3[] line)
    {
        Vector2[] flat = new Vector2[line.Length];
        for (int i = 0; i < line.Length; i++)
        {
            flat[i] = new Vector2(line[i].x, line[i].z);
        }
        return flat;
    }
}
