// =============================================================================
// RopeBridgeBuilder.cs  (에디터 전용)
// 역할: 협곡을 건너는 밧줄 다리를 만든다. 발판, 기둥, 손잡이 밧줄, 고정 밧줄과 말뚝, 기둥 밑 돌까지.
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder가 불러 쓴다.
//
// "땅에 붙어 있게" 규칙 (CLAUDE.md 11번):
//   - 기둥은 땅속 0.6m까지 박고, 밑동에 돌을 괴어 둔다.
//   - 기둥 꼭대기에서 뒤쪽 말뚝까지 고정 밧줄을 당겨 맨다 (다리 무게를 버티는 줄).
//   - 발판은 절벽 끝까지는 땅 위에 놓이고, 절벽 사이에서만 아래로 처진다.
//
// 다리는 남북(z축)으로 놓인다. 협곡 가운데 줄이 x = 0에서 동서로 곧게 지나가기 때문.
// =============================================================================
using UnityEngine;

public class RopeBridgeBuilder
{
    private const float DeckHalfWidth = 0.85f;     // 발판 폭의 절반
    private const float PlankDepth = 0.24f;        // 발판 한 장의 앞뒤 길이
    private const float PlankGap = 0.06f;          // 발판 사이 틈
    private const float DeckSag = 0.45f;           // 가운데가 처지는 깊이 (미터)
    private const float PostOffsetX = 1.0f;        // 기둥이 다리 가운데에서 옆으로 떨어진 거리
    private const float PostHeight = 1.25f;        // 땅 위로 보이는 기둥 높이
    private const float PostBuried = 0.6f;         // 땅속에 박힌 길이
    private const float RailHeight = 1.0f;         // 손잡이 밧줄 높이 (발판 위)

    private readonly TestMapMaterials materials;
    private readonly float bridgeX;
    private readonly float southLipZ;              // 남쪽 절벽 끝
    private readonly float northLipZ;              // 북쪽 절벽 끝
    private readonly float southPostZ;
    private readonly float northPostZ;
    private readonly float southGround;
    private readonly float northGround;
    private readonly System.Random random = new System.Random(77);
    private Mesh pebbleMesh;

    public RopeBridgeBuilder(TestMapMaterials materials, float bridgeX)
    {
        this.materials = materials;
        this.bridgeX = bridgeX;
        float center = TestMapLayout.ChasmCenterZ(bridgeX);
        southLipZ = center - TestMapLayout.ChasmTopHalfWidth;
        northLipZ = center + TestMapLayout.ChasmTopHalfWidth;
        // 기둥은 절벽 끝에서 1m 물러난 단단한 땅에 박는다
        southPostZ = southLipZ - 1f;
        northPostZ = northLipZ + 1f;
        southGround = TestMapLayout.GetSurfaceHeight(bridgeX, southPostZ);
        northGround = TestMapLayout.GetSurfaceHeight(bridgeX, northPostZ);
    }

    /// <summary>다리 양 끝(나무·풀을 비워 둘 자리) 위치.</summary>
    public Vector2 SouthEnd => new Vector2(bridgeX, southPostZ - 0.8f);
    public Vector2 NorthEnd => new Vector2(bridgeX, northPostZ + 0.8f);

    public void Build(Transform parent)
    {
        pebbleMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_A", 1, 0.16f, 21);

        GameObject bridge = new GameObject("RopeBridge");
        bridge.transform.SetParent(parent, false);
        Transform root = bridge.transform;

        BuildDeck(root);
        for (int side = -1; side <= 1; side += 2)
        {
            BuildPostWithAnchor(root, side, southPostZ, southGround, -1f);
            BuildPostWithAnchor(root, side, northPostZ, northGround, 1f);
            BuildRail(root, side);
        }

        NatureDecorator.MarkStatic(bridge);
    }

    // ---------------------------------------------------------------- 발판

    // 위치 z에서 발판 윗면의 높이. 절벽 끝 바깥은 땅 위, 안쪽은 사인 곡선으로 처진다.
    private float DeckHeight(float z)
    {
        float baseHeight = Mathf.Lerp(southGround, northGround, Mathf.InverseLerp(southPostZ, northPostZ, z)) + 0.08f;
        if (z <= southLipZ || z >= northLipZ)
        {
            return baseHeight;
        }
        float t = Mathf.InverseLerp(southLipZ, northLipZ, z);
        return baseHeight - DeckSag * Mathf.Sin(t * Mathf.PI);
    }

    private void BuildDeck(Transform root)
    {
        Transform deck = new GameObject("Deck").transform;
        deck.SetParent(root, false);

        float startZ = southPostZ - 0.6f;
        float endZ = northPostZ + 0.6f;
        int index = 0;
        for (float z = startZ; z <= endZ; z += PlankDepth + PlankGap)
        {
            // 앞뒤 높이 차이로 발판 기울기를 맞춘다 (처진 곡선을 따라가게)
            float front = DeckHeight(z + PlankDepth * 0.5f);
            float back = DeckHeight(z - PlankDepth * 0.5f);
            float pitch = -Mathf.Atan2(front - back, PlankDepth) * Mathf.Rad2Deg;

            GameObject plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plank.name = "Plank_" + index;
            plank.transform.SetParent(deck, false);
            // 오래 쓴 다리처럼 발판마다 아주 조금씩 비뚤게
            float yaw = NextRange(-2.5f, 2.5f);
            plank.transform.position = new Vector3(bridgeX + NextRange(-0.04f, 0.04f), (front + back) * 0.5f - 0.035f, z);
            plank.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            plank.transform.localScale = new Vector3(DeckHalfWidth * 2f * NextRange(0.94f, 1.02f), 0.07f, PlankDepth);
            plank.GetComponent<MeshRenderer>().sharedMaterial = random.NextDouble() < 0.5 ? materials.plankLight : materials.plankDark;

            // 충돌체는 발판보다 두껍고 앞뒤로 길게: 틈에 발이 걸리거나, 빨리 떨어질 때 뚫고 지나가지 않게.
            BoxCollider collider = plank.GetComponent<BoxCollider>();
            collider.size = new Vector3(1f, 3.5f, 1.35f);
            collider.center = new Vector3(0f, -1.25f, 0f);
            index++;
        }

        // 발판 아래 양옆의 받침 밧줄 (발판을 묶는 줄)
        for (int side = -1; side <= 1; side += 2)
        {
            float x = bridgeX + side * (DeckHalfWidth - 0.08f);
            DrawRopeAlong(deck, "UnderRope", x, startZ, endZ, -0.09f, 0.025f);
        }
    }

    // ---------------------------------------------------------------- 손잡이 밧줄

    private void BuildRail(Transform root, int side)
    {
        Transform rail = new GameObject(side < 0 ? "Rail_West" : "Rail_East").transform;
        rail.SetParent(root, false);
        float x = bridgeX + side * PostOffsetX;

        // 손잡이 밧줄: 기둥 꼭대기 근처에서 시작해 발판을 따라 처진다
        DrawRopeAlong(rail, "HandRope", x, southPostZ, northPostZ, RailHeight, 0.035f);

        // 세로 줄: 손잡이 밧줄과 발판 가장자리를 이어 준다 (발판이 매달려 있다는 것이 보이게)
        for (float z = southLipZ + 0.6f; z < northLipZ - 0.3f; z += 1.2f)
        {
            float deckY = DeckHeight(z);
            Vector3 top = new Vector3(x, deckY + RailHeight, z);
            Vector3 bottom = new Vector3(bridgeX + side * (DeckHalfWidth - 0.05f), deckY - 0.02f, z);
            CreateRopeSegment(rail, "Hanger", top, bottom, 0.018f);
        }

        // 보이지 않는 옆벽: 손잡이 밧줄 높이까지 막아 다리에서 실수로 떨어지지 않게 한다.
        const int wallSegments = 8;
        for (int i = 0; i < wallSegments; i++)
        {
            float z0 = Mathf.Lerp(southPostZ, northPostZ, i / (float)wallSegments);
            float z1 = Mathf.Lerp(southPostZ, northPostZ, (i + 1) / (float)wallSegments);
            float y0 = DeckHeight(z0);
            float y1 = DeckHeight(z1);
            GameObject wall = new GameObject("SideGuard_" + i);
            wall.transform.SetParent(rail, false);
            wall.transform.position = new Vector3(x, (y0 + y1) * 0.5f + RailHeight * 0.5f, (z0 + z1) * 0.5f);
            wall.transform.rotation = Quaternion.Euler(-Mathf.Atan2(y1 - y0, z1 - z0) * Mathf.Rad2Deg, 0f, 0f);
            // Ignore Raycast 레이어(2번): 몸은 막지만 카메라 벽 검사에는 걸리지 않게 (안 보이는 벽에 카메라가 튀지 않도록)
            wall.layer = 2;
            BoxCollider guard = wall.AddComponent<BoxCollider>();
            guard.size = new Vector3(0.1f, RailHeight + 0.2f, (z1 - z0) + 0.1f);
        }
    }

    // ---------------------------------------------------------------- 기둥과 고정 밧줄

    // outwardZ: 다리 바깥쪽(땅 쪽) 방향. 남쪽 기둥은 -1, 북쪽 기둥은 +1.
    private void BuildPostWithAnchor(Transform root, int side, float postZ, float ground, float outwardZ)
    {
        float x = bridgeX + side * PostOffsetX;
        float totalLength = PostHeight + PostBuried;

        // 기둥: 원기둥(높이 2)을 늘려 쓴다. 가운데가 기준점이라 길이의 절반 위치에 둔다.
        GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        post.name = "Post";
        post.transform.SetParent(root, false);
        post.transform.position = new Vector3(x, ground - PostBuried + totalLength * 0.5f, postZ);
        // 바깥쪽으로 아주 살짝 기울어 있다 (밧줄이 당기는 방향)
        post.transform.rotation = Quaternion.Euler(outwardZ * 4f, 0f, 0f);
        post.transform.localScale = new Vector3(0.18f, totalLength * 0.5f, 0.18f);
        post.GetComponent<MeshRenderer>().sharedMaterial = materials.bark;
        Object.DestroyImmediate(post.GetComponent<Collider>());
        CapsuleCollider postCollider = post.AddComponent<CapsuleCollider>();
        postCollider.radius = 0.5f;
        postCollider.height = 2f;

        Vector3 postTop = new Vector3(x, ground + PostHeight - 0.08f, postZ + outwardZ * 0.06f);

        // 기둥 꼭대기에 감긴 밧줄 (매듭)
        GameObject knot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        knot.name = "Knot";
        knot.transform.SetParent(root, false);
        knot.transform.position = postTop;
        knot.transform.localScale = new Vector3(0.24f, 0.06f, 0.24f);
        knot.GetComponent<MeshRenderer>().sharedMaterial = materials.rope;
        Object.DestroyImmediate(knot.GetComponent<Collider>());

        // 말뚝: 기둥 뒤 1.8m, 바깥쪽으로 비스듬히 박혀 있다 (당기는 줄을 버티는 각도)
        Vector2 stakeGround = new Vector2(x + side * 0.35f, postZ + outwardZ * 1.8f);
        float stakeGroundY = TestMapLayout.GetSurfaceHeight(stakeGround.x, stakeGround.y);
        GameObject stake = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        stake.name = "Stake";
        stake.transform.SetParent(root, false);
        stake.transform.position = new Vector3(stakeGround.x, stakeGroundY + 0.05f, stakeGround.y);
        stake.transform.rotation = Quaternion.Euler(outwardZ * 22f, 0f, 0f);
        stake.transform.localScale = new Vector3(0.09f, 0.3f, 0.09f);
        stake.GetComponent<MeshRenderer>().sharedMaterial = materials.bark;
        Object.DestroyImmediate(stake.GetComponent<Collider>());

        // 고정 밧줄: 기둥 꼭대기 → 말뚝 머리 (말뚝 꼭대기는 기울어진 방향으로 0.3m 위)
        Vector3 stakeTop = stake.transform.position + stake.transform.up * 0.28f;
        CreateRopeSegment(root, "AnchorRope", postTop, stakeTop, 0.03f);

        // 기둥 밑동에 괸 돌 3개
        for (int i = 0; i < 3; i++)
        {
            float angle = i * 2.1f + NextRange(0f, 0.6f);
            Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.24f;
            float stoneGround = TestMapLayout.GetSurfaceHeight(x + offset.x, postZ + offset.y);
            float size = NextRange(0.13f, 0.2f);
            NatureDecorator.CreateMeshObject("BaseStone", root, pebbleMesh, materials.boulder,
                new Vector3(x + offset.x, stoneGround + size * 0.2f, postZ + offset.y),
                Quaternion.Euler(0f, NextRange(0f, 360f), 0f), new Vector3(size * 1.2f, size * 0.8f, size));
        }
    }

    // ---------------------------------------------------------------- 밧줄 그리기

    // startZ~endZ 사이를 발판 높이 + heightAboveDeck 곡선을 따라 짧은 원기둥들로 잇는다.
    private void DrawRopeAlong(Transform parent, string name, float x, float startZ, float endZ, float heightAboveDeck, float thickness)
    {
        const float segmentLength = 0.6f;
        int segments = Mathf.Max(2, Mathf.CeilToInt((endZ - startZ) / segmentLength));
        Vector3 previous = new Vector3(x, DeckHeight(startZ) + heightAboveDeck, startZ);
        for (int i = 1; i <= segments; i++)
        {
            float z = Mathf.Lerp(startZ, endZ, i / (float)segments);
            Vector3 current = new Vector3(x, DeckHeight(z) + heightAboveDeck, z);
            CreateRopeSegment(parent, name, previous, current, thickness);
            previous = current;
        }
    }

    // 두 점 사이를 잇는 얇은 원기둥 한 토막
    private void CreateRopeSegment(Transform parent, string name, Vector3 from, Vector3 to, float thickness)
    {
        Vector3 direction = to - from;
        GameObject rope = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        rope.name = name;
        rope.transform.SetParent(parent, false);
        rope.transform.position = (from + to) * 0.5f;
        // 원기둥은 기본으로 위(Y)를 향한다. 위쪽을 두 점을 잇는 방향으로 돌린다.
        rope.transform.rotation = Quaternion.FromToRotation(Vector3.up, direction.normalized);
        // 원기둥 높이가 2라서 길이의 절반을 넣는다. 이음매가 안 보이게 조금 길게.
        rope.transform.localScale = new Vector3(thickness * 2f, direction.magnitude * 0.5f + 0.01f, thickness * 2f);
        rope.GetComponent<MeshRenderer>().sharedMaterial = materials.rope;
        // 밧줄은 그림자가 거의 안 보이므로 그림자를 끄고, 충돌체도 뺀다 (비용 절약)
        rope.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Object.DestroyImmediate(rope.GetComponent<Collider>());
    }

    private float NextRange(float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }
}
