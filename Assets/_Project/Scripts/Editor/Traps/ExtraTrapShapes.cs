// =============================================================================
// ExtraTrapShapes.cs  (에디터 전용)
// 역할: 2차 함정 네 종류의 모양과 받침을 만든다: 이빨 덫, 굴러오는 바위, 포자 버섯, 벽 창.
// 붙이는 곳: 어디에도 붙이지 않는다. TrapShapeBuilder(모양 입구)와 TrapPlacer(놓기)가 부른다.
//
// 이 함정들의 공통 생각 (게임의 핵심 = 멀티플레이 심리전과 속이기):
//   - 굴러오는 바위·벽 창은 "밟는 곳"과 "맞는 곳"이 몇 걸음 떨어져 있다. 뒤에서 밟으면 앞사람이 맞는다.
//     실수인지 일부러인지 모르니 의심과 변명이 생긴다.
//   - 포자 버섯은 터지면 몇 초 동안 연막이 된다. 그 안에서 한 일은 밖에서 안 보인다.
//   - 이빨 덫은 한 사람을 몇 초 묶는다. 동료가 기다려 줄지 버리고 갈지가 갈린다.
//   - 환각으로 숨거나 가짜로 생기는 것은 "밟는 부분"(Visual)뿐이다. 맞는 장치(바위, 벽, 창, 포자 구름)는
//     받침에 두어 늘 보인다. 보이지 않는 것에 이유 없이 맞는 일은 없게 한다.
//
// 좌표 약속 (TrapShapeBuilder와 같다): 함정 루트 = 밟는 자리. 앞(+Z) = 길이 이어지는 방향, 오른쪽(+X) = 길 옆.
//   굴러오는 바위: 줄은 루트, 바위 둔덕은 왼쪽(-X) 길 밖, 바위가 지나가는 띠는 앞쪽 RollZ 미터.
//   벽 창: 발판은 루트, 돌벽은 오른쪽(+X) 길 가장자리, 창이 나오는 띠는 앞쪽 SpearZ 미터.
// 받침의 땅 높이는 광선으로 잰다(GroundHeightAt). 어느 맵(테스트 맵, 넓은 협곡, 전시장)에 놓아도 땅에 붙는다.
// =============================================================================
using UnityEditor;
using UnityEngine;

public static class ExtraTrapShapes
{
    // 굴러오는 바위 치수 (RollingBoulderMotion 숫자와 맞춘다)
    public const float RollZ = 3.5f;            // 줄에서 바위가 지나가는 띠까지 앞쪽 거리
    private const float BoulderRadius = 0.65f;  // 지름 1.3m: 사람 가슴 높이
    private const float MoundX = -6.4f;         // 둔덕 가운데 (길 가운데에서 왼쪽)
    private const float RollEndX = 3.0f;        // 바위가 멈추는 자리 (길 오른쪽 밖, 바위 무더기 앞)

    // 벽 창 치수 (SpearWallMotion 숫자와 맞춘다)
    public const float SpearZ = 3.2f;           // 발판에서 창 띠까지 앞쪽 거리
    private const float WallFaceX = 1.55f;      // 길 가운데에서 벽 앞면까지 (길 폭 2.6m의 반 + 0.25m)
    private const float WallThickness = 1.0f;
    private const float WallLength = 3.6f;
    private const float WallHeight = 2.3f;

    private const string MaterialFolder = "Assets/_Project/Art/Materials/Map/Traps"; // 결과물 (.gitignore의 Materials/Map 아래)

    // ------------------------------------------------------------------ 입구

    /// <summary>이 파일이 만드는 종류인지.</summary>
    public static bool Handles(TrapKind kind)
    {
        return kind == TrapKind.JawTrap || kind == TrapKind.RollingBoulder
            || kind == TrapKind.SporePuff || kind == TrapKind.SpearWall;
    }

    /// <summary>함정 모양(밟는 부분 + 움직임 스크립트). TrapShapeBuilder.CreateTrapShape가 부른다.</summary>
    public static void BuildShape(TrapKind kind, GameObject root, Transform visual, TestMapMaterials materials, bool indoor)
    {
        switch (kind)
        {
            case TrapKind.JawTrap: BuildJawTrap(root, visual, materials, indoor); break;
            case TrapKind.RollingBoulder: BuildRollingBoulderWire(root, visual, materials); break;
            case TrapKind.SporePuff: BuildSporePuff(root, visual, materials, indoor); break;
            case TrapKind.SpearWall: BuildSpearWallPlate(root, visual, materials, indoor); break;
        }
    }

    /// <summary>
    /// 받침(맞는 장치와 주변 자연물). 함정 루트를 제자리에 놓은 "다음"에 부른다.
    /// 받침이 필요 없는 종류는 null.
    /// </summary>
    public static Transform BuildSupport(TrapKind kind, GameObject trapShape, Transform parent, TestMapMaterials materials)
    {
        switch (kind)
        {
            case TrapKind.RollingBoulder: return BuildRollingBoulderSupport(trapShape, parent, materials);
            case TrapKind.SpearWall: return BuildSpearWallSupport(trapShape, parent, materials);
            default: return null;
        }
    }

    /// <summary>나무·풀을 비워 둘 자리 (함정 기준 좌표). TrapShapeBuilder.GetClearArea가 부른다.</summary>
    public static void GetClearArea(TrapKind kind, out Vector3 localCenter, out float radius)
    {
        switch (kind)
        {
            case TrapKind.RollingBoulder:
                localCenter = new Vector3(-1.7f, 0f, RollZ * 0.6f); // 둔덕 ~ 길 건너 무더기, 줄까지
                radius = 6.6f;
                break;
            case TrapKind.SpearWall:
                localCenter = new Vector3(0.9f, 0f, SpearZ * 0.55f); // 발판 ~ 벽
                radius = 3.4f;
                break;
            case TrapKind.SporePuff:
                localCenter = Vector3.zero;
                radius = 1.6f;
                break;
            default:
                localCenter = Vector3.zero;
                radius = 1.1f;
                break;
        }
    }

    // ------------------------------------------------------------------ 이빨 덫

    // 낙엽 밑에 벌어져 누운 쇠 이빨 두 쪽. 단서 = 낙엽 사이로 보이는 사슬과 말뚝 머리 (자세히 봐야 보인다).
    private static void BuildJawTrap(GameObject root, Transform visual, TestMapMaterials materials, bool indoor)
    {
        Material iron = materials.trapHole; // 어두운 녹슨 쇠 (채도 낮은 거의 검정)
        // 야외에서는 쇠 틀 전체를 땅속으로 3cm 묻는다: 풀줄기 밑에서 쇠가 비쳐 보이지 않게 (시안 검증).
        // 말뚝 머리만은 묻힌 만큼 도로 올려서 "자세히 보면 보이는" 단서로 남긴다.
        float sink = indoor ? 0f : 0.03f;
        Transform frame = TrapShapeBuilder.CreateGroup("Frame", visual, new Vector3(0f, -sink, 0f));

        // 바닥 틀: 경첩 막대(앞뒤)와 양쪽 스프링 막대(좌우). 땅에 거의 붙어 있다.
        TrapShapeBuilder.CreateStick("HingeRod", frame, iron, new Vector3(0f, 0.025f, -0.24f), new Vector3(0f, 0.025f, 0.24f), 0.022f, false);
        for (int side = -1; side <= 1; side += 2)
        {
            TrapShapeBuilder.CreateStick("SpringBar", frame, iron,
                new Vector3(side * 0.05f, 0.018f, side * 0.2f), new Vector3(side * 0.36f, 0.018f, side * 0.2f), 0.02f, false);
            // 스프링 끝의 고리 (작은 원환)
            Mesh springEye = ProceduralMeshLibrary.GetTorus("Trap_JawSpringEye", 0.04f, 0.009f, 12, 5);
            TrapShapeBuilder.CreatePart("SpringEye", frame, springEye, iron,
                new Vector3(side * 0.38f, 0.02f, side * 0.2f), Quaternion.identity, Vector3.one);
        }

        // 가운데 발판: 둥근 쇠판
        Mesh panMesh = ProceduralMeshLibrary.GetRoundedBox("Trap_JawPan", new Vector3(0.16f, 0.018f, 0.16f), 0.008f, 2);
        GameObject pan = TrapShapeBuilder.CreatePart("Pan", frame, panMesh, iron, new Vector3(0f, 0.03f, 0f), Quaternion.identity, Vector3.one);

        // 이빨 판 두 쪽. 경첩(Pivot) 아래에 "닫혔을 때 위로 선" 모양으로 만들고, JawTrapMotion이 눕혀 둔다.
        Transform leftJaw = BuildJaw("LeftJaw", frame, iron, +1);
        Transform rightJaw = BuildJaw("RightJaw", frame, iron, -1);
        leftJaw.localRotation = Quaternion.Euler(0f, 0f, 84f);
        rightJaw.localRotation = Quaternion.Euler(0f, 0f, -84f);

        // 사슬: 스프링 끝에서 땅에 박힌 말뚝까지 고리 여섯 개. 고리는 번갈아 90도 돌려 엮인 모양.
        Mesh link = ProceduralMeshLibrary.GetTorus("Trap_ChainLink", 0.03f, 0.008f, 10, 5);
        Vector3 chainStart = new Vector3(0.4f, 0.02f, 0.2f);
        Vector3 stakePosition = new Vector3(0.78f, 0f, 0.32f);
        for (int i = 0; i < 6; i++)
        {
            float t = (i + 0.5f) / 6f;
            Vector3 p = Vector3.Lerp(chainStart, stakePosition + Vector3.up * 0.03f, t);
            p.y = 0.012f + Mathf.Sin(t * Mathf.PI) * 0.006f; // 땅에 늘어져 놓인다
            Quaternion r = Quaternion.LookRotation(stakePosition - chainStart) * Quaternion.Euler(i % 2 == 0 ? 0f : 90f, 0f, 90f);
            TrapShapeBuilder.CreatePart("ChainLink", frame, link, iron, p, r, new Vector3(1f, 1.4f, 1f));
        }
        // 말뚝: 나무 말뚝이 땅에 깊이 박히고 머리만 3cm 나온다. 머리에 사슬 고리를 감은 쇠고리.
        Mesh stake = NatureMeshLibrary.GetTaperedCylinder("Trap_JawStake", 0.035f, 0.03f, 0.35f, 7);
        TrapShapeBuilder.CreatePart("Stake", frame, stake, materials.trapStick, stakePosition + Vector3.down * (0.32f - sink * 1.5f), Quaternion.identity, Vector3.one);
        TrapShapeBuilder.CreatePart("StakeRing", frame, ProceduralMeshLibrary.GetTorus("Trap_JawStakeRing", 0.045f, 0.01f, 12, 5), iron,
            stakePosition + Vector3.up * 0.015f, Quaternion.identity, Vector3.one);

        // 숨기기: 바깥은 낙엽, 실내는 흙먼지 색 작은 돌 부스러기 (실내에 야외 낙엽을 쓰지 않는 규칙).
        if (indoor)
        {
            Mesh grit = NatureMeshLibrary.GetLumpySphere("Lumpy_JawGrit", 0, 0.2f, 511);
            System.Random random = new System.Random(512);
            for (int i = 0; i < 12; i++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2f;
                float d = Mathf.Sqrt((float)random.NextDouble()) * 0.42f;
                TrapShapeBuilder.CreatePart("Grit", visual, grit, materials.path, new Vector3(Mathf.Cos(a) * d, 0.02f, Mathf.Sin(a) * d),
                    Quaternion.Euler(0f, a * 57f, 0f), new Vector3(0.05f, 0.02f, 0.04f) * (0.7f + (float)random.NextDouble() * 0.6f));
            }
        }
        else
        {
            // 마른 풀줄기를 눕혀 덮는다. 낙엽판은 두껍고 어두워서 "흙 덩어리를 쌓은" 티가 났다 (테스트 지적).
            // 단서: +X(말뚝·사슬 쪽)는 풀줄기를 덜 덮어 말뚝 머리와 쇠 윤곽이 풀 사이로 살짝 비친다.
            TrapShapeBuilder.AddLyingStalks(visual, materials, 240, 0.55f, 0.42f, 513);
            // 서 있는 풀 한 덩어리는 덫을 두르지 않고 한쪽 바깥에만 (고리 모양이면 "덫 표시"가 된다)
            TrapShapeBuilder.AddGrassRing(TrapShapeBuilder.CreateGroup("SideGrass", visual, new Vector3(-0.85f, 0f, 0.55f)), materials, 3, 0.07f, 0.8f, 514);
        }

        TrapShapeBuilder.AddTrigger(root, new Vector3(0.62f, 0.5f, 0.62f), new Vector3(0f, 0.25f, 0f));

        JawTrapMotion motion = root.AddComponent<JawTrapMotion>();
        EditorAssetUtility.SetReference(motion, "leftJaw", leftJaw);
        EditorAssetUtility.SetReference(motion, "rightJaw", rightJaw);
        EditorAssetUtility.SetReference(motion, "pan", pan.transform);
    }

    // 이빨 판 한 쪽: 경첩에서 위로 선 반원 테 + 안쪽을 향한 이빨. inward = 이빨이 향할 X 방향 (+1 = 오른쪽).
    private static Transform BuildJaw(string name, Transform parent, Material iron, int inward)
    {
        Transform pivot = TrapShapeBuilder.CreateGroup(name, parent, new Vector3(0f, 0.025f, 0f));
        const int Segments = 7;
        const float Radius = 0.22f;
        Mesh tooth = ProceduralMeshLibrary.GetCone("Trap_JawTooth", 0.014f, 0.045f, 5);
        Vector3 previous = new Vector3(0f, 0f, -Radius);
        for (int i = 1; i <= Segments; i++)
        {
            // 반원: 경첩 막대 앞끝(-Z)에서 위로 올라가 뒤끝(+Z)으로 내려온다 (Y-Z 평면)
            float angle = Mathf.PI * i / Segments;
            Vector3 point = new Vector3(0f, Mathf.Sin(angle) * Radius * 0.75f, -Mathf.Cos(angle) * Radius);
            TrapShapeBuilder.CreateStick("JawBar", pivot, iron, previous, point, 0.016f, false);
            if (i < Segments)
            {
                // 이빨: 반대쪽 판을 향해 (X 방향) 뾰족하게. 원뿔은 위(+Y)로 뾰족하므로 Z축으로 돌려 X를 향하게 한다.
                TrapShapeBuilder.CreatePart("Tooth", pivot, tooth, iron, point + new Vector3(inward * 0.02f, 0f, 0f),
                    Quaternion.Euler(0f, 0f, -inward * 90f), Vector3.one);
            }
            previous = point;
        }
        return pivot;
    }

    // ------------------------------------------------------------------ 굴러오는 바위

    // 밟는 부분: 길을 가로지른 흙색 가는 줄 + 양 끝 낮은 말뚝 (흔들 통나무와 같은 숨기기).
    private static void BuildRollingBoulderWire(GameObject root, Transform visual, TestMapMaterials materials)
    {
        const float WireHalf = 1.7f;
        Transform tripwire = TrapShapeBuilder.CreateStick("Tripwire", visual, materials.trapTripwire,
            new Vector3(-WireHalf, 0.09f, 0f), new Vector3(WireHalf, 0.085f, 0f), 0.006f, false);
        Mesh pegStone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        for (int side = -1; side <= 1; side += 2)
        {
            Transform peg = TrapShapeBuilder.CreateCylinder("WirePeg", visual, materials.trapStick, false);
            peg.localPosition = new Vector3(side * (WireHalf + 0.03f), 0.02f, 0f);
            peg.localScale = new Vector3(0.025f, 0.07f, 0.025f);
            TrapShapeBuilder.CreatePart("PegStone", visual, pegStone, materials.boulder,
                new Vector3(side * (WireHalf + 0.2f), 0.02f, -0.1f), Quaternion.Euler(0f, side * 40f, 0f), new Vector3(0.2f, 0.13f, 0.17f));
            TrapShapeBuilder.AddGrassRing(TrapShapeBuilder.CreateGroup("PegGrass", visual, new Vector3(side * WireHalf, 0f, 0f)),
                materials, 4, 0.2f, 0.8f, 520 + side);
        }
        TrapShapeBuilder.AddTrigger(root, new Vector3(WireHalf * 2f, 0.8f, 0.6f), new Vector3(0f, 0.4f, 0f));

        RollingBoulderMotion motion = root.AddComponent<RollingBoulderMotion>();
        EditorAssetUtility.SetReference(motion, "tripwire", tripwire.gameObject);
        // 바위·쐐기·굴러갈 길은 받침을 만들 때 연결한다 (BuildRollingBoulderSupport). 받침이 없으면(가짜 모양)
        // 움직임 스크립트가 스스로 "준비 안 됨"으로 두고 아무것도 하지 않는다.
    }

    private static Transform BuildRollingBoulderSupport(GameObject trapShape, Transform parent, TestMapMaterials materials)
    {
        Transform root = trapShape.transform;
        Transform support = new GameObject(root.name + "_Boulder").transform;
        support.SetParent(parent, false);
        support.SetPositionAndRotation(root.position, root.rotation);

        // 1) 둔덕: 길 왼쪽의 바위 언덕. 아래 절반은 땅에 묻혀 땅과 한 덩어리로 보인다.
        float moundGround = GroundHeightAt(root.TransformPoint(new Vector3(MoundX, 0f, RollZ)), root.position.y);
        Mesh moundMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_BoulderMound", 2, 0.06f, 531);
        GameObject mound = NatureDecorator.CreateMeshObject("Mound", support, moundMesh, materials.cliffRock,
            Vector3.zero, Quaternion.Euler(0f, 25f, 0f), new Vector3(3.0f, 1.9f, 2.7f), local: true);
        mound.transform.position = root.TransformPoint(new Vector3(MoundX, 0f, RollZ)) + Vector3.up * (moundGround - root.position.y - 0.55f);
        MeshCollider moundCollider = mound.AddComponent<MeshCollider>();
        moundCollider.sharedMesh = moundMesh;
        moundCollider.convex = true;
        // 둔덕 위 이끼와 발치의 작은 돌 (땅에 박힌 느낌)
        TrapShapeBuilder.CreatePart("MoundMoss", support, moundMesh, materials.boulderMoss,
            support.InverseTransformPoint(mound.transform.position) + new Vector3(-0.6f, 1.25f, 0.3f), Quaternion.identity, new Vector3(1.4f, 0.25f, 1.2f));
        AddRubble(support, root, materials, new Vector3(MoundX + 2.4f, 0f, RollZ - 2.1f), 4, 0.8f, 532); // 바위가 굴러갈 띠(RollZ ± 0.65m) 밖
        Physics.SyncTransforms();

        // 2) 바위: 둔덕 꼭대기 조금 오른쪽(길 쪽)에 얹힌다. 광선으로 둔덕 면을 재서 정확히 닿게 한다.
        float restX = MoundX + 1.0f;
        Vector3 restTop = root.TransformPoint(new Vector3(restX, 0f, RollZ));
        float restSurface = SurfaceHeightAt(restTop, moundGround);
        Mesh boulderMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_RollingBoulder", 1, 0.05f, 533);
        // 이름에 Boulder·Rock을 넣지 않는다: 겹침 검사(OverlapCheck)가 장식 바위로 보고 둔덕과 닿은 바위를 지울 수 있다.
        GameObject boulder = NatureDecorator.CreateMeshObject("TrapRoller", support, boulderMesh, materials.boulder,
            Vector3.zero, Quaternion.Euler(10f, 40f, 0f), Vector3.one * BoulderRadius, local: true);
        boulder.transform.position = new Vector3(restTop.x, restSurface + BoulderRadius - 0.04f, restTop.z);
        // 위쪽 이끼 한 점: 구를 때 같이 돌아가서 "굴러간다"가 눈에 보인다
        TrapShapeBuilder.CreatePart("BoulderMoss", boulder.transform, boulderMesh, materials.boulderMoss,
            new Vector3(0.1f, 0.72f, 0f), Quaternion.identity, new Vector3(0.6f, 0.32f, 0.55f));
        SphereCollider boulderCollider = boulder.AddComponent<SphereCollider>();
        boulderCollider.radius = 0.95f; // 메시 반지름 1 × 울퉁불퉁함 → 조금 작게

        // 3) 쐐기: 바위 길 쪽 아래를 받친 나무 쐐기 + 박힌 말뚝. 발동하면 바깥으로 넘어진다.
        Vector3 chockLocal = new Vector3(restX + BoulderRadius * 0.85f, 0f, RollZ);
        Vector3 chockWorld = root.TransformPoint(chockLocal);
        float chockGround = SurfaceHeightAt(chockWorld, moundGround);
        Transform chock = new GameObject("Chock").transform;
        chock.SetParent(support, false);
        chock.position = new Vector3(chockWorld.x, chockGround - 0.03f, chockWorld.z);
        chock.rotation = root.rotation;
        Mesh wedge = ProceduralMeshLibrary.GetRoundedBox("Trap_BoulderChock", new Vector3(0.22f, 0.28f, 0.55f), 0.03f, 2);
        TrapShapeBuilder.CreatePart("Wedge", chock, wedge, materials.bark, new Vector3(0f, 0.14f, 0f), Quaternion.Euler(0f, 0f, 12f), Vector3.one);
        Mesh stakeMesh = NatureMeshLibrary.GetTaperedCylinder("Trap_BoulderStake", 0.04f, 0.03f, 0.6f, 7);
        TrapShapeBuilder.CreatePart("ChockStake", support, stakeMesh, materials.trapStick,
            support.InverseTransformPoint(chockWorld) + new Vector3(0.18f, chockGround - root.position.y - 0.35f, 0f), Quaternion.identity, Vector3.one);

        // 4) 줄과 쐐기를 잇는 흙색 밧줄: 왼쪽 말뚝에서 땅을 따라 둔덕 밑까지, 거기서 쐐기까지. (자세히 보면 보이는 단서)
        Vector3 pegLocal = new Vector3(-1.73f, 0.03f, 0f);
        Vector3 bendLocal = new Vector3(MoundX + 2.1f, 0f, RollZ - 0.6f);
        float bendGround = GroundHeightAt(root.TransformPoint(bendLocal), root.position.y);
        Vector3 bend = support.InverseTransformPoint(new Vector3(root.TransformPoint(bendLocal).x, bendGround + 0.025f, root.TransformPoint(bendLocal).z));
        Vector3 chockTie = support.InverseTransformPoint(chock.position + Vector3.up * 0.12f);
        TrapShapeBuilder.CreateStick("PullRope", support, materials.trapTripwire, pegLocal, bend, 0.012f, false);
        TrapShapeBuilder.CreateStick("PullRope", support, materials.trapTripwire, bend, chockTie, 0.012f, false);

        // 5) 굴러갈 길: 바위 자리에서 오른쪽(+X)으로 0.6m마다 땅을 재서 바위 가운데 높이를 정한다.
        //    (둔덕을 내려와 길을 가로질러 RollEndX에서 멈춘다)
        System.Collections.Generic.List<Vector3> track = new System.Collections.Generic.List<Vector3>();
        int crossingIndex = 0;
        float bestCross = float.MaxValue;
        boulderCollider.enabled = false; // 자기 자신을 땅으로 재지 않게
        Physics.SyncTransforms();
        for (float x = restX; x <= RollEndX + 0.001f; x += 0.6f)
        {
            Vector3 p = root.TransformPoint(new Vector3(x, 0f, RollZ));
            float ground = x <= restX + 0.001f ? restSurface : SurfaceHeightAt(p, root.position.y);
            track.Add(new Vector3(p.x, ground + BoulderRadius - 0.04f, p.z));
            if (Mathf.Abs(x) < bestCross)
            {
                bestCross = Mathf.Abs(x);
                crossingIndex = track.Count - 1;
            }
        }
        boulderCollider.enabled = true;

        // 6) 길 건너 바위 무더기: 굴러온 바위가 걸려 멈추는 곳 (멈춘 이유가 보이게)
        AddRubble(support, root, materials, new Vector3(RollEndX + 1.7f, 0f, RollZ), 5, 0.9f, 534);

        // 7) 움직임 연결 (바위와 쐐기는 받침 안에 있어 환각으로 숨지 않는다)
        RollingBoulderMotion motion = trapShape.GetComponent<RollingBoulderMotion>();
        EditorAssetUtility.SetReference(motion, "boulder", boulder.transform);
        EditorAssetUtility.SetReference(motion, "chock", chock);
        EditorAssetUtility.SetReference(motion, "boulderCollider", boulderCollider);
        SerializedObject data = new SerializedObject(motion);
        SerializedProperty points = data.FindProperty("trackPoints");
        points.arraySize = track.Count;
        for (int i = 0; i < track.Count; i++)
        {
            points.GetArrayElementAtIndex(i).vector3Value = track[i];
        }
        data.FindProperty("crossingIndex").intValue = crossingIndex;
        data.FindProperty("radius").floatValue = BoulderRadius;
        data.ApplyModifiedPropertiesWithoutUndo();
        return support;
    }

    // ------------------------------------------------------------------ 포자 버섯

    private static void BuildSporePuff(GameObject root, Transform visual, TestMapMaterials materials, bool indoor)
    {
        Transform puffball = BuildPuffballCluster(visual, materials, indoor);

        // 포자 구름: 루트 바로 아래 (Visual 밖) → 환각으로 버섯이 숨어도 구름은 보인다.
        ParticleSystem cloud = CreateSporeCloud(root.transform);

        TrapShapeBuilder.AddTrigger(root, new Vector3(1.1f, 0.9f, 1.1f), new Vector3(0f, 0.45f, 0f));
        SporePuffMotion motion = root.AddComponent<SporePuffMotion>();
        EditorAssetUtility.SetReference(motion, "puffball", puffball);
        EditorAssetUtility.SetReference(motion, "cloud", cloud);
    }

    /// <summary>
    /// 말불버섯 무리 (큰 것 하나 + 작은 것 넷 + 이끼 방석). 포자 버섯 함정과 "함정 아닌 버섯 무리"가 같은 모양을 쓴다.
    /// 돌려주는 값 = 큰 버섯 (함정이면 쪼그라드는 부분).
    /// </summary>
    /// <param name="indoor">동굴 바닥용: 풀 고리를 빼고 이끼 방석만 둔다 (실내에 야외 풀을 쓰지 않는다, RegionMaterialCheck).</param>
    private static Transform BuildPuffballCluster(Transform parent, TestMapMaterials materials, bool indoor)
    {
        Material puffMaterial = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Trap_Puffball",
            TestMapMaterials.HexColor("#CBBFB4"), 0.1f, null); // 바랜 베이지 (흙빛 맵에서 튀지 않게)
        Material puffDark = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Trap_PuffballSpots",
            TestMapMaterials.HexColor("#9C8F86"), 0.05f, null);

        // 큰 말불버섯: 기준점이 밑바닥이라 쪼그라들 때 땅에 붙은 채 납작해진다.
        Transform puffball = TrapShapeBuilder.CreateGroup("Puffball", parent, Vector3.zero);
        Mesh puffMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_Puffball", 2, 0.035f, 541);
        GameObject body = NatureDecorator.CreateMeshObject("PuffBody", puffball, puffMesh, puffMaterial,
            new Vector3(0f, 0.27f, 0f), Quaternion.identity, new Vector3(0.4f, 0.32f, 0.4f), local: true);
        body.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        // 꼭대기 숨구멍 테와 껍질 무늬 점 (말불버섯으로 읽히게)
        TrapShapeBuilder.CreatePart("Pore", puffball, ProceduralMeshLibrary.GetTorus("Trap_PuffPore", 0.05f, 0.015f, 12, 5), puffDark,
            new Vector3(0f, 0.585f, 0f), Quaternion.identity, Vector3.one);
        Mesh spot = NatureMeshLibrary.GetLumpySphere("Lumpy_PuffSpot", 0, 0.1f, 542);
        for (int i = 0; i < 7; i++)
        {
            float a = i * 2.4f;
            float h = 0.2f + (i % 3) * 0.1f;
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((h - 0.27f) / 0.32f, 2f))) * 0.395f;
            TrapShapeBuilder.CreatePart("Spot", puffball, spot, puffDark, new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r),
                Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a))), new Vector3(0.03f, 0.022f, 0.008f));
        }

        // 작은 말불버섯 무리 (터지지 않는다). 한 무리로 모여 자란다.
        Vector3[] small = { new Vector3(0.42f, 0f, 0.12f), new Vector3(-0.3f, 0f, 0.36f), new Vector3(0.12f, 0f, -0.44f), new Vector3(-0.46f, 0f, -0.18f) };
        float[] sizes = { 0.16f, 0.12f, 0.1f, 0.14f };
        for (int i = 0; i < small.Length; i++)
        {
            NatureDecorator.CreateMeshObject("SmallPuff", parent, puffMesh, puffMaterial, small[i] + Vector3.up * sizes[i] * 0.7f,
                Quaternion.Euler(0f, i * 70f, 0f), new Vector3(sizes[i], sizes[i] * 0.8f, sizes[i]), local: true)
                .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        // 버섯 밑 이끼 방석 (버섯이 땅에서 자란 자리)
        Mesh moss = NatureMeshLibrary.GetLumpySphere("Lumpy_PuffMoss", 1, 0.12f, 543);
        TrapShapeBuilder.CreatePart("Moss", parent, moss, materials.boulderMoss, new Vector3(0f, -0.02f, 0f), Quaternion.identity, new Vector3(0.75f, 0.06f, 0.7f));
        if (!indoor)
        {
            TrapShapeBuilder.AddGrassRing(parent, materials, 5, 0.85f, 0.7f, 544);
        }
        return puffball;
    }

    // 천천히 피어올라 몇 초 머물다 사라지는 연보라 잿빛 구름. 반투명 덩어리가 겹쳐 시야를 가린다.
    // 눈 피로 규칙: 채도 낮게, 밝기 낮게, 생길 때·사라질 때 모두 천천히 (번쩍임 없음).
    private static ParticleSystem CreateSporeCloud(Transform parent)
    {
        GameObject go = new GameObject("SporeCloud");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        ParticleSystem particles = go.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 2.2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.9f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.74f, 0.70f, 0.77f, 0.5f);
        main.gravityModifier = -0.01f;
        main.maxParticles = 48;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, 14),   // 터지는 순간 한 번에
            new ParticleSystem.Burst(0.4f, 8),
            new ParticleSystem.Burst(1.0f, 8),
            new ParticleSystem.Burst(1.7f, 6),
        });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.9f;

        ParticleSystem.LimitVelocityOverLifetimeModule limit = particles.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 0.2f;
        limit.dampen = 0.1f;

        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.9f, 0.7f), new GradientAlphaKey(0f, 1f) });
        color.color = gradient;

        ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.5f));

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = TrapEffectsSetup.CreateOrLoadParticleMaterial();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return particles;
    }

    // ------------------------------------------------------------------ 벽 창

    // 밟는 부분: 길 위의 납작한 돌 하나. 주변 돌과 같은 재질, 이끼·풀이 없고 둘레 틈이 조금 진하다 (단서).
    private static void BuildSpearWallPlate(GameObject root, Transform visual, TestMapMaterials materials, bool indoor)
    {
        Material stone = indoor ? materials.path : materials.boulder;
        Mesh plateMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_SpearPlate", 1, 0.05f, 551);
        GameObject plate = TrapShapeBuilder.CreatePart("Plate", visual, plateMesh, stone,
            new Vector3(0f, 0.012f, 0f), Quaternion.Euler(0f, 15f, 0f), new Vector3(0.5f, 0.06f, 0.44f));
        // 둘레 틈: 발판보다 아주 조금 큰 어두운 테 (땅속으로 스며들게 낮게)
        TrapShapeBuilder.CreatePart("Seam", visual, plateMesh, materials.trapHole,
            new Vector3(0f, -0.012f, 0f), Quaternion.Euler(0f, 15f, 0f), new Vector3(0.53f, 0.04f, 0.47f));
        if (!indoor)
        {
            TrapShapeBuilder.AddGrassRing(visual, materials, 3, 0.62f, 0.6f, 552);
        }
        TrapShapeBuilder.AddTrigger(root, new Vector3(0.8f, 1f, 0.7f), new Vector3(0f, 0.5f, 0f));

        SpearWallMotion motion = root.AddComponent<SpearWallMotion>();
        EditorAssetUtility.SetReference(motion, "plate", plate.transform);
        // reach(창 길이)는 길 폭을 잰 뒤 받침을 만들 때 정한다 (BuildSpearWallSupport)
        // 벽·창은 받침을 만들 때 연결한다 (받침이 없으면 움직임 스크립트가 아무것도 하지 않는다).
    }

    private static Transform BuildSpearWallSupport(GameObject trapShape, Transform parent, TestMapMaterials materials)
    {
        Transform root = trapShape.transform;
        Transform support = new GameObject(root.name + "_Wall").transform;
        support.SetParent(parent, false);
        // 발판은 비탈에 맞춰 기울 수 있지만(GroundAlign) 벽은 똑바로 서야 한다 → 받침은 좌우 방향(yaw)만 따른다.
        support.SetPositionAndRotation(root.position, Quaternion.Euler(0f, root.eulerAngles.y, 0f));

        // 길 폭 재기: 벽 반대쪽(왼쪽)으로 걸어갈 수 있는 거리. 발판 자리와 창 띠 자리 중 좁은 쪽을 쓴다.
        // 왜: 예전엔 창이 길 한가운데까지만 나와서 왼쪽으로 붙어 걸으면 안 맞았고, 발판(0.5m)도 작아 비켜 밟기 쉬웠다 (테스트 지적).
        //     이제 창은 길 반대쪽 가장자리까지 닿고, 밟는 띠도 그 폭만큼 넓어진다. 좁은 길은 짧게, 넓은 길은 길게.
        float pathLeft = MeasureSpearPathLeft(root);
        float reach = WallFaceX + pathLeft - 0.1f;
        AdaptSpearTrigger(root, pathLeft);

        float wallCenterX = WallFaceX + WallThickness * 0.5f;
        float ground = LowestGroundUnder(support, new Vector3(wallCenterX, 0f, SpearZ), WallThickness * 0.5f, WallLength * 0.5f, root.position.y);
        float groundDelta = ground - root.position.y;

        // 1) 돌벽: 땅에 0.25m 묻힌 석벽 + 덮개돌. 옛 원정대가 쌓은 담 (협곡·유적 어디에나 어울리게 바위 재질).
        Mesh wallMesh = ProceduralMeshLibrary.GetRoundedBox("Trap_SpearWallBlock", new Vector3(WallThickness, WallHeight, WallLength), 0.08f, 3);
        GameObject wall = TrapShapeBuilder.CreatePart("Wall", support, wallMesh, materials.cliffRock,
            new Vector3(wallCenterX, groundDelta + WallHeight * 0.5f - 0.25f, SpearZ), Quaternion.identity, Vector3.one);
        wall.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        BoxCollider wallCollider = wall.AddComponent<BoxCollider>();
        wallCollider.size = new Vector3(WallThickness, WallHeight, WallLength);
        Mesh capMesh = ProceduralMeshLibrary.GetRoundedBox("Trap_SpearWallCap", new Vector3(WallThickness + 0.16f, 0.22f, WallLength + 0.2f), 0.06f, 2);
        TrapShapeBuilder.CreatePart("CapStone", support, capMesh, materials.boulder,
            new Vector3(wallCenterX + 0.02f, groundDelta + WallHeight - 0.25f + 0.09f, SpearZ), Quaternion.Euler(0f, 1.5f, 0f), Vector3.one);
        TrapShapeBuilder.CreatePart("CapMoss", support, NatureMeshLibrary.GetLumpySphere("Lumpy_WallMoss", 1, 0.1f, 561), materials.boulderMoss,
            new Vector3(wallCenterX + 0.1f, groundDelta + WallHeight - 0.25f + 0.2f, SpearZ + 0.7f), Quaternion.identity, new Vector3(0.45f, 0.09f, 0.9f));
        // 발치 돌무더기: 벽 앞·뒤 아래를 덮어 땅에 박힌 느낌. 뒤쪽은 창 꼬리가 지나는 곳을 가린다.
        AddRubble(support, support, materials, new Vector3(wallCenterX + 0.75f, 0f, SpearZ - 0.9f), 3, 0.7f, 562);
        AddRubble(support, support, materials, new Vector3(wallCenterX + 0.75f, 0f, SpearZ + 1.0f), 3, 0.7f, 563);
        AddRubble(support, support, materials, new Vector3(wallCenterX, 0f, SpearZ + WallLength * 0.5f + 0.45f), 2, 0.4f, 564); // 벽 끝 (길 밖)

        // 2) 벽 앞면 기준점: 허리 높이(땅 + 0.9m). 오른쪽(+X)이 벽 속, 왼쪽(-X)이 길 쪽.
        Transform wallFace = TrapShapeBuilder.CreateGroup("WallFace", support, new Vector3(WallFaceX, groundDelta + 0.9f, SpearZ));

        // 3) 창 틈: 앞면의 좁고 어두운 틈 다섯 개 (단서: 벽에 왜 틈이 줄지어 있지?)
        float[] slotZ = { -0.7f, -0.35f, 0f, 0.35f, 0.7f };
        float[] slotY = { 0.05f, 0.25f, -0.08f, 0.18f, 0.0f };
        Mesh slotMesh = ProceduralMeshLibrary.GetRoundedBox("Trap_SpearSlot", new Vector3(0.06f, 0.12f, 0.07f), 0.015f, 2);
        for (int i = 0; i < slotZ.Length; i++)
        {
            TrapShapeBuilder.CreatePart("Slot", wallFace, slotMesh, materials.trapHole,
                new Vector3(0.022f, slotY[i], slotZ[i]), Quaternion.identity, Vector3.one);
        }

        // 4) 창: 벽 앞면 기준 +X(벽 속)로 숨어 있다가 -X(길)로 나온다. 숨었을 때는 꺼진다 (SpearWallMotion).
        Transform spears = TrapShapeBuilder.CreateGroup("Spears", wallFace, Vector3.zero);
        Mesh tip = ProceduralMeshLibrary.GetCone("Trap_SpearTip", 0.035f, 0.2f, 6);
        for (int i = 0; i < slotZ.Length; i++)
        {
            Vector3 tipBase = new Vector3(0.08f, slotY[i], slotZ[i]);
            TrapShapeBuilder.CreateStick("Shaft", spears, materials.trapStick, tipBase, tipBase + Vector3.right * (reach + 0.1f), 0.035f, false);
            // 원뿔은 위(+Y)로 뾰족하다 → Z축으로 +90도 돌리면 -X(길 쪽)를 향한다
            TrapShapeBuilder.CreatePart("Tip", spears, tip, materials.trapHole, tipBase + Vector3.left * 0.1f, Quaternion.Euler(0f, 0f, 90f), Vector3.one);
        }
        spears.gameObject.SetActive(false);

        SpearWallMotion motion = trapShape.GetComponent<SpearWallMotion>();
        SetFloat(motion, "reach", reach); // 창이 길 반대쪽 가장자리까지 닿는다 (맞는 구역도 같은 길이)
        EditorAssetUtility.SetReference(motion, "spears", spears);
        EditorAssetUtility.SetReference(motion, "wallFace", wallFace);
        motion.enabled = true;

        return support;
    }

    // 길 폭 범위 (벽 앞면 기준 왼쪽 열린 거리). 너무 좁아도 창이 한 사람 폭은 덮고, 너무 넓어도 창이 지나치게 길지 않게.
    private const float MinPathLeft = 1.1f;
    private const float MaxPathLeft = 2.4f;
    private const float TriggerDepth = 1.1f;     // 밟는 띠의 앞뒤 길이 (걸음 한 번보다 길어서 건너뛸 수 없다)

    // 발판 자리와 창 띠 자리에서 왼쪽으로 열린 거리를 재서 더 좁은 쪽을 쓴다 (맵 만들 때만 돈다).
    private static float MeasureSpearPathLeft(Transform shapeRoot)
    {
        float yaw = shapeRoot.eulerAngles.y;
        TrapSiteProbe.MeasureGap(shapeRoot.position, yaw, shapeRoot, out float plateLeft, out _);
        Vector3 wallLine = shapeRoot.position + TrapSiteProbe.ForwardOf(yaw) * SpearZ;
        TrapSiteProbe.MeasureGap(wallLine, yaw, shapeRoot, out float wallLeft, out _);
        return Mathf.Clamp(Mathf.Min(plateLeft, wallLeft), MinPathLeft, MaxPathLeft);
    }

    // 밟는 띠를 길 폭에 맞춘다: 왼쪽 끝(-pathLeft)부터 벽 앞(WallFaceX) 바로 앞까지. 발판 돌은 그 위에 흩어 깐다.
    private static void AdaptSpearTrigger(Transform shapeRoot, float pathLeft)
    {
        BoxCollider trigger = shapeRoot.GetComponent<BoxCollider>();
        float left = -pathLeft + 0.1f;
        float right = WallFaceX - 0.1f;
        trigger.size = new Vector3(right - left, 1f, TriggerDepth);
        trigger.center = new Vector3((left + right) * 0.5f, 0.5f, 0f);

        // 띠 위에 납작한 돌 몇 개를 더 깐다 (같은 재질, 서로 다른 크기). 한 장짜리 발판만 있으면 "저기만 조심하면 된다"가 되고,
        // 길 전체가 같은 포장돌이면 어디를 밟아도 자연스럽다. 숨기기 위해 Visual 아래에 둔다 (환각이 같이 숨긴다).
        Transform visual = shapeRoot.Find("Visual");
        Transform plate = visual != null ? visual.Find("Plate") : null;
        if (plate == null)
        {
            return;
        }
        MeshRenderer source = plate.GetComponent<MeshRenderer>();
        MeshFilter sourceFilter = plate.GetComponent<MeshFilter>();
        System.Random random = new System.Random(577);
        float x = left + 0.3f;
        int index = 0;
        while (x < right - 0.25f)
        {
            if (Mathf.Abs(x) > 0.4f) // 가운데 발판 자리는 이미 있다
            {
                float z = ((float)random.NextDouble() - 0.5f) * 0.4f;
                float sizeX = 0.34f + (float)random.NextDouble() * 0.2f;
                float sizeZ = 0.3f + (float)random.NextDouble() * 0.2f;
                GameObject stone = TrapShapeBuilder.CreatePart("PlateStone" + index, visual, sourceFilter.sharedMesh, source.sharedMaterial,
                    new Vector3(x, 0.012f, z), Quaternion.Euler(0f, (float)random.NextDouble() * 60f, 0f), new Vector3(sizeX, 0.06f, sizeZ));
                // 옆으로 비탈이면 가운데 판 높이를 그대로 쓰면 뜨거나 묻힌다 → 그 자리 땅 높이에 맞춘다
                Vector3 world = stone.transform.position;
                stone.transform.position = new Vector3(world.x, GroundHeightAt(world, world.y - 0.012f) + 0.012f, world.z);
            }
            x += 0.55f + (float)random.NextDouble() * 0.25f;
            index++;
        }
    }

    // ------------------------------------------------------------------ 도움 함수

    // 둘레에 반쯤 묻힌 돌 몇 개 (localCenter = 함정 루트 기준). 단단한 돌이라 충돌체를 붙인다.
    private static void AddRubble(Transform support, Transform root, TestMapMaterials materials, Vector3 localCenter, int count, float spread, int seed)
    {
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_TrapRubble_" + seed, 1, 0.14f, seed);
        System.Random random = new System.Random(seed);
        for (int i = 0; i < count; i++)
        {
            float a = (i + (float)random.NextDouble() * 0.7f) / count * Mathf.PI * 2f;
            float d = spread * (0.35f + (float)random.NextDouble() * 0.5f);
            Vector3 local = localCenter + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
            Vector3 world = root.TransformPoint(local);
            float size = 0.28f + (float)random.NextDouble() * 0.25f;
            float ground = GroundHeightAt(world, root.position.y);
            GameObject stone = NatureDecorator.CreateMeshObject("Rubble", support, rock, materials.boulder, Vector3.zero,
                Quaternion.Euler((float)random.NextDouble() * 30f, (float)random.NextDouble() * 360f, 0f), new Vector3(size, size * 0.75f, size * 1.1f), local: true);
            stone.transform.position = new Vector3(world.x, ground + size * 0.25f, world.z); // 아래 약 절반이 땅속
            if (size > 0.4f)
            {
                MeshCollider collider = stone.AddComponent<MeshCollider>();
                collider.sharedMesh = rock;
                collider.convex = true;
            }
        }
    }

    /// <summary>
    /// world 지점 바로 아래 단단한 땅 높이 (트리거·함정 자신은 무시). 못 찾으면 fallback.
    /// 테스트 맵 공식(TestMapLayout)이 아니라 실제 충돌체를 재므로 어느 맵에서도 맞다.
    /// </summary>
    public static float GroundHeightAt(Vector3 world, float fallback)
    {
        Physics.SyncTransforms();
        return RaycastDown(world, fallback);
    }

    // 둔덕·돌처럼 이미 놓은 받침까지 포함한 맨 위 면 높이 (SyncTransforms는 부르는 쪽이 한 번만)
    private static float SurfaceHeightAt(Vector3 world, float fallback)
    {
        return RaycastDown(world, fallback);
    }

    private static float RaycastDown(Vector3 world, float fallback)
    {
        Vector3 from = new Vector3(world.x, world.y + 8f, world.z);
        if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }
        return fallback;
    }

    // 벽 밑 네 귀퉁이와 가운데 중 가장 낮은 땅 (벽 밑이 뜨지 않게 가장 낮은 곳에 맞추고, 높은 쪽은 땅에 묻힌다)
    private static float LowestGroundUnder(Transform root, Vector3 localCenter, float halfX, float halfZ, float fallback)
    {
        Physics.SyncTransforms();
        float lowest = float.MaxValue;
        for (int ix = -1; ix <= 1; ix++)
        {
            for (int iz = -1; iz <= 1; iz++)
            {
                Vector3 world = root.TransformPoint(localCenter + new Vector3(ix * halfX, 0f, iz * halfZ));
                lowest = Mathf.Min(lowest, RaycastDown(world, fallback));
            }
        }
        return lowest;
    }

    private static void SetFloat(Object component, string fieldName, float value)
    {
        SerializedObject serialized = new SerializedObject(component);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError("[ExtraTrapShapes] " + component.GetType().Name + "에 " + fieldName + " 칸이 없습니다.");
            return;
        }
        property.floatValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
