// =============================================================================
// WideCaveRegionBuilder.cs  (에디터 전용)
// 역할: "넓은 어두운 동굴" 지역(약 15분 플레이)을 만든다. 굴을 만드는 도구는 CaveTunnelKit.cs.
//       본굴 약 295m: 입구 구멍(부러진 사다리) → 좁은 굴 → 큰 방 A(빛 구멍) → 긴 내리막 → 버섯 동굴 B(옛 탐험가 쉼터)
//       → 좁은 굴 → 큰 방 C(빛 구멍) → 긴 내리막 → 출구 방(오르는 사다리).
//       곁굴 넷: 수정 굴(A 동쪽, 막다른 길, 상자), 서쪽 굴(A 서쪽, 막다른 길, 상자), 돌아오는 굴(B → C, 표시 없음),
//       깊은 굴(C 서쪽, 막다른 길, 큰 보물상자 + 유물).
//       보물 18개, 함정 12개(실내 돌 덮개), 상자 4개, 유물 1개, 환각 후보 자리.
// 붙이는 곳: 어디에도 붙이지 않는다. WideInteriorSceneBuilder(메뉴 V)가 부른다.
//
// 길 찾기 (CLAUDE.md 11번: 갈림길·막다른 길·랜드마크): 본굴 갈림목마다 벽에 분필 화살표(출구 쪽)와 바닥 돌무더기,
//   막다른 곁굴 들머리에는 분필 X(앞선 탐험가가 "끝이 막혔다"고 남긴 표시). 돌아오는 굴은 표시가 없다(찾는 사람만 아는 길).
//   큰 방 두 곳은 천장 빛 구멍, 버섯 동굴은 청록 빛 버섯 무리로 멀리서도 구분된다.
// 왜 손으로 짠 설계도인가: 굴끼리 너무 가까우면 벽이 서로 뚫린다. 아래 숫자는 굴 사이 벽 간격(최소 3.6m)과
//   기울기(최대 13도)를 계산해 확인한 값이다. 바꾸면 다시 확인한다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class WideCaveRegionBuilder
{
    /// <summary>장식(종유석·바위·버섯 배치) 씨앗. 바꾸면 장식 배치만 달라진다 (굴 모양·보물 자리는 그대로).</summary>
    public const int DefaultSeed = 4242;

    // ---------------------------------------------------------------- 설계도 (월드 x, 바닥 높이 y, z)
    private static readonly Vector3[] MainPoints =
    {
        new Vector3(0f, 0f, -4f), new Vector3(0f, 0f, 4f),                  // 입구 방 (천장 구멍으로 내려왔다)
        new Vector3(3f, -2.5f, 16f), new Vector3(-4f, -4f, 30f),            // 내리막 좁은 굴
        new Vector3(-2f, -4f, 44f), new Vector3(4f, -4f, 56f),              // 큰 방 A
        new Vector3(14f, -6f, 70f), new Vector3(28f, -8f, 82f), new Vector3(36f, -8f, 98f),
        new Vector3(30f, -7f, 114f), new Vector3(20f, -7f, 126f),           // 버섯 동굴 B (쉼터)
        new Vector3(10f, -9f, 140f), new Vector3(-6f, -11f, 150f), new Vector3(-20f, -11f, 164f),
        new Vector3(-24f, -12f, 180f), new Vector3(-18f, -12f, 194f),       // 큰 방 C
        new Vector3(-6f, -14f, 206f), new Vector3(4f, -16f, 220f),
        new Vector3(4f, -16f, 234f), new Vector3(2f, -16f, 240f),           // 출구 방 (사다리)
    };
    private static readonly float[] MainRadii = { 3.2f, 3.4f, 2.7f, 3.0f, 7.0f, 6.5f, 2.8f, 3.0f, 3.2f, 6.5f, 6.0f, 2.8f, 3.0f, 3.0f, 7.5f, 7.0f, 2.8f, 3.0f, 3.6f, 3.4f };

    private static readonly Vector3[] CrystalPoints =
        { new Vector3(5f, -4f, 48f), new Vector3(16f, -3.6f, 48f), new Vector3(28f, -2.6f, 44f), new Vector3(38f, -2f, 38f), new Vector3(42f, -2f, 35f) };
    private static readonly float[] CrystalRadii = { 3.0f, 2.4f, 2.3f, 3.6f, 3.4f };
    private static readonly Vector3[] WestPoints =
        { new Vector3(-7f, -4f, 54f), new Vector3(-18f, -4.4f, 56f), new Vector3(-30f, -3.4f, 62f), new Vector3(-40f, -3f, 72f), new Vector3(-43f, -3f, 79f) };
    private static readonly float[] WestRadii = { 3.0f, 2.3f, 2.2f, 3.2f, 3.0f };
    private static readonly Vector3[] LoopPoints =
        { new Vector3(22f, -7f, 124f), new Vector3(34f, -7.2f, 138f), new Vector3(32f, -8.2f, 158f), new Vector3(14f, -10.2f, 176f), new Vector3(-16f, -12f, 184f) };
    private static readonly float[] LoopRadii = { 3.0f, 2.6f, 2.6f, 2.6f, 3.0f };
    private static readonly Vector3[] DeepPoints =
        { new Vector3(-28f, -12f, 184f), new Vector3(-42f, -11.2f, 178f), new Vector3(-56f, -9.8f, 184f), new Vector3(-64f, -9f, 197f), new Vector3(-66f, -9f, 205f) };
    private static readonly float[] DeepRadii = { 3.0f, 2.4f, 2.3f, 3.8f, 3.6f };

    // 본굴 위 주요 자리 (중심선을 따라 잰 거리, 미터)
    private const float EntranceHoleDistance = 6f;
    private const float ChamberAHole = 57f;
    private const float GrottoCenter = 143f;
    private const float ChamberCHole = 232f;
    private const float ExitHoleDistance = 289f;

    public class Result
    {
        public RegionBuildResult region;
        public Vector2[] chestPositions;
        public float[] chestYaws;
        public Vector2[] relicPositions;
        public Vector3 relicDeliveryCenter; // 유물을 가져다 놓는 곳 = 버섯 동굴 쉼터
        public List<ProtectedZoneCheck.Route> routes;
    }

    // 보물·상자 자리 둘레는 벽 밑 바위를 두지 않는다 (굴, 거리)
    private struct Reserved
    {
        public CaveTunnelKit.Tunnel tunnel;
        public float distance;
    }

    public static Result Build(Transform parent, TestMapMaterials materials, int seed)
    {
        RegionMeshKit.ResetCache();
        MapSeed mapSeed = new MapSeed(seed);
        Transform root = new GameObject("Region_WideCave").transform;
        root.SetParent(parent, false);

        CaveTunnelKit kit = new CaveTunnelKit(materials);
        CaveTunnelKit.Current = kit;
        CaveTunnelKit.Tunnel main = kit.AddTunnel("Main", MainPoints, MainRadii);
        CaveTunnelKit.Tunnel crystal = kit.AddTunnel("Crystal", CrystalPoints, CrystalRadii);
        CaveTunnelKit.Tunnel west = kit.AddTunnel("West", WestPoints, WestRadii);
        CaveTunnelKit.Tunnel loop = kit.AddTunnel("Loop", LoopPoints, LoopRadii);
        CaveTunnelKit.Tunnel deep = kit.AddTunnel("Deep", DeepPoints, DeepRadii);

        // 천장 구멍: 입구(부러진 사다리), 큰 방 둘(빛만), 출구(사다리)
        Vector3 entranceHole = kit.PointAt(main, EntranceHoleDistance, 0f);
        Vector3 holeA = kit.PointAt(main, ChamberAHole, 0f);
        Vector3 holeC = kit.PointAt(main, ChamberCHole, 0f);
        Vector3 exitHole = kit.PointAt(main, ExitHoleDistance, 0f);
        kit.holes.AddRange(new[] { entranceHole, holeA, holeC, exitHole });

        // 1) 굴 (벽·천장·바닥). 막힌 끝: 본굴 양 끝, 막다른 곁굴 셋의 끝. 돌아오는 굴은 두 끝이 모두 본굴 안이다.
        kit.BuildTubes(root);
        Physics.SyncTransforms();
        kit.BuildEndPlug(root, main, true);
        kit.BuildEndPlug(root, main, false);
        kit.BuildEndPlug(root, crystal, false);
        kit.BuildEndPlug(root, west, false);
        kit.BuildEndPlug(root, deep, false);

        // 2) 빛 구멍과 사다리
        Vector3[] holes = { entranceHole, holeA, holeC, exitHole };
        float[] holeDistances = { EntranceHoleDistance, ChamberAHole, ChamberCHole, ExitHoleDistance };
        float[] ceilings = new float[holes.Length];
        for (int h = 0; h < holes.Length; h++)
        {
            ceilings[h] = CaveTunnelKit.CeilingHeightAt(main, holeDistances[h]);
            bool isExit = h == holes.Length - 1; // 나가는 구멍은 닫힌 굴뚝 (하늘이 안 보인다)
            if (!isExit)
            {
                RegionMeshKit.LightShaft(root, holes[h], ceilings[h] - holes[h].y + 1.5f, h == 1 || h == 2 ? 2.2f : 1.4f);
                kit.AddShaftMoss(root, holes[h], 11 + h);
            }
            kit.BuildHoleRim(root, holes[h], ceilings[h], 21 + h, isExit ? CaveShaftCap.ExitShaftHeight : 3.6f);
        }
        CaveShaftCap.Build(root, exitHole, ceilings[holes.Length - 1], TestMapMaterials.CreateOrLoad(RegionStyle.Dungeon).cliffRock);
        kit.BuildHoleLadder(root, "EntranceLadder", main, EntranceHoleDistance, entranceHole, ceilings[0], false);
        kit.BuildHoleLadder(root, "ExitLadder", main, ExitHoleDistance, exitHole, ceilings[3], true, CaveShaftCap.ExitShaftHeight - 0.5f - 0.4f);

        // 3) 보물·상자·유물 자리 (장식보다 먼저 정해 그 둘레를 비운다)
        List<Reserved> reserved = new List<Reserved>();
        List<Vector3> loot = new List<Vector3>();
        AddLoot(kit, loot, reserved, main, 14f, -1.5f);
        AddLoot(kit, loot, reserved, main, 44f, 1.4f);
        AddLoot(kit, loot, reserved, main, 59.5f, -5.2f);   // 큰 방 A: 숨는 바위 뒤
        AddLoot(kit, loot, reserved, main, 63f, 4.5f);
        AddLoot(kit, loot, reserved, main, 128f, 1.6f);
        AddLoot(kit, loot, reserved, main, 148.6f, -4.6f);  // 버섯 동굴: 숨는 바위 뒤
        AddLoot(kit, loot, reserved, main, 180f, 1.4f);
        AddLoot(kit, loot, reserved, main, 215f, -1.5f);
        AddLoot(kit, loot, reserved, main, 237f, 5f);       // 큰 방 C: 숨는 바위 뒤
        AddLoot(kit, loot, reserved, main, 282f, -1.6f);
        AddLoot(kit, loot, reserved, crystal, 25f, -1.2f);
        AddLoot(kit, loot, reserved, crystal, 33f, 1.2f);   // 수정 굴 끝 (원석)
        AddLoot(kit, loot, reserved, west, 30f, 1f);
        AddLoot(kit, loot, reserved, west, 39f, -1.2f);     // 서쪽 굴 끝 (우상 조각)
        AddLoot(kit, loot, reserved, loop, 40f, -1.4f);
        AddLoot(kit, loot, reserved, loop, 70f, 1.2f);
        AddLoot(kit, loot, reserved, deep, 30f, -1f);
        AddLoot(kit, loot, reserved, deep, 44.5f, 1.8f);
        // 땅에 놓이는 보물은 여행 중 떨어뜨렸을 법한 것(동전, 주머니, 원석)만 둔다. 우상 조각은 유적 신전에서만 (2026-12-13 테스트 지적).
        LootKind[] kinds =
        {
            LootKind.OldCoins, LootKind.ExplorerPouch, LootKind.RoughGem, LootKind.OldCoins, LootKind.ExplorerPouch,
            LootKind.RoughGem, LootKind.OldCoins, LootKind.ExplorerPouch, LootKind.RoughGem, LootKind.OldCoins,
            LootKind.OldCoins, LootKind.RoughGem, LootKind.ExplorerPouch, LootKind.RoughGem, LootKind.RoughGem,
            LootKind.OldCoins, LootKind.ExplorerPouch, LootKind.RoughGem,
        };

        // 상자 (번호 순서로 보통 / 작은 궤짝 / 큰 보물상자 / 보통): 막다른 굴 끝 셋 + 쉼터. 앞면은 들어온 쪽을 본다.
        CaveTunnelKit.Tunnel[] chestTunnels = { crystal, main, deep, west };
        float[] chestDistances = { 34.5f, GrottoCenter - 3f, 48.5f, 40.5f };
        float[] chestLaterals = { -1.4f, 4.2f, 0.6f, 1.2f };
        Vector2[] chestSpots = new Vector2[4];
        float[] chestYaws = new float[4];
        for (int c = 0; c < 4; c++)
        {
            Vector3 p = kit.PointAt(chestTunnels[c], chestDistances[c], chestLaterals[c]);
            chestSpots[c] = new Vector2(p.x, p.z);
            int i = CaveTunnelKit.IndexAt(chestTunnels[c], chestDistances[c]);
            Vector3 back = -Vector3.Cross(chestTunnels[c].sides[i], Vector3.up); // 굴 시작 쪽
            chestYaws[c] = Mathf.Atan2(back.x, back.z) * Mathf.Rad2Deg;
            reserved.Add(new Reserved { tunnel = chestTunnels[c], distance = chestDistances[c] });
        }
        Vector3 relic = kit.PointAt(deep, 43.5f, -1.5f);
        reserved.Add(new Reserved { tunnel = deep, distance = 43.5f });

        // 4) 장식: 종유석, 벽 밑 석순·바위, 빛 버섯, 숨는 바위, 길잡이, 쉼터
        System.Random random = mapSeed.Stream("cave/stalactites");
        kit.BuildStalactites(root, main, random.Next(), 64);
        kit.BuildStalactites(root, crystal, random.Next(), 10);
        kit.BuildStalactites(root, west, random.Next(), 11);
        kit.BuildStalactites(root, loop, random.Next(), 20);
        kit.BuildStalactites(root, deep, random.Next(), 12);
        BuildWallRocks(root, kit, reserved, mapSeed.Stream("cave/wallrocks"));
        BuildMushrooms(root, kit, main, crystal, west, deep, mapSeed.Stream("cave/mushrooms"));
        Transform hiding = new GameObject("HidingBoulders").transform;
        hiding.SetParent(root, false);
        kit.HidingBoulder(hiding, kit.PointAt(main, 56f, -4.2f), 1.7f, 20f);
        kit.HidingBoulder(hiding, kit.PointAt(main, 145.5f, -4.0f), 1.4f, 80f);
        kit.HidingBoulder(hiding, kit.PointAt(main, 234f, 4.4f), 1.6f, 140f);
        BuildWayMarkers(root, kit, main, crystal, west, deep);
        BuildExplorerCamp(root, kit, main, materials);

        // 5) 놀이 요소
        RegionBuildResult region = new RegionBuildResult
        {
            style = RegionStyle.Cave,
            root = root,
            entrance = kit.PointAt(main, EntranceHoleDistance + 1.5f, 0f),
            // 출구 = 나가는 구멍 바로 아래, 천장 근처. 사다리를 다 올라가야 닿는다.
            exit = new Vector3(exitHole.x, ceilings[3] - 0.3f, exitHole.z),
            groundHeight = kit.GroundHeight,
            look = RegionLightingSetup.CreateLook(RegionStyle.Cave, materials),
            treasureKinds = kinds,
        };
        region.treasures = RegionContentBuilder.BuildTreasures(root, materials, loot.ToArray(), kinds);
        region.traps = BuildTraps(root, kit, materials, main, crystal, west, loop, deep);
        region.fakeTrapSpots = RegionContentBuilder.CreateSpots(root, "FakeTrapSpot", new[]
        {
            kit.PointAt(main, 24f, 0.4f), kit.PointAt(main, 108f, -0.5f), kit.PointAt(main, 196f, 0.3f),
            kit.PointAt(loop, 25f, 0.2f), kit.PointAt(west, 20f, -0.3f), kit.PointAt(deep, 20f, 0.3f),
        });
        region.fakeTreasureSpots = RegionContentBuilder.CreateSpots(root, "FakeTreasureSpot", new[]
        {
            kit.PointAt(main, 34f, 1.5f), kit.PointAt(main, 52f, 5f), kit.PointAt(main, 160f, -1.4f),
            kit.PointAt(main, 228f, -5.5f), kit.PointAt(loop, 85f, -1.2f),
        });

        Vector3 grotto = kit.PointAt(main, GrottoCenter, 0f);
        return new Result
        {
            region = region,
            chestPositions = chestSpots,
            chestYaws = chestYaws,
            relicPositions = new[] { new Vector2(relic.x, relic.z) },
            relicDeliveryCenter = grotto,
            routes = Routes(kit, main, crystal, west, loop, deep),
        };
    }

    private static void AddLoot(CaveTunnelKit kit, List<Vector3> loot, List<Reserved> reserved, CaveTunnelKit.Tunnel tunnel, float distance, float lateral)
    {
        loot.Add(kit.PointAt(tunnel, distance, lateral));
        reserved.Add(new Reserved { tunnel = tunnel, distance = distance });
    }

    // 함정 12개 (실내: 동굴 바닥 돌 덮개). 보물·상자 바로 앞(들어오는 쪽 1.5~2.5m), 좁은 굴목, 출구 사다리 앞.
    // 종류를 섞는다 (전부 가시 발판이면 "덮개만 보면 된다"로 외운다):
    //   - 이빨 덫: 막다른 굴 상자 앞 두 곳. 욕심내 상자로 달려간 사람이 묶여 있는 동안 다른 사람이 상자를 연다.
    //   - 포자 버섯: 긴 굴 가운데 두 곳. 터지면 굴이 연기로 막혀, 앞사람이 무엇을 줍는지 뒷사람이 못 본다.
    //     같은 모양의 안 터지는 버섯 무리(PuffballPatch)를 근처와 다른 굴에도 둬서 "버섯 = 함정"으로 외울 수 없게 한다.
    //   - 굴러오는 바위·벽 창은 넓은 둔덕·돌벽이 필요해 좁은 굴에는 두지 않는다.
    private static Trap[] BuildTraps(Transform root, CaveTunnelKit kit, TestMapMaterials materials, CaveTunnelKit.Tunnel main,
        CaveTunnelKit.Tunnel crystal, CaveTunnelKit.Tunnel west, CaveTunnelKit.Tunnel loop, CaveTunnelKit.Tunnel deep)
    {
        List<WideTrapMix.Plan> plans = new List<WideTrapMix.Plan>();
        AddTrap(plans, kit, main, 30f, 0.3f, TrapKind.SpikePlate);       // 내리막 좁은 굴목
        AddTrap(plans, kit, main, 59.6f, -3.6f, TrapKind.SpikePlate);    // 숨는 바위 뒤 보물 앞 (바위와 겹치지 않게 바위 너머)
        AddTrap(plans, kit, main, 90f, -0.5f, TrapKind.SporePuff);       // 큰 방 A와 버섯 동굴 사이 긴 굴
        AddTrap(plans, kit, main, 175f, 0.4f, TrapKind.SporePuff);       // 버섯 동굴 다음 긴 굴
        AddTrap(plans, kit, main, 237.2f, 3.5f, TrapKind.SpikePlate);    // 큰 방 C 숨는 바위 뒤 보물 앞
        AddTrap(plans, kit, main, 262f, -0.3f, TrapKind.SpikePlate);
        AddTrap(plans, kit, main, 285f, 0.5f, TrapKind.SpikePlate);      // 출구 사다리 앞
        AddTrap(plans, kit, crystal, 32f, -0.8f, TrapKind.JawTrap);      // 수정 굴 상자 앞
        AddTrap(plans, kit, west, 38f, 0.6f, TrapKind.JawTrap);          // 서쪽 굴 상자 앞
        AddTrap(plans, kit, loop, 55f, -0.6f, TrapKind.SpikePlate);      // 돌아오는 굴 가운데
        AddTrap(plans, kit, deep, 45.8f, 0.4f, TrapKind.SpikePlate);     // 깊은 굴 큰 상자 앞
        AddTrap(plans, kit, deep, 28f, 0.2f, TrapKind.SpikePlate);
        Trap[] traps = WideTrapMix.Build(root, materials, plans, true);

        // 안 터지는 버섯 무리: 진짜 포자 버섯 3~4m 곁에 하나씩 + 다른 굴 셋 (보물·가짜 함정 자리와 2m 넘게 떨어진 곳)
        Transform decoys = new GameObject("PuffballPatches").transform;
        decoys.SetParent(root, false);
        AddDecoy(decoys, materials, kit, main, 86f, 1.0f);
        AddDecoy(decoys, materials, kit, main, 178.5f, -1.0f);
        AddDecoy(decoys, materials, kit, main, 120f, -1.0f);
        AddDecoy(decoys, materials, kit, loop, 30f, 0.9f);
        AddDecoy(decoys, materials, kit, deep, 16f, -0.9f);
        NatureDecorator.MarkStatic(decoys.gameObject);
        return traps;
    }

    // 굴 길이 distance, 옆으로 lateral 자리에 함정 계획 하나. 앞(+Z)은 굴이 이어지는 쪽 (가시 발판은 예전처럼 제각각 돌린다).
    private static void AddTrap(List<WideTrapMix.Plan> plans, CaveTunnelKit kit, CaveTunnelKit.Tunnel tunnel, float distance, float lateral, TrapKind kind)
    {
        Vector3 here = kit.PointAt(tunnel, distance, lateral);
        float yaw;
        if (kind == TrapKind.SpikePlate)
        {
            yaw = plans.Count * 37f;
        }
        else
        {
            Vector3 ahead = kit.PointAt(tunnel, distance + 1f, lateral);
            yaw = WideTrapMix.YawToward(new Vector2(here.x, here.z), new Vector2(ahead.x, ahead.z));
        }
        plans.Add(new WideTrapMix.Plan(kind, here, yaw));
    }

    private static void AddDecoy(Transform parent, TestMapMaterials materials, CaveTunnelKit kit, CaveTunnelKit.Tunnel tunnel, float distance, float lateral)
    {
        Vector3 spot = kit.PointAt(tunnel, distance, lateral);
        ExtraTrapShapes.BuildDecoyPuffballs(parent, materials, spot, distance * 23f, true);
    }

    // 벽 밑 석순·바위 덩어리: 굴마다 약 11m 간격으로 양쪽 벽을 번갈아. 보물·상자 자리 4m 안은 비운다.
    private static void BuildWallRocks(Transform root, CaveTunnelKit kit, List<Reserved> reserved, System.Random random)
    {
        Transform group = new GameObject("WallBaseRocks").transform;
        group.SetParent(root, false);
        for (int t = 0; t < kit.tunnels.Count; t++)
        {
            CaveTunnelKit.Tunnel tunnel = kit.tunnels[t];
            float side = 1f;
            for (float d = 9f; d < tunnel.Length - 5f; d += 9f + (float)random.NextDouble() * 4f)
            {
                side = -side;
                if (IsReserved(reserved, tunnel, d, 4f))
                {
                    continue;
                }
                kit.BuildWallBaseCluster(group, tunnel, d, side, random);
            }
        }
    }

    private static bool IsReserved(List<Reserved> reserved, CaveTunnelKit.Tunnel tunnel, float distance, float margin)
    {
        for (int i = 0; i < reserved.Count; i++)
        {
            if (reserved[i].tunnel == tunnel && Mathf.Abs(reserved[i].distance - distance) < margin)
            {
                return true;
            }
        }
        return false;
    }

    // 빛 버섯: 버섯 동굴 B에 많이(랜드마크), 큰 방 A·C 벽 밑, 막다른 곁굴 들머리 옆(어둠 속 갈림길 길잡이)
    private static void BuildMushrooms(Transform root, CaveTunnelKit kit, CaveTunnelKit.Tunnel main, CaveTunnelKit.Tunnel crystal,
        CaveTunnelKit.Tunnel west, CaveTunnelKit.Tunnel deep, System.Random random)
    {
        Transform group = new GameObject("GlowMushrooms").transform;
        group.SetParent(root, false);
        float[] grotto = { 137f, 141f, 145f, 150f, 153f };
        for (int k = 0; k < grotto.Length; k++)
        {
            kit.BuildGlowMushroomCluster(group, main, grotto[k], k % 2 == 0 ? 1f : -1f, random);
        }
        kit.BuildGlowMushroomCluster(group, main, 52f, 1f, random);
        kit.BuildGlowMushroomCluster(group, main, 226f, -1f, random);
        kit.BuildGlowMushroomCluster(group, main, 240f, 1f, random);
        kit.BuildGlowMushroomCluster(group, crystal, 12f, 1f, random);
        kit.BuildGlowMushroomCluster(group, west, 12f, -1f, random);
        kit.BuildGlowMushroomCluster(group, deep, 12f, 1f, random);
    }

    // 길잡이: 본굴 갈림목마다 출구 쪽 분필 화살표 + 돌무더기, 막다른 곁굴 들머리에 분필 X. 돌아오는 굴은 표시 없음.
    private static void BuildWayMarkers(Transform root, CaveTunnelKit kit, CaveTunnelKit.Tunnel main, CaveTunnelKit.Tunnel crystal,
        CaveTunnelKit.Tunnel west, CaveTunnelKit.Tunnel deep)
    {
        Transform group = new GameObject("WayMarkers").transform;
        group.SetParent(root, false);
        kit.ChalkMark(group, main, 10f, false, false);
        kit.ChalkMark(group, main, 70f, true, false);    // 큰 방 A를 나서며
        kit.ChalkMark(group, main, 158f, false, false);  // 버섯 동굴을 나서며
        kit.ChalkMark(group, main, 246f, true, false);   // 큰 방 C를 나서며
        kit.ChalkMark(group, crystal, 9f, false, true);
        kit.ChalkMark(group, west, 9f, true, true);
        kit.ChalkMark(group, deep, 9f, false, true);
        kit.Cairn(group, kit.PointAt(main, 67f, -1.9f), 3);
        kit.Cairn(group, kit.PointAt(main, 156f, 1.9f), 4);
        kit.Cairn(group, kit.PointAt(main, 244f, -1.9f), 5);
    }

    // 버섯 동굴 쉼터: 앞선 탐험가가 쉬던 자리. 모닥불, 깔개, 짐 상자, 꺼진 랜턴 (유물을 가져다 놓는 곳)
    private static void BuildExplorerCamp(Transform root, CaveTunnelKit kit, CaveTunnelKit.Tunnel main, TestMapMaterials m)
    {
        Transform camp = new GameObject("ExplorerCamp").transform;
        camp.SetParent(root, false);
        Vector3 center = RegionMeshKit.SnapToFloor(kit.PointAt(main, GrottoCenter, 3.2f)); // 굴 가운데 길(폭 3.4m)은 비운다
        camp.position = center;
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        for (int k = 0; k < 9; k++)
        {
            float angle = k / 9f * Mathf.PI * 2f;
            Vector3 p = RegionMeshKit.SnapToFloor(center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.8f);
            GameObject ring = RegionMeshKit.Place("RingStone", camp, stone, m.boulder, p + Vector3.up * 0.05f,
                Quaternion.Euler(0f, k * 40f, 0f), RegionMeshKit.ColliderKind.None, false);
            ring.transform.localScale = new Vector3(0.18f, 0.12f, 0.16f);
        }
        FireBuilder.BuildFire(camp, Vector3.zero, 1.1f, m, 1.6f, 7f, withSound: true);
        Vector3 bed = RegionMeshKit.SnapToFloor(kit.PointAt(main, GrottoCenter + 2.8f, 4.8f));
        CampPropBuilder.BuildClothSheet(camp, "Bedroll", bed - camp.position + Vector3.up * 0.03f, Quaternion.Euler(0f, 30f, 0f),
            0.9f, 2f, 0f, m.tentCanvas, 81);
        CampPropBuilder.BuildCrate(camp, RegionMeshKit.SnapToFloor(kit.PointAt(main, GrottoCenter + 3f, -3.4f)), 0.6f, 25f, m);
        CampPropBuilder.BuildCrate(camp, RegionMeshKit.SnapToFloor(kit.PointAt(main, GrottoCenter + 3.7f, -4.0f)), 0.45f, -20f, m);
    }

    // 보호 구역 검사용 길 목록: 굴 중심선 (본굴은 출구 사다리 앞까지). 4점마다 하나씩 (약 2.4m 간격).
    private static List<ProtectedZoneCheck.Route> Routes(CaveTunnelKit kit, params CaveTunnelKit.Tunnel[] tunnels)
    {
        List<ProtectedZoneCheck.Route> routes = new List<ProtectedZoneCheck.Route>();
        for (int t = 0; t < tunnels.Length; t++)
        {
            CaveTunnelKit.Tunnel tunnel = tunnels[t];
            bool isMain = t == 0;
            float start = isMain ? EntranceHoleDistance + 1.5f : 0f;
            float end = isMain ? ExitHoleDistance - 2f : tunnel.Length - 5f; // 막다른 끝 무너진 바위 앞까지
            if (tunnel.name == "Loop")
            {
                end = tunnel.Length;
            }
            List<Vector2> points = new List<Vector2>();
            for (int i = 0; i < tunnel.centers.Count; i += 4)
            {
                if (tunnel.distances[i] < start || tunnel.distances[i] > end)
                {
                    continue;
                }
                points.Add(new Vector2(tunnel.centers[i].x, tunnel.centers[i].z));
            }
            routes.Add(new ProtectedZoneCheck.Route { name = "넓은 동굴 " + tunnel.name, points = points.ToArray(), halfWidth = 1.7f });
        }
        return routes;
    }

    /// <summary>본굴 중심선 (x, z). 긴박감 장치 "신기루 열기"가 밀려오는 길.</summary>
    public static Vector2[] HeatRoute(List<ProtectedZoneCheck.Route> routes)
    {
        return routes[0].points;
    }
}
