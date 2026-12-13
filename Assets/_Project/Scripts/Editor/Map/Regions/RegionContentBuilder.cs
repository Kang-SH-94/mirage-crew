// =============================================================================
// RegionContentBuilder.cs  (에디터 전용)
// 역할: 지역 종류(RegionStyle)를 받아 알맞은 지역 내용 빌더(동굴·던전·유적)를 부르는 입구,
//       그리고 세 빌더가 같이 쓰는 함정·보물·환각 후보 자리 만들기.
// 붙이는 곳: 어디에도 붙이지 않는다. RegionTestSceneBuilder(지역별 테스트 씬)와 탐험 맵 만들기 도구가 부른다.
//
// 사용 예:
//   RegionBuildResult cave = RegionContentBuilder.Build(RegionStyle.Cave, worldParent, new Vector3(0f, 0f, 200f));
//   → (0, 0, 200)을 기준점으로 동굴 하나가 worldParent 아래 생긴다. cave.entrance에 플레이어를 두면 된다.
//
// 바깥 지역(협곡·고원·산악)은 아직 TestMapBuilder 한 덩어리라 여기서 만들지 않는다 (LATER.md).
// =============================================================================
using UnityEngine;

public static class RegionContentBuilder
{
    /// <summary>지역 하나를 origin(기준점)에 만든다. 머티리얼은 그 지역 것으로 자동으로 고른다.</summary>
    public static RegionBuildResult Build(RegionStyle style, Transform parent, Vector3 origin)
    {
        TestMapMaterials materials = TestMapMaterials.CreateOrLoad(style);
        RegionBuildResult result;
        switch (style)
        {
            case RegionStyle.Cave:
                result = CaveRegionBuilder.Build(parent, origin, materials);
                break;
            case RegionStyle.Dungeon:
                result = DungeonRegionBuilder.Build(parent, origin, materials);
                break;
            case RegionStyle.Ruins:
                result = RuinsRegionBuilder.Build(parent, origin, materials);
                break;
            default:
                Debug.LogError("[RegionContentBuilder] " + style + " 지역은 아직 따로 만들 수 없습니다. Build Test Map을 쓰세요.");
                return null;
        }
        // 다 만든 뒤 자동 점검: 허공에 뜬 물체, (동굴) 뚫린 벽·바닥. Console에 "[지역 점검] ... 0곳"이 나와야 한다.
        RegionSanityCheck.Run(result, style.ToString());
        FaceDirectionCheck.Run(result.root); // 앞면이 안쪽을 보는(투명해 보이는) 소품 메시 찾기 (CLAUDE.md 11번)
        return result;
    }

    /// <summary>지역이 바깥(협곡·고원·산악)인지. 바깥 지역은 TestMapBuilder가 만든다.</summary>
    public static bool IsOutdoorTestMapRegion(RegionStyle style)
    {
        return style == RegionStyle.Canyon || style == RegionStyle.Highland || style == RegionStyle.Alpine;
    }

    // ------------------------------------------------------------------ 세 빌더가 같이 쓰는 것

    /// <summary>
    /// 진짜 함정들을 놓는다. 지역 안 함정은 지금은 가시 발판만 쓴다 (받침 나무·바위가 필요 없는 종류).
    /// 동굴·던전에 맞는 함정(떨어지는 종유석, 벽 화살 등)은 LATER.md.
    /// positions: 바닥 위 점(월드), yaws: 방향(도)
    /// </summary>
    /// indoor: 동굴·던전처럼 천장 있는 돌바닥이면 true (덮개가 풀·흙 대신 바닥 돌판이 된다)
    public static Trap[] BuildSpikeTraps(Transform parent, TestMapMaterials materials, Vector3[] positions, float[] yaws, bool indoor = false)
    {
        Transform traps = new GameObject("Traps").transform;
        traps.SetParent(parent, false);
        Trap[] result = new Trap[positions.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            GameObject shape = TrapShapeBuilder.CreateTrapShape(TrapKind.SpikePlate, "Trap_" + (i + 1) + "_SpikePlate", traps, materials, indoor);
            shape.transform.SetPositionAndRotation(positions[i], Quaternion.Euler(0f, yaws[i], 0f));
            TrapShapeBuilder.FitToGround(shape.transform); // 비탈이면 판을 땅에 맞춰 눕힌다
            result[i] = TrapShapeBuilder.AddRealTrap(shape, TrapKind.SpikePlate, materials);
        }
        return result;
    }

    /// <summary>진짜 보물들을 놓는다. 번호(pickupId)는 부르는 쪽이 매긴다.</summary>
    public static TreasurePickup[] BuildTreasures(Transform parent, TestMapMaterials materials, Vector3[] positions, LootKind[] kinds)
    {
        Transform treasures = new GameObject("Treasures").transform;
        treasures.SetParent(parent, false);
        TreasurePickup[] result = new TreasurePickup[positions.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            GameObject treasure = LootShapeBuilder.Create(kinds[i], "Treasure_" + (i + 1), treasures, materials);
            // 자리마다 방향을 조금씩 돌려 똑같은 모양이 반복돼 보이지 않게
            treasure.transform.SetPositionAndRotation(positions[i], Quaternion.Euler(0f, i * 73f, 0f));
            result[i] = treasure.GetComponent<TreasurePickup>();
        }
        return result;
    }

    /// <summary>환각 후보 자리 (위치·방향만 있는 빈 오브젝트).</summary>
    public static Transform[] CreateSpots(Transform parent, string prefix, Vector3[] positions)
    {
        Transform group = new GameObject(prefix + "s").transform;
        group.SetParent(parent, false);
        Transform[] spots = new Transform[positions.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            Transform spot = new GameObject(prefix + "_" + (i + 1)).transform;
            spot.SetParent(group, false);
            spot.SetPositionAndRotation(positions[i], Quaternion.Euler(0f, i * 61f + 20f, 0f));
            spots[i] = spot;
        }
        return spots;
    }
}
