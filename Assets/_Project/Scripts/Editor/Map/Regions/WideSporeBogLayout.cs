// =============================================================================
// WideSporeBogLayout.cs  (에디터 전용)
// 역할: "H 포자 버섯 늪" 지역(약 15분, 300m x 300m)의 설계도.
//       이끼 덮인 낮은 땅, 물길·호수·웅덩이(물 높이 0), 판자 길이 놓이는 물길 건널목, 둑길(조금 돋운 길),
//       거대 버섯 언덕, 쉼터 언덕, 이끼 늪(물풀에 덮여 땅처럼 보이는 물) 자리를 숫자로 정한다.
//       WideSporeBogRegionBuilder가 이 값으로 땅·물·장식·보물·함정을 놓는다.
// 붙이는 곳: 어디에도 붙이지 않는다.
//
// 지도 (위가 북쪽 +z, 한 칸 약 50m):
//   ┌──────────────────────────────┐  가장자리: 숲 언덕 능선
//   │ 버섯 숲(막다른 길, 큰 상자)   ▲출구 굴     │
//   │                     ★거대 버섯 ═판자═ 물길 │
//   │ 호수 위 수상 오두막 ═판자═      돌아오는 길  │
//   │          쉼터 언덕(모닥불)                  │
//   │  ~~~~~ 큰 물길 ~~~═판자═~~~    가라앉은 배 │
//   │        시작 캠프                            │
//   └──────────────────────────────┘
//
// 심리전 (CLAUDE.md 0번): 안개가 짙어 30~40m 밖은 흐릿하다 → 누가 어디서 무엇을 했는지 서로 잘 안 보인다.
// 이끼 늪(물풀 덮인 물)은 멀리서 이끼 땅과 똑같아 보여, 지름길인지 빠지는 늪인지는 밟아 봐야 안다.
// 포자 버섯 함정과 그냥 버섯(가짜)이 섞여 있어 "버섯 사이로 가자"는 동료 말을 믿을지 고르게 된다.
// 숫자를 바꾸고 메뉴 Mirage Crew → Region Test Maps → R 을 다시 누르면 맵이 새로 만들어진다.
// =============================================================================
using UnityEngine;

public static class WideSporeBogLayout
{
    public const float WaterLevel = 0f;        // 물 높이 (모든 물길·호수·웅덩이가 같다)
    public const float CausewayHeight = 0.22f; // 길(둑길)은 물 위로 이만큼은 돋운다 (길이 물에 잠기지 않게)
    public const float DeckHeight = 0.45f;     // 판자 길 윗면 높이 (둑길 끝에서 0.23m 턱 = 계단 한 칸 이하)
    public const float BorderStart = 128f;     // 이 거리부터 숲 언덕 능선이 솟는다
    public const float BorderHeight = 24f;

    // ---------------------------------------------------------------- 길 (x, z)
    // 본길: 시작 캠프(남) → 큰 물길 판자 건널목 → 쉼터 언덕 → 거대 버섯 언덕 옆 → 출구 굴(북)
    public static readonly Vector2[] MainPath =
    {
        new Vector2(-18f, -120f), new Vector2(-6f, -102f), new Vector2(8f, -90f), new Vector2(14f, -64f),
        new Vector2(2f, -44f), new Vector2(-16f, -26f), new Vector2(-26f, -6f), new Vector2(-14f, 16f),
        new Vector2(6f, 36f), new Vector2(14f, 60f), new Vector2(2f, 86f), new Vector2(-8f, 104f),
        new Vector2(-2f, 118f), new Vector2(0f, 126f),
    };

    // 갈림길 1 (막다른 길): 서쪽 호수 위 수상 오두막. 끝은 판자 길로 호수를 건너 오두막 앞마루에 닿는다.
    public static readonly Vector2[] HutBranch =
    {
        new Vector2(-14f, 16f), new Vector2(-44f, 26f), new Vector2(-72f, 40f), new Vector2(-86f, 48f), new Vector2(-100f, 55f),
    };

    // 갈림길 2 (막다른 길): 동쪽 웅덩이에 반쯤 가라앉은 배.
    public static readonly Vector2[] BoatBranch =
    {
        new Vector2(14f, -64f), new Vector2(40f, -70f), new Vector2(70f, -62f), new Vector2(92f, -46f),
    };

    // 갈림길 3 (돌아오는 길): 거대 버섯 언덕을 동쪽으로 돌아 판자 건널목을 지나 본길로 돌아온다.
    public static readonly Vector2[] MushroomLoop =
    {
        new Vector2(6f, 36f), new Vector2(30f, 34f), new Vector2(54f, 50f), new Vector2(50f, 76f),
        new Vector2(26f, 86f), new Vector2(2f, 86f),
    };

    // 갈림길 4 (막다른 길): 북서쪽 버섯 숲. 크고 작은 버섯이 빽빽해 시야가 끊기는 곳, 끝에 큰 보물상자.
    public static readonly Vector2[] GroveBranch =
    {
        new Vector2(2f, 86f), new Vector2(-28f, 92f), new Vector2(-58f, 100f), new Vector2(-84f, 92f),
    };

    public static readonly Vector2[][] AllPaths = { MainPath, HutBranch, BoatBranch, MushroomLoop, GroveBranch };

    // ---------------------------------------------------------------- 판자 길 (물길 건널목)
    // 길 위 두 점 사이. 이 구간은 둑을 돋우지 않아 물이 흐르고, 그 위에 판자 길을 놓는다.
    // 판자는 양 끝에서 DeckOverhang만큼 둑길 위로 더 나가 얹힌다 (판자 끝이 물 위에 떠 있지 않게).
    public static readonly Vector2[] BoardwalkStarts = { new Vector2(9.5f, -83.5f), new Vector2(-86f, 48f), new Vector2(52.8f, 57.8f) };
    public static readonly Vector2[] BoardwalkEnds = { new Vector2(12.5f, -70.5f), new Vector2(-100f, 55f), new Vector2(51.2f, 68.2f) };
    public const float DeckOverhang = 2f;
    private const float SpanShrink = 3f; // 물이 흐르는 구간 = 판자 구간에서 양 끝 3m씩 안쪽 (그 바깥은 둑길이 솟는다)

    // ---------------------------------------------------------------- 장소
    public static Vector2 StartCamp => MainPath[0];
    public static Vector2 ExitMouth => MainPath[MainPath.Length - 1];
    public const float ExitTunnelDepth = 7f;
    public static readonly Vector2 RestCamp = new Vector2(-38f, -6f);   // 쉼터 언덕 위 (본길 서쪽)
    public const float CampClearRadius = 7f;
    public static Vector2 HutBoardwalkEnd => HutBranch[HutBranch.Length - 1];
    public static Vector2 BoatEnd => BoatBranch[BoatBranch.Length - 1];
    public static Vector2 GroveEnd => GroveBranch[GroveBranch.Length - 1];
    public static readonly Vector2 GreatMushroom = new Vector2(30f, 60f); // 가운데 표지: 안개 위로 갓이 보인다
    public static readonly Vector2 BoatSpot = new Vector2(101f, -37f);
    public const float BoatYaw = -24f;
    public static readonly Vector2 GroveCenter = new Vector2(-70f, 96f);
    public const float GroveRadius = 24f;

    // ---------------------------------------------------------------- 언덕 (x, z, 반지름, 높이)
    public static readonly Vector4[] Knolls =
    {
        new Vector4(-18f, -124f, 12f, 0.9f),  // 시작 캠프 (마른 땅)
        new Vector4(-30f, -6f, 16f, 2.4f),    // 쉼터 언덕: 본길이 넘어간다 (오르막·내리막)
        new Vector4(30f, 60f, 20f, 3.2f),     // 거대 버섯 언덕 (뿌리 줄기가 솟아 있다)
        new Vector4(62f, -10f, 15f, 4f),      // 바위 둔덕: 길에서 떨어진 숨을 곳
        new Vector4(-72f, 96f, 22f, 0.6f),    // 버섯 숲 (물이 고이지 않는 땅)
    };
    private const int MushroomKnoll = 2;

    // ---------------------------------------------------------------- 물
    // 물길 (선, 반너비 hw): 바닥이 -0.85m까지 파인다. 물에 빠져도 비탈 둑으로 걸어 나올 수 있다.
    public static readonly Vector2[] ChannelSouth =
    {
        new Vector2(-80f, -66f), new Vector2(-40f, -80f), new Vector2(11f, -77f), new Vector2(34f, -90f), new Vector2(56f, -112f), new Vector2(70f, -134f),
    };
    public static readonly Vector2[] ChannelEast =
    {
        new Vector2(47f, 63f), new Vector2(70f, 58f), new Vector2(100f, 66f), new Vector2(134f, 60f),
    };
    // 거리 함수에 넘길 묶음을 미리 만들어 둔다 (땅 높이를 수십만 번 재므로 매번 배열을 새로 만들지 않게)
    private static readonly Vector2[][] Channels = { ChannelSouth, ChannelEast };
    private const float ChannelHalfWidth = 5f;
    private const float ChannelDepth = -0.85f;

    // 호수·깊은 웅덩이 (x, z, 반지름, 바닥 높이)
    public static readonly Vector4[] Ponds =
    {
        new Vector4(-106f, 58f, 15f, -0.8f),  // 수상 오두막 호수
        new Vector4(100f, -38f, 11f, -1.0f),  // 가라앉은 배 웅덩이
        new Vector4(46f, 63f, 6f, -0.7f),     // 동쪽 물길이 시작되는 샘
    };

    // 이끼 늪 (x, z, 반지름): 물 위에 물풀이 빽빽이 덮여 멀리서는 이끼 땅과 같아 보인다. 밟으면 빠지고 느려진다.
    // 길 바로 옆(지름길로 질러가고 싶은 자리)에 둔다. 확인 방법: 가까이 보면 평평하고 윤기가 있다 / 돌을 던지면 가라앉는다.
    public static readonly Vector3[] Mires =
    {
        new Vector3(6f, -108f, 5f),
        new Vector3(-10f, -48f, 6f),
        new Vector3(-50f, 14f, 5f),
        new Vector3(-6f, 52f, 6f),
        new Vector3(36f, -56f, 5f),
        new Vector3(-30f, 104f, 4.5f),
        new Vector3(36f, 98f, 5f),
    };
    public const float MireDepth = -0.35f;
    public const float MireSurfaceLift = 0.03f; // 물풀 판은 물 판보다 3cm 위 (멀리서 깜빡이지 않게)

    // ---------------------------------------------------------------- 높이

    /// <summary>(x, z)의 땅 높이. 길은 둑길로 돋우고(판자 구간 빼고), 출구 굴 밑은 굴 바닥 아래로 판다.</summary>
    public static float Height(float x, float z)
    {
        float natural = NaturalHeight(x, z);
        float distance = DistanceFromPaths(x, z, out Vector2 nearest);
        float blend = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WideRegionKit.PathHalfWidth + 0.5f, WideRegionKit.PathHalfWidth + 4.5f, distance));
        float height = natural;
        if (blend > 0f)
        {
            height = Mathf.Lerp(natural, NaturalHeight(nearest.x, nearest.y), blend);
            // 둑길: 길 가운데는 물 위 CausewayHeight 이상, 옆으로 갈수록 원래 땅으로 내려간다.
            // 판자 길 구간은 돋우지 않는다 (물이 흐르고 그 위를 판자로 건넌다).
            if (height < CausewayHeight)
            {
                height += (CausewayHeight - height) * blend * (1f - SpanMask(x, z));
            }
        }
        return WideRegionKit.CarveExitTunnel(x, z, height, ExitMouth, ExitFloorHeight(), ExitTunnelDepth);
    }

    /// <summary>이끼 낀 늪 바닥의 작은 기복과 풀 둔덕 (물길·언덕 빼고)</summary>
    public static float BaseHeight(float x, float z)
    {
        float broad = (Mathf.PerlinNoise(x * 0.02f + 3f, z * 0.02f + 5f) - 0.5f) * 0.5f;
        float hummocks = Mathf.Pow(Mathf.PerlinNoise(x * 0.11f + 7f, z * 0.11f + 2f), 3f) * 0.55f; // 풀 무더기 둔덕
        return 0.18f + broad + hummocks;
    }

    public static float NaturalHeight(float x, float z)
    {
        float height = BaseHeight(x, z);

        // 언덕 높이 먼저 잰다: 언덕 위에는 웅덩이가 생기지 않게
        float knollRise = 0f, knollShare = 0f;
        for (int i = 0; i < Knolls.Length; i++)
        {
            Vector4 k = Knolls[i];
            float d = new Vector2(x - k.x, z - k.y).magnitude;
            float shape = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(k.z * 0.25f, k.z, d));
            if (shape <= 0f)
            {
                continue;
            }
            float rise = k.w * shape * (0.85f + 0.3f * Mathf.PerlinNoise(x * 0.05f + i * 4f, z * 0.05f));
            if (i == MushroomKnoll)
            {
                // 거대 버섯 뿌리: 버섯 둘레로 퍼지는 굵은 줄기 여섯 갈래 (밖으로 갈수록 낮아진다)
                float angle = Mathf.Atan2(z - k.y, x - k.x);
                float root = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(angle * 6f + Mathf.PerlinNoise(x * 0.08f, z * 0.08f) * 1.5f)), 6f);
                rise += 0.7f * root * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, k.z, d)));
            }
            knollRise = Mathf.Max(knollRise, rise);
            knollShare = Mathf.Max(knollShare, Mathf.Clamp01(shape * 1.5f));
        }

        // 웅덩이(잡음): 낮은 자리에 물이 고인다. 언덕 위에는 없다.
        float poolNoise = Mathf.PerlinNoise(x * 0.03f + 13f, z * 0.03f + 17f);
        float pool = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.4f, poolNoise))) * (1f - knollShare);
        height = Mathf.Lerp(height, -0.45f, pool);

        // 물길: 굽이치는 선을 따라 파인 물 (둑은 완만해서 걸어 나온다)
        float channel = WideRegionKit.DistanceFromPaths(Channels, x, z, out _);
        float wobble = 1.2f * (Mathf.PerlinNoise(x * 0.06f + 31f, z * 0.06f + 8f) - 0.5f);
        float inChannel = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ChannelHalfWidth - 1.5f, ChannelHalfWidth + 2.5f, channel + wobble));
        height = Mathf.Lerp(height, ChannelDepth, inChannel);

        // 호수·깊은 웅덩이
        for (int i = 0; i < Ponds.Length; i++)
        {
            Vector4 p = Ponds[i];
            float d = new Vector2(x - p.x, z - p.y).magnitude;
            float angle = Mathf.Atan2(z - p.y, x - p.x);
            float ragged = p.z * (1f + 0.1f * Mathf.Sin(angle * 3f + i * 2f) + 0.05f * Mathf.Sin(angle * 7f + i));
            float inside = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ragged - 3f, ragged + 2f, d));
            height = Mathf.Lerp(height, p.w, inside);
        }

        // 이끼 늪: 가운데 0.55r까지 -0.35m, 0.95r에서 원래 땅 (물 판은 0.82r 이상이라 빈틈 없이 덮는다)
        for (int i = 0; i < Mires.Length; i++)
        {
            Vector3 m = Mires[i];
            float d = new Vector2(x - m.x, z - m.y).magnitude;
            float inside = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(m.z * 0.55f, m.z * 0.95f, d));
            height = Mathf.Lerp(height, MireDepth, inside);
        }

        height += knollRise;

        // 경계 숲 언덕: 높이·시작선이 들쭉날쭉한 능선 (CLAUDE.md 11번: 일정한 벽 금지). 이끼 언덕이라 층리 턱은 얕게.
        float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z))
            + 12f * (Mathf.PerlinNoise(x * 0.012f + 5f, z * 0.012f + 1f) - 0.5f)
            + 3f * (Mathf.PerlinNoise(x * 0.05f + 11f, z * 0.05f + 3f) - 0.5f);
        float ridgeHeight = BorderHeight * (0.5f + 0.8f * Mathf.PerlinNoise(x * 0.02f + 21f, z * 0.02f + 8f));
        float ridgeRise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BorderStart, WideRegionKit.HalfSize - 2f, edge));
        height += ridgeHeight * Mathf.Clamp01(ridgeRise + 0.03f * Mathf.Sin(ridgeRise * 18.85f));

        // 출구 굴을 감싸는 산: 입구 양옆은 가파른 절벽, 굴 바위 위는 바위 꼭대기보다 낮게 (PassageMouthBuilder.HillAroundMouth).
        // 예전 "9m 뒤까지 천천히 솟는 언덕"은 굴 바위 옆·위가 상자처럼 튀어나와 보였다 (원정 맵 테스트 지적 두 번).
        float exitHill = PassageMouthBuilder.HillAroundMouth(Mathf.Abs(x - ExitMouth.x), z - ExitMouth.y, 5.6f, 6.8f, ExitTunnelDepth, true);
        return height + exitHill;
    }

    // 판자 길 구간 안쪽이면 1 (둑을 돋우지 않는다), 멀어지면 0
    private static float SpanMask(float x, float z)
    {
        if (shrunkSpans == null)
        {
            shrunkSpans = new Vector2[BoardwalkStarts.Length][];
            for (int i = 0; i < BoardwalkStarts.Length; i++)
            {
                Vector2 a = BoardwalkStarts[i], b = BoardwalkEnds[i];
                Vector2 along = (b - a).normalized;
                shrunkSpans[i] = new[] { a + along * SpanShrink, b - along * SpanShrink };
            }
        }
        float d = WideRegionKit.DistanceFromPaths(shrunkSpans, x, z, out _);
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.5f, 4.5f, d));
    }
    private static Vector2[][] shrunkSpans;

    /// <summary>
    /// 출구 굴 바닥 높이 = 둑길 높이. 굴 앞 둑길(0.22m)과 굴 바닥이 턱 없이 이어진다.
    /// (굴 둘레 땅은 경계 언덕이 솟기 시작해 0.5m쯤 되지만, 굴 자리는 CarveExitTunnel이 바닥까지 판다)
    /// </summary>
    public static float ExitFloorHeight()
    {
        return CausewayHeight;
    }

    // ---------------------------------------------------------------- 도움 함수

    public static float DistanceFromPaths(float x, float z)
    {
        return WideRegionKit.DistanceFromPaths(AllPaths, x, z, out _);
    }

    public static float DistanceFromPaths(float x, float z, out Vector2 nearest)
    {
        return WideRegionKit.DistanceFromPaths(AllPaths, x, z, out nearest);
    }

    /// <summary>물에 잠긴 자리인지 (땅이 물 높이 + margin 아래)</summary>
    public static bool IsWet(float x, float z, float margin)
    {
        return Height(x, z) < WaterLevel + margin;
    }

    /// <summary>가장 가까운 이끼 늪 가장자리까지 거리 (늪 안이면 음수)</summary>
    public static float NearestMireDistance(float x, float z)
    {
        float best = float.MaxValue;
        for (int i = 0; i < Mires.Length; i++)
        {
            best = Mathf.Min(best, new Vector2(x - Mires[i].x, z - Mires[i].y).magnitude - Mires[i].z);
        }
        return best;
    }

    /// <summary>판자 길 i번의 실제 판자 양 끝 (물길 구간 + 양쪽 둑 위로 얹히는 부분)</summary>
    public static void DeckEnds(int index, out Vector2 from, out Vector2 to)
    {
        Vector2 a = BoardwalkStarts[index], b = BoardwalkEnds[index];
        Vector2 along = (b - a).normalized;
        from = a - along * DeckOverhang;
        to = b + along * DeckOverhang;
    }
}
