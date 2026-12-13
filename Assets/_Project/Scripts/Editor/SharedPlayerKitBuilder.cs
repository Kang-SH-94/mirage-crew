// =============================================================================
// SharedPlayerKitBuilder.cs  (에디터 전용)
// 역할: 맵 종류와 상관없이 모든 맵에 똑같이 붙어야 하는 "플레이어 쪽 시스템"을 한 곳에서 만든다.
//       가방(Tab 창, 왼쪽 아래 요약, 알림, 줍기 카드) + 랜턴 들기 + 던지는 돌.
// 붙이는 곳: 어디에도 붙이지 않는다. 각 맵 빌더(TestMapBuilder, ExpeditionMapBuilder, Wide*SceneBuilder,
//            RegionTestSceneBuilder)가 보상 시스템(RewardSystemBuilder.Build)을 만든 뒤에 부른다.
// 왜 한 곳인가: 맵마다 따로 붙이면 새 기능이 한 맵에만 들어가고 나머지 맵이 낡는다 (테스트에서 큰 맵에 가방 창이 없었다).
//               이제 가방·돌·랜턴 기능은 여기만 고치면 모든 맵에 같이 적용된다.
// =============================================================================
using UnityEditor;
using UnityEngine;

public static class SharedPlayerKitBuilder
{
    // 같은 씬에서 두 번 만들지 않게 기억해 둔다 (원정 맵은 야영지 빌더도 가방 결과가 필요하다)
    private static GameObject builtFor;
    private static InventoryUiBuilder.Result builtResult;

    /// <summary>
    /// 가방 기능을 이 플레이어에게 한 번만 붙이고 결과(창 참조들)를 돌려준다.
    /// 이미 붙어 있으면 만들지 않고 기억해 둔 결과를 준다. 보상 시스템을 만든 뒤, 몬스터 시스템(돌 던지기)을 만들기 전에 부른다.
    /// </summary>
    public static InventoryUiBuilder.Result EnsureBag(GameObject player, Transform hud)
    {
        if (builtFor == player && player.GetComponent<PlayerInventory>() != null)
        {
            return builtResult;
        }
        builtResult = InventoryUiBuilder.Build(player, hud, Object.FindFirstObjectByType<RewardAuthority>());
        builtFor = player;
        return builtResult;
    }

    /// <summary>
    /// 테스트 맵 전용: 시작할 때 랜턴 기름을 들고 있게 한다 (2026-12-13 테스트: "랜턴 기름 0/2"로 시작해 랜턴을 못 채웠다).
    /// 실제 원정 맵(ExpeditionMapBuilder)은 부르지 않는다: 원정에서는 보급 상자에서 기름을 산다.
    /// </summary>
    public static void GiveTestStartOil(GameObject player, int amount = 2)
    {
        PlayerInventory inventory = player.GetComponent<PlayerInventory>();
        if (inventory == null)
        {
            return;
        }
        SerializedObject serialized = new SerializedObject(inventory);
        serialized.FindProperty("startLanternOil").intValue = amount;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>
    /// 몬스터가 없는 맵(넓은 지역 테스트 맵 등)용 한 벌: 가방 + 랜턴 들기 + 던지는 돌 + 시작 근처 돌무더기 하나.
    /// 몬스터 시스템 뒷부분을 그대로 쓰므로 돌 던지기·랜턴은 다른 맵과 똑같이 움직인다.
    /// </summary>
    public static void BuildForMapWithoutMonsters(TestMapMaterials materials, Transform world, GameObject player, Transform hud,
        Vector3 startPoint)
    {
        EnsureBag(player, hud);
        GiveTestStartOil(player);
        // 돌을 쓸 수 있게 시작 자리에서 앞쪽 옆으로 6m 떨어진 땅에 돌무더기 하나를 둔다
        Vector3 pileSpot = MonsterSystemBuilder.GroundByRay(startPoint + player.transform.right * 3f + player.transform.forward * 5f);
        MonsterSystemBuilder.Build(materials, world, player, hud,
            new MonsterSystemBuilder.MonsterPlacement[0], new[] { pileSpot }, new Vector3[0]);
    }
}
