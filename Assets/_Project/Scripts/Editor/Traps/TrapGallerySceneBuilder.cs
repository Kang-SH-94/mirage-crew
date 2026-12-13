// =============================================================================
// TrapGallerySceneBuilder.cs  (에디터 전용)
// 역할: 새 함정을 한 줄로 늘어놓은 "함정 전시장" 테스트 씬을 만드는 메뉴.
//       유니티 위쪽 메뉴 "Mirage Crew → Region Test Maps → T Trap Gallery (함정 전시장)".
//       평평한 들판에 곧은 길 하나. 길을 따라 걸으며 함정을 하나씩 밟아 본다.
// 붙이는 곳: 어디에도 붙이지 않는다. 메뉴를 누르면 Assets/_Project/Scenes/Regions/Region_TrapGallery.unity 가 생기고 열린다.
//
// 놓인 순서 (시작점에서 북쪽으로, 10~16m 간격):
//   1 가시 발판 (비교용 기존 함정)  2 이빨 덫  3 굴러오는 바위  4 포자 버섯(+ 터지지 않는 버섯 무리 둘)  5 벽 창
//   혼자서는 "뒤에서 밟으면 앞사람이 맞는" 장면을 볼 수 없으니, 굴러오는 바위·벽 창은 줄·발판을 밟고
//   그대로 걸어 나가 보거나(맞는다), 멈춰 서 보면(안 맞는다) 된다.
// 지켜야 할 것 (CLAUDE.md 4번): 만든 씬은 git에 올리지 않는다(.gitignore: Scenes/Regions/*.unity). 씬 GUID 고정.
//   "저장할까요?" 창을 띄우지 않는다. 빌드 설정에는 넣지 않는다.
// =============================================================================
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TrapGallerySceneBuilder
{
    private const string ScenePath = "Assets/_Project/Scenes/Regions/Region_TrapGallery.unity";
    private const string SceneGuid = "7c1f4e2a9b3d4f60a8e5c2d17b9f0e43"; // 바꾸지 않는다

    private const float PathHalfWidth = 1.5f;
    private const float FieldHalfWidth = 22f;
    private const float FieldLength = 100f;

    // (종류, 길 위 z, 길 가운데에서 옆으로 x)
    private static readonly TrapKind[] Kinds = { TrapKind.SpikePlate, TrapKind.JawTrap, TrapKind.RollingBoulder, TrapKind.SporePuff, TrapKind.SpearWall };
    private static readonly float[] StationZ = { 10f, 22f, 36f, 54f, 68f };
    private static readonly float[] StationX = { 0f, 0.3f, 0f, -0.9f, 0f };

    [MenuItem("Mirage Crew/Region Test Maps/T Trap Gallery (함정 전시장)", priority = 160)]
    private static void BuildMenu()
    {
        if (EditorPlayModeGuard.RefuseWhilePlaying()) return; // Play 중이면 만들지 않고 안내만 (NewScene 오류 방지)
        Build();
    }

    public static void Build()
    {
        if (!TestMapBuilder.IsOnlyGeneratedSceneOpen(ScenePath) && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        EditorAssetUtility.EnsureFolder("Assets/_Project/Scenes/Regions");
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Transform world = new GameObject("World").transform;
        TestMapMaterials materials = TestMapMaterials.CreateOrLoad(RegionStyle.Canyon);

        // 1) 땅: 풀밭 두 장 + 가운데 흙길 (서로 겹치지 않게 나란히 붙인다)
        BuildGround(world, materials);
        Physics.SyncTransforms();

        // 2) 함정 다섯 개
        Transform traps = new GameObject("Traps").transform;
        traps.SetParent(world, false);
        Transform supports = new GameObject("TrapSupports").transform;
        supports.SetParent(world, false);
        Trap[] placed = new Trap[Kinds.Length];
        for (int i = 0; i < Kinds.Length; i++)
        {
            placed[i] = TrapPlacer.Place(Kinds[i], "Trap_" + (i + 1) + "_" + Kinds[i], traps, supports, materials,
                new Vector3(StationX[i], 0f, StationZ[i]), 0f, applyPlacementRules: false); // 전시장은 일부러 한가운데 둔다
        }
        // 함정 아닌 말불버섯 무리 둘: 진짜 포자 버섯과 똑같이 생겼다. 어느 쪽이 터질지 모른다 (외워서 피할 수 없게).
        Transform decor = new GameObject("Decor").transform;
        decor.SetParent(world, false);
        ExtraTrapShapes.BuildDecoyPuffballs(decor, materials, new Vector3(1.2f, 0f, 50.5f), 40f);
        ExtraTrapShapes.BuildDecoyPuffballs(decor, materials, new Vector3(-1.4f, 0f, 58f), 160f);
        TrapEffectsSetup.Build();
        new GameObject("TrapDebugLabels").AddComponent<TrapDebugLabels>(); // F10: 함정 이름표 (개발용)

        // 3) 환각: 진짜 함정이 숨거나 가짜 가시 발판이 생기는 것도 여기서 볼 수 있다 (F8 환각, F9 정답 보기)
        Transform[] fakeTrapSpots = CreateSpots(world, "FakeTrapSpot", new[] { new Vector3(-0.4f, 0f, 16f), new Vector3(0.5f, 0f, 46f), new Vector3(0f, 0f, 78f) });
        Transform[] fakeTreasureSpots = CreateSpots(world, "FakeTreasureSpot", new[] { new Vector3(2.4f, 0f, 28f), new Vector3(-2.6f, 0f, 60f) });
        TestMapBuilder.BuildHallucinationSystem(materials, placed, fakeTrapSpots, fakeTreasureSpots);

        // 4) 플레이어: 길 남쪽 끝에서 북쪽을 보고 선다
        Transform spawnPoint = TestMapBuilder.CreateSpawnPoint(new Vector3(0f, 1.1f, 2f));
        GameObject player = TestMapBuilder.CreatePlayer(spawnPoint);
        player.transform.rotation = Quaternion.identity;
        TestMapBuilder.SetupCamera(player.transform);
        RegionTestSceneBuilder.AddLantern(player.transform);

        // 5) 분위기: 황혼 협곡 한 벌
        RegionLightingSetup.CreateSwitcher(Camera.main, TestMapBuilder.FindSun(),
            new[] { RegionLightingSetup.CreateLook(RegionStyle.Canyon, materials) }, 0, null);

        // 6) HUD, 맞았을 때 효과, 매달림 자세, 보상(보물 없음), 옵션 메뉴
        Transform hud = TestMapBuilder.CreateHud(player);
        DamageFeedbackBuilder.Build(player, Camera.main, hud);
        player.transform.Find("Visual").gameObject.AddComponent<CharacterHangPose>();
        RewardSystemBuilder.RewardSiteLayout sites = new RewardSystemBuilder.RewardSiteLayout
        {
            campCenter = new Vector3(0f, 0f, 2f),
            groundHeight = (x, z) => 0f, // 평평한 들판
        };
        RewardSystemBuilder.Build(materials, world, player, hud, new TreasurePickup[0], new LootKind[0], sites);
        NetworkSetupBuilder.Build(hud);
        OptionsMenuBuilder.Build(hud);
        HudStyle.ApplyFontToAll(hud);

        // 7) 자동 검사: 겹침, 메시 구멍
        OverlapCheck.Run(world);
        MeshHoleCheck.Run(world);

        AssetDatabase.SaveAssets();
        TestMapBuilder.EnsureSceneMetaWithFixedGuid(ScenePath, SceneGuid);
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[함정 전시장] 씬을 만들었습니다: " + ScenePath + "  Play를 누르고 길을 따라 북쪽으로 걸어 보세요.");
    }

    // 땅: 왼쪽 풀밭 | 흙길 | 오른쪽 풀밭. 각 판은 위쪽 면 + 아래 두께가 있는 닫힌 상자 메시라 어느 쪽에서 봐도 구멍이 없다.
    private static void BuildGround(Transform world, TestMapMaterials materials)
    {
        Transform ground = new GameObject("Ground").transform;
        ground.SetParent(world, false);
        float middle = FieldLength * 0.5f - 6f; // 시작점 뒤로 6m 여유
        CreateSlab("Grass_West", ground, materials.grass, new Vector3(-(PathHalfWidth + FieldHalfWidth) * 0.5f, 0f, middle),
            new Vector3(FieldHalfWidth - PathHalfWidth, FieldLength));
        CreateSlab("Path", ground, materials.path, new Vector3(0f, 0f, middle), new Vector3(PathHalfWidth * 2f, FieldLength));
        CreateSlab("Grass_East", ground, materials.grass, new Vector3((PathHalfWidth + FieldHalfWidth) * 0.5f, 0f, middle),
            new Vector3(FieldHalfWidth - PathHalfWidth, FieldLength));

        // 들판 가장자리: 넘어가지 못하게 보이지 않는 벽 (전시장이라 경계 지형은 만들지 않는다)
        AddWall(ground, new Vector3(-FieldHalfWidth, 2f, middle), new Vector3(0.5f, 4f, FieldLength));
        AddWall(ground, new Vector3(FieldHalfWidth, 2f, middle), new Vector3(0.5f, 4f, FieldLength));
        AddWall(ground, new Vector3(0f, 2f, -6f), new Vector3(FieldHalfWidth * 2f, 4f, 0.5f));
        AddWall(ground, new Vector3(0f, 2f, FieldLength - 6f), new Vector3(FieldHalfWidth * 2f, 4f, 0.5f));
    }

    // 윗면이 y = 0인 두께 0.5m 판. 질감은 4m마다 한 번 반복 (UV = 미터 / 4).
    private static void CreateSlab(string name, Transform parent, Material material, Vector3 center, Vector2 size)
    {
        Mesh mesh = ProceduralMeshLibrary.GetRoundedBox("Gallery_" + name, new Vector3(size.x, 0.5f, size.y), 0.01f, 1);
        // 둥근 상자 메시의 UV는 면마다 0~1이라, 넓은 판에서 질감이 너무 늘어난다 → 윗면 UV를 미터 기준으로 다시 쓴다.
        Vector3[] vertices = mesh.vertices;
        Vector2[] uv = new Vector2[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            uv[i] = new Vector2((vertices[i].x + center.x) * 0.25f, (vertices[i].z + center.z) * 0.25f);
        }
        mesh.uv = uv;
        EditorUtility.SetDirty(mesh);
        GameObject slab = new GameObject(name);
        slab.transform.SetParent(parent, false);
        slab.transform.localPosition = center + Vector3.down * 0.25f;
        slab.AddComponent<MeshFilter>().sharedMesh = mesh;
        slab.AddComponent<MeshRenderer>().sharedMaterial = material;
        slab.AddComponent<BoxCollider>().size = new Vector3(size.x, 0.5f, size.y);
        GameObjectUtility.SetStaticEditorFlags(slab, StaticEditorFlags.BatchingStatic);
    }

    private static void AddWall(Transform parent, Vector3 position, Vector3 size)
    {
        GameObject wall = new GameObject("InvisibleWall");
        wall.transform.SetParent(parent, false);
        wall.transform.localPosition = position;
        wall.layer = 2; // Ignore Raycast: 카메라 벽 검사에서 뺀다 (몸은 그대로 막힌다)
        wall.AddComponent<BoxCollider>().size = size;
    }

    private static Transform[] CreateSpots(Transform parent, string name, Vector3[] positions)
    {
        Transform group = new GameObject(name + "s").transform;
        group.SetParent(parent, false);
        Transform[] spots = new Transform[positions.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            spots[i] = new GameObject(name + "_" + (i + 1)).transform;
            spots[i].SetParent(group, false);
            spots[i].localPosition = positions[i];
        }
        return spots;
    }
}
