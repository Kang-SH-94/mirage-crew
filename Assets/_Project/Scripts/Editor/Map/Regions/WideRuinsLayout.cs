// =============================================================================
// WideRuinsLayout.cs  (에디터 전용)
// 역할: "넓은 숲속 유적" 지역(약 15분 플레이용, 280m x 280m)의 설계도. 땅 높이 공식, 길(본길·갈림길),
//       언덕, 신전 구역(북쪽)을 둘러싼 능선, 랜드마크·쉼터·막다른 길 자리를 숫자로 정한다.
//       WideRuinsRegionBuilder가 이 값으로 땅·장식·보물·함정을 놓는다.
// 붙이는 곳: 어디에도 붙이지 않는다.
//
// 지도 (위가 북쪽 +z, 한 칸 약 40m):
//   ┌────────────────────────────┐  가장자리: 넘을 수 없는 가파른 능선
//   │      ┌──신전 구역──┐               │  신전 구역 = 지금 유적(F) 그대로 (돌계단·기둥·가면 다이얼 사당·발판 문)
//   │      │  능선으로 둘러쌈 │   ▲오벨리스크 │  남쪽 가운데 "문 골짜기"로만 들어간다
//   │      └────문────┘    언덕 사당(큰 상자)│
//   │ 숨은 공터        ◇쉼터    수로 기둥 줄 │
//   │ (쓰러진 기둥)     기둥 길      망루     │
//   │    ∩ 무너진 아치 문                    │
//   │ 돌 고리(막다른 길)                      │
//   │              시작 캠프                 │
//   └────────────────────────────┘
//
// 왜 이렇게: 본길만 약 420m, 갈림길 넷(막다른 길 셋, 돌아오는 길 하나)을 다 돌면 약 1km.
// 보물·상자·함정·쉼터를 들르고 마지막에 신전 퍼즐까지 풀면 15분쯤 (CLAUDE.md 11번: 지역 하나 약 15분).
// 숫자를 바꾸고 메뉴 Mirage Crew → Region Test Maps → U 를 다시 누르면 맵이 새로 만들어진다.
// =============================================================================
using UnityEngine;

public static class WideRuinsLayout
{
    // ---------------------------------------------------------------- 기능 스위치
    // 켜면(기본) 북쪽 신전 구역 자리에 "확대 유적 단지"(약 92 x 102m)를 놓고 맵을 360m로 넓힌다.
    // 끄면 예전 작은 신전 구역(64 x 60m)과 280m 맵 그대로다. 출시 뒤 문제가 생기면 이 값 하나만 끄면 된다 (CLAUDE.md 12번).
    public static readonly bool UseCompound = true; // const로 두면 "도달할 수 없는 코드" 경고가 나서 readonly

    // ---------------------------------------------------------------- 크기
    public static readonly float HalfSize = UseCompound ? 180f : 140f;     // 맵은 360m(단지) 또는 280m
    public static readonly float BorderStart = UseCompound ? 162f : 122f;  // 이 거리(가로·세로 중 먼 쪽)부터 가장자리 능선이 솟는다
    public const float BorderHeight = 30f;       // 가장자리 능선 높이 (경사 약 70도라 못 오른다)
    public const float PathHalfWidth = 1.5f;     // 흙길 폭의 절반
    public const float ChunkSize = 40f;          // 땅 메시 한 조각 (280 / 40 = 7 x 7 조각)
    public const float GridStep = 1f;            // 땅 점 간격 (미터). 신전 구역 땅과 점이 딱 맞물리게 1m

    // ---------------------------------------------------------------- 신전 구역 (지금 유적 F를 그대로 놓는다)
    // RuinsRegionBuilder의 땅 범위 (지역 기준 x -32~32, z -16~44)를 이 원점에 놓는다.
    // 원점은 정수 좌표: 신전 구역 땅의 1m 격자 점과 이 맵의 격자 점이 같은 자리에 와서 이음매가 생기지 않는다.
    // 단지: 단지 좌표 z 6~108(앞마당~성소)이 원점 기준 그대로 놓인다. 정문 앞 땅 높이는 0.
    public static readonly Vector3 PrecinctOrigin = new Vector3(0f, 0f, UseCompound ? 36f : 84f);
    public static readonly float PrecinctHalfWidth = UseCompound ? 47f : 32f;
    public static readonly float PrecinctMinZ = UseCompound ? 6f : -16f;
    public static readonly float PrecinctMaxZ = UseCompound ? 109f : 44f;   // 지역 기준
    public const float PrecinctRidgeHeight = 12f;                 // 신전 구역을 두른 능선 높이
    public const float GateHalfWidth = 5.5f;                      // 남쪽 문 골짜기 절반 폭 (능선이 없는 곳). 신전 구역 남쪽 벽 틈(±5m)과 맞춘다

    public static Rect PrecinctRect => Rect.MinMaxRect(
        PrecinctOrigin.x - PrecinctHalfWidth, PrecinctOrigin.z + PrecinctMinZ,
        PrecinctOrigin.x + PrecinctHalfWidth, PrecinctOrigin.z + PrecinctMaxZ);

    // ---------------------------------------------------------------- 길 (x, z)
    // 본길: 시작 캠프(남) → 돌 고리 갈림 → 무너진 아치 문 → 기둥 길 → 쉼터 → 동쪽으로 돌아 → 신전 문 골짜기(북)
    // 주의: C#은 위에서부터 차례로 초기화하므로 ClassicMainPath가 mainPath보다 먼저 와야 한다 (아니면 null).
    private static readonly Vector2[] ClassicMainPath =
    {
        new Vector2(0f, -112f), new Vector2(10f, -98f), new Vector2(-6f, -84f), new Vector2(-32f, -74f),
        new Vector2(-56f, -58f), new Vector2(-60f, -38f), new Vector2(-36f, -22f), new Vector2(-4f, -14f),
        new Vector2(28f, -4f), new Vector2(54f, 12f), new Vector2(58f, 32f), new Vector2(40f, 44f),
        new Vector2(16f, 40f), new Vector2(0f, 50f), new Vector2(0f, 71f),
    };
    // 단지 모드의 본길 끝: 갈림길 (58,32)에서 단지 정문 앞(0, 42)으로 곧장 이어진다. 점 개수는 옛 본길과 같은 15개로 맞춘다 (번호로 자리를 찾는 코드가 많다) (단지는 x -47~47, z 42~145를 차지한다)
    private static readonly Vector2[] CompoundMainTail = { new Vector2(38f, 35f), new Vector2(22f, 38f), new Vector2(10f, 40f), new Vector2(0f, 42f) };
    private static readonly Vector2[] mainPath = UseCompound ? WithCompoundTail(ClassicMainPath, CompoundMainTail) : ClassicMainPath;
    public static Vector2[] MainPath => mainPath;

    // 옛 본길의 앞쪽 11점(마지막이 갈림길 (58,32))에 새 끝을 붙인다
    private static Vector2[] WithCompoundTail(Vector2[] classic, Vector2[] tail)
    {
        Vector2[] result = new Vector2[11 + tail.Length];
        System.Array.Copy(classic, result, 11);
        System.Array.Copy(tail, 0, result, 11, tail.Length);
        return result;
    }

    // 갈림길 1 (막다른 길): 서쪽 돌 고리 (선돌이 둥글게 선 옛 제단). 유물·상자·보물.
    public static readonly Vector2[] StoneCircleBranch =
    {
        new Vector2(-56f, -58f), new Vector2(-82f, -68f), new Vector2(-100f, -56f), new Vector2(-104f, -38f),
    };

    // 갈림길 2 (돌아오는 길): 동쪽 수로 기둥 줄을 따라 망루를 지나 본길로 다시 들어온다.
    public static readonly Vector2[] AqueductLoopBranch =
    {
        new Vector2(28f, -4f), new Vector2(62f, -20f), new Vector2(92f, -8f), new Vector2(102f, 16f),
        new Vector2(86f, 38f), new Vector2(58f, 32f),
    };

    // 갈림길 3 (막다른 길): 언덕 위 사당과 오벨리스크. 큰 보물상자.
    // 단지 모드에서는 시작을 본길 갈림점 (58,32)로 옮긴다 ((40,44)는 단지 안이 된다)
    public static readonly Vector2[] HillShrineBranch = UseCompound
        ? new[] { new Vector2(58f, 32f), new Vector2(72f, 54f), new Vector2(92f, 78f), new Vector2(98f, 81f) }
        : new[] { new Vector2(40f, 44f), new Vector2(68f, 60f), new Vector2(92f, 78f), new Vector2(98f, 81f) }; // 끝 = 사당 돌바닥 남쪽 앞

    // 갈림길 4 (막다른 길): 북서쪽 쓰러진 기둥 사이 숨은 공터.
    public static readonly Vector2[] HiddenNookBranch =
    {
        new Vector2(-36f, -22f), new Vector2(-66f, -6f), new Vector2(-90f, 12f), new Vector2(-100f, 34f),
    };

    public static readonly Vector2[][] AllPaths = { MainPath, StoneCircleBranch, AqueductLoopBranch, HillShrineBranch, HiddenNookBranch };

    // ---------------------------------------------------------------- 장소
    public static Vector2 StartCamp => MainPath[0];
    public static Vector2 PrecinctGate => MainPath[MainPath.Length - 1];       // 신전 구역 도착 자리 (지역 기준 z -13)
    public static readonly Vector2 RestCamp = new Vector2(12f, -20f);           // 기둥 길 옆 쉼터 (모닥불)
    public const float CampClearRadius = 7f;
    public static readonly Vector2 TowerSpot = new Vector2(108f, 4f);              // 수로 길의 망루
    public static readonly Vector2 ObeliskSpot = new Vector2(98f, 94f);         // 언덕 사당 뒤 오벨리스크 (멀리서 보이는 표지)
    public static Vector2 StoneCircleCenter => new Vector2(FlatPads[2].x, FlatPads[2].y);
    public const float StoneCircleRadius = 8f;
    public static Vector2 HillShrineCenter => new Vector2(Hills[3].x, Hills[3].y); // 언덕 꼭대기 평평한 곳
    public static Vector2 NookEnd => HiddenNookBranch[HiddenNookBranch.Length - 1];

    // 무너진 아치 문: 본길 (-60,-38) → (-36,-22) 가운데를 덮는다
    public static Vector2 ArchCenter => (MainPath[5] + MainPath[6]) * 0.5f;

    // ---------------------------------------------------------------- 언덕
    // 길을 굽게 만들고 시야를 가리는 둥근 숲 언덕. 옆면은 30도 안팎(걸어 오를 수 있다). (x, z, 반지름, 높이)
    // 꼭대기(반지름의 1/4 안)는 평평하다: 사당·돌무더기를 올려놓을 자리.
    public static readonly Vector4[] Hills =
    {
        new Vector4(-20f, -96f, 18f, 7f),
        new Vector4(44f, -60f, 24f, 9f),
        new Vector4(-80f, -26f, 16f, 6f),
        new Vector4(98f, 86f, 24f, 7f),     // 언덕 사당 (꼭대기 6m가 평평하다)
        new Vector4(UseCompound ? -96f : -72f, 64f, 26f, 10f), // 단지 모드: 단지 서쪽 담(x -47) 밖으로 옮긴다
        new Vector4(70f, 100f, 14f, 6f),
        new Vector4(-14f, 14f, 13f, 5f),
    };

    // ---------------------------------------------------------------- 평평한 자리
    // 캠프·돌 고리·언덕 사당·망루처럼 바닥이 평평해야 하는 곳. (x, z, 반지름) 안은 가운데 높이로 고르고, 8m에 걸쳐 자연 땅으로 이어진다.
    // 왜: 비탈에 돌 바닥·모닥불을 놓으면 한쪽이 뜨거나 묻힌다 (CLAUDE.md 11번: 땅에 실제로 붙어 있어야 한다).
    public static readonly Vector3[] FlatPads =
    {
        new Vector3(0f, -114f, 7f),        // 시작 캠프
        new Vector3(12f, -20f, 7f),        // 쉼터
        new Vector3(-104f, -34f, 10f),     // 돌 고리 (FlatPads[2])
        new Vector3(98f, 86f, 4.5f),       // 언덕 사당 돌바닥 밑 (언덕 꼭대기)
        new Vector3(108f, 4f, 4f),         // 망루
        new Vector3(-100f, 36f, 6f),       // 숨은 공터
    };

    // ---------------------------------------------------------------- 높이

    /// <summary>(x, z)의 땅 높이. 신전 구역 안은 RuinsRegionBuilder 땅, 길 근처는 길 가운데 높이로 고른다.</summary>
    public static float Height(float x, float z)
    {
        if (InsidePrecinct(x, z))
        {
            return PrecinctHeight(x, z);
        }
        float natural = NaturalHeight(x, z);
        Vector2 nearest;
        float distance = DistanceFromPaths(x, z, out nearest);
        float blend = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PathHalfWidth + 0.5f, PathHalfWidth + 4.5f, distance));
        // 신전 구역 가장자리 2m 안에서는 길 고르기를 줄인다: 가장자리 점은 두 땅 메시가 같이 쓰는 점이라 높이가 같아야 한다
        blend *= Mathf.Clamp01(DistanceOutsidePrecinct(x, z) / 2f);
        float height = blend > 0f ? Mathf.Lerp(natural, NaturalHeight(nearest.x, nearest.y), blend) : natural;
        return FlattenPads(x, z, height);
    }

    // 평평한 자리 안은 가운데 땅 높이로 (길이 지나가도 같은 높이라 턱이 없다)
    private static float FlattenPads(float x, float z, float height)
    {
        for (int i = 0; i < FlatPads.Length; i++)
        {
            Vector3 pad = FlatPads[i];
            float d = new Vector2(x - pad.x, z - pad.y).magnitude;
            float weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(pad.z, pad.z + 8f, d));
            if (weight > 0f)
            {
                height = Mathf.Lerp(height, NaturalHeight(pad.x, pad.y), weight);
            }
        }
        return height;
    }

    // 길 고르기 전의 땅. 신전 구역 안이면 신전 땅, 밖이면 언덕 + 가장자리 능선 + 신전 구역 능선.
    public static float NaturalHeight(float x, float z)
    {
        if (InsidePrecinct(x, z))
        {
            return PrecinctHeight(x, z);
        }
        float hills = (Mathf.PerlinNoise(x * 0.01f + 7.3f, z * 0.01f + 2.9f) - 0.5f) * 8f
                    + (Mathf.PerlinNoise(x * 0.03f + 1.7f, z * 0.03f + 5.1f) - 0.5f) * 3f;
        float mounds = 0f;
        for (int i = 0; i < Hills.Length; i++)
        {
            Vector4 h = Hills[i];
            float d = new Vector2(x - h.x, z - h.y).magnitude;
            mounds = Mathf.Max(mounds, h.w * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(h.z * 0.25f, h.z, d))));
        }
        // 가장자리 능선: 굽이치는 발치 + 층진 절벽 (BorderRidgeShape, 테스트 지적: "외곽 부분이 자연스럽지 않아")
        float border = BorderRidgeShape.Height(x, z, BorderStart, HalfSize - 3f, BorderHeight);
        float outside = hills + mounds + border;

        // 신전 구역 둘레: 가장자리에서는 신전 땅 높이 그대로, 멀어질수록 바깥 땅으로 (12m에 걸쳐 섞는다)
        float d0 = DistanceOutsidePrecinct(x, z);
        Vector2 edgePoint = ClampToPrecinct(x, z);
        float edgeHeight = PrecinctHeight(edgePoint.x, edgePoint.y);
        float mix = Mathf.SmoothStep(0f, 1f, d0 / 12f);
        return Mathf.Lerp(edgeHeight, outside, mix) + PrecinctRidge(x, z, d0);
    }

    // 신전 구역을 두르는 능선: 가장자리 1m부터 6m까지 가파르게 솟고, 10~16m에서 다시 가파르게 내려간다 (양쪽 다 50도 넘음).
    // 안에서도 밖에서도 오를 수 없어서, 들어가는 길은 남쪽 문 골짜기 하나다. 능선 높이는 조금씩 들쭉날쭉하다.
    private static float PrecinctRidge(float x, float z, float d)
    {
        if (UseCompound || d <= 0f || d > 17f)
        {
            return 0f; // 단지는 자기 둘레 담이 있어 능선을 두르지 않는다
        }
        float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 6.5f, d));
        float fall = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 16.5f, d));
        float height = PrecinctRidgeHeight + 3f * (Mathf.PerlinNoise(x * 0.06f + 3.3f, z * 0.06f + 8.1f) - 0.5f);
        // 문 골짜기: 남쪽 가운데는 능선이 없다 (양옆 능선 벽 사이로 걸어 들어간다)
        float gate = 1f;
        if (z < PrecinctRect.yMin + 1f)
        {
            gate = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GateHalfWidth, GateHalfWidth + 3f, Mathf.Abs(x - PrecinctOrigin.x)));
        }
        return height * rise * fall * gate;
    }

    public static bool InsidePrecinct(float x, float z)
    {
        return PrecinctRect.Contains(new Vector2(x, z));
    }

    // 신전 구역 땅 높이 (월드 x, z). 신전 구역 원점 높이는 0이다.
    private static float PrecinctHeight(float x, float z)
    {
        if (UseCompound)
        {
            return PrecinctOrigin.y; // 단지 터는 평평하다. 안의 높낮이(신전 단, 지하)는 단지 메시가 따로 만든다
        }
        return PrecinctOrigin.y + RuinsRegionBuilder.LocalHeight(x - PrecinctOrigin.x, z - PrecinctOrigin.z);
    }

    private static Vector2 ClampToPrecinct(float x, float z)
    {
        Rect r = PrecinctRect;
        return new Vector2(Mathf.Clamp(x, r.xMin, r.xMax), Mathf.Clamp(z, r.yMin, r.yMax));
    }

    /// <summary>신전 구역 사각형 바깥으로 얼마나 떨어졌나 (안이면 0)</summary>
    public static float DistanceOutsidePrecinct(float x, float z)
    {
        Vector2 c = ClampToPrecinct(x, z);
        return new Vector2(x - c.x, z - c.y).magnitude;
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

    /// <summary>길 위 점: line의 segment번째 구간에서 t(0~1)만큼 간 자리에서 진행 방향 오른쪽으로 side미터 (왼쪽은 음수).</summary>
    public static Vector2 BesidePath(Vector2[] line, int segment, float t, float side)
    {
        Vector2 a = line[segment], b = line[segment + 1];
        Vector2 direction = (b - a).normalized;
        Vector2 right = new Vector2(direction.y, -direction.x);
        return Vector2.Lerp(a, b, t) + right * side;
    }

    /// <summary>점에서 가장 가까운 길 쪽을 보는 방향 (도)</summary>
    public static float YawTowardPath(Vector2 position)
    {
        DistanceFromPaths(position.x, position.y, out Vector2 nearest);
        Vector2 toward = nearest - position;
        return toward.sqrMagnitude < 0.0001f ? 0f : Mathf.Atan2(toward.x, toward.y) * Mathf.Rad2Deg;
    }
}
