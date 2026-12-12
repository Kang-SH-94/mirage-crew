// =============================================================================
// LookoutTowerBuilder.cs  (에디터 전용)
// 역할: 먼저 왔던 탐험대가 세워 둔 나무 망루를 만든다. 사다리로 올라가는 높은 곳(높낮이 있는 길)이자,
//       멀리서도 보이는 길잡이(랜드마크). 꼭대기 발판에는 보물을 하나 둔다 (올라간 사람만 얻는다).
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

        // 꼭대기의 작은 탐험대 깃발 (멀리서 보이는 길잡이)
        Cylinder(root, "FlagPole", new Vector3(HalfDeck - 0.1f, railY + 0.8f, HalfDeck - 0.1f), 1.6f, 0.03f, Quaternion.identity, materials.bark, false);
        GameObject cloth = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cloth.name = "FlagCloth";
        cloth.transform.SetParent(root, false);
        cloth.transform.localPosition = new Vector3(HalfDeck - 0.1f + 0.35f, railY + 1.35f, HalfDeck - 0.1f);
        cloth.transform.localScale = new Vector3(0.7f, 0.42f, 0.02f);
        cloth.GetComponent<MeshRenderer>().sharedMaterial = materials.flagCloth;
        Object.DestroyImmediate(cloth.GetComponent<Collider>());

        NatureDecorator.MarkStatic(tower);
        // 보물 자리: 발판 위 북동쪽 모서리 근처 (사다리 입구에서 한 발짝 더 들어가야 한다)
        return root.TransformPoint(new Vector3(0.45f, DeckHeight + 0.03f, 0.5f));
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
