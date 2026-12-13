// =============================================================================
// FloatingObjectCheck.cs  (에디터 전용)
// 역할: 맵을 다 만든 뒤, 보이는 모든 물체(구조물·소품·함정·보물·입구 바위)가 공중에 떠 있지 않은지 검사하고,
//       떠 있는 소품은 그 자리 땅까지 내려 앉힌다. Console(콘솔)에 "[떠 있는 물체 점검] ... 남은 떠 있는 물체 0곳"을 찍는다.
// 붙이는 곳: 어디에도 붙이지 않는다. 맵을 만드는 빌더(원정 맵, 넓은 지역 맵)가 맨 마지막에 Run(world)을 부른다.
//
// 왜 따로 만들었나 (테스트 지적: "공중에 떠 있는 이상한 오브젝트가 몰입감을 떨어뜨려"):
//   - OverlapCheck는 "장식 묶음" 안의 물체만, RegionSanityCheck는 동굴·던전·유적만, 그것도 "무언가에 닿았나"만 봤다.
//     비탈에서 한쪽 밑동이 들린 석순, 계단 위 소품, 충돌체가 없는 장식(충돌체가 없으면 광선이 못 맞힌다)은 빠졌다.
//   - 이 검사는 검사하는 동안만 모든 보이는 메시에 임시 충돌체를 붙여서, 장식끼리 받치는 것(등불 유리 ↔ 등불 틀)도
//     "받침"으로 센다. 그래서 여러 조각으로 된 소품도 조각마다 정확히 검사된다.
//
// 판정: 메시마다 가장 아래 8cm 안의 점(밑동)들을 골라 바로 밑의 땅·물체를 잰다.
//   - 밑동 점 하나라도 아래 물체에 닿아 있으면(4cm 안, 또는 땅 속에 묻힘) 받쳐져 있다.
//   - 아니면 메시의 아무 점이라도 다른 물체에 붙어 있는지(벽 횃불, 천장 종유석, 매단 등불) 본다. 붙어 있으면 괜찮다.
//   - 둘 다 아니면 "떠 있음". 소품(게임 스크립트가 없는 것)은 그 소품 전체를 가장 가까운 땅까지 내린다.
// 성능: 맵을 만들 때 한 번만 돈다 (게임 중에는 돌지 않는다). 임시 충돌체는 검사가 끝나면 모두 지운다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class FloatingObjectCheck
{
    private const float BottomBand = 0.08f;      // 밑동으로 보는 높이 (메시 가장 낮은 점에서 위로 8cm)
    private const float TouchTolerance = 0.04f;  // 이 거리 안이면 닿은 것으로 본다
    private const float AttachRadius = 0.06f;    // 옆·위로 붙어 있는지 볼 때 점 둘레 반지름
    private const float MaxAutoDrop = 3f;        // 이보다 높이 떠 있으면 자동으로 내리지 않고 알리기만 한다
    private const float MaxPropSize = 8f;        // 이보다 큰 묶음은 "소품 하나"가 아니라 지역 전체 묶음으로 본다
    private const int MaxBottomSamples = 10;
    private const int MaxAttachSamples = 40;

    // 원래 공중에 있는 것 (먼 배경, 하늘, 빛줄기, 물 등): 자기나 부모 이름에 이 글자가 있으면 건너뛴다
    private static readonly string[] SkipWords = { "DistantLand", "Sky", "Cloud", "Water", "LightShaft", "Fog", "Haze" };
    // 자기 이름에 이 글자가 있으면 건너뛴다 (지형 자체, 불꽃·빛 효과)
    private static readonly string[] SkipOwnWords = { "Terrain", "Flame", "Glow", "Spark", "Leaves", "Needles" };
    // 나무 잎 덩어리(Leaves, Needles)는 일부러 땅에서 높이 달려 있다. 예전에는 이것을 "떠 있는 소품"으로 보고 땅까지 내려서
    // 줄기 옆 낮은 곳에 곰팡이처럼 붙어 떠 있었다 (테스트 지적: "풀이 곰팡이처럼 나무에 붙어서 떠있어").
    // 대신 FoliageSupportCheck가 "잎이 가지·줄기에 이어져 있는지"를 따로 검사한다.

    private static readonly HashSet<Collider> temporaryColliders = new HashSet<Collider>(); // 찾기가 빠른 묶음

    /// <summary>world 아래 모든 보이는 물체를 검사하고, 떠 있는 소품은 내려 앉힌다. 남은 떠 있는 물체 수를 돌려준다.</summary>
    public static int Run(Transform world, string label = "")
    {
        AddTemporaryColliders(world);
        // 0) 줍는 물건(보물 등 GravityDrop이 붙은 것)은 게임 스크립트가 있어도 맵을 만들 때 미리 땅에 내려앉힌다.
        //    예전에는 "스크립트가 있는 물건은 옮기지 않고 알리기만" 해서, 협곡 가장자리 위 허공에 뜬 돈주머니 보물이
        //    그대로 남았다 (2026-12-13 테스트). 임시 충돌체를 붙인 뒤에 해서, 충돌체 없는 제단·판 위에 놓인 보물도 그 위에 앉는다.
        int settledLoot = 0;
        int fixedCount = 0;
        List<string> unfixed = new List<string>();
        try
        {
            settledLoot = SettleLooseItems(world);
            Physics.SyncTransforms();
            MeshRenderer[] renderers = world.GetComponentsInChildren<MeshRenderer>(false);
            HashSet<Transform> moved = new HashSet<Transform>();
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer renderer = renderers[i];
                if (ShouldSkip(renderer) || !IsFloating(renderer, out float gap))
                {
                    continue;
                }
                Transform prop = FindPropRoot(renderer.transform, renderer.bounds.min.y);
                if (gap <= MaxAutoDrop && prop != null && !moved.Contains(prop) && IsPlainDecoration(prop))
                {
                    prop.position += Vector3.down * gap;
                    moved.Add(prop);
                    Physics.SyncTransforms();
                    fixedCount++;
                    continue;
                }
                if (!moved.Contains(prop))
                {
                    unfixed.Add(PathOf(renderer.transform) + " (" + gap.ToString("F2") + "m)");
                }
            }
            // 내린 뒤 다시 센다 (내린 물체가 다른 물체를 받치던 경우까지 확인)
            unfixed.Clear();
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && !ShouldSkip(renderers[i]) && IsFloating(renderers[i], out float gap))
                {
                    unfixed.Add(PathOf(renderers[i].transform) + " (" + gap.ToString("F2") + "m)");
                }
            }
        }
        finally
        {
            RemoveTemporaryColliders();
        }

        string message = "[떠 있는 물체 점검] " + label + " 자동으로 내려 앉힘 " + fixedCount + "곳, 줍는 물건 땅에 앉힘 " + settledLoot + "개, 남은 떠 있는 물체 " + unfixed.Count + "곳";
        if (unfixed.Count == 0)
        {
            Debug.Log(message);
        }
        else
        {
            int shown = Mathf.Min(unfixed.Count, 30);
            Debug.LogWarning(message + " — 위치를 고쳐 주세요:\n" + string.Join("\n", unfixed.GetRange(0, shown)));
        }
        return unfixed.Count;
    }

    // 맵에 놓인 줍는 물건(시작할 때 내려앉는 GravityDrop)을 지금 땅에 앉힌다. 이 검사를 거치지 않은 맵(지역 시험 맵 등)의
    // 보물은 게임이 시작할 때 스스로 내려앉는다. 땅을 못 찾은 물건(맵 밖 허공)은 알린다.
    private static int SettleLooseItems(Transform world)
    {
        Physics.SyncTransforms();
        GravityDrop[] items = world.GetComponentsInChildren<GravityDrop>(false);
        int settled = 0;
        for (int i = 0; i < items.Length; i++)
        {
            if (!items[i].SettlesOnStart)
            {
                continue;
            }
            Vector3 before = items[i].transform.position;
            if (!items[i].SettleNow())
            {
                Debug.LogWarning("[떠 있는 물체 점검] 아래에 땅이 없는 줍는 물건: " + PathOf(items[i].transform));
                continue;
            }
            // 여기서 앉힌 자리가 정답이다 (보이는 모든 메시를 받침으로 셌다). 게임에서는 충돌체가 있는 땅만 보여서
            // 충돌체 없는 판 위의 보물이 판을 뚫고 내려갈 수 있으니, 시작할 때 다시 내려앉지 않게 끈다.
            UnityEditor.SerializedObject settings = new UnityEditor.SerializedObject(items[i]);
            settings.FindProperty("settleOnStart").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();
            if ((items[i].transform.position - before).sqrMagnitude > 0.0004f)
            {
                settled++; // 2cm 넘게 옮긴 것만 센다
            }
            Physics.SyncTransforms();
        }
        return settled;
    }

    // ---------------------------------------------------------------- 판정

    // 밑동이 아무것에도 닿지 않고, 다른 물체에 붙어 있지도 않으면 떠 있다. gap = 밑동과 아래 물체 사이 가장 짧은 거리.
    private static bool IsFloating(MeshRenderer renderer, out float gap)
    {
        gap = 0f;
        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        Mesh mesh = filter != null ? filter.sharedMesh : null;
        if (mesh == null || !mesh.isReadable)
        {
            return false;
        }
        Vector3[] vertices = mesh.vertices;
        if (vertices.Length == 0)
        {
            return false;
        }
        Matrix4x4 toWorld = renderer.transform.localToWorldMatrix;
        float lowest = float.MaxValue;
        for (int i = 0; i < vertices.Length; i++)
        {
            lowest = Mathf.Min(lowest, toWorld.MultiplyPoint3x4(vertices[i]).y);
        }

        Collider[] own = renderer.GetComponents<Collider>();
        float nearestGap = float.MaxValue;
        int step = Mathf.Max(1, vertices.Length / 400); // 점이 많은 메시는 골고루 건너뛰며 본다
        int samples = 0;
        for (int i = 0; i < vertices.Length && samples < MaxBottomSamples * 4; i += step)
        {
            Vector3 p = toWorld.MultiplyPoint3x4(vertices[i]);
            if (p.y > lowest + BottomBand)
            {
                continue;
            }
            samples++;
            float below = DistanceBelow(p, own);
            if (below <= TouchTolerance)
            {
                return false; // 밑동 한 점이라도 닿아 있으면 받쳐져 있다
            }
            nearestGap = Mathf.Min(nearestGap, below);
        }
        if (IsAttached(vertices, toWorld, own, lowest))
        {
            return false; // 벽·천장·다른 물체에 붙은 것 (횃불, 종유석, 매단 등불)
        }
        gap = nearestGap == float.MaxValue ? MaxAutoDrop + 1f : nearestGap;
        return true;
    }

    // 점 바로 아래 물체까지 거리. 점이 땅 속에 묻혀 있으면 0. 아래에 아무것도 없으면 아주 큰 값.
    private static float DistanceBelow(Vector3 point, Collider[] own)
    {
        // 위 30cm에서 쏜다: 점이 땅 속에 살짝 묻혀 있어도 땅 윗면을 맞힌다 (메시 충돌체는 안쪽에서 쏘면 안 맞는다)
        RaycastHit[] hits = Physics.RaycastAll(point + Vector3.up * 0.3f, Vector3.down, 0.3f + MaxAutoDrop + 1f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        // 점이 땅 속에 묻혀 있나: 바로 위 1m 안에 위를 보는 면(땅·바닥 윗면)이 있으면 묻힌 것 (천장은 아래를 봐서 빠진다)
        RaycastHit[] above = Physics.RaycastAll(point + Vector3.up * 1f, Vector3.down, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < above.Length; i++)
        {
            // 진짜 땅·바닥(원래 충돌체)만 센다: 통째로 뜬 소품의 윗조각 면을 "땅"으로 착각하지 않게
            if (!IsOwn(above[i].collider, own) && above[i].normal.y > 0.3f && !temporaryColliders.Contains(above[i].collider))
            {
                return 0f;
            }
        }
        float best = float.MaxValue;
        for (int i = 0; i < hits.Length; i++)
        {
            if (IsOwn(hits[i].collider, own))
            {
                continue;
            }
            float distance = point.y - hits[i].point.y; // 음수 = 점이 그 면보다 아래 (묻힘)
            if (distance < -0.3f)
            {
                continue;
            }
            best = Mathf.Min(best, Mathf.Max(0f, distance));
        }
        return best;
    }

    // 붙어 있음: 진짜 충돌체(벽, 천장, 지형, 기둥)에 닿았거나, 검사용 임시 충돌체 중 "이 조각보다 아래까지 내려간 물체"에 닿았다.
    // 임시 충돌체는 조건을 두는 까닭: 통째로 떠 있는 소품(등불 기둥 등)의 조각끼리 서로 붙어 있다고 통과시키지 않으려고.
    // 더 아래까지 내려간 물체에 붙은 것만 "매달림·기댐"(깃대의 천, 기둥에 매단 등불)으로 본다.
    private static bool IsAttached(Vector3[] vertices, Matrix4x4 toWorld, Collider[] own, float lowest)
    {
        int step = Mathf.Max(1, vertices.Length / MaxAttachSamples);
        Collider[] buffer = new Collider[8];
        for (int i = 0; i < vertices.Length; i += step)
        {
            Vector3 p = toWorld.MultiplyPoint3x4(vertices[i]);
            int count = Physics.OverlapSphereNonAlloc(p, AttachRadius, buffer, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < count; k++)
            {
                if (IsOwn(buffer[k], own))
                {
                    continue;
                }
                if (!temporaryColliders.Contains(buffer[k]) || buffer[k].bounds.min.y < lowest - 0.02f)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static bool IsOwn(Collider collider, Collider[] own)
    {
        for (int i = 0; i < own.Length; i++)
        {
            if (own[i] == collider)
            {
                return true;
            }
        }
        return false;
    }

    // ---------------------------------------------------------------- 고치기

    // 떠 있는 조각이 속한 "소품 하나"의 맨 위 묶음: 부모로 올라가며 묶음 전체의 바닥이 이 조각 바닥과 같고(2cm 안)
    // 크기가 소품만 한(8m 아래) 동안 올라간다. 이렇게 해야 등불 기둥처럼 여러 조각인 소품이 통째로 내려간다.
    private static Transform FindPropRoot(Transform part, float partBottom)
    {
        Transform current = part;
        while (current.parent != null)
        {
            Transform parent = current.parent;
            if (!TryGetBounds(parent, out Bounds bounds) || bounds.size.x > MaxPropSize || bounds.size.z > MaxPropSize
                || Mathf.Abs(bounds.min.y - partBottom) > 0.02f)
            {
                break;
            }
            current = parent;
        }
        return current;
    }

    private static bool TryGetBounds(Transform root, out Bounds bounds)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(false);
        bounds = new Bounds();
        if (renderers.Length == 0)
        {
            return false;
        }
        bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }
        return true;
    }

    // 게임 스크립트(함정, 보물, 문, 상호작용)가 붙은 것은 자동으로 옮기지 않는다: 자리가 게임 규칙(보호 구역, 네트워크 번호)과
    // 이어져 있어서다. 그런 것은 Console에 이름을 남겨 빌더 코드에서 고친다.
    private static bool IsPlainDecoration(Transform prop)
    {
        return prop.GetComponentsInChildren<MonoBehaviour>(true).Length == 0
            && prop.GetComponentInParent<Rigidbody>() == null;
    }

    private static bool ShouldSkip(MeshRenderer renderer)
    {
        if (!renderer.enabled || renderer.GetComponent<MeshFilter>() == null)
        {
            return true;
        }
        // 몬스터는 살아 움직이는 몸이라 이 검사 대상이 아니다: 몸통·머리·꼬리는 원래 다리 위에 떠 있고,
        // 자리 맞추기는 몬스터 코드(땅 규칙, MonsterView)가 맡는다. 날아다니는 빛먹이 무리도 원래 떠 있다.
        // 예전에는 스크립트 없는 조각 묶음(머리·꼬리)을 "떠 있는 소품"으로 보고 땅까지 내려서 몸이 찢어졌다
        // (테스트 지적: "여우 디자인이 이상해", "산양도 여우처럼 생긴 게 이상해졌어").
        if (renderer.GetComponentInParent<MonsterView>(true) != null)
        {
            return true;
        }
        // 야영지 저울지기(TraderNpc)도 몸짓(고개 돌리기, 저울 흔들림)이 있는 인물이다. 매단 저울·장식 방울을
        // "떠 있는 소품"으로 보고 내리면 몬스터처럼 몸이 찢어진다. 자리는 TraderNpcBuilder가 땅에 맞춘다.
        if (renderer.GetComponentInParent<TraderNpc>(true) != null)
        {
            return true;
        }
        for (int i = 0; i < SkipOwnWords.Length; i++)
        {
            if (renderer.name.Contains(SkipOwnWords[i]))
            {
                return true;
            }
        }
        for (Transform t = renderer.transform; t != null; t = t.parent)
        {
            string name = t.name;
            for (int i = 0; i < SkipWords.Length; i++)
            {
                if (name.Contains(SkipWords[i]))
                {
                    return true;
                }
            }
        }
        return false;
    }

    // ---------------------------------------------------------------- 임시 충돌체

    // 충돌체가 없는 보이는 메시에 검사용 충돌체를 잠깐 붙인다 (장식끼리 받치는 것도 광선이 맞히게).
    private static void AddTemporaryColliders(Transform world)
    {
        temporaryColliders.Clear();
        MeshFilter[] filters = world.GetComponentsInChildren<MeshFilter>(false);
        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter filter = filters[i];
            if (filter.sharedMesh == null || !filter.sharedMesh.isReadable || filter.GetComponent<Collider>() != null
                || filter.GetComponent<MeshRenderer>() == null || filter.sharedMesh.vertexCount < 3)
            {
                continue;
            }
            MeshCollider collider = filter.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = filter.sharedMesh;
            temporaryColliders.Add(collider);
        }
    }

    private static void RemoveTemporaryColliders()
    {
        foreach (Collider collider in temporaryColliders)
        {
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }
        }
        temporaryColliders.Clear();
        Physics.SyncTransforms();
    }

    private static string PathOf(Transform t)
    {
        return t.parent != null ? t.parent.name + "/" + t.name : t.name;
    }
}
