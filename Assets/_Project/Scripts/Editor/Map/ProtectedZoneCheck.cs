// =============================================================================
// ProtectedZoneCheck.cs  (에디터 전용)
// 역할: 맵을 다 만든 뒤 "진행에 꼭 필요한 곳"이 막히지 않았는지 확인하고 고친다.
//   1) 보호 구역을 모은다: 맵 빌더가 넣은 길(꺾은선) + 씬에서 자동으로 찾은 핵심 지점
//      (지역 통로 RegionPassage, 사다리 LadderZone, 상호작용 물체 Interactable(상자·기믹·퍼즐), 목표 지점 RunWaypoint)
//   2) 보호 구역에 닿은 단단한 장식(바위·나무·통나무)을 치운다 (OverlapCheck와 같은 "장식" 판정)
//   3) 길을 0.5m마다 따라가며 사람 몸(반지름 0.45m, 키 2.2m)이 지나갈 수 있는지 물리로 검사한다.
//      막힌 곳이 남으면 Console(콘솔)에 위치와 막은 물체를 찍는다 → "길 막힘 0곳"이어야 테스트로 넘긴다.
// 테스트 지적: "여긴 왜 돌로 막혀있어 — 진행에 필요한 곳이나 중요 부분은 이런 오브젝트가 생기지 않게".
// 붙이는 곳: 어디에도 붙이지 않는다. ExpeditionMapBuilder가 겹침 검사 뒤에 Run을 부른다.
// 앞으로 씨앗(MapSeed)으로 맵을 뽑을 때는 배치 단계가 놓기 전에 ProtectedZoneSet.Blocks로 먼저 피하고,
// 이 검사는 마지막 안전망으로 남긴다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class ProtectedZoneCheck
{
    private const float BodyRadius = 0.45f;   // 사람 몸 반지름 (충돌체 0.5보다 조금 작게: 스치는 정도는 지나갈 수 있다)
    private const float BodyHeight = CrewBody.Height; // 캐릭터 키는 한곳(CrewBody)에서 정한다
    private const float StepHeight = 0.5f;    // 이 높이 아래 물체는 넘어간다 (오를 수 있는 턱)
    private const float SampleStep = 0.5f;
    private const float MaxRisePerStep = 0.6f; // 0.5m 걸음 하나에 오를 수 있는 높이 (턱 0.5m, 50도 비탈 0.6m)

    /// <summary>
    /// 길 하나: 월드 좌표 점들(x, z). 맵 빌더가 넣는다. 높이는 검사할 때 아래로 광선을 쏴 땅에서 잰다.
    /// </summary>
    public struct Route
    {
        public string name;
        public Vector2[] points;
        public float halfWidth;
    }

    /// <summary>보호 구역을 모아 장식을 치우고, 길이 막혔는지 센다. 남은 막힘 수를 돌려준다.</summary>
    public static int Run(Transform world, IList<Route> routes)
    {
        Physics.SyncTransforms();
        ProtectedZoneSet zones = new ProtectedZoneSet();
        for (int i = 0; i < routes.Count; i++)
        {
            zones.AddPath(Flatten(routes[i].points), routes[i].halfWidth, routes[i].name);
        }
        AddKeyPoints(world, zones);

        int removed = RemoveDecorationsInZones(world, zones);
        Physics.SyncTransforms();

        int blocked = 0;
        for (int i = 0; i < routes.Count; i++)
        {
            blocked += WalkRoute(routes[i]);
        }
        Debug.Log("[보호 구역] 길 " + zones.SegmentCount + "구간, 핵심 지점 " + zones.CircleCount + "곳, 치운 장식 " + removed
            + "개, 길 막힘 " + blocked + "곳");
        return blocked;
    }

    // 씬에서 핵심 지점을 찾아 원 보호 구역으로 넣는다 (맵 빌더가 따로 적지 않아도 새 기믹이 자동으로 보호된다)
    private static void AddKeyPoints(Transform world, ProtectedZoneSet zones)
    {
        foreach (RegionPassage passage in world.GetComponentsInChildren<RegionPassage>(true))
        {
            AddCircle(zones, passage.transform.position, 3f, "지역 통로 " + passage.name);
        }
        foreach (LadderZone ladder in world.GetComponentsInChildren<LadderZone>(true))
        {
            AddCircle(zones, ladder.transform.position, 1.5f, "사다리 " + ladder.name);
        }
        foreach (RunWaypoint waypoint in world.GetComponentsInChildren<RunWaypoint>(true))
        {
            AddCircle(zones, waypoint.transform.position, 2.5f, "목표 지점 " + waypoint.name);
        }
        foreach (Interactable interactable in world.GetComponentsInChildren<Interactable>(true))
        {
            // 상자·기믹·퍼즐 앞에 설 자리 (물체 자체는 OverlapCheck가 장식과 겹치지 않게 정리한다)
            AddCircle(zones, interactable.transform.position, 1.2f, "상호작용 " + interactable.name);
        }
    }

    private static void AddCircle(ProtectedZoneSet zones, Vector3 position, float radius, string label)
    {
        zones.AddCircle(position.x, position.z, radius, label);
    }

    // 보호 구역에 닿은 단단한 장식을 치운다. 장식이 아닌 물체(구조물, 기믹 자체)는 건드리지 않는다.
    private static int RemoveDecorationsInZones(Transform world, ProtectedZoneSet zones)
    {
        int removed = 0;
        HashSet<GameObject> done = new HashSet<GameObject>();
        foreach (Collider collider in world.GetComponentsInChildren<Collider>())
        {
            if (collider == null || !OverlapCheck.IsCheckedSolid(collider))
            {
                continue;
            }
            GameObject decoration = OverlapCheck.DecorationRoot(collider);
            if (decoration == null || done.Contains(decoration))
            {
                continue;
            }
            Bounds bounds = collider.bounds;
            if (bounds.size.y < StepHeight)
            {
                continue; // 넘어갈 수 있는 낮은 돌
            }
            float radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
            if (zones.Blocks(bounds.center.x, bounds.center.z, radius * 0.8f, out string label))
            {
                done.Add(decoration);
                Debug.Log("[보호 구역] " + label + " 안의 장식을 치움: " + decoration.name + " " + bounds.center.ToString("F1"));
                Object.DestroyImmediate(decoration);
                removed++;
            }
        }
        return removed;
    }

    // 길을 따라 사람 몸 캡슐이 들어갈 자리가 있는지 본다. 막힌 곳 수를 돌려준다.
    private static int WalkRoute(Route route)
    {
        int blocked = 0;
        Collider[] hits = new Collider[8];
        // 직전 발 높이. 굴 안에서는 위에서 쏜 광선이 굴 지붕에 맞으므로, 두 번째 점부터는 직전 발 높이 조금 위에서 쏜다
        float lastGroundY = float.NaN;
        for (int i = 0; i + 1 < route.points.Length; i++)
        {
            Vector2 a = route.points[i];
            Vector2 b = route.points[i + 1];
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / SampleStep));
            for (int s = 0; s <= steps; s++)
            {
                Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
                if (!TryGround(p, lastGroundY, out float groundY))
                {
                    continue;
                }
                // 앞 점보다 한 걸음에 오를 수 없을 만큼 높으면 막힘이다. 굴 속을 바위가 채우면 땅 광선이 바위 꼭대기(또는 굴 지붕)에
                // 맞아 몸 검사가 그 위에서 돌아 "안 막힘"으로 지나갔다 (2026-12-13 테스트: 굴 뒤 바위가 굴 안을 막았는데 못 잡음).
                // 오를 수 있는 높이 = 턱(0.5m)과 50도 비탈 한 칸(0.5m x tan50 = 0.6m) 중 큰 값.
                if (!float.IsNaN(lastGroundY) && groundY - lastGroundY > MaxRisePerStep)
                {
                    blocked++;
                    Debug.LogWarning("[보호 구역] 길 막힘: " + route.name + " (" + p.x.ToString("F1") + ", " + p.y.ToString("F1")
                        + ") 한 걸음에 " + (groundY - lastGroundY).ToString("F2") + "m 솟은 턱 (바위·벽이 길을 채움)");
                    continue; // 막힌 높이를 발 높이로 삼지 않는다 (뒤 점들도 원래 바닥 기준으로 검사)
                }
                lastGroundY = groundY;
                Vector3 bottom = new Vector3(p.x, groundY + StepHeight + BodyRadius, p.y);
                Vector3 top = new Vector3(p.x, groundY + BodyHeight - BodyRadius, p.y);
                int count = Physics.OverlapCapsuleNonAlloc(bottom, top, BodyRadius, hits, ~0, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < count; h++)
                {
                    if (OverlapCheck.IsCheckedSolid(hits[h]))
                    {
                        blocked++;
                        Debug.LogWarning("[보호 구역] 길 막힘: " + route.name + " (" + p.x.ToString("F1") + ", " + p.y.ToString("F1")
                            + ") 막은 물체 " + Describe(hits[h]));
                        break;
                    }
                }
            }
        }
        return blocked;
    }

    // 위에서 아래로 광선을 쏴 그 자리 땅(또는 바닥) 높이를 잰다.
    // 걷는 사람처럼 직전 발 높이 + 2m에서 먼저 쏘고(굴 지붕·나뭇가지를 피한다), 못 찾으면 하늘 높이에서 다시 쏜다.
    private static bool TryGround(Vector2 p, float lastGroundY, out float groundY)
    {
        if (!float.IsNaN(lastGroundY)
            && Physics.Raycast(new Vector3(p.x, lastGroundY + 2f, p.y), Vector3.down, out RaycastHit near, 6f, ~0, QueryTriggerInteraction.Ignore))
        {
            groundY = near.point.y;
            return true;
        }
        if (Physics.Raycast(new Vector3(p.x, 500f, p.y), Vector3.down, out RaycastHit hit, 1000f, ~0, QueryTriggerInteraction.Ignore))
        {
            groundY = hit.point.y;
            return true;
        }
        groundY = 0f;
        return false;
    }

    private static string Describe(Collider collider)
    {
        Transform parent = collider.transform.parent;
        return (parent != null ? parent.name + "/" : "") + collider.name;
    }

    private static float[] Flatten(Vector2[] points)
    {
        float[] flat = new float[points.Length * 2];
        for (int i = 0; i < points.Length; i++)
        {
            flat[i * 2] = points[i].x;
            flat[i * 2 + 1] = points[i].y;
        }
        return flat;
    }
}
