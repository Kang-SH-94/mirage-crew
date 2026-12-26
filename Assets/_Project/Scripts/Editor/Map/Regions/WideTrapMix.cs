// =============================================================================
// WideTrapMix.cs  (에디터 전용)
// 역할: 넓은 지역 맵(협곡·유적·동굴·던전)에 여러 종류의 함정을 섞어 놓는다.
//       예전에는 넓은 맵 함정이 모두 가시 발판이라 "덮개만 보면 된다"로 외울 수 있었다.
//       2차 함정(이빨 덫, 굴러오는 바위, 포자 버섯, 벽 창)을 그 함정이 어울리는 자리에 섞는다.
// 붙이는 곳: 어디에도 붙이지 않는다. Wide*RegionBuilder들이 부른다.
//
// TrapPlacer와 다른 점: 부르는 쪽이 이미 땅 높이를 잰 자리(Vector3)를 준다.
//   TrapPlacer는 위 8m에서 광선을 쏘아 땅을 찾는데, 던전처럼 천장이 상자 충돌체인 곳에서는 천장 위에 맞는다.
// 받침(굴러오는 바위 둔덕, 벽 창의 돌벽)은 "TrapSupports" 묶음에 넣는다.
//   OverlapCheck·ProtectedZoneCheck는 이 묶음 안을 장식으로 보지 않는다 (지우면 함정이 망가진다).
// =============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

public static class WideTrapMix
{
    /// <summary>받침 묶음 이름. OverlapCheck.DecorationRoot가 이 이름을 보고 장식에서 뺀다.</summary>
    public const string SupportGroupName = "TrapSupports";

    /// <summary>함정 하나의 계획: 종류, 땅 위 자리, 방향(앞 +Z = 길이 이어지는 쪽).</summary>
    public struct Plan
    {
        public TrapKind kind;
        public Vector3 position;
        public float yaw;
        public bool hasBait;   // 미끼(보물·상자)가 있는 함정인가
        public Vector2 bait;   // 미끼 자리 (위에서 본 좌표). 이 함정 둘레에 바위 둥지가 생긴다 (TrapGate)

        public Plan(TrapKind kind, Vector3 position, float yaw)
        {
            this.kind = kind;
            this.position = position;
            this.yaw = yaw;
            hasBait = false;
            bait = Vector2.zero;
        }

        public Plan(TrapKind kind, Vector3 position, float yaw, Vector2 bait)
        {
            this.kind = kind;
            this.position = position;
            this.yaw = yaw;
            hasBait = true;
            this.bait = bait;
        }
    }

    /// <summary>
    /// 계획대로 함정을 놓는다. 돌려받은 배열이 지역의 진짜 함정 목록이다.
    /// pathDistance: 레이아웃의 "길까지 거리" 함수. 주면 함정 종류별 배치 규칙(TrapGate)이 열린 땅의 함정에 바위 길목을 만든다.
    /// </summary>
    public static Trap[] Build(Transform parent, TestMapMaterials materials, List<Plan> plans, bool indoor,
        Func<float, float, float> pathDistance = null)
    {
        Transform traps = new GameObject("Traps").transform;
        traps.SetParent(parent, false);
        Transform supports = new GameObject(SupportGroupName).transform;
        supports.SetParent(parent, false);

        Trap[] result = new Trap[plans.Count];
        for (int i = 0; i < plans.Count; i++)
        {
            Plan plan = plans[i];
            string name = "Trap_" + (i + 1) + "_" + plan.kind;
            GameObject shape = TrapShapeBuilder.CreateTrapShape(plan.kind, name, traps, materials, indoor);
            shape.transform.SetPositionAndRotation(plan.position, Quaternion.Euler(0f, plan.yaw, 0f));
            if (TrapPlacer.LiesFlatOnGround(plan.kind))
            {
                TrapShapeBuilder.FitToGround(shape.transform); // 비탈이면 판을 땅에 맞춰 눕힌다
            }
            Transform support = TrapShapeBuilder.CreateSupport(plan.kind, shape, supports, materials);
            result[i] = TrapShapeBuilder.AddRealTrap(shape, plan.kind, materials);
            TrapShapeBuilder.LinkSupport(result[i], support);
            // 종류별 배치 규칙: 열린 땅이면 바위로 길목·둥지를 만든다 (CLAUDE.md 11번 "함정 배치")
            Vector2? bait = plan.hasBait ? plan.bait : (Vector2?)null;
            TrapGate.Apply(plan.kind, name, plan.position, plan.yaw, bait, pathDistance, indoor, shape.transform, supports, materials);
            TrapShapeBuilder.TrimStalksAgainstSolids(shape); // 둘레 바위 속으로 들어간 풀줄기 덮개 정리
        }
        NatureDecorator.MarkStatic(supports.gameObject);
        return result;
    }

    /// <summary>
    /// 함정마다 나무·바위를 비워 둘 자리를 더한다 (자연물을 만들기 "전에" 부른다).
    /// 굴러오는 바위가 굴러갈 띠에 나무가 서 있거나, 벽 창 돌벽이 바위와 겹치지 않게.
    /// </summary>
    public static void AddClearSpots(List<NatureDecorator.ClearSpot> clear, List<Plan> plans)
    {
        for (int i = 0; i < plans.Count; i++)
        {
            TrapShapeBuilder.GetClearArea(plans[i].kind, out Vector3 localCenter, out float radius);
            Vector3 center = plans[i].position + Quaternion.Euler(0f, plans[i].yaw, 0f) * localCenter;
            clear.Add(new NatureDecorator.ClearSpot(new Vector2(center.x, center.z), radius));
            if (plans[i].hasBait)
            {
                // 미끼 둘레 바위 둥지(TrapGate)가 설 자리: 함정과 미끼 가운데, 나무·바위가 들어오지 않게
                Vector2 mid = (new Vector2(plans[i].position.x, plans[i].position.z) + plans[i].bait) * 0.5f;
                clear.Add(new NatureDecorator.ClearSpot(mid, 5f));
            }
        }
    }

    /// <summary>a에서 b를 보는 방향(도). 함정의 앞(+Z)을 길이 이어지는 쪽으로 맞출 때 쓴다.</summary>
    public static float YawToward(Vector2 a, Vector2 b)
    {
        return Mathf.Atan2(b.x - a.x, b.y - a.y) * Mathf.Rad2Deg;
    }

    /// <summary>yaw 방향으로 섰을 때 (오른쪽 x, 앞 z)만큼 간 자리 (위에서 본 좌표).</summary>
    public static Vector2 Local(Vector2 origin, float yaw, float right, float forward)
    {
        float r = yaw * Mathf.Deg2Rad;
        Vector2 forwardDir = new Vector2(Mathf.Sin(r), Mathf.Cos(r));
        Vector2 rightDir = new Vector2(forwardDir.y, -forwardDir.x);
        return origin + rightDir * right + forwardDir * forward;
    }

    // ------------------------------------------------------------------ 큰 함정 자리 찾기
    // 굴러오는 바위(길 옆 둔덕)와 벽 창(길 옆 돌벽)은 넓은 자리가 필요하다. 아무 데나 두면
    // 둔덕이 다른 길을 막거나, 바위가 언덕을 거꾸로 굴러 오르거나, 돌벽이 캠프를 뚫는다.
    // 그래서 길 구간마다 후보를 숫자로 검사해 처음 통과한 자리를 쓴다 (맵 공식만 쓰니 씨앗과 무관하게 늘 같다).

    /// <summary>자리 검사에 쓰는 지역 정보. 지역 레이아웃 함수를 그대로 넘긴다.</summary>
    public class SiteRules
    {
        public string mapName;                                  // Console 기록용
        public Func<float, float, float> height;                // (x, z) 땅 높이 공식
        public Func<float, float, float> distanceFromPaths;     // (x, z) 가장 가까운 길 가운데까지 거리
        public Func<Vector2, bool> blocked;                     // 두면 안 되는 곳 (메사, 개울, 신전 구역 등)
        public List<Vector2> places = new List<Vector2>();      // 캠프·랜드마크 (멀리 둔다)
        public float placeRadius = 18f;
        public List<Vector2> pickups = new List<Vector2>();     // 보물·상자 (둔덕·벽이 가리지 않게)
        public float pickupRadius = 7f;
        public float otherTrapRadius = 10f;                     // 다른 함정과 겹쳐 연달아 터지지 않게
        public float pathHalfWidth = 1.5f;
    }

    /// <summary>
    /// 굴러오는 바위 자리를 path의 segments 구간에서 찾아 plans에 더한다. 못 찾으면 false (Console 경고).
    /// 모양: 줄(밟는 곳)에서 앞으로 3.5m 띠를 바위가 왼쪽 둔덕(6.4m)에서 오른쪽(3m)으로 가로지른다.
    /// </summary>
    public static bool TryAddRollingBoulder(List<Plan> plans, Vector2[] path, int[] segments, SiteRules rules)
    {
        for (int k = 0; k < segments.Length; k++)
        {
            for (int c = 0; c < CandidateTs.Length * 2; c++)
            {
                if (!Candidate(path, segments[k], c, out Vector2 root, out float yaw))
                {
                    continue;
                }
                if (RollingBoulderFits(root, yaw, rules, plans))
                {
                    plans.Add(new Plan(TrapKind.RollingBoulder, Ground3(root, rules), yaw));
                    Debug.Log("[넓은 지역 함정] " + rules.mapName + " 굴러오는 바위: 길 " + segments[k] + "구간 " + root);
                    return true;
                }
            }
        }
        Debug.LogWarning("[넓은 지역 함정] " + rules.mapName + " 굴러오는 바위를 둘 자리를 찾지 못했습니다 (길 구간 목록을 늘려 주세요)");
        return false;
    }

    /// <summary>
    /// 벽 창 자리를 찾아 plans에 더한다. 모양: 발판에서 앞 1.4~5.0m, 길 오른쪽 1.55~2.55m에 높이 2.3m 돌벽.
    /// 그래서 발판부터 앞 5.5m까지 길이 곧아야 하고, 벽 뒤 4m 안에 다른 길이 없어야 한다.
    /// </summary>
    public static bool TryAddSpearWall(List<Plan> plans, Vector2[] path, int[] segments, SiteRules rules)
    {
        for (int k = 0; k < segments.Length; k++)
        {
            for (int c = 0; c < CandidateTs.Length * 2; c++)
            {
                if (!Candidate(path, segments[k], c, out Vector2 root, out float yaw))
                {
                    continue;
                }
                if (SpearWallFits(root, yaw, rules, plans))
                {
                    plans.Add(new Plan(TrapKind.SpearWall, Ground3(root, rules), yaw));
                    Debug.Log("[넓은 지역 함정] " + rules.mapName + " 벽 창: 길 " + segments[k] + "구간 " + root);
                    return true;
                }
            }
        }
        Debug.LogWarning("[넓은 지역 함정] " + rules.mapName + " 벽 창을 둘 자리를 찾지 못했습니다 (길 구간 목록을 늘려 주세요)");
        return false;
    }

    // 구간 안에서 시험할 위치 (가운데부터)
    private static readonly float[] CandidateTs = { 0.5f, 0.35f, 0.65f };

    // 후보 c번: 앞 절반은 걷는 방향 그대로, 뒤 절반은 반대로 돌린 것 (둔덕·벽이 길 반대편으로 간다)
    private static bool Candidate(Vector2[] path, int segment, int c, out Vector2 root, out float yaw)
    {
        root = Vector2.zero;
        yaw = 0f;
        if (segment < 0 || segment >= path.Length - 1)
        {
            return false;
        }
        Vector2 a = path[segment], b = path[segment + 1];
        root = Vector2.Lerp(a, b, CandidateTs[c % CandidateTs.Length]);
        yaw = YawToward(a, b) + (c >= CandidateTs.Length ? 180f : 0f);
        return true;
    }

    private static bool RollingBoulderFits(Vector2 root, float yaw, SiteRules rules, List<Plan> plans)
    {
        Vector2 mound = Local(root, yaw, -6.4f, ExtraTrapShapes.RollZ);
        Vector2 end = Local(root, yaw, 4.5f, ExtraTrapShapes.RollZ);
        Vector2 crossing = Local(root, yaw, 0f, ExtraTrapShapes.RollZ);
        // 줄과 바위가 가로지르는 곳이 모두 같은 길 위 (굽은 곳이면 바위가 길을 비껴간다)
        if (rules.distanceFromPaths(root.x, root.y) > 0.5f || rules.distanceFromPaths(crossing.x, crossing.y) > 0.6f)
        {
            return false;
        }
        // 둔덕(반지름 약 3m)이 어느 길에도 걸치지 않게, 바위가 멈추는 자리 너머에 다른 길이 없게
        if (rules.distanceFromPaths(mound.x, mound.y) < 5f || rules.distanceFromPaths(end.x, end.y) < 2.5f)
        {
            return false;
        }
        if (!FarFromEverything(rules, plans, root, mound, end))
        {
            return false;
        }
        // 둔덕 땅은 길과 같거나 조금 높게 (바위가 언덕을 거꾸로 오르지 않게)
        float rootHeight = rules.height(root.x, root.y);
        float rise = rules.height(mound.x, mound.y) - rootHeight;
        if (rise < -0.3f || rise > 3f)
        {
            return false;
        }
        // 굴러갈 띠: 0.6m마다 0.25m 넘게 오르막이면 안 되고, 길 가운데 말고는 길 밖이어야 한다
        float previous = float.MaxValue;
        for (float x = -5.4f; x <= 3.001f; x += 0.6f)
        {
            Vector2 p = Local(root, yaw, x, ExtraTrapShapes.RollZ);
            float h = rules.height(p.x, p.y);
            if (h > previous + 0.25f)
            {
                return false;
            }
            if (Mathf.Abs(x) > 2.6f && rules.distanceFromPaths(p.x, p.y) < rules.pathHalfWidth + 0.3f)
            {
                return false;
            }
            previous = h;
        }
        return true;
    }

    private static bool SpearWallFits(Vector2 root, float yaw, SiteRules rules, List<Plan> plans)
    {
        // 발판부터 앞 5.5m까지 길이 곧다 (창이 길 가운데를 지나야 한다)
        for (float f = 0f; f <= 5.51f; f += 1.1f)
        {
            Vector2 p = Local(root, yaw, 0f, f);
            if (rules.distanceFromPaths(p.x, p.y) > 0.4f)
            {
                return false;
            }
        }
        // 돌벽 밑 9곳: 길 밖, 막힌 곳 아님, 땅 높이 차 0.8m 아래 (벽 밑이 뜨거나 너무 묻히지 않게)
        float lowest = float.MaxValue, highest = float.MinValue;
        for (int xi = 0; xi < 3; xi++)
        {
            for (int zi = 0; zi < 3; zi++)
            {
                Vector2 p = Local(root, yaw, 1.55f + xi * 0.5f, 1.4f + zi * 1.8f);
                if (rules.distanceFromPaths(p.x, p.y) < rules.pathHalfWidth || rules.blocked(p))
                {
                    return false;
                }
                float h = rules.height(p.x, p.y);
                lowest = Mathf.Min(lowest, h);
                highest = Mathf.Max(highest, h);
            }
        }
        if (highest - lowest > 0.8f)
        {
            return false;
        }
        // 벽 뒤 4m 안에 다른 길이 없다 (다른 길에서 보면 길 한가운데 벽이 된다)
        Vector2 behind = Local(root, yaw, 6.6f, ExtraTrapShapes.SpearZ);
        if (rules.distanceFromPaths(behind.x, behind.y) < 4f)
        {
            return false;
        }
        Vector2 wall = Local(root, yaw, 2.05f, ExtraTrapShapes.SpearZ);
        return FarFromEverything(rules, plans, root, wall, wall);
    }

    private static bool FarFromEverything(SiteRules rules, List<Plan> plans, Vector2 a, Vector2 b, Vector2 c)
    {
        Vector2[] points = { a, b, c };
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 p = points[i];
            if (rules.blocked(p) || Nearest(rules.places, p) < rules.placeRadius || Nearest(rules.pickups, p) < rules.pickupRadius)
            {
                return false;
            }
            for (int t = 0; t < plans.Count; t++)
            {
                if (Vector2.Distance(p, new Vector2(plans[t].position.x, plans[t].position.z)) < rules.otherTrapRadius)
                {
                    return false;
                }
            }
        }
        return true;
    }

    private static float Nearest(List<Vector2> list, Vector2 p)
    {
        float best = float.MaxValue;
        for (int i = 0; i < list.Count; i++)
        {
            best = Mathf.Min(best, Vector2.Distance(list[i], p));
        }
        return best;
    }

    // 공식 높이로 세운 자리. 받침·판은 놓을 때 광선으로 실제 땅에 다시 맞춘다.
    private static Vector3 Ground3(Vector2 p, SiteRules rules)
    {
        return new Vector3(p.x, rules.height(p.x, p.y), p.y);
    }
}
