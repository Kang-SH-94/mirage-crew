// =============================================================================
// NetworkSetupBuilder.cs  (에디터 전용)
// 역할: 테스트 맵에 멀티플레이 기본 틀을 넣는다.
//   1) 네트워크 대원 프리팹 NetworkCrewAvatar (다른 사람 눈에 보이는 내 모습) 를 만든다
//   2) 씬에 NetworkManager 오브젝트 (연결 담당 + Steam 방·중계) 를 만든다
//   3) HUD 위쪽 가운데에 네트워크 상태 글자를 만든다
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder.Build()가 플레이어와 HUD를 만든 뒤에 부른다.
//
// 프리팹은 코드로 만드는 결과물이라 git에 올리지 않는다 (.gitignore의 Prefabs/Generated).
// 같은 경로에 덮어쓰면 유니티가 파일 번호(GUID)를 그대로 지켜 줘서, 씬의 연결이 끊기지 않는다.
// =============================================================================
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class NetworkSetupBuilder
{
    private const string PrefabFolder = "Assets/_Project/Prefabs/Generated";
    private const string AvatarPrefabPath = PrefabFolder + "/NetworkCrewAvatar.prefab";

    // 카메라 벽 검사에서 캐릭터를 빼려고 "Ignore Raycast"(2번) 레이어에 둔다 (내 Player와 같다).
    private const int IgnoreRaycastLayer = 2;

    // 내 Player의 CharacterController와 같은 크기. 남의 몸도 같은 크기로 길을 막아야 공평하다.
    private const float BodyHeight = CrewBody.Height; // 캐릭터 키는 한곳(CrewBody)에서 정한다
    private const float BodyRadius = 0.5f; // 플레이어 CharacterController와 같게 (몸 + 배낭)

    // 1초에 몇 번 상태를 주고받을지. 30이면 움직임이 충분히 부드럽고 통신량도 작다.
    private const uint NetworkTickRate = 30;

    /// <summary>프리팹, NetworkManager, 상태 글자를 만든다. hud = HUD 캔버스.</summary>
    public static void Build(Transform hud)
    {
        GameObject avatarPrefab = BuildAvatarPrefab();
        NetworkSessionLauncher launcher = CreateNetworkManager(avatarPrefab);
        CreateStatusText(hud, launcher);
    }

    // ---------------------------------------------------------------- 1) 대원 프리팹

    private static GameObject BuildAvatarPrefab()
    {
        // 씬에 잠깐 만들어서 프리팹으로 저장하고 지운다.
        GameObject root = new GameObject("NetworkCrewAvatar");
        root.layer = IgnoreRaycastLayer;

        root.AddComponent<NetworkObject>();

        // 위치·방향 보내기. 각자 자기 위치를 정한다(Owner). 필요한 값만 보내서 통신량을 줄인다.
        NetworkTransform networkTransform = root.AddComponent<NetworkTransform>();
        networkTransform.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
        networkTransform.SyncRotAngleX = false; // 앞뒤로 기울지 않는다
        networkTransform.SyncRotAngleZ = false; // 옆으로 기울지 않는다
        networkTransform.SyncScaleX = false;    // 크기는 바뀌지 않는다
        networkTransform.SyncScaleY = false;
        networkTransform.SyncScaleZ = false;
        networkTransform.UseHalfFloatPrecision = true; // 숫자를 반 크기로 보낸다 (약 1mm 정밀도면 충분)
        networkTransform.Interpolate = true;           // 받은 위치 사이를 부드럽게 이어서 뚝뚝 끊기지 않게

        // 몸통 충돌체. 내 Player의 CharacterController와 기준점(몸 한가운데)이 같다.
        CapsuleCollider body = root.AddComponent<CapsuleCollider>();
        body.height = BodyHeight;
        body.radius = BodyRadius;
        body.center = Vector3.zero;

        NetworkCrewAvatar avatar = root.AddComponent<NetworkCrewAvatar>();
        // 환각 정보를 이 사람에게만 주고받는 통로
        root.AddComponent<HallucinationNetworkChannel>();
        // 보상(줍기·상자·유물·잔액)을 주고받는 통로
        root.AddComponent<RewardNetworkChannel>();
        // 몬스터·돌·랜턴을 주고받는 통로 (가짜 몬스터와 털린 금액은 이 사람에게만)
        root.AddComponent<MonsterNetworkChannel>();
        // 판 진행(캠프 모이기·출발·탈출)을 주고받는 통로. 원정 맵이 아닌 씬에서는 아무 일도 하지 않는다
        root.AddComponent<RunNetworkChannel>();
        // 울타리 기믹(매듭 풀기·같이 들기·부수기)을 주고받는 통로. 울타리가 없는 씬에서는 아무 일도 하지 않는다
        root.AddComponent<FenceNetworkChannel>();
        // 비밀 의뢰(내 의뢰는 나에게만, 판 끝 결과는 모두에게)를 주고받는 통로
        root.AddComponent<ContractNetworkChannel>();
        root.AddComponent<MirageRoleNetworkChannel>();
        // 유적 퍼즐(발판 돌문·가면 다이얼·미는 돌·사람마다 다른 힌트)을 주고받는 통로. 유적이 없는 씬에서는 아무 일도 하지 않는다
        root.AddComponent<PuzzleNetworkChannel>();
        // 행동 자세(상자 열기·줍기 등)를 남의 화면에도 보여 주는 통로. 행동 종류와 손 닿을 곳만 보낸다 (내용물·금액은 없다)
        root.AddComponent<ActionPoseNetworkChannel>();

        // 겉모습은 내 캐릭터와 같은 가면 대원. 발바닥이 -1.1m (몸 가운데가 기준이므로 키 2.2m의 절반 아래).
        // 생김새(가면 모양 4종 + 옷 색)를 모두 넣어 두고, 들어온 순서대로 다른 대원이 보이게 한다 (CrewAppearance).
        MaskCrewCharacterBuilder.BuildWithLooks(root.transform, MaskCrewCharacterBuilder.AllLooks(), -BodyHeight * 0.5f);
        GameObject visual = root.transform.Find("Visual").gameObject;
        // 남의 캐릭터도 맞으면 움찔하고 쓰러지게 한다. 소식은 NetworkCrewAvatar가 그 사람 PC에서 받아 전해 준다.
        visual.AddComponent<CharacterHitReaction>();
        visual.AddComponent<CharacterDeathMotion>();
        AddRemoteLantern(visual.transform);
        // 남의 대원도 상자 열기·줍기 같은 행동 자세를 보여 준다 (ActionPoseNetworkChannel이 자세를 받아 건다).
        // 이름은 캐릭터 만들기 도구가 지은 것 (RewardSystemBuilder가 내 캐릭터에 붙이는 것과 같은 연결).
        CharacterActionPose remotePose = visual.AddComponent<CharacterActionPose>();
        EditorAssetUtility.SetReference(remotePose, "upperBody", visual.transform.Find("UpperBody"));
        EditorAssetUtility.SetReference(remotePose, "leftArm", visual.transform.Find("UpperBody/LeftArm"));
        EditorAssetUtility.SetReference(remotePose, "rightArm", visual.transform.Find("UpperBody/RightArm"));
        EditorAssetUtility.SetReference(remotePose, "leftLeg", visual.transform.Find("LeftLeg"));
        EditorAssetUtility.SetReference(remotePose, "rightLeg", visual.transform.Find("RightLeg"));

        EditorAssetUtility.SetReference(avatar, "visualRoot", visual);
        EditorAssetUtility.SetReference(avatar, "bodyCollider", body);

        // 쓰러지면 몸은 그 자리에 남고, 반투명 유령이 빠져나와 돌아다닌다. 유령은 산 사람 길을 막지 않는다.
        GameObject ghost = GhostVisualBuilder.BuildFrom(visual, root.transform);
        CrewGhostForm ghostForm = root.AddComponent<CrewGhostForm>();
        EditorAssetUtility.SetReference(ghostForm, "body", visual.transform);
        EditorAssetUtility.SetReference(ghostForm, "ghostVisual", ghost);
        EditorAssetUtility.SetReference(ghostForm, "blockingCollider", body);

        // 야영지 추방 투표: 통로, "이 대원에게 한 표"(남의 대원), 추방 표시 천. 유령을 만든 뒤라 천이 유령에 복사되지 않는다
        ExileVoteBuilder.AddToAvatarPrefab(root, visual.transform);

        // 몰래 배낭 뒤지기: 통로 + "이 대원의 배낭 뒤지기"(남의 대원 등 뒤에서). 손 닿는 곳 = 등의 배낭 덮개
        // (대원 기준점은 몸 한가운데. 배낭은 허리 위 0.9m·뒤 0.47m에 매달려 있어 기준점에서 위 0.15m, 뒤 0.55m쯤이다)
        root.AddComponent<PickpocketNetworkChannel>();
        GameObject pocketPoint = new GameObject("PickpocketPoint");
        pocketPoint.transform.SetParent(root.transform, false);
        pocketPoint.transform.localPosition = new Vector3(0f, 0.15f, -0.55f);
        PickpocketTarget pickpocketTarget = root.AddComponent<PickpocketTarget>();
        EditorAssetUtility.SetReference(pickpocketTarget, "pocketPoint", pocketPoint.transform);
        SerializedObject pickpocketSettings = new SerializedObject(pickpocketTarget);
        pickpocketSettings.FindProperty("interactRange").floatValue = 2.2f; // 규칙의 손 닿는 거리와 같게
        pickpocketSettings.ApplyModifiedPropertiesWithoutUndo();

        // 쓰러진 대원의 배낭 뒤지기: 통로 + 몸(Visual) 아래의 "뒤지기 자리". 몸이 유령에게서 떨어져 땅에 남을 때 같이 남는다.
        // 유령 모양을 복사한 뒤에 만들어서 유령에는 붙지 않는다. 모양(렌더러)이 없는 자리라 조준 기둥은 직접 정한다.
        root.AddComponent<CorpseLootNetworkChannel>();
        GameObject corpseBag = new GameObject("CorpseBag");
        corpseBag.transform.SetParent(visual.transform, false);
        CorpseLootTarget corpseTarget = corpseBag.AddComponent<CorpseLootTarget>();
        SerializedObject corpseSettings = new SerializedObject(corpseTarget);
        corpseSettings.FindProperty("interactRange").floatValue = 2.2f;      // 규칙의 손 닿는 거리와 같게
        corpseSettings.FindProperty("measureAimFromShape").boolValue = false; // 몸이 누우면 모양으로 재기 어렵다
        corpseSettings.FindProperty("aimBottom").floatValue = -0.2f;
        corpseSettings.FindProperty("aimTop").floatValue = 1.0f;
        corpseSettings.FindProperty("aimRadius").floatValue = 1.0f;
        corpseSettings.ApplyModifiedPropertiesWithoutUndo();

        EditorAssetUtility.EnsureFolder(PrefabFolder);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, AvatarPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ---------------------------------------------------------------- 2) NetworkManager

    private static NetworkSessionLauncher CreateNetworkManager(GameObject avatarPrefab)
    {
        GameObject managerObject = new GameObject("NetworkManager");
        UnityTransport transport = managerObject.AddComponent<UnityTransport>();
        NetworkManager manager = managerObject.AddComponent<NetworkManager>();

        // 코드로 붙이면 설정 묶음이 비어 있을 수 있어서 직접 만든다.
        if (manager.NetworkConfig == null)
        {
            manager.NetworkConfig = new NetworkConfig();
        }
        manager.NetworkConfig.NetworkTransport = transport;
        manager.NetworkConfig.PlayerPrefab = avatarPrefab;     // 들어온 사람마다 이 프리팹을 하나씩 만든다
        manager.NetworkConfig.ConnectionApproval = true;       // 8명이 차면 거절하려고 켠다 (NetworkSessionLauncher가 판단)
        manager.NetworkConfig.TickRate = NetworkTickRate;

        NetworkSessionLauncher launcher = managerObject.AddComponent<NetworkSessionLauncher>();

        // Steam: 켜기·끄기 → 중계 통로 → 방(로비). 붙이는 순서대로 Awake가 불려서, 방 담당이 시작할 때 Steam은 이미 연결돼 있다.
        SteamBootstrap steam = managerObject.AddComponent<SteamBootstrap>();
        SteamRelayTransport relayTransport = managerObject.AddComponent<SteamRelayTransport>();
        SteamLobbyService lobbyService = managerObject.AddComponent<SteamLobbyService>();
        EditorAssetUtility.SetReference(lobbyService, "steam", steam);
        EditorAssetUtility.SetReference(lobbyService, "launcher", launcher);
        EditorAssetUtility.SetReference(lobbyService, "relayTransport", relayTransport);

        EditorUtility.SetDirty(manager);
        return launcher;
    }

    // ---------------------------------------------------------------- 3) 상태 글자

    private static void CreateStatusText(Transform hud, NetworkSessionLauncher launcher)
    {
        GameObject textObject = new GameObject("NetworkStatusText", typeof(RectTransform));
        textObject.transform.SetParent(hud, false);

        // 화면 위쪽 가운데의 두 번째 줄 (y 48~76). 첫 줄(y 12~44)은 원정 맵의 목표 안내가 쓴다.
        // 왼쪽 위(체력 막대, x 30~450), 오른쪽 위(골드), 그 아래 개발용 상자(y 80부터)와 겹치지 않는 자리.
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -48f);
        rect.sizeDelta = new Vector2(860f, 28f);

        Text text = textObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // HudStyle이 나중에 게임 글꼴로 바꾼다
        text.fontSize = 22;
        text.alignment = TextAnchor.UpperCenter;
        // 글자가 길어도 칸 밖으로 넘쳐 다른 글자와 겹치지 않게, 칸에 맞춰 줄여 쓴다 (14~22)
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 14;
        text.resizeTextMaxSize = 22;
        // 눈이 피로하지 않게 흰색보다 조금 누른 색, 살짝 투명하게 (게임 화면을 가리지 않는 안내 글자)
        text.color = new Color(1f, 0.96f, 0.9f, 0.85f);
        text.raycastTarget = false; // 클릭을 받지 않는 글자는 꺼야 UI 검사 비용이 줄어든다

        Shadow shadow = textObject.AddComponent<Shadow>();
        shadow.effectDistance = new Vector2(2f, -2f);

        NetworkStatusView view = textObject.AddComponent<NetworkStatusView>();
        EditorAssetUtility.SetReference(view, "launcher", launcher);
    }

    // 남의 대원 랜턴: 그 사람이 랜턴을 손에 들면 배낭 고리의 랜턴을 왼손으로 옮기고, 어두운 지역이면 작은 불빛을 켠다 (RemoteLanternView).
    // 불빛은 그림자 없는 점 조명 (저사양 PC에서도 가볍게). 세기는 내 1인칭 랜턴(LanternRaise 기본 1.6)보다 조금 약하게.
    private static void AddRemoteLantern(Transform visual)
    {
        Transform hook = visual.Find("UpperBody/Backpack/LanternHook");
        Transform arm = visual.Find("UpperBody/LeftArm");
        if (hook == null || arm == null)
        {
            Debug.LogWarning("[NetworkSetupBuilder] 대원 랜턴 고리나 왼팔을 찾지 못해 남의 랜턴 보이기를 건너뜁니다.");
            return;
        }
        GameObject lightObject = new GameObject("RemoteLanternLight");
        lightObject.transform.SetParent(hook, false);
        lightObject.transform.localPosition = new Vector3(0f, -0.11f, 0f); // 랜턴 유리 한가운데 (Lantern 피벗과 같은 자리)
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.shadows = LightShadows.None;
        light.range = 6f;
        light.intensity = 1.3f;
        light.color = new Color(1f, 0.78f, 0.5f); // 따뜻한 등불색 (채도 낮게)
        light.enabled = false;

        RemoteLanternView view = visual.gameObject.AddComponent<RemoteLanternView>();
        EditorAssetUtility.SetReference(view, "lanternHook", hook);
        EditorAssetUtility.SetReference(view, "holdingArm", arm);
        EditorAssetUtility.SetReference(view, "lanternLight", light);
    }
}
