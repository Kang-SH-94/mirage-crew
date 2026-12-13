// =============================================================================
// BorderRidgeShape.cs  (에디터 전용, 높이 계산만)
// 역할: 넓은 맵 가장자리를 막는 능선의 높이. 모든 넓은 맵(협곡, 유적, 소금 평원, 포자 늪, 광산)이 같은 모양 규칙을 쓴다.
// 붙이는 곳: 어디에도 붙이지 않는다. 각 지역 Layout의 Height(x, z)가 부른다.
//
// 왜 만들었나 (2026-12-13 테스트: "이 맵 외곽 부분이 자연스럽지 않아" - 곧은 네모 능선이 한 장의 벽처럼 솟았다):
//   - 경계선: 가로·세로 중 먼 쪽(네모)이 아니라 모서리가 둥근 모양 + 크게 굽이치는 잡음. 능선 발치가 들쭉날쭉하다.
//     잡음은 거의 바깥쪽으로만 민다 (원래 시작선보다 2m 넘게 안으로 들어오지 않는다: 맵 안 배치물을 덮지 않게).
//   - 높이: 자리마다 0.6~1.3배로 달라 낮은 안부와 높은 봉우리가 생긴다.
//   - 층진 절벽: 3.8m 층마다 좁은 턱 + 가파른 면 (무너진 지층). 층 높이가 점프(1.2m)보다 커서 오를 수 없다.
//   시안: 프로젝트 파일 art-mock/fix-renders/map-border-before-after.png (사용자 확인 2026-12-13)
// =============================================================================
using UnityEngine;

public static class BorderRidgeShape
{
    private const float TerraceStep = 3.8f;   // 층 하나의 높이 (미터)
    private const float TerraceMix = 0.75f;   // 1에 가까울수록 층이 또렷하다

    /// <summary>
    /// 가장자리 능선 높이(땅 높이에 더할 값). borderStart = 능선이 솟기 시작하는 거리, fullAt = 가장 높아지는 거리
    /// (가운데에서 잰 거리, 모서리는 둥글게), borderHeight = 평균 높이.
    /// </summary>
    public static float Height(float x, float z, float borderStart, float fullAt, float borderHeight)
    {
        float rise = Rise(x, z, borderStart, fullAt);
        if (rise <= 0f)
        {
            return 0f;
        }
        float peak = borderHeight * (0.6f + 0.7f * Mathf.PerlinNoise(x * 0.018f + 21f, z * 0.018f + 8f));
        float smooth = peak * rise;
        // 층: 층 높이로 나눈 몫은 평평한 턱, 나머지의 뒤쪽 45%에서 다음 층으로 가파르게 오른다
        float level = smooth / TerraceStep;
        float floorLevel = Mathf.Floor(level);
        float terraced = (floorLevel + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, level - floorLevel))) * TerraceStep;
        return Mathf.Lerp(smooth, terraced, TerraceMix);
    }

    /// <summary>0 = 능선 밖(맵 안쪽), 1 = 능선 꼭대기. 발치가 굽이치는 부드러운 오르막.</summary>
    public static float Rise(float x, float z, float borderStart, float fullAt)
    {
        // 모서리를 조금 둥글린 네모 거리: 곧은 변 가운데는 네모(가로·세로 중 먼 쪽)와 같고, 맵 모서리 쪽만 능선이 살짝 일찍 솟아
        // 위에서 봐도 직각 모서리가 아니다. 둥글리는 양을 35%로 줄여 모서리 근처 배치물(캠프·보물)을 덮지 않게 했다
        float ax = Mathf.Abs(x), az = Mathf.Abs(z);
        float square = Mathf.Max(ax, az);
        float round = Mathf.Pow(Mathf.Pow(ax, 8f) + Mathf.Pow(az, 8f), 1f / 8f);
        float edge = square + 0.35f * (round - square);
        // 발치를 굽이치게: 큰 굽이(±) + 작은 굽이. 대부분 바깥으로 밀어 맵 안 배치물을 덮지 않는다
        float wander = 12f * (Mathf.PerlinNoise(x * 0.012f + 5f, z * 0.012f + 1f) - 0.15f)
            + 3f * (Mathf.PerlinNoise(x * 0.05f + 11f, z * 0.05f + 3f) - 0.5f);
        float start = Mathf.Min(borderStart + wander, fullAt - 6f); // 오르막 폭은 적어도 6m
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, fullAt, edge));
    }

    /// <summary>
    /// 능선 발치를 따라 무너진 돌무더기를 무리 지어 놓는다 (시안의 "발치 돌무더기"). 굽이치는 발치를 네 변에서 따라가며
    /// 2.5m마다 한 번 굴려 무더기 하나(돌 1~4개)를 둔다. 무릎(0.25m)보다 큰 돌은 충돌체가 있다 (CLAUDE.md 11번).
    /// 맵 안쪽 배치물에 닿지 않게 발치보다 안쪽으로는 1.5m까지만 놓는다.
    /// </summary>
    public static void BuildFootScree(Transform parent, System.Func<float, float, float> height, float borderStart, float fullAt,
        Material rock, System.Random random, System.Func<float, float, bool> keepClear = null)
    {
        // keepClear(x, z)가 true인 자리(지역 출구 굴 안 등)에는 돌을 두지 않는다.
        // 출구 굴이 가장자리 능선을 뚫고 들어가서, 능선 발치 돌무더기가 굴 바닥(파인 땅) 위에 생겨 길을 막았다 (2026-12-13 테스트).
        Transform group = new GameObject("BorderScree").transform;
        group.SetParent(parent, false);
        Mesh[] stones =
        {
            NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_A", 1, 0.16f, 21),
            NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22),
        };
        for (int side = 0; side < 4; side++)
        {
            for (float t = -fullAt + 4f; t < fullAt - 4f; t += 2.5f)
            {
                if (random.NextDouble() > 0.55)
                {
                    continue; // 빈틈을 남겨 무더기끼리 떨어지게 (고르게 줄 세우지 않는다)
                }
                // 이 변에서 맵 밖으로 걸어가며 오르막이 시작되는 발치를 찾는다
                Vector2 along = side < 2 ? new Vector2(1f, 0f) : new Vector2(0f, 1f);
                Vector2 outward = side == 0 ? Vector2.up : side == 1 ? Vector2.down : side == 2 ? Vector2.right : Vector2.left;
                Vector2 foot = Vector2.zero;
                bool found = false;
                for (float d = borderStart - 6f; d < fullAt; d += 0.5f)
                {
                    Vector2 p = along * t + outward * d;
                    if (Rise(p.x, p.y, borderStart, fullAt) > 0.04f)
                    {
                        foot = p;
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    continue;
                }
                int count = 1 + random.Next(4);
                for (int i = 0; i < count; i++)
                {
                    Vector2 p = foot + outward * (float)(random.NextDouble() * 4.0 - 1.5) + along * (float)(random.NextDouble() * 3.0 - 1.5);
                    float size = 0.35f + (float)(random.NextDouble() * random.NextDouble()) * 1.8f; // 작은 돌이 많고 큰 돌은 드물게
                    // 모양·돌림 난수를 건너뛰기 전에 먼저 뽑는다: 굴 옆 돌 하나를 빼도 다른 돌 자리는 그대로다 (맵 씨앗 규칙)
                    Mesh stoneMesh = stones[random.Next(stones.Length)];
                    Quaternion rotation = Quaternion.Euler((float)random.NextDouble() * 20f, (float)random.NextDouble() * 360f, (float)random.NextDouble() * 20f);
                    if (keepClear != null && keepClear(p.x, p.y))
                    {
                        continue;
                    }
                    Vector3 scale = new Vector3(size * 1.25f, size * 0.8f, size);
                    // 반쯤 묻는다 (비탈 쪽 땅이 높으므로 둘레에서 가장 낮은 땅 기준: 뜨지 않게)
                    float ground = Mathf.Min(height(p.x, p.y), height(p.x + size, p.y), height(p.x - size, p.y),
                        height(p.x, p.y + size), height(p.x, p.y - size));
                    GameObject stone = NatureDecorator.CreateMeshObject("ScreeRock", group, stoneMesh, rock,
                        new Vector3(p.x, ground + size * 0.25f, p.y), rotation, scale);
                    if (size * 0.8f > 0.25f)
                    {
                        NatureDecorator.AddSolidCollider(stone);
                    }
                }
            }
        }
        NatureDecorator.MarkStatic(group.gameObject);
    }
}
