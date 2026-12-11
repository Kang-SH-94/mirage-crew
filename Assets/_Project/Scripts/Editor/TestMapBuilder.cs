// =============================================================================
// TestMapBuilder.cs  (에디터 전용)
// 역할: 메뉴 한 번으로 프로토타입 테스트 맵 씬을 자동으로 만든다.
//       땅, 벽, 발판, 경사로, 함정, 보물, 플레이어, 카메라, 체력/돈 HUD까지 배치하고 서로 연결한다.
// 사용법: Unity 위쪽 메뉴 Mirage Crew → Build Test Map
//         결과: Assets/_Project/Scenes/TestMap.unity, 머티리얼은 Assets/_Project/Art/Materials
//
// 왜 씬 파일을 직접 올리지 않고 만드는 도구를 올렸나:
//   씬 파일은 사람이 읽기 어렵고 손으로 쓰면 깨지기 쉽다. 코드로 만들면 무엇이 어디에 놓였는지
//   이 파일에서 읽을 수 있고, 맵을 바꾸고 싶으면 숫자만 고쳐서 다시 만들면 된다.
//
// "Editor" 폴더 안의 스크립트는 게임 빌드에 들어가지 않는다 (용량 0).
// =============================================================================
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class TestMapBuilder
{
    private const string ScenePath = "Assets/_Project/Scenes/TestMap.unity";
    private const string MaterialFolder = "Assets/_Project/Art/Materials";

    // 유니티 기본 레이어 2번 "Ignore Raycast". 카메라 벽 검사에서 플레이어를 빼려고 쓴다.
    private const int IgnoreRaycastLayer = 2;

    // 맵 크기 (미터). 바닥은 MapSize x MapSize 정사각형.
    private const float MapSize = 40f;
    private const float WallHeight = 3f;

    [MenuItem("Mirage Crew/Build Test Map")]
    public static void Build()
    {
        // 지금 열린 씬에 저장 안 한 변경이 있으면 저장할지 먼저 묻는다.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
        {
            bool overwrite = EditorUtility.DisplayDialog(
                "테스트 맵 다시 만들기",
                ScenePath + " 가 이미 있습니다.\n덮어쓰면 그 씬에서 손으로 바꾼 내용은 사라집니다. 계속할까요?",
                "덮어쓰기", "취소");
            if (!overwrite)
            {
                return;
            }
        }

        // 기본 카메라와 조명이 들어 있는 새 씬에서 시작한다.
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        MapMaterials materials = MapMaterials.CreateOrLoad();

        Transform spawnPoint = CreateSpawnPoint(new Vector3(0f, 1.1f, -15f));
        BuildEnvironment(materials);
        BuildTraps(materials.trap);
        BuildTreasures(materials.treasure);

        GameObject player = CreatePlayer(spawnPoint, materials.player, materials.playerNose);
        SetupCamera(player.transform);
        SetupLight();
        CreateHud(player);

        EditorSceneManager.SaveScene(scene, ScenePath);
        AddSceneToBuildSettings(ScenePath);

        Debug.Log("[TestMapBuilder] 테스트 맵을 만들었습니다: " + ScenePath + "  Play 버튼을 눌러 보세요.");
    }

    // ---------------------------------------------------------------- 지형

    private static void BuildEnvironment(MapMaterials materials)
    {
        Transform parent = new GameObject("Environment").transform;

        // 바닥: Plane 대신 두께 있는 Cube를 쓴다. Plane은 아래가 뚫려 있어 빠르게 떨어지면 통과할 수 있다.
        CreateBlock("Ground", parent, new Vector3(0f, -0.5f, 0f), new Vector3(MapSize, 1f, MapSize), materials.ground);

        // 바깥 벽 4개
        float half = MapSize * 0.5f;
        Vector3 wallSizeX = new Vector3(MapSize, WallHeight, 1f);
        Vector3 wallSizeZ = new Vector3(1f, WallHeight, MapSize);
        float wallY = WallHeight * 0.5f;
        CreateBlock("Wall_North", parent, new Vector3(0f, wallY, half), wallSizeX, materials.wall);
        CreateBlock("Wall_South", parent, new Vector3(0f, wallY, -half), wallSizeX, materials.wall);
        CreateBlock("Wall_East", parent, new Vector3(half, wallY, 0f), wallSizeZ, materials.wall);
        CreateBlock("Wall_West", parent, new Vector3(-half, wallY, 0f), wallSizeZ, materials.wall);

        // 점프 연습용 바위/발판 (계단처럼 점점 높아진다)
        CreateBlock("Rock_1", parent, new Vector3(-8f, 0.5f, -6f), new Vector3(3f, 1f, 3f), materials.rock);
        CreateBlock("Rock_2", parent, new Vector3(-11f, 1f, -2f), new Vector3(3f, 2f, 3f), materials.rock);
        CreateBlock("Rock_3", parent, new Vector3(-14f, 1.5f, 2f), new Vector3(3f, 3f, 3f), materials.rock);

        // 경사로 + 그 위 높은 단 (보물을 숨겨 둔다)
        CreateBlock("HighPlatform", parent, new Vector3(10f, 1.5f, 10f), new Vector3(6f, 3f, 6f), materials.rock);
        GameObject ramp = CreateBlock("Ramp", parent, new Vector3(10f, 1.5f, 3.3f), new Vector3(4f, 0.5f, 8f), materials.rock);
        ramp.transform.rotation = Quaternion.Euler(-21f, 0f, 0f); // 기울기. CharacterController 기본 오를 수 있는 각도(45도)보다 완만하게

        // 가운데 기둥 몇 개 (카메라가 가려질 때 앞으로 당겨지는지 확인용)
        CreateBlock("Pillar_1", parent, new Vector3(4f, 2f, -4f), new Vector3(1.5f, 4f, 1.5f), materials.wall);
        CreateBlock("Pillar_2", parent, new Vector3(-3f, 2f, 8f), new Vector3(1.5f, 4f, 1.5f), materials.wall);
    }

    private static GameObject CreateBlock(string name, Transform parent, Vector3 position, Vector3 size, Material material)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent, false);
        block.transform.localPosition = position;
        block.transform.localScale = size;
        block.GetComponent<MeshRenderer>().sharedMaterial = material;

        // 움직이지 않는 지형은 Static으로 표시한다. 유니티가 여러 개를 묶어서 한 번에 그려(배칭) 더 빠르다.
        GameObjectUtility.SetStaticEditorFlags(block, StaticEditorFlags.BatchingStatic);
        return block;
    }

    // ---------------------------------------------------------------- 함정과 보물

    private static void BuildTraps(Material material)
    {
        Transform parent = new GameObject("Traps").transform;
        Vector3[] positions =
        {
            new Vector3(0f, 0f, -8f),
            new Vector3(-6f, 0f, 2f),
            new Vector3(6f, 0f, 0f),
            new Vector3(0f, 0f, 12f),
        };

        for (int i = 0; i < positions.Length; i++)
        {
            // 납작한 빨간 판. 플레이어가 지나갈 수 있도록 Collider를 Trigger로 바꾼다.
            GameObject trap = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trap.name = "Trap_" + (i + 1);
            trap.transform.SetParent(parent, false);
            trap.transform.localPosition = positions[i] + new Vector3(0f, 0.1f, 0f);
            trap.transform.localScale = new Vector3(2f, 0.2f, 2f);
            trap.GetComponent<MeshRenderer>().sharedMaterial = material;

            BoxCollider trigger = trap.GetComponent<BoxCollider>();
            trigger.isTrigger = true;
            // 판이 얇아서 감지 범위를 위로 늘린다 (높이 0.2 x 5 = 1m).
            trigger.size = new Vector3(1f, 5f, 1f);
            trigger.center = new Vector3(0f, 2f, 0f);

            trap.AddComponent<Trap>();
        }
    }

    private static void BuildTreasures(Material material)
    {
        Transform parent = new GameObject("Treasures").transform;
        Vector3[] positions =
        {
            new Vector3(3f, 1f, -12f),     // 시작 지점 근처 (먼저 주워 보라고)
            new Vector3(-8f, 2f, -6f),     // 바위 1 위
            new Vector3(-14f, 4f, 2f),     // 바위 3 위 (점프 필요)
            new Vector3(10f, 4f, 11f),     // 높은 단 위
            new Vector3(6f, 1f, 1.8f),     // 함정 바로 옆 (욕심 테스트)
            new Vector3(-15f, 1f, 15f),    // 구석
        };

        for (int i = 0; i < positions.Length; i++)
        {
            // 큐브를 45도 기울여 보석 모양처럼 보이게 한다.
            GameObject treasure = GameObject.CreatePrimitive(PrimitiveType.Cube);
            treasure.name = "Treasure_" + (i + 1);
            treasure.transform.SetParent(parent, false);
            treasure.transform.localPosition = positions[i];
            treasure.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            treasure.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
            treasure.GetComponent<MeshRenderer>().sharedMaterial = material;
            treasure.GetComponent<BoxCollider>().isTrigger = true;

            treasure.AddComponent<Treasure>();
        }
    }

    // ---------------------------------------------------------------- 플레이어

    private static Transform CreateSpawnPoint(Vector3 position)
    {
        Transform spawnPoint = new GameObject("SpawnPoint").transform;
        spawnPoint.position = position;
        return spawnPoint;
    }

    private static GameObject CreatePlayer(Transform spawnPoint, Material bodyMaterial, Material noseMaterial)
    {
        // 캡슐(높이 2m, 반지름 0.5m)을 몸으로 쓴다. 나중에 귀여운 캐릭터 모델로 바꿀 자리.
        GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = "Player";
        player.transform.position = spawnPoint.position;
        player.GetComponent<MeshRenderer>().sharedMaterial = bodyMaterial;

        // 캡슐에 기본으로 붙는 CapsuleCollider는 CharacterController와 겹치므로 지운다.
        Object.DestroyImmediate(player.GetComponent<CapsuleCollider>());

        CharacterController controller = player.AddComponent<CharacterController>();
        controller.height = 2f;
        controller.radius = 0.5f;
        controller.center = Vector3.zero;

        // 앞쪽을 알아볼 수 있게 작은 "코"를 단다. 충돌은 필요 없으니 Collider를 지운다.
        GameObject nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
        nose.name = "Nose";
        nose.transform.SetParent(player.transform, false);
        nose.transform.localPosition = new Vector3(0f, 0.5f, 0.5f);
        nose.transform.localScale = new Vector3(0.3f, 0.2f, 0.3f);
        nose.GetComponent<MeshRenderer>().sharedMaterial = noseMaterial;
        Object.DestroyImmediate(nose.GetComponent<BoxCollider>());

        player.AddComponent<PlayerMovement>();
        PlayerHealth health = player.AddComponent<PlayerHealth>();
        player.AddComponent<PlayerWallet>();
        SetReference(health, "respawnPoint", spawnPoint);

        player.layer = IgnoreRaycastLayer;
        nose.layer = IgnoreRaycastLayer;
        return player;
    }

    private static void SetupCamera(Transform player)
    {
        Camera camera = Camera.main;
        camera.transform.position = player.position + new Vector3(0f, 3f, -6f);
        camera.transform.rotation = Quaternion.identity;

        // 멀리까지 그릴수록 느려진다. 테스트 맵은 40m라 80m면 충분하다.
        camera.farClipPlane = 80f;

        PlayerCameraController cameraController = camera.gameObject.AddComponent<PlayerCameraController>();
        SetReference(cameraController, "target", player);

        PlayerMovement movement = player.GetComponent<PlayerMovement>();
        SetReference(movement, "cameraTransform", camera.transform);
    }

    private static void SetupLight()
    {
        Light sun = Object.FindFirstObjectByType<Light>();
        if (sun == null)
        {
            return;
        }
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        // 부드러운 그림자는 저사양에서 비싸다. 낮은 폴리곤 그림체에는 딱딱한 그림자도 잘 어울린다.
        sun.shadows = LightShadows.Hard;
    }

    // ---------------------------------------------------------------- HUD

    private static void CreateHud(GameObject player)
    {
        GameObject canvasObject = new GameObject("HUD");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        // 화면 크기가 달라도 글자 크기 비율이 유지되게 한다 (기준 해상도 1920x1080).
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        // GraphicRaycaster(클릭 감지)는 누를 버튼이 없어서 붙이지 않는다. 그만큼 가볍다.

        Text healthText = CreateHudText("HealthText", canvasObject.transform, new Vector2(30f, -30f));
        Text moneyText = CreateHudText("MoneyText", canvasObject.transform, new Vector2(30f, -80f));

        PlayerHud hud = canvasObject.AddComponent<PlayerHud>();
        SetReference(hud, "playerHealth", player.GetComponent<PlayerHealth>());
        SetReference(hud, "playerWallet", player.GetComponent<PlayerWallet>());
        SetReference(hud, "healthText", healthText);
        SetReference(hud, "moneyText", moneyText);
    }

    private static Text CreateHudText(string name, Transform parent, Vector2 topLeftOffset)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);

        // 왼쪽 위 모서리를 기준점으로 잡는다.
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = topLeftOffset;
        rect.sizeDelta = new Vector2(500f, 50f);

        Text text = textObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 36;
        text.color = Color.white;
        text.raycastTarget = false; // 클릭을 받을 필요가 없는 글자는 꺼야 UI 검사 비용이 줄어든다.

        // 밝은 바닥 위에서도 읽히도록 검은 그림자.
        Shadow shadow = textObject.AddComponent<Shadow>();
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    // ---------------------------------------------------------------- 도움 함수

    // private [SerializeField] 칸은 코드 밖에서 직접 넣을 수 없어서,
    // Inspector가 쓰는 방식(SerializedObject)으로 값을 넣는다. 칸 이름은 스크립트의 변수 이름과 같아야 한다.
    private static void SetReference(Object component, string fieldName, Object value)
    {
        SerializedObject serialized = new SerializedObject(component);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError("[TestMapBuilder] " + component.GetType().Name + "에 " + fieldName + " 칸이 없습니다. 변수 이름이 바뀌었는지 확인하세요.");
            return;
        }
        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void AddSceneToBuildSettings(string path)
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        for (int i = 0; i < scenes.Length; i++)
        {
            if (scenes[i].path == path)
            {
                return; // 이미 등록됨
            }
        }

        // 테스트 맵을 맨 앞(게임 시작 씬)에 둔다.
        EditorBuildSettingsScene[] updated = new EditorBuildSettingsScene[scenes.Length + 1];
        updated[0] = new EditorBuildSettingsScene(path, true);
        System.Array.Copy(scenes, 0, updated, 1, scenes.Length);
        EditorBuildSettings.scenes = updated;
    }

    // ---------------------------------------------------------------- 머티리얼(색)

    // 맵에 쓰는 색깔 머티리얼 묶음. 텍스처 없이 색만 써서 용량이 거의 0이다.
    private class MapMaterials
    {
        public Material ground;
        public Material wall;
        public Material rock;
        public Material trap;
        public Material treasure;
        public Material player;
        public Material playerNose;

        public static MapMaterials CreateOrLoad()
        {
            EnsureFolder(MaterialFolder);
            return new MapMaterials
            {
                ground = CreateOrLoadMaterial("M_Ground", new Color(0.45f, 0.70f, 0.35f)),
                wall = CreateOrLoadMaterial("M_Wall", new Color(0.55f, 0.45f, 0.35f)),
                rock = CreateOrLoadMaterial("M_Rock", new Color(0.60f, 0.60f, 0.62f)),
                trap = CreateOrLoadMaterial("M_Trap", new Color(0.90f, 0.20f, 0.20f)),
                treasure = CreateOrLoadMaterial("M_Treasure", new Color(1.00f, 0.82f, 0.15f)),
                player = CreateOrLoadMaterial("M_Player", new Color(0.30f, 0.55f, 0.95f)),
                playerNose = CreateOrLoadMaterial("M_PlayerNose", new Color(1.00f, 0.60f, 0.30f)),
            };
        }

        private static Material CreateOrLoadMaterial(string name, Color color)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material; // 이미 있으면 그대로 쓴다 (손으로 바꾼 색을 지키기 위해)
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            material = new Material(shader);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.1f); // 반짝임을 줄여 귀엽고 무광인 로우폴리 느낌으로
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }
            int lastSlash = folderPath.LastIndexOf('/');
            string parent = folderPath.Substring(0, lastSlash);
            string child = folderPath.Substring(lastSlash + 1);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, child);
        }
    }
}
