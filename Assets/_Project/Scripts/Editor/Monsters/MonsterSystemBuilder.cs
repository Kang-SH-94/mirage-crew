// =============================================================================
// MonsterSystemBuilder.cs  (에디터 전용)
// 역할: 몬스터 시스템 전체를 씬에 만들고 연결한다.
//   - 서버 역할 MonsterDirector, 진짜 몬스터, 가짜 몬스터 풀(환각), 돈 주머니 풀, 돌무더기, 가짜 몬스터 자리
//   - 플레이어 도구: 손에 든 랜턴(우클릭 들기), 던지는 돌(왼쪽 클릭), 몬스터 효과 받기
//   - HUD: 잠깐 뜨는 안내(털림·되찾음·물림·랜턴 꺼짐), 돌 개수
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder가 BuildForTestMap을 부른다.
//            다른 맵(15분 원정 맵, 동굴·유적 지역)은 Build에 자기 자리 목록을 넘겨 부르면 된다.
//
// 순서: 플레이어·HUD·보상 시스템·환각 시스템을 만든 "뒤에" 부른다 (그것들을 찾아 연결한다).
// =============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class MonsterSystemBuilder
{
    /// <summary>몬스터 하나의 자리: 종류, 발 위치(땅 위, 월드), 바라보는 방향(도).</summary>
    public struct MonsterPlacement
    {
        public MonsterKind kind;
        public Vector3 position;
        public float yaw;
        /// <summary>여러 지역 맵에서 속한 지역 번호 (그 지역에 있을 때만 움직이고, 그 지역 가짜 종류가 된다)</summary>
        public int region;
        /// <summary>몸을 둘 부모 (지역 부모를 주면 지역이 꺼질 때 같이 꺼진다). null이면 MonsterSystem 아래</summary>
        public Transform parent;

        public MonsterPlacement(MonsterKind kind, Vector3 position, float yaw, int region = 0, Transform parent = null)
        {
            this.kind = kind;
            this.position = position;
            this.yaw = yaw;
            this.region = region;
            this.parent = parent;
        }
    }

    // 가짜(환각) 몬스터 풀: 종류마다 두 개 (한 사람에게 최대 두 마리, 같은 종류가 겹쳐도 되게).
    private const int FakesPerKind = 2;
    private const int MoneyPouchPoolSize = 4;
    private const int ThrownStonePoolSize = 6;
    private const int IgnoreRaycastLayer = 2;

    // ---------------------------------------------------------------- 테스트 맵 자리

    // 테스트 맵(협곡 한 장)에 다섯 종을 모두 놓아 한 번에 시험해 볼 수 있게 한다.
    // 실제 15분 원정 맵에서는 여우·산양 = 협곡, 빛먹이 = 동굴, 석상·흉내 상자 = 유적에 놓는다.
    private struct TestSpot
    {
        public MonsterKind kind;
        public Vector2 position;
        public float yaw;

        public TestSpot(MonsterKind kind, Vector2 position, float yaw)
        {
            this.kind = kind;
            this.position = position;
            this.yaw = yaw;
        }
    }

    private static readonly TestSpot[] TestMapMonsters =
    {
        // 여우 굴: 서쪽 들판 유물(-22, -13) 근처. 유물을 안고 느리게 걷는 사람을 노린다.
        new TestSpot(MonsterKind.SandFox, new Vector2(-19f, -3f), 160f),
        // 산양: 다리 건너 숲길 동쪽 비탈. 길을 지나가면 옆에서 돌진한다.
        new TestSpot(MonsterKind.HornGoat, new Vector2(5f, 19f), 250f),
        // 빛먹이 무리: 다리 건너 북서쪽 숲 그늘 (실제로는 동굴에 둔다. 여기서는 시험용)
        new TestSpot(MonsterKind.LightEaters, new Vector2(-15f, 19f), 0f),
        // 수호 석상: 언덕 상자(21.5, -6)를 지킨다. 언덕 아래 남동쪽 받침돌.
        new TestSpot(MonsterKind.WatcherStatue, new Vector2(25f, -13f), 320f),
        // 흉내 상자: 다리 건너 북동쪽 숲, 진짜 상자(9, 26) 바로 곁에 같은 방향으로 나란히. 둘 중 하나가 가짜.
        // (상자가 아무것도 없는 곳에 홀로 있으면 어울리지 않고 의심도 덜 된다. 진짜 상자 곁이어야 "어느 쪽?"이 생긴다)
        new TestSpot(MonsterKind.MimicChest, new Vector2(12.3f, 24.7f), 250f),
    };

    // 장식 석상: 진짜 수호 석상 양옆에 똑같이 생긴 석상 둘 (길가 사당). 셋 중 어느 것이 움직이는지 의심하게 한다.
    private static readonly TestSpot[] TestMapDecoyStatues =
    {
        new TestSpot(MonsterKind.WatcherStatue, new Vector2(26.85f, -11.46f), 320f),
        new TestSpot(MonsterKind.WatcherStatue, new Vector2(23.15f, -14.54f), 320f),
    };

    // 여우 굴: 여우 자리 뒤 큰 굴 하나 + 근처 빈 굴 둘 (여우가 숨었다 다시 나오는 동네로 보이게). z = 크기 배율
    private static readonly Vector3[] TestMapBurrows =
    {
        new Vector3(-18.6f, -4.1f, 1f),
        new Vector3(-15.8f, -1.2f, 0.7f),
        new Vector3(-21.4f, -0.6f, 0.6f),
    };
    private static readonly float[] TestMapBurrowYaws = { 160f, 210f, 120f };

    // 돌무더기: 캠프, 다리 남쪽, 몬스터마다 근처 하나씩
    private static readonly Vector2[] TestMapStonePiles =
    {
        new Vector2(3.5f, -23.5f),   // 캠프 동쪽 (처음 시작하자마자 주워 보라고)
        new Vector2(-3f, -5f),       // 다리 가기 전 길가
        new Vector2(-13f, -8.5f),    // 여우 굴 가는 길
        new Vector2(-2.5f, 17f),     // 산양 길 건너편
        new Vector2(16f, -16f),      // 석상 아래
        new Vector2(11f, 21f),       // 흉내 상자와 진짜 상자 사이
    };

    // 꺼진 옛 화로: 빛먹이 무리(-15, 19) 양옆 4m쯤. 랜턴 불을 옮겨 붙이면 무리가 날아들어 탄다.
    private static readonly Vector2[] TestMapBraziers =
    {
        new Vector2(-12f, 21.5f),
        new Vector2(-18f, 16.5f),
    };

    // 가짜 몬스터(환각)가 나타날 수 있는 자리. 길에서 보이는 풀밭·숲 가장자리.
    private static readonly Vector2[] TestMapFakeSpots =
    {
        new Vector2(9f, -15f),
        new Vector2(-8f, -17f),
        new Vector2(11f, -3f),
        new Vector2(-9f, 15f),
        new Vector2(13f, 14f),
        new Vector2(-12f, 25f),
    };

    /// <summary>테스트 맵에서 나무·풀을 비워 둘 자리 (자연물보다 먼저 정해야 한다).</summary>
    public static List<NatureDecorator.ClearSpot> GetTestMapClearSpots()
    {
        List<NatureDecorator.ClearSpot> spots = new List<NatureDecorator.ClearSpot>();
        for (int i = 0; i < TestMapMonsters.Length; i++)
        {
            // 석상은 받침돌, 흉내 상자는 상자 자리, 나머지는 서 있을 자리
            spots.Add(new NatureDecorator.ClearSpot(TestMapMonsters[i].position, 1.6f));
        }
        for (int i = 0; i < TestMapStonePiles.Length; i++)
        {
            spots.Add(new NatureDecorator.ClearSpot(TestMapStonePiles[i], 0.8f));
        }
        for (int i = 0; i < TestMapDecoyStatues.Length; i++)
        {
            spots.Add(new NatureDecorator.ClearSpot(TestMapDecoyStatues[i].position, 1.6f));
        }
        for (int i = 0; i < TestMapBurrows.Length; i++)
        {
            spots.Add(new NatureDecorator.ClearSpot(new Vector2(TestMapBurrows[i].x, TestMapBurrows[i].y), 1.2f));
        }
        for (int i = 0; i < TestMapFakeSpots.Length; i++)
        {
            spots.Add(new NatureDecorator.ClearSpot(TestMapFakeSpots[i], 1.2f));
        }
        for (int i = 0; i < TestMapBraziers.Length; i++)
        {
            spots.Add(new NatureDecorator.ClearSpot(TestMapBraziers[i], 1.6f)); // 화로 + 서서 불 붙일 자리
        }
        return spots;
    }

    /// <summary>테스트 맵용: 위 자리 목록으로 Build를 부른다.</summary>
    public static MonsterDirector BuildForTestMap(TestMapMaterials materials, Transform world, GameObject player, Transform hud)
    {
        MonsterPlacement[] monsters = new MonsterPlacement[TestMapMonsters.Length];
        for (int i = 0; i < monsters.Length; i++)
        {
            monsters[i] = new MonsterPlacement(TestMapMonsters[i].kind, Grounded(TestMapMonsters[i].position), TestMapMonsters[i].yaw);
        }
        Vector3[] piles = new Vector3[TestMapStonePiles.Length];
        for (int i = 0; i < piles.Length; i++)
        {
            piles[i] = Grounded(TestMapStonePiles[i]);
        }
        Vector3[] fakeSpots = new Vector3[TestMapFakeSpots.Length];
        for (int i = 0; i < fakeSpots.Length; i++)
        {
            fakeSpots[i] = Grounded(TestMapFakeSpots[i]);
        }
        Vector3[] braziers = new Vector3[TestMapBraziers.Length];
        for (int i = 0; i < braziers.Length; i++)
        {
            braziers[i] = Grounded(TestMapBraziers[i]);
        }
        BuildCanyonMonsterHomes(materials, world);
        return Build(materials, world, player, hud, monsters, piles, fakeSpots, null, null, braziers, null);
    }

    // 협곡 몬스터가 사는 자리를 꾸민다: 여우 굴 셋, 수호 석상 양옆의 장식 석상 둘.
    // 테스트 맵과 원정 맵의 협곡이 같은 땅이라 둘 다 이 함수를 쓴다.
    private static void BuildCanyonMonsterHomes(TestMapMaterials materials, Transform parent)
    {
        for (int i = 0; i < TestMapBurrows.Length; i++)
        {
            Vector2 spot = new Vector2(TestMapBurrows[i].x, TestMapBurrows[i].y);
            MonsterShapeBuilder.CreateFoxBurrow("FoxBurrow_" + (i + 1), parent, Grounded(spot), TestMapBurrowYaws[i], TestMapBurrows[i].z, materials);
        }
        for (int i = 0; i < TestMapDecoyStatues.Length; i++)
        {
            MonsterShapeBuilder.CreateStatueDecoy(parent, Grounded(TestMapDecoyStatues[i].position), TestMapDecoyStatues[i].yaw, materials);
        }
    }

    // ---------------------------------------------------------------- 15분 원정 맵 자리

    // 원정 맵: 협곡(지역 0) = 여우·산양, 지하(지역 1) = 동굴 큰 방의 빛먹이 무리 + 꺼진 화로 둘, 유적(지역 2) = 수호 석상·흉내 상자.
    // 동굴·유적 자리는 각 지역 기준점(origin)에서 잰 미터. 높이는 위에서 아래로 땅을 쏘아 맞춘다.
    private static readonly Vector3 CaveSwarmOffset = new Vector3(5f, -1.5f, 17.5f);      // 큰 방 남쪽 (CaveRegionBuilder.PathPoints 3번 근처)
    private static readonly Vector3[] CaveFakeOffsets = { new Vector3(0.5f, -3f, 10f), new Vector3(6f, -3.5f, 30f) };
    private static readonly Vector3 CavePileOffset = new Vector3(1.8f, 0f, 1f);           // 입구 방 벽 밑
    // 신전 단 동쪽 줄: 기둥(x 4.2, z 10·14·18·22) 사이마다 석상 하나씩. 담(x 7.05)과 기둥 받침(x 4.8) 사이에 받침돌(폭 1.1m)이 들어간다.
    private static readonly Vector3 RuinsStatueOffset = new Vector3(5.9f, 3f, 20f);
    private static readonly Vector3[] RuinsDecoyStatueOffsets = { new Vector3(5.9f, 3f, 12f), new Vector3(5.9f, 3f, 16f) };
    private static readonly Vector3[] RuinsFakeOffsets = { new Vector3(0.5f, 0f, -6f), new Vector3(-7f, 0f, 2f), new Vector3(-4f, 3f, 15f) };
    private static readonly Vector3 RuinsPileOffset = new Vector3(2f, 0f, -10f);           // 숲길 입구 쪽

    /// <summary>
    /// 15분 원정 맵용. 지역 부모(regionRoots: 협곡, 지하, 유적 순서)와 동굴·유적 기준점을 받아 몬스터를 지역마다 나눠 놓는다.
    /// 지역 땅을 다 만든 뒤, 플레이어·HUD·보상·환각 시스템도 만든 뒤에 부른다.
    /// </summary>
    public static MonsterDirector BuildForExpedition(TestMapMaterials materials, Transform world, GameObject player, Transform hud,
        Transform[] regionRoots, Vector3 caveOrigin, Vector3 ruinsOrigin)
    {
        Physics.SyncTransforms(); // 방금 만든 땅 충돌체를 레이캐스트가 찾을 수 있게 한다
        List<MonsterPlacement> monsters = new List<MonsterPlacement>();
        List<Vector3> piles = new List<Vector3>();
        List<Transform> pileParents = new List<Transform>();
        List<Vector3> fakes = new List<Vector3>();
        List<int> fakeRegions = new List<int>();

        // 지역 0: 협곡 (테스트 맵과 같은 땅). 여우·산양 자리와 돌무더기·가짜 자리를 그대로 쓴다.
        // 흉내 상자도 협곡의 진짜 상자(9, 26) 곁에 둔다 (상자가 있는 곳에 섞여 있어야 어울린다). 여우 굴도 같다.
        for (int i = 0; i < TestMapBurrows.Length; i++)
        {
            Vector2 spot = new Vector2(TestMapBurrows[i].x, TestMapBurrows[i].y);
            MonsterShapeBuilder.CreateFoxBurrow("FoxBurrow_" + (i + 1), regionRoots[0], Grounded(spot), TestMapBurrowYaws[i], TestMapBurrows[i].z, materials);
        }
        for (int i = 0; i < TestMapMonsters.Length; i++)
        {
            MonsterKind kind = TestMapMonsters[i].kind;
            if (kind == MonsterKind.SandFox || kind == MonsterKind.HornGoat || kind == MonsterKind.MimicChest)
            {
                monsters.Add(new MonsterPlacement(kind, Grounded(TestMapMonsters[i].position), TestMapMonsters[i].yaw, 0, regionRoots[0]));
            }
        }
        for (int i = 0; i < TestMapStonePiles.Length; i++)
        {
            piles.Add(Grounded(TestMapStonePiles[i]));
            pileParents.Add(regionRoots[0]);
        }
        for (int i = 0; i < TestMapFakeSpots.Length; i++)
        {
            fakes.Add(Grounded(TestMapFakeSpots[i]));
            fakeRegions.Add(0);
        }

        // 지역 1: 지하 (동굴 큰 방의 빛먹이 무리). 화로 자리는 동굴을 만든 코드가 굴 중심선으로 정한다 (벽 속에 들어가지 않게).
        monsters.Add(new MonsterPlacement(MonsterKind.LightEaters, GroundedByRay(caveOrigin + CaveSwarmOffset), 0f, 1, regionRoots[1]));
        Vector3[] caveBraziers = CaveRegionBuilder.GetBrazierSpots();
        Transform[] caveBrazierParents = new Transform[caveBraziers.Length];
        for (int i = 0; i < caveBraziers.Length; i++)
        {
            caveBraziers[i] = GroundedByRay(caveBraziers[i]);
            caveBrazierParents[i] = regionRoots[1];
        }
        piles.Add(GroundedByRay(caveOrigin + CavePileOffset));
        pileParents.Add(regionRoots[1]);
        for (int i = 0; i < CaveFakeOffsets.Length; i++)
        {
            fakes.Add(GroundedByRay(caveOrigin + CaveFakeOffsets[i]));
            fakeRegions.Add(1);
        }

        // 지역 2: 유적 (석상, 흉내 상자)
        // 석상: 신전 단 동쪽 줄의 석상 셋 중 하나가 진짜다 (나머지 둘은 똑같이 생긴 장식). 모두 가운데 통로를 본다.
        monsters.Add(new MonsterPlacement(MonsterKind.WatcherStatue, GroundedByRay(ruinsOrigin + RuinsStatueOffset), 270f, 2, regionRoots[2]));
        for (int i = 0; i < RuinsDecoyStatueOffsets.Length; i++)
        {
            MonsterShapeBuilder.CreateStatueDecoy(regionRoots[2], GroundedByRay(ruinsOrigin + RuinsDecoyStatueOffsets[i]), 270f, materials);
        }
        piles.Add(GroundedByRay(ruinsOrigin + RuinsPileOffset));
        pileParents.Add(regionRoots[2]);
        for (int i = 0; i < RuinsFakeOffsets.Length; i++)
        {
            fakes.Add(GroundedByRay(ruinsOrigin + RuinsFakeOffsets[i]));
            fakeRegions.Add(2);
        }

        return Build(materials, world, player, hud, monsters.ToArray(), piles.ToArray(), fakes.ToArray(),
            fakeRegions.ToArray(), pileParents.ToArray(), caveBraziers, caveBrazierParents);
    }

    // 대략의 점 위 4m에서 아래로 쏘아 맞은 땅 위에 놓는다 (동굴·유적은 높이 공식이 없어서).
    // 못 맞히면(땅이 없으면) 준 높이 그대로 두고 경고를 남긴다.
    // 다른 빌더(공통 플레이어 키트)가 돌무더기 자리를 땅에 맞출 때도 쓴다
    public static Vector3 GroundByRay(Vector3 roughPoint)
    {
        return GroundedByRay(roughPoint);
    }

    private static Vector3 GroundedByRay(Vector3 roughPoint)
    {
        if (Physics.Raycast(roughPoint + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 12f, ~(1 << IgnoreRaycastLayer), QueryTriggerInteraction.Ignore))
        {
            return hit.point - Vector3.up * 0.02f;
        }
        Debug.LogWarning("[MonsterSystemBuilder] 땅을 못 찾았습니다: " + roughPoint + " (자리 숫자를 확인하세요)");
        return roughPoint;
    }

    // 둘레 네 점 중 가장 낮은 땅 높이에 놓는다: 비탈에서 한쪽이 떠 보이지 않게 (조금 묻히는 쪽을 택한다).
    private static Vector3 Grounded(Vector2 position)
    {
        const float halfSize = 0.35f;
        float lowest = TestMapLayout.GetSurfaceHeight(position.x, position.y);
        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
            {
                lowest = Mathf.Min(lowest, TestMapLayout.GetSurfaceHeight(position.x + x * halfSize, position.y + z * halfSize));
            }
        }
        return new Vector3(position.x, lowest - 0.02f, position.y);
    }

    // ---------------------------------------------------------------- 전체 만들기

    /// <summary>
    /// 몬스터 시스템을 만든다. 위치는 모두 땅 위 점(월드 좌표). 플레이어·HUD·보상·환각 시스템을 만든 뒤에 부른다.
    /// 여러 지역 맵이면 fakeSpotRegions(가짜 자리마다 지역 번호)와 pileParents(돌무더기마다 지역 부모)를 준다. 한 지역이면 null.
    /// brazierSpots = 빛먹이 무리를 태울 꺼진 화로 자리 (땅 위 점). 없으면 null.
    /// </summary>
    public static MonsterDirector Build(TestMapMaterials materials, Transform world, GameObject player, Transform hud,
        MonsterPlacement[] monsters, Vector3[] stonePiles, Vector3[] fakeSpotPositions,
        int[] fakeSpotRegions = null, Transform[] pileParents = null,
        Vector3[] brazierSpots = null, Transform[] brazierParents = null)
    {
        GameObject systemObject = new GameObject("MonsterSystem");
        MonsterDirector director = systemObject.AddComponent<MonsterDirector>();
        Transform system = systemObject.transform;

        // 1) 진짜 몬스터 (순서 = 번호)
        Transform realRoot = Group("Monsters", system);
        MonsterView[] realViews = new MonsterView[monsters.Length];
        for (int i = 0; i < monsters.Length; i++)
        {
            MonsterPlacement placement = monsters[i];
            Transform parent = placement.parent != null ? placement.parent : realRoot;
            // 흉내 상자는 곁의 진짜 상자와 같은 크기로 변장한다 (진짜 상자는 이미 만들어져 있다)
            float chestScale = placement.kind == MonsterKind.MimicChest
                ? RewardSystemBuilder.NearestChestScale(placement.position)
                : RewardSystemBuilder.MediumChestScale;
            MonsterView view = MonsterShapeBuilder.Create(placement.kind, placement.kind + "_" + (i + 1), parent, materials, chestScale);
            view.transform.SetPositionAndRotation(placement.position, Quaternion.Euler(0f, placement.yaw, 0f));
            realViews[i] = view;
            if (placement.kind == MonsterKind.WatcherStatue)
            {
                // 받침돌은 지형 장식이라 World 아래에 둔다 (석상이 떠나도 제자리에 남는다)
                MonsterShapeBuilder.CreateStatuePlinth(placement.parent != null ? placement.parent : world, placement.position + Vector3.down * 0.18f, placement.yaw, materials);
                // 사람이 석상을 뚫고 지나가지 않게 단단한 몸을 준다 (장식 석상과 같은 크기)
                MonsterShapeBuilder.AddStatueSolid(view.gameObject, true);
                // 석상은 받침돌 위에 서 있다가, 처음 움직일 때 땅으로 내려온다 (두뇌가 땅 높이를 따라간다)
            }
            if (placement.kind == MonsterKind.MimicChest)
            {
                MimicChestInteraction interaction = view.gameObject.AddComponent<MimicChestInteraction>();
                EditorAssetUtility.SetReference(interaction, "director", director);
                EditorAssetUtility.SetReference(interaction, "view", view);
                SetInt(interaction, "monsterId", i);
                // 진짜 상자와 같은 크기라 상호작용 거리도 같게 (RewardSystemBuilder: 1.6 + (배율-1) x 0.6)
                SetFloat(interaction, "interactRange", 1.6f + (chestScale - 1f) * 0.6f);
                // 진짜 상자 옆에 있는 작은 돌을 흉내 상자 옆 땅에도 둔다 (몬스터에 붙이지 않는 땅 장식)
                MonsterShapeBuilder.CreateMimicGroundStones(placement.parent != null ? placement.parent : world, placement.position, placement.yaw, materials, i * 7 + 3, chestScale);
            }
        }

        // 2) 가짜 몬스터 풀 (흉내 상자는 가짜로 나오지 않는다)
        Transform fakeRoot = Group("FakeMonsterPool", system);
        List<MonsterView> fakes = new List<MonsterView>();
        MonsterKind[] fakeKinds = { MonsterKind.SandFox, MonsterKind.HornGoat, MonsterKind.LightEaters, MonsterKind.WatcherStatue };
        for (int k = 0; k < fakeKinds.Length; k++)
        {
            for (int n = 0; n < FakesPerKind; n++)
            {
                MonsterView fake = MonsterShapeBuilder.Create(fakeKinds[k], "Fake_" + fakeKinds[k] + "_" + (n + 1), fakeRoot, materials);
                fake.gameObject.SetActive(false);
                fakes.Add(fake);
            }
        }

        // 3) 가짜 몬스터 자리
        Transform spotRoot = Group("FakeMonsterSpots", system);
        Transform[] fakeSpots = new Transform[fakeSpotPositions.Length];
        for (int i = 0; i < fakeSpotPositions.Length; i++)
        {
            fakeSpots[i] = Group("FakeSpot_" + (i + 1), spotRoot);
            fakeSpots[i].position = fakeSpotPositions[i];
            fakeSpots[i].rotation = Quaternion.Euler(0f, i * 73f % 360f, 0f);
        }

        // 4) 여우가 떨어뜨리는 돈 주머니 풀
        Transform dropRoot = Group("LootDrops", system);
        MonsterLootDrop[] drops = new MonsterLootDrop[MoneyPouchPoolSize];
        for (int i = 0; i < drops.Length; i++)
        {
            GameObject pouch = MonsterShapeBuilder.CreateMoneyPouch("MoneyPouch_" + (i + 1), dropRoot, materials);
            drops[i] = pouch.AddComponent<MonsterLootDrop>();
            EditorAssetUtility.SetReference(drops[i], "director", director);
            // 중력: 여우가 뛰거나 비탈 위에서 떨어뜨려도 땅까지 떨어져 앉는다 (공중에 남지 않게). 떨어뜨릴 때 MonsterLootDrop이 내보낸다.
            GravityDrop pouchDrop = pouch.AddComponent<GravityDrop>();
            SerializedObject pouchDropSettings = new SerializedObject(pouchDrop);
            pouchDropSettings.FindProperty("settleOnStart").boolValue = false;
            pouchDropSettings.ApplyModifiedPropertiesWithoutUndo();
            EditorAssetUtility.SetReference(drops[i], "gravityDrop", pouchDrop);
            pouch.SetActive(false);
        }

        // 5) 돌무더기
        Transform pileRoot = Group("StonePiles", system);
        for (int i = 0; i < stonePiles.Length; i++)
        {
            Transform parent = pileParents != null && i < pileParents.Length && pileParents[i] != null ? pileParents[i] : pileRoot;
            GameObject pile = MonsterShapeBuilder.CreateStonePile("StonePile_" + (i + 1), parent, stonePiles[i], materials, 300 + i);
            pile.AddComponent<StonePile>();
        }

        // 5-1) 꺼진 옛 화로 (랜턴 불을 옮겨 붙이면 빛먹이 무리가 날아들어 탄다)
        int brazierCount = brazierSpots != null ? brazierSpots.Length : 0;
        FireBrazier[] braziers = new FireBrazier[brazierCount];
        for (int i = 0; i < brazierCount; i++)
        {
            Transform parent = brazierParents != null && i < brazierParents.Length && brazierParents[i] != null ? brazierParents[i] : pileRoot;
            braziers[i] = CreateFireBrazier("FireBrazier_" + (i + 1), parent, brazierSpots[i], i * 97f + 20f, materials, director);
        }
        EditorAssetUtility.SetReferenceArray(director, "braziers", braziers);

        // 6) 날아가는 돌 풀
        Transform stoneRoot = Group("StoneProjectiles", system);
        Transform[] thrownStones = new Transform[ThrownStonePoolSize];
        for (int i = 0; i < thrownStones.Length; i++)
        {
            thrownStones[i] = MonsterShapeBuilder.CreateThrownStone(stoneRoot, materials, i);
            // 깨지지 않고 떨어진 돌은 E로 다시 줍는다 (테스트 요청). 작은 돌이라 조준 기둥을 조금 넉넉히 잡는다.
            ThrownStonePickup pickup = thrownStones[i].gameObject.AddComponent<ThrownStonePickup>();
            EditorAssetUtility.SetReference(pickup, "director", director);
        }
        StoneProjectilePool projectiles = stoneRoot.gameObject.AddComponent<StoneProjectilePool>();
        EditorAssetUtility.SetReferenceArray(projectiles, "stones", thrownStones);

        // 7) 플레이어 도구
        LanternRaise lantern = BuildHeldLantern(player);
        // 두 손 동작 중인지 알려 주는 부품 (랜턴·돌·손 칸이 읽는다)
        TwoHandState twoHand = player.GetComponent<TwoHandState>();
        if (twoHand == null)
        {
            twoHand = player.AddComponent<TwoHandState>();
        }
        EditorAssetUtility.SetReference(lantern, "twoHand", twoHand);
        StoneThrower thrower = player.AddComponent<StoneThrower>();
        EditorAssetUtility.SetReference(thrower, "twoHand", twoHand);
        EditorAssetUtility.SetReference(thrower, "aimCamera", Camera.main.transform);
        EditorAssetUtility.SetReference(thrower, "director", director);
        EditorAssetUtility.SetReference(thrower, "projectiles", projectiles);
        EditorAssetUtility.SetReference(thrower, "health", player.GetComponent<PlayerHealth>());
        EditorAssetUtility.SetReference(thrower, "interactor", player.GetComponent<PlayerInteractor>());
        EditorAssetUtility.SetReference(thrower, "movement", player.GetComponent<PlayerMovement>());
        PlayerInventory inventory = player.GetComponent<PlayerInventory>();
        if (inventory != null)
        {
            EditorAssetUtility.SetReference(thrower, "inventory", inventory); // 돌은 가방의 돌 칸을 쓴다
        }

        // 1인칭 오른손에 쥔 돌 (힘을 모으는 동안 보인다)
        FirstPersonHands hands = Object.FindFirstObjectByType<FirstPersonHands>(FindObjectsInactive.Include);
        if (hands != null && hands.RightHand != null)
        {
            EditorAssetUtility.SetReference(hands, "heldStone", MonsterShapeBuilder.CreateHeldStone(hands.RightHand));
        }

        MonsterEffectReceiver receiver = player.AddComponent<MonsterEffectReceiver>();
        EditorAssetUtility.SetReference(receiver, "health", player.GetComponent<PlayerHealth>());
        EditorAssetUtility.SetReference(receiver, "movement", player.GetComponent<PlayerMovement>());
        EditorAssetUtility.SetReference(receiver, "lantern", lantern);
        EditorAssetUtility.SetReference(receiver, "interactor", player.GetComponent<PlayerInteractor>());

        // 8) 서버 역할 연결
        EditorAssetUtility.SetReferenceArray(director, "realMonsters", realViews);
        EditorAssetUtility.SetReferenceArray(director, "fakePool", fakes.ToArray());
        EditorAssetUtility.SetReferenceArray(director, "fakeSpots", fakeSpots);
        EditorAssetUtility.SetReferenceArray(director, "dropPool", drops);
        int[] monsterRegions = new int[monsters.Length];
        for (int i = 0; i < monsters.Length; i++)
        {
            monsterRegions[i] = monsters[i].region;
        }
        SetIntArray(director, "monsterRegions", fakeSpotRegions != null ? monsterRegions : new int[0]); // 한 지역 맵이면 비워 둔다
        SetIntArray(director, "fakeSpotRegions", fakeSpotRegions ?? new int[0]);
        EditorAssetUtility.SetReference(director, "rewards", Object.FindFirstObjectByType<RewardAuthority>());
        EditorAssetUtility.SetReference(director, "hallucination", Object.FindFirstObjectByType<HallucinationAuthority>());
        EditorAssetUtility.SetReference(director, "localReceiver", receiver);
        EditorAssetUtility.SetReference(director, "localMovement", player.GetComponent<PlayerMovement>());
        EditorAssetUtility.SetReference(director, "localHealth", player.GetComponent<PlayerHealth>());
        EditorAssetUtility.SetReference(director, "projectiles", projectiles);

        // 9) HUD 글자
        BuildHud(hud, receiver, thrower, lantern, twoHand);

        // 10) E키 후보 목록을 다시 모은다 (보상 시스템이 모은 것 + 돌무더기·흉내 상자·돈 주머니). 꺼진 것도 포함.
        PlayerInteractor interactor = player.GetComponent<PlayerInteractor>();
        if (interactor != null)
        {
            Interactable[] all = Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            EditorAssetUtility.SetReferenceArray(interactor, "candidates", all);
        }
        return director;
    }

    // ---------------------------------------------------------------- 꺼진 옛 화로

    private const float BrazierLightIntensity = 2.2f; // 붙은 불빛 세기 (동굴 큰 방을 은은하게 밝힌다)
    private const float BrazierLightRange = 9f;

    // 쇠 화로(FireBuilder.BuildBrazier, 봉화와 같은 모양)를 땅에 세우고 FireBrazier를 붙인다.
    // 꺼진 동안: 검은 숯과 그을린 장작만 보인다 ("불을 붙일 수 있는 화로"로 읽힌다).
    // 붙은 뒤: 불꽃·불티·연기·불빛과 달아오른 숯이 켜진다.
    private static FireBrazier CreateFireBrazier(string name, Transform parent, Vector3 groundPoint, float yaw,
        TestMapMaterials materials, MonsterDirector director)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(groundPoint, Quaternion.Euler(0f, yaw, 0f));
        FireBuilder.BuildBrazier(root.transform, Vector3.zero, materials, BrazierLightIntensity, BrazierLightRange);

        Transform fire = root.transform.Find("Brazier/Fire");
        List<GameObject> litParts = new List<GameObject>();
        List<GameObject> coldParts = new List<GameObject>();
        Material charcoal = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Prop_Charcoal",
            TestMapMaterials.HexColor("#2A2522"), 0.05f, null);
        if (fire != null)
        {
            // 자식을 먼저 모은다 (돌면서 복사본을 같은 부모에 넣으면 목록이 바뀌어서)
            Transform[] children = new Transform[fire.childCount];
            for (int i = 0; i < children.Length; i++)
            {
                children[i] = fire.GetChild(i);
            }
            for (int i = 0; i < children.Length; i++)
            {
                Transform child = children[i];
                string partName = child.name;
                if (partName == "Flame" || partName == "FlameWisps" || partName == "Smoke" || partName == "FireLight")
                {
                    litParts.Add(child.gameObject);
                    continue;
                }
                MeshRenderer renderer = child.GetComponent<MeshRenderer>();
                if (partName == "Coal" && renderer != null && renderer.sharedMaterial == materials.ember)
                {
                    // 달아오른 숯은 불이 붙었을 때만. 꺼진 동안은 같은 자리에 검은 숯을 둬서 숯 바닥에 빈 곳이 없게 한다.
                    litParts.Add(child.gameObject);
                    GameObject cold = Object.Instantiate(child.gameObject, fire);
                    cold.name = "ColdCoal";
                    cold.GetComponent<MeshRenderer>().sharedMaterial = charcoal;
                    coldParts.Add(cold);
                }
            }
        }

        // 불꽃 가운데: 무리가 날아드는 곳, 손을 뻗는 곳
        Transform firePoint = Group("FirePoint", root.transform);
        firePoint.localPosition = new Vector3(0f, 0.85f, 0f);

        // 무릎보다 높은 쇠 화로라 사람을 막는다 (CLAUDE.md 11번: 구조물은 안 뚫림)
        BoxCollider body = root.AddComponent<BoxCollider>();
        body.center = new Vector3(0f, 0.3f, 0f);
        body.size = new Vector3(1.2f, 0.6f, 1.2f);

        FireBrazier brazier = root.AddComponent<FireBrazier>();
        EditorAssetUtility.SetReference(brazier, "director", director);
        EditorAssetUtility.SetReferenceArray(brazier, "fireParts", litParts.ToArray());
        EditorAssetUtility.SetReferenceArray(brazier, "coldParts", coldParts.ToArray());
        EditorAssetUtility.SetReference(brazier, "firePoint", firePoint);
        SetFloat(brazier, "interactRange", 1.9f); // 화로 지름(1.2m)만큼 넉넉히
        for (int i = 0; i < litParts.Count; i++)
        {
            litParts[i].SetActive(false); // 처음엔 꺼진 화로
        }
        return brazier;
    }

    // ---------------------------------------------------------------- 손에 든 랜턴

    // 카메라 자식으로 랜턴(손잡이 고리·유리·불꽃·철 기둥)과 그것을 쥔 왼손, 그림자 없는 점 조명을 만든다.
    // 1인칭 화면 왼쪽 아래에 몸통까지 보이고, 우클릭하면 머리 위 앞으로 올라간다 (LanternRaise).
    // 짜임:  HeldLantern (손잡이 자리, 카메라 기준으로 움직임)
    //          ├ GripHand (왼손, 손잡이 꼭대기를 쥠. LanternRaise가 어깨 쪽으로 돌림)
    //          └ LanternBody (기준점 = 손잡이 꼭대기. HeldLanternSwing이 늘 아래로 매달리게 돌림)
    //               └ 손잡이 고리, 위·아래 판, 유리, 기둥 4개, 불꽃, 불빛
    private const float LanternHandleTop = 0.155f; // 랜턴 가운데에서 손잡이 고리 꼭대기까지 (고리 가운데 0.11 + 반지름 0.045)

    private static LanternRaise BuildHeldLantern(GameObject player)
    {
        Transform cameraTransform = Camera.main.transform;
        Transform lanternRoot = new GameObject("HeldLantern").transform;
        lanternRoot.SetParent(cameraTransform, false);
        lanternRoot.localPosition = new Vector3(-0.2f, -0.26f, 0.62f); // LanternRaise.loweredOffset과 같게

        Transform body = new GameObject("LanternBody").transform;
        body.SetParent(lanternRoot, false);
        body.localPosition = new Vector3(0f, LanternHandleTop, 0f);
        body.gameObject.AddComponent<HeldLanternSwing>();
        // 몸통 조각은 "랜턴 가운데" 기준으로 적고, 기준점(손잡이 꼭대기)만큼 내려서 붙인다
        Vector3 down = new Vector3(0f, -LanternHandleTop, 0f);

        Material metal = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/Monsters", "LanternMetal",
            TestMapMaterials.HexColor("#3E3832"), 0.35f, null);
        Material glass = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/Monsters", "LanternGlass",
            TestMapMaterials.HexColor("#C9B79A"), 0.6f, null);
        // 불 켜진 유리: 안쪽 불빛이 은은하게 비친 따뜻한 색. 빛남은 약하게 (번쩍임·블룸이 생기지 않을 만큼)
        Material litGlass = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/Monsters", "LanternGlassLit",
            TestMapMaterials.HexColor("#E3C28E"), 0.6f, null);
        litGlass.EnableKeyword("_EMISSION");
        litGlass.SetColor("_EmissionColor", TestMapMaterials.HexColor("#5C3A18"));
        Material flame = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/Monsters", "LanternFlame",
            TestMapMaterials.HexColor("#F2C27A"), 0f, null);
        // 불꽃은 스스로 빛나 보이게 (고정 밝기, 일렁임 없음)
        flame.EnableKeyword("_EMISSION");
        flame.SetColor("_EmissionColor", TestMapMaterials.HexColor("#B8742E"));

        Mesh frame = ProceduralMeshLibrary.GetRoundedBox("RBox_LanternFrame", new Vector3(0.1f, 0.02f, 0.1f), 0.01f, 2);
        Mesh cage = ProceduralMeshLibrary.GetRoundedBox("RBox_LanternGlass", new Vector3(0.08f, 0.12f, 0.08f), 0.015f, 2);
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Moth", 0, 0.08f, 57);
        Mesh handle = ProceduralMeshLibrary.GetTorus("Torus_LanternHandle", 0.045f, 0.006f, 12, 6);
        Part("Base", body, frame, metal, down + new Vector3(0f, -0.07f, 0f), Vector3.zero, Vector3.one);
        Part("Top", body, frame, metal, down + new Vector3(0f, 0.07f, 0f), Vector3.zero, Vector3.one);
        GameObject glassObject = Part("Glass", body, cage, litGlass, down, Vector3.zero, Vector3.one);
        Part("Handle", body, handle, metal, down + new Vector3(0f, 0.11f, 0f), new Vector3(90f, 0f, 0f), Vector3.one);
        GameObject flameObject = Part("Flame", body, lump, flame, down + new Vector3(0f, -0.01f, 0f), Vector3.zero, new Vector3(0.018f, 0.035f, 0.018f));
        // 네 모서리 철 기둥: 유리 상자 둘레에 세워 "등잔 틀"로 읽히게 한다 (기둥이 없으면 위아래 판만 떠 보였다)
        Mesh post = ProceduralMeshLibrary.GetRoundedBox("RBox_LanternPost", new Vector3(0.012f, 0.14f, 0.012f), 0.004f, 1);
        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
            {
                Part("Post", body, post, metal, down + new Vector3(x * 0.043f, 0f, z * 0.043f), Vector3.zero, Vector3.one);
            }
        }
        // 손잡이를 쥔 왼손 (1인칭 손과 같은 모양). 자리와 방향은 LanternRaise가 매 프레임 정한다.
        Transform gripHand = MaskCrewCharacterBuilder.BuildLanternGripHand(lanternRoot, new Vector3(0f, LanternHandleTop, 0f), -1f);
        foreach (MeshRenderer renderer in lanternRoot.GetComponentsInChildren<MeshRenderer>())
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 내 화면 앞 소품: 그림자는 비용만 든다
        }

        GameObject lightObject = new GameObject("LanternLight");
        lightObject.transform.SetParent(body, false);
        lightObject.transform.localPosition = down; // 불빛은 유리 가운데에서
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = TestMapMaterials.HexColor("#FFC27A"); // 따뜻한 등유 불빛 (동굴 지역의 랜턴 색과 같게)
        light.range = 11f;
        light.intensity = 3.6f;
        light.shadows = LightShadows.None; // 점 조명 그림자는 방향 6개를 따로 그려서 비싸다 (CLAUDE.md 1번)

        LanternRaise lantern = player.AddComponent<LanternRaise>();
        EditorAssetUtility.SetReference(lantern, "heldLantern", lanternRoot);
        EditorAssetUtility.SetReference(lantern, "lanternLight", light);
        EditorAssetUtility.SetReference(lantern, "flameRenderer", flameObject.GetComponent<MeshRenderer>());
        EditorAssetUtility.SetReference(lantern, "gripHand", gripHand);
        EditorAssetUtility.SetReference(lantern, "glassRenderer", glassObject.GetComponent<MeshRenderer>());
        EditorAssetUtility.SetReference(lantern, "litGlass", litGlass);
        EditorAssetUtility.SetReference(lantern, "unlitGlass", glass);
        EditorAssetUtility.SetReference(lantern, "movement", player.GetComponent<PlayerMovement>());
        EditorAssetUtility.SetReference(lantern, "health", player.GetComponent<PlayerHealth>());
        // 지역 랜턴(동굴·던전에서 켜지는 불빛)이 이미 붙어 있으면 연결한다. 빛먹이가 불을 끄면 그 불빛도 같이 꺼진다.
        FirstPersonHands hands = Object.FindFirstObjectByType<FirstPersonHands>(FindObjectsInactive.Include);
        if (hands != null)
        {
            EditorAssetUtility.SetReference(lantern, "hands", hands);
        }
        CrewLantern regionLantern = player.GetComponentInChildren<CrewLantern>(true);
        if (regionLantern != null)
        {
            EditorAssetUtility.SetReference(lantern, "regionLantern", regionLantern);
        }
        return lantern;
    }

    // ---------------------------------------------------------------- HUD

    private static void BuildHud(Transform hud, MonsterEffectReceiver receiver, StoneThrower thrower, LanternRaise lantern, TwoHandState twoHand)
    {
        GameObject noticeObject = new GameObject("MonsterNotice", typeof(RectTransform));
        noticeObject.transform.SetParent(hud, false);

        // 안내: 화면 가운데 조금 아래 (E 안내·상자 금액보다 위). 따뜻한 흰색, 그림자
        // 화면 가운데(조준점) 위 200px, 두 줄까지. 아래쪽 안내 띠(상호작용 190, 상자 내용 250, 가방 안내 320~368)와
        // 위쪽 띠(목표 12~44, 네트워크 48~76), 오른쪽 가운데 길잡이 화살표와 겹치지 않는 자리다.
        Text notice = CreateText("NoticeText", noticeObject.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(1100f, 90f), 32, TextAnchor.MiddleCenter);
        notice.horizontalOverflow = HorizontalWrapMode.Wrap;
        notice.verticalOverflow = VerticalWrapMode.Truncate;
        notice.resizeTextForBestFit = true; // 긴 번역도 칸 안에 들어가게 줄여 쓴다 (CLAUDE.md 11번: 잘리면 안 된다)
        notice.resizeTextMinSize = 20;
        notice.resizeTextMaxSize = 32;
        notice.color = TestMapMaterials.HexColor("#F2D8A7"); // 따뜻한 모래빛: 눈에 띄지만 번쩍이지 않게
        notice.color = TestMapMaterials.HexColor("#F3E6CC");
        // 돌 개수 글자는 두지 않는다: 개수는 왼쪽 아래 가방 카드와 아래 단축키 칸(HotbarView)에 보인다
        // (테스트 지적 2026-12-13: "돌의 갯수는 왼쪽 아래에 있으니 중앙에 표시할 필요는 없고")

        MonsterNoticeView view = noticeObject.AddComponent<MonsterNoticeView>();
        EditorAssetUtility.SetReference(view, "receiver", receiver);
        EditorAssetUtility.SetReference(view, "thrower", thrower);
        EditorAssetUtility.SetReference(view, "lantern", lantern);
        EditorAssetUtility.SetReference(view, "noticeText", notice);
        MoneyGainFeedback moneyFeedback = hud.GetComponentInChildren<MoneyGainFeedback>(true);
        if (moneyFeedback != null)
        {
            EditorAssetUtility.SetReference(view, "moneyFeedback", moneyFeedback); // 털리면 골드 숫자가 붉게
        }
        BuildHotbar(hud, thrower, lantern, twoHand);
    }

    // 화면 아래 가운데 손 칸 둘: 왼쪽 둥근 "R" = 랜턴(왼손), 오른쪽 "1" = 던지는 돌(오른손). 돌은 칸 1에서 골라 들었을 때만 던진다 (HotbarView).
    // 가방 창과 같은 천 판·가죽 테두리 모양 (BagWindowBuilder). 시안: art-mock/hand-slots/hand-slots-v3.png.
    // 자리: 아래 가운데 y 20, 칸 크기 80. 가방 카드(왼쪽 아래 x 30~430)와 조작 안내(y 186)와 겹치지 않는다.
    private static void BuildHotbar(Transform hud, StoneThrower thrower, LanternRaise lantern, TwoHandState twoHand)
    {
        // 칸 여섯: 0 = 랜턴(R, 둥근 칸), 1 = 돌(1), 2~5 = 도구(가진 것만 2번부터, 없으면 빈 주머니)
        const float slotSize = 72f;
        const float gap = 10f;
        const int slotCount = 6;
        GameObject root = new GameObject("Hotbar", typeof(RectTransform));
        root.transform.SetParent(hud, false);
        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0f);
        rootRect.anchorMax = new Vector2(0.5f, 0f);
        rootRect.pivot = new Vector2(0.5f, 0f);
        rootRect.anchoredPosition = new Vector2(0f, 20f);
        rootRect.sizeDelta = new Vector2(slotSize * slotCount + gap * (slotCount - 1), slotSize + 28f);

        Image[] slots = new Image[slotCount];
        Image[] icons = new Image[slotCount];
        Text[] keys = new Text[slotCount];
        Text[] labels = new Text[2];
        string[] iconNames = { HudSprites.BagLantern, HudSprites.Stone, null, null, null, null };
        string[] slotNames = { "LanternSlot", "StoneSlot", "ToolSlot2", "ToolSlot3", "ToolSlot4", "ToolSlot5" };
        for (int i = 0; i < slotCount; i++)
        {
            // 가죽 테두리(바깥, 가만히) + 몸통(색이 바뀌고 올라오는 칸). 몸통만 HotbarView가 움직인다.
            GameObject edge = BagWindowBuilder.MakeSliced(slotNames[i] + "Edge", root.transform, HudSprites.BagPanel, BagWindowBuilder.LeatherDark, false);
            RectTransform edgeRect = edge.GetComponent<RectTransform>();
            edgeRect.anchorMin = Vector2.zero;
            edgeRect.anchorMax = Vector2.zero;
            edgeRect.pivot = Vector2.zero;
            edgeRect.anchoredPosition = new Vector2(i * (slotSize + gap), 0f);
            edgeRect.sizeDelta = new Vector2(slotSize, slotSize);

            GameObject body = BagWindowBuilder.MakeSliced(slotNames[i], edge.transform, HudSprites.BagPanel, BagWindowBuilder.ClothColor, false);
            BagWindowBuilder.Inset(body, 4f);
            slots[i] = body.GetComponent<Image>();
            GameObject shade = BagWindowBuilder.MakeSliced("Shade", body.transform, HudSprites.BagSlotShade, Color.white, false);
            BagWindowBuilder.Inset(shade, 4f);
            GameObject stitch = BagWindowBuilder.MakeStitch("Stitch", body.transform, BagWindowBuilder.StitchLight);
            BagWindowBuilder.Inset(stitch, 5f);

            // 도구 칸(2~5)의 그림은 HotbarView가 가진 도구에 맞춰 채운다 (처음에는 꺼 둔다)
            GameObject icon = BagWindowBuilder.MakeImage("Icon", body.transform, iconNames[i], Color.white, false);
            icon.GetComponent<Image>().preserveAspect = true;
            icon.GetComponent<Image>().enabled = iconNames[i] != null;
            BagWindowBuilder.Inset(icon, 13f);
            icons[i] = icon.GetComponent<Image>();

            // 왼쪽 위 키 이름
            RectTransform bodyRect = body.GetComponent<RectTransform>();
            keys[i] = CreateText("Key", bodyRect, new Vector2(0f, 1f), new Vector2(7f, -3f), new Vector2(30f, 26f), 22, TextAnchor.UpperLeft);
            keys[i].color = TestMapMaterials.HexColor("#F3E6CC");

            // 칸 위 글자: 어느 손인지 (왼손 · 랜턴 / 오른손 · 돌). 도구 칸에는 쓰지 않는다.
            if (i < 2)
            {
                labels[i] = CreateText("HandLabel", root.transform, new Vector2(0f, 0f),
                    new Vector2(i * (slotSize + gap) - 14f, slotSize + 4f), new Vector2(slotSize + 28f, 24f), 18, TextAnchor.LowerCenter);
                labels[i].color = TestMapMaterials.HexColor("#F3E6CC");
                labels[i].resizeTextForBestFit = true;
                labels[i].resizeTextMinSize = 12;
                labels[i].resizeTextMaxSize = 18;
            }
        }
        // 오른쪽 아래 개수 글자: 돌 칸, 도구 칸마다
        Text count = CreateText("Count", slots[1].transform, new Vector2(1f, 0f), new Vector2(-6f, 2f), new Vector2(44f, 28f), 24, TextAnchor.LowerRight);
        count.color = TestMapMaterials.HexColor("#F3E6CC");
        Text[] toolCounts = new Text[slotCount - 2];
        for (int i = 2; i < slotCount; i++)
        {
            toolCounts[i - 2] = CreateText("Count", slots[i].transform, new Vector2(1f, 0f), new Vector2(-6f, 2f), new Vector2(44f, 28f), 24, TextAnchor.LowerRight);
            toolCounts[i - 2].color = TestMapMaterials.HexColor("#F3E6CC");
        }

        // 두 손 동작 중 안내: 칸 글자 위에 띄운다
        Text banner = CreateText("TwoHandBanner", root.transform, new Vector2(0.5f, 0f), new Vector2(0f, slotSize + 34f), new Vector2(360f, 36f), 26, TextAnchor.MiddleCenter);
        banner.color = TestMapMaterials.HexColor("#F3E6CC");
        banner.resizeTextForBestFit = true;
        banner.resizeTextMinSize = 16;
        banner.resizeTextMaxSize = 26;
        banner.gameObject.AddComponent<LocalizedText>().SetKey("hands.twoHand");
        banner.gameObject.SetActive(false);

        HotbarView view = root.AddComponent<HotbarView>();
        EditorAssetUtility.SetReference(view, "thrower", thrower);
        EditorAssetUtility.SetReference(view, "lantern", lantern);
        EditorAssetUtility.SetReference(view, "twoHand", twoHand);
        EditorAssetUtility.SetReference(view, "lanternSlot", slots[0]);
        EditorAssetUtility.SetReference(view, "stoneSlot", slots[1]);
        EditorAssetUtility.SetReference(view, "lanternIcon", icons[0]);
        EditorAssetUtility.SetReference(view, "stoneIcon", icons[1]);
        EditorAssetUtility.SetReference(view, "lanternKeyText", keys[0]);
        EditorAssetUtility.SetReference(view, "stoneKeyText", keys[1]);
        EditorAssetUtility.SetReference(view, "stoneCountText", count);
        EditorAssetUtility.SetReference(view, "lanternLabel", labels[0]);
        EditorAssetUtility.SetReference(view, "stoneLabel", labels[1]);
        EditorAssetUtility.SetReference(view, "twoHandBanner", banner);
        EditorAssetUtility.SetReference(view, "inventory", thrower.GetComponent<PlayerInventory>());
        EditorAssetUtility.SetReferenceArray(view, "toolSlots", new[] { slots[2], slots[3], slots[4], slots[5] });
        EditorAssetUtility.SetReferenceArray(view, "toolIcons", new[] { icons[2], icons[3], icons[4], icons[5] });
        EditorAssetUtility.SetReferenceArray(view, "toolKeyTexts", new[] { keys[2], keys[3], keys[4], keys[5] });
        EditorAssetUtility.SetReferenceArray(view, "toolCountTexts", toolCounts);
    }

    private static Text CreateText(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, TextAnchor alignment)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Text text = textObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // HudStyle이 나중에 게임 글꼴로 바꾼다
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.raycastTarget = false; // 클릭을 받지 않는 글자는 꺼야 UI 검사 비용이 줄어든다
        Shadow shadow = textObject.AddComponent<Shadow>();
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    // ---------------------------------------------------------------- 도우미

    private static Transform Group(string name, Transform parent)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        return group;
    }

    private static GameObject Part(string name, Transform parent, Mesh mesh, Material material, Vector3 localPosition, Vector3 euler, Vector3 scale)
    {
        GameObject part = NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, Quaternion.Euler(euler), scale, local: true);
        part.layer = IgnoreRaycastLayer;
        return part;
    }

    private static void SetIntArray(Object component, string fieldName, int[] values)
    {
        SerializedObject serialized = new SerializedObject(component);
        SerializedProperty property = serialized.FindProperty(fieldName);
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).intValue = values[i];
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetFloat(Object component, string fieldName, float value)
    {
        UnityEditor.SerializedObject serialized = new UnityEditor.SerializedObject(component);
        serialized.FindProperty(fieldName).floatValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetInt(Object component, string fieldName, int value)
    {
        SerializedObject serialized = new SerializedObject(component);
        serialized.FindProperty(fieldName).intValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
