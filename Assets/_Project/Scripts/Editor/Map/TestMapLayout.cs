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
    // 지형을 실제로 파낸다. 위는 함정 덮개가 가린다. 보물로 가는 지름길 풀밭에 둔다 (길만 따라가면 안 빠진다).
    // 깊이는 구덩이마다 다르다 (테스트 지적: 다 똑같으면 한 번 빠져 보면 끝이다).
    //   깊은 구덩이(3.0m): 점프로 못 나온다. 벽의 바위 턱을 한 칸씩 기어올라야 한다.
    //   중간 구덩이(1.8m): 바위 턱 두 칸.
    //   얕은 구덩이(1.0m): 점프(1.2m)로 그냥 나온다. 바위 턱 없음. 떨어질 때 조금 아프고 시간만 뺏긴다.
    public static readonly Vector2[] PitfallCenters =
    {
        new Vector2(0.3f, 22.8f),     // 다리 건너 북쪽: 구덩이 너머 우상 조각으로 가는 지름길 (깊음)
        new Vector2(-21.5f, -23.6f),  // 남서쪽 구석 원석 앞 (얕음). 길(동쪽)에서 원석으로 곧장 걸어가면 밟는다
        new Vector2(-17.0f, 29.2f),   // 북서쪽 숲 속 동전 앞 (중간). 협곡 출구 쪽 길에서 숲으로 들어가는 자리
    };
    public static readonly float[] PitfallDepths = { 3.0f, 1.0f, 1.8f };
    public const float PitRimRadius = 2.3f;     // 구덩이 가장자리 반지름 (덮개 크기와 맞춘다). 지름 약 4.6m
    public const float PitFloorRadius = 1.5f;   // 바닥 반지름. 벽이 가팔라(약 70도) 걸어서 못 올라간다
    public const float PitLedgeStep = 0.6f;     // 바위 턱 한 칸 높이. 점프(1.2m)로 넉넉히 오른다
    public const float PitJumpOutDepth = 1.2f;  // 이 깊이 이하는 바위 턱 없이 점프로 나온다
    // 빠져나오는 바위 턱이 있는 벽 방향 (구덩이 가운데에서 길 쪽). 떨어지면 길 쪽 벽을 기어올라 나와야 한다.
    public static readonly Vector2 PitExitDirection = new Vector2(-0.87f, -0.49f);

    /// <summary>(x, z)에서 가장 가까운 구덩이 번호. 함정 모양을 제자리에 옮긴 뒤 "내가 어느 구덩이인가"를 찾는 데 쓴다.</summary>
    public static int FindPitfallIndex(Vector2 position)
    {
        int best = 0;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < PitfallCenters.Length; i++)
        {
            float distance = (PitfallCenters[i] - position).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }
        return best;
    }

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

    /// <summary>
    /// 협곡 가운데 줄의 z 위치. 다리(x = 0) 근처는 똑바르고, 멀어질수록 굽이친다.
    /// 예전엔 완만한 곡선 하나라 "자로 그은 홈"처럼 보였다 (테스트 지적) → 사인 물결 두 개를 겹쳐 구불구불하게.
    /// </summary>
    public static float ChasmCenterZ(float x)
    {
        float wiggle = 1.8f * Mathf.Sin(x * 0.17f + 0.6f) + 0.9f * Mathf.Sin(x * 0.37f + 2.1f);
        return ChasmBaseZ - ChasmBend * (1f - Mathf.Cos(x * 0.07f)) + wiggle * AwayFromBridge(x);
    }

    /// <summary>
    /// 협곡 위쪽(절벽 끝) 폭의 절반. 자리마다 다르다 (약 3.4 ~ 6.9m). 다리 자리(x = 0)는 다리 길이에 맞게 4.5m 그대로.
    /// </summary>
    public static float ChasmTopHalfWidthAt(float x)
    {
        float vary = 1.6f * Mathf.Sin(x * 0.23f + 1.1f) + 0.8f * Mathf.Sin(x * 0.51f + 0.3f);
        return Mathf.Max(3.4f, ChasmTopHalfWidth + vary * AwayFromBridge(x));
    }

    /// <summary>협곡 바닥 폭의 절반. 위쪽보다 1.5m 좁다 (벽이 조금 기울어 있다).</summary>
    public static float ChasmFloorHalfWidthAt(float x)
    {
        return ChasmTopHalfWidthAt(x) - (ChasmTopHalfWidth - ChasmFloorHalfWidth);
    }

    // 다리에서 얼마나 떨어졌는지 0~1. 다리 양쪽 3m 안은 0이라 협곡 모양이 바뀌지 않는다 (다리 길이·위치 유지).
    private static float AwayFromBridge(float x)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 10f, Mathf.Abs(x)));
    }

    /// <summary>협곡 가운데 줄에서 얼마나 떨어져 있는지 (미터, 항상 0 이상).</summary>
    public static float DistanceFromChasm(float x, float z)
    {
        return Mathf.Abs(z - ChasmCenterZ(x));
    }

    /// <summary>
    /// 절벽 끝선이 들쭉날쭉한 정도 (미터). 양수면 그 자리 절벽이 안쪽으로 무너져 들어가 협곡이 넓어진다.
    /// 남쪽 벽과 북쪽 벽이 서로 다르게 깎이도록 z 쪽(side)을 같이 넣는다.
    /// </summary>
    private static float RimBite(float x, float side)
    {
        float bite = 0.6f * Mathf.Sin(x * 0.63f + 0.3f + side * 1.7f) + 0.35f * Mathf.Sin(x * 1.37f + 1.9f - side * 0.8f);
        return bite * AwayFromBridge(x);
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
        float height = GetBaseHeight(x, z);

        // 4) 가장자리 언덕: 맵 끝으로 갈수록 높아진다 (보이지 않는 벽 대신 자연스러운 경계).
        //    예전엔 네 변이 모두 같은 폭·같은 높이(9m)라 경기장 벽처럼 보였다 (테스트 지적).
        //    지금은 방향에 따라 높이(약 2~15m)와 시작 폭(약 3.5~10.5m)이 바뀌고, 모서리는 둥글며, 능선에 바위 혹이 솟는다.
        float edgeDistance = MapHalfSize - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)); // 협곡 메우기에 쓰는 네모 거리
        // 길 끝(다음 지역 굴)은 경계 언덕을 파낸 골짜기 안에 있다. 그 자리는 언덕을 쌓지 않아 굴 바닥이 길과 같은 높이가 된다.
        // (예전엔 굴을 언덕 비탈 위 가장 높은 땅에 맞춰 놓아 공중에 떠 있었다 → 테스트 지적)
        // 골짜기 바닥은 길 끝 높이 하나로 평평하게 고른다. 굴 바닥 판이 땅과 같은 높이라 턱 없이 걸어 들어간다.
        // (고르지 않으면 땅이 옆으로 0.4m쯤 기울어 굴 바닥 판이 0.35m 턱이 되어 못 들어간다 → 지역 전환 점검)
        float notch = PathEndNotch(x, z);
        height = Mathf.Lerp(height, PathEndFloorHeight, notch);
        if (CarveCanyonExitTunnel && notch > 0f)
        {
            // 굴 앞 골짜기 바닥: 길 밖은 살짝 울퉁불퉁하게 (판판한 판처럼 보이지 않게: 테스트 지적). 길 위는 그대로 평평하다.
            float offPath = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PathHalfWidth + 0.4f, PathHalfWidth + 1.8f, DistanceFromPath(x, z)));
            height += notch * offPath * (0.22f * Mathf.Sin(x * 0.9f) * Mathf.Cos(z * 0.7f) + 0.12f * Mathf.Sin(x * 2.1f + z * 1.3f) + 0.1f);
        }
        height += GetBorderRise(x, z) * (1f - notch);

        // 원정 맵: 길 끝 굴(다음 지역 입구)은 안쪽에서 땅속으로 내려간다. 굴 밑 땅을 같이 파서 땅이 굴 바닥을 뚫고 올라오지 않게 한다.
        // (테스트 맵에는 굴이 없으므로 원정 맵 빌더가 켤 때만 판다)
        if (CarveCanyonExitTunnel)
        {
            Vector2 end = PathPoints[PathPoints.Length - 1];
            Vector2 direction = (end - PathPoints[PathPoints.Length - 2]).normalized;
            Vector2 offset = new Vector2(x, z) - end;
            float along = Vector2.Dot(offset, direction);
            float across = Mathf.Abs(offset.x * direction.y - offset.y * direction.x);
            // 굴을 감싸는 산: 입구 양옆은 가파른 절벽, 굴 바위 위는 바위 꼭대기보다 낮게 (PassageMouthBuilder.HillAroundMouth).
            // 예전엔 8m 뒤까지 천천히 솟는 언덕이라 굴 바위 옆·위가 상자처럼 튀어나와 보였다 (테스트 지적 두 번: 2026-12-12, 12-13).
            // 원정 맵 협곡은 좁아서(맵 끝까지 9m) 산을 굴 바위 옆 1.5m까지만 다 높게, 그 바깥 4.5m에 걸쳐 낮춘다.
            // 굴 왼쪽(길에서 보면 왼쪽)은 숲 속 꺼지는 땅(구덩이)이 굴 바위 바로 옆이라 산을 더 좁게(0.4m + 2m) 둔다.
            // 구덩이 둘레 1.5m 안은 산을 쌓지 않는다: 구덩이 바닥이 산 높이로 들리지 않게 (구덩이는 산자락의 움푹한 곳이 된다)
            bool leftSide = offset.x * direction.y - offset.y * direction.x < 0f;
            float hill = PassageMouthBuilder.HillAroundMouth(across, along, CanyonExitHalfWidth, CanyonExitHeight, CanyonExitTunnelDepth, true,
                leftSide ? 0.4f : 1.5f, leftSide ? 2f : 4.5f);
            for (int p = 0; p < PitfallCenters.Length; p++)
            {
                float pitDistance = (new Vector2(x, z) - PitfallCenters[p]).magnitude;
                hill *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PitRimRadius + 0.3f, PitRimRadius + 1.5f, pitDistance));
            }
            height += hill;
            // 굴 바위 몸통 위는 가장자리 언덕(경계)이 더해져도 바위 꼭대기를 넘지 않게 한 번 더 누른다
            if (PassageMouthBuilder.TryGetOuterTop(across, along, CanyonExitHalfWidth, CanyonExitHeight, CanyonExitTunnelDepth, true, out float rockTop))
            {
                height = Mathf.Min(height, PathEndFloorHeight + rockTop - 0.5f);
            }

            // 굴 속 땅은 굴 바닥 아래로 판다. 내려가기 전 구간(drop 0)도 판다: 그러지 않으면 뒤 언덕이 굴 입구 안쪽 바닥을 뚫고 올라온다.
            if (along > -0.5f && along < CanyonExitTunnelDepth + 0.5f && across < PassageMouthBuilder.CutHalfWidth)
            {
                float drop = PassageMouthBuilder.FloorDrop(Mathf.Clamp01(along / CanyonExitTunnelDepth));
                height = Mathf.Min(height, PathEndFloorHeight - drop - 0.08f);
            }
            // 굴 끝에서 꺾여 더 내려가는 굴(PassageMouthDeepBend) 밑도 판다. 안 파면 뒤 산 비탈이 꺾인 굴 안을 가로지른다.
            float signedAcross = offset.x * direction.y - offset.y * direction.x; // 굴 입구 기준 오른쪽 +
            if (PassageMouthDeepBend.TryGetFloor(signedAcross, along, CanyonExitTunnelDepth, CanyonExitBendTurn, out float bendFloor))
            {
                height = Mathf.Min(height, PathEndFloorHeight + bendFloor);
            }
        }

        // 5) 협곡: 위쪽 폭 안으로 들어오면 아래로 파낸다. 바닥 폭 안은 모두 바닥 높이.
        //    폭은 자리마다 다르고(ChasmTopHalfWidthAt), 끝선은 남·북 벽이 따로 들쭉날쭉하다(RimBite).
        float side = z >= ChasmCenterZ(x) ? 1f : -1f;
        float topHalf = ChasmTopHalfWidthAt(x) + RimBite(x, side);
        float floorHalf = ChasmFloorHalfWidthAt(x) + RimBite(x, side) * 0.4f;
        float chasmDistance = DistanceFromChasm(x, z);
        if (chasmDistance < topHalf)
        {
            float wallT = Mathf.InverseLerp(topHalf, floorHalf, chasmDistance); // 0=절벽 끝, 1=바닥
            // 바닥: 무너져 쌓인 흙과 돌 때문에 높낮이가 있다 (-17.8 ~ -14.2, 늘 부활 높이 -10보다 낮다)
            float floor = ChasmFloorHeight + 1.2f * Mathf.Sin(x * 0.21f + 0.4f) + 0.6f * Mathf.Sin(x * 0.5f) * Mathf.Sin(z * 0.7f);
            // 절벽 끝을 살짝 둥글게(위쪽 20%에서 천천히 꺾이게) 해서 칼로 자른 느낌을 줄인다
            float curve = wallT < 0.2f ? wallT * wallT / 0.2f * 0.5f : wallT;
            // 맵 끝 3m 안에서는 협곡을 메워 언덕 속으로 끝나게 한다. 메시 끝에 구멍이 보이지 않게 하려는 것.
            float chasmFade = Mathf.Clamp01((edgeDistance - 1f) / 2f);
            float wallHeight = Mathf.Lerp(height, floor, Mathf.Clamp01(curve));
            // 층리: 벽 가운데쯤에 높이를 따라 얕은 턱이 생기게 한다 (사암이 층층이 깎인 모양).
            // sin(높이)라서 같은 높이마다 가로 띠가 생긴다. 벽 위·아래 끝은 건드리지 않는다.
            float strataMask = Mathf.Sin(Mathf.Clamp01(wallT) * Mathf.PI);
            wallHeight += 0.45f * Mathf.Sin(wallHeight * 1.9f) * strataMask;
            height = Mathf.Lerp(height, wallHeight, chasmFade);
        }

        return height;
    }

    // 원정 맵 빌더가 켠다: 길 끝 굴 밑 땅을 판다 (테스트 맵은 끈 채로 둔다)
    public static bool CarveCanyonExitTunnel = false;
    public const float CanyonExitTunnelDepth = 7f; // 길 끝 굴 길이 (ExpeditionMapBuilder.BuildCanyonExit와 같게)
    public const float CanyonExitHalfWidth = 5.6f;  // 길 끝 굴 바위 폭의 절반 (산이 이 바위를 감싼다)
    public const float CanyonExitHeight = 6.8f;     // 길 끝 굴 바위 높이
    // 길 끝 굴 안쪽이 꺾이는 쪽: 오른쪽(+1). 왼쪽은 숲 속 꺼지는 땅(구덩이)이 굴 바위 바로 옆이라 그 밑으로 굴을 내지 않는다.
    public const float CanyonExitBendTurn = 1f;

    // 길 끝 골짜기 바닥 높이 = 길 마지막 점의 기본 땅 높이 (처음 한 번 계산해 둔다)
    private static readonly float PathEndFloorHeight =
        GetBaseHeight(PathPoints[PathPoints.Length - 1].x, PathPoints[PathPoints.Length - 1].y);

    /// <summary>
    /// 땅 높이 공식의 1~3단계 (경계 언덕·협곡을 넣기 전).
    /// </summary>
    private static float GetBaseHeight(float x, float z)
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
        return height;
    }

    /// <summary>
    /// 맵 가장자리 언덕 높이 (경계). 변을 따라 걸으면 높이와 폭이 계속 바뀐다.
    /// 맵 가운데에서 본 방향(각도)으로 높이·폭을 바꿔서 네 변이 서로 다른 모양이 된다.
    /// </summary>
    private static float GetBorderRise(float x, float z)
    {
        // 맵 가운데에서 본 방향(각도). 정수 배 사인만 써서 한 바퀴 돌아도 이음매가 없다.
        float angle = Mathf.Atan2(z, x);
        // 낮은 곳도 5m는 넘게 (너무 낮으면 경계가 아니라 그냥 언덕이 된다)
        float hillHeight = Mathf.Max(5f, BorderHillHeight * (1f + 0.45f * Mathf.Sin(angle * 3f + 0.7f) + 0.25f * Mathf.Sin(angle * 7f + 2.2f)));
        float hillWidth = BorderHillWidth + 2f * Mathf.Sin(angle * 2f + 1.3f) + 1.5f * Mathf.Sin(angle * 5f);
        float edgeDistance = MapHalfSize - RoundedBoxRadius(x, z);
        float rise = Mathf.Clamp01(1f - edgeDistance / hillWidth);
        float border = rise * rise * hillHeight;
        // 능선 위 바위 혹: 높은 곳(rise 0.5 이상)에만 울퉁불퉁한 덩어리를 더한다
        float knobs = Mathf.Max(0f, Mathf.Sin(angle * 11f + 0.5f) * Mathf.Sin(angle * 5f + edgeDistance * 0.4f));
        border += knobs * 2.2f * Mathf.SmoothStep(0f, 1f, (rise - 0.5f) * 2f);
        return border;
    }

    /// <summary>
    /// 길 끝 골짜기 안이면 1, 밖이면 0 (사이는 부드럽게). 길 마지막 방향으로 -2 ~ 12m, 폭 ±3.2m(가장자리 1.6m는 비탈).
    /// </summary>
    public static float PathEndNotch(float x, float z)
    {
        Vector2 end = PathPoints[PathPoints.Length - 1];
        Vector2 direction = (end - PathPoints[PathPoints.Length - 2]).normalized;
        Vector2 offset = new Vector2(x, z) - end;
        float along = Vector2.Dot(offset, direction);
        float side = Mathf.Abs(offset.x * direction.y - offset.y * direction.x);
        // 원정 맵(굴이 있음)에서는 골짜기가 굴 입구에서 끝난다. 그 뒤는 굴 뒤 언덕이다 (GetHeightBeforePits).
        float notchEnd = CarveCanyonExitTunnel ? 1f : 10f;
        float alongMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-4f, -1f, along)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(notchEnd, notchEnd + 3f, along)));
        float sideMask = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.2f, 4.8f, side));
        return alongMask * sideMask;
    }

    // 모서리가 둥근 네모 거리. max(|x|,|z|)를 쓰면 대각선에 접힌 자국이 생겨 네모난 경기장처럼 보인다.
    // (|x|^8 + |z|^8)^(1/8): 변 가운데는 max와 거의 같고, 모서리만 둥글어진다.
    private static float RoundedBoxRadius(float x, float z)
    {
        float ax = Mathf.Abs(x) / MapHalfSize;
        float az = Mathf.Abs(z) / MapHalfSize;
        float ax2 = ax * ax, az2 = az * az;
        float ax8 = ax2 * ax2 * ax2 * ax2, az8 = az2 * az2 * az2 * az2;
        return Mathf.Pow(ax8 + az8, 0.125f) * MapHalfSize;
    }

    /// <summary>
    /// 맵 밖 먼 땅 높이 (DistantLandBuilder가 쓴다). 경계 언덕에서 이어져 바깥으로 갈수록 높은 산이 된다.
    /// 밟을 수 없는 배경이라 충돌체가 없다.
    /// </summary>
    public static float GetDistantHeight(float x, float z)
    {
        float cx = Mathf.Clamp(x, -MapHalfSize, MapHalfSize);
        float cz = Mathf.Clamp(z, -MapHalfSize, MapHalfSize);
        float edgeHeight = GetHeightBeforePits(cx, cz);
        float outside = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) - MapHalfSize; // 맵 밖으로 나간 거리
        if (outside <= 0f)
        {
            return edgeHeight - 1.5f; // 안쪽 땅 밑에 숨긴다 (이음매가 보이지 않게)
        }
        // 바깥 산: 거리에 따라 높아지고, 봉우리와 골짜기가 번갈아 나온다
        float ridge = 0.5f + 0.5f * Mathf.Sin(x * 0.045f + 1.1f) * Mathf.Cos(z * 0.05f + 0.4f)
                    + 0.3f * Mathf.Sin(x * 0.11f - z * 0.09f);
        float rise = Mathf.Min(outside, 60f);
        return edgeHeight + 1.5f + rise * (0.25f + 0.45f * Mathf.Clamp01(ridge)) + 3f * Mathf.Sin(x * 0.2f + z * 0.17f);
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
            deepest = Mathf.Max(deepest, PitfallDepths[i] * Mathf.SmoothStep(0f, 1f, t));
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
