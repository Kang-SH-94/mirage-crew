// =============================================================================
// CampBuilder.cs  (에디터 전용)
// 역할: 시작 지점의 원정대 캠프를 만든다. 천막, 모닥불(은은한 불빛), 나무 상자, 깃발.
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder가 불러 쓴다.
//
// 모든 물건은 땅에 붙어 있다 (CLAUDE.md 11번): 천막 줄은 말뚝에 매고, 깃대는 땅에 박고 돌로 괸다.
// 크기는 2m 캐릭터 기준: 천막 높이 약 1.6m(허리 굽혀 들어가는 크기), 상자는 무릎 높이.
// =============================================================================
using UnityEngine;

public class CampBuilder
{
    private readonly TestMapMaterials materials;
    private readonly System.Random random = new System.Random(55);
    private Mesh stoneMesh;

    public CampBuilder(TestMapMaterials materials)
    {
        this.materials = materials;
    }

    // 캠프 안 물건 위치 (캠프 중심 기준, 미터)
    private static readonly Vector2 TentOffset = new Vector2(-3.8f, -1.5f);
    private static readonly Vector2 FireOffset = new Vector2(-0.2f, 2.2f);
    private static readonly Vector2 CrateOffset = new Vector2(3.2f, -1.2f);
    private static readonly Vector2 FlagOffset = new Vector2(3.6f, 2.4f);

    public void Build(Transform parent)
    {
        stoneMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);

        GameObject camp = new GameObject("Camp");
        camp.transform.SetParent(parent, false);
        Vector2 center = TestMapLayout.CampCenter;

        BuildTent(camp.transform, center + TentOffset, 70f);
        BuildCampfire(camp.transform, center + FireOffset);
        BuildCrates(camp.transform, center + CrateOffset);
        BuildFlag(camp.transform, center + FlagOffset);

        // 모닥불 빛(Light)은 움직이지 않지만 정적 배칭 대상은 아니므로, 메시만 Static으로 표시한다.
        NatureDecorator.MarkStatic(camp);
    }

    // ---------------------------------------------------------------- 천막

    private void BuildTent(Transform parent, Vector2 position, float yaw)
    {
        float ground = TestMapLayout.GetSurfaceHeight(position.x, position.y);
        GameObject tent = new GameObject("Tent");
        tent.transform.SetParent(parent, false);
        tent.transform.position = new Vector3(position.x, ground, position.y);
        tent.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        float height = TentMeshLibrary.Height;
        float halfWidth = TentMeshLibrary.HalfWidth;
        float halfLength = TentMeshLibrary.HalfLength;

        // 천: 처진 지붕 두 장 + 뒷벽 + 젖혀 묶은 문 자락 (TentMeshLibrary 참고)
        // 재질 두 개: 0번 = 바깥 천, 1번 = 안쪽 그늘. 열린 문 안이 어둡게 보인다.
        GameObject canvas = new GameObject("Canvas");
        canvas.transform.SetParent(tent.transform, false);
        Mesh canvasMesh = TentMeshLibrary.GetTentCanvas();
        canvas.AddComponent<MeshFilter>().sharedMesh = canvasMesh;
        canvas.AddComponent<MeshRenderer>().sharedMaterials = new Material[] { materials.tentCanvas, materials.tentShadow };
        // 충돌체는 볼록(Convex) 메시 하나. 문 안으로는 못 들어가지만, 계산이 가장 싸다.
        MeshCollider canvasCollider = canvas.AddComponent<MeshCollider>();
        canvasCollider.sharedMesh = canvasMesh;
        canvasCollider.convex = true;

        // 앞뒤 기둥 (천 바로 안쪽, 땅에 10cm 박힌다) + 꼭대기를 잇는 용마루 막대
        for (int end = -1; end <= 1; end += 2)
        {
            float z = end * (halfLength - 0.03f);
            CreateWoodPole(tent.transform, new Vector3(0f, (height + 0.12f) * 0.5f - 0.1f, z), height + 0.12f, 0.035f, "TentPole");
        }
        CreateLocalLog(tent.transform, new Vector3(0f, height + 0.01f, -halfLength - 0.08f),
            new Vector3(0f, height + 0.01f, halfLength + 0.08f), 0.025f).name = "RidgePole";

        // 앞뒤 당김줄: 기둥 꼭대기 → 비스듬히 박은 말뚝 (줄이 팽팽해야 지붕이 선다)
        for (int end = -1; end <= 1; end += 2)
        {
            Vector3 top = new Vector3(0f, height + 0.04f, end * (halfLength + 0.04f));
            Vector3 stake = new Vector3(NextRange(-0.08f, 0.08f), 0.06f, end * (halfLength + 1.15f));
            CreateLocalRope(tent.transform, top, stake, 0.012f);
            CreateStake(tent.transform, stake, new Vector3(0f, 0f, end));
        }

        // 옆 당김줄: 지붕 옆 아래 끝(앞, 가운데, 뒤)에서 바깥 말뚝으로. 짧고 낮게 당긴다.
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = -1; i <= 1; i++)
            {
                float z = i * (halfLength - 0.15f);
                Vector3 edge = new Vector3(side * (halfWidth + 0.08f), 0.12f, z);
                Vector3 stake = new Vector3(side * (halfWidth + 0.55f), 0.04f, z + NextRange(-0.06f, 0.06f));
                CreateLocalRope(tent.transform, edge, stake, 0.01f);
                CreateStake(tent.transform, stake, new Vector3(side, 0f, 0f));
            }
        }

        // 네 귀퉁이를 누르는 돌 (바람에 날리지 않게). 반쯤 묻는다.
        for (int side = -1; side <= 1; side += 2)
        {
            for (int end = -1; end <= 1; end += 2)
            {
                float size = NextRange(0.14f, 0.2f);
                Vector3 local = new Vector3(side * (halfWidth + 0.05f), size * 0.25f, end * (halfLength - 0.05f));
                NatureDecorator.CreateMeshObject("CornerStone", tent.transform, stoneMesh, materials.boulder,
                    local, Quaternion.Euler(0f, NextRange(0f, 360f), 0f), new Vector3(size * 1.3f, size, size * 1.1f), local: true);
            }
        }

        // 문 앞에 말아 둔 침낭 (누가 쓰는 천막인지 보이는 생활감). 땅에 눕혀 반지름만큼 띄운다.
        GameObject bedroll = CreateLocalLog(tent.transform, new Vector3(-0.35f, 0.11f, halfLength + 0.45f),
            new Vector3(0.35f, 0.11f, halfLength + 0.5f), 0.11f);
        bedroll.name = "Bedroll";
        bedroll.GetComponent<MeshRenderer>().sharedMaterial = materials.flagCloth;
    }

    // 말뚝: 줄이 당기는 반대쪽(바깥)으로 20도쯤 기울여 박는다. 실제로 그렇게 박아야 빠지지 않는다.
    private void CreateStake(Transform parent, Vector3 ropeEnd, Vector3 outward)
    {
        const float length = 0.32f;
        Vector3 tilt = (Vector3.up + outward.normalized * 0.36f).normalized;
        Vector3 bottom = ropeEnd - tilt * (length - 0.06f);
        GameObject stake = CreateLocalLog(parent, bottom, bottom + tilt * length, 0.022f);
        stake.name = "Stake";
    }

    // ---------------------------------------------------------------- 모닥불

    private void BuildCampfire(Transform parent, Vector2 position)
    {
        float ground = TestMapLayout.GetSurfaceHeight(position.x, position.y);
        GameObject fire = new GameObject("Campfire");
        fire.transform.SetParent(parent, false);
        fire.transform.position = new Vector3(position.x, ground, position.y);

        // 돌 8개를 둥글게 (반쯤 묻어서)
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI * 2f / 8f + NextRange(-0.15f, 0.15f);
            float size = NextRange(0.16f, 0.22f);
            Vector3 local = new Vector3(Mathf.Cos(angle) * 0.62f, size * 0.25f, Mathf.Sin(angle) * 0.62f);
            NatureDecorator.CreateMeshObject("RingStone", fire.transform, stoneMesh, materials.boulder,
                local, Quaternion.Euler(0f, NextRange(0f, 360f), 0f), new Vector3(size * 1.3f, size, size * 1.1f), local: true);
        }

        // 장작 3개를 원뿔 모양으로 기대어 세운다
        for (int i = 0; i < 3; i++)
        {
            float angle = i * Mathf.PI * 2f / 3f;
            Vector3 bottom = new Vector3(Mathf.Cos(angle) * 0.38f, 0.02f, Mathf.Sin(angle) * 0.38f);
            Vector3 top = new Vector3(0f, 0.42f, 0f);
            CreateLocalLog(fire.transform, bottom, top, 0.06f);
        }

        // 불씨: 스스로 빛나는 납작한 덩어리 (실제 불꽃 이펙트는 나중에)
        NatureDecorator.CreateMeshObject("Embers", fire.transform, stoneMesh, materials.ember,
            new Vector3(0f, 0.05f, 0f), Quaternion.identity, new Vector3(0.32f, 0.1f, 0.3f), local: true);

        // 은은한 불빛. 그림자는 끈다 (점 조명 그림자는 아주 비싸다).
        GameObject lightObject = new GameObject("FireLight");
        lightObject.transform.SetParent(fire.transform, false);
        lightObject.transform.localPosition = new Vector3(0f, 0.7f, 0f);
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = TestMapMaterials.HexColor("#FFB38A");
        light.range = 7f;
        light.intensity = 2.2f;
        light.shadows = LightShadows.None;
    }

    // ---------------------------------------------------------------- 상자와 깃발

    private void BuildCrates(Transform parent, Vector2 position)
    {
        // 큰 상자 2개 + 위에 작은 상자 1개. 땅 높이에 바닥을 맞춘다.
        PlaceCrate(parent, position, 0.7f, 10f, 0f);
        PlaceCrate(parent, position + new Vector2(0.85f, 0.25f), 0.6f, -8f, 0f);
        float baseHeight = 0.7f;
        PlaceCrate(parent, position + new Vector2(0.05f, 0.05f), 0.45f, 25f, baseHeight);
    }

    private void PlaceCrate(Transform parent, Vector2 position, float size, float yaw, float stackHeight)
    {
        float ground = TestMapLayout.GetSurfaceHeight(position.x, position.y);
        GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        crate.name = "Crate";
        crate.transform.SetParent(parent, false);
        // 땅에 1cm 묻어 틈이 안 보이게
        crate.transform.position = new Vector3(position.x, ground + stackHeight + size * 0.5f - 0.01f, position.y);
        crate.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        crate.transform.localScale = Vector3.one * size;
        crate.GetComponent<MeshRenderer>().sharedMaterial = materials.crateWood;
    }

    private void BuildFlag(Transform parent, Vector2 position)
    {
        float ground = TestMapLayout.GetSurfaceHeight(position.x, position.y);
        GameObject flag = new GameObject("CrewFlag");
        flag.transform.SetParent(parent, false);
        flag.transform.position = new Vector3(position.x, ground, position.y);

        // 깃대 3m 중 0.5m는 땅속
        CreateWoodPole(flag.transform, new Vector3(0f, 1.0f, 0f), 3f, 0.05f, "FlagPole");

        // 천: 얇은 상자. 바람에 날리는 느낌으로 살짝 비튼다.
        GameObject cloth = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cloth.name = "Cloth";
        cloth.transform.SetParent(flag.transform, false);
        cloth.transform.localPosition = new Vector3(0.48f, 2.15f, 0f);
        cloth.transform.localRotation = Quaternion.Euler(0f, -12f, -4f);
        cloth.transform.localScale = new Vector3(0.9f, 0.55f, 0.02f);
        cloth.GetComponent<MeshRenderer>().sharedMaterial = materials.flagCloth;
        Object.DestroyImmediate(cloth.GetComponent<Collider>());

        // 밑동을 괸 돌
        for (int i = 0; i < 3; i++)
        {
            float angle = i * 2.1f;
            float size = NextRange(0.12f, 0.17f);
            NatureDecorator.CreateMeshObject("BaseStone", flag.transform, stoneMesh, materials.boulder,
                new Vector3(Mathf.Cos(angle) * 0.17f, size * 0.2f, Mathf.Sin(angle) * 0.17f),
                Quaternion.Euler(0f, NextRange(0f, 360f), 0f), new Vector3(size * 1.2f, size * 0.8f, size), local: true);
        }
    }

    // ---------------------------------------------------------------- 도움 함수

    private void CreateWoodPole(Transform parent, Vector3 localCenter, float length, float radius, string name)
    {
        GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pole.name = name;
        pole.transform.SetParent(parent, false);
        pole.transform.localPosition = localCenter;
        pole.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
        pole.GetComponent<MeshRenderer>().sharedMaterial = materials.bark;
        Object.DestroyImmediate(pole.GetComponent<Collider>());
    }

    private GameObject CreateLocalLog(Transform parent, Vector3 from, Vector3 to, float radius)
    {
        Vector3 direction = to - from;
        GameObject log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        log.name = "Firewood";
        log.transform.SetParent(parent, false);
        log.transform.localPosition = (from + to) * 0.5f;
        log.transform.localRotation = Quaternion.FromToRotation(Vector3.up, direction.normalized);
        log.transform.localScale = new Vector3(radius * 2f, direction.magnitude * 0.5f, radius * 2f);
        log.GetComponent<MeshRenderer>().sharedMaterial = materials.bark;
        Object.DestroyImmediate(log.GetComponent<Collider>());
        return log;
    }

    private void CreateLocalRope(Transform parent, Vector3 from, Vector3 to, float thickness)
    {
        Vector3 direction = to - from;
        GameObject rope = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        rope.name = "GuyRope";
        rope.transform.SetParent(parent, false);
        rope.transform.localPosition = (from + to) * 0.5f;
        rope.transform.localRotation = Quaternion.FromToRotation(Vector3.up, direction.normalized);
        rope.transform.localScale = new Vector3(thickness * 2f, direction.magnitude * 0.5f, thickness * 2f);
        rope.GetComponent<MeshRenderer>().sharedMaterial = materials.rope;
        rope.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Object.DestroyImmediate(rope.GetComponent<Collider>());
    }

    private float NextRange(float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }
}
