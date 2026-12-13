// =============================================================================
// TrapGate.cs  (에디터 전용)
// 역할: 함정 종류별 놓는 자리 규칙(CLAUDE.md 11번 "함정 배치")을 맵에 적용한다.
//   1) 자리를 재 본다 (TrapSiteProbe: 열린 폭). 규칙(TrapPlacementRules)에 맞으면 그대로 둔다.
//   2) 열린 땅이면 바위로 길목을 만든다:
//      - 줄·발판 함정(길을 가는 사람 대상): 줄/발판 양옆에 바위 줄을 세워 길 폭을 줄 길이까지 좁힌다 ("입구").
//      - 미끼(보물·상자)가 있는 함정: 미끼를 둘러싼 \ㅁ/ 모양 바위 터에 입구 하나만 열고 거기에 함정을 둔다 ("둥지").
// 붙이는 곳: 어디에도 붙이지 않는다. WideTrapMix.Build와 TrapPlacer.Place가 함정을 놓은 직후 부른다.
// 바위는 받침 묶음(supports) 아래에 두어 OverlapCheck가 지우지 않는다. 길 가운데 2m 안에는 놓지 않는다.
// 실내(동굴·던전)는 벽이 이미 길목이라 재서 경고만 한다.
// =============================================================================
using System;
using UnityEngine;

public static class TrapGate
{
    private const float GateWallLength = 4f;     // 입구 바위 줄 한쪽 길이 (열린 땅에서)
    private const float NookGapWidth = 2.6f;     // 둥지 입구 폭: 발판(약 1.1m) 양옆 0.75m
    private const float NookSideLength = 2.2f;   // 둥지 입구 양옆 벽 길이
    private const float PathClearance = 2.0f;    // 이보다 길 가운데에 가까운 곳에는 바위를 놓지 않는다
    private const float RockSpacing = 0.85f;

    /// <summary>종류 → 역할. 새 종류를 만들면 여기에 한 줄 더한다 (모르는 종류는 발판으로 본다).</summary>
    public static TrapSiteRole RoleOf(TrapKind kind)
    {
        switch (kind)
        {
            case TrapKind.RollingBoulder:
            case TrapKind.SwingingLog:
                return TrapSiteRole.Tripwire;
            case TrapKind.JawTrap:
                return TrapSiteRole.Bait;
            case TrapKind.SporePuff:
                return TrapSiteRole.Cloud;
            default:
                return TrapSiteRole.Plate; // 가시 발판, 올가미, 독침 바위, 꺼지는 땅, 벽 창
        }
    }

    /// <summary>
    /// 규칙을 적용한다. bait: 미끼(보물·상자) 자리 (없으면 null). pathDistance: 레이아웃의 "길까지 거리" 함수 (없으면 null).
    /// shapeRoot: 방금 만든 함정 모양 (열린 폭을 잴 때 자기 자신은 무시). 만든 바위 개수를 돌려준다.
    /// </summary>
    public static int Apply(TrapKind kind, string name, Vector3 position, float yaw, Vector2? bait,
        Func<float, float, float> pathDistance, bool indoor, Transform shapeRoot, Transform supports, TestMapMaterials materials)
    {
        TrapSiteRole role = RoleOf(kind);
        if (!bait.HasValue)
        {
            bait = FindNearestPickup(position); // 맵 만드는 쪽이 알려 주지 않아도, 바로 곁에 놓인 보물·상자는 미끼로 본다
        }
        float baitDistance = bait.HasValue ? Vector2.Distance(new Vector2(position.x, position.z), bait.Value) : 999f;

        if (indoor)
        {
            WarnIfOpen(role, name, position, yaw, baitDistance, shapeRoot);
            return 0;
        }

        // 길 방향: 줄 함정과 벽 창은 놓은 방향(yaw)이 길 방향이다. 그 밖의 발판은 방향이 제멋대로라 길에서 찾는다.
        bool yawIsPath = role == TrapSiteRole.Tripwire || kind == TrapKind.SpearWall;
        bool hasBaitLane = bait.HasValue && role != TrapSiteRole.Tripwire && baitDistance > 0.3f;

        if (hasBaitLane)
        {
            Vector2 toBait = (bait.Value - new Vector2(position.x, position.z)).normalized;
            float laneYaw = Mathf.Atan2(toBait.x, toBait.y) * Mathf.Rad2Deg; // 앞 = 미끼 쪽
            TrapSiteProbe.MeasureGap(position, laneYaw, shapeRoot, out float l, out float r);
            if (l + r <= TrapPlacementRules.MaxPlateGap)
            {
                return 0; // 이미 바위 틈 같은 좁은 곳
            }
            return BuildNook(name, position, laneYaw, baitDistance, l, r, pathDistance, supports, materials);
        }

        float gateYaw = yaw;
        if (!yawIsPath)
        {
            if (pathDistance == null)
            {
                Debug.LogWarning("[함정 배치] " + name + ": 길 방향을 알 수 없어 길목 검사를 건너뜁니다 (레이아웃의 길까지 거리 함수를 넘겨 주세요)");
                return 0;
            }
            gateYaw = TrapSiteProbe.PathYaw(position, pathDistance);
        }

        TrapSiteProbe.MeasureGap(position, gateYaw, shapeRoot, out float left, out float right);
        if (TrapPlacementRules.IsPlacementOk(role, left + right, baitDistance, out string reason))
        {
            return 0;
        }
        float target = TrapPlacementRules.MaxGapFor(role) - 0.2f;
        TrapPlacementRules.ComputeGate(left, right, target, GateWallLength, out GateSide leftSide, out GateSide rightSide);
        if (kind == TrapKind.SpearWall)
        {
            rightSide.length = 0f; // 오른쪽은 벽 창의 돌벽이 이미 막는다
        }
        float zOffset = kind == TrapKind.RollingBoulder ? -0.6f : 0f; // 줄 바로 앞에서 좁혀서 줄을 밟게 한다
        Transform group = new GameObject("Gate_" + name).transform;
        group.SetParent(supports, false);
        int count = BuildWall(group, materials, position, gateYaw, -1f, leftSide, zOffset, pathDistance, StableHash(name))
            + BuildWall(group, materials, position, gateYaw, 1f, rightSide, zOffset, pathDistance, StableHash(name) + 7);
        Debug.Log("[함정 배치] " + name + ": " + reason + " → 입구 바위 " + count + "개로 길목을 만들었습니다");
        return count;
    }

    // BaitSearchRadius 안의 가장 가까운 보물·상자 (위에서 본 좌표). 없으면 null.
    private const float BaitSearchRadius = 4.5f;

    private static Vector2? FindNearestPickup(Vector3 position)
    {
        Vector2 here = new Vector2(position.x, position.z);
        float best = BaitSearchRadius;
        Vector2? found = null;
        // 맵을 만들 때 함정마다 한 번 도는 에디터 도구라 전체 검색을 써도 괜찮다 (게임 중에는 쓰지 않는다)
        TreasurePickup[] treasures = UnityEngine.Object.FindObjectsByType<TreasurePickup>(FindObjectsSortMode.None);
        for (int i = 0; i < treasures.Length; i++)
        {
            Vector3 t = treasures[i].transform.position;
            float d = Vector2.Distance(here, new Vector2(t.x, t.z));
            if (d < best)
            {
                best = d;
                found = new Vector2(t.x, t.z);
            }
        }
        RewardChest[] chests = UnityEngine.Object.FindObjectsByType<RewardChest>(FindObjectsSortMode.None);
        for (int i = 0; i < chests.Length; i++)
        {
            Vector3 c = chests[i].transform.position;
            float d = Vector2.Distance(here, new Vector2(c.x, c.z));
            if (d < best)
            {
                best = d;
                found = new Vector2(c.x, c.z);
            }
        }
        return found;
    }

    // 둥지: 입구 벽(함정 줄에 수직, 입구 NookGapWidth) + 미끼 쪽으로 뻗는 양옆 벽
    private static int BuildNook(string name, Vector3 position, float laneYaw, float baitDistance, float left, float right,
        Func<float, float, float> pathDistance, Transform supports, TestMapMaterials materials)
    {
        TrapPlacementRules.ComputeGate(left, right, NookGapWidth, NookSideLength, out GateSide leftSide, out GateSide rightSide);
        Transform group = new GameObject("Nook_" + name).transform;
        group.SetParent(supports, false);
        int seed = StableHash(name);
        int count = BuildWall(group, materials, position, laneYaw, -1f, leftSide, 0f, pathDistance, seed)
            + BuildWall(group, materials, position, laneYaw, 1f, rightSide, 0f, pathDistance, seed + 7);
        // 양옆 벽: 입구 벽 끝에서 미끼 뒤 1.8m까지 앞으로 뻗는다 (함정 쪽에서 빼고는 들어갈 수 없게)
        float wingLength = baitDistance + 1.8f;
        for (int side = -1; side <= 1; side += 2)
        {
            GateSide s = side < 0 ? leftSide : rightSide;
            if (s.length <= 0f)
            {
                continue; // 그쪽은 이미 막혀 있다
            }
            count += BuildLine(group, materials, position, laneYaw, side * (NookGapWidth * 0.5f + s.length), 0f, wingLength, true, pathDistance, seed + side * 13);
        }
        Debug.Log("[함정 배치] " + name + ": 열린 땅 → 미끼 둘레 바위 둥지 " + count + "개 (입구에 함정)");
        return count;
    }

    // string.GetHashCode는 실행마다 달라질 수 있어서, 같은 이름이면 늘 같은 바위 모양이 나오도록 직접 계산한다
    private static int StableHash(string text)
    {
        int hash = 17;
        for (int i = 0; i < text.Length; i++)
        {
            hash = hash * 31 + text[i];
        }
        return hash;
    }

    // 입구 벽 한쪽: 함정 중심에서 옆으로 start만큼 떨어진 곳부터 length까지 바위 줄
    private static int BuildWall(Transform parent, TestMapMaterials materials, Vector3 origin, float yaw, float sign, GateSide side,
        float zOffset, Func<float, float, float> pathDistance, int seed)
    {
        if (side.length <= 0.2f)
        {
            return 0;
        }
        return BuildLine(parent, materials, origin, yaw, sign * side.start, zOffset, side.length, false, pathDistance, seed);
    }

    // 바위를 한 줄로 세운다. along=false: 옆(오른쪽) 방향으로 lateral에서 length만큼. along=true: 앞 방향으로 0에서 length만큼 (옆은 lateral 고정).
    private static int BuildLine(Transform parent, TestMapMaterials materials, Vector3 origin, float yaw, float lateral, float forward,
        float length, bool along, Func<float, float, float> pathDistance, int seed)
    {
        Vector3 rightDir = TrapSiteProbe.RightOf(yaw);
        Vector3 forwardDir = TrapSiteProbe.ForwardOf(yaw);
        System.Random random = new System.Random(seed);
        int count = 0;
        for (float d = 0.5f; d <= length + 0.01f; d += RockSpacing)
        {
            Vector3 p = along
                ? origin + rightDir * lateral + forwardDir * (d - 0.5f)
                : origin + rightDir * (lateral + Mathf.Sign(lateral) * d) + forwardDir * forward;
            p += rightDir * ((float)random.NextDouble() - 0.5f) * 0.3f + forwardDir * ((float)random.NextDouble() - 0.5f) * 0.3f; // 일렬 방지
            if (pathDistance != null && pathDistance(p.x, p.z) < PathClearance)
            {
                continue; // 다른 길을 막지 않는다
            }
            float width = 1.1f + (float)random.NextDouble() * 0.6f;
            float height = 0.95f + (float)random.NextDouble() * 0.45f;
            int variant = random.Next(4); // 돌 모양 네 가지를 돌려 쓴다 (같은 이름이면 같은 메시를 재사용)
            Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_GateRock_" + variant, 1, 0.18f, 700 + variant);
            float ground = TrapGround.HeightAt(p.x, p.z);
            GameObject go = NatureDecorator.CreateMeshObject("GateRock", parent, rock, materials.boulder,
                new Vector3(p.x, ground + height * 0.32f, p.z), Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f),
                new Vector3(width, height, width * 0.9f));
            NatureDecorator.AddSolidCollider(go);
            count++;
        }
        return count;
    }

    // 실내: 규칙에 안 맞으면 경고만
    private static void WarnIfOpen(TrapSiteRole role, string name, Vector3 position, float yaw, float baitDistance, Transform shapeRoot)
    {
        TrapSiteProbe.MeasureGap(position, yaw, shapeRoot, out float left, out float right);
        if (!TrapPlacementRules.IsPlacementOk(role, left + right, baitDistance, out string reason))
        {
            Debug.LogWarning("[함정 배치] (실내) " + name + ": " + reason);
        }
    }
}
