// =============================================================================
// PropPhysicsSettle.cs  (에디터 전용)
// 역할: 맵을 만들 때, 손으로 높이를 정해 놓은 소품(오크통, 나무 상자 등)을 물리로 한 번 떨어뜨려
//       바닥·벽·서로에게 자연스럽게 기대어 멈추게 한 뒤 그 자리에 고정한다. 게임 중에는 움직이지 않는다.
// 붙이는 곳: 어디에도 붙이지 않는다. 맵 빌더가 겹침 검사(OverlapCheck) 바로 앞에 Run(world)을 부른다.
//   함정 판처럼 굴리면 안 되는 물체는 SnapDownToFloor(root)로 위아래만 옮겨 실제 바닥에 맞춘다.
//
// 왜 만들었나 (2026-12-13 테스트: "오크통이 서로 관통되어 속이 보여", "공중에 뜨는 게 조절하기 힘들어 보이네.
//   상호작용이 안 되는 오브젝트는 처음에 중력을 적용시켜서, 움직일 수는 없지만 지나가다 봤을 때 자연스럽게"):
//   설계도 높이로 하나씩 놓으면 비탈·울퉁불퉁한 바닥·옆 물건과 어긋나 뜨거나 파묻히거나 서로 뚫고 들어간다.
//   실제로 떨어뜨려 보면 바닥에 닿고, 겹친 것은 서로 밀어내고, 기울어진 바닥에서는 기대어 멈춘다.
//
// 쓰는 법: 소품을 "SettleProp_" 로 시작하는 이름의 묶음 하나에 넣는다 (CreateGroup). 묶음 안 충돌체가 몸이 된다.
//   묶음 안 "ContactGrime"(바닥 때 자국)은 내려앉은 뒤 바로 아래 바닥에 다시 깐다.
// 성능: 맵을 만들 때 한 번만 돈다 (최대 8초 분량 계산). 게임에는 Rigidbody가 남지 않는다 = 실행 비용 0.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class PropPhysicsSettle
{
    public const string Prefix = "SettleProp_";
    private const float StepSeconds = 0.02f;
    private const int MaxSteps = 400;           // 8초. 보통 1~2초 안에 다 멈춘다
    private const int MinSteps = 30;            // 처음 0.6초는 무조건 돈다 (막 놓인 물체는 잠든 것처럼 보일 수 있다)
    private const float MaxDrop = 2.5f;         // 이보다 많이 떨어지면 바닥을 뚫었거나 낭떠러지로 굴렀다 → 원래 자리로 되돌린다
    private const float MaxSlide = 2.0f;        // 옆으로 이보다 많이 미끄러져도 되돌린다 (길·보호 구역으로 굴러가지 않게)
    private const float Density = 250f;         // 질량 = 부피 x 이 값 (무거운 것이 가벼운 것을 밀어낸다)

    /// <summary>
    /// 소품 묶음을 만든다. 이 안에 모양·충돌체를 넣으면 맵을 다 만든 뒤 물리로 내려앉는다.
    /// position·rotation은 대략의 놓을 자리 (조금 떠 있거나 겹쳐도 내려앉으며 바로잡힌다).
    /// </summary>
    public static Transform CreateGroup(string kind, Transform parent, Vector3 position, Quaternion rotation)
    {
        Transform group = new GameObject(Prefix + kind).transform;
        group.SetParent(parent, true);
        group.SetPositionAndRotation(position, rotation);
        return group;
    }

    /// <summary>world 아래 모든 소품 묶음을 떨어뜨려 멈춘 자리에 고정한다. 내려앉힌 묶음 수를 돌려준다.</summary>
    public static int Run(Transform world, string label = "")
    {
        List<Transform> groups = new List<Transform>();
        foreach (Transform t in world.GetComponentsInChildren<Transform>(false))
        {
            if (t.name.StartsWith(Prefix) && t.GetComponentInChildren<Collider>() != null)
            {
                groups.Add(t);
            }
        }
        if (groups.Count == 0)
        {
            return 0;
        }

        SimulationMode oldMode = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script; // 에디터에서 우리가 정한 걸음으로만 물리를 돌린다
        Vector3[] startPositions = new Vector3[groups.Count];
        Quaternion[] startRotations = new Quaternion[groups.Count];
        Rigidbody[] bodies = new Rigidbody[groups.Count];
        int restored = 0;
        float totalMove = 0f;
        try
        {
            for (int i = 0; i < groups.Count; i++)
            {
                Transform group = groups[i];
                startPositions[i] = group.position;
                startRotations[i] = group.rotation;
                Rigidbody body = group.gameObject.AddComponent<Rigidbody>();
                Bounds bounds = ColliderBounds(group);
                body.mass = Mathf.Max(1f, bounds.size.x * bounds.size.y * bounds.size.z * Density);
                body.linearDamping = 0.3f;
                body.angularDamping = 3f;              // 둥근 통이 멀리 굴러가지 않게 (괴임돌이 받친 것처럼)
                body.maxDepenetrationVelocity = 1f;    // 처음부터 겹쳐 있던 물건이 튕겨 날아가지 않고 천천히 벌어지게
                body.collisionDetectionMode = CollisionDetectionMode.Continuous; // 얇은 바닥을 뚫고 빠지지 않게
                bodies[i] = body;
            }
            Physics.SyncTransforms();
            for (int step = 0; step < MaxSteps; step++)
            {
                Physics.Simulate(StepSeconds);
                if (step >= MinSteps && AllSleeping(bodies))
                {
                    break;
                }
            }
            for (int i = 0; i < groups.Count; i++)
            {
                Transform group = groups[i];
                Vector3 move = group.position - startPositions[i];
                Vector3 slide = new Vector3(move.x, 0f, move.z);
                if (-move.y > MaxDrop || slide.magnitude > MaxSlide || float.IsNaN(move.x))
                {
                    // 바닥을 뚫었거나 멀리 굴렀다: 원래 자리로 되돌리고 알린다 (자리를 고쳐야 할 곳)
                    group.SetPositionAndRotation(startPositions[i], startRotations[i]);
                    restored++;
                    Debug.LogWarning("[소품 내려앉히기] 너무 멀리 움직여 되돌림: " + PathOf(group) + " (" + move.ToString("F2") + ")");
                }
                else
                {
                    totalMove += move.magnitude;
                }
            }
        }
        finally
        {
            for (int i = 0; i < bodies.Length; i++)
            {
                if (bodies[i] != null)
                {
                    Object.DestroyImmediate(bodies[i]); // 게임에는 물리 몸을 남기지 않는다 (움직이지 않는 장식)
                }
            }
            Physics.simulationMode = oldMode;
            Physics.SyncTransforms();
        }

        for (int i = 0; i < groups.Count; i++)
        {
            LayGrimeOnFloor(groups[i]);
        }
        Debug.Log("[소품 내려앉히기] " + label + " " + groups.Count + "개, 평균 이동 "
            + (totalMove / Mathf.Max(1, groups.Count - restored)).ToString("F2") + "m, 되돌림 " + restored + "개");
        return groups.Count - restored;
    }

    /// <summary>
    /// 물리로 굴리면 안 되는 물체(함정 판, 스크립트가 움직이는 장치)를 회전은 그대로 둔 채 위아래로만 옮겨
    /// 모양의 가장 낮은 면을 바로 아래 실제 바닥에 맞춘다. sink만큼 바닥 속으로 더 묻는다 (함정 판 가장자리가 들리지 않게).
    /// 바닥은 모양 밑면의 다섯 점(가운데 + 네 귀퉁이 안쪽)에서 광선으로 찾고, 그중 가장 높은 바닥에 맞춘다
    /// (가장 낮은 바닥에 맞추면 높은 쪽이 바닥을 뚫는다). 바닥을 못 찾으면 옮기지 않고 false.
    /// </summary>
    public static bool SnapDownToFloor(Transform root, float sink = 0f, float searchUp = 0.6f, float searchDown = 3f)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return false;
        }
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }
        Collider[] own = root.GetComponentsInChildren<Collider>();
        float bestFloor = float.MinValue;
        for (int i = 0; i < 5; i++)
        {
            // 0 = 가운데, 1~4 = 귀퉁이에서 30% 안쪽 (가장자리 바로 밑은 옆 벽에 걸릴 수 있다)
            float fx = i == 0 ? 0f : (i % 2 == 0 ? 0.7f : -0.7f);
            float fz = i == 0 ? 0f : (i < 3 ? 0.7f : -0.7f);
            Vector3 from = new Vector3(bounds.center.x + bounds.extents.x * fx, bounds.min.y + searchUp, bounds.center.z + bounds.extents.z * fz);
            if (FloorBelow(from, searchUp + searchDown, own, out float floorY) && floorY > bestFloor)
            {
                bestFloor = floorY;
            }
        }
        if (bestFloor == float.MinValue)
        {
            return false;
        }
        root.position += Vector3.up * (bestFloor - sink - bounds.min.y);
        Physics.SyncTransforms();
        return true;
    }

    // from에서 아래로 쏴서 자기 충돌체가 아닌 가장 가까운 면의 높이
    private static bool FloorBelow(Vector3 from, float distance, Collider[] own, out float floorY)
    {
        RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        floorY = 0f;
        for (int h = 0; h < hits.Length; h++)
        {
            if (System.Array.IndexOf(own, hits[h].collider) >= 0 || hits[h].distance >= best)
            {
                continue;
            }
            best = hits[h].distance;
            floorY = hits[h].point.y;
        }
        return best < float.MaxValue;
    }

    private static bool AllSleeping(Rigidbody[] bodies)
    {
        for (int i = 0; i < bodies.Length; i++)
        {
            if (bodies[i] != null && !bodies[i].IsSleeping())
            {
                return false;
            }
        }
        return true;
    }

    private static Bounds ColliderBounds(Transform group)
    {
        Collider[] colliders = group.GetComponentsInChildren<Collider>();
        Bounds bounds = colliders[0].bounds;
        for (int i = 1; i < colliders.Length; i++)
        {
            bounds.Encapsulate(colliders[i].bounds);
        }
        return bounds;
    }

    // 때 자국은 물건과 같이 움직였다가 기울었을 수 있다: 물건 바로 아래 바닥에 수평으로 다시 깐다
    private static void LayGrimeOnFloor(Transform group)
    {
        Collider[] own = group.GetComponentsInChildren<Collider>();
        Bounds bounds = ColliderBounds(group);
        foreach (Transform child in group.GetComponentsInChildren<Transform>())
        {
            if (!child.name.StartsWith("ContactGrime"))
            {
                continue;
            }
            Vector3 from = new Vector3(bounds.center.x, bounds.min.y + 0.3f, bounds.center.z);
            RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 floor = Vector3.zero;
            for (int h = 0; h < hits.Length; h++)
            {
                if (System.Array.IndexOf(own, hits[h].collider) >= 0 || hits[h].distance >= best)
                {
                    continue;
                }
                best = hits[h].distance;
                floor = hits[h].point;
            }
            if (best < float.MaxValue)
            {
                child.SetPositionAndRotation(floor + Vector3.up * 0.006f, Quaternion.Euler(0f, child.eulerAngles.y, 0f));
            }
        }
    }

    private static string PathOf(Transform t)
    {
        return t.parent != null ? PathOf(t.parent) + "/" + t.name : t.name;
    }
}
