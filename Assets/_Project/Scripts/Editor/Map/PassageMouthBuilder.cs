// =============================================================================
// PassageMouthBuilder.cs  (에디터 전용)
// 역할: 지역과 지역을 잇는 "걸어 들어가는 굴 입구"를 만든다. 바위 언덕 하나에 굴이 뚫려 있고,
//       굴 안은 점점 어두워진다. 굴 중간쯤의 보이지 않는 상자가 통로(RegionPassage)다.
//       그래서 플레이어는 허공이 아니라 "굴 속으로 걸어 들어가다가" 화면이 어두워지며 다음 지역에 닿는다.
// 붙이는 곳: 어디에도 붙이지 않는다. ExpeditionMapBuilder(협곡 끝), ExpeditionCampSiteBuilder(캠프 북쪽 길 끝)가 부른다.
//
// 모양 (위치 기준점 = 굴 입구 바닥 가운데, 앞 = +Z = 굴 안쪽):
//   - 안쪽 단면: 세로 벽 + 둥근 천장 (폭 3.4m, 높이 약 3.1m). 캐릭터(1.85m) 둘이 나란히 걸어도 된다.
//   - 바깥 단면: 안쪽 단면을 크게 키우고 점마다 조금씩 울퉁불퉁하게 흔든 모양. 뒤로 갈수록 조금 좁아진다.
//   - 앞면: 안쪽과 바깥 단면 사이를 채운 바위 면 (아치 모양 구멍이 뚫린 판).
//   - 뒷면: 바깥은 바위로 막고, 굴 안쪽 끝은 어둠 판으로 막는다 (뒤가 보이지 않게).
//   하나의 닫힌 메시라서 바위끼리 서로 뚫고 들어간 자국이 생기지 않는다.
//   - 떠나는 굴: 안쪽 절반부터 바닥·천장이 함께 내려간다 (최대 1.4m, FloorDrop). 안쪽은 빛을 받지 않는 검은 어둠이라
//     "땅속으로 내려가는 깊은 굴"로 보인다. 그 아래 땅은 지형 쪽에서 같이 파 준다 (TestMapLayout, ExpeditionCampSiteBuilder).
//   - 양옆과 뒤에 큰 바위 어깨(Shoulder)를 반쯤 묻어, 굴 언덕이 따로 선 상자가 아니라 주변 비탈·절벽에서 솟은 바위로 보이게 한다.
//   - 도착 굴: 넘어오고 잠시 뒤 굴 천장이 무너져 돌이 쏟아진다 (TunnelCollapseEvent: 흙먼지·소리·화면 흔들림).
//     그래서 "왜 지나온 길이 막혔나"가 눈앞에서 보인다.
//
// 성능: 점 수백 개짜리 메시 하나 + 충돌체 하나. 한 지역에 한두 개뿐이다. 정적(static) 물체로 표시한다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

// 굴 입구의 쓰임. 떠나는 쪽과 도착하는 쪽을 같은 모양으로 짝지어, 넘어간 뒤 돌아보면 "저 굴로 왔구나"를 알 수 있게 한다.
public enum MouthRole
{
    Departure, // 다음 지역으로 가는 입구: 양옆에 등불 기둥 (멀리서도 "여기가 다음 지역 길"), 굴 안에 통로 상자, 안쪽은 내려가는 어둠
    Arrival,   // 도착한 곳: 같은 모양의 굴에서 걸어 나온다. 넘어온 직후 굴 천장이 무너져 되돌아갈 수 없는 이유가 눈앞에서 생긴다
}

public static class PassageMouthBuilder
{
    // ---- 굴 안쪽 크기 (미터) ----
    private const float InnerHalfWidth = 1.7f;
    private const float InnerWallHeight = 1.8f;
    private const float InnerArchHeight = 1.3f;
    private const int ArchSegments = 9;          // 둥근 천장을 몇 조각으로 나눌지
    private const int DepthSlices = 6;           // 굴 길이 방향 조각 수
    private const float DarkFromDepth = 0.45f;   // 굴 길이의 이 비율부터 벽이 어두운 재질이 된다
    private const float DescentStart = 0.4f;     // 떠나는 굴: 굴 길이의 이 비율부터 바닥이 내려간다
    public const float DescentDepth = 1.4f;      // 떠나는 굴: 굴 끝에서 바닥이 내려간 깊이 (미터). 경사 약 20도라 걸어서 내려간다
    public const float CutHalfWidth = 2.1f;      // 지형이 굴 바닥 아래로 파여야 하는 폭의 절반 (안쪽 폭 1.7 + 여유)
    private const string DarkMaterialFolder = "Assets/_Project/Art/Materials/Map/Props";

    /// <summary>
    /// 떠나는 굴 바닥이 입구 높이에서 얼마나 내려갔는지 (미터, 0 이상). alongRatio = 굴 안으로 들어간 거리 / 굴 길이.
    /// 지형 쪽(TestMapLayout, ExpeditionCampSiteBuilder)이 같은 값으로 굴 밑 땅을 파서, 땅이 굴 바닥을 뚫고 올라오지 않게 한다.
    /// </summary>
    public static float FloorDrop(float alongRatio)
    {
        return DescentDepth * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DescentStart, 1f, alongRatio));
    }

    /// <summary>만든 굴 입구에서 원정 맵이 연결할 것들.</summary>
    public struct Result
    {
        public Transform root;
        public Transform passageTrigger; // 떠나는 쪽: RegionPassage를 붙일 Trigger 상자 (굴 안 중간쯤). 도착 쪽은 null
        public Transform arrivalPoint;   // 도착 쪽: 굴 입구 안쪽에 서서 바깥을 보는 자리 (발밑에서 1.1m 위). 떠나는 쪽은 null
    }

    /// <summary>
    /// 굴 입구를 만든다.
    /// outerHalfWidth / outerHeight: 바위 언덕의 크기. 협곡 길 끝처럼 빈 땅이면 크게, 캠프 길처럼 절벽 틈이면 틈을 꽉 채우게.
    /// depth: 굴 길이. 통로 상자는 그 중간쯤에 놓인다.
    /// </summary>
    public static Result Build(Transform parent, string name, MouthRole role, Vector3 floorPosition, float yawDegrees,
        TestMapMaterials materials, Material rock, float outerHalfWidth, float outerHeight, float depth, int seed)
    {
        // 굴 속 어둠: 빛을 받지 않는(Unlit) 거의 검은색. 빛을 받는 재질은 주변광 때문에 벽처럼 보여서 "막힌 굴"로 읽혔다 (테스트 지적)
        Material darkness = GetTunnelDarkMaterial();
        bool descend = role == MouthRole.Departure;
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(floorPosition, Quaternion.Euler(0f, yawDegrees, 0f));

        Mesh mesh = BuildMesh(name, outerHalfWidth, outerHeight, depth, seed, descend);
        GameObject body = new GameObject("RockBody");
        body.transform.SetParent(root.transform, false);
        body.AddComponent<MeshFilter>().sharedMesh = mesh;
        // 칸 0 = 바위, 칸 1 = 굴 안쪽 어둠
        body.AddComponent<MeshRenderer>().sharedMaterials = new[] { rock, darkness };
        body.AddComponent<MeshCollider>().sharedMesh = mesh;

        Result result = new Result { root = root.transform };
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
        if (role == MouthRole.Departure)
        {
            GameObject trigger = new GameObject("PassageTrigger");
            trigger.transform.SetParent(root.transform, false);
            trigger.transform.localPosition = new Vector3(0f, 1.2f - FloorDrop(0.6f), depth * 0.6f); // 내려간 바닥에 맞춘다
            BoxCollider box = trigger.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(InnerHalfWidth * 2f, 2.4f, 1.2f);
            result.passageTrigger = trigger.transform;
            BuildDepartureMarkers(root.transform, materials, stone);
        }
        else
        {
            BuildCollapse(root.transform, materials, stone, depth);
            Transform arrival = new GameObject("ArrivalPoint").transform;
            arrival.SetParent(root.transform, false);
            // 굴 입구 바로 안쪽에 서서 바깥(-Z)을 본다. 돌아보면 무너진 굴이 보인다.
            arrival.localPosition = new Vector3(0f, 1.1f, 1.4f);
            arrival.localRotation = Quaternion.Euler(0f, 180f, 0f);
            result.arrivalPoint = arrival;
        }

        BuildFaceRocks(root.transform, rock, stone, outerHalfWidth, outerHeight, seed);
        BuildShoulders(root.transform, rock, stone, outerHalfWidth, outerHeight, depth, seed);
        NatureDecorator.MarkStatic(root);
        if (role == MouthRole.Arrival)
        {
            // 무너지는 돌은 움직이므로 Static(정적 묶음 그리기)에서 뺀다. Static이면 실행 중 움직여도 화면에서 안 움직인다.
            Transform collapse = root.transform.Find("Collapse");
            foreach (Transform part in collapse.GetComponentsInChildren<Transform>())
            {
                UnityEditor.GameObjectUtility.SetStaticEditorFlags(part.gameObject, 0);
            }
        }
        return result;
    }

    // 떠나는 입구 표시: 입구 양옆에 등불을 매단 기둥. 기둥은 땅에 박고 돌로 괸다.
    // (예전 깃발은 뜻 없는 빨간 네모라 뺐다: 테스트 지적. 등불 기둥만으로 "여기가 다음 길"이 읽힌다)
    // 등불은 따뜻한 점 조명 (그림자 없음, 깜빡임 없음: CLAUDE.md 11번). 빛은 반드시 등불 유리 안에서 나온다.
    private static void BuildDepartureMarkers(Transform root, TestMapMaterials materials, Mesh stone)
    {
        Mesh poleMesh = NatureMeshLibrary.GetTaperedCylinder("Taper_MarkerPole", 0.075f, 0.06f, 3.2f, 8);
        for (int side = -1; side <= 1; side += 2)
        {
            // 기둥: 0.4m는 땅에 박혀 있다. 아주 조금 바깥으로 기울었다.
            Vector3 basePosition = new Vector3(side * (InnerHalfWidth + 0.9f), 0f, -1.1f);
            NatureDecorator.CreateMeshObject("MarkerPole", root, poleMesh, materials.bark, basePosition + new Vector3(0f, -0.4f, 0f),
                Quaternion.Euler(0f, 0f, side * -2f), Vector3.one, local: true);
            for (int i = 0; i < 3; i++)
            {
                float angle = (i * 120f + side * 30f) * Mathf.Deg2Rad;
                NatureDecorator.CreateMeshObject("PoleStone", root, stone, materials.boulder,
                    basePosition + new Vector3(Mathf.Cos(angle) * 0.22f, 0.05f, Mathf.Sin(angle) * 0.22f),
                    Quaternion.Euler(0f, i * 70f, 0f), new Vector3(0.24f, 0.17f, 0.21f), local: true);
            }
            // 기둥 위쪽에서 굴 입구 쪽으로 뻗은 걸이 막대 + 받침 버팀목, 끝에서 사슬로 등불을 매단다
            float hookHeight = 2.55f;
            Vector3 hookStart = basePosition + new Vector3(0f, hookHeight, 0f);
            Vector3 hookEnd = hookStart + new Vector3(-side * 0.5f, 0f, 0f);
            LanternBuilder.BuildHangingLantern(root, materials, hookStart, hookEnd, 0.32f);
        }
    }

    // 도착 쪽 굴 안: 넘어온 직후 천장이 무너져 돌이 쌓인다 (되돌아갈 수 없는 이유가 눈앞에서 생긴다).
    // 돌의 "다 무너진 뒤 자리"를 여기서 정하고, TunnelCollapseEvent가 처음엔 숨겨 두었다가 천장에서 떨어뜨린다.
    // 돌은 바닥에 앉히고, 굴 폭 안에서 서로 조금씩만 기댄다.
    private static void BuildCollapse(Transform root, TestMapMaterials materials, Mesh stone, float depth)
    {
        Transform group = new GameObject("Collapse").transform;
        group.SetParent(root, false);

        // (x, 높이, 깊이 비율, 크기) — 아래 큰 돌 위에 작은 돌을 얹는다. 굴 벽(폭 1.7m)을 넘지 않게 크기를 정했다.
        Vector4[] rocks =
        {
            new Vector4(-0.8f, 0.35f, 0.55f, 0.9f), new Vector4(0.75f, 0.4f, 0.6f, 1.0f), new Vector4(0f, 0.3f, 0.5f, 0.7f),
            new Vector4(-0.3f, 1.05f, 0.62f, 0.75f), new Vector4(0.45f, 1.2f, 0.68f, 0.7f), new Vector4(0f, 1.85f, 0.72f, 0.65f),
            new Vector4(0.9f, 0.15f, 0.42f, 0.35f), new Vector4(-1.0f, 0.12f, 0.4f, 0.3f),
        };
        Transform[] fallen = new Transform[rocks.Length];
        for (int i = 0; i < rocks.Length; i++)
        {
            Vector4 r = rocks[i];
            GameObject piece = NatureDecorator.CreateMeshObject("CollapsedRock", group, stone, i % 3 == 0 ? materials.boulderMoss : materials.boulder,
                new Vector3(r.x, r.y, depth * r.z), Quaternion.Euler(i * 23f, i * 61f, i * 17f),
                new Vector3(r.w * 1.15f, r.w * 0.85f, r.w), local: true);
            NatureDecorator.AddSolidCollider(piece); // 무너진 돌은 단단하다 (손이나 몸이 뚫고 들어가지 않게)
            fallen[i] = piece.transform;
        }
        // 무너진 돌 사이로 지나가지 못하게 보이지 않는 벽 하나 (처음부터 켜져 있다: 도착 자리는 이 벽보다 바깥쪽)
        GameObject wall = new GameObject("CollapseBlock");
        wall.transform.SetParent(root, false);
        wall.transform.localPosition = new Vector3(0f, 1.5f, depth * 0.55f);
        wall.AddComponent<BoxCollider>().size = new Vector3(InnerHalfWidth * 2f, 3f, 0.6f);

        // 도착 감지 상자: 도착 자리(굴 입구 안 1.4m)를 감싼다. 이 PC의 플레이어가 여기 나타나면 무너짐이 시작된다.
        GameObject sensor = new GameObject("ArrivalSensor");
        sensor.transform.SetParent(root, false);
        sensor.transform.localPosition = new Vector3(0f, 1.2f, 1.4f);
        BoxCollider sensorBox = sensor.AddComponent<BoxCollider>();
        sensorBox.isTrigger = true;
        sensorBox.size = new Vector3(InnerHalfWidth * 2f, 2.4f, 1.6f);
        TunnelCollapseEvent collapseEvent = sensor.AddComponent<TunnelCollapseEvent>();
        EditorAssetUtility.SetReferenceArray(collapseEvent, "rocks", fallen);
        EditorAssetUtility.SetReference(collapseEvent, "dustPoint", CreatePoint(root, "CollapseDust", new Vector3(0f, 1.0f, depth * 0.5f)));
    }

    private static Transform CreatePoint(Transform parent, string name, Vector3 localPosition)
    {
        Transform point = new GameObject(name).transform;
        point.SetParent(parent, false);
        point.localPosition = localPosition;
        return point;
    }

    // 큰 바위 어깨: 굴 언덕 양옆과 뒤에 반쯤 묻힌 큰 바위. 뒤로 갈수록 크고 낮게 이어져, 굴 언덕이 주변 비탈·절벽과
    // 한 덩어리로 보이게 한다 (테스트 지적: "굴 뒤쪽이 배경과 안 합쳐져 있어"). 길(굴 앞)과 굴 속은 막지 않는다 (보호 구역).
    // 이름에 Rock을 넣지 않는다: 자동 겹침 검사(OverlapCheck)가 장식으로 여겨 빼지 않게.
    private static void BuildShoulders(Transform root, Material rock, Mesh stone, float outerHalfWidth, float outerHeight, float depth, int seed)
    {
        System.Random random = new System.Random(seed * 17 + 3);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int k = 0; k < 3; k++)
            {
                float size = outerHeight * (0.6f - k * 0.1f) * (0.9f + 0.2f * (float)random.NextDouble());
                // 바위가 어느 쪽으로 돌아가도 차지하는 가로 반지름 (메시 반지름 1 x 가장 큰 배율)
                float reach = size;
                // 길·굴 입구를 막지 않게 (테스트 지적: "여긴 왜 돌로 막혀있어"):
                //   안쪽 끝이 굴 언덕 바깥벽(outerHalfWidth)에서 30cm 안까지만 들어오고,
                //   앞쪽 끝이 굴 입구(z = 0)보다 50cm 넘게 앞으로 나오지 않게 중심을 잡는다.
                // 예전 식(outerHalfWidth x 0.85)은 협곡 끝 굴처럼 큰 굴에서 바위 반지름이 4m를 넘어 입구 앞 길을 덮었다.
                float x = side * (outerHalfWidth - 0.3f + reach + k * 1.1f);
                float z = Mathf.Max(depth * (0.25f + k * 0.3f), reach - 0.5f);
                Vector3 position = new Vector3(x, size * 0.15f - 0.4f, z);
                GameObject shoulder = NatureDecorator.CreateMeshObject("Shoulder", root, stone, rock, position,
                    Quaternion.Euler((float)random.NextDouble() * 15f, (float)random.NextDouble() * 360f, (float)random.NextDouble() * 15f),
                    new Vector3(size * 0.9f, size * 0.7f, size), local: true);
                NatureDecorator.AddSolidCollider(shoulder);
            }
        }
        // 뒤: 굴 언덕 뒤를 낮은 바위 두 개가 비탈처럼 받친다 (뒤에서 봐도 끊긴 단면이 없다)
        for (int i = 0; i < 2; i++)
        {
            float size = outerHeight * (0.7f - i * 0.15f);
            Vector3 position = new Vector3((i == 0 ? -0.35f : 0.45f) * outerHalfWidth, size * 0.1f - 0.5f, depth + size * 0.25f + i * 0.8f);
            GameObject back = NatureDecorator.CreateMeshObject("Shoulder", root, stone, rock, position,
                Quaternion.Euler(0f, i * 80f + seed, 0f), new Vector3(size * 1.1f, size * 0.6f, size * 0.9f), local: true);
            NatureDecorator.AddSolidCollider(back);
        }
    }

    // 굴 속 어둠 재질: 빛을 받지 않는 거의 검은색 (URP Unlit). 한 번 만들고 다시 쓴다.
    private static Material GetTunnelDarkMaterial()
    {
        string path = DarkMaterialFolder + "/M_Map_TunnelDark.mat";
        Material material = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }
        EditorAssetUtility.EnsureFolder(DarkMaterialFolder);
        material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        material.SetColor("_BaseColor", new Color(0.035f, 0.028f, 0.024f, 1f));
        material.enableInstancing = true;
        UnityEditor.AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // ---------------------------------------------------------------- 메시

    // 단면의 점 목록 (오른쪽 바닥 → 오른쪽 벽 → 천장 → 왼쪽 벽 → 왼쪽 바닥). 바깥 단면도 같은 개수.
    private static List<Vector2> InnerOutline()
    {
        List<Vector2> points = new List<Vector2>();
        points.Add(new Vector2(InnerHalfWidth, 0f));
        for (int i = 0; i <= ArchSegments; i++)
        {
            float t = Mathf.PI * i / ArchSegments; // 0(오른쪽) ~ PI(왼쪽)
            points.Add(new Vector2(Mathf.Cos(t) * InnerHalfWidth, InnerWallHeight + Mathf.Sin(t) * InnerArchHeight));
        }
        points.Add(new Vector2(-InnerHalfWidth, 0f));
        return points;
    }

    private static Mesh BuildMesh(string name, float outerHalfWidth, float outerHeight, float depth, int seed, bool descend)
    {
        System.Random random = new System.Random(seed);
        List<Vector2> inner = InnerOutline();
        int count = inner.Count;
        float innerTop = InnerWallHeight + InnerArchHeight;

        // 바깥 단면: 안쪽 점을 언덕 크기만큼 키우고 흔든다. 바닥 두 점은 땅속(-1.5m)까지 내려, 옆 땅이 낮은 비탈에서도 밑이 떠 보이지 않게.
        Vector2[,] outer = new Vector2[DepthSlices + 1, count];
        for (int k = 0; k <= DepthSlices; k++)
        {
            float along = (float)k / DepthSlices;
            float taper = 1f - 0.22f * along; // 뒤로 갈수록 조금 좁고 낮아진다
            for (int i = 0; i < count; i++)
            {
                Vector2 p = inner[i];
                float sx = outerHalfWidth / InnerHalfWidth;
                float sy = outerHeight / innerTop;
                float wobble = 1f + ((float)random.NextDouble() - 0.5f) * 0.18f;
                Vector2 o = new Vector2(p.x * sx * taper * wobble, p.y * sy * taper * wobble);
                if (i == 0 || i == count - 1)
                {
                    o.y = -1.5f;
                }
                outer[k, i] = o;
            }
        }

        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> rockTriangles = new List<int>();
        List<int> darkTriangles = new List<int>();

        // 1) 앞면: 안쪽 단면과 바깥 단면(첫 조각) 사이를 띠로 채운다. 앞(-Z)을 본다.
        for (int i = 0; i < count - 1; i++)
        {
            Vector3 a = new Vector3(inner[i].x, inner[i].y, 0f);
            Vector3 b = new Vector3(inner[i + 1].x, inner[i + 1].y, 0f);
            Vector3 c = new Vector3(outer[0, i].x, outer[0, i].y, -0.15f);
            Vector3 d = new Vector3(outer[0, i + 1].x, outer[0, i + 1].y, -0.15f);
            AddQuadFacing(vertices, uvs, rockTriangles, a, b, d, c, Vector3.back);
        }

        // 2) 바깥 겉면과 3) 굴 안쪽 벽: 조각마다 띠를 잇는다
        for (int k = 0; k < DepthSlices; k++)
        {
            float z0 = depth * k / DepthSlices;
            float z1 = depth * (k + 1) / DepthSlices;
            bool dark = (float)k / DepthSlices >= DarkFromDepth;
            for (int i = 0; i < count - 1; i++)
            {
                // 바깥: 바깥쪽(가운데에서 멀어지는 쪽)을 본다
                Vector3 oa = new Vector3(outer[k, i].x, outer[k, i].y, z0 - (k == 0 ? 0.15f : 0f));
                Vector3 ob = new Vector3(outer[k, i + 1].x, outer[k, i + 1].y, z0 - (k == 0 ? 0.15f : 0f));
                Vector3 oc = new Vector3(outer[k + 1, i].x, outer[k + 1, i].y, z1);
                Vector3 od = new Vector3(outer[k + 1, i + 1].x, outer[k + 1, i + 1].y, z1);
                Vector2 mid = (outer[k, i] + outer[k, i + 1]) * 0.5f;
                AddQuadFacing(vertices, uvs, rockTriangles, oa, ob, od, oc, new Vector3(mid.x, mid.y + 0.5f, 0f));

                // 안쪽: 굴 가운데 쪽을 본다 (안에서 보이게)
                Vector3 ia = new Vector3(inner[i].x, inner[i].y, z0);
                Vector3 ib = new Vector3(inner[i + 1].x, inner[i + 1].y, z0);
                Vector3 ic = new Vector3(inner[i].x, inner[i].y, z1);
                Vector3 id = new Vector3(inner[i + 1].x, inner[i + 1].y, z1);
                Vector2 innerMid = (inner[i] + inner[i + 1]) * 0.5f;
                Vector3 towardCenter = new Vector3(-innerMid.x, InnerWallHeight * 0.6f - innerMid.y, 0f);
                AddQuadFacing(vertices, uvs, dark ? darkTriangles : rockTriangles, ia, ib, id, ic, towardCenter);
            }
            // 굴 바닥 (위를 본다)
            Vector3 fa = new Vector3(InnerHalfWidth, 0.01f, z0);
            Vector3 fb = new Vector3(-InnerHalfWidth, 0.01f, z0);
            Vector3 fc = new Vector3(InnerHalfWidth, 0.01f, z1);
            Vector3 fd = new Vector3(-InnerHalfWidth, 0.01f, z1);
            AddQuadFacing(vertices, uvs, dark ? darkTriangles : rockTriangles, fa, fb, fd, fc, Vector3.up);
        }

        // 4) 뒷면: 바깥 단면 마지막 조각을 부채꼴로 막고(뒤를 본다), 굴 안쪽 끝은 어둠 판으로 막는다(앞을 본다)
        Vector3 backCenter = new Vector3(0f, outerHeight * 0.35f, depth);
        Vector3 innerBackCenter = new Vector3(0f, innerTop * 0.5f, depth - 0.02f);
        for (int i = 0; i < count - 1; i++)
        {
            Vector3 a = new Vector3(outer[DepthSlices, i].x, outer[DepthSlices, i].y, depth);
            Vector3 b = new Vector3(outer[DepthSlices, i + 1].x, outer[DepthSlices, i + 1].y, depth);
            AddTriangleFacing(vertices, uvs, rockTriangles, backCenter, a, b, Vector3.forward);

            Vector3 ia = new Vector3(inner[i].x, inner[i].y, depth - 0.02f);
            Vector3 ib = new Vector3(inner[i + 1].x, inner[i + 1].y, depth - 0.02f);
            AddTriangleFacing(vertices, uvs, darkTriangles, innerBackCenter, ia, ib, Vector3.back);
        }
        // 바깥 바닥 두 점 사이(굴 바닥 아래)도 막아 둔다: 땅이 낮은 쪽에서 틈이 보이지 않게
        Vector3 leftBottom = new Vector3(outer[DepthSlices, count - 1].x, -1.5f, depth);
        Vector3 rightBottom = new Vector3(outer[DepthSlices, 0].x, -1.5f, depth);
        AddTriangleFacing(vertices, uvs, rockTriangles, backCenter, leftBottom, rightBottom, Vector3.forward);

        // 떠나는 굴: 안쪽으로 갈수록 바닥·벽·천장을 같이 내린다 (모양은 그대로, 굴 전체가 땅속으로 기울어 들어간다)
        if (descend)
        {
            for (int i = 0; i < vertices.Count; i++)
            {
                Vector3 v = vertices[i];
                v.y -= FloorDrop(Mathf.Clamp01(v.z / depth));
                vertices[i] = v;
            }
        }

        Mesh mesh = new Mesh { name = "PassageMouth_" + name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(rockTriangles, 0);
        mesh.SetTriangles(darkTriangles, 1);
        // 면마다 점을 따로 두었으므로 각진 바위 면으로 보인다 (깎아지른 바위 느낌, 협곡 절벽과 같은 방식)
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents(); // 사진 질감의 울퉁불퉁함(노멀맵)이 보이려면 필요하다
        return EditorAssetUtility.SaveOrLoadMesh(ProceduralMeshLibrary.MeshFolder, mesh);
    }

    // 사각형 하나 = 삼각형 둘. "facing" 쪽에서 봤을 때 앞면이 되도록 순서를 알아서 맞춘다.
    // (Unity는 시계 방향으로 보이는 면만 그린다. 계산이 헷갈리기 쉬워서 법선으로 확인해 뒤집는다)
    private static void AddQuadFacing(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles,
        Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
    {
        AddTriangleFacing(vertices, uvs, triangles, a, b, c, facing);
        AddTriangleFacing(vertices, uvs, triangles, a, c, d, facing);
    }

    private static void AddTriangleFacing(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles,
        Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
    {
        Vector3 normal = Vector3.Cross(b - a, c - a);
        if (normal.sqrMagnitude < 1e-8f)
        {
            return; // 넓이가 없는 삼각형은 넣지 않는다 (법선이 0이 되면 화면에 하얀 점이 생길 수 있다)
        }
        if (Vector3.Dot(normal, facing) < 0f)
        {
            Vector3 swap = b;
            b = c;
            c = swap;
            normal = -normal;
        }
        int start = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        // UV: 면이 향하는 쪽에 따라 옆에서 비추듯 깐다 (4m마다 한 번 반복). 협곡 절벽(TerrainMeshBuilder)과 같은 방식.
        uvs.Add(WallUv(a, normal));
        uvs.Add(WallUv(b, normal));
        uvs.Add(WallUv(c, normal));
        triangles.Add(start);
        triangles.Add(start + 1);
        triangles.Add(start + 2);
    }

    private static Vector2 WallUv(Vector3 p, Vector3 n)
    {
        float ax = Mathf.Abs(n.x);
        float ay = Mathf.Abs(n.y);
        float az = Mathf.Abs(n.z);
        if (ay >= ax && ay >= az)
        {
            return new Vector2(p.x, p.z) * 0.25f;
        }
        return ax > az ? new Vector2(p.z, p.y) * 0.25f : new Vector2(p.x, p.y) * 0.25f;
    }

    // 입구 앞면 둘레에 큰 바위를 반쯤 박는다. 앞면이 절벽에 붙인 네모난 판처럼 보이지 않게 윤곽을 깨는 것 (테스트 지적).
    // 굴 구멍(InnerHalfWidth) 바깥에만 놓아 지나가는 길을 막지 않는다.
    private static void BuildFaceRocks(Transform root, Material rock, Mesh stone, float outerHalfWidth, float outerHeight, int seed)
    {
        System.Random random = new System.Random(seed * 31 + 7);
        // (x 비율, 높이 비율, 반지름 m) — 아래 모서리는 크고, 위로 갈수록 작다
        float[,] spots =
        {
            { -0.92f, 0.12f, 1.3f }, { 0.95f, 0.18f, 1.2f },
            { -1.0f, 0.55f, 1.0f }, { 0.98f, 0.6f, 0.95f },
            { -0.5f, 0.98f, 1.05f }, { 0.35f, 1.02f, 0.9f },
        };
        for (int i = 0; i < spots.GetLength(0); i++)
        {
            float size = spots[i, 2] * (0.85f + 0.3f * (float)random.NextDouble());
            Vector3 position = new Vector3(spots[i, 0] * outerHalfWidth, spots[i, 1] * outerHeight - size * 0.2f, 0.15f + 0.25f * (float)random.NextDouble());
            GameObject faceRock = NatureDecorator.CreateMeshObject("FaceRock", root, stone, rock, position,
                Quaternion.Euler((float)random.NextDouble() * 20f, (float)random.NextDouble() * 360f, (float)random.NextDouble() * 20f),
                new Vector3(size, size * 0.8f, size * 0.7f), local: true);
            NatureDecorator.AddSolidCollider(faceRock); // 큰 바위라 안 뚫린다 (굴 구멍 바깥이라 길은 막지 않는다)
        }
    }
}
