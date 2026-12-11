// =============================================================================
// TestMapLayout.cs  (에디터 전용)
// 역할: 테스트 맵의 "설계도". 땅 높이, 협곡(절벽) 위치, 길, 캠프 자리를 숫자와 공식으로 정한다.
//       지형 메시, 나무·풀 배치, 다리, 함정 위치가 모두 이 파일의 값을 기준으로 맞춰진다.
// 붙이는 곳: 어디에도 붙이지 않는다. 맵 만들기 도구들이 불러 쓴다.
//
// 맵 모양 (위에서 본 모습, 위쪽이 북쪽 +z):
//   ┌──────────────────────────┐  가장자리: 점점 높아지는 언덕 (오를 수 없는 자연 경계)
//   │      나무숲      ◇ 보물  │
//   │ ~~~~~~~~ 협곡 ~~~~~~~~~~ │  가운데를 가로지르는 깊은 협곡. 길이 지나는 곳에 밧줄 다리
//   │   바위 계단    언덕      │
//   │         캠프(시작)       │
//   └──────────────────────────┘
//
// 숫자를 바꾸고 메뉴 Mirage Crew → Build Test Map 을 다시 누르면 맵이 새로 만들어진다.
// =============================================================================
using UnityEngine;

public static class TestMapLayout
{
    // ---------------------------------------------------------------- 크기
    public const float MapHalfSize = 40f;          // 맵은 80m x 80m (예전 40m보다 넓게: 몰래 행동할 공간)
    public const float GridStep = 0.5f;            // 지형 점 간격. 작을수록 매끈하지만 점이 늘어난다
    public const float BorderHillWidth = 7f;       // 가장자리 언덕이 시작되는 폭
    public const float BorderHillHeight = 9f;      // 가장자리 언덕 높이 (경사가 45도를 넘어 못 올라간다)

    // ---------------------------------------------------------------- 협곡
    public const float ChasmBaseZ = 6f;            // 협곡 가운데 줄의 z 위치 (x = 0일 때)
    public const float ChasmBend = 3f;             // 협곡이 양 끝으로 갈수록 남쪽으로 휘는 정도
    public const float ChasmFloorHalfWidth = 3f;   // 바닥 폭의 절반
    public const float ChasmTopHalfWidth = 4.5f;   // 위쪽(절벽 끝) 폭의 절반
    public const float ChasmFloorHeight = -16f;    // 바닥 높이. 플레이어는 -10 아래로 떨어지면 부활한다

    // ---------------------------------------------------------------- 길과 장소
    public const float PathHalfWidth = 1.3f;       // 흙길 폭의 절반
    public static readonly Vector2 CampCenter = new Vector2(0f, -27f);
    public const float CampRadius = 6f;            // 캠프 주변은 평평하고 나무가 없다
    public static readonly Vector2 HillCenter = new Vector2(19f, -8f);
    public const float HillHeight = 3.5f;
    public const float HillRadius = 6f;            // 언덕 경사가 완만해서 걸어서 오를 수 있다

    // ---------------------------------------------------------------- 구덩이 함정 (꺼지는 땅)
    // 지형을 실제로 파낸다. 위는 함정 덮개가 가린다. 길에서 조금 떨어진 지름길 풀밭.
    // 길 가장자리에서 0.4m쯤 비켜 있다 (길만 따라가면 안 빠지고, 보물 쪽 지름길로 가면 빠진다).
    public static readonly Vector2[] PitfallCenters = { new Vector2(0.3f, 22.8f) };
    public const float PitRimRadius = 2.3f;     // 구덩이 가장자리 반지름 (덮개 크기와 맞춘다). 지름 약 4.6m
    public const float PitFloorRadius = 1.5f;   // 바닥 반지름. 벽이 가팔라(약 70도) 걸어서 못 올라간다
    public const float PitDepth = 2.4f;         // 깊이. 키(2m)보다 깊고 점프 높이(1.2m)의 두 배라서 점프로는 못 나온다
    // 빠져나오는 통나무 경사로가 놓인 방향 (구덩이 가운데에서 길 쪽). 떨어지면 길 쪽으로 되돌아 나와야 한다.
    public static readonly Vector2 PitExitDirection = new Vector2(-0.87f, -0.49f);

    // 길은 꺾은선 점들을 이어 만든다 (캠프 → 다리 → 북쪽 숲).
    public static readonly Vector2[] PathPoints =
    {
        new Vector2(0f, -27f),
        new Vector2(-1.5f, -14f),
        new Vector2(0f, -3f),
        new Vector2(0f, 15f),
        new Vector2(-5f, 24f),
        new Vector2(-9f, 31f),
    };

    // ---------------------------------------------------------------- 높이 공식

    /// <summary>협곡 가운데 줄의 z 위치. x = 0에서 꺾임이 없어 다리가 똑바로 놓인다.</summary>
    public static float ChasmCenterZ(float x)
    {
        return ChasmBaseZ - ChasmBend * (1f - Mathf.Cos(x * 0.07f));
    }

    /// <summary>협곡 가운데 줄에서 얼마나 떨어져 있는지 (미터, 항상 0 이상).</summary>
    public static float DistanceFromChasm(float x, float z)
    {
        return Mathf.Abs(z - ChasmCenterZ(x));
    }

    /// <summary>점 (x, z)가 흙길 가운데에서 얼마나 떨어져 있는지 (미터).</summary>
    public static float DistanceFromPath(float x, float z)
    {
        Vector2 point = new Vector2(x, z);
        float best = float.MaxValue;
        for (int i = 0; i < PathPoints.Length - 1; i++)
        {
            float distance = DistanceToSegment(point, PathPoints[i], PathPoints[i + 1]);
            if (distance < best)
            {
                best = distance;
            }
        }
        return best;
    }

    /// <summary>
    /// 땅 높이 공식. 지형 메시의 점 높이는 모두 여기서 나온다.
    /// 순서: 완만한 기복 → 언덕 → 캠프와 길은 평평하게 → 가장자리 언덕 → 협곡 파내기
    /// </summary>
    public static float GetRawHeight(float x, float z)
    {
        return GetHeightBeforePits(x, z) - GetPitDepth(x, z);
    }

    /// <summary>
    /// 구덩이를 파기 전 땅 높이. 구덩이 덮개(함정)를 구덩이 가장자리 높이에 놓을 때 쓴다.
    /// </summary>
    public static float GetHeightBeforePits(float x, float z)
    {
        // 1) 완만한 기복: 사인 물결 두 개를 겹친다. 너무 평평하면 인공적으로 보이고, 너무 울퉁불퉁하면 걷기 불편하다.
        float height = 0.6f * Mathf.Sin(x * 0.13f) * Mathf.Cos(z * 0.11f)
                     + 0.35f * Mathf.Sin(x * 0.31f + z * 0.17f + 1.3f);

        // 2) 언덕: 가운데가 가장 높고 둥글게 내려가는 모양 (가우스 모양)
        Vector2 toHill = new Vector2(x, z) - HillCenter;
        height += HillHeight * Mathf.Exp(-toHill.sqrMagnitude / (2f * HillRadius * HillRadius));

        // 3) 캠프 자리와 길은 기복을 줄여 평평하게 (사람이 다져 놓은 땅처럼)
        float campDistance = (new Vector2(x, z) - CampCenter).magnitude;
        float campFlatten = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CampRadius, CampRadius + 4f, campDistance));
        float pathFlatten = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PathHalfWidth, PathHalfWidth + 2.5f, DistanceFromPath(x, z)));
        float flatten = Mathf.Max(campFlatten, pathFlatten * 0.6f);
        height = Mathf.Lerp(height, height * 0.25f, flatten);

        // 4) 가장자리 언덕: 맵 끝에 가까울수록 급하게 높아진다 (보이지 않는 벽 대신 자연스러운 경계)
        float edgeDistance = MapHalfSize - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
        float edgeRise = Mathf.Clamp01(1f - edgeDistance / BorderHillWidth);
        height += edgeRise * edgeRise * BorderHillHeight;

        // 5) 협곡: 위쪽 폭 안으로 들어오면 아래로 파낸다. 바닥 폭 안은 모두 바닥 높이.
        float chasmDistance = DistanceFromChasm(x, z);
        if (chasmDistance < ChasmTopHalfWidth)
        {
            float wallT = Mathf.InverseLerp(ChasmTopHalfWidth, ChasmFloorHalfWidth, chasmDistance); // 0=절벽 끝, 1=바닥
            // 바닥에 작은 돌무더기 느낌의 기복을 준다
            float floor = ChasmFloorHeight + 0.6f * Mathf.Sin(x * 0.5f) * Mathf.Sin(z * 0.7f);
            // 절벽 끝을 살짝 둥글게(위쪽 20%에서 천천히 꺾이게) 해서 칼로 자른 느낌을 줄인다
            float curve = wallT < 0.2f ? wallT * wallT / 0.2f * 0.5f : wallT;
            // 맵 끝 3m 안에서는 협곡을 메워 언덕 속으로 끝나게 한다. 메시 끝에 구멍이 보이지 않게 하려는 것.
            // 그 자리는 가장자리 언덕이 이미 45도보다 가팔라서 협곡을 돌아서 건너갈 수는 없다.
            float chasmFade = Mathf.Clamp01((edgeDistance - 1f) / 2f);
            height = Mathf.Lerp(height, floor, Mathf.Clamp01(curve) * chasmFade);
        }

        return height;
    }

    /// <summary>
    /// 점 (x, z)가 구덩이 안이면 얼마나 파였는지 (미터, 0 이상). 구덩이 밖이면 0.
    /// 바닥은 평평하고, 벽은 가장자리로 갈수록 부드럽게 올라온다.
    /// </summary>
    public static float GetPitDepth(float x, float z)
    {
        float deepest = 0f;
        for (int i = 0; i < PitfallCenters.Length; i++)
        {
            float distance = (new Vector2(x, z) - PitfallCenters[i]).magnitude;
            if (distance >= PitRimRadius)
            {
                continue;
            }
            // 0 = 가장자리, 1 = 바닥
            float t = Mathf.InverseLerp(PitRimRadius, PitFloorRadius, distance);
            deepest = Mathf.Max(deepest, PitDepth * Mathf.SmoothStep(0f, 1f, t));
        }
        return deepest;
    }

    /// <summary>
    /// 실제 지형 메시 위의 높이. 메시는 GridStep 간격의 점을 삼각형으로 이은 것이라,
    /// 공식 높이(GetRawHeight)와 점 사이에서 조금 다를 수 있다. 물건을 땅에 정확히 놓을 때 이 값을 쓴다.
    /// (TerrainMeshBuilder가 칸을 나누는 방식과 똑같이 계산한다)
    /// </summary>
    public static float GetSurfaceHeight(float x, float z)
    {
        float gridX = (x + MapHalfSize) / GridStep;
        float gridZ = (z + MapHalfSize) / GridStep;
        int cellX = Mathf.Clamp(Mathf.FloorToInt(gridX), 0, GridCount - 1);
        int cellZ = Mathf.Clamp(Mathf.FloorToInt(gridZ), 0, GridCount - 1);
        float fx = gridX - cellX;
        float fz = gridZ - cellZ;

        float h00 = GetRawHeight(GridToWorld(cellX), GridToWorld(cellZ));
        float h10 = GetRawHeight(GridToWorld(cellX + 1), GridToWorld(cellZ));
        float h01 = GetRawHeight(GridToWorld(cellX), GridToWorld(cellZ + 1));
        float h11 = GetRawHeight(GridToWorld(cellX + 1), GridToWorld(cellZ + 1));

        // 칸 하나는 (0,0)-(1,1) 대각선으로 삼각형 두 개로 나뉜다.
        if (fx >= fz)
        {
            return h00 + (h10 - h00) * fx + (h11 - h10) * fz;
        }
        return h00 + (h01 - h00) * fz + (h11 - h01) * fx;
    }

    /// <summary>한 변에 놓이는 칸 수 (80m / 0.5m = 160칸, 점은 161개).</summary>
    public static int GridCount => Mathf.RoundToInt(MapHalfSize * 2f / GridStep);

    public static float GridToWorld(int index)
    {
        return -MapHalfSize + index * GridStep;
    }

    private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude);
        return (point - (a + ab * t)).magnitude;
    }
}
