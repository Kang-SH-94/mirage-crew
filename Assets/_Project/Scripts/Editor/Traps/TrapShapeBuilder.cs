// =============================================================================
// TrapShapeBuilder.cs  (에디터 전용)
// 역할: 함정 모양을 종류별로 만드는 입구. 진짜 함정과 환각 속 가짜 함정이 모두 이 함수로 만들어진다.
//       그래서 진짜와 가짜의 생김새가 절대 다를 수 없다.
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder가 불러 쓴다.
//
// 만들어지는 구조 (환각 시스템과 맞춘 약속):
//   함정 루트 (Trigger Collider + 종류별 TrapMotion)
//     └ Visual  ← 눈에 보이는 것 전부. 환각의 흔들림·사라짐 연출은 이것만 건드린다.
//   진짜 함정은 루트에 Trap을 더 붙이고(AddRealTrap), 가짜는 PhantomObject를 붙인다.
//
// 받침(Support): 흔들 통나무의 나무 두 그루, 독침 바위의 큰 바위처럼 "원래 그 자리에 있던 자연물"은
//   함정 루트 밖에 따로 만든다(CreateSupport). 환각으로 함정이 안 보여도 나무와 바위는 그대로 보여야 하기 때문.
//
// 모양 숫자는 종류별 파일에 있다: GroundTrapShapes.cs (가시 발판, 올가미, 꺼지는 땅),
//                              RiggedTrapShapes.cs (흔들 통나무, 독침 바위),
//                              ExtraTrapShapes.cs (이빨 덫, 굴러오는 바위, 포자 버섯, 벽 창)
// =============================================================================
using UnityEditor;
using UnityEngine;

public static class TrapShapeBuilder
{
    /// <summary>
    /// 함정 모양 하나를 만든다 (Trap은 붙이지 않는다). 위치는 (0,0,0)에 만들어지니 만든 뒤 옮긴다.
    /// 루트의 앞쪽(+Z)은 흔들 통나무가 휩쓰는 방향, 오른쪽(+X)은 올가미 나무·독침 바위가 놓이는 방향이다.
    /// </summary>
    public static GameObject CreateTrapShape(TrapKind kind, string name, Transform parent, TestMapMaterials materials)
    {
        return CreateTrapShape(kind, name, parent, materials, false);
    }

    /// <param name="indoor">동굴·던전 바닥용 겉모습 (풀·흙 대신 바닥과 같은 돌판). 지금은 가시 발판만 실내용이 있다.</param>
    public static GameObject CreateTrapShape(TrapKind kind, string name, Transform parent, TestMapMaterials materials, bool indoor)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        Transform visual = CreateGroup("Visual", root.transform, Vector3.zero);

        switch (kind)
        {
            case TrapKind.SpikePlate:
                GroundTrapShapes.BuildSpikePlate(root, visual, materials, indoor);
                break;
            case TrapKind.Snare:
                GroundTrapShapes.BuildSnare(root, visual, materials);
                break;
            case TrapKind.Pitfall:
                GroundTrapShapes.BuildPitfall(root, visual, materials);
                break;
            case TrapKind.SwingingLog:
                RiggedTrapShapes.BuildSwingingLog(root, visual, materials);
                break;
            case TrapKind.DartRock:
                RiggedTrapShapes.BuildDartRock(root, visual, materials);
                break;
            default:
                // 2차 함정 (이빨 덫, 굴러오는 바위, 포자 버섯, 벽 창)은 ExtraTrapShapes.cs에 있다
                ExtraTrapShapes.BuildShape(kind, root, visual, materials, indoor);
                break;
        }
        return root;
    }

    /// <summary>
    /// 땅에 깔리는 함정 판을 놓인 자리의 비탈에 맞춰 눕힌다 (GroundAlign). 판 가장자리가 땅에서 2cm 넘게 뜨면 Console에 경고한다.
    /// </summary>
    public static void FitToGround(Transform trap)
    {
        Physics.SyncTransforms(); // 방금 만든 지형·바위 충돌체를 광선 검사에 반영
        float gap = GroundAlign.Align(trap, 0.5f, 0.012f);
        if (gap < 0f)
        {
            Debug.LogWarning("[TrapShapeBuilder] " + trap.name + " 아래에서 땅을 찾지 못했습니다 " + trap.position);
        }
        else if (gap > 0.02f)
        {
            Debug.LogWarning("[TrapShapeBuilder] " + trap.name + " 판 가장자리가 땅에서 " + gap.ToString("F2") + "m 떠 있습니다. 더 평평한 자리로 옮겨 주세요 " + trap.position);
        }
    }

    /// <summary>
    /// 진짜 함정으로 만든다: Trap을 붙이고 종류별 기본 숫자를 채운다.
    /// </summary>
    public static Trap AddRealTrap(GameObject trapShape, TrapKind kind, TestMapMaterials materials = null)
    {
        Trap trap = trapShape.AddComponent<Trap>();
        trap.ApplyDefaults(kind);
        AddLanternTell(trapShape, kind, materials);
        return trap;
    }

    /// <summary>
    /// 덮개가 있는 진짜 함정 둘레에 "랜턴 단서" 자갈을 만든다 (평소엔 꺼져 있고, 랜턴을 가까이 비추면 켜진다: TrapLanternTell).
    /// 자갈은 감지 범위(Trigger) 가장자리를 따라 듬성듬성 놓는다. 고르게 두르면 "함정 표시"가 되므로 간격과 크기를 흔들고,
    /// 몇 군데는 비워 둔다 (CLAUDE.md 11번: 덩어리로, 고르게 뿌리지 않는다). 가짜 함정에는 만들지 않는다.
    /// 주의: 함정을 땅에 놓은 "다음"에 불러야 땅 높이에 맞는다 (AddRealTrap은 TrapPlacer·WideTrapMix에서 놓은 뒤에 불린다).
    /// </summary>
    private static void AddLanternTell(GameObject trapShape, TrapKind kind, TestMapMaterials materials)
    {
        bool hasCover = kind == TrapKind.SpikePlate || kind == TrapKind.Pitfall || kind == TrapKind.JawTrap
                        || kind == TrapKind.SpearWall || kind == TrapKind.SporePuff;
        Transform visual = trapShape.transform.Find("Visual");
        Collider area = trapShape.GetComponent<Collider>();
        if (!hasCover || visual == null || area == null || materials == null || materials.boulder == null)
        {
            return;
        }
        // 감지 범위의 위에서 본 반지름(타원). 상자는 절반 크기, 캡슐은 반지름.
        float radiusX;
        float radiusZ;
        Vector3 centerLocal;
        BoxCollider box = area as BoxCollider;
        CapsuleCollider capsule = area as CapsuleCollider;
        if (box != null)
        {
            radiusX = box.size.x * 0.5f;
            radiusZ = box.size.z * 0.5f;
            centerLocal = box.center;
        }
        else if (capsule != null)
        {
            radiusX = capsule.radius;
            radiusZ = capsule.radius;
            centerLocal = capsule.center;
        }
        else
        {
            return;
        }
        centerLocal.y = 0f;

        Transform group = CreateGroup("LanternTell", visual, Vector3.zero);
        TrapTellStyle style = TrapTellStyleRules.FromRegionName(FindRegionName(trapShape.transform), false); // 지역 이름을 모르면 야외 (모든 지역 빌더는 Region_ 이름을 쓴다)
        // 위치에서 뽑은 난수: 같은 맵을 다시 만들어도 같은 모양, 함정마다는 서로 다른 자리
        System.Random random = new System.Random(Mathf.RoundToInt(trapShape.transform.position.x * 10f) * 31
                                                 + Mathf.RoundToInt(trapShape.transform.position.z * 10f) + (int)kind * 977);
        // 단서는 둘레 전체가 아니라 한쪽 호(약 1.5라디안)에만 듬성듬성 놓는다. 선·윤곽은 만들지 않는다
        // (사용자 2026-12-13: 선이 보이면 밤이 낮보다 쉬워진다). 개수는 종류별로 적게.
        int count = kind == TrapKind.JawTrap ? 3 : (kind == TrapKind.SporePuff ? 6 : 5);
        float arcStart = (float)random.NextDouble() * Mathf.PI * 2f;
        const float ArcSpan = 1.5f;
        for (int i = 0; i < count; i++)
        {
            float angle = arcStart + ArcSpan * (i + (float)random.NextDouble() * 0.8f) / count;
            Vector3 local = centerLocal + new Vector3(Mathf.Cos(angle) * radiusX * 1.04f, 0f, Mathf.Sin(angle) * radiusZ * 1.04f);
            GameObject piece = CreateTellPiece(style, group, materials, local, angle, i, random);
            if (piece == null)
            {
                continue;
            }
            // 비탈이어도 땅에 붙게 그 자리 땅 높이에 맞춘다
            Vector3 world = piece.transform.position;
            piece.transform.position = new Vector3(world.x, TrapGround.HeightAt(world.x, world.z) + 0.004f, world.z);
        }
        // 던전·유적의 단서는 "줄눈이 한 곳만 어긋남"이라 조각 대신 짧은 줄 두 토막을 어긋나게 놓는다 (위 조각은 건너뜀)
        if (style == TrapTellStyle.Stone)
        {
            Vector3 corner = centerLocal + new Vector3(-radiusX * 0.95f, 0.004f, -radiusZ * 0.2f);
            CreateStick("TellSeamA", group, materials.trapHole, corner, corner + new Vector3(0f, 0f, 0.22f), 0.012f, false);
            CreateStick("TellSeamB", group, materials.trapHole, corner + new Vector3(-0.045f, 0f, 0.22f), corner + new Vector3(-0.045f, 0f, 0.38f), 0.012f, false);
        }

        TrapLanternTell tell = trapShape.AddComponent<TrapLanternTell>();
        EditorAssetUtility.SetReference(tell, "tellGroup", group.gameObject);
    }

    /// <summary>
    /// 함정 주변의 자연물 받침(나무, 큰 바위)을 만든다. 받침이 필요 없는 종류는 아무것도 안 한다.
    /// 함정 루트를 제자리에 옮긴 "다음"에 부른다 (받침은 땅 높이에 맞춰 놓기 때문).
    /// </summary>
    public static Transform CreateSupport(TrapKind kind, GameObject trapShape, Transform parent, TestMapMaterials materials)
    {
        switch (kind)
        {
            case TrapKind.Pitfall:
                return GroundTrapShapes.BuildPitfallSupport(trapShape.transform, parent, materials);
            case TrapKind.Snare:
                GroundTrapShapes.BuildSnareSupport(trapShape.transform, parent, materials);
                return null;
            case TrapKind.SwingingLog:
                RiggedTrapShapes.BuildSwingingLogSupport(trapShape.transform, parent, materials);
                return null;
            case TrapKind.DartRock:
                RiggedTrapShapes.BuildDartRockSupport(trapShape.transform, parent, materials);
                return null;
            default:
                return ExtraTrapShapes.BuildSupport(kind, trapShape, parent, materials);
        }
    }

    /// <summary>
    /// 받침 안에 함정이 켜고 끌 것이 있으면 진짜 함정(Trap)에 연결한다.
    /// 지금은 꺼지는 땅의 바위 턱 묶음("EscapeRamp") 하나뿐이다.
    /// </summary>
    public static void LinkSupport(Trap trap, Transform support)
    {
        if (support == null)
        {
            return;
        }
        Transform ramp = support.Find("EscapeRamp");
        if (ramp != null)
        {
            EditorAssetUtility.SetReference(trap, "escapeRamp", ramp.gameObject);
        }
    }

    /// <summary>
    /// 나무·풀을 비워 둘 자리 (함정 기준 좌표의 가운데, 반지름). 받침 나무와 숲 나무가 겹치지 않게 한다.
    /// </summary>
    public static void GetClearArea(TrapKind kind, out Vector3 localCenter, out float radius)
    {
        switch (kind)
        {
            case TrapKind.Snare:
                // 고리와 올가미 나무(+X 2.6m) 사이. 숲 나무가 올가미 나무 수관(반지름 약 1.9m)과 겹치지 않게 넉넉히
                localCenter = new Vector3(2.0f, 0f, 0.2f);
                radius = 4.6f;
                break;
            case TrapKind.Pitfall:
                localCenter = Vector3.zero;
                radius = TestMapLayout.PitRimRadius + 0.8f; // 구덩이 + 둘레 (나무가 구덩이 안에 서지 않게)
                break;
            case TrapKind.SwingingLog:
                localCenter = new Vector3(0f, 0f, -2.4f); // 나무 두 그루 + 통나무를 숨긴 뒤쪽 나무까지
                radius = 5.0f;
                break;
            case TrapKind.DartRock:
                localCenter = new Vector3(1.5f, 0f, 0f); // 발판과 바위 사이
                radius = 2.6f;
                break;
            case TrapKind.SpikePlate:
                localCenter = Vector3.zero;
                radius = 1.3f;
                break;
            default:
                ExtraTrapShapes.GetClearArea(kind, out localCenter, out radius);
                break;
        }
    }

    // ------------------------------------------------------------------ 종류별 파일이 같이 쓰는 도움 함수

    public static Transform CreateGroup(string name, Transform parent, Vector3 localPosition)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        group.localPosition = localPosition;
        return group;
    }

    /// <summary>메시 하나짜리 부품 (부모 기준 좌표).</summary>
    public static GameObject CreatePart(string name, Transform parent, Mesh mesh, Material material,
        Vector3 localPosition, Quaternion localRotation, Vector3 scale)
    {
        GameObject part = NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, localRotation, scale, local: true);
        // 작은 부품은 그림자를 받기만 하고 만들지 않는다. 그림자 계산이 줄어 저사양에서 가볍다.
        part.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return part;
    }

    /// <summary>
    /// 유니티 기본 원기둥 (높이 2m, 반지름 0.5m). 충돌체는 지운다 (보기만 하는 부품).
    /// </summary>
    public static Transform CreateCylinder(string name, Transform parent, Material material, bool castShadow)
    {
        GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cylinder.name = name;
        cylinder.transform.SetParent(parent, false);
        MeshRenderer renderer = cylinder.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        if (!castShadow)
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        Object.DestroyImmediate(cylinder.GetComponent<Collider>());
        return cylinder.transform;
    }

    /// <summary>두 점(부모 기준 좌표) 사이에 원기둥 막대를 놓는다. 밧줄, 나뭇가지, 들보.</summary>
    public static Transform CreateStick(string name, Transform parent, Material material,
        Vector3 localFrom, Vector3 localTo, float thickness, bool castShadow)
    {
        Transform stick = CreateCylinder(name, parent, material, castShadow);
        TrapMotion.StretchBetween(stick, parent.TransformPoint(localFrom), parent.TransformPoint(localTo), thickness);
        return stick;
    }

    /// <summary>
    /// 가짜 함정(환각) 모양에 실내용 겉모습을 더한다. 지금 Visual 아래 것들은 "OutdoorLook"으로 묶고,
    /// 옆에 바닥 돌판 덮개 "IndoorLook"을 만든다. 어느 쪽을 켤지는 PhantomObject가 나타날 자리를 보고 정한다.
    /// </summary>
    public static void AddIndoorPhantomLook(PhantomObject phantom, TestMapMaterials materials)
    {
        Transform visual = phantom.transform.Find("Visual");
        Transform outdoor = CreateGroup("OutdoorLook", visual, Vector3.zero);
        // 거꾸로 돌면서 옮긴다 (앞에서부터 옮기면 번호가 당겨져 하나씩 건너뛴다)
        for (int i = visual.childCount - 1; i >= 0; i--)
        {
            Transform child = visual.GetChild(i);
            if (child != outdoor)
            {
                child.SetParent(outdoor, false);
            }
        }
        Transform indoor = CreateGroup("IndoorLook", visual, Vector3.zero);
        MeshRenderer slab = GroundTrapShapes.BuildIndoorCover(indoor, materials.path);
        indoor.gameObject.SetActive(false);

        EditorAssetUtility.SetReference(phantom, "outdoorLook", outdoor.gameObject);
        EditorAssetUtility.SetReference(phantom, "indoorLook", indoor.gameObject);
        EditorAssetUtility.SetReference(phantom, "indoorFloorSlab", slab);
    }

    /// <summary>밟았는지 감지하는 범위 (보이지 않음).</summary>
    public static void AddTrigger(GameObject root, Vector3 size, Vector3 center)
    {
        BoxCollider trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = size;
        trigger.center = center;
    }

    /// <summary>
    /// 풀 몇 포기를 원 둘레에 놓는다. 함정 가장자리의 맨땅 경계를 흐리게 해서 덜 눈에 띄게 한다.
    /// </summary>
    public static void AddGrassRing(Transform parent, TestMapMaterials materials, int count, float radius, float scale, int seed)
    {
        Mesh tuft = NatureMeshLibrary.GetGrassTuft("Grass_Tuft", 7, 0.45f, 0.07f, 41); // 맵의 풀과 같은 메시
        System.Random random = new System.Random(seed);
        for (int i = 0; i < count; i++)
        {
            // 고르게 돌리지 않고 각도와 거리를 조금씩 흔들어 자연스럽게 (CLAUDE.md 11번: 고르게 뿌리지 않는다)
            float angle = (i + (float)random.NextDouble() * 0.6f) / count * Mathf.PI * 2f;
            float distance = radius * (0.85f + (float)random.NextDouble() * 0.3f);
            Vector3 position = new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
            float size = scale * (0.75f + (float)random.NextDouble() * 0.5f);
            CreatePart("GrassTuft", parent, tuft, materials.grassTuft, position,
                Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), Vector3.one * size);
        }
    }

    /// <summary>
    /// 마른 풀줄기를 땅에 눕혀 겹겹이 덮는다 (턱덫 숨기기). 맵의 풀과 같은 머티리얼·색이라 흙 덩어리처럼 튀지 않는다.
    /// 낙엽판(AddLeafLitter)은 두껍고 어두운 둥근 판이라 "흙을 쌓아 숨긴 티"가 났다 (테스트 지적).
    /// 메시 하나라 오브젝트가 1개뿐이다 (성능).
    /// </summary>
    public static void AddLyingStalks(Transform parent, TestMapMaterials materials, int stalkCount, float radius, float clearX, int seed)
    {
        Mesh patch = NatureMeshLibrary.GetLyingStalkPatch("Stalks_Patch" + seed, stalkCount, radius, clearX, seed);
        CreatePart("LyingStalks", parent, patch, materials.grassTuft, Vector3.zero, Quaternion.identity, Vector3.one);
    }

    /// <summary>
    /// 함정과 둘레 바위(입구·둥지)를 다 놓은 뒤 부른다: 바위·벽 같은 단단한 물체 속으로 들어간 풀줄기를 뺀다.
    /// 왜: 풀줄기 덮개는 함정을 만들 때 한 번에 만들어져서, 나중에 놓인 바위를 모른다 (바위가 풀 사이로 뚫고 나옴, 테스트 지적).
    /// 땅(Terrain/Ground)과 함정 자신은 건너뛴다. 맵 만들 때만 도는 에디터 도구다.
    /// </summary>
    public static void TrimStalksAgainstSolids(GameObject trapShape)
    {
        Physics.SyncTransforms();
        MeshFilter[] filters = trapShape.GetComponentsInChildren<MeshFilter>(true);
        Collider[] buffer = new Collider[16];
        for (int f = 0; f < filters.Length; f++)
        {
            if (filters[f].name != "LyingStalks" || filters[f].sharedMesh == null)
            {
                continue;
            }
            Transform patch = filters[f].transform;
            // 같은 맵을 다시 만들어도 같은 이름이 되도록 자리(0.1m 단위)로 이름 짓는다. 이름이 같으면 파일 내용만 바뀐다.
            string meshName = "StalksTrim_" + Mathf.RoundToInt(patch.position.x * 10f) + "_" + Mathf.RoundToInt(patch.position.z * 10f) + "_" + f;
            Mesh trimmed = NatureMeshLibrary.TrimStalkPatch(filters[f].sharedMesh, meshName, localPoint =>
            {
                Vector3 world = patch.TransformPoint(localPoint);
                // 줄기 두께만큼 여유(2cm)를 두고 겹치는 충돌체를 본다
                int count = Physics.OverlapSphereNonAlloc(world, 0.02f, buffer, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    if (!TrapGround.IsGroundCollider(buffer[i]) && !buffer[i].transform.IsChildOf(trapShape.transform))
                    {
                        return true;
                    }
                }
                return false;
            });
            if (trimmed != null)
            {
                filters[f].sharedMesh = trimmed;
            }
        }
    }

    // 함정이 속한 지역 이름: 위로 올라가며 "Region_"으로 시작하는 오브젝트를 찾는다 (맵 만들 때 한 번)
    private static string FindRegionName(Transform start)
    {
        for (Transform t = start; t != null; t = t.parent)
        {
            if (t.name.StartsWith("Region_"))
            {
                return t.name;
            }
        }
        return null;
    }

    // 테마별 단서 조각 하나. 모두 아주 작고, 주변 재질과 비슷하거나 더 어둡다 (번쩍이게 밝은 색은 쓰지 않는다).
    private static GameObject CreateTellPiece(TrapTellStyle style, Transform group, TestMapMaterials materials, Vector3 local,
        float angle, int index, System.Random random)
    {
        Quaternion spin = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
        switch (style)
        {
            case TrapTellStyle.Grass:
            {
                // 풀 결이 눌린 짧은 자국: 둘레 방향으로 누운 가는 마른 줄기 조각 (9cm)
                Vector3 along = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 0.045f;
                Transform stick = CreateStick("TellGrass", group, materials.trapStick, local - along, local + along, 0.008f, false);
                return stick.gameObject;
            }
            case TrapTellStyle.Cave:
            {
                // 작은 물방울: 폐광 못 머리(기준)만큼 보이도록 2cm, 젖은 돌보다 살짝 밝은 먼지색
                // (사용자 2026-12-13: 너무 어둡게 하니 안 보인다. 빛나는 밝은 색은 아니다)
                Mesh drop = NatureMeshLibrary.GetLumpySphere("Lumpy_TellDrop", 1, 0.1f, 884);
                return CreatePart("TellDrop", group, drop, materials.path, local, spin, new Vector3(0.022f, 0.008f, 0.019f));
            }
            case TrapTellStyle.Salt:
            {
                // 소금 결정 몇 알: 먼지색의 아주 작은 알갱이 (1.5cm)
                Mesh grain = NatureMeshLibrary.GetLumpySphere("Lumpy_TellGrain", 1, 0.2f, 885);
                return CreatePart("TellGrain", group, grain, materials.path, local, spin, new Vector3(0.016f, 0.012f, 0.016f));
            }
            case TrapTellStyle.Bog:
            {
                // 늪 단서: 동굴 물방울과 같은 모양·크기, 색만 늪에 맞게 낙엽빛 (사용자 2026-12-13: 거품 모양은 폐기하고
                // 2번 동굴 물방울에 맞추되 색만 다르게). 이끼 재질은 이끼 바닥에 묻혀 안 보여서 쓰지 않는다
                Mesh drop = NatureMeshLibrary.GetLumpySphere("Lumpy_TellDrop", 1, 0.1f, 884);
                return CreatePart("TellDrop", group, drop, materials.trapLeafLitter, local, spin, new Vector3(0.022f, 0.008f, 0.019f));
            }
            case TrapTellStyle.Mine:
            {
                // 못 머리: 두 개만 (홀수 번째는 건너뜀). 어두운 쇠 재질이라 옅게만 비친다 (지름 1.1cm).
                // 사용자 2026-12-13: 이 정도가 알맞다고 했다. 동굴·늪 단서는 이 보임 정도에 맞춘다 (기준 = 폐광 못 머리)
                if (index % 2 == 1)
                {
                    return null;
                }
                Mesh head = NatureMeshLibrary.GetLumpySphere("Lumpy_TellNail", 0, 0.05f, 886);
                return CreatePart("TellNail", group, head, materials.trapDart, local, spin, new Vector3(0.011f, 0.005f, 0.011f));
            }
            default:
                return null; // Stone은 위에서 줄 토막으로 따로 만든다
        }
    }

    /// <summary>
    /// 마른 낙엽 몇 장을 흩어 놓는다. 덮개를 숲 바닥처럼 보이게 한다.
    /// </summary>
    public static void AddLeafLitter(Transform parent, TestMapMaterials materials, int count, float radius, float height, int seed)
    {
        Mesh leaf = NatureMeshLibrary.GetLumpySphere("Lumpy_Leaf", 0, 0.1f, 71);
        System.Random random = new System.Random(seed);
        for (int i = 0; i < count; i++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            // 제곱근: 원 안에 고르게 퍼지게 (그냥 쓰면 가운데에 몰린다)
            float distance = Mathf.Sqrt((float)random.NextDouble()) * radius;
            Vector3 position = new Vector3(Mathf.Cos(angle) * distance, height, Mathf.Sin(angle) * distance);
            CreatePart("Leaf", parent, leaf, materials.trapLeafLitter, position,
                Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f),
                new Vector3(0.13f, 0.012f, 0.08f) * (0.8f + (float)random.NextDouble() * 0.5f));
        }
    }

    /// <summary>
    /// 물체를 그 자리 땅 높이에 맞춘다 (월드 x, z는 그대로 두고 y만 바꾼다).
    /// heightAboveGround: 땅에서 얼마나 위에 둘지 (음수면 땅속으로 묻는다).
    /// </summary>
    public static void PlaceOnGround(Transform target, float heightAboveGround)
    {
        Vector3 position = target.position;
        position.y = TrapGround.HeightAt(position.x, position.z) + heightAboveGround;
        target.position = position;
    }

    public static void MarkStatic(GameObject root)
    {
        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            GameObjectUtility.SetStaticEditorFlags(all[i].gameObject, StaticEditorFlags.BatchingStatic);
        }
    }
}
