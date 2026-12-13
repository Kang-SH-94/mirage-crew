// =============================================================================
// OverlapCheck.cs  (에디터 전용)
// 역할: 맵을 다 만든 뒤, 배치한 단단한 물체(바위, 돌, 나무 줄기, 통나무, 상자, 구조물)끼리 서로 뚫고 들어간 곳과
//       함정이 바위·통나무 속에 묻힌 곳을 물리 검사로 찾는다.
//       한쪽이 장식(바위·돌·통나무·나무)이면 작은 쪽 장식을 뺀다. 둘 다 장식이 아니면(구조물끼리) Console(콘솔)에 경고한다.
//       떠 있는 장식(밑면과 그 아래 땅 사이가 5cm 넘음)은 땅에 내려 앉힌다.
//       마지막에 "겹침 n곳 정리, 남은 겹침 m곳"을 알린다. 남은 겹침이 0이어야 테스트로 넘긴다 (CLAUDE.md 11번).
// 붙이는 곳: 어디에도 붙이지 않는다. ExpeditionMapBuilder가 맵 만들기 끝에 부른다.
//
// 왜 필요한가 (테스트 지적: "통나무가 관통되어 보여"):
//   바위·나무·통나무·함정은 서로 다른 코드가 놓는다. 한 곳을 손으로 고쳐도 자리 숫자가 바뀌면 또 겹친다.
//   그래서 맵을 만들 때마다 전체를 자동으로 검사한다.
//
// 검사 대상: 트리거가 아닌 충돌체 중 땅·굴·벽처럼 큰 오목 메시(볼록이 아닌 MeshCollider)와 보이지 않는 벽(그림 없음)을 뺀 것.
//           함정은 트리거라서 따로, 함정 범위가 단단한 장식과 겹치는지 본다.
// 성능: 에디터에서 맵을 만들 때 한 번만 돈다. 게임 실행 중에는 쓰지 않는다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class OverlapCheck
{
    private const float AllowedDepth = 0.06f; // 이만큼 이하로 닿은 것은 "맞닿음"으로 본다 (돌을 쌓은 돌탑 등)
    private static readonly string[] DecorationWords = { "Rock", "Stone", "Boulder", "Rubble", "FallenLog", "Tree", "Pine" };
    private static readonly Collider[] buffer = new Collider[32];

    /// <summary>world 아래의 겹침을 찾아 정리한다. 정리하지 못하고 남은 겹침 수를 돌려준다.</summary>
    public static int Run(Transform world)
    {
        Physics.SyncTransforms();
        List<Collider> solids = new List<Collider>();
        foreach (Collider collider in world.GetComponentsInChildren<Collider>())
        {
            if (IsCheckedSolid(collider))
            {
                solids.Add(collider);
            }
        }
        // "검사 목록에 있나?"를 빨리 찾으려고 HashSet에도 넣는다 (List.Contains는 하나씩 다 훑어서 느리다)
        // 목록 순서 번호도 같이 기억한다: 같은 짝(a,b)과 (b,a)를 두 번 세지 않으려고 "앞 번호가 먼저 본다"로 정한다.
        // (예전엔 GetInstanceID로 순서를 정했는데 Unity 6.7에서 GetInstanceID가 막혀 컴파일 오류가 났다)
        Dictionary<Collider, int> solidIndex = new Dictionary<Collider, int>(solids.Count);
        for (int i = 0; i < solids.Count; i++)
        {
            solidIndex[solids[i]] = i;
        }

        int removed = 0;
        int remaining = 0;
        HashSet<GameObject> removedRoots = new HashSet<GameObject>();

        // 1) 단단한 물체끼리
        for (int i = 0; i < solids.Count; i++)
        {
            Collider a = solids[i];
            if (a == null || removedRoots.Contains(DecorationRoot(a)))
            {
                continue;
            }
            int count = Physics.OverlapBoxNonAlloc(a.bounds.center, a.bounds.extents, buffer, Quaternion.identity,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < count; k++)
            {
                Collider b = buffer[k];
                if (b == a || !IsCheckedSolid(b) || SameObject(a, b) || removedRoots.Contains(DecorationRoot(b)))
                {
                    continue;
                }
                if (solidIndex.TryGetValue(b, out int bIndex) && bIndex < i)
                {
                    continue; // 같은 짝을 두 번 세지 않게 (b 차례에 이미 봤다)
                }
                if (!Physics.ComputePenetration(a, a.transform.position, a.transform.rotation,
                        b, b.transform.position, b.transform.rotation, out _, out float depth) || depth <= AllowedDepth)
                {
                    continue;
                }
                GameObject victim = PickDecorationToRemove(a, b);
                if (victim != null)
                {
                    Debug.Log("[OverlapCheck] " + Describe(a) + " 와(과) " + Describe(b) + "이(가) " + depth.ToString("F2")
                        + "m 겹쳐서 장식 " + victim.name + "을(를) 뺐습니다.");
                    removedRoots.Add(victim);
                    removed++;
                    if (DecorationRoot(a) == victim)
                    {
                        break; // a가 빠졌으니 a의 나머지 짝은 볼 필요가 없다
                    }
                }
                else
                {
                    Debug.LogWarning("[OverlapCheck] 구조물끼리 겹칩니다 (" + depth.ToString("F2") + "m): "
                        + Describe(a) + " ↔ " + Describe(b) + ". 자리 숫자를 고쳐 주세요.");
                    remaining++;
                }
            }
        }

        // 2) 함정이 바위·통나무·나무 줄기 속에 묻힌 곳: 함정은 길에 있어야 하므로 장식 쪽을 뺀다
        foreach (Trap trap in world.GetComponentsInChildren<Trap>())
        {
            Collider trigger = trap.GetComponent<Collider>();
            if (trigger == null)
            {
                continue;
            }
            int count = Physics.OverlapBoxNonAlloc(trigger.bounds.center, trigger.bounds.extents * 0.8f, buffer, Quaternion.identity,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < count; k++)
            {
                Collider b = buffer[k];
                if (!IsCheckedSolid(b) || b.transform.IsChildOf(trap.transform))
                {
                    continue;
                }
                GameObject root = DecorationRoot(b);
                if (root != null && !removedRoots.Contains(root))
                {
                    Debug.Log("[OverlapCheck] 함정 " + trap.name + " 자리에 있던 장식 " + root.name + "을(를) 뺐습니다.");
                    removedRoots.Add(root);
                    removed++;
                }
            }
        }

        foreach (GameObject root in removedRoots)
        {
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }
        }
        Physics.SyncTransforms();

        // 3) 떠 있는 장식: 바위·통나무·나무 아래로 광선을 쏴서, 밑면과 그 아래 땅(또는 받치는 물체) 사이가 5cm 넘게 벌어졌으면
        //    그만큼 내려 앉힌다 (2cm는 묻는다). 테스트 지적 "허공에 떠 있는 물체"를 맵을 만들 때마다 자동으로 잡는다.
        int lowered = 0;
        HashSet<GameObject> checkedRoots = new HashSet<GameObject>();
        foreach (Collider collider in world.GetComponentsInChildren<Collider>())
        {
            if (!IsCheckedSolid(collider))
            {
                continue;
            }
            GameObject root = DecorationRoot(collider);
            if (root == null || !checkedRoots.Add(root))
            {
                continue;
            }
            float gap = MeasureGapBelow(root, collider.bounds);
            if (gap > FloatingGap)
            {
                root.transform.position += Vector3.down * (gap + 0.02f);
                lowered++;
            }
        }
        Physics.SyncTransforms();
        if (lowered > 0)
        {
            Debug.Log("[OverlapCheck] 떠 있던 장식 " + lowered + "개를 땅에 내려 앉혔습니다.");
        }

        if (remaining > 0)
        {
            Debug.LogWarning("[OverlapCheck] 겹침 " + removed + "곳은 장식을 빼서 정리했고, 구조물 겹침 " + remaining + "곳이 남았습니다. 위 경고를 보고 고쳐 주세요.");
        }
        else
        {
            Debug.Log("[OverlapCheck] 겹침 검사 끝: 장식 " + removed + "개를 빼서 정리, 남은 겹침 0곳.");
        }
        return remaining;
    }

    private const float FloatingGap = 0.05f; // 밑면과 땅 사이가 이보다 벌어지면 "떠 있다"

    // 물체 밑면 가운데에서 아래로 광선을 쏴, 자기 자신이 아닌 첫 단단한 면까지의 거리. 아무것도 없으면 0 (낭떠러지 위 등은 손대지 않는다)
    private static float MeasureGapBelow(GameObject root, Bounds bounds)
    {
        Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + 0.02f, bounds.center.z);
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider.transform.IsChildOf(root.transform))
            {
                continue; // 자기 몸
            }
            nearest = Mathf.Min(nearest, hits[i].distance);
        }
        return nearest == float.MaxValue ? 0f : nearest - 0.02f;
    }

    // 검사할 단단한 물체인지: 트리거·캐릭터·땅(볼록 아닌 메시)·보이지 않는 벽은 뺀다
    internal static bool IsCheckedSolid(Collider collider)
    {
        if (collider == null || collider.isTrigger || collider is CharacterController)
        {
            return false;
        }
        if (collider is MeshCollider mesh && !mesh.convex)
        {
            return false; // 지형, 굴, 캠프 바닥처럼 크고 오목한 메시: 물건이 그 위에 놓이는 바탕이다
        }
        // 그림이 없는 충돌체(보이지 않는 벽, 큰 막이 상자)는 보이는 관통을 만들지 않는다
        return collider.GetComponentInParent<Renderer>() != null || collider.GetComponentInChildren<Renderer>() != null;
    }

    private static bool SameObject(Collider a, Collider b)
    {
        return a.transform.IsChildOf(b.transform) || b.transform.IsChildOf(a.transform) || a.transform.parent == b.transform.parent && IsStackPart(a);
    }

    // 돌탑·받침돌처럼 일부러 맞닿게 쌓은 돌 무리는 같은 부모 아래 돌끼리 겹쳐도 괜찮다
    private static bool IsStackPart(Collider collider)
    {
        string name = collider.name;
        return name.Contains("Cairn") || name.Contains("PostStone") || name.Contains("PoleStone") || name.Contains("Collapsed")
            || name.Contains("Shoulder") // 굴 언덕 양옆 바위 어깨: 일부러 서로 기대 한 덩어리로 보이게 쌓았다
            || name.Contains("ArchPillar") || name.Contains("ArchBeam") // 바위 아치: 층층이 쌓은 기둥과 그 위 들보 (넓은 협곡)
            || name.Contains("SpireLayer") || name.Contains("SpireRubble") // 바위 첨탑의 지층과 발치에 무너진 돌
            || name.Contains("RuinPart"); // 넓은 유적의 기둥(받침·몸통·머리), 아치, 오벨리스크처럼 맞닿게 쌓은 돌 구조물
    }

    // 장식이면 뺄 오브젝트(나무는 나무 전체, 바위는 바위 하나)를, 아니면 null
    internal static GameObject DecorationRoot(Collider collider)
    {
        // 보물(원석이 박힌 바위), 상자, 함정의 일부는 장식이 아니다. 빼면 보물·함정이 망가진다.
        if (collider.GetComponentInParent<Interactable>() != null || collider.GetComponentInParent<Trap>() != null)
        {
            return null;
        }
        // 굴 무너짐 돌(TunnelCollapseEvent가 떨어뜨리는 돌)도 장식이 아니다. 빼면 무너짐 이벤트의 돌 칸이 비어 오류가 난다
        // (테스트 지적: "The variable rocks of TunnelCollapseEvent has not been assigned")
        if (collider.name.Contains("Collapsed"))
        {
            return null;
        }
        // 함정 받침(굴러오는 바위 둔덕, 벽 창 돌벽)도 장식이 아니다. 이름에 Boulder·Stone이 들어가도 지우면 함정이 망가진다
        for (Transform up = collider.transform; up != null; up = up.parent)
        {
            if (up.name == WideTrapMix.SupportGroupName)
            {
                return null;
            }
        }
        // 물리로 내려앉히는 소품 묶음(오크통 = 통 + 쇠테 + 괴임돌 + 때 자국)은 묶음째 뺀다. 통만 빼면 쇠테가 허공에 남는다.
        for (Transform up = collider.transform; up != null; up = up.parent)
        {
            if (up.name.StartsWith(PropPhysicsSettle.Prefix))
            {
                return up.gameObject;
            }
        }
        Transform t = collider.transform;
        for (int depth = 0; t != null && depth < 3; depth++, t = t.parent)
        {
            for (int i = 0; i < DecorationWords.Length; i++)
            {
                // 자식이 많은 묶음("Rocks", "Trees" 같은 그룹)은 통째로 빼면 안 되므로 장식 하나로 보지 않는다
                if (t.name.Contains(DecorationWords[i]) && !t.name.Contains("Trap") && !t.name.Contains("Region") && t.childCount <= 6)
                {
                    return t.gameObject;
                }
            }
        }
        return null;
    }

    // 둘 다 장식이면 작은 쪽, 하나만 장식이면 그쪽, 둘 다 아니면 null
    private static GameObject PickDecorationToRemove(Collider a, Collider b)
    {
        GameObject rootA = DecorationRoot(a);
        GameObject rootB = DecorationRoot(b);
        if (rootA != null && rootB != null)
        {
            return a.bounds.size.sqrMagnitude < b.bounds.size.sqrMagnitude ? rootA : rootB;
        }
        return rootA != null ? rootA : rootB;
    }

    private static string Describe(Collider collider)
    {
        Transform parent = collider.transform.parent;
        return (parent != null ? parent.name + "/" : "") + collider.name + " " + collider.bounds.center.ToString("F1");
    }
}
