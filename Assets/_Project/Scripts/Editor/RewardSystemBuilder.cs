// =============================================================================
// RewardSystemBuilder.cs  (에디터 전용)
// 역할: 테스트 맵에 보상 시스템을 만든다.
//       보상 서버 역할(RewardSystem), 상자 3개, 무거운 유물 2개, 캠프의 유물 깔개,
//       플레이어의 상호작용(E키)·손 자세, 화면(E 안내, 진행 막대, 상자 금액 알림, 판 끝 결과 화면).
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder가 불러 쓴다.
//
// 크기 기준 (CLAUDE.md 11번, 캐릭터 키 약 2m):
//   상자: 폭 0.8m, 높이 0.55m (무릎~허벅지). 뚜껑 경첩은 뒤쪽.
//   유물(흙 항아리): 높이 0.5m, 폭 0.46m. 양옆 손잡이를 두 손으로 잡는다.
// 모든 물건은 땅에 1~2cm 묻고, 밑동에 작은 돌을 두어 떠 보이지 않게 한다.
// =============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class RewardSystemBuilder
{
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Map/Props"; // 지역과 상관없는 소품 (예전 파스텔 색이 다시 쓰이지 않게 새 폴더)
    private const int IgnoreRaycastLayer = 2;
    private const int ResultsSortingOrder = 30; // HUD(0)·안내 글자보다 위, 가방 창(40)·옵션(100)보다 아래

    // 상자 자리와 방향(앞면이 보는 쪽, 도). 앞면은 사람이 오는 길 쪽을 본다.
    private static readonly Vector2[] ChestPositions =
    {
        new Vector2(7f, -21.5f),        // 캠프 근처, 길에서 조금 벗어난 풀밭 (처음 열어 보라고)
        new Vector2(21.5f, -6f),        // 언덕 꼭대기 옆
        new Vector2(9f, 26f),           // 다리 건너 북동쪽 숲
    };
    private static readonly float[] ChestYaws = { 270f, 225f, 250f };

    // 무거운 유물 자리. 캠프까지 먼 곳에 둬서 "누가 들고 오나"가 보이게 한다.
    private static readonly Vector2[] RelicPositions =
    {
        new Vector2(-22f, -13f),        // 서쪽 들판 (바위 계단 너머)
        // 다리 건너 북동쪽 숲 깊숙이 (흉내 상자·보물상자 너머). 예전 자리(-11.5, 21.5)는 다리를 건너 출구로 가는 길
        // 바로 옆이라 건너자마자 보였다 (2026-12-13 테스트 지적: "유물이 너무 빨리 발견된다").
        // 길 끝(-9, 31)에서 34m 떨어진 숲 덩어리(21, 18) 뒤라 길에서는 나무에 가려 안 보이고, 일부러 숲을 뒤져야 찾는다.
        // 들고 오려면 숲을 빠져나와 밧줄 다리를 안고 건너야 한다.
        new Vector2(25f, 22f),
    };

    // 캠프 안 유물 깔개 자리 (캠프 가운데 기준). 여기 안 놓아도 캠프 안이면 되지만, 어디에 두는지 알려 주는 표시.
    private static readonly Vector2 RelicMatOffset = new Vector2(1.0f, -4.2f);

    /// <summary>나무·풀을 비워 둘 자리. 자연물보다 먼저 정해야 해서 따로 꺼내 준다.</summary>
    public static List<NatureDecorator.ClearSpot> GetClearSpots()
    {
        List<NatureDecorator.ClearSpot> spots = new List<NatureDecorator.ClearSpot>();
        for (int i = 0; i < ChestPositions.Length; i++)
        {
            spots.Add(new NatureDecorator.ClearSpot(ChestPositions[i], 2.4f)); // 큰 보물상자(폭 1.7m)와 서는 자리까지 비운다
        }
        for (int i = 0; i < RelicPositions.Length; i++)
        {
            spots.Add(new NatureDecorator.ClearSpot(RelicPositions[i], 1.6f));
        }
        return spots;
    }

    /// <summary>
    /// 상자·유물·캠프 자리 묶음. 테스트 맵은 기본 자리(위 숫자들)를 쓰고,
    /// 지역별 테스트 씬(동굴·던전·유적)은 상자·유물 없이 캠프(입구) 자리만 넘긴다.
    /// </summary>
    public class RewardSiteLayout
    {
        public Vector3 campCenter;                                  // 유물을 가져다 놓는 캠프 가운데 (월드)
        public float campRadius = 6f;
        public Vector2[] chestPositions = new Vector2[0];           // (x, z)
        public float[] chestYaws = new float[0];
        public Vector2[] relicPositions = new Vector2[0];
        public bool buildRelicMat;                                  // 캠프에 유물 깔개를 놓을지
        public System.Func<float, float, float> groundHeight;      // (x, z) → 땅 높이
    }

    // 지금 만들고 있는 자리 묶음의 땅 높이 (GroundedPosition이 쓴다). Build 동안만 의미가 있다.
    private static System.Func<float, float, float> currentGroundHeight = TestMapLayout.GetSurfaceHeight;

    /// <summary>테스트 맵의 기본 자리 (캠프, 상자 3개, 유물 2개).</summary>
    public static RewardSiteLayout TestMapLayoutSites()
    {
        Vector2 camp = TestMapLayout.CampCenter;
        return new RewardSiteLayout
        {
            campCenter = new Vector3(camp.x, TestMapLayout.GetSurfaceHeight(camp.x, camp.y), camp.y),
            campRadius = TestMapLayout.CampRadius,
            chestPositions = ChestPositions,
            chestYaws = ChestYaws,
            relicPositions = RelicPositions,
            buildRelicMat = true,
            groundHeight = TestMapLayout.GetSurfaceHeight,
        };
    }

    /// <summary>
    /// 보상 시스템 전체를 만들고 연결한다. 플레이어와 HUD를 만든 뒤에 부른다.
    /// realTreasures: 진짜 보물들 (번호를 0부터 붙인다). treasureKinds: 같은 순서의 보물 종류.
    /// </summary>
    public static void Build(TestMapMaterials materials, Transform world, GameObject player, Transform hud, TreasurePickup[] realTreasures, LootKind[] treasureKinds)
    {
        Build(materials, world, player, hud, realTreasures, treasureKinds, TestMapLayoutSites());
    }

    /// <summary>자리 묶음(layout)을 받아 만드는 판. 지역별 테스트 씬이 쓴다.</summary>
    public static void Build(TestMapMaterials materials, Transform world, GameObject player, Transform hud, TreasurePickup[] realTreasures, LootKind[] treasureKinds,
        RewardSiteLayout layout)
    {
        currentGroundHeight = layout.groundHeight ?? TestMapLayout.GetSurfaceHeight; // ?? = 비어 있으면 오른쪽 값

        // ---- 서버 역할 ----
        GameObject systemObject = new GameObject("RewardSystem");
        RewardAuthority authority = systemObject.AddComponent<RewardAuthority>();

        Transform campCenter = new GameObject("CampDeliveryCenter").transform;
        campCenter.SetParent(systemObject.transform, false);
        campCenter.position = layout.campCenter;

        // 보물마다 종류(옛 동전, 주머니 등)를 서버 역할에 알려 준다. 값어치는 종류로 정해진다.
        SetEnumArray(authority, "pickupKinds", treasureKinds, realTreasures.Length);
        SetInt(authority, "chestCount", layout.chestPositions.Length);
        SetInt(authority, "relicCount", layout.relicPositions.Length);
        // 유물 번호별 종류 (가면 조각, 석판, 우상 머리, 별자리 원반이 돌아가며). 서버 역할과 모양이 같은 규칙을 쓴다.
        SetRelicKinds(authority, layout.relicPositions.Length);
        EditorAssetUtility.SetReference(authority, "hallucination", Object.FindFirstObjectByType<HallucinationAuthority>());
        RelicVaultGate vaultGate = systemObject.AddComponent<RelicVaultGate>(); // 조각 진행 안내 + 숨은 보물방 (방은 맵 쪽이 연결)
        EditorAssetUtility.SetReference(vaultGate, "rewards", authority);
        SetFloat(authority, "campRadius", layout.campRadius);
        EditorAssetUtility.SetReference(authority, "campCenter", campCenter);
        EditorAssetUtility.SetReference(authority, "localWallet", player.GetComponent<PlayerWallet>());

        // ---- 보물: 번호와 서버 연결 ----
        for (int i = 0; i < realTreasures.Length; i++)
        {
            SetInt(realTreasures[i], "pickupId", i);
            EditorAssetUtility.SetReference(realTreasures[i], "authority", authority);
        }

        // ---- 플레이어의 상호작용 (화면 안내가 이걸 연결하므로 먼저 붙인다) ----
        PlayerInteractor interactor = player.AddComponent<PlayerInteractor>();

        // ---- 화면: E 안내, 상자 금액 알림, 판 끝 결과 ----
        RunResultsView resultsView = BuildHudParts(hud, interactor, authority);
        EditorAssetUtility.SetReference(authority, "resultsView", resultsView);

        // 비밀 의뢰 (2명 이상일 때 사람마다 하나씩 몰래). 오른쪽 위 골드 아래에 내 의뢰 한 줄
        ContractSystemBuilder.Build(systemObject, authority, hud);
        MirageRoleBuilder.Build(systemObject, authority, hud, player); // 4명 이상 판의 숨은 신기루 역할
        // 누구나 쓰는 방해 행동 "몰래 배낭 뒤지기" (2명 이상 판에서만 생긴다: 남의 대원이 있어야 한다)
        PickpocketAuthority pickpocket = systemObject.AddComponent<PickpocketAuthority>();
        EditorAssetUtility.SetReference(pickpocket, "rewards", authority);
        // 멀티에서 죽어도 끝이 아니다: 쓰러진 대원의 배낭을 뒤질 수 있다 (시체 뒤지기 서버 역할)
        CorpseLootAuthority corpseLoot = systemObject.AddComponent<CorpseLootAuthority>();
        EditorAssetUtility.SetReference(corpseLoot, "rewards", authority);
        // 오래 머물면 손해: 짙어지는 신기루 + 가라앉는 보물 (시간 제한·피해 없는 약한 압박)
        RegionLingerPressure linger = systemObject.AddComponent<RegionLingerPressure>();
        EditorAssetUtility.SetReference(linger, "rewards", authority);

        // 개발용: F11 = 판 끝내기(결과 화면). 탈출 기능이 생기면 그쪽에서 EndRun을 부른다.
        RewardDebugTools debugTools = systemObject.AddComponent<RewardDebugTools>();
        EditorAssetUtility.SetReference(debugTools, "authority", authority);
        EditorAssetUtility.SetReference(debugTools, "resultsView", resultsView);

        // ---- 심리전 도구가 세우는 신호(신호탄·위조 표식) ----
        BuildSignals(world, authority, materials);

        // ---- 상자와 유물 ----
        Transform rewards = new GameObject("Rewards").transform;
        rewards.SetParent(world, false);
        Material relicClay = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Map_RelicClay",
            TestMapMaterials.HexColor("#9C7660"), 0.08f, ProceduralTextureLibrary.GetGrain()); // 구운 흙빛 (우상 송곳니)
        // 유물 전용 재질: 닳은 사암빛 돌과 푸르게 녹슨 청동 (고대 유적 물건으로 읽히게)
        RelicShapeBuilder.RelicMaterials relicMaterials = new RelicShapeBuilder.RelicMaterials
        {
            clay = relicClay,
            stone = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Map_RelicStone",
                TestMapMaterials.HexColor("#A99C84"), 0.1f, ProceduralTextureLibrary.GetGrain()),
            bronze = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Map_RelicBronze",
                TestMapMaterials.HexColor("#6E8F7C"), 0.35f, ProceduralTextureLibrary.GetGrain()),
        };

        for (int i = 0; i < layout.chestPositions.Length; i++)
        {
            BuildChest(rewards, i, layout.chestPositions[i], layout.chestYaws[i], materials, authority);
        }
        for (int i = 0; i < layout.relicPositions.Length; i++)
        {
            BuildRelic(rewards, i, layout.relicPositions[i], i * 47f + 15f, materials, relicMaterials, authority);
        }
        if (layout.buildRelicMat)
        {
            BuildRelicMat(rewards, new Vector2(layout.campCenter.x, layout.campCenter.z) + RelicMatOffset, materials);
        }

        // ---- 플레이어: 손 자세, 짐 안는 자리, 상호작용 후보 (상자·유물을 다 만든 뒤에) ----
        SetupPlayer(player, interactor);
    }

    // ---------------------------------------------------------------- 상자

    private static void BuildChest(Transform parent, int chestId, Vector2 position, float yaw,
        TestMapMaterials materials, RewardAuthority authority)
    {
        // 상자 종류마다 크기가 다르다 (테스트 지적: 상자가 너무 작아 안 보인다, 물건마다 크기가 달라야 한다).
        // 모양은 기본 크기(폭 0.8m)로 만들고 Body를 통째로 키운다 → 벽·띠·뚜껑 비율이 같이 커진다.
        ChestSize chestSize = ChestSizeForIndex(chestId);
        float size = ChestScale(chestSize);

        GameObject chest = new GameObject("Chest_" + (chestId + 1) + "_" + chestSize);
        chest.transform.SetParent(parent, false);
        // 상자 바닥 안쪽으로 땅이 솟아 보이지 않게, 상자 발자국 안의 "가장 높은" 땅에 맞춘다 (테스트 지적: 열면 속에 땅이 보였다).
        // 낮은 쪽은 아래로 두껍게 내린 받침(Base)이 땅 속까지 이어져 떠 보이지 않는다.
        chest.transform.SetPositionAndRotation(HighestGroundPosition(position, 0.4f * size), Quaternion.Euler(0f, yaw, 0f));

        // 겉모습을 모두 담는 묶음. 크기는 여기서만 키운다
        Transform body = new GameObject("Body").transform;
        body.SetParent(chest.transform, false);
        body.localScale = Vector3.one * size;

        // 겉껍데기(벽·바닥·철띠·뚜껑)는 흉내 상자도 똑같이 쓴다 → 한 곳(BuildChestShell)에서 만든다
        Transform lid = BuildChestShell(body, materials);
        const float wall = ChestWall;
        // 깔개: 상자 바닥에 깐 천 한 장 (물건이 상하지 않게). 예전엔 매끈한 덩어리 하나라 무엇인지 알 수 없었다 (테스트 지적).
        // 바닥 전체를 덮는 얇은 천 + 앞·뒤 가장자리를 말아 올린 두 줄 → 위에서 봐도 "천을 깐 상자 속"으로 읽힌다.
        const float beddingTop = 0.068f; // 바닥판 윗면(0.05) + 어둠 판(0.06~0.07) 바로 위
        CampPropBuilder.BuildClothSheet(body, "Bedding", new Vector3(0f, beddingTop, 0f), Quaternion.identity,
            0.8f - wall * 2.4f, 0.5f - wall * 2.6f, 0f, materials.tentCanvas, chestId + 51);
        Mesh fold = RegionMeshKit.Cylinder(0.022f, 0.02f, 0.62f, 7);
        for (int edge = -1; edge <= 1; edge += 2)
        {
            // 말린 천 가장자리: 벽 안쪽에 붙어 누운 가는 원기둥 (원기둥은 +Y로 서 있어 Z축으로 90도 눕히면 +X에서 -X로 뻗는다)
            NatureDecorator.CreateMeshObject("BeddingFold", body, fold, materials.tentCanvas,
                new Vector3(0.31f, beddingTop + 0.018f, edge * (0.25f - wall - 0.026f)), Quaternion.Euler(0f, 0f, 90f), Vector3.one, local: true);
        }
        // 내용물: 깔개 위에 놓인 동전 탑 세 개 + 흩어진 동전 + 작은 가죽 주머니 (모두 바닥에 놓여 있다).
        // 모든 상자가 똑같은 모양이라 금액(숨은 정보)은 드러나지 않는다.
        // 연 사람이 손을 넣어 꺼내는 순간 사라지고(RewardChest), 남이 연 상자도 빈 깔개만 남는다 → "빈 상자"가 한눈에 보인다.
        Transform contents = new GameObject("Contents").transform;
        contents.SetParent(body, false);
        contents.localPosition = new Vector3(0f, beddingTop + 0.002f, 0f);
        // 동전은 상자만큼 커지면 이상하다. 상자가 2배여도 동전은 약 1.4배(제곱근)만 커지게 되돌린다
        contents.localScale = Vector3.one / Mathf.Sqrt(size);
        Mesh coin = NatureMeshLibrary.GetTaperedCylinder("Taper_Coin", 0.045f, 0.045f, 0.012f, 12);
        Vector3[] stackSpots = { new Vector3(-0.17f, 0f, -0.04f), new Vector3(-0.07f, 0f, 0.05f), new Vector3(0.03f, 0f, -0.06f) };
        int[] stackHeights = { 5, 3, 4 };
        for (int s = 0; s < stackSpots.Length; s++)
        {
            for (int level = 0; level < stackHeights[s]; level++)
            {
                // 한 닢씩 조금 엇갈리게 쌓아 손으로 쌓은 동전 탑처럼
                Vector3 jitter = new Vector3((level % 2) * 0.004f, level * 0.012f, ((level + s) % 3) * 0.003f);
                NatureDecorator.CreateMeshObject("Coin", contents, coin, materials.treasure, stackSpots[s] + jitter,
                    Quaternion.Euler(0f, level * 37f, 0f), Vector3.one, local: true);
            }
        }
        Vector3[] looseSpots = { new Vector3(0.1f, 0f, 0.08f), new Vector3(-0.22f, 0f, 0.09f), new Vector3(0.12f, 0f, -0.1f), new Vector3(-0.12f, 0f, -0.1f) };
        for (int i = 0; i < looseSpots.Length; i++)
        {
            NatureDecorator.CreateMeshObject("Coin", contents, coin, materials.treasure, looseSpots[i],
                Quaternion.Euler(i % 2 == 0 ? 3f : -2f, i * 71f, 0f), Vector3.one, local: true);
        }
        // 가죽 돈주머니 (끈으로 졸라맨 입구, 주름, 매듭, 솔기 — PouchBuilder). 바닥이 눌려 깔개에 앉아 있다
        PouchBuilder.Build(contents, "CoinPouch", new Vector3(0.23f, 0f, 0.01f), 0.075f, 6f,
            LootShapeBuilder.LeatherMaterial(), materials.plankDark, materials.rope, materials.tentCanvas);
        Transform grip = CreatePoint("Grip", lid, new Vector3(0f, 0.05f, 0.5f));
        Transform inside = CreatePoint("Inside", body, new Vector3(0f, 0.25f, 0.05f));
        // 서는 자리: 상자 앞면에서 약 0.7m 앞 (상자가 커져도 몸이 상자에 닿지 않고 손이 뚜껑에 닿게)
        Transform standPoint = CreatePoint("StandPoint", chest.transform, new Vector3(0f, 0f, 0.25f * size + 0.7f));

        // 밑동의 작은 돌 (땅에 놓인 느낌)
        AddGroundStones(body, materials, 0.45f, 0.3f, chestId * 7 + 3);

        // 사람이 부딪히는 충돌체 (뚜껑 포함 높이)
        BoxCollider solid = chest.AddComponent<BoxCollider>();
        solid.center = new Vector3(0f, 0.25f, 0f) * size;
        solid.size = new Vector3(0.82f, 0.5f, 0.52f) * size;

        RewardChest component = chest.AddComponent<RewardChest>();
        SetInt(component, "chestId", chestId);
        // 큰 상자는 가운데까지 멀어지므로 상호작용 거리도 늘린다 (기본 1.6m)
        SetFloat(component, "interactRange", 1.6f + (size - 1f) * 0.6f);
        EditorAssetUtility.SetReference(component, "authority", authority);
        EditorAssetUtility.SetReference(component, "lid", lid);
        EditorAssetUtility.SetReference(component, "grip", grip);
        EditorAssetUtility.SetReference(component, "inside", inside);
        EditorAssetUtility.SetReference(component, "standPoint", standPoint);
        EditorAssetUtility.SetReference(component, "contents", contents.gameObject);
    }


    // 상자 벽 두께 (m, 기본 크기 기준)
    private const float ChestWall = 0.045f;

    /// <summary>
    /// 상자 겉껍데기: 속이 빈 몸통(바닥·벽·받침·속 어둠) + 철띠 + 뚜껑(경첩 Lid)을 만들고 Lid를 돌려준다.
    /// 진짜 상자(BuildChest)와 흉내 상자(MonsterShapeBuilder)가 같이 쓴다. 두 상자가 조금이라도 다르면
    /// 플레이어가 겉모습으로 흉내 상자를 가려낼 수 있어서, 모양 숫자는 이 함수 한 곳에만 둔다.
    /// body: 기본 크기(폭 0.8m) 기준 좌표의 묶음. 크기는 body.localScale로 키운다.
    /// </summary>
    public static Transform BuildChestShell(Transform body, TestMapMaterials materials)
    {
        // 몸통: 속이 빈 나무 상자 (바닥 + 벽 네 장). 예전엔 꽉 찬 덩어리라 뚜껑을 열면 의자처럼 보였다.
        // 크기: 폭 0.8 x 높이 0.42 x 깊이 0.5, 벽 두께 0.045. 안쪽은 어두운 색이라 열었을 때 "속"이 보인다.
        const float wall = ChestWall;
        // 바닥: 두께 5cm 판 + 그 아래로 땅속까지 내려가는 받침 (비탈에서도 밑이 뜨지 않게)
        Mesh floor = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestFloor", new Vector3(0.8f, 0.05f, 0.5f), 0.015f, 2);
        Mesh baseBlock = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestBase", new Vector3(0.78f, 0.25f, 0.48f), 0.01f, 1);
        Mesh frontBack = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestWallLong", new Vector3(0.8f, 0.4f, wall), 0.012f, 2);
        Mesh side = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestWallShort", new Vector3(wall, 0.4f, 0.5f - wall * 2f), 0.012f, 2);
        Mesh innerShade = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestInside", new Vector3(0.8f - wall * 2.2f, 0.02f, 0.5f - wall * 2.2f), 0.005f, 1);
        AddPart("Floor", body, floor, materials.crateWood, new Vector3(0f, 0.025f, 0f));
        AddPart("Base", body, baseBlock, materials.plankDark, new Vector3(0f, -0.125f, 0f));
        AddPart("WallFront", body, frontBack, materials.crateWood, new Vector3(0f, 0.21f, 0.25f - wall * 0.5f));
        AddPart("WallBack", body, frontBack, materials.crateWood, new Vector3(0f, 0.21f, -0.25f + wall * 0.5f));
        AddPart("WallLeft", body, side, materials.crateWood, new Vector3(-0.4f + wall * 0.5f, 0.21f, 0f));
        AddPart("WallRight", body, side, materials.crateWood, new Vector3(0.4f - wall * 0.5f, 0.21f, 0f));
        // 바닥 안쪽 어둠 (그림자 지는 속)
        AddPart("InsideShade", body, innerShade, materials.trapHole, new Vector3(0f, 0.06f, 0f));
        // 철띠: 양옆에 세로로 두른 띠 (앞·뒤·아래 세 조각)
        Mesh bandCore = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestBandRim", new Vector3(0.05f, 0.03f, 0.52f), 0.008f, 1);
        // 띠는 벽 바깥에만 붙는 얇은 판 두 장(앞·뒤)과 아래 한 장으로 만든다 → 속을 가리지 않는다
        Mesh bandFace = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestBandFace", new Vector3(0.05f, 0.43f, 0.012f), 0.004f, 1);
        for (int sideIndex = -1; sideIndex <= 1; sideIndex += 2)
        {
            float x = sideIndex * 0.28f;
            AddPart("BandFront", body, bandFace, materials.plankDark, new Vector3(x, 0.21f, 0.256f));
            AddPart("BandBack", body, bandFace, materials.plankDark, new Vector3(x, 0.21f, -0.256f));
            AddPart("BandBottom", body, bandCore, materials.plankDark, new Vector3(x, 0.012f, 0f));
        }

        AddChestWear(body, materials);

        // 뚜껑: 경첩(Lid)이 뒤쪽 위 모서리에 있고, 뚜껑 모양은 그 앞으로 뻗는다.
        // 얇은 판(0.05) + 가운데가 조금 솟은 덧판(둥근 뚜껑 느낌) → 열면 "젖혀진 뚜껑"으로 읽힌다 (예전 0.13 두께는 등받이처럼 보였다)
        Transform lid = new GameObject("Lid").transform;
        lid.SetParent(body, false);
        lid.localPosition = new Vector3(0f, 0.42f, -0.25f);
        Mesh lidMesh = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestLidThin", new Vector3(0.82f, 0.05f, 0.52f), 0.015f, 2);
        Mesh lidCrown = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestLidCrown", new Vector3(0.78f, 0.04f, 0.36f), 0.018f, 2);
        Mesh lidBand = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestLidBandThin", new Vector3(0.05f, 0.1f, 0.53f), 0.012f, 2);
        Mesh latch = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestLatch", new Vector3(0.1f, 0.12f, 0.03f), 0.01f, 2);
        AddPart("LidBoard", lid, lidMesh, materials.crateWood, new Vector3(0f, 0.025f, 0.26f));
        AddPart("LidCrown", lid, lidCrown, materials.crateWood, new Vector3(0f, 0.06f, 0.26f));
        AddPart("LidBandLeft", lid, lidBand, materials.plankDark, new Vector3(-0.28f, 0.045f, 0.26f));
        AddPart("LidBandRight", lid, lidBand, materials.plankDark, new Vector3(0.28f, 0.045f, 0.26f));
        // 걸쇠: 뚜껑 앞 끝에서 앞벽 바깥으로 내려오는 쇠판. 예전엔 금색이라 열면 뚜껑 안쪽에 금 덩어리가 붙어 보였다 (테스트 지적).
        // 쇠 색으로 두고 앞벽 바깥면(뚜껑 앞 끝 0.52보다 바깥)에 붙여, 열었을 때 뚜껑 바깥(위)쪽에만 보이게 한다.
        AddPart("Latch", lid, latch, materials.plankDark, new Vector3(0f, -0.03f, 0.535f));
        AddLidWear(lid, materials);

        return lid;
    }

    // 낡은 몸통 (테스트 지적: "상자 표면이 너무 말끔하다"): 널빤지 이음 틈, 모서리 쇠 덧대기와 못, 긁힌 자국, 찌그러진 띠.
    // 진짜 상자와 흉내 상자가 함께 쓰므로 무늬는 늘 같은 자리에 둔다 (상자마다 다르면 흉내 상자를 가려낼 단서가 된다).
    // 작은 조각은 그림자를 끈다 (그림자 비용만 들고 보이지 않는다). 흙·돌은 붙이지 않는다 (흉내 상자는 움직인다).
    private static void AddChestWear(Transform body, TestMapMaterials materials)
    {
        Mesh seam = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestSeam", new Vector3(1f, 1f, 1f), 0.002f, 1);
        Mesh cornerCap = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestCornerCap", new Vector3(0.07f, 0.42f, 0.07f), 0.008f, 1);
        Mesh nail = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestNail", new Vector3(0.016f, 0.016f, 0.008f), 0.004f, 1);
        // 널빤지 이음 틈: 앞·뒤 벽에 가로 두 줄, 옆벽에 한 줄 (벽 겉면에서 1mm 바깥, 어두운 홈)
        float[] seamHeights = { 0.15f, 0.29f };
        for (int i = 0; i < seamHeights.Length; i++)
        {
            for (int face = -1; face <= 1; face += 2)
            {
                Small("PlankSeam", body, seam, materials.trapHole, new Vector3(0f, seamHeights[i], face * 0.2505f), Vector3.zero, new Vector3(0.78f, 0.008f, 0.002f));
            }
        }
        for (int face = -1; face <= 1; face += 2)
        {
            Small("PlankSeam", body, seam, materials.trapHole, new Vector3(face * 0.4005f, 0.22f, 0f), Vector3.zero, new Vector3(0.002f, 0.008f, 0.48f));
        }
        // 모서리 쇠 덧대기: 네 세로 모서리를 감싼 쇠 + 위·아래 못 두 개씩
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 corner = new Vector3(sx * 0.39f, 0.21f, sz * 0.24f);
                Small("CornerCap", body, cornerCap, materials.plankDark, corner, Vector3.zero, Vector3.one);
                for (int row = -1; row <= 1; row += 2)
                {
                    Small("Nail", body, nail, materials.plankLight, corner + new Vector3(0f, row * 0.15f, sz * 0.036f), Vector3.zero, Vector3.one);
                }
            }
        }
        // 철띠 못: 앞면 띠마다 세 개 (띠 겉면 위)
        for (int sideIndex = -1; sideIndex <= 1; sideIndex += 2)
        {
            for (int row = 0; row < 3; row++)
            {
                Small("Nail", body, nail, materials.plankLight, new Vector3(sideIndex * 0.28f, 0.07f + row * 0.13f, 0.263f), Vector3.zero, Vector3.one);
            }
        }
        // 긁힌 자국: 앞면·옆면에 밝게 벗겨진 가는 선 몇 줄 (나무 결이 드러난 자리)
        Vector4[] scratches =
        {
            new Vector4(-0.12f, 0.22f, 0.13f, 18f), new Vector4(-0.08f, 0.24f, 0.09f, 25f),
            new Vector4(0.12f, 0.1f, 0.16f, -12f), new Vector4(0.06f, 0.34f, 0.07f, 40f),
        };
        for (int i = 0; i < scratches.Length; i++)
        {
            Small("Scratch", body, seam, materials.plankLight, new Vector3(scratches[i].x, scratches[i].y, 0.2508f),
                new Vector3(0f, 0f, scratches[i].w), new Vector3(scratches[i].z, 0.004f, 0.0015f));
        }
        Small("Scratch", body, seam, materials.plankLight, new Vector3(0.4008f, 0.12f, 0.08f), new Vector3(-22f, 0f, 0f), new Vector3(0.0015f, 0.004f, 0.14f));
        // 닳아 벗겨진 아래 모서리: 앞벽 아래쪽 띠 사이가 밝게 닳았다 (자주 끌린 자리)
        Small("WornEdge", body, seam, materials.plankLight, new Vector3(0f, 0.012f, 0.2508f), Vector3.zero, new Vector3(0.46f, 0.014f, 0.0015f));
    }

    // 낡은 뚜껑: 널빤지 틈 두 줄, 긁힘, 띠의 못
    private static void AddLidWear(Transform lid, TestMapMaterials materials)
    {
        Mesh seam = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestSeam", new Vector3(1f, 1f, 1f), 0.002f, 1);
        Mesh nail = ProceduralMeshLibrary.GetRoundedBox("RBox_ChestNail", new Vector3(0.016f, 0.016f, 0.008f), 0.004f, 1);
        for (int i = -1; i <= 1; i += 2)
        {
            // 덧판(Crown, 윗면 y 0.08) 위의 앞뒤 방향 이음 틈
            Small("LidSeam", lid, seam, materials.trapHole, new Vector3(i * 0.13f, 0.0805f, 0.26f), Vector3.zero, new Vector3(0.008f, 0.002f, 0.34f));
        }
        Small("LidScratch", lid, seam, materials.plankLight, new Vector3(0.05f, 0.081f, 0.3f), new Vector3(0f, 30f, 0f), new Vector3(0.16f, 0.0015f, 0.004f));
        Small("LidScratch", lid, seam, materials.plankLight, new Vector3(-0.08f, 0.081f, 0.2f), new Vector3(0f, -15f, 0f), new Vector3(0.1f, 0.0015f, 0.004f));
        for (int sideIndex = -1; sideIndex <= 1; sideIndex += 2)
        {
            for (int row = 0; row < 3; row++)
            {
                // 띠(LidBand, 윗면 y 0.095) 위의 못
                Small("LidNail", lid, nail, materials.plankLight, new Vector3(sideIndex * 0.28f, 0.097f, 0.08f + row * 0.18f), new Vector3(90f, 0f, 0f), Vector3.one);
            }
        }
    }

    // 작은 장식 조각: 그림자를 끈다
    private static void Small(string name, Transform parent, Mesh mesh, Material material, Vector3 localPosition, Vector3 euler, Vector3 scale)
    {
        GameObject go = NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, Quaternion.Euler(euler), scale, local: true);
        go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // 상자 종류. 작은 궤짝은 흔하고 큰 보물상자는 드물다 (지금은 상자 번호 순서로 돌려 쓴다)
    private enum ChestSize { SmallCrate, Chest, GreatChest }

    /// <summary>보통 상자 배율 (흉내 상자 근처에 진짜 상자가 없을 때 쓰는 기본 크기).</summary>
    public const float MediumChestScale = 1.6f;

    /// <summary>
    /// 흉내 상자가 변장할 크기: 가장 가까운 진짜 상자의 크기를 그대로 따른다 (테스트 지적: 속이려면 상자 모양이 같아야 한다).
    /// 진짜 상자가 작은 궤짝·보통·큰 보물상자 세 크기라, 흉내 상자만 늘 보통 크기면 "크기가 다른 게 가짜"로 외울 수 있다.
    /// 진짜 상자를 먼저 만든 뒤(RewardSystemBuilder.Build) 불러야 한다. 상자가 없으면 보통 크기.
    /// </summary>
    public static float NearestChestScale(Vector3 position)
    {
        RewardChest[] chests = Object.FindObjectsByType<RewardChest>(FindObjectsSortMode.None);
        float best = float.MaxValue;
        float scale = MediumChestScale;
        for (int i = 0; i < chests.Length; i++)
        {
            Transform body = chests[i].transform.Find("Body");
            if (body == null) continue;
            float distance = (chests[i].transform.position - position).sqrMagnitude;
            if (distance < best)
            {
                best = distance;
                scale = body.localScale.x;
            }
        }
        return scale;
    }

    private static ChestSize ChestSizeForIndex(int chestId)
    {
        ChestSize[] order = { ChestSize.Chest, ChestSize.SmallCrate, ChestSize.GreatChest };
        return order[chestId % order.Length];
    }

    // 기본 모양(폭 0.8m)에 곱하는 배율. 캐릭터 키 2.2m 기준: 작은 궤짝 폭 1.0m, 상자 1.3m, 큰 보물상자 1.7m
    private static float ChestScale(ChestSize chestSize)
    {
        switch (chestSize)
        {
            case ChestSize.SmallCrate: return 1.25f;
            case ChestSize.GreatChest: return 2.1f;
            default: return MediumChestScale;
        }
    }

    // ---------------------------------------------------------------- 유물

    // 신호 모양 견본 두 개를 꺼 둔 채로 만들고, 신호를 보여 주는 SignalDisplay에 연결한다.
    private static void BuildSignals(Transform world, RewardAuthority authority, TestMapMaterials m)
    {
        Transform signals = new GameObject("Signals").transform;
        signals.SetParent(world, false);
        Material smoke = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Map_SignalSmoke",
            TestMapMaterials.HexColor("#8C7F74"), 0.05f, ProceduralTextureLibrary.GetGrain());
        GameObject flare = SignalShapeBuilder.BuildFlare(signals, smoke, m.ember, m.boulder, m.trapHole);
        GameObject marker = SignalShapeBuilder.BuildMarker(signals, m.tentCanvas, m.plankDark, m.flagCloth, m.boulder, m.trapHole);
        flare.SetActive(false);
        marker.SetActive(false);

        SignalDisplay display = signals.gameObject.AddComponent<SignalDisplay>();
        EditorAssetUtility.SetReference(display, "rewards", authority);
        EditorAssetUtility.SetReference(display, "flareTemplate", flare);
        EditorAssetUtility.SetReference(display, "markerTemplate", marker);
    }

    private static void BuildRelic(Transform parent, int relicId, Vector2 position, float yaw,
        TestMapMaterials materials, RelicShapeBuilder.RelicMaterials relicMaterials, RewardAuthority authority)
    {
        RelicKind kind = RelicRules.KindForIndex(relicId);
        GameObject relic = new GameObject("Relic_" + (relicId + 1) + "_" + kind);
        relic.transform.SetParent(parent, false);
        relic.transform.SetPositionAndRotation(GroundedPosition(position, 0.2f), Quaternion.Euler(0f, yaw, 0f));

        // 겉모습은 Visual 아래에 모은다 (기준점 = 바닥 가운데). 네 가지 모양은 RelicShapeBuilder가 만든다.
        Transform visual = new GameObject("Visual").transform;
        visual.SetParent(relic.transform, false);
        RelicShapeBuilder.Result shape = RelicShapeBuilder.Build(kind, visual, materials, relicMaterials);

        // 크기 차이: 작은 유물(가방에 들어감)은 작게, 큰 유물(두 팔로 안아야 함)은 크게 만들어 멀리서도 구분되게 한다 (RelicSizeInfo).
        // 모양은 가운데 기준이라 겉모습만 키우고, 놓인 높이·충돌체·손 자리·손 간격을 같은 배율로 맞춘다.
        float sizeScale = RelicSizeInfo.GetWorldScale(kind);
        visual.localScale = Vector3.one * sizeScale;
        shape.restPose.ApplyScale(sizeScale);
        shape.colliderCenter *= sizeScale;
        shape.colliderSize *= sizeScale;
        shape.gripHeight *= sizeScale;
        shape.heldWidth *= sizeScale;
        Transform grip = CreatePoint("Grip", relic.transform, new Vector3(0f, shape.gripHeight, 0f));

        BoxCollider solid = relic.AddComponent<BoxCollider>();
        solid.center = shape.colliderCenter;
        solid.size = shape.colliderSize;

        HeavyRelic component = relic.AddComponent<HeavyRelic>();
        SetInt(component, "relicId", relicId);
        EditorAssetUtility.SetReference(component, "authority", authority);
        EditorAssetUtility.SetReference(component, "grip", grip);
        EditorAssetUtility.SetReference(component, "solidCollider", solid);
        EditorAssetUtility.SetReference(component, "restPose", shape.restPose);
        // 두 손 사이 절반 = 유물 반 폭 + 장갑 두께 절반. 손바닥이 유물 옆면에 딱 닿는다
        // (예전 고정값 0.27은 유물보다 넓어서 손이 허공을 쥐었다).
        SetFloat(component, "gripHalfWidth", shape.heldWidth * 0.5f + 0.03f);

        // 발견되는 자리 (흙더미 / 제단 / 배낭 / 벽감). 유물과 따로 만들어 유물을 들어도 남고, 떠난 흔적을 보인다.
        RelicSpotBuilder.Build(parent, relicId, relic.transform.position, yaw, relic.transform, shape.restPose, materials, relicMaterials);
    }

    // 캠프 안 깔개: 유물을 여기 두면 된다는 표시. 네 귀퉁이를 돌로 눌러 둔다.
    private static void BuildRelicMat(Transform parent, Vector2 position, TestMapMaterials materials)
    {
        GameObject mat = new GameObject("RelicMat");
        mat.transform.SetParent(parent, false);
        mat.transform.SetPositionAndRotation(GroundedPosition(position, 0.9f), Quaternion.Euler(0f, 12f, 0f));

        // 상자 판이 아니라 얇은 천 한 장 (양면, 한쪽 끝 해짐, 잔물결). 땅에서 1.5cm 띄워 땅과 깜빡이며 겹치지 않게 한다
        CampPropBuilder.BuildClothSheet(mat.transform, "Cloth", new Vector3(0f, 0.015f, 0f), Quaternion.identity,
            1.8f, 1.3f, 0f, materials.flagCloth, 41);

        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
            {
                NatureDecorator.CreateMeshObject("CornerStone", mat.transform, stone, materials.boulder,
                    new Vector3(x * 0.85f, 0.03f, z * 0.6f), Quaternion.Euler(0f, x * 30f + z * 50f, 0f), Vector3.one * 0.09f, local: true);
            }
        }
        NatureDecorator.MarkStatic(mat);
    }

    // ---------------------------------------------------------------- 플레이어

    private static void SetupPlayer(GameObject player, PlayerInteractor interactor)
    {
        Transform visual = player.transform.Find("Visual");

        // 손 자세: Visual에 붙이고 팔·다리·몸통을 연결한다 (캐릭터 만들기 도구가 지은 이름)
        CharacterActionPose pose = visual.gameObject.AddComponent<CharacterActionPose>();
        EditorAssetUtility.SetReference(pose, "upperBody", visual.Find("UpperBody"));
        EditorAssetUtility.SetReference(pose, "leftArm", visual.Find("UpperBody/LeftArm"));
        EditorAssetUtility.SetReference(pose, "rightArm", visual.Find("UpperBody/RightArm"));
        EditorAssetUtility.SetReference(pose, "leftLeg", visual.Find("LeftLeg"));
        EditorAssetUtility.SetReference(pose, "rightLeg", visual.Find("RightLeg"));

        // 짐을 안는 자리: 발에서 0.8m 위(항아리 바닥), 몸 앞 0.45m. 플레이어 기준점은 몸 가운데(발 + 1m).
        // 새 체형(약 6등신, 어깨 1.44m, 팔 0.6m)은 몸이 얇아서, 배 앞에 끌어안는 높이로 올렸다.
        Transform carryAnchor = CreatePoint("CarryAnchor", player.transform, new Vector3(0f, -0.2f, 0.45f));

        EditorAssetUtility.SetReference(interactor, "actionPose", pose);
        EditorAssetUtility.SetReference(interactor, "carryAnchor", carryAnchor);

        // 상호작용 후보: 씬의 모든 보석(진짜·가짜 풀 포함), 상자, 유물. 꺼져 있는 것도 포함해 미리 넣어 둔다.
        Interactable[] all = Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        EditorAssetUtility.SetReferenceArray(interactor, "candidates", all);

        // 보물을 손에 들고 관찰·던지는 기능 (필요한 연결은 스스로 찾는다)
        if (player.GetComponent<HeldLoot>() == null)
        {
            player.AddComponent<HeldLoot>();
        }
    }

    // ---------------------------------------------------------------- 화면

    private static RunResultsView BuildHudParts(Transform hud, PlayerInteractor interactor, RewardAuthority authority)
    {
        // E 안내와 진행 막대: 화면 아래 가운데
        // 폭 1100 + 글자가 길면 칸에 맞게 줄어든다(최소 22). 예전엔 폭 600이라 긴 안내가 중간에 잘렸다 (테스트 지적).
        Text promptText = CreateText("InteractPrompt", hud, new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(1100f, 50f), 34, TextAnchor.MiddleCenter);
        promptText.horizontalOverflow = HorizontalWrapMode.Wrap;
        promptText.verticalOverflow = VerticalWrapMode.Truncate;
        promptText.resizeTextForBestFit = true;
        promptText.resizeTextMinSize = 22;
        promptText.resizeTextMaxSize = 34;
        promptText.enabled = false;

        RectTransform barRoot = CreatePanel("InteractProgress", hud, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(320f, 14f),
            new Color(0.14f, 0.11f, 0.09f, 0.55f));
        RectTransform barFill = CreatePanel("Fill", barRoot, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(320f, 14f),
            TestMapMaterials.HexColor("#E9C77B"));
        barFill.pivot = new Vector2(0f, 0.5f); // 왼쪽 기준이라 가로 크기를 늘리면 오른쪽으로 찬다
        barFill.anchoredPosition = Vector2.zero;
        barFill.localScale = new Vector3(0f, 1f, 1f);
        barRoot.gameObject.SetActive(false);

        InteractionPromptView promptView = hud.gameObject.AddComponent<InteractionPromptView>();
        EditorAssetUtility.SetReference(promptView, "interactor", interactor);
        EditorAssetUtility.SetReference(promptView, "promptText", promptText);
        EditorAssetUtility.SetReference(promptView, "progressRoot", barRoot.gameObject);
        EditorAssetUtility.SetReference(promptView, "progressFill", barFill);
        BuildKeyPromptRow(hud, promptView);

        BuildAimIcon(hud, interactor);

        // 상자 금액 알림: E 안내 자리 조금 위. 연 사람에게만 잠깐 뜬다
        Text lootText = CreateText("ChestLootText", hud, new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(700f, 50f), 36, TextAnchor.MiddleCenter);
        lootText.color = TestMapMaterials.HexColor("#F1DDA8");
        // 골드가 늘 때마다: 골드 숫자 강조 + 아래에 "+N 골드" + 짤랑 소리 (모든 획득 공통, MoneyGainFeedback)
        // 자리: 골드 숫자와 같은 줄, 그 왼쪽 (오른쪽 끝에서 280px 왼쪽까지 비운다: 다섯 자리 골드가 1.3배로 커져도 안 닿는다).
        // 골드 아래 줄(약 90~130px)은 개발용 분위기 글자가 쓰고, 위 가운데 목표 글자는 오른쪽 끝에서 약 740px까지라 겹치지 않는다.
        Transform moneyTransform = hud.Find("MoneyText");
        if (moneyTransform != null)
        {
            Text gainText = CreateText("MoneyGainText", hud, new Vector2(1f, 1f), new Vector2(-280f, -34f), new Vector2(320f, 44f), 30, TextAnchor.MiddleRight);
            gainText.color = TestMapMaterials.HexColor("#F1DDA8");
            MoneyGainFeedback gainFeedback = hud.gameObject.AddComponent<MoneyGainFeedback>();
            EditorAssetUtility.SetReference(gainFeedback, "wallet", interactor.GetComponent<PlayerWallet>());
            EditorAssetUtility.SetReference(gainFeedback, "moneyText", moneyTransform.GetComponent<Text>());
            EditorAssetUtility.SetReference(gainFeedback, "gainText", gainText);
        }

        ChestLootPopup lootPopup = hud.gameObject.AddComponent<ChestLootPopup>();
        EditorAssetUtility.SetReference(lootPopup, "authority", authority);
        EditorAssetUtility.SetReference(lootPopup, "lootText", lootText);

        // 판 끝 결과 화면: 가운데. 차분한 어두운 바탕 (눈부시지 않게)
        // 높이 480: 아래쪽에 "기억 조각" 한 줄 자리 (화면 가운데 ±240px라 위·아래 안내 띠와 겹치지 않는다)
        // 결과 화면은 자기 캔버스(그리는 순서 30)에 화면 전체를 거의 가리는 어두운 바탕을 깔고 그 위에 창을 둔다.
        // 왜: 판 끝에 아래쪽 획득 카드·한 줄 알림, 가운데 몬스터·열기 안내가 떠 있어도 결과 글자와 겹쳐 보이지 않게
        // (CLAUDE.md: 화면 글자는 겹치면 안 된다). 가방 창(40)과 Esc 옵션(100)은 그보다 위라 결과 중에도 열 수 있다.
        GameObject resultsLayer = new GameObject("RunResultsLayer", typeof(RectTransform));
        resultsLayer.transform.SetParent(hud, false);
        RectTransform layerRect = resultsLayer.GetComponent<RectTransform>();
        layerRect.anchorMin = Vector2.zero;
        layerRect.anchorMax = Vector2.one;
        layerRect.offsetMin = Vector2.zero;
        layerRect.offsetMax = Vector2.zero;
        Canvas resultsCanvas = resultsLayer.AddComponent<Canvas>();
        resultsCanvas.overrideSorting = true;
        resultsCanvas.sortingOrder = ResultsSortingOrder;
        RectTransform backdrop = CreatePanel("Backdrop", resultsLayer.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
            new Color(0.06f, 0.05f, 0.04f, 0.93f)); // 눈부시지 않은 짙은 흙빛. 뒤 HUD 글자가 비쳐 보이지 않을 만큼 진하게
        backdrop.anchorMin = Vector2.zero;
        backdrop.anchorMax = Vector2.one;
        backdrop.offsetMin = Vector2.zero;
        backdrop.offsetMax = Vector2.zero;
        RectTransform panel = CreatePanel("RunResultsPanel", resultsLayer.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 480f),
            new Color(0.16f, 0.12f, 0.10f, 0.85f));
        Text title = CreateText("Title", panel, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(700f, 56f), 42, TextAnchor.MiddleCenter);
        Text rows = CreateText("Rows", panel, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(700f, 300f), 30, TextAnchor.UpperCenter);
        // 줄 끝에 비밀 의뢰 결과가 붙어 길어질 수 있다: 칸 안에 들어가게 글자를 줄여 쓴다 (잘리거나 겹치면 안 된다)
        rows.resizeTextForBestFit = true;
        rows.resizeTextMinSize = 18;
        rows.resizeTextMaxSize = 30;

        Text carry = CreateText("CarryText", panel, new Vector2(0.5f, 1f), new Vector2(0f, -420f), new Vector2(700f, 40f), 24, TextAnchor.MiddleCenter);
        carry.resizeTextForBestFit = true;
        carry.resizeTextMinSize = 16;
        carry.resizeTextMaxSize = 24;
        carry.color = TestMapMaterials.HexColor("#D9C7A6");

        RunResultsView resultsView = hud.gameObject.AddComponent<RunResultsView>();
        EditorAssetUtility.SetReference(resultsView, "panel", resultsLayer); // 바탕과 창을 함께 켜고 끈다
        // 판 사이에 남는 재화(기억 조각) 기록
        ExpeditionProgressRecorder recorder = hud.gameObject.AddComponent<ExpeditionProgressRecorder>();
        EditorAssetUtility.SetReference(recorder, "resultsView", resultsView);
        EditorAssetUtility.SetReference(recorder, "carryText", carry);
        PlayerWallet wallet = Object.FindFirstObjectByType<PlayerWallet>();
        if (wallet != null)
        {
            EditorAssetUtility.SetReference(recorder, "wallet", wallet);
        }
        EditorAssetUtility.SetReference(resultsView, "titleText", title);
        EditorAssetUtility.SetReference(resultsView, "rowsText", rows);
        resultsLayer.SetActive(false);
        return resultsView;
    }

    private static Text CreateText(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, TextAnchor alignment)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(anchor.x, anchor.y);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Text text = textObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false; // 클릭을 받지 않는 글자는 꺼야 UI 검사 비용이 줄어든다
        Shadow shadow = textObject.AddComponent<Shadow>();
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    // 키 그림 안내 줄: 화면 아래 가운데, 예전 안내 글 자리(아래에서 186~234px). 진행 막대(150~164)와 상자 금액 글(250~)
    // 사이다. 칸 세 개(키 그림 + 동작 글)를 가로로 늘어놓고, 쓰는 칸만 켠다 (InteractionPromptView).
    // 위치 띠 (HUD는 높이 1080 기준): 왼쪽 아래 소지품 칸은 가로 30~520px, 높이 0~266px라 이 줄과 높이가 겹친다.
    //   그래서 가로 폭을 묶는다: 칸 하나 = 키 48 + 사이 10 + 동작 글(28px 글자, 한국어 5자 약 140) ≈ 200px,
    //   세 칸 + 사이 28 x 2 ≈ 656px. 16:10(가로 1728)에서 가운데 864 기준 536~1192px → 소지품 칸 끝(520)과 16px 띈다.
    //   16:9(1920)에서는 632~1288px. 동작 글을 길게 늘리면 이 숫자를 다시 계산한다.
    private static void BuildKeyPromptRow(Transform hud, InteractionPromptView promptView)
    {
        RectTransform row = CreatePanel("KeyPromptRow", hud, new Vector2(0.5f, 0f), new Vector2(0f, 186f), new Vector2(1100f, 48f), new Color(0f, 0f, 0f, 0f));
        HorizontalLayoutGroup rowLayout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        rowLayout.childAlignment = TextAnchor.MiddleCenter;
        rowLayout.spacing = 28f;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = false;

        Sprite panel = HudSprites.Get(HudSprites.Panel);
        Sprite frame = HudSprites.Get(HudSprites.PanelFrame);
        Sprite mouse = HudSprites.Get(HudSprites.MouseLeft);
        Sprite ring = HudSprites.Get(HudSprites.Ring);
        Color capColor = new Color(0.93f, 0.88f, 0.78f, 0.95f);   // 바랜 종이색 키 판
        Color capText = new Color(0.20f, 0.15f, 0.11f);            // 키 이름은 진한 먹색
        Color ringColor = new Color(0.91f, 0.78f, 0.48f, 0.9f);    // 진행 막대와 같은 금빛

        KeyPromptChip[] chips = new KeyPromptChip[3];
        for (int i = 0; i < chips.Length; i++)
        {
            RectTransform chip = CreatePanel("Chip" + i, row, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 48f), new Color(0f, 0f, 0f, 0f));
            HorizontalLayoutGroup chipLayout = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
            chipLayout.childAlignment = TextAnchor.MiddleLeft;
            chipLayout.spacing = 10f;
            chipLayout.childControlWidth = true;
            chipLayout.childControlHeight = true;
            chipLayout.childForceExpandWidth = false;
            chipLayout.childForceExpandHeight = false;

            // 키 자리 48x48: 고리(바깥) + 키 판 또는 마우스 그림
            RectTransform keyArea = CreatePanel("KeyArea", chip, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48f, 48f), new Color(0f, 0f, 0f, 0f));
            LayoutElement keyElement = keyArea.gameObject.AddComponent<LayoutElement>();
            keyElement.preferredWidth = 48f;
            keyElement.preferredHeight = 48f;

            RectTransform ringRect = CreatePanel("HoldRing", keyArea, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50f, 50f), ringColor);
            ringRect.pivot = new Vector2(0.5f, 0.5f);
            Image ringImage = ringRect.GetComponent<Image>();
            ringImage.sprite = ring;
            ringImage.type = Image.Type.Filled;
            ringImage.fillMethod = Image.FillMethod.Radial360;
            ringImage.fillOrigin = (int)Image.Origin360.Top;
            ringImage.fillClockwise = true;

            RectTransform cap = CreatePanel("KeyCap", keyArea, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f), capColor);
            cap.pivot = new Vector2(0.5f, 0.5f);
            Image capImage = cap.GetComponent<Image>();
            capImage.sprite = panel;
            capImage.type = Image.Type.Sliced;
            RectTransform capFrame = CreatePanel("Frame", cap, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f), capText);
            capFrame.pivot = new Vector2(0.5f, 0.5f);
            Image frameImage = capFrame.GetComponent<Image>();
            frameImage.sprite = frame;
            frameImage.type = Image.Type.Sliced;
            Text label = CreateText("Key", cap, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f), 24, TextAnchor.MiddleCenter);
            label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            label.color = capText;
            label.resizeTextForBestFit = true; // "Space"처럼 긴 키 이름은 줄여서 판 안에
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = 24;
            Object.DestroyImmediate(label.GetComponent<Shadow>()); // 밝은 판 위 글자라 그림자가 번져 보인다

            RectTransform mouseRect = CreatePanel("Mouse", keyArea, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f), Color.white);
            mouseRect.pivot = new Vector2(0.5f, 0.5f);
            mouseRect.GetComponent<Image>().sprite = mouse;

            // 길게 누르기 표시: 마우스 그림 아래 금빛 짧은 띠 (KeyPromptChip.Show가 마우스+길게일 때만 켠다)
            RectTransform holdMark = CreatePanel("HoldMark", mouseRect, new Vector2(0.5f, 0f), new Vector2(0f, -3f), new Vector2(30f, 5f), ringColor);
            holdMark.pivot = new Vector2(0.5f, 1f);
            Image holdMarkImage = holdMark.GetComponent<Image>();
            holdMarkImage.sprite = HudSprites.Get(HudSprites.Bar);
            holdMarkImage.type = Image.Type.Sliced;

            // 던지는 호 그림 (돌 던지기 안내에서만 켠다): 마우스 그림 오른쪽, 동작 글 앞
            RectTransform arcRect = CreatePanel("ThrowArc", chip, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f), new Color(1f, 1f, 1f, 1f));
            arcRect.gameObject.AddComponent<LayoutElement>().preferredWidth = 46f;
            arcRect.gameObject.GetComponent<LayoutElement>().preferredHeight = 46f;
            arcRect.gameObject.SetActive(false);
            Image arcImage = arcRect.GetComponent<Image>();
            arcImage.raycastTarget = false;

            Text verb = CreateText("Verb", chip, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 44f), 28, TextAnchor.MiddleLeft);
            verb.horizontalOverflow = HorizontalWrapMode.Overflow;

            KeyPromptChip component = chip.gameObject.AddComponent<KeyPromptChip>();
            EditorAssetUtility.SetReference(component, "keyCap", cap.gameObject);
            EditorAssetUtility.SetReference(component, "keyLabel", label);
            EditorAssetUtility.SetReference(component, "mouseIcon", mouseRect.gameObject);
            EditorAssetUtility.SetReference(component, "mouseHoldMark", holdMark.gameObject);
            EditorAssetUtility.SetReference(component, "holdRing", ringImage);
            EditorAssetUtility.SetReference(component, "verbText", verb);
            EditorAssetUtility.SetReference(component, "throwArc", arcImage);
            chip.gameObject.SetActive(false);
            chips[i] = component;
        }
        EditorAssetUtility.SetReferenceArray(promptView, "chips", chips);
        EditorAssetUtility.SetReference(promptView, "nearArcSprite", HudSprites.Get(HudSprites.ArcNear));
        EditorAssetUtility.SetReference(promptView, "farArcSprite", HudSprites.Get(HudSprites.ArcFar));
    }

    // 화면 한가운데 조준점: 평소 작은 점, 손이 닿는 물건을 보면 손 모양 (AimHandIcon).
    // 1인칭 손은 평소 화면 밖(맨손)이라, "지금 손을 쓸 수 있다"를 여기서 알린다. 그림 파일 없이 둥근 UI 조각으로 만든다 (용량 0).
    private static void BuildAimIcon(Transform hud, PlayerInteractor interactor)
    {
        Sprite round = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"); // Unity 기본 둥근 그림
        Color light = new Color(0.95f, 0.90f, 0.80f, 0.85f); // 밝은 베이지 (눈부시지 않게 반투명)
        Vector2 center = new Vector2(0.5f, 0.5f);

        // 평소 조준점: 가는 십자(+). 예전 둥근 베이지 점은 화면 가운데 떠 있는 "돌"처럼 보였다
        // (테스트 지적 2026-12-13: "돌을 던지지 않을 때도 화면 중앙에 돌이 표시되고 있어"). 둥근 덩어리 대신 선으로 만든다.
        RectTransform dot = CreatePanel("AimDot", hud, center, Vector2.zero, new Vector2(12f, 12f), new Color(0f, 0f, 0f, 0f));
        dot.pivot = center;
        Color crossColor = new Color(0.96f, 0.94f, 0.90f, 0.75f);
        for (int i = 0; i < 2; i++)
        {
            RectTransform bar = CreatePanel(i == 0 ? "CrossH" : "CrossV", dot, center, Vector2.zero,
                i == 0 ? new Vector2(12f, 1.5f) : new Vector2(1.5f, 12f), crossColor);
            bar.pivot = center;
            bar.anchoredPosition = Vector2.zero;
            Outline edge = bar.gameObject.AddComponent<Outline>(); // 밝은 땅 위에서도 보이게 옅은 어두운 테두리
            edge.effectColor = new Color(0.12f, 0.09f, 0.07f, 0.45f);
            edge.effectDistance = new Vector2(1f, -1f);
        }

        // 손 모양: 손바닥 + 손가락 넷 + 엄지. 크기 약 34px. 모든 조각은 hand 아래에 있어서 한 번에 켜고 끈다.
        RectTransform hand = CreatePanel("AimHand", hud, center, Vector2.zero, new Vector2(34f, 34f), new Color(0f, 0f, 0f, 0f));
        hand.pivot = center;
        AddHandPart(hand, "Palm", new Vector2(0f, -6f), new Vector2(20f, 18f), 0f, light, round);
        float[] fingerX = { -7.5f, -2.5f, 2.5f, 7.5f };
        float[] fingerLength = { 13f, 16f, 15f, 12f };
        for (int i = 0; i < fingerX.Length; i++)
        {
            AddHandPart(hand, "Finger" + i, new Vector2(fingerX[i], 4f + fingerLength[i] * 0.3f), new Vector2(5f, fingerLength[i]), 0f, light, round);
        }
        AddHandPart(hand, "Thumb", new Vector2(-12f, -4f), new Vector2(5f, 12f), 40f, light, round);

        AimHandIcon icon = hud.gameObject.AddComponent<AimHandIcon>();
        EditorAssetUtility.SetReference(icon, "interactor", interactor);
        EditorAssetUtility.SetReference(icon, "dot", dot.gameObject);
        EditorAssetUtility.SetReference(icon, "hand", hand.gameObject);
    }

    private static void AddHandPart(RectTransform hand, string name, Vector2 position, Vector2 size, float angle, Color color, Sprite round)
    {
        RectTransform part = CreatePanel(name, hand, new Vector2(0.5f, 0.5f), position, size, color);
        part.pivot = new Vector2(0.5f, 0.5f);
        part.anchoredPosition = position;
        part.localRotation = Quaternion.Euler(0f, 0f, angle);
        MakeRound(part, round);
    }

    // 둥근 그림을 씌우고, 밝은 바닥 위에서도 보이게 옅은 어두운 테두리를 두른다.
    private static void MakeRound(RectTransform rect, Sprite round)
    {
        Image image = rect.GetComponent<Image>();
        image.sprite = round;
        Outline outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.12f, 0.09f, 0.07f, 0.45f);
        outline.effectDistance = new Vector2(1f, -1f);
    }

    private static RectTransform CreatePanel(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
    {
        GameObject panelObject = new GameObject(name, typeof(RectTransform));
        panelObject.transform.SetParent(parent, false);
        RectTransform rect = panelObject.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, anchor.y);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = panelObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    // ---------------------------------------------------------------- 도움 함수

    // 물건 밑면의 네 귀퉁이 중 가장 낮은 땅 높이에 놓고 2cm 묻는다. 비탈에서도 한쪽이 뜨지 않게.
    private static Vector3 GroundedPosition(Vector2 position, float halfSize)
    {
        float lowest = float.MaxValue;
        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
            {
                lowest = Mathf.Min(lowest, currentGroundHeight(position.x + x * halfSize, position.y + z * halfSize));
            }
        }
        return new Vector3(position.x, lowest - 0.02f, position.y);
    }

    // 발자국(반 크기 halfSize) 안 다섯 점 중 가장 높은 땅 - 2cm. 바닥판이 땅 위에 오고, 낮은 쪽 틈은 받침이 메운다.
    private static Vector3 HighestGroundPosition(Vector2 position, float halfSize)
    {
        float highest = currentGroundHeight(position.x, position.y);
        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
            {
                highest = Mathf.Max(highest, currentGroundHeight(position.x + x * halfSize, position.y + z * halfSize));
            }
        }
        return new Vector3(position.x, highest - 0.02f, position.y);
    }

    public static void AddGroundStones(Transform parent, TestMapMaterials materials, float halfWidth, float halfDepth, int seed)
    {
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        System.Random random = new System.Random(seed);
        for (int i = 0; i < 3; i++)
        {
            float x = ((float)random.NextDouble() * 2f - 1f) * halfWidth;
            float z = (random.NextDouble() < 0.5 ? -1f : 1f) * (halfDepth + 0.04f);
            float size = 0.06f + (float)random.NextDouble() * 0.05f;
            NatureDecorator.CreateMeshObject("Stone", parent, stone, materials.boulder,
                new Vector3(x, size * 0.3f, z), Quaternion.Euler(0f, i * 70f, 0f), Vector3.one * size, local: true);
        }
    }

    private static void AddPart(string name, Transform parent, Mesh mesh, Material material, Vector3 localPosition)
    {
        NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, Quaternion.identity, Vector3.one, local: true);
    }

    // 크기(배율)를 주는 판. 공 모양 메시를 납작하게 눌러 깔개·동전 더미로 쓸 때
    private static void AddPart(string name, Transform parent, Mesh mesh, Material material, Vector3 localPosition, Vector3 scale)
    {
        NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, Quaternion.identity, scale, local: true);
    }

    private static Transform CreatePoint(string name, Transform parent, Vector3 localPosition)
    {
        Transform point = new GameObject(name).transform;
        point.SetParent(parent, false);
        point.localPosition = localPosition;
        return point;
    }

    // 열거형 배열 필드를 채운다. 배열 길이는 count로 맞추고, 모자라면 0번 종류로 둔다.
    private static void SetEnumArray(Object component, string fieldName, LootKind[] values, int count)
    {
        var serialized = new SerializedObject(component);
        SerializedProperty array = serialized.FindProperty(fieldName);
        array.arraySize = count;
        for (int i = 0; i < count; i++)
        {
            int value = (values != null && i < values.Length) ? (int)values[i] : 0;
            array.GetArrayElementAtIndex(i).enumValueIndex = value;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // 유물 번호별 종류를 서버 역할의 relicKinds 칸에 적는다.
    private static void SetRelicKinds(Object authority, int count)
    {
        SerializedObject serialized = new SerializedObject(authority);
        SerializedProperty array = serialized.FindProperty("relicKinds");
        array.arraySize = count;
        for (int i = 0; i < count; i++)
        {
            array.GetArrayElementAtIndex(i).enumValueIndex = (int)RelicRules.KindForIndex(i);
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // private [SerializeField] 숫자 칸에 값을 넣는다 (EditorAssetUtility.SetReference의 숫자판)
    private static void SetInt(Object component, string fieldName, int value)
    {
        SerializedObject serialized = new SerializedObject(component);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError("[RewardSystemBuilder] " + component.GetType().Name + "에 " + fieldName + " 칸이 없습니다.");
            return;
        }
        property.intValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetFloat(Object component, string fieldName, float value)
    {
        SerializedObject serialized = new SerializedObject(component);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError("[RewardSystemBuilder] " + component.GetType().Name + "에 " + fieldName + " 칸이 없습니다.");
            return;
        }
        property.floatValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
