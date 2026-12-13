// =============================================================================
// RegionMeshKit.cs  (에디터 전용)
// 역할: 동굴·던전·유적 지역 빌더가 같이 쓰는 모양(메시)과 부품 만들기 도구.
//       상자, 원기둥, 원뿔 메시 / 부품 하나 놓기(충돌체·Static 표시 포함) / 횃불 / 빛줄기 / 통·상자 소품.
// 붙이는 곳: 어디에도 붙이지 않는다. CaveRegionBuilder, DungeonRegionBuilder, RuinsRegionBuilder가 불러 쓴다.
//
// UV 규칙: 모든 메시는 "4m에 텍스처 1번" (지형과 같음). 그래서 크기가 다른 벽·기둥에 같은 머티리얼을 써도
//          돌 무늬 크기가 똑같이 보인다. (메시를 Scale로 늘리면 무늬도 늘어나므로, 크기는 메시 자체에 넣는다)
// 같은 크기의 메시는 한 번만 만들어 파일로 저장하고 다시 쓴다 (이름에 크기를 넣는다).
// =============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class RegionMeshKit
{
    private const string MeshFolder = "Assets/_Project/Art/Meshes/Generated/Regions";
    private const string PropMaterialFolder = "Assets/_Project/Art/Materials/Map/RegionProps";
    private const float UvPerMeter = 0.25f; // 4m에 한 번 반복

    // 이번 만들기 동안 이미 만든 메시 (같은 이름을 다시 만들지 않게)
    private static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();

    /// <summary>만들기를 시작할 때 부른다. 지난번 만들기의 메시 기억을 비운다.</summary>
    public static void ResetCache()
    {
        meshCache.Clear();
        OrganicMeshKit.ResetCache();
        PropMeshKit.ResetCache();
    }

    /// <summary>
    /// 실제 메시 면을 광선으로 찾는다 (바닥·벽·천장에 물건을 "붙일" 때). 트리거(통로 상자 등)는 무시한다.
    /// 방금 만든 물체도 맞도록 먼저 위치 정보를 물리 엔진에 반영한다 (에디터에서 만드는 중이라 자동 반영이 안 된다).
    /// </summary>
    public static bool CastToSurface(Vector3 from, Vector3 direction, float maxDistance, out RaycastHit hit)
    {
        Physics.SyncTransforms();
        return Physics.Raycast(from, direction.normalized, out hit, maxDistance, ~0, QueryTriggerInteraction.Ignore);
    }

    /// <summary>
    /// 밑면이 반지름 radius인 물체(석순, 바위)를 비탈에 세울 때 쓸 바닥 높이 = 가운데와 둘레 네 점 중 가장 낮은 바닥.
    /// 가운데 한 점에만 맞추면 비탈 아래쪽 밑동이 허공에 뜬다 (2026-12-13 테스트 지적: 동굴 비탈의 석순).
    /// 높은 쪽은 바닥 속에 묻혀 바닥에서 솟은 것처럼 보인다. 못 찾은 점은 건너뛰고, 하나도 없으면 false.
    /// </summary>
    public static bool LowestFloorUnder(Vector3 center, float radius, out float lowestY)
    {
        lowestY = float.MaxValue;
        for (int k = 0; k < 5; k++)
        {
            Vector3 offset = k == 0 ? Vector3.zero : Quaternion.Euler(0f, k * 90f, 0f) * new Vector3(radius, 0f, 0f);
            if (CastToSurface(center + offset + Vector3.up * 1.0f, Vector3.down, 3f, out RaycastHit hit) && hit.point.y < lowestY)
            {
                lowestY = hit.point.y;
            }
        }
        return lowestY < float.MaxValue;
    }

    /// <summary>
    /// 바닥 높이를 실제 바닥 메시에서 다시 잰다. 대략의 바닥 점에서 위 0.6m부터 아래로 쏜다.
    /// 못 찾으면 받은 점을 그대로 쓴다. (설계도 높이와 실제 메시가 몇 cm 어긋나도 물건이 뜨지 않게)
    /// </summary>
    public static Vector3 SnapToFloor(Vector3 approximateFloor)
    {
        if (CastToSurface(approximateFloor + Vector3.up * 0.6f, Vector3.down, 1.6f, out RaycastHit hit))
        {
            return hit.point;
        }
        return approximateFloor;
    }

    // ------------------------------------------------------------------ 메시

    /// <summary>가운데가 기준점인 상자. size = 가로(x), 높이(y), 깊이(z) 미터.</summary>
    public static Mesh Box(Vector3 size)
    {
        string name = "RBox_" + Key(size.x) + "x" + Key(size.y) + "x" + Key(size.z);
        if (meshCache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }

        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        Vector3 h = size * 0.5f;

        // 면 6개: (바깥 방향, 면 위의 가로축, 세로축). 가로×세로 = 바깥 방향이 되게 골라야 앞면이 바깥을 본다.
        AddFace(vertices, normals, uvs, triangles, Vector3.up, Vector3.right, Vector3.back, h);
        AddFace(vertices, normals, uvs, triangles, Vector3.down, Vector3.right, Vector3.forward, h);
        AddFace(vertices, normals, uvs, triangles, Vector3.forward, Vector3.left, Vector3.up, h);
        AddFace(vertices, normals, uvs, triangles, Vector3.back, Vector3.right, Vector3.up, h);
        AddFace(vertices, normals, uvs, triangles, Vector3.right, Vector3.forward, Vector3.up, h);
        AddFace(vertices, normals, uvs, triangles, Vector3.left, Vector3.back, Vector3.up, h);

        return Finish(name, vertices, normals, uvs, triangles);
    }

    // 상자의 면 하나 (점 4개, 삼각형 2개). UV는 면 위의 실제 미터 좌표 × 0.25.
    private static void AddFace(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t,
        Vector3 normal, Vector3 axisU, Vector3 axisV, Vector3 half)
    {
        float extentU = Mathf.Abs(Vector3.Dot(axisU, half));
        float extentV = Mathf.Abs(Vector3.Dot(axisV, half));
        Vector3 center = Vector3.Scale(normal, half);
        int start = v.Count;
        for (int i = 0; i < 4; i++)
        {
            float su = (i == 0 || i == 3) ? -1f : 1f;
            float sv = (i < 2) ? -1f : 1f;
            v.Add(center + axisU * (su * extentU) + axisV * (sv * extentV));
            n.Add(normal);
            uv.Add(new Vector2(su * extentU, sv * extentV) * UvPerMeter);
        }
        // 점 순서 0(-,-) 1(+,-) 2(+,+) 3(-,+). 유니티는 시계 방향이 앞면이라 0-2-1, 0-3-2.
        t.Add(start); t.Add(start + 2); t.Add(start + 1);
        t.Add(start); t.Add(start + 3); t.Add(start + 2);
    }

    /// <summary>
    /// 원기둥. 바닥 가운데가 기준점 (땅에 세우기 쉽게). 아래·위 반지름을 다르게 하면 원뿔대가 된다 (나무 줄기, 기둥).
    /// topRadius를 0에 가깝게 하면 뾰족한 원뿔 (종유석·석순).
    /// </summary>
    public static Mesh Cylinder(float bottomRadius, float topRadius, float height, int sides)
    {
        string name = "RCyl_" + Key(bottomRadius) + "_" + Key(topRadius) + "_" + Key(height) + "_" + sides;
        if (meshCache.TryGetValue(name, out Mesh cached))
        {
            return cached;
        }

        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        float perimeter = Mathf.PI * (bottomRadius + topRadius);
        // 옆면이 기울어진 정도 (원뿔이면 노멀이 위를 조금 본다)
        float slope = (bottomRadius - topRadius) / Mathf.Max(0.001f, height);

        // 옆면: 둘레를 따라 점을 두 줄(아래, 위). 마지막 점은 첫 점과 같은 자리지만 UV가 달라서 따로 둔다.
        for (int i = 0; i <= sides; i++)
        {
            float a = i / (float)sides * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 normal = (dir + Vector3.up * slope).normalized;
            float u = i / (float)sides * perimeter * UvPerMeter;
            vertices.Add(dir * bottomRadius); normals.Add(normal); uvs.Add(new Vector2(u, 0f));
            vertices.Add(dir * topRadius + Vector3.up * height); normals.Add(normal); uvs.Add(new Vector2(u, height * UvPerMeter));
        }
        for (int i = 0; i < sides; i++)
        {
            int b0 = i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
            triangles.Add(b0); triangles.Add(t0); triangles.Add(t1);
            triangles.Add(b0); triangles.Add(t1); triangles.Add(b1);
        }

        // 위 뚜껑 (원뿔 끝이 아주 가늘면 생략)
        if (topRadius > 0.02f)
        {
            AddCap(vertices, normals, uvs, triangles, topRadius, height, true, sides);
        }
        AddCap(vertices, normals, uvs, triangles, bottomRadius, 0f, false, sides);
        return Finish(name, vertices, normals, uvs, triangles);
    }

    private static void AddCap(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t,
        float radius, float y, bool facingUp, int sides)
    {
        Vector3 normal = facingUp ? Vector3.up : Vector3.down;
        int center = v.Count;
        v.Add(new Vector3(0f, y, 0f)); n.Add(normal); uv.Add(Vector2.zero);
        for (int i = 0; i <= sides; i++)
        {
            float a = i / (float)sides * Mathf.PI * 2f;
            Vector3 p = new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
            v.Add(p); n.Add(normal); uv.Add(new Vector2(p.x, p.z) * UvPerMeter);
        }
        for (int i = 0; i < sides; i++)
        {
            int a = center + 1 + i, b = center + 2 + i;
            if (facingUp)
            {
                t.Add(center); t.Add(b); t.Add(a);
            }
            else
            {
                t.Add(center); t.Add(a); t.Add(b);
            }
        }
    }

    // 메시 마무리: 탄젠트(노멀맵에 필요), 범위 계산, 파일로 저장.
    private static Mesh Finish(string name, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles)
    {
        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        mesh = EditorAssetUtility.SaveOrLoadMesh(MeshFolder, mesh);
        meshCache[name] = mesh;
        return mesh;
    }

    /// <summary>코드로 직접 만든 큰 메시(동굴 굴, 땅)를 저장한다. 이름이 같으면 내용만 바꾼다.</summary>
    public static Mesh SaveMesh(Mesh mesh)
    {
        return EditorAssetUtility.SaveOrLoadMesh(MeshFolder, mesh);
    }

    // 크기를 이름에 넣을 때 소수점 둘째 자리까지 (0.5 → "0.5", 1.25 → "1.25")
    private static string Key(float value)
    {
        return (Mathf.Round(value * 100f) / 100f).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    // ------------------------------------------------------------------ 부품 놓기

    public enum ColliderKind { None, Box, Mesh }

    /// <summary>
    /// 부품 하나를 놓는다 (월드 좌표). 움직이지 않는 지형·건물이라 Static으로 표시해서
    /// 유니티가 같은 머티리얼끼리 묶어 그린다 (Static Batching, 그리기 호출이 줄어든다).
    /// castShadows: 작은 부품은 끈다 (그림자 계산 비용).
    /// </summary>
    public static GameObject Place(string name, Transform parent, Mesh mesh, Material material,
        Vector3 position, Quaternion rotation, ColliderKind collider, bool castShadows = true)
    {
        GameObject go = NatureDecorator.CreateMeshObject(name, parent, mesh, material, position, rotation, Vector3.one);
        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        if (collider == ColliderKind.Box)
        {
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center;
            box.size = mesh.bounds.size;
        }
        else if (collider == ColliderKind.Mesh)
        {
            // 오목한 모양(동굴 굴)은 볼록 충돌체로 감쌀 수 없어서 메시 그대로 쓴다. 움직이지 않으면 비용은 괜찮다.
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        return go;
    }

    /// <summary>
    /// 두 모서리(월드 좌표의 가장 작은 점, 가장 큰 점) 사이를 꽉 채우는 상자. 벽·바닥·천장·계단 한 칸에 쓴다.
    /// 방 설계도를 "x는 여기부터 저기까지, 높이는 여기부터 저기까지"로 적을 수 있어서 읽기 쉽다.
    /// </summary>
    public static GameObject Block(string name, Transform parent, Vector3 min, Vector3 max, Material material,
        ColliderKind collider = ColliderKind.Box, bool castShadows = true)
    {
        Vector3 size = max - min;
        return Place(name, parent, Box(size), material, (min + max) * 0.5f, Quaternion.identity, collider, castShadows);
    }

    /// <summary>보이지 않는 벽. 지역 밖으로 나가지 않게 (카메라 벽 검사에서는 빠지게 Ignore Raycast 레이어).</summary>
    public static void InvisibleWall(Transform parent, Vector3 center, Vector3 size, float yaw = 0f)
    {
        GameObject wall = new GameObject("InvisibleWall");
        wall.transform.SetParent(parent, false);
        wall.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
        wall.layer = 2; // Ignore Raycast
        wall.AddComponent<BoxCollider>().size = size;
    }

    // ------------------------------------------------------------------ 빛

    /// <summary>
    /// 벽 횃불: 벽에 박힌 쇠 받침 + 비스듬한 나무 자루 + 불꽃(스스로 빛남) + 점 조명.
    /// wallPoint = 벽 표면 위의 점(높이 포함), outward = 벽에서 방 안쪽 방향.
    /// 조명은 그림자를 만들지 않는다 (점 조명 그림자는 비싸다). 깜빡임 없음 (눈 피로 규칙).
    /// </summary>
    public static Light Torch(Transform parent, Vector3 wallPoint, Vector3 outward, Material wood, Material iron, Material flameMaterial)
    {
        Transform torch = new GameObject("WallTorch").transform;
        torch.SetParent(parent, false);
        torch.SetPositionAndRotation(wallPoint, Quaternion.LookRotation(outward, Vector3.up));
        // 받침: 벽에 반쯤 묻힌 쇠 판
        Place("Bracket", torch, Box(new Vector3(0.18f, 0.28f, 0.08f)), iron, torch.TransformPoint(new Vector3(0f, 0f, 0.02f)), torch.rotation, ColliderKind.None, false);
        // 자루: 받침에서 방 쪽으로 35도 기울어 나온다 (손잡이가 받침 고리에 끼워진 모양)
        Quaternion tilt = torch.rotation * Quaternion.Euler(35f, 0f, 0f);
        Place("Handle", torch, Cylinder(0.035f, 0.05f, 0.5f, 8), wood, torch.TransformPoint(new Vector3(0f, -0.12f, 0.04f)), tilt, ColliderKind.None, false);
        Vector3 flameCenter = torch.TransformPoint(new Vector3(0f, 0.3f, 0.33f));
        GameObject flame = Place("Flame", torch, Cylinder(0.07f, 0.005f, 0.24f, 8), flameMaterial, flameCenter - Vector3.up * 0.06f, Quaternion.identity, ColliderKind.None, false);
        GameObjectUtility.SetStaticEditorFlags(flame, 0); // 불꽃은 빛나는 머티리얼이라 묶지 않아도 된다

        GameObject lightObject = new GameObject("TorchLight");
        lightObject.transform.SetParent(torch, false);
        lightObject.transform.position = flameCenter + outward * 0.15f;
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = TestMapMaterials.HexColor("#FFA864");
        light.intensity = 3.2f;
        light.range = 9f;
        light.shadows = LightShadows.None;
        return light;
    }

    /// <summary>
    /// 천장 틈으로 들어오는 빛: 위에서 아래로 비추는 스포트 조명 하나.
    /// 예전에는 반투명 원뿔(빛줄기)도 그렸지만, 아래에서 올려다보면 판 모양이 보여서 뺐다 (CLAUDE.md 1번: 어느 시점에서 봐도).
    /// 빛이 들어온다는 느낌은 바닥에 떨어진 밝은 원과 구멍 위 하늘로 충분하다. 그림자 없음.
    /// </summary>
    public static void LightShaft(Transform parent, Vector3 floorPoint, float height, float floorRadius)
    {
        Transform shaft = new GameObject("LightShaft").transform;
        shaft.SetParent(parent, false);
        shaft.position = floorPoint;

        GameObject lightObject = new GameObject("ShaftLight");
        lightObject.transform.SetParent(shaft, false);
        lightObject.transform.SetPositionAndRotation(floorPoint + Vector3.up * (height - 0.3f), Quaternion.Euler(90f, 0f, 0f));
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Spot;
        light.color = TestMapMaterials.HexColor("#FFC8A0");
        light.intensity = 9f;
        light.range = height + 3f;
        light.spotAngle = Mathf.Atan2(floorRadius * 1.6f, height) * Mathf.Rad2Deg * 2f;
        light.innerSpotAngle = light.spotAngle * 0.4f; // 가장자리가 부드럽게 퍼지게
        light.shadows = LightShadows.None;
    }

    /// <summary>스스로 빛나는 머티리얼 (횃불 불꽃, 빛 버섯). 번쩍이지 않게 세기는 낮게.</summary>
    public static Material GlowMaterial(string name, string hex, float emission)
    {
        string path = PropMaterialFolder + "/" + name + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            return existing;
        }
        Color color = TestMapMaterials.HexColor(hex);
        Material material = EditorAssetUtility.CreateOrLoadLitMaterial(PropMaterialFolder, name, color, 0.2f, null);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", color * emission);
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>철(쇠 받침, 창살, 통 테두리): 어두운 회색, 약간의 금속 광택.</summary>
    public static Material IronMaterial()
    {
        Material material = EditorAssetUtility.CreateOrLoadLitMaterial(PropMaterialFolder, "M_Region_Iron", TestMapMaterials.HexColor("#3A3634"), 0.45f, null);
        material.SetFloat("_Metallic", 0.7f);
        EditorUtility.SetDirty(material);
        return material;
    }

    // ------------------------------------------------------------------ 소품

    /// <summary>
    /// 오크통 하나. floorPoint = 대략의 바닥 점 (실제 바닥 메시에 광선으로 다시 붙인다).
    /// pose: 0 = 세움, 1 = 살짝 기울어 벽·이웃에 기댐, 2 = 옆으로 눕힘 (괴임돌 두 개). yaw = 도는 방향(도).
    /// 볼록한 통 몸통 + 쇠테 세 줄 + 들어간 뚜껑 (PropMeshKit). 밑에는 어두운 때 자국을 깔아 바닥에 닿아 보이게.
    /// </summary>
    public static void Barrel(Transform parent, Vector3 floorPoint, float radius, Material wood, Material iron, int pose = 0, float yaw = 0f)
    {
        Vector3 floor = SnapToFloor(floorPoint);
        Transform group = PropPhysicsSettle.CreateGroup("Barrel", parent, floor, Quaternion.identity);
        Mesh body = PropMeshKit.Barrel(radius);
        Mesh hoops = PropMeshKit.BarrelHoops(radius);
        Vector3 position;
        Quaternion rotation;
        if (pose == 2)
        {
            // 눕힌 통: 축이 수평, 가장 굵은 배가 바닥에 닿는다. 기준점(바닥 가운데)을 통 길이 절반만큼 뒤로.
            rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f);
            position = floor + Vector3.up * (radius - 0.01f) - (rotation * Vector3.up) * (PropMeshKit.BarrelHeight * 0.5f);
            // 괴임돌: 굴러가지 않게 양옆에 받친 작은 돌
            Mesh chock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);
            Vector3 side = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject stone = Place("BarrelChock", group, chock, wood, floor + side * (s * radius * 0.6f) + Vector3.up * 0.03f,
                    Quaternion.Euler(0f, yaw + s * 40f, 0f), ColliderKind.None, false);
                stone.transform.localScale = new Vector3(0.12f, 0.08f, 0.14f);
                stone.GetComponent<MeshRenderer>().sharedMaterial = ContactGrimeMaterial();
            }
        }
        else
        {
            float lean = pose == 1 ? 4f : 0f;
            rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(lean, 0f, 0f);
            // 기울이면 한쪽 바닥 모서리가 들리므로 그만큼 내려 묻는다
            float lift = Mathf.Sin(lean * Mathf.Deg2Rad) * radius;
            position = floor - Vector3.up * (0.01f + lift);
        }
        // 통·쇠테·괴임돌·때 자국을 한 묶음에 넣는다: 맵을 다 만든 뒤 물리로 떨어뜨려 바닥·벽·이웃 통에 기대어 멈추게 한다
        // (PropPhysicsSettle). 손으로 정한 높이가 조금 어긋나도, 이웃 통과 겹쳐 놓여도 내려앉으며 바로잡힌다.
        Place("Barrel", group, body, wood, position, rotation, ColliderKind.Box);
        Place("BarrelHoops", group, hoops, iron, position, rotation, ColliderKind.None, false);
        ContactGrime(group, floor, pose == 2 ? radius * 1.5f : radius * 1.25f, yaw);
    }

    /// <summary>
    /// 나무 상자 (널빤지·모서리 각목·윗면 가로대, PropMeshKit). floorPoint = 대략의 바닥 점 (광선으로 다시 붙인다).
    /// stackedOn이 0보다 크면 그 높이의 상자 위에 얹는다 (바닥 대신 아래 상자 윗면에 붙인다).
    /// </summary>
    public static void Crate(Transform parent, Vector3 floorPoint, float size, float yaw, Material wood, bool stacked = false)
    {
        // 얹은 상자는 아래 상자 윗면에 광선이 닿는다 (아래 상자에 상자 충돌체가 있다)
        Vector3 floor = stacked ? floorPoint : SnapToFloor(floorPoint);
        if (stacked && CastToSurface(floorPoint + Vector3.up * 0.4f, Vector3.down, 1.2f, out RaycastHit top))
        {
            floor = top.point;
        }
        // 한 묶음으로 만들어 맵을 다 만든 뒤 물리로 내려앉힌다 (PropPhysicsSettle): 얹은 상자는 아래 상자 위에 실제로 얹힌다
        Transform group = PropPhysicsSettle.CreateGroup("Crate", parent, floor, Quaternion.identity);
        Place("Crate", group, PropMeshKit.Crate(size), wood, floor - Vector3.up * 0.01f, Quaternion.Euler(0f, yaw, 0f), ColliderKind.Box);
        if (!stacked)
        {
            ContactGrime(group, floor, size * 0.85f, yaw);
        }
    }

    /// <summary>
    /// 물건이 바닥에 닿는 곳의 어두운 때·그늘 자국. 점 조명은 그림자를 만들지 않아서(성능), 이게 없으면 물건이 떠 보인다.
    /// </summary>
    public static void ContactGrime(Transform parent, Vector3 floor, float radius, float yaw)
    {
        GameObject grime = Place("ContactGrime", parent, OrganicMeshKit.FlatBlob(Mathf.Abs(Mathf.RoundToInt(yaw)) % 4), ContactGrimeMaterial(),
            floor + Vector3.up * 0.006f, Quaternion.Euler(0f, yaw, 0f), ColliderKind.None, false);
        grime.transform.localScale = new Vector3(radius, 1f, radius);
    }

    private static Material ContactGrimeMaterial()
    {
        Material material = EditorAssetUtility.CreateOrLoadLitMaterial(PropMaterialFolder, "M_Region_ContactGrime",
            TestMapMaterials.HexColor("#2E2924"), 0.15f, null);
        return material;
    }
}
