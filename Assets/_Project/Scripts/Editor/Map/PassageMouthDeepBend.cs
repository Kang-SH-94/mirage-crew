// =============================================================================
// PassageMouthDeepBend.cs  (에디터 전용)
// 역할: 다음 지역으로 떠나는 굴(PassageMouthBuilder, MouthRole.Departure)의 안쪽 끝에 이어 붙이는
//       "왼쪽으로 꺾이며 더 내려가는 굴" + 굴 버팀 나무틀 + 천장 밧줄에 매단 등불 줄 + 모퉁이 너머 새어 나오는 빛.
// 붙이는 곳: 어디에도 붙이지 않는다. PassageMouthBuilder.Build가 떠나는 굴을 만들 때 부른다.
//
// 왜 (2026-12-13 테스트 지적이 여러 번: "입구 안이 돌로 막힌 것처럼 보인다", "안쪽 돌 경사로가 왜 있는지 모르겠다"):
//   곧은 굴 끝을 어둠 판으로 막으면 밝은 날에는 판·벽으로 읽혔다. 시안(art-mock/fix-renders/canyon-exit-cave-mock-v2.jpg,
//   사용자 OK)처럼 굴이 산 속으로 내려가다 꺾이고, 등불이 모퉁이 너머로 이어지면 "길이 안으로 계속된다"가 보인다.
//
// 모양 (좌표 = 굴 입구 바닥 가운데 기준, +Z = 굴 안쪽, 왼쪽 = -X):
//   곧은 굴 끝(z = depth, 바닥 -DescentDepth)에서 같은 단면(PassageMouthBuilder.InnerOutline)으로 이어
//   반지름 TurnRadius로 TurnDegrees만큼 왼쪽으로 돌고, TailLength만큼 곧게 간 뒤 바위로 닫힌다 (끝은 주변광이 거의 안 들어 어둡다).
//   그동안 바닥은 ExtraDrop만큼 더 내려간다. 바깥 껍질도 닫아서 어느 쪽에서 봐도 구멍이 없다 (CLAUDE.md 11번: 닫힌 메시).
//   원정 맵은 통로 상자(굴 안 0.6 지점)에서 넘어가지만, 넓은 테스트 맵에서는 사람이 꺾인 굴 끝까지 걸어 들어온다.
//   그래서 메시 충돌체를 둔다: 벽을 뚫고 나가 굴 바깥 빈 곳(검은 틈)으로 빠지지 않고, 바닥을 밟고 걷는다 (2026-12-13 테스트).
//
// 성능: 메시 하나(점 약 2천 개) + 등불 넷(그림자 없는 점 조명) + 새어 나오는 빛 하나. 지역마다 떠나는 굴은 하나뿐이다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class PassageMouthDeepBend
{
    private const float TurnRadius = 3.6f;      // 꺾이는 반지름 (미터). 굴 폭 3.4m보다 커야 안쪽 벽이 접히지 않는다
    private const float TurnDegrees = 80f;      // 왼쪽으로 도는 각도. 90도 가까이 돌아야 입구에서 끝이 안 보인다
    private const float TailLength = 2.4f;      // 꺾인 뒤 곧게 가는 길이
    private const float ExtraDrop = 1.6f;       // 꺾이는 동안 바닥이 더 내려가는 깊이 (경사 약 12도)
    private const int Steps = 16;               // 굴 길이 방향 조각 수
    private const float OuterScaleX = 1.45f;    // 바깥 껍질 = 안쪽 단면을 이만큼 키운 것 (벽 두께 약 0.8m)
    private const float OuterScaleY = 1.3f;
    private const float OuterFloorDepth = 1.2f; // 바깥 껍질 바닥은 굴 바닥보다 이만큼 아래 (밑이 비어 보이지 않게)
    private const float RopeBelowCeiling = 0.06f;
    // 칸마다 받는 주변광 비율: 바깥 껍질 1, 안쪽 벽 = 곧은 굴 안쪽 두 번째 단계와 같게(이음매에서 밝기가 안 끊기게), 끝 = 거의 0
    private static readonly float[] BendAmbientFractions = { 1f, 0.45f, 0.05f };

    /// <param name="turn">-1 = 왼쪽으로 꺾임(기본), +1 = 오른쪽. 굴 옆에 다른 지형(구덩이 등)이 붙은 쪽은 피한다.</param>
    public static void Build(Transform root, string name, TestMapMaterials materials, Material rock, float depth, int seed, float turn = -1f)
    {
        List<Vector3> centers = new List<Vector3>();
        List<Vector3> forwards = new List<Vector3>();
        SampleCenterLine(depth, turn, centers, forwards);

        Mesh mesh = BuildMesh(name + (turn > 0f ? "_R" : ""), centers, forwards, seed);
        GameObject body = new GameObject("DeepBend");
        body.transform.SetParent(root, false);
        // 칸 0 = 바깥 바위, 1 = 안쪽 벽 (등불 빛을 받고 주변광은 조금만), 2 = 끝 (주변광이 거의 안 듦).
        // 모두 같은 바위 재질이다. 어둠은 빛으로 만든다 (CLAUDE.md 11번, AmbientShade).
        AmbientShadeParts.Build(body.transform, mesh, rock, BendAmbientFractions);
        body.AddComponent<MeshCollider>().sharedMesh = mesh;

        BuildTimberFrames(root, materials, depth);
        BuildLanternLine(root, materials, depth, centers);
        // 모퉁이 너머에서 새어 나오는 따뜻한 빛: 굴 끝이 막다른 곳이 아니라 다음 지역으로 이어진다는 표시.
        // 그림자 없음, 깜빡임 없음 (CLAUDE.md 11번). 빛 자체는 보이지 않는 끝 쪽에 있어 벽에 비친 빛만 보인다.
        Vector3 end = centers[centers.Count - 1];
        CreateLight(root, "BendGlow", end - forwards[forwards.Count - 1] * 0.8f + Vector3.up * 1.4f, 2.2f, 7f);
    }

    // ---------------------------------------------------------------- 중심선

    // 곧은 굴 끝에서 시작해 왼쪽으로 돌고 곧게 간다. 시작 방향(+Z)과 곧은 굴의 끝 방향이 같아 이음매가 꺾이지 않는다.
    private static void SampleCenterLine(float depth, float turn, List<Vector3> centers, List<Vector3> forwards)
    {
        float mirror = turn > 0f ? -1f : 1f; // 오른쪽으로 꺾을 때는 왼쪽 굴을 좌우로 뒤집는다
        Vector3 start = new Vector3(0f, -PassageMouthBuilder.DescentDepth, depth);
        Vector3 arcCenter = start + new Vector3(-TurnRadius, 0f, 0f); // 왼쪽으로 돌므로 원의 중심은 왼쪽
        float arcLength = TurnRadius * TurnDegrees * Mathf.Deg2Rad;
        float total = arcLength + TailLength;
        float endAngle = TurnDegrees * Mathf.Deg2Rad;
        Vector3 arcEnd = arcCenter + new Vector3(TurnRadius * Mathf.Cos(endAngle), 0f, TurnRadius * Mathf.Sin(endAngle));
        Vector3 endForward = new Vector3(-Mathf.Sin(endAngle), 0f, Mathf.Cos(endAngle));
        for (int s = 0; s <= Steps; s++)
        {
            float d = total * s / Steps;
            Vector3 position;
            Vector3 forward;
            if (d <= arcLength)
            {
                float angle = d / TurnRadius;
                position = arcCenter + new Vector3(TurnRadius * Mathf.Cos(angle), 0f, TurnRadius * Mathf.Sin(angle));
                forward = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            }
            else
            {
                position = arcEnd + endForward * (d - arcLength);
                forward = endForward;
            }
            // 바닥은 부드럽게 더 내려간다 (시작 기울기 0: 곧은 굴의 끝 기울기도 0이라 바닥에 꺾인 선이 없다)
            position.y = start.y - ExtraDrop * Mathf.SmoothStep(0f, 1f, d / total);
            position.x *= mirror;
            forward.x *= mirror;
            centers.Add(position);
            forwards.Add(forward);
        }
    }

    // ---------------------------------------------------------------- 지형이 물을 것

    // 지형 공식이 부르는 질문: 굴 입구 기준 (localX = 오른쪽 +, localZ = 굴 안쪽 +) 자리가 꺾인 굴 바닥 밑이면
    // 그 바닥 높이(굴 입구 바닥 기준, 음수)를 돌려준다. 지형은 이 높이보다 낮게 파야 한다.
    // 왜: 곧은 굴 밑만 파고 그 뒤는 산 높이로 두면, 지형 칸 하나 사이에 바닥에서 산 꼭대기로 솟는 비탈이 생겨
    //   꺾인 굴 안을 가로지른다. 입구에서 보면 굴 안에 흙 경사로가 보인다 (2026-12-13 테스트 지적 "안쪽 돌 경사로가 왜 있는지").
    //   그래서 꺾인 굴 바닥 밑을 굴 모양 그대로 판다.
    public static bool TryGetFloor(float localX, float localZ, float depth, float turn, out float floor)
    {
        floor = 0f;
        if (localZ < depth - 0.5f)
        {
            return false; // 곧은 굴 구간은 각 지형 공식이 이미 판다
        }
        float best = DistanceToCenterLine(localX, localZ, depth, turn, out float bestY);
        if (best > PassageMouthBuilder.InnerHalfWidth + CutMargin)
        {
            return false;
        }
        floor = bestY - 0.15f; // 굴 바닥 면보다 조금 아래 (지형 칸 사이 비스듬한 면이 바닥을 뚫고 올라오지 않게)
        return true;
    }

    /// <summary>
    /// 꺾인 굴 중심선(위에서 본 선)까지의 거리. floorY = 가장 가까운 점의 굴 바닥 높이(굴 입구 기준).
    /// </summary>
    public static float DistanceToCenterLine(float localX, float localZ, float depth, float turn, out float floorY)
    {
        if (cachedCenters.Count == 0 || cachedDepth != depth || cachedTurn != turn)
        {
            cachedCenters.Clear();
            cachedForwards.Clear();
            SampleCenterLine(depth, turn, cachedCenters, cachedForwards);
            cachedDepth = depth;
            cachedTurn = turn;
        }
        float best = float.MaxValue;
        floorY = 0f;
        for (int k = 0; k < cachedCenters.Count - 1; k++)
        {
            Vector3 a = cachedCenters[k];
            Vector3 b = cachedCenters[k + 1];
            Vector2 ab = new Vector2(b.x - a.x, b.z - a.z);
            Vector2 ap = new Vector2(localX - a.x, localZ - a.z);
            float t = Mathf.Clamp01(Vector2.Dot(ap, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            float distance = (ap - ab * t).magnitude;
            if (distance < best)
            {
                best = distance;
                floorY = Mathf.Lerp(a.y, b.y, t);
            }
        }
        return best;
    }

    /// <summary>
    /// 떠나는 굴 안 공간(곧은 굴 + 꺾인 굴, 바위 껍질까지)에 margin을 더한 범위 안인지. 굴 입구 기준 좌표.
    /// 맵 장식(가장자리 발치 돌무더기 등)이 굴 안에 생기지 않게 묻는다 (2026-12-13 테스트: "안쪽 깊숙한 곳에 돌덩이").
    /// </summary>
    public static bool IsInsideTunnelSpace(float localX, float localZ, float depth, float turn, float margin)
    {
        if (localZ > -1f && localZ < depth + 0.5f && Mathf.Abs(localX) < PassageMouthBuilder.InnerHalfWidth + margin)
        {
            return true;
        }
        return DistanceToCenterLine(localX, localZ, depth, turn, out _) < PassageMouthBuilder.InnerHalfWidth * OuterScaleX + margin;
    }

    /// <summary>
    /// 꺾인 굴 바닥을 따라 걷는 길 점들 (굴 입구 기준 x, z). 보호 구역 길 검사(ProtectedZoneCheck)가 굴 끝까지 사람 몸으로 걸어 보게
    /// 맵의 본길 끝에 붙인다. 끝의 어둠 판 1m 앞에서 멈춘다.
    /// </summary>
    public static List<Vector2> RoutePoints(float depth, float turn)
    {
        List<Vector3> centers = new List<Vector3>();
        List<Vector3> forwards = new List<Vector3>();
        SampleCenterLine(depth, turn, centers, forwards);
        List<Vector2> points = new List<Vector2>();
        for (int k = 0; k < centers.Count - 1; k += 2)
        {
            points.Add(new Vector2(centers[k].x, centers[k].z));
        }
        Vector3 end = centers[centers.Count - 1] - forwards[forwards.Count - 1] * 1f;
        points.Add(new Vector2(end.x, end.z));
        return points;
    }

    // 굴 안쪽 벽 바깥으로 이만큼 더 판다. 지형 점 간격이 1m(대각선 1.41m)라 판 곳 경계의 비탈이 그만큼 안쪽까지 기울어 들어온다.
    // 1.6m면 비탈이 안쪽 벽보다 늘 바깥에서 시작해 굴 안에 흙이 보이지 않는다 (위에서 보면 굴 바위 등이 골 속에 드러난다: 사람이 못 가는 산 위).
    private const float CutMargin = 1.6f;
    private static readonly List<Vector3> cachedCenters = new List<Vector3>();
    private static readonly List<Vector3> cachedForwards = new List<Vector3>();
    private static float cachedDepth = -1f;
    private static float cachedTurn;

    // ---------------------------------------------------------------- 메시

    private static Mesh BuildMesh(string name, List<Vector3> centers, List<Vector3> forwards, int seed)
    {
        System.Random random = new System.Random(seed * 13 + 5);
        List<Vector2> inner = PassageMouthBuilder.InnerOutline();
        int count = inner.Count;
        int rings = centers.Count;
        Vector3[,] innerRing = new Vector3[rings, count];
        Vector3[,] outerRing = new Vector3[rings, count];
        for (int k = 0; k < rings; k++)
        {
            Vector3 right = new Vector3(forwards[k].z, 0f, -forwards[k].x); // 앞을 보고 오른쪽
            for (int i = 0; i < count; i++)
            {
                Vector2 p = inner[i];
                innerRing[k, i] = centers[k] + right * p.x + Vector3.up * p.y;
                // 첫 고리는 흔들지 않는다: 곧은 굴의 뒷면(바위 부채꼴) 안쪽에 딱 맞게 숨는다
                float wobble = k == 0 ? 1f : 1f + ((float)random.NextDouble() - 0.5f) * 0.16f;
                float oy = (i == 0 || i == count - 1) ? -OuterFloorDepth : p.y * OuterScaleY * wobble;
                outerRing[k, i] = centers[k] + right * (p.x * OuterScaleX * wobble) + Vector3.up * oy;
            }
        }

        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> outerTriangles = new List<int>();
        List<int> innerTriangles = new List<int>();
        List<int> darkTriangles = new List<int>();

        for (int k = 0; k < rings - 1; k++)
        {
            Vector3 axis0 = centers[k] + Vector3.up * (PassageMouthBuilder.InnerWallHeight * 0.6f);
            for (int i = 0; i < count - 1; i++)
            {
                // 안쪽 벽·천장: 굴 가운데를 본다
                Vector3 ia = innerRing[k, i];
                Vector3 ib = innerRing[k, i + 1];
                Vector3 ic = innerRing[k + 1, i];
                Vector3 id = innerRing[k + 1, i + 1];
                Vector3 innerMid = (ia + ib + ic + id) * 0.25f;
                PassageMouthBuilder.AddQuadFacing(vertices, uvs, innerTriangles, ia, ib, id, ic, axis0 - innerMid);

                // 바깥 껍질: 가운데에서 멀어지는 쪽을 본다
                Vector3 oa = outerRing[k, i];
                Vector3 ob = outerRing[k, i + 1];
                Vector3 oc = outerRing[k + 1, i];
                Vector3 od = outerRing[k + 1, i + 1];
                Vector3 outerMid = (oa + ob + oc + od) * 0.25f;
                PassageMouthBuilder.AddQuadFacing(vertices, uvs, outerTriangles, oa, ob, od, oc, outerMid - (centers[k] + Vector3.up * 0.5f));
            }
            // 굴 바닥 (위를 본다)
            Vector3 fa = innerRing[k, 0] + Vector3.up * 0.01f;
            Vector3 fb = innerRing[k, count - 1] + Vector3.up * 0.01f;
            Vector3 fc = innerRing[k + 1, 0] + Vector3.up * 0.01f;
            Vector3 fd = innerRing[k + 1, count - 1] + Vector3.up * 0.01f;
            PassageMouthBuilder.AddQuadFacing(vertices, uvs, innerTriangles, fa, fb, fd, fc, Vector3.up);
            // 바깥 껍질 바닥 (아래를 본다): 바깥 단면의 두 바닥 점 사이를 닫는다
            PassageMouthBuilder.AddQuadFacing(vertices, uvs, outerTriangles,
                outerRing[k, 0], outerRing[k, count - 1], outerRing[k + 1, count - 1], outerRing[k + 1, 0], Vector3.down);
        }

        // 끝: 안쪽은 바위 면(굴 안을 본다, 주변광이 거의 안 드는 칸), 바깥은 바위 부채꼴(밖을 본다). 둘 다 바닥 조각까지 빠짐없이 닫는다.
        int last = rings - 1;
        Vector3 forwardEnd = forwards[last];
        Vector3 innerCenter = centers[last] + Vector3.up * ((PassageMouthBuilder.InnerWallHeight + PassageMouthBuilder.InnerArchHeight) * 0.5f);
        Vector3 outerCenter = centers[last] + Vector3.up * 0.8f;
        for (int i = 0; i < count; i++)
        {
            int j = (i + 1) % count; // 마지막 점 → 첫 점 (바닥 조각)
            PassageMouthBuilder.AddTriangleFacing(vertices, uvs, darkTriangles, innerCenter, innerRing[last, i], innerRing[last, j], -forwardEnd);
            PassageMouthBuilder.AddTriangleFacing(vertices, uvs, outerTriangles, outerCenter, outerRing[last, i], outerRing[last, j], forwardEnd);
        }
        // 시작: 안쪽 단면과 바깥 단면 사이 띠 (곧은 굴 뒷면 바위 뒤에 숨지만, 닫힌 모양을 지키려고 닫는다. 곧은 굴 쪽을 본다)
        for (int i = 0; i < count; i++)
        {
            int j = (i + 1) % count;
            PassageMouthBuilder.AddQuadFacing(vertices, uvs, outerTriangles,
                innerRing[0, i], innerRing[0, j], outerRing[0, j], outerRing[0, i], -forwards[0]);
        }

        Mesh mesh = new Mesh { name = "PassageBend_" + name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 3;
        mesh.SetTriangles(outerTriangles, 0);
        mesh.SetTriangles(innerTriangles, 1);
        mesh.SetTriangles(darkTriangles, 2);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return EditorAssetUtility.SaveOrLoadMesh(ProceduralMeshLibrary.MeshFolder, mesh);
    }

    // ---------------------------------------------------------------- 나무틀

    // 광산처럼 굴을 받치는 나무틀 (기둥 둘 + 들보). 입구 안쪽 하나, 통로 상자 너머 하나.
    // 기둥은 둥근 천장 안쪽(x ±1.2)에 서고, 들보 아랫면은 대원 머리 여유(CrewBody.MinHeadroom) 위라 머리가 닿지 않는다.
    private static void BuildTimberFrames(Transform root, TestMapMaterials materials, float depth)
    {
        BuildFrame(root, materials, 1.3f, depth);
        BuildFrame(root, materials, depth * 0.85f, depth);
    }

    private static void BuildFrame(Transform root, TestMapMaterials materials, float z, float depth)
    {
        const float postX = 1.2f;
        const float beamRadius = 0.1f;
        float floor = -PassageMouthBuilder.FloorDrop(Mathf.Clamp01(z / depth));
        float beamY = CrewBody.MinHeadroom + beamRadius + 0.02f; // 들보 아랫면 = 머리 여유 위
        Transform frame = new GameObject("TimberFrame").transform;
        frame.SetParent(root, false);
        // 기둥 밑은 굴 바닥 면 아래로 3cm만 넣는다: 바닥 밑은 굴 바위 몸통(충돌체)이라 깊이 박으면 겹침 검사가 "구조물끼리 겹친다"로 센다
        const float sink = 0.03f;
        Mesh post = RegionMeshKit.Cylinder(0.11f, 0.095f, beamY + sink, 8);
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject p = NatureDecorator.CreateMeshObject("FramePost", frame, post, materials.plankDark,
                new Vector3(side * postX, floor - sink, z), Quaternion.Euler(0f, side * 20f, side * -1.5f), Vector3.one, local: true);
            CapsuleCollider capsule = p.AddComponent<CapsuleCollider>(); // 단단한 기둥 (CLAUDE.md 11번: 기둥은 안 뚫림)
            capsule.radius = 0.11f;
            capsule.height = beamY + sink;
            capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);
        }
        // 들보: 두 기둥 머리 위를 가로지르고 양 끝은 둥근 천장 벽에 살짝 박힌다 (벽이 무게를 받친다)
        Mesh beam = RegionMeshKit.Cylinder(beamRadius, beamRadius * 0.92f, postX * 2f + 0.3f, 8);
        NatureDecorator.CreateMeshObject("FrameBeam", frame, beam, materials.plankDark,
            new Vector3(postX + 0.15f, floor + beamY, z), Quaternion.FromToRotation(Vector3.up, Vector3.left), Vector3.one, local: true);
    }

    // ---------------------------------------------------------------- 등불 줄

    // 천장 꼭대기를 따라 밧줄을 잇고, 밧줄 마디에 등불을 단다. 통로 상자 너머(사람이 닿지 않는 곳)부터 시작해 머리에 걸리지 않는다.
    private static void BuildLanternLine(Transform root, TestMapMaterials materials, float depth, List<Vector3> centers)
    {
        float ceiling = PassageMouthBuilder.InnerWallHeight + PassageMouthBuilder.InnerArchHeight - RopeBelowCeiling;
        List<Vector3> rope = new List<Vector3>();
        float startZ = depth * 0.8f;
        rope.Add(new Vector3(0f, ceiling - PassageMouthBuilder.FloorDrop(startZ / depth), startZ));
        for (int k = 2; k < centers.Count - 1; k += 3)
        {
            rope.Add(centers[k] + Vector3.up * ceiling);
        }
        Transform line = new GameObject("LanternLine").transform;
        line.SetParent(root, false);
        for (int i = 0; i < rope.Count - 1; i++)
        {
            Vector3 from = rope[i];
            Vector3 to = rope[i + 1];
            Vector3 direction = to - from;
            Mesh segment = RegionMeshKit.Cylinder(0.018f, 0.018f, direction.magnitude, 5);
            GameObject piece = NatureDecorator.CreateMeshObject("LanternRope", line, segment, materials.rope, from,
                Quaternion.FromToRotation(Vector3.up, direction.normalized), Vector3.one, local: true);
            piece.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        // 밧줄 마디마다 천장에 박은 쇠고리 (밧줄이 허공에 뜬 것이 아니라 천장에 걸려 있다)
        Mesh hook = ProceduralMeshLibrary.GetTorus("Torus_ChainLink", 0.028f, 0.007f, 10, 5);
        for (int i = 0; i < rope.Count; i++)
        {
            NatureDecorator.CreateMeshObject("CeilingHook", line, hook, materials.plankDark, rope[i] + Vector3.up * 0.03f,
                Quaternion.Euler(90f, i * 40f, 0f), Vector3.one * 1.4f, local: true);
        }
        // 등불: 첫 마디와 굴 안 마디마다. 안쪽으로 갈수록 조금씩 밝게 해 눈이 안쪽을 따라간다.
        for (int i = 0; i < rope.Count; i++)
        {
            float intensity = 1.4f + 0.3f * i;
            LanternBuilder.BuildLanternAt(line, materials, rope[i], 0.32f, intensity, 5.5f);
        }
    }

    private static void CreateLight(Transform root, string name, Vector3 localPosition, float intensity, float range)
    {
        GameObject lightObject = new GameObject(name);
        lightObject.transform.SetParent(root, false);
        lightObject.transform.localPosition = localPosition;
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = TestMapMaterials.HexColor("#FFB06A");
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
    }
}
