// =============================================================================
// StoryPropBuilder.cs  (에디터 전용)
// 역할: 원정 맵 곳곳에 "앞서 온 탐험가의 흔적"을 놓는다. 이야기는 글 화면이 아니라 이런 발견으로 알게 한다.
//   - 탐험가 자리: 펼친 일지(E로 읽기, ExplorerJournal) + 떨어진 금 간 가면 + 짐(배낭·침낭)
//   - 얼굴 없는 탐험가: 협곡을 너무 오래 바라본 사람. 모래처럼 굳은 채 앉아 있고, 얼굴이 매끈하게 지워져 있다.
//     벗어 둔 가면이 무릎 곁에 떨어져 있다 ("가면을 벗으면 이렇게 된다"를 글 없이 보여 준다)
//   - 가면의 금: 깊이 들어갈수록 떨어진 가면에 금과 깨진 귀퉁이가 늘어난다
//   - 화면: 기록을 펼쳐 보여 주는 종이 (JournalNoteView)
// 붙이는 곳: 어디에도 붙이지 않는다. ExpeditionMapBuilder가 몬스터까지 놓은 뒤, 겹침 검사 전에 부른다.
//
// 자리 고르기 (CLAUDE.md 11번): 기준점 둘레를 돌며 광선으로 실제 땅을 찾고,
//   평평한지(20도 아래), 머리 위가 비었는지, 단단한 물체와 겹치지 않는지, 길·통로·기믹·함정에서 떨어졌는지 본다.
//   벽이 가까우면 등을 벽에 붙여 앉힌다 (사람이 실제로 쉬던 자리처럼). 맞는 자리가 없으면 Console에 알리고 건너뛴다.
// 성능: 일지 하나에 그림 조각 20여 개. 작은 조각(글줄, 리본, 문진)은 그림자를 끈다. 메시는 같은 것을 함께 쓴다.
// =============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class StoryPropBuilder
{
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Map/Props";

    // 탐험가 자리 하나의 설계
    public struct StorySpot
    {
        public string journalId;     // 번역표 journal.<id>.title/body
        public Vector3 anchor;       // 이 둘레에서 자리를 찾는다 (월드)
        public float searchRadius;   // 찾는 반지름 (m)
        public bool outdoorCanyon;   // true면 협곡 길(TestMapLayout)에서 떨어진 곳만
        public bool hasLookTarget;   // true면 lookTarget 쪽을 바라보게 앉힌다 (협곡 쪽)
        public Vector3 lookTarget;
        public bool withFigure;      // 얼굴 없는 탐험가를 앉힐지
        public int crackLevel;       // 떨어진 가면의 금 (0 = 금 하나, 3 = 귀퉁이가 깨지고 금이 많다)
        public bool withMural;       // 자리 뒤(벽 쪽)에 태양의 가면 벽화 판을 세울지
    }

    private static Material paper, leather, ink, ribbon, maskBone, figureStone, canvas, scarfCloth, stain, pebble, muralStone, muralRelief, goldInlay;

    /// <summary>
    /// 탐험가 자리들과 읽기 화면을 만든다. 만든 기록 번호 목록을 돌려준다.
    /// keyPoints: 자리를 피해야 할 점들 (통로, 사다리, 목표 지점, 기믹, 함정, 환각 자리). 비워 두면 씬에서 찾는다.
    /// </summary>
    public static void Build(Transform world, Transform hud, GameObject player, IList<StorySpot> spots)
    {
        LoadMaterials();
        Physics.SyncTransforms();
        List<Vector3> avoid = CollectKeyPoints(world);

        List<string> ids = new List<string>();
        List<ExplorerJournal> journals = new List<ExplorerJournal>();
        Transform group = new GameObject("StoryProps").transform;
        group.SetParent(world, false);
        for (int i = 0; i < spots.Count; i++)
        {
            StorySpot spot = spots[i];
            if (!TryFindSpot(spot, avoid, out Vector3 ground, out Quaternion facing))
            {
                Debug.LogWarning("[이야기 소품] '" + spot.journalId + "' 자리를 찾지 못해 건너뜁니다. 기준점: " + spot.anchor);
                continue;
            }
            journals.Add(BuildSpot(group, spot, ground, facing));
            ids.Add(spot.journalId);
            avoid.Add(ground); // 다음 자리가 바로 옆에 붙지 않게
        }

        JournalNoteView view = BuildNoteView(hud, ids.ToArray());
        foreach (ExplorerJournal journal in journals)
        {
            EditorAssetUtility.SetReference(journal, "noteView", view);
        }

        // 상호작용 후보를 다시 모은다 (앞의 만들기 도구들이 먼저 모아서 일지가 빠져 있다)
        PlayerInteractor interactor = player.GetComponent<PlayerInteractor>();
        if (interactor != null)
        {
            Interactable[] all = Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            EditorAssetUtility.SetReferenceArray(interactor, "candidates", all);
        }
        Debug.Log("[이야기 소품] 탐험가 기록 " + journals.Count + "/" + spots.Count + "곳을 놓았습니다.");
    }

    // ---------------------------------------------------------------- 자리 찾기

    private static List<Vector3> CollectKeyPoints(Transform world)
    {
        List<Vector3> points = new List<Vector3>();
        foreach (RegionPassage p in Object.FindObjectsByType<RegionPassage>(FindObjectsInactive.Include, FindObjectsSortMode.None)) points.Add(p.transform.position);
        foreach (LadderZone p in Object.FindObjectsByType<LadderZone>(FindObjectsInactive.Include, FindObjectsSortMode.None)) points.Add(p.transform.position);
        foreach (RunWaypoint p in Object.FindObjectsByType<RunWaypoint>(FindObjectsInactive.Include, FindObjectsSortMode.None)) points.Add(p.transform.position);
        foreach (Interactable p in Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None)) points.Add(p.transform.position);
        foreach (Trap p in Object.FindObjectsByType<Trap>(FindObjectsInactive.Include, FindObjectsSortMode.None)) points.Add(p.transform.position);
        // 환각 가짜가 나타나는 자리(빈 표시 오브젝트)도 피한다. 이름으로 찾는다 (만들기 도구들이 Spot으로 끝나게 짓는다)
        foreach (Transform t in world.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.EndsWith("Spot") || t.name.Contains("FakeTrap") || t.name.Contains("FakeTreasure"))
            {
                points.Add(t.position);
            }
        }
        return points;
    }

    private const float KeepAwayFromKeyPoints = 2.6f; // 기믹·통로·함정에서 이만큼 떨어진다 (보호 구역 + 여유)
    private const float MinPathGap = 3.2f;            // 협곡 흙길 가운데에서 이만큼 떨어진다 (길 폭 절반 1.3 + 여유)

    // 기준점 둘레를 0.7m 간격 고리로 돌며 첫 번째로 맞는 자리를 찾는다 (가까운 곳부터)
    private static bool TryFindSpot(StorySpot spot, List<Vector3> avoid, out Vector3 ground, out Quaternion facing)
    {
        for (float radius = 0f; radius <= spot.searchRadius; radius += 0.7f)
        {
            int steps = radius < 0.1f ? 1 : Mathf.Max(8, Mathf.CeilToInt(radius * 6f));
            for (int s = 0; s < steps; s++)
            {
                float angle = s * Mathf.PI * 2f / steps + radius; // 고리마다 시작 각도를 돌려 한쪽으로 치우치지 않게
                Vector3 probe = spot.anchor + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (IsGoodSpot(spot, probe, avoid, out ground, out facing))
                {
                    return true;
                }
            }
        }
        ground = Vector3.zero;
        facing = Quaternion.identity;
        return false;
    }

    private static readonly Collider[] overlapBuffer = new Collider[16];

    private static bool IsGoodSpot(StorySpot spot, Vector3 probe, List<Vector3> avoid, out Vector3 ground, out Quaternion facing)
    {
        ground = Vector3.zero;
        facing = Quaternion.identity;
        // 1) 실제 땅: 기준점 높이 + 1.6m에서 아래로 (실내는 천장 아래에서 시작해야 위층·천장을 맞히지 않는다)
        Vector3 origin = probe + Vector3.up * (spot.outdoorCanyon ? 12f : 1.6f);
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, spot.outdoorCanyon ? 30f : 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return false;
        }
        if (hit.normal.y < 0.94f || Mathf.Abs(hit.point.y - spot.anchor.y) > (spot.outdoorCanyon ? 6f : 1.2f))
        {
            return false; // 20도보다 가파르거나 다른 층
        }
        ground = hit.point;
        // 2) 협곡: 흙길·캠프 한가운데·협곡 안은 안 된다
        if (spot.outdoorCanyon)
        {
            if (TestMapLayout.DistanceFromPath(ground.x, ground.z) < MinPathGap || ground.y < -1f)
            {
                return false;
            }
        }
        // 3) 기믹·통로·함정·환각 자리에서 떨어지기
        for (int i = 0; i < avoid.Count; i++)
        {
            Vector3 d = avoid[i] - ground;
            d.y = 0f;
            if (d.sqrMagnitude < KeepAwayFromKeyPoints * KeepAwayFromKeyPoints && Mathf.Abs(avoid[i].y - ground.y) < 3f)
            {
                return false;
            }
        }
        // 4) 머리 위 2.4m가 비었는지 (낮은 천장·나뭇가지 밑에 앉히지 않는다)
        if (Physics.Raycast(ground + Vector3.up * 0.1f, Vector3.up, 2.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return false;
        }
        // 5) 바라볼 방향: 협곡 쪽, 아니면 가까운 벽을 등지게
        Vector3 forward;
        if (spot.hasLookTarget)
        {
            forward = spot.lookTarget - ground;
        }
        else
        {
            forward = AwayFromNearestWall(ground);
        }
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f)
        {
            forward = Vector3.forward;
        }
        facing = Quaternion.LookRotation(forward.normalized, Vector3.up);
        // 6) 자리 전체(폭 2m, 깊이 1.8m, 높이 1.6m)에 단단한 물체가 없는지. 땅·굴 벽(오목한 메시)은 바탕이라 뺀다
        Vector3 center = ground + facing * new Vector3(0f, 0.85f, 0.15f);
        int count = Physics.OverlapBoxNonAlloc(center, new Vector3(1.0f, 0.75f, 0.9f), overlapBuffer, facing, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (OverlapCheck.IsCheckedSolid(overlapBuffer[i]))
            {
                return false;
            }
        }
        // 7) 바닥이 자리 네 귀퉁이에서도 이어지는지 (낭떠러지 끝에 걸치지 않게)
        for (int corner = 0; corner < 4; corner++)
        {
            Vector3 offset = facing * new Vector3(corner % 2 == 0 ? -0.9f : 0.9f, 0f, corner < 2 ? -0.6f : 0.9f);
            if (!Physics.Raycast(ground + offset + Vector3.up * 0.8f, Vector3.down, out RaycastHit cornerHit, 1.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || Mathf.Abs(cornerHit.point.y - ground.y) > 0.25f)
            {
                return false;
            }
        }
        return true;
    }

    // 여덟 방향으로 2m 광선을 쏴 가장 가까운 벽의 반대쪽을 돌려준다. 벽이 없으면 앞(+z)
    private static Vector3 AwayFromNearestWall(Vector3 ground)
    {
        Vector3 best = Vector3.forward;
        float nearest = float.MaxValue;
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI * 0.25f;
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            if (Physics.Raycast(ground + Vector3.up * 0.8f, direction, out RaycastHit hit, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.distance < nearest)
            {
                nearest = hit.distance;
                best = -direction;
            }
        }
        return best;
    }

    // ---------------------------------------------------------------- 자리 하나 만들기

    // 자리 좌표계: 원점 = 고른 땅, +z = 바라보는 쪽(협곡 쪽 / 벽 반대쪽). 일지는 오른쪽 앞, 가면은 왼쪽, 짐은 왼쪽 뒤.
    private static readonly Vector3 BookLocal = new Vector3(0.62f, 0f, 0.32f);

    private static ExplorerJournal BuildSpot(Transform parent, StorySpot spot, Vector3 ground, Quaternion facing)
    {
        // 맨 위 오브젝트는 일지 자리에 둔다: 상호작용 거리(1.6m)를 일지에서 재기 위해서다
        Vector3 bookWorld = GroundAt(ground + facing * BookLocal, ground.y);
        GameObject root = new GameObject("ExplorerSpot_" + spot.journalId);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(bookWorld, facing * Quaternion.Euler(0f, -18f, 0f));

        Transform page = BuildOpenBook(root.transform, bookWorld, spot.journalId.GetHashCode());
        BuildLoosePages(root.transform, ground, facing);

        int maskSeed = Mathf.Abs(spot.journalId.GetHashCode()) % 1000;
        if (spot.withFigure)
        {
            BuildFacelessFigure(root.transform, ground, facing);
            // 벗어 둔 가면: 앉은 사람의 왼쪽 무릎 곁에, 앞면이 위로 (빈 눈이 하늘을 본다)
            BuildDroppedMask(root.transform, GroundAt(ground + facing * new Vector3(-0.48f, 0f, 0.5f), ground.y),
                facing * Quaternion.Euler(-78f, 25f, 0f), spot.crackLevel, maskSeed);
        }
        else
        {
            // 주인 없는 짐: 배낭을 눕혀 두고, 그 곁에 가면이 엎어져 있다 (주인은 어디로 갔을까)
            BuildPack(root.transform, ground, facing);
            BuildDroppedMask(root.transform, GroundAt(ground + facing * new Vector3(-0.2f, 0f, 0.55f), ground.y),
                facing * Quaternion.Euler(-80f, -40f, 0f), spot.crackLevel, maskSeed);
        }

        if (spot.withMural)
        {
            BuildMural(root.transform, ground, facing);
        }

        ExplorerJournal journal = root.AddComponent<ExplorerJournal>();
        SerializedObject serialized = new SerializedObject(journal);
        serialized.FindProperty("journalId").stringValue = spot.journalId;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorAssetUtility.SetReference(journal, "pageSpot", page);
        return journal;
    }

    // 펼친 일지: 가죽 표지 + 양쪽 종이 묶음(가운데로 살짝 기운다) + 손글씨 줄 + 리본 + 문진 돌
    private static Transform BuildOpenBook(Transform root, Vector3 bookWorld, int seed)
    {
        Transform book = new GameObject("OpenJournal").transform;
        book.SetParent(root, false);
        book.SetPositionAndRotation(bookWorld, root.rotation);

        Mesh cover = ProceduralMeshLibrary.GetRoundedBox("RBox_JournalCover", new Vector3(0.36f, 0.018f, 0.25f), 0.006f, 2);
        Mesh pages = ProceduralMeshLibrary.GetRoundedBox("RBox_JournalPages", new Vector3(0.165f, 0.022f, 0.23f), 0.006f, 2);
        Mesh line = ProceduralMeshLibrary.GetRoundedBox("RBox_JournalInk", new Vector3(0.12f, 0.0016f, 0.0045f), 0.0007f, 1);
        Part(book, "Cover", cover, leather, new Vector3(0f, 0.009f, 0f), Quaternion.identity, true);
        for (int side = -1; side <= 1; side += 2)
        {
            Transform half = new GameObject(side < 0 ? "LeftPages" : "RightPages").transform;
            half.SetParent(book, false);
            half.localPosition = new Vector3(side * 0.086f, 0.028f, 0f);
            half.localRotation = Quaternion.Euler(0f, 0f, side * -4f); // 등(가운데)이 낮고 바깥이 조금 들린다
            Part(half, "Paper", pages, paper, Vector3.zero, Quaternion.identity, true);
            // 손글씨 줄: 길이를 조금씩 달리해 글처럼 보이게
            for (int k = 0; k < 7; k++)
            {
                float length = 0.65f + 0.35f * Mathf.PerlinNoise(seed * 0.01f + k * 0.7f, side);
                Part(half, "InkLine", line, ink, new Vector3(0f, 0.0115f, 0.085f - k * 0.026f),
                    Quaternion.Euler(0f, (k % 3 - 1) * 1.2f, 0f), false, new Vector3(length, 1f, 1f));
            }
        }
        Mesh ribbonMesh = ProceduralMeshLibrary.GetRoundedBox("RBox_JournalRibbon", new Vector3(0.012f, 0.002f, 0.13f), 0.0008f, 1);
        Part(book, "Ribbon", ribbonMesh, ribbon, new Vector3(0.01f, 0.041f, -0.17f), Quaternion.Euler(-24f, 6f, 0f), false);
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_JournalWeight", 1, 0.18f, 41);
        Part(book, "Paperweight", stone, pebble, new Vector3(0.13f, 0.052f, -0.07f), Quaternion.identity, false, new Vector3(0.045f, 0.03f, 0.04f));
        // 손이 닿는 곳: 오른쪽 종이 위
        Transform spotPoint = new GameObject("PageSpot").transform;
        spotPoint.SetParent(book, false);
        spotPoint.localPosition = new Vector3(0.08f, 0.05f, 0f);
        return spotPoint;
    }

    // 바람에 흩어진 낱장 두 장 (한 장은 일지 곁, 한 장은 조금 떨어져 돌에 눌려 있다)
    private static void BuildLoosePages(Transform root, Vector3 ground, Quaternion facing)
    {
        Mesh sheet = ProceduralMeshLibrary.GetRoundedBox("RBox_LoosePage", new Vector3(0.15f, 0.003f, 0.2f), 0.001f, 1);
        Vector3[] spots = { new Vector3(0.95f, 0f, 0.1f), new Vector3(0.35f, 0f, 0.85f) };
        float[] yaws = { 37f, -21f };
        for (int i = 0; i < spots.Length; i++)
        {
            Vector3 at = GroundAt(ground + facing * spots[i], ground.y) + Vector3.up * 0.0025f;
            GameObject page = NatureDecorator.CreateMeshObject("LoosePage", root, sheet, paper, at, facing * Quaternion.Euler(0f, yaws[i], 0f), Vector3.one);
            page.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    // 주인 없는 배낭: 옆으로 눕힌 배낭 + 묶인 침낭
    private static void BuildPack(Transform root, Vector3 ground, Quaternion facing)
    {
        Mesh packMesh = ProceduralMeshLibrary.GetRoundedBox("RBox_LostPack", new Vector3(0.42f, 0.3f, 0.55f), 0.07f, 3);
        Vector3 packAt = GroundAt(ground + facing * new Vector3(-0.75f, 0f, -0.05f), ground.y) + Vector3.up * 0.15f;
        GameObject pack = NatureDecorator.CreateMeshObject("LostPack", root, packMesh, canvas, packAt, facing * Quaternion.Euler(0f, 64f, 0f), Vector3.one);
        AddPackDetails(pack.transform, new Vector3(0.42f, 0.3f, 0.55f));
        BoxCollider box = pack.AddComponent<BoxCollider>(); // 무릎보다 높아 걸어서 뚫지 않게
        box.size = new Vector3(0.42f, 0.3f, 0.55f);
        Mesh roll = NatureMeshLibrary.GetTaperedCylinder("Taper_LostBedroll", 0.09f, 0.09f, 0.5f, 14);
        Vector3 rollAt = packAt + facing * Quaternion.Euler(0f, 64f, 0f) * new Vector3(-0.27f, -0.06f, -0.25f);
        GameObject bedroll = NatureDecorator.CreateMeshObject("LostBedroll", root, roll, scarfCloth, rollAt, facing * Quaternion.Euler(0f, 64f, 90f), Vector3.one);
        SitOnGround(bedroll, ground.y);
        SitOnGround(pack, ground.y);
    }

    // 배낭이 상자로 보이지 않게: 덮개(앞으로 접힌 천), 가죽 끈 두 줄, 쇠 버클 (CLAUDE.md 11번: 소품은 단순 도형 금지)
    // size = 배낭 크기 (x 폭, y 높이, z 두께). 배낭의 +z 면이 앞면이다
    private static void AddPackDetails(Transform pack, Vector3 size)
    {
        Mesh flap = ProceduralMeshLibrary.GetRoundedBox("RBox_PackFlap_" + size.y.ToString("0.00"), new Vector3(size.x * 0.92f, 0.035f, size.z * 0.9f), 0.015f, 2);
        Part(pack, "Flap", flap, canvas, new Vector3(0f, size.y * 0.5f + 0.012f, 0.01f), Quaternion.Euler(4f, 0f, 0f), true);
        Mesh strap = ProceduralMeshLibrary.GetRoundedBox("RBox_PackStrap_" + size.y.ToString("0.00"), new Vector3(0.045f, size.y * 0.7f, 0.012f), 0.004f, 1);
        Mesh buckle = ProceduralMeshLibrary.GetTorus("Torus_PackBuckle", 0.022f, 0.006f, 12, 6);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 at = new Vector3(side * size.x * 0.24f, size.y * 0.12f, size.z * 0.5f + 0.004f);
            Part(pack, "Strap", strap, leather, at, Quaternion.identity, false);
            Part(pack, "Buckle", buckle, pebble, at + new Vector3(0f, -size.y * 0.1f, 0.008f), Quaternion.Euler(90f, 0f, 0f), false);
        }
    }

    // 얼굴 없는 탐험가: 녹여 붙인 한 덩어리(모래처럼 굳은 몸). 무릎을 세우고 앉아 배낭에 등을 기대고, 고개를 숙여 협곡 쪽을 본다.
    // 얼굴은 눈·코·입 없이 매끈하다. 목에 바랜 목도리(원정대였다는 표시)와 등 뒤 배낭은 진짜 천이라 몸과 재질이 다르다.
    private static void BuildFacelessFigure(Transform root, Vector3 ground, Quaternion facing)
    {
        MonsterBlobMesh body = new MonsterBlobMesh(0.018f, 0.07f);
        body.Ellipsoid(new Vector3(0f, 0.2f, 0f), new Vector3(0.24f, 0.16f, 0.21f), Vector3.zero, 0);           // 엉덩이
        body.Ellipsoid(new Vector3(0f, 0.6f, -0.1f), new Vector3(0.25f, 0.31f, 0.19f), new Vector3(-14f, 0f, 0f), 0); // 몸통 (뒤로 기댐)
        body.Ellipsoid(new Vector3(0f, 0.99f, -0.1f), new Vector3(0.25f, 0.24f, 0.25f), new Vector3(18f, 0f, 0f), 0); // 머리 (숙임)
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 hip = new Vector3(side * 0.12f, 0.18f, 0.05f);
            Vector3 knee = new Vector3(side * 0.14f, 0.42f, 0.43f);
            Vector3 ankle = new Vector3(side * 0.13f, 0.07f, 0.62f);
            body.Capsule(hip, knee, 0.1f, 0.085f, 0);                                                        // 허벅지
            body.Capsule(knee, ankle, 0.08f, 0.065f, 0);                                                     // 정강이
            body.Ellipsoid(ankle + new Vector3(0f, -0.02f, 0.06f), new Vector3(0.065f, 0.05f, 0.11f), Vector3.zero, 0); // 발
            Vector3 shoulder = new Vector3(side * 0.24f, 0.8f, -0.12f);
            Vector3 elbow = new Vector3(side * 0.28f, 0.55f, 0.12f);
            Vector3 hand = new Vector3(side * 0.16f, 0.47f, 0.4f);
            body.Capsule(shoulder, elbow, 0.07f, 0.06f, 0);                                                  // 팔 (무릎 위에 손을 얹었다)
            body.Capsule(elbow, hand, 0.06f, 0.05f, 0);
            body.Ellipsoid(hand + new Vector3(0f, -0.01f, 0.03f), new Vector3(0.05f, 0.035f, 0.07f), Vector3.zero, 0);
        }
        Mesh mesh = body.Build("Blob_FacelessExplorer", 1, Vector3.up, 1.6f);
        GameObject figure = NatureDecorator.CreateMeshObject("FacelessExplorer", root, mesh, figureStone, ground, facing, Vector3.one);
        BoxCollider collider = figure.AddComponent<BoxCollider>(); // 몸은 뚫리지 않는다 (CLAUDE.md 11번: 사람 크기 물체)
        collider.center = new Vector3(0f, 0.55f, 0.12f);
        collider.size = new Vector3(0.66f, 1.1f, 1.0f);

        // 목도리: 바랜 대원 천 (몸통보다 조금 굵은 고리라 몸에 감긴 것처럼 보인다)
        Mesh scarf = ProceduralMeshLibrary.GetTorus("Torus_FacelessScarf", 0.17f, 0.06f, 24, 10);
        GameObject scarfObject = NatureDecorator.CreateMeshObject("FadedScarf", figure.transform, scarf, scarfCloth,
            new Vector3(0f, 0.84f, -0.12f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(1f, 1f, 0.95f), local: true);
        scarfObject.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // 등 뒤 배낭 (기대 앉은 받침). 몸통 뒤로 반쯤 가려진다
        Mesh packMesh = ProceduralMeshLibrary.GetRoundedBox("RBox_FacelessPack", new Vector3(0.48f, 0.58f, 0.3f), 0.07f, 3);
        GameObject leaningPack = NatureDecorator.CreateMeshObject("LeaningPack", figure.transform, packMesh, canvas,
            new Vector3(0f, 0.36f, -0.42f), Quaternion.Euler(-14f, 0f, 0f), Vector3.one, local: true);
        AddPackDetails(leaningPack.transform, new Vector3(0.48f, 0.58f, 0.3f));
        // 땅 그늘: 점 조명은 그림자가 없어서, 앉은 몸 밑에 어두운 자국을 깐다 (CLAUDE.md 1번)
        Mesh stainMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_StoryStain", 1, 0.05f, 7);
        GameObject stainObject = NatureDecorator.CreateMeshObject("GroundStain", figure.transform, stainMesh, stain,
            new Vector3(0f, 0.001f, 0.08f), Quaternion.identity, new Vector3(0.62f, 0.006f, 0.75f), local: true);
        stainObject.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // 떨어진 가면: 대원 가면과 같은 동글납작한 모양의 껍데기. 눈구멍·금·깨진 귀퉁이는 실제로 파낸 모양이다.
    // crackLevel이 높을수록 금이 늘고 귀퉁이가 깨진다 (깊이 들어갈수록 가면이 버티지 못했다).
    private static void BuildDroppedMask(Transform root, Vector3 groundPoint, Quaternion rotation, int crackLevel, int seed)
    {
        GameObject mask = BuildMaskShell(root, "DroppedMask", crackLevel, seed);
        mask.transform.SetPositionAndRotation(groundPoint + Vector3.up * 0.04f, rotation);
        SitOnGround(mask, groundPoint.y);
    }

    /// <summary>
    /// 가면 껍데기 하나 (기준점 = 가면 가운데, +z = 앞면). 첫 장면에서 손에 드는 가면도 이것을 쓴다 (같은 가면으로 보이게).
    /// </summary>
    public static GameObject BuildMaskShell(Transform parent, string name, int crackLevel, int seed)
    {
        LoadMaterials();
        string meshName = "Blob_DroppedMask_" + Mathf.Clamp(crackLevel, 0, 3);
        MonsterBlobMesh shell = new MonsterBlobMesh(0.006f, 0.01f);
        shell.Ellipsoid(Vector3.zero, new Vector3(0.19f, 0.17f, 0.075f), Vector3.zero, 0);
        shell.Carve(new Vector3(0f, 0f, -0.155f), 0.19f);                 // 뒤를 파내 껍데기로 (얼굴에 쓰는 안쪽)
        shell.Carve(new Vector3(-0.072f, 0.012f, 0.06f), 0.044f);       // 왼쪽 눈 (조금 크고 높다)
        shell.Carve(new Vector3(0.068f, -0.006f, 0.06f), 0.036f);       // 오른쪽 눈
        if (crackLevel >= 2)
        {
            shell.Carve(new Vector3(0.17f, 0.11f, 0.02f), 0.055f);       // 깨진 귀퉁이
        }
        if (crackLevel >= 3)
        {
            shell.Carve(new Vector3(-0.15f, -0.13f, 0.02f), 0.06f);
            shell.Carve(new Vector3(0.02f, -0.17f, 0.03f), 0.04f);
        }
        Mesh mesh = shell.Build(meshName, 1, Vector3.forward, 6f);
        GameObject mask = NatureDecorator.CreateMeshObject(name, parent, mesh, maskBone, Vector3.zero, Quaternion.identity, Vector3.one, local: true);

        // 금: 앞면을 따라 그은 가는 선. 수준마다 한 줄씩 늘어난다. 첫 줄은 늘 오른쪽 위(대원 가면의 금 자리)에서 시작한다
        int lines = 1 + Mathf.Clamp(crackLevel, 0, 3);
        System.Random random = new System.Random(seed);
        for (int i = 0; i < lines; i++)
        {
            float startAngle = i == 0 ? 0.75f : (float)(random.NextDouble() * Mathf.PI * 2f);
            Vector2 edge = new Vector2(Mathf.Cos(startAngle) * 0.17f, Mathf.Sin(startAngle) * 0.15f);
            Vector2 toward = Vector2.Lerp(edge, new Vector2(0.07f * (i % 2 == 0 ? 1f : -1f), 0f), 0.75f);
            Vector3[] points = new Vector3[4];
            for (int k = 0; k < 4; k++)
            {
                Vector2 flat = Vector2.Lerp(edge, toward, k / 3f) + new Vector2((float)(random.NextDouble() - 0.5) * 0.02f, (float)(random.NextDouble() - 0.5) * 0.02f);
                points[k] = MaskFront(flat, 0.0015f);
            }
            Mesh crack = CrewBodyMeshLibrary.GetSweptTube("Tube_MaskCrack_" + crackLevel + "_" + seed + "_" + i, points,
                new[] { new Vector2(0.004f, 0.002f), new Vector2(0.005f, 0.002f), new Vector2(0.004f, 0.002f), new Vector2(0.002f, 0.0015f) });
            GameObject crackObject = NatureDecorator.CreateMeshObject("MaskCrack", mask.transform, crack, ink, Vector3.zero, Quaternion.identity, Vector3.one, local: true);
            crackObject.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return mask;
    }

    // 가면 앞면 위의 점 (타원체 겉면 식). lift만큼 바깥으로 띄운다
    private static Vector3 MaskFront(Vector2 flat, float lift)
    {
        float nx = flat.x / 0.19f;
        float ny = flat.y / 0.17f;
        float inside = Mathf.Max(0f, 1f - nx * nx - ny * ny);
        return new Vector3(flat.x, flat.y, 0.075f * Mathf.Sqrt(inside) + lift);
    }

    // ---------------------------------------------------------------- 태양의 가면 벽화

    // 돌판 하나에 새긴 세 장면 (왼쪽 → 오른쪽):
    //   1) 사람 셋이 일렁이는 물결(신기루)을 바라보고, 위에 해가 떠 있다
    //   2) 한 사람이 해처럼 빛살이 난 가면을 높이 들고, 물결이 곧게 가라앉았다
    //   3) 가면이 깨져 조각이 흩어지고, 남은 사람들의 머리는 얼굴 없는 납작한 원이다
    // 판 좌표: 가운데 아래가 기준, +z = 새긴 앞면. 벽이 등 뒤 1.3m 안에 있으면 벽에 기대 세우고, 없으면 밑동을 묻어 세운다.
    private const float MuralWidth = 2.4f;
    private const float MuralHeight = 1.3f;
    private const float MuralDepth = 0.2f;

    private static void BuildMural(Transform root, Vector3 ground, Quaternion facing)
    {
        Vector3 back = facing * Vector3.back;
        float distance = 1.05f;
        float lean = 0f;
        float sink = 0.12f; // 홀로 설 때 밑동을 땅에 묻는 깊이 (서 있는 판이 떠 보이지 않게)
        if (Physics.Raycast(ground + Vector3.up * 0.7f, back, out RaycastHit wall, 1.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            // 판 뒷면 아래 모서리가 벽에서 조금 떨어지고, 윗부분이 벽에 기댄다
            lean = 7f;
            distance = Mathf.Max(0.85f, wall.distance - MuralDepth * 0.5f - MuralHeight * Mathf.Sin(lean * Mathf.Deg2Rad) - 0.03f);
            sink = 0.06f;
        }
        Vector3 basePoint = GroundAt(ground + back * distance, ground.y) + Vector3.down * sink;
        Transform panel = new GameObject("SunMaskMural").transform;
        panel.SetParent(root, true);
        panel.SetPositionAndRotation(basePoint, facing * Quaternion.Euler(-lean, 0f, 0f));

        Mesh slab = ProceduralMeshLibrary.GetRoundedBox("RBox_MuralSlab", new Vector3(MuralWidth, MuralHeight, MuralDepth), 0.05f, 3);
        GameObject slabObject = NatureDecorator.CreateMeshObject("Slab", panel, slab, muralStone, new Vector3(0f, MuralHeight * 0.5f, 0f), Quaternion.identity, Vector3.one, local: true);
        BoxCollider collider = slabObject.AddComponent<BoxCollider>();
        collider.size = new Vector3(MuralWidth, MuralHeight, MuralDepth);

        float face = MuralDepth * 0.5f; // 앞면 z
        // 이 빠진 귀퉁이 두 곳 (오래된 돌판처럼): 판보다 어두운 깨진 돌 조각을 밑동에 둔다
        Mesh chip = NatureMeshLibrary.GetLumpySphere("Lumpy_MuralChip", 1, 0.25f, 77);
        Part(panel, "FallenChip", chip, muralStone, new Vector3(MuralWidth * 0.5f - 0.1f, 0.06f + sink, face + 0.12f), Quaternion.Euler(10f, 30f, 0f), true, new Vector3(0.16f, 0.1f, 0.13f));
        // 테두리와 칸 나누기: 도드라진 띠
        Mesh horizontalBand = ProceduralMeshLibrary.GetRoundedBox("RBox_MuralBandH", new Vector3(MuralWidth - 0.12f, 0.04f, 0.025f), 0.01f, 1);
        Mesh verticalBand = ProceduralMeshLibrary.GetRoundedBox("RBox_MuralBandV", new Vector3(0.04f, MuralHeight - 0.12f, 0.025f), 0.01f, 1);
        Part(panel, "BandTop", horizontalBand, muralRelief, new Vector3(0f, MuralHeight - 0.08f, face), Quaternion.identity, false);
        Part(panel, "BandBottom", horizontalBand, muralRelief, new Vector3(0f, 0.08f + sink, face), Quaternion.identity, false);
        for (int i = 0; i < 4; i++)
        {
            float x = -MuralWidth * 0.5f + 0.08f + i * (MuralWidth - 0.16f) / 3f;
            Part(panel, "BandSide", verticalBand, muralRelief, new Vector3(x, MuralHeight * 0.5f, face), Quaternion.identity, false);
        }

        float sceneWidth = (MuralWidth - 0.16f) / 3f;
        float floorY = 0.22f + sink;   // 새긴 사람들이 서는 줄
        for (int scene = 0; scene < 3; scene++)
        {
            float cx = -MuralWidth * 0.5f + 0.08f + sceneWidth * (scene + 0.5f);
            if (scene == 0)
            {
                CarveWaves(panel, "Mirage", cx, floorY + 0.36f, sceneWidth * 0.8f, 0.045f, face);
                CarveSun(panel, new Vector3(cx + 0.18f, MuralHeight - 0.27f, face), 0.07f, false);
                for (int k = 0; k < 3; k++)
                {
                    CarvePerson(panel, new Vector3(cx - 0.2f + k * 0.18f, floorY, face), 1f, false, false);
                }
            }
            else if (scene == 1)
            {
                CarveWaves(panel, "Calmed", cx, floorY + 0.36f, sceneWidth * 0.8f, 0.004f, face); // 곧게 가라앉은 물결
                CarvePerson(panel, new Vector3(cx, floorY, face), 1.15f, true, false);               // 두 팔을 든 사람
                CarveSun(panel, new Vector3(cx, floorY + 0.62f, face), 0.1f, true);                // 그 위의 태양의 가면 (금 상감)
                CarvePerson(panel, new Vector3(cx - 0.24f, floorY, face), 0.9f, false, false);
                CarvePerson(panel, new Vector3(cx + 0.24f, floorY, face), 0.9f, false, false);
            }
            else
            {
                CarveWaves(panel, "Returned", cx, floorY + 0.36f, sceneWidth * 0.8f, 0.05f, face);
                // 깨져 흩어진 가면 조각 (금 상감): 가운데에서 바깥으로 튄다
                Mesh shard = ProceduralMeshLibrary.GetRoundedBox("RBox_MuralShard", new Vector3(0.05f, 0.035f, 0.022f), 0.006f, 1);
                for (int k = 0; k < 6; k++)
                {
                    float angle = k * 1.05f + 0.3f;
                    float radius = 0.08f + (k % 3) * 0.05f;
                    Part(panel, "Shard", shard, goldInlay, new Vector3(cx + Mathf.Cos(angle) * radius, floorY + 0.68f + Mathf.Sin(angle) * radius * 0.8f, face + 0.012f),
                        Quaternion.Euler(0f, 0f, k * 37f), false);
                }
                CarvePerson(panel, new Vector3(cx - 0.15f, floorY, face), 1f, false, true);
                CarvePerson(panel, new Vector3(cx + 0.15f, floorY, face), 1f, false, true);
            }
        }
    }

    // 새긴 사람: 몸통 + 머리 (+ 든 팔). faceless면 머리가 납작한 원판이다 (얼굴을 잃었다)
    private static void CarvePerson(Transform panel, Vector3 feet, float scale, bool armsUp, bool faceless)
    {
        Mesh body = ProceduralMeshLibrary.GetRoundedBox("RBox_MuralBody", new Vector3(0.075f, 0.24f, 0.03f), 0.03f, 2);
        Mesh head = ProceduralMeshLibrary.GetRoundedBox("RBox_MuralHead", new Vector3(0.075f, 0.075f, 0.035f), 0.034f, 3);
        Mesh flatHead = ProceduralMeshLibrary.GetRoundedBox("RBox_MuralFlatHead", new Vector3(0.085f, 0.085f, 0.012f), 0.005f, 2);
        Mesh arm = ProceduralMeshLibrary.GetRoundedBox("RBox_MuralArm", new Vector3(0.022f, 0.16f, 0.022f), 0.01f, 1);
        Vector3 s = Vector3.one * scale;
        Part(panel, "ReliefBody", body, muralRelief, feet + new Vector3(0f, 0.12f * scale, 0.012f), Quaternion.identity, false, s);
        Part(panel, "ReliefHead", faceless ? flatHead : head, muralRelief, feet + new Vector3(0f, 0.3f * scale, faceless ? 0.006f : 0.014f), Quaternion.identity, false, s);
        if (armsUp)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Part(panel, "ReliefArm", arm, muralRelief, feet + new Vector3(side * 0.06f * scale, 0.36f * scale, 0.012f), Quaternion.Euler(0f, 0f, -side * 22f), false, s);
            }
        }
    }

    // 해 / 태양의 가면: 둥근 원판 + 빛살. 가면이면 금 상감에 눈구멍 두 개
    private static void CarveSun(Transform panel, Vector3 center, float radius, bool isMask)
    {
        Material material = isMask ? goldInlay : muralRelief;
        Mesh disc = ProceduralMeshLibrary.GetRoundedBox("RBox_MuralDisc_" + (isMask ? "M" : "S"), new Vector3(radius * 2f, radius * 2f, 0.025f), radius * 0.98f, 4);
        Part(panel, "SunDisc", disc, material, center + new Vector3(0f, 0f, 0.012f), Quaternion.identity, false);
        Mesh ray = ProceduralMeshLibrary.GetRoundedBox("RBox_MuralRay", new Vector3(0.018f, radius * 0.7f, 0.018f), 0.008f, 1);
        int rays = isMask ? 9 : 8;
        for (int i = 0; i < rays; i++)
        {
            float angle = isMask ? Mathf.PI * (0.05f + 0.9f * i / (rays - 1)) : i * Mathf.PI * 2f / rays; // 가면은 위쪽 부채꼴 (대원 해 문장처럼)
            Vector3 direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            Part(panel, "SunRay", ray, material, center + direction * radius * 1.45f + new Vector3(0f, 0f, 0.01f),
                Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg - 90f), false);
        }
        if (isMask)
        {
            Mesh eye = ProceduralMeshLibrary.GetRoundedBox("RBox_MuralMaskEye", new Vector3(0.03f, 0.026f, 0.006f), 0.012f, 2);
            Part(panel, "MaskEye", eye, ink, center + new Vector3(-0.035f, 0.01f, 0.026f), Quaternion.identity, false);
            Part(panel, "MaskEye", eye, ink, center + new Vector3(0.033f, 0.0f, 0.026f), Quaternion.identity, false, new Vector3(0.8f, 0.8f, 1f));
        }
    }

    // 물결 줄 두 가닥 (amplitude가 0에 가까우면 곧은 줄 = 가라앉은 신기루)
    private static void CarveWaves(Transform panel, string name, float centerX, float y, float width, float amplitude, float face)
    {
        for (int line = 0; line < 2; line++)
        {
            Vector3[] points = new Vector3[9];
            Vector2[] radii = new Vector2[9];
            for (int k = 0; k < points.Length; k++)
            {
                float u = k / (points.Length - 1f);
                points[k] = new Vector3(centerX - width * 0.5f + width * u, y + line * 0.09f + Mathf.Sin(u * Mathf.PI * 4f + line) * amplitude, face + 0.008f);
                radii[k] = new Vector2(0.011f, 0.011f);
            }
            Mesh wave = CrewBodyMeshLibrary.GetSweptTube("Tube_MuralWave_" + name + "_" + line, points, radii);
            Part(panel, "ReliefWave", wave, muralRelief, Vector3.zero, Quaternion.identity, false);
        }
    }

    // ---------------------------------------------------------------- 첫 장면 (가면 쓰기)

    private const string TextureFolder = "Assets/_Project/Art/Textures/Generated";

    /// <summary>
    /// 첫 판 가면 쓰기 장면을 만든다: 1인칭 손 묶음 아래 가면 + 두 손, HUD에 검은 막과 금 자국 그림.
    /// </summary>
    public static void BuildOpening(Transform hud, GameObject player)
    {
        FirstPersonHands hands = Camera.main != null ? Camera.main.GetComponentInChildren<FirstPersonHands>(true) : null;
        if (hands == null)
        {
            Debug.LogWarning("[이야기 소품] 1인칭 손이 없어 첫 장면을 만들지 못했습니다.");
            return;
        }
        Transform rig = new GameObject("OpeningMask").transform;
        rig.SetParent(hands.transform, false);
        GameObject mask = BuildMaskShell(rig, "HeldMask", 0, 5);
        Transform left = MaskCrewCharacterBuilder.BuildOpeningHand(rig, "OpeningLeftHand", -1f);
        Transform right = MaskCrewCharacterBuilder.BuildOpeningHand(rig, "OpeningRightHand", 1f);
        // 카메라에 붙은 모양은 그림자를 만들지 않고, 물리 광선에 맞지 않는 층에 둔다 (1인칭 손과 같다)
        foreach (Renderer renderer in rig.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.gameObject.layer = 2;
        }
        mask.SetActive(false);
        left.gameObject.SetActive(false);
        right.gameObject.SetActive(false);

        CanvasGroup black = MakeFullScreen(hud, "OpeningBlack", null, Color.black);
        CanvasGroup crack = MakeFullScreen(hud, "OpeningCrack", GetCrackOverlayTexture(), Color.white);

        OpeningMaskSequence sequence = rig.gameObject.AddComponent<OpeningMaskSequence>();
        EditorAssetUtility.SetReference(sequence, "mask", mask.transform);
        EditorAssetUtility.SetReference(sequence, "leftHand", left);
        EditorAssetUtility.SetReference(sequence, "rightHand", right);
        EditorAssetUtility.SetReference(sequence, "blackOverlay", black);
        EditorAssetUtility.SetReference(sequence, "crackOverlay", crack);
        EditorAssetUtility.SetReference(sequence, "movement", player.GetComponent<PlayerMovement>());
    }

    // 화면 전체를 덮는 그림 (맨 앞에 그려지게 HUD 마지막 자식으로). 처음에는 꺼 둔다
    private static CanvasGroup MakeFullScreen(Transform hud, string name, Texture2D texture, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(hud, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        RawImage image = go.AddComponent<RawImage>();
        image.texture = texture;
        image.color = color;
        image.raycastTarget = false;
        CanvasGroup group = go.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        go.SetActive(false);
        return group;
    }

    // 오른쪽 위 모서리에서 안쪽으로 뻗는 가는 금 (대원 가면의 금과 같은 자리). 나머지는 투명.
    // 1024 x 576 한 장 (압축해 약 0.6MB, 처음 장면에만 쓴다). 금 바깥쪽에 아주 옅은 밝은 테를 둬서 어두운 곳에서도 보인다.
    private static Texture2D GetCrackOverlayTexture()
    {
        EditorAssetUtility.EnsureFolder(TextureFolder);
        string path = TextureFolder + "/T_OpeningMaskCrack.asset";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null)
        {
            return existing;
        }
        const int width = 1024;
        const int height = 576;
        Color[] pixels = new Color[width * height];
        // 금 줄기: (x, y) 0~1, 위가 1
        Vector2[][] cracks =
        {
            new[] { new Vector2(1.0f, 0.93f), new Vector2(0.93f, 0.86f), new Vector2(0.9f, 0.76f), new Vector2(0.84f, 0.69f), new Vector2(0.81f, 0.6f) },
            new[] { new Vector2(0.9f, 0.76f), new Vector2(0.95f, 0.7f), new Vector2(0.97f, 0.62f) },
            new[] { new Vector2(0.93f, 0.86f), new Vector2(0.87f, 0.9f), new Vector2(0.8f, 0.91f) },
            new[] { new Vector2(0.84f, 0.69f), new Vector2(0.78f, 0.71f) },
        };
        float[] widths = { 3.2f, 2.2f, 2.0f, 1.6f };
        for (int c = 0; c < cracks.Length; c++)
        {
            for (int k = 0; k < cracks[c].Length - 1; k++)
            {
                float taper = 1f - 0.6f * k / Mathf.Max(1, cracks[c].Length - 1);
                DrawLine(pixels, width, height, cracks[c][k], cracks[c][k + 1], widths[c] * taper);
            }
        }
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels(pixels);
        texture.Apply();
        // 압축(DXT5, 투명 포함)해서 약 2.3MB → 0.6MB로 줄인다 (CLAUDE.md 1번: 용량)
        EditorUtility.CompressTexture(texture, TextureFormat.DXT5, UnityEditor.TextureCompressionQuality.Best);
        AssetDatabase.CreateAsset(texture, path);
        return texture;
    }

    // 굵기 thickness(픽셀)의 금 하나를 칠한다. 가운데는 어두운 금, 바깥 1.5픽셀은 옅은 밝은 테
    private static void DrawLine(Color[] pixels, int width, int height, Vector2 from, Vector2 to, float thickness)
    {
        Vector2 a = new Vector2(from.x * (width - 1), from.y * (height - 1));
        Vector2 b = new Vector2(to.x * (width - 1), to.y * (height - 1));
        float pad = thickness + 3f;
        int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - pad));
        int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + pad));
        int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - pad));
        int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + pad));
        Vector2 ab = b - a;
        float lengthSquared = Mathf.Max(0.0001f, ab.sqrMagnitude);
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                Vector2 p = new Vector2(x, y);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSquared);
                float distance = (a + ab * t - p).magnitude;
                float core = Mathf.Clamp01(thickness * 0.5f + 0.5f - distance);
                float rim = Mathf.Clamp01(thickness * 0.5f + 2f - distance) * 0.25f;
                int index = y * width + x;
                Color current = pixels[index];
                Color dark = new Color(0.07f, 0.06f, 0.05f, 1f);
                Color light = new Color(0.85f, 0.8f, 0.72f, 1f);
                Color next = core > 0f ? Color.Lerp(light, dark, core) : light;
                float alpha = Mathf.Max(core * 0.9f, rim);
                if (alpha > current.a)
                {
                    pixels[index] = new Color(next.r, next.g, next.b, alpha);
                }
            }
        }
    }

    // ---------------------------------------------------------------- 첫 구간 상황 안내

    /// <summary>
    /// 처음 생긴 일에만 한 줄 띄우는 안내(FirstTimeHints)와 그 화면(TutorialHintView)을 만든다.
    /// 판: 왼쪽 아래 x 30~340, 바닥에서 380~500 (가방 칸 위).
    /// 폭을 310으로 좁힌 이유: HUD는 높이 기준(1080)이라 16:10·4:3 화면에서는 가로가 1728·1440으로 줄고,
    /// 가운데 획득 카드(폭 760)가 x 340(4:3)까지 왼쪽으로 온다. 유물 안내는 획득 카드와 같이 뜨므로 겹치면 안 된다.
    /// </summary>
    public static void BuildFirstTimeHints(Transform hud, GameObject player, Trap[] traps)
    {
        RectTransform panel = HudStyle.MakePanel("TutorialHintPanel", hud);
        panel.anchorMin = new Vector2(0f, 0f);
        panel.anchorMax = new Vector2(0f, 0f);
        panel.pivot = new Vector2(0f, 0f);
        panel.anchoredPosition = new Vector2(30f, 380f);
        panel.sizeDelta = new Vector2(310f, 120f);
        CanvasGroup group = panel.gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        Text text = MakeText("TutorialHintText", panel, new Vector2(16f, -8f), new Vector2(278f, 104f), 22, TextAnchor.MiddleLeft,
            new Color(0.96f, 0.91f, 0.8f));
        TutorialHintView view = hud.gameObject.AddComponent<TutorialHintView>();
        EditorAssetUtility.SetReference(view, "panel", group);
        EditorAssetUtility.SetReference(view, "hintText", text);

        FirstTimeHints hints = player.AddComponent<FirstTimeHints>();
        EditorAssetUtility.SetReference(hints, "view", view);
        EditorAssetUtility.SetReference(hints, "hallucinationView", Object.FindFirstObjectByType<HallucinationView>());
        EditorAssetUtility.SetReferenceArray(hints, "traps", traps);
    }

    // ---------------------------------------------------------------- 읽기 화면

    // 화면 가운데 위 (바닥 기준 510~880 = 위에서 200~570). 아래 획득 카드(390~500), 안내 글(320),
    // 위 추방 투표 띠(위에서 108~192)와 겹치지 않는다
    private static JournalNoteView BuildNoteView(Transform hud, string[] ids)
    {
        GameObject paperObject = new GameObject("JournalPaper", typeof(RectTransform));
        paperObject.transform.SetParent(hud, false);
        RectTransform rect = paperObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 510f);
        rect.sizeDelta = new Vector2(760f, 370f);
        Image back = paperObject.AddComponent<Image>();
        back.color = new Color(0.80f, 0.73f, 0.58f, 0.96f); // 바랜 누런 종이 (눈부시지 않게 흰색이 아니다)
        Outline edge = paperObject.AddComponent<Outline>();
        edge.effectColor = new Color(0.35f, 0.27f, 0.18f, 0.7f);
        edge.effectDistance = new Vector2(3f, -3f);
        CanvasGroup group = paperObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        Color inkColor = new Color(0.20f, 0.15f, 0.10f);
        Text title = MakeText("JournalTitle", rect, new Vector2(30f, -22f), new Vector2(700f, 44f), 32, TextAnchor.MiddleLeft, inkColor);
        Text body = MakeText("JournalBody", rect, new Vector2(30f, -76f), new Vector2(700f, 250f), 26, TextAnchor.UpperLeft, inkColor);
        body.lineSpacing = 1.15f;
        body.resizeTextMinSize = 16;
        Text footer = MakeText("JournalFooter", rect, new Vector2(30f, -334f), new Vector2(700f, 30f), 20, TextAnchor.MiddleRight,
            new Color(0.32f, 0.25f, 0.17f));

        JournalNoteView view = hud.gameObject.AddComponent<JournalNoteView>();
        EditorAssetUtility.SetReference(view, "paperRoot", paperObject);
        EditorAssetUtility.SetReference(view, "paperGroup", group);
        EditorAssetUtility.SetReference(view, "titleText", title);
        EditorAssetUtility.SetReference(view, "bodyText", body);
        EditorAssetUtility.SetReference(view, "footerText", footer);
        SerializedObject serialized = new SerializedObject(view);
        SerializedProperty array = serialized.FindProperty("journalIdsInMap");
        array.arraySize = ids.Length;
        for (int i = 0; i < ids.Length; i++)
        {
            array.GetArrayElementAtIndex(i).stringValue = ids[i];
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        paperObject.SetActive(false);
        return view;
    }

    // 종이 왼쪽 위 기준 글자 칸. 글이 길면 칸 안에서 크기를 줄인다 (잘리지 않게, CLAUDE.md 11번)
    private static Text MakeText(string name, RectTransform parent, Vector2 topLeft, Vector2 size, int fontSize, TextAnchor alignment, Color color)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = topLeft;
        rect.sizeDelta = size;
        Text text = textObject.AddComponent<Text>();
        text.font = HudStyle.LoadFont();
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 14;
        text.resizeTextMaxSize = fontSize;
        text.raycastTarget = false;
        return text;
    }

    // ---------------------------------------------------------------- 도움 함수

    private static void LoadMaterials()
    {
        paper = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Story_Paper", TestMapMaterials.HexColor("#C9B78F"), 0.04f, ProceduralTextureLibrary.GetFabric());
        leather = LootShapeBuilder.LeatherMaterial();
        ink = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Story_Ink", TestMapMaterials.HexColor("#2A221C"), 0.05f, null);
        ribbon = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Story_Ribbon", TestMapMaterials.HexColor("#7A3E30"), 0.1f, ProceduralTextureLibrary.GetFabric());
        maskBone = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Story_MaskBone", TestMapMaterials.HexColor("#CBC3B1"), 0.2f, ProceduralTextureLibrary.GetGrain());
        figureStone = EditorAssetUtility.CreateOrLoadPhotoMaterial(MaterialFolder, "M_Story_SandFigure", "red-sandstone-cliff",
            TestMapMaterials.HexColor("#C2AE95"), 0.05f, 1f, 0.7f);
        canvas = EditorAssetUtility.CreateOrLoadPhotoMaterial(MaterialFolder, "M_Story_OldCanvas", "canvas",
            TestMapMaterials.HexColor("#8E8068"), 0.05f, 1f, 0.8f);
        scarfCloth = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Story_FadedCloth", TestMapMaterials.HexColor("#7D5A48"), 0.05f, ProceduralTextureLibrary.GetFabric());
        stain = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Story_GroundStain", TestMapMaterials.HexColor("#211C17"), 0f, null);
        pebble = EditorAssetUtility.CreateOrLoadPhotoMaterial(MaterialFolder, "M_Story_Pebble", "granite",
            TestMapMaterials.HexColor("#9A928A"), 0.1f, 1f, 0.6f);
        muralStone = EditorAssetUtility.CreateOrLoadPhotoMaterial(MaterialFolder, "M_Story_MuralStone", "ruin-sandstone-block",
            TestMapMaterials.HexColor("#9C8F7E"), 0.06f, 1f, 0.7f);
        muralRelief = EditorAssetUtility.CreateOrLoadPhotoMaterial(MaterialFolder, "M_Story_MuralRelief", "ruin-sandstone-block",
            TestMapMaterials.HexColor("#BBAD96"), 0.06f, 2f, 0.5f);
        // 금 상감: 빛나지 않는 바랜 금 (발광·블룸 없음)
        goldInlay = EditorAssetUtility.CreateOrLoadLitMaterial(MaterialFolder, "M_Story_GoldInlay", TestMapMaterials.HexColor("#9A7A40"), 0.35f, ProceduralTextureLibrary.GetGrain());
    }

    // 그 자리 실제 땅 높이 (광선). 맞지 않으면 기준 높이를 쓴다
    private static Vector3 GroundAt(Vector3 point, float fallbackY)
    {
        if (Physics.Raycast(new Vector3(point.x, fallbackY + 1f, point.z), Vector3.down, out RaycastHit hit, 2.5f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return hit.point;
        }
        return new Vector3(point.x, fallbackY, point.z);
    }

    // 메시의 가장 낮은 점이 땅에 닿게 내린다/올린다 (기울인 물체는 상자 경계가 실제보다 커서 점으로 잰다)
    private static void SitOnGround(GameObject target, float groundY)
    {
        MeshFilter filter = target.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null)
        {
            return;
        }
        Vector3[] vertices = filter.sharedMesh.vertices;
        Matrix4x4 toWorld = target.transform.localToWorldMatrix;
        float lowest = float.MaxValue;
        for (int i = 0; i < vertices.Length; i++)
        {
            lowest = Mathf.Min(lowest, toWorld.MultiplyPoint3x4(vertices[i]).y);
        }
        if (lowest < float.MaxValue)
        {
            target.transform.position += Vector3.up * (groundY + 0.003f - lowest);
        }
    }

    private static void Part(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition, Quaternion localRotation,
        bool castShadows, Vector3? scale = null)
    {
        GameObject go = NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, localRotation, scale ?? Vector3.one, local: true);
        if (!castShadows)
        {
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
