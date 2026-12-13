// =============================================================================
// LookoutTowerBuilder.cs  (에디터 전용)
// 역할: 먼저 왔던 탐험대가 협곡을 살피려고 세운 낡은 전망대를 만든다. 사다리로 올라가는 높은 곳(높낮이 있는 길)이자
//       멀리서도 보이는 길잡이(랜드마크). 쓰임새: 올라가면 협곡 건너 북쪽 길 끝(다음 지역 굴)이 보이고,
//       발판의 망원경 받침과 지도판이 그쪽을 가리킨다. 꼭대기 발판에는 보물을 하나 둔다 (올라간 사람만 얻는다).
//       버려진 흔적: 해진 천 차양, 덧댄 판자, 밧줄 묶음, 걸린 랜턴·물통, 놓고 간 배낭, 부서진 난간 한 칸.
// 붙이는 곳: 어디에도 붙이지 않는다. ExpeditionMapBuilder가 협곡 지역에 하나 세운다.
//
// 모양 (2m 캐릭터 기준):
//   - 기둥 네 개 (땅에 30cm 박힘, 밑동에 돌), 발판 높이 3.2m, 발판 2.4m x 2.4m, 난간 높이 1m
//   - 사다리는 남쪽 면에 거의 세로로 (약 12도 기울기). 사다리 앞의 보이지 않는 구역(LadderZone)에 들어가면 W/S로 오르내린다.
//   - 사다리 쪽 난간은 비워 둔다 (올라와서 발판으로 넘어가는 입구)
// =============================================================================
using UnityEngine;

public static class LookoutTowerBuilder
{
    public const float DeckHeight = 3.2f;
    private const float HalfDeck = 1.2f;
    private const float RailHeight = 1.0f;

    /// <summary>
    /// 망루를 세우고, 꼭대기 발판 위 보물 자리(월드)를 돌려준다.
    /// position = 망루 가운데 (x, z), groundHeight = 땅 높이, yaw = 사다리 면이 보는 방향 (0 = 남쪽(-Z)에 사다리)
    /// </summary>
    public static Vector3 Build(Transform parent, TestMapMaterials materials, Vector2 position, float groundHeight, float yaw)
    {
        GameObject tower = new GameObject("LookoutTower");
        tower.transform.SetParent(parent, false);
        tower.transform.SetPositionAndRotation(new Vector3(position.x, groundHeight, position.y), Quaternion.Euler(0f, yaw, 0f));
        Transform root = tower.transform;
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);

        // 기둥 네 개: 땅에 박히고 난간 꼭대기까지 이어진다
        float postLength = DeckHeight + RailHeight + 0.3f;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 foot = new Vector3(sx * (HalfDeck - 0.1f), 0f, sz * (HalfDeck - 0.1f));
                Cylinder(root, "Post", foot + Vector3.up * (postLength * 0.5f - 0.3f), postLength, 0.09f, Quaternion.identity, materials.bark, true);
                NatureDecorator.CreateMeshObject("FootStone", root, stone, materials.boulder,
                    foot + new Vector3(sx * 0.18f, 0.04f, sz * 0.12f), Quaternion.Euler(0f, sx * 30f + sz * 50f, 0f), new Vector3(0.3f, 0.2f, 0.26f), local: true);
            }
        }

        // 엇갈린 버팀대 (옆면 두 곳). 흔들리지 않게 보이는 구조
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 low = new Vector3(side * (HalfDeck - 0.1f), 0.3f, -(HalfDeck - 0.1f));
            Vector3 high = new Vector3(side * (HalfDeck - 0.1f), DeckHeight - 0.2f, HalfDeck - 0.1f);
            Beam(root, "Brace", low, high, 0.05f, materials.bark);
        }

        // 발판: 판자 6장 + 밟을 수 있는 상자 충돌체 하나
        for (int i = 0; i < 6; i++)
        {
            float z = -HalfDeck + 0.2f + i * 0.4f;
            GameObject plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plank.name = "DeckPlank";
            plank.transform.SetParent(root, false);
            plank.transform.localPosition = new Vector3(0f, DeckHeight, z);
            plank.transform.localScale = new Vector3(HalfDeck * 2f + 0.1f, 0.06f, 0.37f);
            plank.GetComponent<MeshRenderer>().sharedMaterial = i % 2 == 0 ? materials.plankLight : materials.plankDark;
            Object.DestroyImmediate(plank.GetComponent<Collider>());
        }
        BoxCollider deck = tower.AddComponent<BoxCollider>();
        deck.center = new Vector3(0f, DeckHeight - 0.02f, 0f);
        deck.size = new Vector3(HalfDeck * 2f + 0.1f, 0.1f, HalfDeck * 2f);

        // 난간: 사다리 쪽(-Z)만 비우고 세 면. 떨어지지 않게 막는 충돌체도 같이
        float railY = DeckHeight + RailHeight;
        Vector3[,] rails =
        {
            { new Vector3(-HalfDeck + 0.1f, railY, HalfDeck - 0.1f), new Vector3(HalfDeck - 0.1f, railY, HalfDeck - 0.1f) },   // 북
            { new Vector3(-HalfDeck + 0.1f, railY, -HalfDeck + 0.1f), new Vector3(-HalfDeck + 0.1f, railY, HalfDeck - 0.1f) }, // 서
            { new Vector3(HalfDeck - 0.1f, railY, -HalfDeck + 0.1f), new Vector3(HalfDeck - 0.1f, railY, HalfDeck - 0.1f) },   // 동
        };
        for (int i = 0; i < rails.GetLength(0); i++)
        {
            Beam(root, "Rail", rails[i, 0], rails[i, 1], 0.04f, materials.plankDark);
            Vector3 middle = (rails[i, 0] + rails[i, 1]) * 0.5f;
            Vector3 along = rails[i, 1] - rails[i, 0];
            BoxCollider railBlock = tower.AddComponent<BoxCollider>();
            railBlock.center = new Vector3(middle.x, DeckHeight + 0.6f, middle.z);
            railBlock.size = new Vector3(Mathf.Abs(along.x) + 0.1f, 1.2f, Mathf.Abs(along.z) + 0.1f);
        }

        BuildLadder(root, materials);

        // 의미 없는 깃발 대신 "먼저 온 탐험대가 쓰던 전망대" 흔적 (테스트 지적: 의미 없는 구조물, 허전함)
        BuildOverlookProps(root, materials, stone);

        NatureDecorator.MarkStatic(tower);
        // 보물 자리: 발판 위 북동쪽 모서리 근처 (사다리 입구에서 한 발짝 더 들어가야 한다)
        return root.TransformPoint(new Vector3(0.45f, DeckHeight + 0.03f, 0.5f));
    }

    // 전망대 위 소품. 모두 발판·난간·기둥에 붙어 있다 (CLAUDE.md 11번: 떠 있지 않게).
    // 망원경 받침과 지도판은 북쪽(+Z, 협곡 건너 길 끝 굴 쪽)을 본다 → "여기서 길을 살폈다"는 쓰임새가 보인다.
    private static void BuildOverlookProps(Transform root, TestMapMaterials m, Mesh stone)
    {
        float deckTop = DeckHeight + 0.03f;
        Transform props = new GameObject("OverlookProps").transform;
        props.SetParent(root, false);

        // 1) 해진 천 차양: 뒤쪽(북) 두 기둥 꼭대기에서 앞으로 비스듬히 처진 천. 가장자리가 해진 느낌으로 두 장을 겹치고 한 장은 짧게
        float topY = DeckHeight + RailHeight - 0.02f;
        // 판 상자가 아니라 처진 천 한 장(양면, 앞 끝 해짐).
        // 높이는 대원 키(CrewBody)에서 계산한다: 천의 가장 낮은 곳(앞 끝 + 처짐)이 발판 위 CrewBody.MinHeadroom(2.5m)보다 높아야
        // 머리가 천을 뚫지 않는다. 예전에는 1.1m 위에 숫자로 적어서 앞 끝이 발판 위 약 1.75m라 2.2m 대원의 머리가 천 속에 들어갔다
        // (테스트 지적: "구조물의 천이 너무 낮아서 캐릭터가 관통해").
        const float awningDepth = 1.5f;
        const float awningSag = 0.12f;
        const float awningTilt = 15f;
        float frontDrop = Mathf.Sin(awningTilt * Mathf.Deg2Rad) * awningDepth * 0.5f; // 가운데보다 앞 끝이 낮아지는 만큼
        float awningCenterY = deckTop + CrewBody.MinHeadroom + frontDrop + awningSag + 0.1f;
        CampPropBuilder.BuildClothSheet(props, "Awning", new Vector3(0f, awningCenterY, 0.55f), Quaternion.Euler(-awningTilt, 0f, 2f),
            HalfDeck * 2f - 0.1f, awningDepth, awningSag, m.tentCanvas, 31);
        // 천 바로 밑의 얇은 충돌체: 점프해도 머리가 천을 뚫고 올라가지 않고 천에 부딪힌다 (천 자체는 충돌체가 없다)
        GameObject awningStop = new GameObject("AwningHeadStop");
        awningStop.transform.SetParent(props, false);
        awningStop.transform.localPosition = new Vector3(0f, awningCenterY - awningSag - 0.03f, 0.55f);
        awningStop.transform.localRotation = Quaternion.Euler(-awningTilt, 0f, 0f);
        awningStop.AddComponent<BoxCollider>().size = new Vector3(HalfDeck * 2f - 0.1f, 0.04f, awningDepth);
        // 예전에는 차양 서쪽에 해진 자락(깃발 천)을 따로 늘어뜨렸는데, 받치는 것 없이 허공에 떠 보였다
        // (테스트 지적: "천이 나무받침도 없이 떠있어"). 뜻 없는 천 조각이라 없앴다.
        // 차양 앞 끝은 막대 없이 자유롭게 뜨던 곳이라, 앞 모서리 두 곳에 발판에서 올라오는 기둥을 세워 받친다.
        // 앞 모서리 높이 = 가운데 높이 - 앞으로 기운 만큼 (천은 모서리에서 처짐 0).
        float frontCornerY = awningCenterY - Mathf.Sin(awningTilt * Mathf.Deg2Rad) * awningDepth * 0.5f;
        float frontCornerZ = 0.55f - awningDepth * 0.5f * Mathf.Cos(awningTilt * Mathf.Deg2Rad);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 foot = new Vector3(side * (HalfDeck - 0.08f), deckTop, frontCornerZ);
            Vector3 top = new Vector3(foot.x, frontCornerY, frontCornerZ);
            Beam(props, "AwningFrontPost", foot, top, 0.04f, m.bark);
            Lash(props, top - new Vector3(0f, 0.06f, 0f), m);
        }
        // 차양을 받치는 막대 두 개 (뒤 기둥에 묶음). 천 높이를 따라 길어진다
        for (int side = -1; side <= 1; side += 2)
        {
            Beam(props, "AwningStick", new Vector3(side * (HalfDeck - 0.1f), topY - 0.1f, HalfDeck - 0.1f),
                new Vector3(side * (HalfDeck - 0.1f), awningCenterY + 0.3f, HalfDeck - 0.1f), 0.035f, m.bark);
            Lash(props, new Vector3(side * (HalfDeck - 0.1f), topY - 0.05f, HalfDeck - 0.1f), m);
        }

        // 2) 망원경 받침: 북쪽 난간 가운데에 세운 막대 위 놋쇠 통 (북쪽을 본다)
        Vector3 mount = new Vector3(0.2f, DeckHeight, HalfDeck - 0.25f);
        Beam(props, "ScopeStand", mount, mount + Vector3.up * 1.15f, 0.035f, m.plankDark);
        NatureDecorator.CreateMeshObject("Spyglass", props, RegionMeshKit.Cylinder(0.045f, 0.03f, 0.55f, 8), m.treasure,
            mount + new Vector3(0f, 1.2f, -0.2f), Quaternion.Euler(84f, 0f, 0f), Vector3.one, local: true);

        // 3) 지도판: 난간에 기대 세운 판자에 바랜 천 지도. 사람이 읽을 수 있게 발판 쪽(남)을 본다
        Vector3 board = new Vector3(-0.55f, deckTop + 0.45f, HalfDeck - 0.22f);
        NatureDecorator.CreateMeshObject("MapBoard", props, RegionMeshKit.Box(new Vector3(0.7f, 0.9f, 0.03f)), m.plankLight,
            board, Quaternion.Euler(-12f, 0f, 0f), Vector3.one, local: true);
        NatureDecorator.CreateMeshObject("MapCloth", props, RegionMeshKit.Box(new Vector3(0.55f, 0.6f, 0.01f)), m.tentCanvas,
            board + new Vector3(0f, 0.05f, -0.025f), Quaternion.Euler(-12f, 0f, 2f), Vector3.one, local: true);

        // 4) 놓고 간 배낭 (모서리에 기대어 있음), 밧줄 묶음, 물통
        // 배낭: 둥근 모서리 몸통 + 덮개 + 위에 말아 묶은 담요 + 앞주머니 (천막 속 배낭과 같은 짜임)
        Quaternion packTurn = Quaternion.Euler(0f, -70f, -8f);
        Vector3 packBase = new Vector3(HalfDeck - 0.35f, deckTop, -0.2f);
        NatureDecorator.CreateMeshObject("OldPack", props, ProceduralMeshLibrary.GetRoundedBox("RBox_TowerPackBody", new Vector3(0.42f, 0.55f, 0.28f), 0.07f, 2),
            m.tentShadow, packBase + packTurn * new Vector3(0f, 0.27f, 0f), packTurn, Vector3.one, local: true);
        NatureDecorator.CreateMeshObject("PackFlap", props, ProceduralMeshLibrary.GetRoundedBox("RBox_TowerPackFlap", new Vector3(0.43f, 0.05f, 0.3f), 0.02f, 1),
            m.tentCanvas, packBase + packTurn * new Vector3(0f, 0.55f, 0.005f), packTurn * Quaternion.Euler(8f, 0f, 0f), Vector3.one, local: true);
        NatureDecorator.CreateMeshObject("PackPocket", props, ProceduralMeshLibrary.GetRoundedBox("RBox_TowerPackPocket", new Vector3(0.26f, 0.2f, 0.08f), 0.035f, 2),
            m.tentCanvas, packBase + packTurn * new Vector3(0f, 0.2f, 0.16f), packTurn, Vector3.one, local: true);
        NatureDecorator.CreateMeshObject("PackBlanket", props, RegionMeshKit.Cylinder(0.075f, 0.075f, 0.46f, 8), m.flagCloth,
            packBase + packTurn * new Vector3(-0.23f, 0.66f, 0f), packTurn * Quaternion.Euler(0f, 0f, -90f), Vector3.one, local: true);
        Mesh coil = ProceduralMeshLibrary.GetTorus("Torus_RopeCoil", 1f, 0.2f, 14, 6);
        for (int i = 0; i < 3; i++)
        {
            NatureDecorator.CreateMeshObject("RopeCoil", props, coil, m.rope,
                new Vector3(-HalfDeck + 0.45f, deckTop + 0.03f + i * 0.05f, -0.35f), Quaternion.Euler(0f, i * 25f, i * 4f),
                new Vector3(0.24f, 0.24f, 0.24f), local: true);
        }
        Vector3 canteenHook = new Vector3(HalfDeck - 0.1f, DeckHeight + 0.75f, HalfDeck - 0.02f);
        Beam(props, "CanteenStrap", canteenHook, canteenHook + new Vector3(0f, -0.25f, 0.04f), 0.008f, m.rope);
        NatureDecorator.CreateMeshObject("Canteen", props, RegionMeshKit.Cylinder(0.11f, 0.11f, 0.06f, 10), m.plankDark,
            canteenHook + new Vector3(0f, -0.36f, 0.06f), Quaternion.Euler(90f, 0f, 0f), Vector3.one, local: true);

        // 5) 걸린 랜턴 (불은 꺼져 있다: 빛을 켜면 그림자·비용이 든다)
        //    북서 기둥에서 발판 안쪽으로 뻗은 짧은 막대 끝에 사슬로 매단다. 기둥·지도판(북쪽 난간)과 겹치지 않게 기둥에서 0.64m 안쪽.
        Vector3 lanternPost = new Vector3(-HalfDeck + 0.1f, topY + 0.25f, HalfDeck - 0.1f);
        Vector3 lanternHook = lanternPost + new Vector3(0.45f, 0f, -0.45f);
        Beam(props, "LanternArm", lanternPost, lanternHook, 0.025f, m.bark);
        Lash(props, lanternPost, m);
        LanternBuilder.BuildLanternAt(props, m, lanternHook, 0.15f, 0f, 0f);

        // 6) 덧댄 판자 두 장 (발판 위에 비스듬히 못 박은 수리 흔적)
        NatureDecorator.CreateMeshObject("PatchPlank", props, RegionMeshKit.Box(new Vector3(0.9f, 0.03f, 0.22f)), m.plankLight,
            new Vector3(0.1f, deckTop + 0.012f, -0.55f), Quaternion.Euler(0f, 18f, 0f), Vector3.one, local: true);
        NatureDecorator.CreateMeshObject("PatchPlank", props, RegionMeshKit.Box(new Vector3(0.7f, 0.03f, 0.2f)), m.plankDark,
            new Vector3(-0.5f, deckTop + 0.012f, 0.25f), Quaternion.Euler(0f, -9f, 0f), Vector3.one, local: true);

        // 7) 부서진 난간 조각: 동쪽 난간 아래 땅에 떨어진 막대 하나 (난간 충돌체는 그대로라 위험하지 않다)
        NatureDecorator.CreateMeshObject("FallenRail", props, RegionMeshKit.Cylinder(0.04f, 0.035f, 1.6f, 6), m.plankDark,
            new Vector3(HalfDeck + 0.8f, 0.05f, 0.4f), Quaternion.Euler(0f, 30f, 86f), Vector3.one, local: true);

        // 8) 밑동: 쌓아 둔 장작과 돌 (오르기 전 쉬던 자리)
        for (int i = 0; i < 4; i++)
        {
            NatureDecorator.CreateMeshObject("Firewood", props, RegionMeshKit.Cylinder(0.07f, 0.07f, 0.8f, 7), m.bark,
                new Vector3(-HalfDeck - 0.5f, 0.07f + (i / 2) * 0.13f, 0.3f + (i % 2) * 0.15f + (i / 2) * 0.07f),
                Quaternion.Euler(90f, 0f, 0f), Vector3.one, local: true);
        }
        GameObject seatStone = NatureDecorator.CreateMeshObject("SeatStone", props, stone, m.boulder,
            new Vector3(-HalfDeck - 0.6f, 0.12f, -0.6f), Quaternion.Euler(0f, 40f, 0f), new Vector3(0.38f, 0.26f, 0.32f), local: true);
        NatureDecorator.AddSolidCollider(seatStone); // 걸터앉는 돌: 단단하다
    }

    // 기둥에 감은 밧줄 고리
    private static void Lash(Transform parent, Vector3 position, TestMapMaterials m)
    {
        Mesh ring = ProceduralMeshLibrary.GetTorus("Torus_Lashing", 0.06f, 0.012f, 12, 5);
        NatureDecorator.CreateMeshObject("Lashing", parent, ring, m.rope, position, Quaternion.identity, new Vector3(1.6f, 1f, 1.6f), local: true);
    }

    // 사다리: 아래는 땅에, 위는 발판 가장자리에 걸친다. 앞에 LadderZone (Trigger)
    private static void BuildLadder(Transform root, TestMapMaterials materials)
    {
        Transform ladder = new GameObject("Ladder").transform;
        ladder.SetParent(root, false);
        Vector3 bottom = new Vector3(0f, -0.1f, -HalfDeck - 0.75f);
        Vector3 top = new Vector3(0f, DeckHeight + 0.9f, -HalfDeck - 0.05f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 offset = new Vector3(side * 0.25f, 0f, 0f);
            Beam(ladder, "LadderRail", bottom + offset, top + offset, 0.04f, materials.plankDark);
        }
        float length = Vector3.Distance(bottom, top);
        Vector3 up = (top - bottom).normalized;
        for (float d = 0.35f; d < length - 0.3f; d += 0.32f)
        {
            Vector3 center = bottom + up * d;
            Beam(ladder, "Rung", center + Vector3.left * 0.25f, center + Vector3.right * 0.25f, 0.025f, materials.plankLight);
        }

        // 오르내리는 구역: 사다리 앞 폭 0.9m, 땅에서 발판 위 1.1m까지. 발판 위로 나오면 구역이 끝나 걸어서 넘어간다.
        GameObject zone = new GameObject("LadderZone");
        zone.transform.SetParent(ladder, false);
        zone.transform.localPosition = new Vector3(0f, (DeckHeight + 1.1f) * 0.5f, -HalfDeck - 0.75f);
        BoxCollider box = zone.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(0.9f, DeckHeight + 1.1f, 1.0f);
        zone.AddComponent<LadderZone>();

        // 사다리 뒤 보이지 않는 벽 (땅 ~ 발판 바로 아래). W를 누르며 오를 때 몸이 발판 밑으로 걸어 들어가지 않고
        // 벽에 붙어 올라가다가, 발이 발판보다 높아지면 그대로 발판 위로 넘어간다.
        GameObject back = new GameObject("LadderBack");
        back.transform.SetParent(ladder, false);
        back.transform.localPosition = new Vector3(0f, (DeckHeight - 0.1f) * 0.5f, -HalfDeck);
        back.AddComponent<BoxCollider>().size = new Vector3(1.2f, DeckHeight - 0.1f, 0.1f);
    }

    private static void Cylinder(Transform parent, string name, Vector3 localCenter, float length, float radius, Quaternion rotation, Material material, bool keepCollider)
    {
        GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cylinder.name = name;
        cylinder.transform.SetParent(parent, false);
        cylinder.transform.localPosition = localCenter;
        cylinder.transform.localRotation = rotation;
        cylinder.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
        cylinder.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (!keepCollider)
        {
            Object.DestroyImmediate(cylinder.GetComponent<Collider>());
        }
    }

    // 두 점을 잇는 둥근 막대 (충돌체 없음)
    private static void Beam(Transform parent, string name, Vector3 from, Vector3 to, float radius, Material material)
    {
        Vector3 direction = to - from;
        Cylinder(parent, name, (from + to) * 0.5f, direction.magnitude, radius,
            Quaternion.FromToRotation(Vector3.up, direction.normalized), material, false);
    }
}
