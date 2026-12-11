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

        // 정육면체를 45도 돌려 절반을 땅에 묻으면, 땅 위로는 지붕 모양(삼각기둥)만 남는다.
        // 높이 1.6m가 되려면 대각선 절반이 1.6 → 한 변 = 1.6 x √2 ≈ 2.26
        GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
        roof.name = "Canvas";
        roof.transform.SetParent(tent.transform, false);
        roof.transform.localPosition = Vector3.zero;
        roof.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        roof.transform.localScale = new Vector3(2.26f, 2.26f, 2.6f);
        roof.GetComponent<MeshRenderer>().sharedMaterial = materials.tentCanvas;
        // 경사면에 막히도록 상자 충돌체를 그대로 둔다 (땅에 묻힌 부분은 상관없다)

        // 입구: 앞면에 어두운 삼각형 (천막 속 그늘). 얇은 상자를 돌려서 만든다.
        GameObject door = GameObject.CreatePrimitive(PrimitiveType.Cube);
        door.name = "DoorShadow";
        door.transform.SetParent(tent.transform, false);
        door.transform.localPosition = new Vector3(0f, 0f, 1.305f);
        door.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        door.transform.localScale = new Vector3(1.3f, 1.3f, 0.02f);
        door.GetComponent<MeshRenderer>().sharedMaterial = materials.tentShadow;
        Object.DestroyImmediate(door.GetComponent<Collider>());

        // 꼭대기 앞뒤 기둥과 당김줄 + 말뚝
        for (int end = -1; end <= 1; end += 2)
        {
            float z = end * 1.4f;
            CreateWoodPole(tent.transform, new Vector3(0f, 0.85f, z), 1.9f, 0.05f, "TentPole");
            Vector3 ridge = new Vector3(0f, 1.65f, z);
            Vector3 stake = new Vector3(0f, 0.05f, z + end * 1.3f);
            CreateLocalRope(tent.transform, ridge, stake, 0.015f);
            CreateWoodPole(tent.transform, stake + Vector3.down * 0.1f, 0.35f, 0.035f, "Stake");
        }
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

    private void CreateLocalLog(Transform parent, Vector3 from, Vector3 to, float radius)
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
