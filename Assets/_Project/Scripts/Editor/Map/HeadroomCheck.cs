// =============================================================================
// HeadroomCheck.cs  (에디터 전용)
// 역할: 맵을 다 만든 뒤, 사람이 서서 지나갈 수 있는 바닥 위에 너무 낮게 걸린 덮개(천 차양, 지붕, 들보, 넓은 판)를 찾아
//       Console(콘솔)에 "[머리 높이 검사] 머리 닿는 덮개 N곳"으로 알린다. 0곳이어야 테스트로 넘긴다.
// 붙이는 곳: 어디에도 붙이지 않는다. 맵 빌더가 FloatingObjectCheck 다음에 Run(world)을 부른다.
//
// 왜 만들었나 (2026-12-13 테스트: 망루 차양 천이 낮아 대원 머리가 천을 뚫었다): 덮개 높이를 숫자로 적으면
//   캐릭터 키가 바뀌거나 놓인 바닥 높이가 달라질 때 머리 높이보다 낮아져도 아무도 모른다.
//
// 재는 법: 넓고 납작한 모양(바닥 넓이 1m² 이상, 두께 1m 아래)을 덮개로 본다. 그 아랫면 다섯 점에서 아래로 광선을 쏴
//   처음 닿는 걷는 바닥(위를 보는 면)까지 거리가 1.2m(무릎 위, 탁자·침대 아래는 빼려고)보다 크고
//   CrewBody.MinHeadroom(키 2.2 + 여유 0.3)보다 작으면 "머리가 닿는다"로 센다.
//   나무 잎은 빼고 본다 (낮게 처진 잎은 지나가는 것이 규칙이다, CLAUDE.md 11번). 몬스터도 뺀다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class HeadroomCheck
{
    private const float MinFootprint = 1.0f;   // 이보다 좁은 것(등불, 깃발 끝)은 덮개로 보지 않는다
    private const float MaxThickness = 1.0f;   // 이보다 두꺼운 것은 덮개가 아니라 덩어리(바위, 상자)
    private const float MinGap = 1.2f;         // 이보다 낮은 틈은 사람이 들어가는 곳이 아니다 (탁자, 침상 밑)
    private static readonly string[] SkipWords = { "Leaf", "Leaves", "Canopy", "Foliage", "Tree", "Pine", "Bush", "Grass", "Fog", "Mist" };

    /// <summary>world 아래 낮게 걸린 덮개 수를 센다 (고치지는 않는다: 높이는 만드는 코드에서 CrewBody로 정한다).</summary>
    public static int Run(Transform world)
    {
        int problems = 0;
        List<string> samples = new List<string>();
        foreach (MeshRenderer renderer in world.GetComponentsInChildren<MeshRenderer>(false))
        {
            if (!IsCover(renderer))
            {
                continue;
            }
            Bounds b = renderer.bounds;
            float lowestGap = float.MaxValue;
            for (int i = 0; i < 5; i++)
            {
                float fx = i == 0 ? 0f : (i % 2 == 0 ? 0.6f : -0.6f);
                float fz = i == 0 ? 0f : (i < 3 ? 0.6f : -0.6f);
                Vector3 from = new Vector3(b.center.x + b.extents.x * fx, b.min.y - 0.02f, b.center.z + b.extents.z * fz);
                lowestGap = Mathf.Min(lowestGap, FloorGap(from, renderer.transform));
            }
            if (lowestGap > MinGap && lowestGap < CrewBody.MinHeadroom)
            {
                problems++;
                if (samples.Count < 8)
                {
                    samples.Add(PathOf(renderer.transform) + " (바닥 위 " + lowestGap.ToString("F2") + "m)");
                }
            }
        }
        string message = "[머리 높이 검사] 머리 닿는 덮개 " + problems + "곳 (필요한 높이 " + CrewBody.MinHeadroom.ToString("F1") + "m)";
        if (problems > 0)
        {
            Debug.LogWarning(message + "\n" + string.Join("\n", samples));
        }
        else
        {
            Debug.Log(message);
        }
        return problems;
    }

    // from에서 아래로 처음 닿는 걷는 바닥까지 거리. 덮개 자신과 덮개 밑 머리 막이(이름에 HeadStop)는 바닥이 아니다
    private static float FloorGap(Vector3 from, Transform cover)
    {
        RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, CrewBody.MinHeadroom + 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int h = 0; h < hits.Length; h++)
        {
            Transform t = hits[h].collider.transform;
            if (t == cover || t.name.Contains("HeadStop") || hits[h].normal.y <= 0.7f)
            {
                continue;
            }
            best = Mathf.Min(best, hits[h].distance);
        }
        return best;
    }

    private static bool IsCover(MeshRenderer renderer)
    {
        Bounds b = renderer.bounds;
        if (b.size.x * b.size.z < MinFootprint || b.size.y > MaxThickness)
        {
            return false;
        }
        if (renderer.GetComponentInParent<MonsterView>(true) != null)
        {
            return false;
        }
        for (Transform t = renderer.transform; t != null; t = t.parent)
        {
            for (int i = 0; i < SkipWords.Length; i++)
            {
                if (t.name.Contains(SkipWords[i]))
                {
                    return false;
                }
            }
        }
        return true;
    }

    private static string PathOf(Transform t)
    {
        return t.parent != null ? PathOf(t.parent) + "/" + t.name : t.name;
    }
}
