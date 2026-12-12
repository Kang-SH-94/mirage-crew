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

        public MonsterPlacement(MonsterKind kind, Vector3 position, float yaw)
        {
            this.kind = kind;
            this.position = position;
            this.yaw = yaw;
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
        // 빛먹이 떼: 다리 건너 북서쪽 숲 그늘 (실제로는 동굴에 둔다. 여기서는 시험용)
        new TestSpot(MonsterKind.LightEaters, new Vector2(-15f, 19f), 0f),
        // 수호 석상: 언덕 상자(21.5, -6)를 지킨다. 언덕 아래 남동쪽 받침돌.
        new TestSpot(MonsterKind.WatcherStatue, new Vector2(25f, -13f), 320f),
        // 흉내 상자: 다리 건너 북동쪽 숲, 진짜 상자(9, 26)에서 조금 떨어진 곳. 둘 중 하나가 가짜.
        new TestSpot(MonsterKind.MimicChest, new Vector2(15f, 23.5f), 235f),
    };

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
        for (int i = 0; i < TestMapFakeSpots.Length; i++)
        {
            spots.Add(new NatureDecorator.ClearSpot(TestMapFakeSpots[i], 1.2f));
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
        return Build(materials, world, player, hud, monsters, piles, fakeSpots);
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
    /// </summary>
    public static MonsterDirector Build(TestMapMaterials materials, Transform world, GameObject player, Transform hud,
        MonsterPlacement[] monsters, Vector3[] stonePiles, Vector3[] fakeSpotPositions)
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
            MonsterView view = MonsterShapeBuilder.Create(placement.kind, placement.kind + "_" + (i + 1), realRoot, materials);
            view.transform.SetPositionAndRotation(placement.position, Quaternion.Euler(0f, placement.yaw, 0f));
            realViews[i] = view;
            if (placement.kind == MonsterKind.WatcherStatue)
            {
                // 받침돌은 지형 장식이라 World 아래에 둔다 (석상이 떠나도 제자리에 남는다)
                MonsterShapeBuilder.CreateStatuePlinth(world, placement.position + Vector3.down * 0.18f, placement.yaw, materials);
                // 석상은 받침돌 위에 서 있다가, 처음 움직일 때 땅으로 내려온다 (두뇌가 땅 높이를 따라간다)
            }
            if (placement.kind == MonsterKind.MimicChest)
            {
                MimicChestInteraction interaction = view.gameObject.AddComponent<MimicChestInteraction>();
                EditorAssetUtility.SetReference(interaction, "director", director);
                EditorAssetUtility.SetReference(interaction, "view", view);
                SetInt(interaction, "monsterId", i);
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
            pouch.SetActive(false);
        }

        // 5) 돌무더기
        Transform pileRoot = Group("StonePiles", system);
        for (int i = 0; i < stonePiles.Length; i++)
        {
            GameObject pile = MonsterShapeBuilder.CreateStonePile("StonePile_" + (i + 1), pileRoot, stonePiles[i], materials, 300 + i);
            pile.AddComponent<StonePile>();
        }

        // 6) 날아가는 돌 풀
        Transform stoneRoot = Group("StoneProjectiles", system);
        Transform[] thrownStones = new Transform[ThrownStonePoolSize];
        for (int i = 0; i < thrownStones.Length; i++)
        {
            thrownStones[i] = MonsterShapeBuilder.CreateThrownStone(stoneRoot, materials, i);
        }
        StoneProjectilePool projectiles = stoneRoot.gameObject.AddComponent<StoneProjectilePool>();
        EditorAssetUtility.SetReferenceArray(projectiles, "stones", thrownStones);

        // 7) 플레이어 도구
        LanternRaise lantern = BuildHeldLantern(player);
        StoneThrower thrower = player.AddComponent<StoneThrower>();
        EditorAssetUtility.SetReference(thrower, "aimCamera", Camera.main.transform);
        EditorAssetUtility.SetReference(thrower, "director", director);
        EditorAssetUtility.SetReference(thrower, "projectiles", projectiles);
        EditorAssetUtility.SetReference(thrower, "health", player.GetComponent<PlayerHealth>());
        EditorAssetUtility.SetReference(thrower, "interactor", player.GetComponent<PlayerInteractor>());
        EditorAssetUtility.SetReference(thrower, "movement", player.GetComponent<PlayerMovement>());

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
        EditorAssetUtility.SetReference(director, "rewards", Object.FindFirstObjectByType<RewardAuthority>());
        EditorAssetUtility.SetReference(director, "hallucination", Object.FindFirstObjectByType<HallucinationAuthority>());
        EditorAssetUtility.SetReference(director, "localReceiver", receiver);
        EditorAssetUtility.SetReference(director, "localMovement", player.GetComponent<PlayerMovement>());
        EditorAssetUtility.SetReference(director, "localHealth", player.GetComponent<PlayerHealth>());
        EditorAssetUtility.SetReference(director, "projectiles", projectiles);

        // 9) HUD 글자
        BuildHud(hud, receiver, thrower, lantern);

        // 10) E키 후보 목록을 다시 모은다 (보상 시스템이 모은 것 + 돌무더기·흉내 상자·돈 주머니). 꺼진 것도 포함.
        PlayerInteractor interactor = player.GetComponent<PlayerInteractor>();
        if (interactor != null)
        {
            Interactable[] all = Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            EditorAssetUtility.SetReferenceArray(interactor, "candidates", all);
        }
        return director;
    }

    // ---------------------------------------------------------------- 손에 든 랜턴

    // 카메라 자식으로 작은 랜턴(나무 손잡이·유리·불꽃)과 그림자 없는 점 조명을 만든다.
    // 1인칭 화면 오른쪽 아래에 보이고, 우클릭하면 머리 위 앞으로 올라간다 (LanternRaise).
    private static LanternRaise BuildHeldLantern(GameObject player)
    {
        Transform cameraTransform = Camera.main.transform;
        Transform lanternRoot = new GameObject("HeldLantern").transform;
        lanternRoot.SetParent(cameraTransform, false);
        lanternRoot.localPosition = new Vector3(0.3f, -0.38f, 0.55f);

        Material metal = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/Monsters", "LanternMetal",
            TestMapMaterials.HexColor("#3E3832"), 0.35f, null);
        Material glass = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/Monsters", "LanternGlass",
            TestMapMaterials.HexColor("#C9B79A"), 0.6f, null);
        Material flame = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/Monsters", "LanternFlame",
            TestMapMaterials.HexColor("#F2C27A"), 0f, null);
        // 불꽃은 스스로 빛나 보이게 (고정 밝기, 일렁임 없음)
        flame.EnableKeyword("_EMISSION");
        flame.SetColor("_EmissionColor", TestMapMaterials.HexColor("#B8742E"));

        Mesh frame = ProceduralMeshLibrary.GetRoundedBox("RBox_LanternFrame", new Vector3(0.1f, 0.02f, 0.1f), 0.01f, 2);
        Mesh cage = ProceduralMeshLibrary.GetRoundedBox("RBox_LanternGlass", new Vector3(0.08f, 0.12f, 0.08f), 0.015f, 2);
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Moth", 0, 0.08f, 57);
        Mesh handle = ProceduralMeshLibrary.GetTorus("Torus_LanternHandle", 0.045f, 0.006f, 12, 6);
        Part("Base", lanternRoot, frame, metal, new Vector3(0f, -0.07f, 0f), Vector3.zero, Vector3.one);
        Part("Top", lanternRoot, frame, metal, new Vector3(0f, 0.07f, 0f), Vector3.zero, Vector3.one);
        Part("Glass", lanternRoot, cage, glass, Vector3.zero, Vector3.zero, Vector3.one);
        Part("Handle", lanternRoot, handle, metal, new Vector3(0f, 0.11f, 0f), new Vector3(90f, 0f, 0f), Vector3.one);
        GameObject flameObject = Part("Flame", lanternRoot, lump, flame, new Vector3(0f, -0.01f, 0f), Vector3.zero, new Vector3(0.018f, 0.035f, 0.018f));
        foreach (MeshRenderer renderer in lanternRoot.GetComponentsInChildren<MeshRenderer>())
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 내 화면 앞 소품: 그림자는 비용만 든다
        }

        GameObject lightObject = new GameObject("LanternLight");
        lightObject.transform.SetParent(lanternRoot, false);
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = TestMapMaterials.HexColor("#FFC27A"); // 따뜻한 등유 불빛 (동굴 지역의 랜턴 색과 같게)
        light.range = 7f;
        light.intensity = 1.6f;
        light.shadows = LightShadows.None; // 점 조명 그림자는 방향 6개를 따로 그려서 비싸다 (CLAUDE.md 1번)

        LanternRaise lantern = player.AddComponent<LanternRaise>();
        EditorAssetUtility.SetReference(lantern, "heldLantern", lanternRoot);
        EditorAssetUtility.SetReference(lantern, "lanternLight", light);
        EditorAssetUtility.SetReference(lantern, "flameRenderer", flameObject.GetComponent<MeshRenderer>());
        EditorAssetUtility.SetReference(lantern, "movement", player.GetComponent<PlayerMovement>());
        EditorAssetUtility.SetReference(lantern, "health", player.GetComponent<PlayerHealth>());
        return lantern;
    }

    // ---------------------------------------------------------------- HUD

    private static void BuildHud(Transform hud, MonsterEffectReceiver receiver, StoneThrower thrower, LanternRaise lantern)
    {
        GameObject noticeObject = new GameObject("MonsterNotice", typeof(RectTransform));
        noticeObject.transform.SetParent(hud, false);

        // 안내: 화면 가운데 조금 아래 (E 안내·상자 금액보다 위). 따뜻한 흰색, 그림자
        Text notice = CreateText("NoticeText", noticeObject.transform, new Vector2(0.5f, 0f), new Vector2(0f, 310f), new Vector2(1100f, 50f), 32, TextAnchor.MiddleCenter);
        notice.color = TestMapMaterials.HexColor("#F3E6CC");
        // 돌 개수: 오른쪽 아래
        Text stones = CreateText("StoneCountText", noticeObject.transform, new Vector2(1f, 0f), new Vector2(-40f, 40f), new Vector2(300f, 44f), 30, TextAnchor.LowerRight);
        stones.color = TestMapMaterials.HexColor("#E8DCC4");

        MonsterNoticeView view = noticeObject.AddComponent<MonsterNoticeView>();
        EditorAssetUtility.SetReference(view, "receiver", receiver);
        EditorAssetUtility.SetReference(view, "thrower", thrower);
        EditorAssetUtility.SetReference(view, "lantern", lantern);
        EditorAssetUtility.SetReference(view, "noticeText", notice);
        EditorAssetUtility.SetReference(view, "stoneText", stones);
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

    private static void SetInt(Object component, string fieldName, int value)
    {
        SerializedObject serialized = new SerializedObject(component);
        serialized.FindProperty(fieldName).intValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
