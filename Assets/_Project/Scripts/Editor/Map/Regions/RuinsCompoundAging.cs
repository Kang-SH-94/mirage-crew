// =============================================================================
// RuinsCompoundAging.cs  (에디터 전용)
// 역할: 확대 유적 단지에 오래된 흔적을 더한다: 돌 면에 금 간 자국, 벽 윗면·석판 위에 이끼 더미, 벽 꼭대기에서 늘어진 덩굴.
//       유적이 오래돼 보여야 한다는 사용자 요청 (시안: 이끼, 금, 덩굴, 모래, 무너진 구석).
// 붙이는 곳: 어디에도 붙이지 않는다. RuinsRegionBuilder가 단지 뼈대·퍼즐을 다 만든 뒤 부른다.
//
// 왜 광선으로 붙이나: 벽·석판 높이를 설계도 숫자로 믿으면 흔적이 허공에 뜨거나 돌 속에 묻힌다 (CLAUDE.md 11번).
//   그래서 단지 안 무작위 점에서 광선을 쏴 실제로 맞은 면에 붙인다. 위로 향한 면(벽 윗면, 석판 위)에는 이끼, 옆 면에는 금과 덩굴.
//   덩굴은 맞은 벽 면에서 시작해 아래로 늘어지므로 항상 받치는 돌에 붙어 있다. 바닥에 닿지 않게 길이를 제한한다.
// 같은 씨앗이면 같은 자리 (한 단계를 고쳐도 다른 단계 배치가 흔들리지 않게 이 단계 전용 난수를 쓴다).
// 성능: 금은 얇은 상자 몇 개(그림자 끔, 충돌체 없음), 이끼는 낮은 원뿔대, 덩굴은 가는 관. 모두 그림자 끔.
// 눈 피로: 이끼는 탁한 이끼 돌 재질, 덩굴은 올리브 잎 재질. 형광·번쩍임 없음.
// =============================================================================
using UnityEngine;

public static class RuinsCompoundAging
{
    private const int CrackCount = 36;
    private const int VineCount = 22;
    private const int MossCount = 44;
    private const int MaxAttempts = 1500;

    /// <summary>
    /// compound = 단지 뼈대 오브젝트(이 아래 충돌체에만 붙인다). origin = 단지 좌표 (0,0,0)의 월드 위치.
    /// </summary>
    public static void Build(Transform compound, Vector3 origin, TestMapMaterials materials, int seed)
    {
        System.Random rng = new System.Random(seed);
        Transform group = new GameObject("Aging").transform;
        group.SetParent(compound.parent, false);
        Physics.SyncTransforms(); // 방금 만든 벽·석판 충돌체를 광선이 바로 맞게
        int cracks = 0, vines = 0, moss = 0;
        for (int attempt = 0; attempt < MaxAttempts && (cracks < CrackCount || vines < VineCount || moss < MossCount); attempt++)
        {
            float x = Range(rng, -44f, 44f), z = Range(rng, 8f, 118f);
            if (attempt % 3 == 0 && moss < MossCount)
            {
                // 위에서 아래로: 벽 윗면·지붕 석판·기둥 윗면 (높이 3.5m 위에 맞은 위쪽 면)
                Vector3 from = origin + new Vector3(x, 16f, z);
                if (Cast(from, Vector3.down, 30f, compound, out RaycastHit top) && top.normal.y > 0.9f && top.point.y - origin.y > 3.5f)
                {
                    PlaceMoss(group, materials, top.point, (float)rng.NextDouble(), moss);
                    moss++;
                }
                continue;
            }
            // 옆으로: 사람 눈높이~벽 꼭대기 근처의 돌 면
            float y = Range(rng, 0.8f, 5.2f);
            Vector3 dir = AxisDirection(rng.Next(4));
            if (!Cast(origin + new Vector3(x, y, z), dir, 14f, compound, out RaycastHit wall)) { continue; }
            if (wall.distance < 0.5f || Mathf.Abs(wall.normal.y) > 0.15f) { continue; } // 세로 면만
            bool wantVine = vines < VineCount && wall.point.y - origin.y >= 3.5f && rng.NextDouble() < 0.5;
            if (wantVine)
            {
                PlaceVine(group, materials, wall.point, wall.normal, rng, vines, origin.y);
                vines++;
            }
            else if (cracks < CrackCount)
            {
                PlaceCrack(group, materials, wall.point, wall.normal, rng);
                cracks++;
            }
        }
        Debug.Log("[RuinsCompoundAging] 금 " + cracks + "곳, 이끼 " + moss + "곳, 덩굴 " + vines + "줄을 붙였습니다.");
    }

    private static bool Cast(Vector3 from, Vector3 direction, float maxDistance, Transform compound, out RaycastHit hit)
    {
        // 단지 뼈대 돌만 맞은 것으로 센다 (퍼즐 물건·바닥 밑 기초 밖의 다른 것에는 붙이지 않는다)
        if (RegionMeshKit.CastToSurface(from, direction, maxDistance, out hit))
        {
            return hit.collider.transform.IsChildOf(compound);
        }
        return false;
    }

    private static Vector3 AxisDirection(int index)
    {
        switch (index)
        {
            case 0: return Vector3.right;
            case 1: return Vector3.left;
            case 2: return Vector3.forward;
            default: return Vector3.back;
        }
    }

    private static float Range(System.Random rng, float min, float max)
    {
        return min + (float)rng.NextDouble() * (max - min);
    }

    // 이끼 더미: 낮고 둥근 닫힌 원뿔대. 윗면에 반쯤 묻힌다 (밑면이 실제 면 아래로 2cm).
    private static void PlaceMoss(Transform parent, TestMapMaterials m, Vector3 point, float t, int index)
    {
        float radius = Mathf.Lerp(0.35f, 0.8f, t);
        Mesh mound = RegionMeshKit.Cylinder(radius, radius * 0.45f, radius * 0.4f, 12);
        RegionMeshKit.Place("Moss" + index, parent, mound, m.boulderMoss, point + Vector3.down * 0.02f,
            Quaternion.Euler(0f, index * 53f, 0f), RegionMeshKit.ColliderKind.None, false);
    }

    // 금 간 자국: 서로 이어진 얇은 먹색 조각 3~4개가 위에서 아래로 꺾이며 내려간다. 면에 0.8cm 붙는다 (충돌체 없음).
    private static void PlaceCrack(Transform parent, TestMapMaterials m, Vector3 point, Vector3 normal, System.Random rng)
    {
        Vector3 cursor = point + normal * 0.008f;
        float angle = Range(rng, -20f, 20f);
        int pieces = 3 + rng.Next(2);
        for (int i = 0; i < pieces; i++)
        {
            float length = Mathf.Round(Range(rng, 0.4f, 0.9f) * 10f) / 10f; // 0.1m 단위로 맞춰 메시 종류를 줄인다
            // 면 위 방향 (위쪽을 angle만큼 옆으로 꺾은 방향)
            Vector3 right = Vector3.Cross(Vector3.up, normal).normalized;
            Vector3 dir = (Vector3.down * Mathf.Cos(angle * Mathf.Deg2Rad) + right * Mathf.Sin(angle * Mathf.Deg2Rad)).normalized;
            Quaternion rotation = Quaternion.LookRotation(-normal, dir);
            Mesh piece = RegionMeshKit.Box(new Vector3(0.03f, length, 0.012f));
            RegionMeshKit.Place("Crack", parent, piece, m.trapHole, cursor + dir * (length * 0.5f), rotation, RegionMeshKit.ColliderKind.None, false);
            cursor += dir * length;
            angle += Range(rng, -35f, 35f);
        }
    }

    // 덩굴: 맞은 벽 면(높이 3.5m 이상)에서 시작해 아래로 늘어지는 가는 관. 살랑이는 곡선. 바닥(0.3m)에 닿지 않게 길이를 제한한다.
    private static void PlaceVine(Transform parent, TestMapMaterials m, Vector3 point, Vector3 normal, System.Random rng, int index, float floorY)
    {
        float length = Mathf.Min(Range(rng, 1.4f, 3.2f), point.y - floorY - 0.3f);
        if (length < 0.6f) { return; }
        Vector3 right = Vector3.Cross(Vector3.up, normal).normalized;
        float sway = Range(rng, 0.1f, 0.3f), phase = Range(rng, 0f, 6.28f);
        const int segments = 5;
        Vector3[] points = new Vector3[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            points[i] = Vector3.down * (length * t) + right * (Mathf.Sin(phase + t * 5f) * sway * t) + normal * (0.035f + 0.02f * Mathf.Sin(t * 9f));
        }
        Mesh tube = RegionMeshKit.SaveMesh(ThemeMeshKit.Tube("RA_Vine_" + index, points, 0.035f, 6));
        RegionMeshKit.Place("Vine" + index, parent, tube, m.leavesOlive, point, Quaternion.identity, RegionMeshKit.ColliderKind.None, false);
    }
}
