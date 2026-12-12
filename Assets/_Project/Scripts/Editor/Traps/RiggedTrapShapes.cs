// =============================================================================
// RiggedTrapShapes.cs  (에디터 전용)
// 역할: 장치가 달린 함정 두 종류의 모양을 만든다: 흔들 통나무, 독침 바위.
//       두 함정은 주변 자연물(나무 두 그루와 들보, 큰 바위)이 받침이 되어야 해서 받침도 여기서 만든다.
// 붙이는 곳: 어디에도 붙이지 않는다. TrapShapeBuilder가 부른다.
//
// 숨기는 원칙과 단서 (CLAUDE.md 11번):
//   흔들 통나무 = 통나무는 나무 위 잎 덩어리 속에 숨어 있다. 단서는 길을 가로지른 아주 가는 줄(노을빛에 반짝임)과
//                 고개를 들면 보이는 들보·밧줄.
//   독침 바위   = 독침 구멍은 큰 바위 옆면의 작은 검은 점 세 개. 발판 돌은 이끼가 없이 깨끗하다.
// 받침 규칙: 나무 줄기는 땅에 0.3m 묻고, 들보는 두 나무에 걸치고, 큰 바위는 땅에 반쯤 묻는다 (떠 보이지 않게).
// =============================================================================
using UnityEngine;

public static class RiggedTrapShapes
{
    // 흔들 통나무 치수 (SwingingLogMotion의 숫자와 맞춘다)
    private const float BeamHeight = 5.2f;      // 들보 높이 = 흔들리는 중심
    private const float LogRopeLength = 3.9f;   // 중심에서 통나무 가운데까지 → 가장 아래일 때 통나무가 땅에서 약 1.3m (몸통 높이)
    private const float RestAngle = 75f;        // 숨어 있을 때 뒤로 젖혀진 각도
    private const float TreeSideOffset = 2.7f;  // 길 가운데에서 양쪽 나무까지 거리 (길 폭 2.6m보다 넓게)

    // ------------------------------------------------------------------ 흔들 통나무

    public static void BuildSwingingLog(GameObject root, Transform visual, TestMapMaterials materials)
    {
        // 길을 가로지른 가는 줄과 양 끝의 작은 말뚝. 줄만 끊어지고 말뚝은 남는다.
        // 숨기기 (테스트 지적: 밝은 줄이 너무 티 났다): 흙색의 아주 가는 줄을 발목보다 낮게(9cm),
        // 말뚝은 땅 위로 8cm만 나오고 돌과 풀 포기 옆에 숨긴다. 줄이 지나가는 자리에도 풀을 몇 포기 둔다.
        float wireHalf = 1.7f;
        Transform tripwire = TrapShapeBuilder.CreateStick("Tripwire", visual, materials.trapTripwire,
            new Vector3(-wireHalf, 0.09f, 0f), new Vector3(wireHalf, 0.085f, 0f), 0.006f, false);
        Mesh pegStone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        for (int side = -1; side <= 1; side += 2)
        {
            Transform peg = TrapShapeBuilder.CreateCylinder("WirePeg", visual, materials.trapStick, false);
            peg.localPosition = new Vector3(side * (wireHalf + 0.03f), 0.02f, 0f);
            peg.localScale = new Vector3(0.025f, 0.07f, 0.025f); // 높이 0.14m 중 0.06m는 땅속
            TrapShapeBuilder.CreatePart("PegStone", visual, pegStone, materials.boulder,
                new Vector3(side * (wireHalf + 0.2f), 0.02f, 0.12f), Quaternion.Euler(0f, side * 35f, 0f), new Vector3(0.22f, 0.14f, 0.18f));
            TrapShapeBuilder.AddGrassRing(TrapShapeBuilder.CreateGroup("PegGrass", visual, new Vector3(side * wireHalf, 0f, 0f)),
                materials, 4, 0.2f, 0.8f, 410 + side);
        }
        TrapShapeBuilder.AddGrassRing(TrapShapeBuilder.CreateGroup("WireGrass", visual, Vector3.zero), materials, 3, 0.9f, 0.7f, 413);

        // 흔들리는 중심(들보에 묶인 곳). 자식: 밧줄 두 줄과 통나무.
        Transform pivot = TrapShapeBuilder.CreateGroup("Pivot", visual, new Vector3(0f, BeamHeight, 0f));
        Transform log = TrapShapeBuilder.CreateCylinder("Log", pivot, materials.bark, true);
        log.localPosition = new Vector3(0f, -LogRopeLength, 0f);
        log.localRotation = Quaternion.Euler(0f, 0f, 90f); // 원기둥을 눕혀 길을 가로지르게
        log.localScale = new Vector3(0.52f, 1.3f, 0.52f);   // 지름 0.52m, 길이 2.6m
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 0.9f;
            TrapShapeBuilder.CreateStick("LogRope", pivot, materials.rope,
                new Vector3(x, 0f, 0f), new Vector3(x, -LogRopeLength + 0.24f, 0f), 0.03f, false);
            // 통나무를 감은 밧줄 (고리)
            Mesh wrap = ProceduralMeshLibrary.GetTorus("Trap_LogRopeWrap", 0.28f, 0.025f, 14, 5);
            TrapShapeBuilder.CreatePart("RopeWrap", pivot, wrap, materials.rope,
                new Vector3(x, -LogRopeLength, 0f), Quaternion.Euler(0f, 0f, 90f), Vector3.one);
        }
        pivot.localRotation = Quaternion.Euler(RestAngle, 0f, 0f); // 뒤로 젖혀 잎 속에 숨긴다

        // 줄 위에 얇게 겹친 감지 범위. 줄을 넘으려면 반드시 지나가야 한다.
        TrapShapeBuilder.AddTrigger(root, new Vector3(wireHalf * 2f, 0.8f, 0.6f), new Vector3(0f, 0.4f, 0f));

        SwingingLogMotion motion = root.AddComponent<SwingingLogMotion>();
        EditorAssetUtility.SetReference(motion, "pivot", pivot);
        EditorAssetUtility.SetReference(motion, "tripwire", tripwire.gameObject);
        SetFloat(motion, "impactDelay", 0.35f);
        SetFloat(motion, "restAngle", RestAngle);
        SetFloat(motion, "ropeLength", LogRopeLength);
    }

    /// <summary>
    /// 길 양쪽의 나무 두 그루, 그 사이 들보, 통나무를 가리는 잎 덩어리.
    /// 함정 루트(trapRoot)를 제자리에 놓은 뒤에 부른다.
    /// </summary>
    public static void BuildSwingingLogSupport(Transform trapRoot, Transform parent, TestMapMaterials materials)
    {
        Transform support = new GameObject(trapRoot.name + "_Trees").transform;
        support.SetParent(parent, false);
        support.SetPositionAndRotation(trapRoot.position, trapRoot.rotation);

        Mesh trunkMesh = NatureMeshLibrary.GetTaperedCylinder("Trap_BigTrunk", 0.3f, 0.17f, 7.3f, 8);
        Mesh canopy = NatureMeshLibrary.GetLumpySphere("Lumpy_Canopy_B", 1, 0.12f, 12);

        for (int side = -1; side <= 1; side += 2)
        {
            // 줄기: 땅속 0.3m부터. 각 나무 자리의 실제 땅 높이에 맞춘다.
            GameObject trunk = NatureDecorator.CreateMeshObject("Trunk", support, trunkMesh, materials.bark,
                new Vector3(side * TreeSideOffset, 0f, 0f), Quaternion.identity, Vector3.one, local: true);
            TrapShapeBuilder.PlaceOnGround(trunk.transform, -0.3f);
            CapsuleCollider body = trunk.AddComponent<CapsuleCollider>();
            body.radius = 0.3f;
            body.height = 7.3f;
            body.center = new Vector3(0f, 3.65f, 0f);

            // 나무 꼭대기 잎 (들보 위)
            float trunkTop = trunk.transform.localPosition.y + 7f;
            NatureDecorator.CreateMeshObject("Canopy", support, canopy, side < 0 ? materials.leavesTeal : materials.leavesSage,
                new Vector3(side * TreeSideOffset, trunkTop - 0.4f, 0f), Quaternion.Euler(0f, side * 30f, 0f), new Vector3(2.1f, 1.5f, 2.1f), local: true);
        }

        BuildLogHidingTree(support, trunkMesh, materials);

        // 들보: 두 나무에 걸친 통나무 막대. 함정 루트 높이 기준이라 나무 땅 높이가 달라도 두 줄기에 걸린다.
        TrapShapeBuilder.CreateStick("Beam", support, materials.bark,
            new Vector3(-TreeSideOffset - 0.15f, BeamHeight, 0f), new Vector3(TreeSideOffset + 0.15f, BeamHeight, 0f), 0.22f, true);
        // 밧줄이 들보에 묶인 매듭
        Mesh knot = ProceduralMeshLibrary.GetTorus("Trap_BeamKnot", 0.13f, 0.03f, 12, 5);
        for (int side = -1; side <= 1; side += 2)
        {
            TrapShapeBuilder.CreatePart("Knot", support, knot, materials.rope,
                new Vector3(side * 0.9f, BeamHeight, 0f), Quaternion.Euler(0f, 0f, 90f), Vector3.one);
        }

        // 받침은 움직이지 않으므로 묶어서 한 번에 그린다 (정적 배칭).
        TrapShapeBuilder.MarkStatic(support.gameObject);
    }

    /// <summary>
    /// 뒤로 젖혀 둔 통나무를 숨기는 뒤쪽 나무 한 그루. 줄기에서 갈라진 가지 끝마다 잎 덩어리가 달려 통나무를 감싼다.
    /// 예전엔 양쪽 나무에서 뒤로 뻗은 가는 가지 끝에 잎 덩어리만 허공에 떠 있어서,
    /// 앞에서는 괜찮아도 옆에서 보면 잎이 튀어나와 보였다 (테스트 지적). 지금은 잎을 받치는 줄기가 바로 뒤에 서 있다.
    /// </summary>
    private static void BuildLogHidingTree(Transform support, Mesh trunkMesh, TestMapMaterials materials)
    {
        float hiddenLogHeight = BeamHeight - LogRopeLength * Mathf.Cos(RestAngle * Mathf.Deg2Rad); // 약 4.2m
        float hiddenLogBack = LogRopeLength * Mathf.Sin(RestAngle * Mathf.Deg2Rad);                 // 약 3.8m 뒤
        float treeBack = hiddenLogBack + 1.0f; // 통나무보다 1m 더 뒤에 줄기 (흔들려 나올 때 줄기에 부딪히지 않게)

        GameObject trunk = NatureDecorator.CreateMeshObject("BackTrunk", support, trunkMesh, materials.bark,
            new Vector3(0f, 0f, -treeBack), Quaternion.identity, new Vector3(0.95f, 0.88f, 0.95f), local: true);
        TrapShapeBuilder.PlaceOnGround(trunk.transform, -0.3f);
        CapsuleCollider body = trunk.AddComponent<CapsuleCollider>();
        body.radius = 0.3f;
        body.height = 7.3f;
        body.center = new Vector3(0f, 3.65f, 0f);
        float trunkTop = trunk.transform.localPosition.y + 7.3f * 0.88f;

        Mesh[] canopies =
        {
            NatureMeshLibrary.GetLumpySphere("Lumpy_Canopy_A", 1, 0.12f, 11),
            NatureMeshLibrary.GetLumpySphere("Lumpy_Canopy_B", 1, 0.12f, 12),
            NatureMeshLibrary.GetLumpySphere("Lumpy_Canopy_C", 1, 0.12f, 13),
        };
        // 잎 덩어리: 통나무 양 끝(x ±0.9)과 가운데 위, 줄기 꼭대기. 통나무(길이 2.6m)가 어느 옆에서도 보이지 않게
        // 덩어리끼리 조금씩 겹쳐 하나의 수관처럼 만든다. 아랫면은 땅에서 3m 넘게 (사람 머리 위).
        Vector3[] clumps =
        {
            new Vector3(-0.95f, hiddenLogHeight + 0.1f, -hiddenLogBack - 0.1f),
            new Vector3(0.95f, hiddenLogHeight + 0.15f, -hiddenLogBack + 0.05f),
            new Vector3(0f, hiddenLogHeight + 0.75f, -hiddenLogBack - 0.4f),
            new Vector3(0.2f, trunkTop + 0.3f, -treeBack + 0.2f),
        };
        Vector3[] sizes =
        {
            new Vector3(1.35f, 1.0f, 1.25f),
            new Vector3(1.3f, 1.05f, 1.2f),
            new Vector3(1.6f, 1.1f, 1.5f),
            new Vector3(1.7f, 1.3f, 1.6f),
        };
        Material[] leaves = { materials.leavesTeal, materials.leavesSage, materials.leavesTeal, materials.leavesSage };
        for (int i = 0; i < clumps.Length; i++)
        {
            // 가지: 줄기에서 잎 덩어리 아랫부분까지 (잎만 떠 있지 않게)
            Vector3 branchStart = new Vector3(0f, Mathf.Min(clumps[i].y - 0.9f, trunkTop - 0.6f), -treeBack);
            Vector3 branchEnd = clumps[i] - Vector3.up * (sizes[i].y * 0.35f);
            if ((branchEnd - branchStart).sqrMagnitude > 0.04f)
            {
                TrapShapeBuilder.CreateStick("Branch", support, materials.bark, branchStart, branchEnd, 0.11f, true);
            }
            NatureDecorator.CreateMeshObject("Canopy", support, canopies[i % canopies.Length], leaves[i],
                clumps[i], Quaternion.Euler(0f, 35f + i * 60f, 0f), sizes[i], local: true);
        }
    }

    // ------------------------------------------------------------------ 독침 바위

    // 독침이 나오는 구멍 위치 (함정 루트 기준). 큰 바위의 발판 쪽 옆면.
    private static readonly Vector3[] HolePositions =
    {
        new Vector3(2.0f, 0.72f, -0.18f),
        new Vector3(1.98f, 0.86f, 0.02f),
        new Vector3(2.02f, 0.78f, 0.2f),
    };

    public static void BuildDartRock(GameObject root, Transform visual, TestMapMaterials materials)
    {
        // 발판 돌: 주변 돌과 같은 색이지만 이끼가 없고 살짝 들떠 있다 (단서).
        Mesh plateMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_DartPlate", 1, 0.06f, 81);
        GameObject plate = TrapShapeBuilder.CreatePart("Plate", visual, plateMesh, materials.boulder,
            new Vector3(0f, 0.015f, 0f), Quaternion.Euler(0f, 25f, 0f), new Vector3(0.5f, 0.07f, 0.42f));
        TrapShapeBuilder.AddGrassRing(visual, materials, 3, 0.55f, 0.6f, 401);

        // 독침 3개: 평소 꺼져 있다 (DartRockMotion이 날릴 때만 켠다). 앞쪽(+Z)이 날아가는 방향.
        Transform dartGroup = TrapShapeBuilder.CreateGroup("Darts", visual, Vector3.zero);
        Mesh tipMesh = ProceduralMeshLibrary.GetCone("Trap_DartTip", 0.012f, 0.05f, 5);
        for (int i = 0; i < HolePositions.Length; i++)
        {
            Transform dart = TrapShapeBuilder.CreateGroup("Dart", dartGroup, HolePositions[i]);
            TrapShapeBuilder.CreateStick("Shaft", dart, materials.trapDart,
                new Vector3(0f, 0f, -0.11f), new Vector3(0f, 0f, 0.1f), 0.012f, false);
            TrapShapeBuilder.CreatePart("Tip", dart, tipMesh, materials.trapSpikeWood,
                new Vector3(0f, 0f, 0.12f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
            // 꼬리 깃 (흐린 살구색 천 조각)
            TrapShapeBuilder.CreatePart("Fletch", dart, plateMesh, materials.flagCloth,
                new Vector3(0f, 0f, -0.1f), Quaternion.identity, new Vector3(0.025f, 0.006f, 0.04f));
            dart.gameObject.SetActive(false);
        }

        // 구멍 위치(빈 오브젝트). 보이는 구멍은 받침 바위에 그린다.
        Transform holeGroup = TrapShapeBuilder.CreateGroup("DartHoles", root.transform, Vector3.zero);
        for (int i = 0; i < HolePositions.Length; i++)
        {
            TrapShapeBuilder.CreateGroup("Hole", holeGroup, HolePositions[i]);
        }

        TrapShapeBuilder.AddTrigger(root, new Vector3(0.8f, 1f, 0.7f), new Vector3(0f, 0.5f, 0f));

        DartRockMotion motion = root.AddComponent<DartRockMotion>();
        EditorAssetUtility.SetReference(motion, "plate", plate.transform);
        EditorAssetUtility.SetReference(motion, "dartGroup", dartGroup);
        EditorAssetUtility.SetReference(motion, "holeGroup", holeGroup);
    }

    /// <summary>
    /// 발판 옆(함정 기준 +X 쪽)의 큰 바위. 구멍 세 개와 이끼가 있다. 함정 루트를 제자리에 놓은 뒤에 부른다.
    /// </summary>
    public static void BuildDartRockSupport(Transform trapRoot, Transform parent, TestMapMaterials materials)
    {
        Transform support = new GameObject(trapRoot.name + "_Boulder").transform;
        support.SetParent(parent, false);
        support.SetPositionAndRotation(trapRoot.position, trapRoot.rotation);

        // 바위 자리의 땅이 발판 자리보다 높거나 낮을 수 있다. 그 차이만큼 바위와 구멍을 같이 올리고 내린다.
        Vector3 boulderWorld = trapRoot.TransformPoint(new Vector3(2.85f, 0f, 0f));
        float groundDelta = TestMapLayout.GetSurfaceHeight(boulderWorld.x, boulderWorld.z) - trapRoot.position.y;
        support.position += Vector3.up * groundDelta;
        Transform holeGroup = trapRoot.Find("DartHoles");
        if (holeGroup != null)
        {
            holeGroup.localPosition = new Vector3(0f, groundDelta, 0f);
        }
        Transform dartGroup = trapRoot.Find("Visual/Darts");
        if (dartGroup != null)
        {
            dartGroup.localPosition = new Vector3(0f, groundDelta, 0f);
        }

        // 큰 바위: 가운데가 땅 위 0.35m라서 아래쪽 0.6m 정도는 땅에 묻힌다.
        Mesh boulderMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_DartBoulder", 1, 0.07f, 82);
        GameObject boulder = NatureDecorator.CreateMeshObject("Boulder", support, boulderMesh, materials.boulder,
            new Vector3(2.85f, 0.35f, 0f), Quaternion.Euler(0f, 10f, 0f), new Vector3(1.0f, 0.95f, 1.1f), local: true);
        MeshCollider collider = boulder.AddComponent<MeshCollider>();
        collider.sharedMesh = boulderMesh;
        collider.convex = true;

        // 꼭대기 이끼 (발판 돌에는 없는 이끼라서, 둘을 비교하면 발판이 수상해 보인다)
        TrapShapeBuilder.CreatePart("Moss", support, boulderMesh, materials.boulderMoss,
            new Vector3(2.95f, 1.15f, 0.05f), Quaternion.identity, new Vector3(0.62f, 0.2f, 0.66f));

        // 구멍: 아주 작은 어두운 점. 바위 옆면에 살짝 박는다.
        Mesh holeMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_DartHole", 0, 0f, 83);
        for (int i = 0; i < HolePositions.Length; i++)
        {
            TrapShapeBuilder.CreatePart("Hole", support, holeMesh, materials.trapHole,
                HolePositions[i] + new Vector3(-0.04f, 0f, 0f), Quaternion.identity, new Vector3(0.03f, 0.032f, 0.032f));
        }

        // 바위 발치의 흙과 풀 (땅에 박힌 느낌)
        TrapShapeBuilder.AddGrassRing(TrapShapeBuilder.CreateGroup("BaseGrass", support, new Vector3(2.85f, 0f, 0f)),
            materials, 5, 1.05f, 0.9f, 402);

        TrapShapeBuilder.MarkStatic(support.gameObject);
    }

    private static void SetFloat(Object component, string fieldName, float value)
    {
        UnityEditor.SerializedObject serialized = new UnityEditor.SerializedObject(component);
        UnityEditor.SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError("[RiggedTrapShapes] " + component.GetType().Name + "에 " + fieldName + " 칸이 없습니다.");
            return;
        }
        property.floatValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
