// =============================================================================
// RegionSanityCheck.cs  (에디터 전용)
// 역할: 지역(동굴·던전·유적)을 다 만든 뒤 자동으로 도는 점검.
//   (1) 떠 있는 물체: 장식·소품 하나하나가 바닥·벽·천장이나 다른 물체에 닿아 있는지 확인한다.
//       물체 둘레를 4cm 넓힌 상자 안에 다른 충돌체가 하나도 없으면 "허공에 떠 있다"로 본다.
//   (2) 뚫린 곳(동굴만): CaveRegionBuilder.CountOpenings가 굴 안에서 사방으로 광선을 쏴서 빠져나가는 곳을 센다.
// 붙이는 곳: 어디에도 붙이지 않는다. RegionContentBuilder.Build가 지역을 만든 직후 부른다.
//
// 결과는 Console(콘솔)에 "[지역 점검] 던전: 떠 있는 물체 0곳" 처럼 나온다. 0이 아니면 경고로 이름과 위치를 적는다.
// 테스트로 넘기기 전에 모든 지역이 0곳이어야 한다 (CLAUDE.md 11번).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class RegionSanityCheck
{
    // 원래 공중에 있는 것 (불꽃, 빛) — 떠 있어도 괜찮다
    private static readonly string[] AirborneNames = { "Flame" };

    // 바닥에 서 있어야 하는 물체 이름 (이름에 이 글자가 들어 있으면 밑동 네 귀퉁이를 따로 잰다)
    private static readonly string[] GroundedNames = { "Stalagmite", "FallenRock", "WallRock", "Boulder" };

    // 밑동 귀퉁이 아래 바닥이 이만큼(m) 넘게 떨어져 있으면 "한쪽이 떠 있다"
    private const float BaseGapLimit = 0.12f;

    // 이 크기(가장 긴 변, m)보다 큰 것은 구조물(벽·바닥·굴 메시)이라 검사하지 않는다
    private const float StructureSize = 6f;

    // 물체 둘레를 이만큼 넓혀서 닿는 것을 찾는다 (이보다 크게 떠 있으면 눈에 보인다)
    private const float ContactMargin = 0.04f;

    /// <summary>지역 하나를 점검하고 문제 수를 돌려준다. label = Console에 찍을 지역 이름.</summary>
    public static int Run(RegionBuildResult result, string label)
    {
        if (result == null || result.root == null)
        {
            return 0;
        }
        Physics.SyncTransforms(); // 방금 만든 물체 위치를 물리 엔진에 반영 (에디터에서는 자동으로 안 된다)
        List<string> floating = FindFloating(result.root);
        // "어딘가에 닿아 있다"만으로는 비탈에서 한쪽 밑동이 뜬 석순을 못 잡았다 (윗쪽이 바닥에 닿아 있으므로).
        // 바닥에 서는 물체는 밑동 네 귀퉁이 아래 바닥까지 거리를 따로 잰다 (2026-12-13 테스트 지적).
        floating.AddRange(FindLiftedBases(result.root));
        // 넓은 동굴(CaveTunnelKit으로 만든 굴)이면 그 굴을, 아니면 지금 동굴(CaveRegionBuilder)을 센다
        int openings = result.style != RegionStyle.Cave ? 0
            : CaveTunnelKit.Current != null ? CaveTunnelKit.Current.CountOpenings() : CaveRegionBuilder.CountOpenings();

        // 이유 없는 막다른 길 (DeadEndPolicy): 길이 이유 없이 막히면 안 된다 (2026-12-13 테스트 지적)
        List<string> deadEnds = DeadEndPolicy.FindUnexplained(RegionDeadEnds.Names, RegionDeadEnds.Reasons);
        for (int i = 0; i < deadEnds.Count; i++)
        {
            Debug.LogWarning("[지역 점검] " + label + ": 이유 없는 막다른 길: " + deadEnds[i]);
        }
        string summary = "[지역 점검] " + label + ": 이유 없는 막다른 길 " + deadEnds.Count + "곳, 떠 있는 물체 " + floating.Count + "곳"
            + (result.style == RegionStyle.Cave ? ", 뚫린 곳 " + openings + "곳" : "");
        if (floating.Count == 0 && openings == 0 && deadEnds.Count == 0)
        {
            Debug.Log(summary);
        }
        else
        {
            Debug.LogWarning(summary);
            for (int i = 0; i < floating.Count && i < 20; i++)
            {
                Debug.LogWarning("  떠 있음: " + floating[i]);
            }
        }
        int total = floating.Count + openings + deadEnds.Count;
        RegionDeadEnds.Clear(); // 다음 지역(넓은 지역 등 표를 쓰지 않는 빌더)에 남지 않게 비운다
        return total;
    }

    // 1단계: 충돌체(바닥·벽·천장·다른 물체)에 닿은 물체를 "붙어 있음"으로 표시한다.
    // 2단계: 아직 안 붙은 물체가 "붙어 있음" 물체의 겉모양에 닿으면 그것도 붙어 있다 (사다리 가로대 → 세로대 → 바닥,
    //        통의 쇠테 → 통). 더 바뀌지 않을 때까지 되풀이한다. 끝까지 남은 것이 허공에 뜬 물체다.
    private static List<string> FindFloating(Transform root)
    {
        MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>();
        bool[] attached = new bool[renderers.Length];
        bool[] skipped = new bool[renderers.Length]; // 검사하지 않는 것은 2단계의 "닿은 상대"로도 쓰지 않는다 (큰 굴 메시의 범위 상자는 굴 속 전체를 덮는다)
        Collider[] hits = new Collider[16]; // 결과 배열을 한 번만 만들어 다시 쓴다
        for (int r = 0; r < renderers.Length; r++)
        {
            MeshRenderer renderer = renderers[r];
            Bounds bounds = renderer.bounds;
            if (IsAirborneByDesign(renderer.transform)
                || Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)) > StructureSize)
            {
                attached[r] = true; // 검사하지 않는 것 (불꽃, 큰 구조물)
                skipped[r] = true;
                continue;
            }
            Vector3 extents = bounds.extents + Vector3.one * ContactMargin;
            int count = Physics.OverlapBoxNonAlloc(bounds.center, extents, hits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int h = 0; h < count; h++)
            {
                if (hits[h].transform != renderer.transform) // 자기 자신의 충돌체는 빼고 센다
                {
                    attached[r] = true;
                    break;
                }
            }
        }

        bool changed = true;
        while (changed)
        {
            changed = false;
            for (int r = 0; r < renderers.Length; r++)
            {
                if (attached[r])
                {
                    continue;
                }
                Bounds near = renderers[r].bounds;
                near.Expand(ContactMargin * 2f);
                for (int g = 0; g < renderers.Length; g++)
                {
                    if (attached[g] && !skipped[g] && g != r && near.Intersects(renderers[g].bounds))
                    {
                        attached[r] = true;
                        changed = true;
                        break;
                    }
                }
            }
        }

        List<string> problems = new List<string>();
        for (int r = 0; r < renderers.Length; r++)
        {
            if (!attached[r])
            {
                problems.Add(PathOf(renderers[r].transform, root) + " @ " + renderers[r].bounds.center.ToString("F1"));
            }
        }
        return problems;
    }

    // 바닥에 서는 물체(GroundedNames)의 밑면 네 귀퉁이(겉 상자 밑면을 70%로 줄인 네모) 아래 바닥이 BaseGapLimit보다 멀면 문제
    private static List<string> FindLiftedBases(Transform root)
    {
        List<string> problems = new List<string>();
        MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>();
        for (int r = 0; r < renderers.Length; r++)
        {
            if (!IsGroundedByName(renderers[r].name))
            {
                continue;
            }
            Bounds b = renderers[r].bounds;
            float worstGap = 0f;
            for (int k = 0; k < 4; k++)
            {
                float sx = (k & 1) == 0 ? -0.7f : 0.7f;
                float sz = (k & 2) == 0 ? -0.7f : 0.7f;
                Vector3 corner = new Vector3(b.center.x + b.extents.x * sx, b.min.y, b.center.z + b.extents.z * sz);
                float ground = GroundBelow(corner, renderers[r].transform);
                worstGap = Mathf.Max(worstGap, b.min.y - ground);
            }
            if (worstGap > BaseGapLimit)
            {
                problems.Add(PathOf(renderers[r].transform, root) + " 밑동 한쪽이 " + worstGap.ToString("F2") + "m 뜸 @ " + b.center.ToString("F1"));
            }
        }
        return problems;
    }

    private static bool IsGroundedByName(string name)
    {
        for (int i = 0; i < GroundedNames.Length; i++)
        {
            if (name.Contains(GroundedNames[i]))
            {
                return true;
            }
        }
        return false;
    }

    // 점 바로 아래(0.3m 위에서 쏴서 2m 안) 바닥 높이. 자기 자신은 뺀다. 못 찾으면 그 점 높이 (= 문제로 보지 않는다:
    // 벽 속으로 삐져나간 귀퉁이는 아래에 바닥이 없을 수 있다)
    private static float GroundBelow(Vector3 point, Transform self)
    {
        RaycastHit[] hits = Physics.RaycastAll(point + Vector3.up * 0.3f, Vector3.down, 2.3f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MinValue;
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].transform != self && hits[i].point.y > best)
            {
                best = hits[i].point.y;
            }
        }
        return best > float.MinValue ? best : point.y;
    }

    private static bool IsAirborneByDesign(Transform t)
    {
        for (Transform p = t; p != null; p = p.parent)
        {
            for (int i = 0; i < AirborneNames.Length; i++)
            {
                if (p.name.Contains(AirborneNames[i]))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static string PathOf(Transform t, Transform root)
    {
        string path = t.name;
        for (Transform p = t.parent; p != null && p != root; p = p.parent)
        {
            path = p.name + "/" + path;
        }
        return path;
    }
}
