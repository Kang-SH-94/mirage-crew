// =============================================================================
// ExpeditionCampSiteBuilder.cs  (에디터 전용)
// 역할: 15분 원정 맵의 "중간 캠프" 한 곳을 만든다. 지역과 지역 사이에서 모두 모여 쉬고, 출발을 정하는 곳.
//         - 땅: 지름 약 22m의 평평한 빈터. 둘레는 가파른 바위 비탈(걸어서 못 넘는다)로 막혀 있다.
//         - 가운데: 캠프(천막, 모닥불, 통나무 의자 8개, 투표 돌판, 상자, 깃발) = CampBuilder
//         - 북쪽: 다음 지역으로 가는 좁은 길. 나무 문(출발 전엔 닫힘)과 길 끝의 어두운 입구(통로)
//         - 남쪽: 앞 지역에서 건너와 도착하는 자리
// 붙이는 곳: 어디에도 붙이지 않는다. ExpeditionMapBuilder가 불러 쓴다.
//
// 좌표: origin = 빈터 가운데 바닥. 북쪽 = +Z. 땅 높이 공식(GetHeight)은 지형 메시와 캠프 물건 놓기에 같이 쓴다.
// =============================================================================
using UnityEngine;

public class ExpeditionCampSiteBuilder
{
    // ---- 크기 (미터). 캐릭터 키 약 1.85m, 점프 높이 1.2m 기준 ----
    private const float FlatRadius = 11f;     // 평평한 빈터 반지름 (8명이 둘러앉고도 남는다)
    private const float RimRadius = 15f;      // 비탈이 끝나는 반지름
    private const float RimHeight = 7f;       // 비탈 높이. 4m 사이에 7m를 올라가서(약 60도) 걸어서 못 넘는다
    private const float GridHalfSize = 19f;   // 지형 메시 절반 크기
    private const float GridStep = 1f;        // 지형 점 간격 (평평한 곳이 대부분이라 굵어도 된다)
    private const float TrailHalfWidth = 2f;  // 북쪽 출발 길의 절반 폭
    private const float GateZ = 11.5f;        // 나무 문 위치 (빈터 끝)
    private const float MouthZ = 16.5f;       // 길 끝 어두운 입구 위치

    private readonly TestMapMaterials materials;
    private readonly Vector3 origin;
    private readonly System.Random random;
    private Mesh rockMesh;

    // ---- 만든 뒤 원정 맵이 연결할 것들 ----
    public Vector2 CampCenter { get; private set; }     // CampBuilder 기준점 (월드 x, z)
    public Vector3 GatherCenter { get; private set; }   // 모이는 곳 중심 = 모닥불 (월드)
    public Transform ArrivalPoint { get; private set; } // 앞 지역에서 건너와 서는 자리 (발밑에서 1.1m 위, 북쪽을 본다)
    public GameObject ForwardGate { get; private set; } // 출발하면 꺼지는 나무 문
    public Transform PassageTrigger { get; private set; } // 길 끝 통로 (RegionPassage를 붙일 Trigger 상자)

    public ExpeditionCampSiteBuilder(TestMapMaterials materials, Vector3 origin, int seed)
    {
        this.materials = materials;
        this.origin = origin;
        random = new System.Random(seed);
    }

    /// <summary>월드 (x, z)의 땅 높이. 빈터는 평평하고, 둘레는 비탈, 북쪽 길만 평평하게 뚫려 있다.</summary>
    public float GetHeight(float x, float z)
    {
        float localX = x - origin.x;
        float localZ = z - origin.z;
        float distance = Mathf.Sqrt(localX * localX + localZ * localZ);
        // 비탈: 빈터 끝에서 테두리까지 부드럽게(SmoothStep) 올라간다
        float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FlatRadius, RimRadius, distance)) * RimHeight;

        // 북쪽 길: 가운데 폭(TrailHalfWidth) 안은 평평하고, 0.8m에 걸쳐 비탈로 이어진다
        if (localZ > 0f)
        {
            float trail = 1f - Mathf.InverseLerp(TrailHalfWidth, TrailHalfWidth + 0.8f, Mathf.Abs(localX));
            rim *= 1f - trail;
        }
        return origin.y + rim;
    }

    public void Build(Transform parent, string name)
    {
        rockMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        Transform site = new GameObject(name).transform;
        site.SetParent(parent, false);

        BuildGround(site, name);
        BuildRimRocks(site);

        // 캠프: 모닥불이 빈터 가운데 오도록 캠프 기준점을 옮긴다
        Vector2 middle = new Vector2(origin.x, origin.z);
        CampCenter = middle - CampBuilder.FireCenter(Vector2.zero);
        new CampBuilder(materials, GetHeight).Build(site, CampCenter);
        GatherCenter = new Vector3(middle.x, origin.y, middle.y);

        // 도착 자리: 남쪽, 모닥불을 보고 선다
        ArrivalPoint = new GameObject("ArrivalPoint").transform;
        ArrivalPoint.SetParent(site, false);
        ArrivalPoint.SetPositionAndRotation(origin + new Vector3(0f, 1.1f, -8f), Quaternion.identity);

        BuildGate(site);
        BuildTrailMouth(site);

        NatureDecorator.MarkStatic(site.gameObject);
    }

    // ---------------------------------------------------------------- 땅

    // 격자 지형 메시. 점 수: (19*2/1 + 1)^2 = 1521개. 충돌체도 같은 메시를 쓴다 (빈터라 오목해도 계산이 가볍다).
    private void BuildGround(Transform site, string name)
    {
        int count = Mathf.RoundToInt(GridHalfSize * 2f / GridStep) + 1;
        Vector3[] vertices = new Vector3[count * count];
        Vector2[] uvs = new Vector2[vertices.Length];
        for (int z = 0; z < count; z++)
        {
            for (int x = 0; x < count; x++)
            {
                float localX = -GridHalfSize + x * GridStep;
                float localZ = -GridHalfSize + z * GridStep;
                float height = GetHeight(origin.x + localX, origin.z + localZ) - origin.y;
                vertices[z * count + x] = new Vector3(localX, height, localZ);
                uvs[z * count + x] = new Vector2(localX, localZ) * 0.25f; // 4m마다 질감 반복
            }
        }
        int[] triangles = new int[(count - 1) * (count - 1) * 6];
        int t = 0;
        for (int z = 0; z < count - 1; z++)
        {
            for (int x = 0; x < count - 1; x++)
            {
                int a = z * count + x;
                int b = a + 1;
                int c = a + count;
                int d = c + 1;
                // 위에서 봤을 때 시계 방향 = 위를 보는 면
                triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
            }
        }
        Mesh mesh = new Mesh { name = "CampSiteGround_" + name };
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh = EditorAssetUtility.SaveOrLoadMesh(ProceduralMeshLibrary.MeshFolder, mesh);

        GameObject ground = NatureDecorator.CreateMeshObject("Ground", site, mesh, materials.path, origin, Quaternion.identity, Vector3.one);
        ground.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    // 비탈 위의 큰 바위들: 빈터를 둘러싼 벽처럼 보이게. 북쪽 길 자리는 비운다.
    private void BuildRimRocks(Transform site)
    {
        Transform rocks = new GameObject("RimRocks").transform;
        rocks.SetParent(site, false);
        const int rockCount = 22;
        for (int i = 0; i < rockCount; i++)
        {
            float angle = (i + NextRange(-0.3f, 0.3f)) * Mathf.PI * 2f / rockCount;
            float radius = NextRange(12.5f, 15.5f);
            float x = Mathf.Sin(angle) * radius;
            float z = Mathf.Cos(angle) * radius;
            if (z > 0f && Mathf.Abs(x) < TrailHalfWidth + 2.2f)
            {
                continue; // 길 자리
            }
            float size = NextRange(1.8f, 3.4f);
            float ground = GetHeight(origin.x + x, origin.z + z);
            // 바위 아래 1/3은 땅에 묻는다 (떠 보이지 않게)
            NatureDecorator.CreateMeshObject("RimRock", rocks, rockMesh, i % 3 == 0 ? materials.boulderMoss : materials.boulder,
                new Vector3(origin.x + x, ground + size * 0.3f, origin.z + z),
                Quaternion.Euler(NextRange(-10f, 10f), NextRange(0f, 360f), NextRange(-10f, 10f)),
                new Vector3(size * NextRange(1.1f, 1.5f), size, size * NextRange(1.0f, 1.3f)));
        }
    }

    // ---------------------------------------------------------------- 출발 문과 길 끝 입구

    // 통나무 문: 기둥 두 개는 땅에 박고 돌로 받친다. 가로대 두 개. 사람이 못 지나가게 상자 충돌체 하나로 막는다.
    private void BuildGate(Transform site)
    {
        ForwardGate = new GameObject("ForwardGate");
        ForwardGate.transform.SetParent(site, false);
        ForwardGate.transform.position = origin + new Vector3(0f, 0f, GateZ);

        float postX = TrailHalfWidth + 0.3f;
        for (int side = -1; side <= 1; side += 2)
        {
            CreateCylinder(ForwardGate.transform, "GatePost", new Vector3(side * postX, 0.85f, 0f), new Vector3(0.18f, 1.05f, 0.18f),
                Quaternion.identity, materials.bark);
            NatureDecorator.CreateMeshObject("PostStone", ForwardGate.transform, rockMesh, materials.boulder,
                new Vector3(side * (postX + 0.2f), 0.05f, -0.15f), Quaternion.Euler(0f, side * 40f, 0f), new Vector3(0.3f, 0.22f, 0.26f), local: true);
        }
        for (int i = 0; i < 2; i++)
        {
            float height = 0.55f + i * 0.5f;
            CreateCylinder(ForwardGate.transform, "GateBar", new Vector3(0f, height, 0f), new Vector3(0.14f, postX + 0.1f, 0.14f),
                Quaternion.Euler(0f, 0f, 90f + (i == 0 ? 2f : -1.5f)), materials.bark);
        }
        BoxCollider block = ForwardGate.AddComponent<BoxCollider>();
        block.center = new Vector3(0f, 1.2f, 0f);
        block.size = new Vector3(postX * 2f + 0.4f, 2.4f, 0.4f); // 점프(1.2m)로도 못 넘는 높이
    }

    // 길 끝: 큰 바위 두 개가 기대어 만든 어두운 틈. 그 앞의 보이지 않는 상자가 통로(RegionPassage)다.
    private void BuildTrailMouth(Transform site)
    {
        Transform mouth = new GameObject("TrailMouth").transform;
        mouth.SetParent(site, false);
        mouth.position = origin + new Vector3(0f, 0f, MouthZ);

        for (int side = -1; side <= 1; side += 2)
        {
            NatureDecorator.CreateMeshObject("MouthRock", mouth, rockMesh, materials.boulder,
                new Vector3(side * 3.3f, 1.5f, 0.4f), Quaternion.Euler(0f, side * 20f, side * -14f), new Vector3(1.6f, 3.4f, 2.2f), local: true);
        }
        // 위를 덮는 바위 (두 바위에 걸쳐 놓인다)
        NatureDecorator.CreateMeshObject("MouthCap", mouth, rockMesh, materials.boulderMoss,
            new Vector3(0f, 3.7f, 0.6f), Quaternion.Euler(0f, 15f, 0f), new Vector3(3.6f, 1.3f, 2.4f), local: true);
        // 틈 안쪽의 어둠: 뒤가 보이지 않게 어두운 판을 세운다 (천막 안쪽 그늘색)
        GameObject dark = GameObject.CreatePrimitive(PrimitiveType.Quad);
        dark.name = "MouthDark";
        dark.transform.SetParent(mouth, false);
        dark.transform.localPosition = new Vector3(0f, 1.5f, 1.4f);
        dark.transform.localScale = new Vector3(4.8f, 3.4f, 1f);
        dark.GetComponent<MeshRenderer>().sharedMaterial = materials.tentShadow;
        Object.DestroyImmediate(dark.GetComponent<Collider>());

        GameObject trigger = new GameObject("PassageTrigger");
        trigger.transform.SetParent(mouth, false);
        trigger.transform.localPosition = new Vector3(0f, 1.2f, -0.3f);
        BoxCollider box = trigger.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(TrailHalfWidth * 2f, 2.4f, 1.2f);
        PassageTrigger = trigger.transform;

        // 혹시 통로를 비껴 지나가도 땅 끝으로 나가지 못하게, 어둠 뒤에 보이지 않는 벽
        GameObject wall = new GameObject("BackWall");
        wall.transform.SetParent(mouth, false);
        wall.transform.localPosition = new Vector3(0f, 2f, 1.8f);
        wall.AddComponent<BoxCollider>().size = new Vector3(8f, 4f, 0.5f);
    }

    // ---------------------------------------------------------------- 도움 함수

    private static void CreateCylinder(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Quaternion localRotation, Material material)
    {
        GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cylinder.name = name;
        cylinder.transform.SetParent(parent, false);
        cylinder.transform.localPosition = localPosition;
        cylinder.transform.localRotation = localRotation;
        cylinder.transform.localScale = localScale;
        cylinder.GetComponent<MeshRenderer>().sharedMaterial = material;
        Object.DestroyImmediate(cylinder.GetComponent<Collider>()); // 문 전체를 상자 하나로 막는다
    }

    private float NextRange(float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }
}
