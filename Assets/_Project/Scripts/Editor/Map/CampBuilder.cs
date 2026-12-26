// =============================================================================
// CampBuilder.cs  (에디터 전용)
// 역할: 원정대 캠프를 만든다. 천막, 모닥불(은은한 불빛), 나무 상자, 깃발,
//       그리고 여럿이 모이는 자리: 모닥불 둘레 통나무 의자 8개(최대 8명)와 투표 돌판.
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder(시작 캠프)와 원정 맵 빌더(중간 캠프)가 불러 쓴다.
//
// 모든 물건은 땅에 붙어 있다 (CLAUDE.md 11번): 천막 줄은 말뚝에 매고, 깃대는 땅에 박고 돌로 괸다.
// 크기는 2m 캐릭터 기준: 천막 높이 약 1.6m(허리 굽혀 들어가는 크기), 상자는 무릎 높이.
// =============================================================================
using System;
using UnityEngine;
using Object = UnityEngine.Object; // System.Object와 헷갈리지 않게 (DestroyImmediate를 쓴다)

public class CampBuilder
{
    private readonly TestMapMaterials materials;
    private readonly System.Random random = new System.Random(55);
    private readonly Func<float, float, float> heightAt; // (x, z) → 땅 높이
    private Mesh stoneMesh;

    // 모닥불 둘레 의자: 최대 인원(8명)만큼. 반지름은 불에서 엉덩이까지 (불에 너무 가깝지 않게)
    public const int SeatCount = 8;
    private const float SeatRadius = 2.3f;
    // 투표 돌판 자리 (모닥불 기준). 의자 바깥, 천막·깃발과 겹치지 않는 쪽
    private static readonly Vector2 VoteStoneFromFire = new Vector2(-3.2f, 1.6f);

    /// <summary>시작 캠프: 테스트 맵 지형 위에 만든다.</summary>
    public CampBuilder(TestMapMaterials materials) : this(materials, TestMapLayout.GetSurfaceHeight)
    {
    }

    /// <summary>다른 땅 위에 만들 때 (원정 맵의 중간 캠프). groundHeight = (x, z) → 땅 높이</summary>
    public CampBuilder(TestMapMaterials materials, Func<float, float, float> groundHeight)
    {
        this.materials = materials;
        heightAt = groundHeight;
    }

    /// <summary>모닥불 가운데 (월드 x, z). 원정 맵이 "모이는 곳" 중심으로 쓴다.</summary>
    public static Vector2 FireCenter(Vector2 campCenter)
    {
        return campCenter + FireOffset;
    }

    // 캠프 안 물건 위치 (캠프 중심 기준, 미터)
    internal static readonly Vector2 TentOffset = new Vector2(-3.8f, -1.5f);
    internal static readonly Vector2 FireOffset = new Vector2(-0.2f, 2.2f);
    internal static readonly Vector2 CrateOffset = new Vector2(3.2f, -1.2f);
    private static readonly Vector2 FlagOffset = new Vector2(3.6f, 2.4f);

    public void Build(Transform parent)
    {
        Build(parent, TestMapLayout.CampCenter);
    }

    public void Build(Transform parent, Vector2 center)
    {
        stoneMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_B", 1, 0.16f, 22);

        GameObject camp = new GameObject("Camp");
        camp.transform.SetParent(parent, false);

        BuildTent(camp.transform, center + TentOffset, 70f);
        BuildCampfire(camp.transform, center + FireOffset);
        BuildCrates(camp.transform, center + CrateOffset);
        BuildFlag(camp.transform, center + FlagOffset);
        BuildSeats(camp.transform, center + FireOffset);
        BuildVoteStone(camp.transform, center + FireOffset + VoteStoneFromFire);

        // 모닥불 빛(Light)은 움직이지 않지만 정적 배칭 대상은 아니므로, 메시만 Static으로 표시한다.
        NatureDecorator.MarkStatic(camp);
    }

    // ---------------------------------------------------------------- 천막

    // 천막 천이 받는 주변광 비율: 바깥 면 1, 안쪽 면 0.35
    private static readonly float[] TentAmbientFractions = { 1f, 0.35f };
    // 천막 속 바닥이 받는 주변광 비율 (깔개, 침낭, 배낭): 천이 하늘을 가려 바닥은 더 어둡다
    private const float TentFloorAmbient = 0.3f;

    private void BuildTent(Transform parent, Vector2 position, float yaw)
    {
        // 천막 바닥 높이 = 바닥 네 귀퉁이와 가운데 중 가장 낮은 땅. 가운데 높이로 두면 비탈 아래쪽 천 자락이 떠서
        // 밑으로 빈틈이 보였다. 높은 쪽 땅은 천 자락 밑에 묻히고, 속 깔개는 땅 모양을 따라 휜다 (BuildGroundSheetMesh).
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        float ground = heightAt(position.x, position.y);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 corner = turn * new Vector3(sx * TentMeshLibrary.HalfWidth, 0f, sz * TentMeshLibrary.HalfLength);
                ground = Mathf.Min(ground, heightAt(position.x + corner.x, position.y + corner.z));
            }
        }
        GameObject tent = new GameObject("Tent");
        tent.transform.SetParent(parent, false);
        tent.transform.position = new Vector3(position.x, ground, position.y);
        tent.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        float height = TentMeshLibrary.Height;
        float halfWidth = TentMeshLibrary.HalfWidth;
        float halfLength = TentMeshLibrary.HalfLength;

        // 천: 처진 지붕 두 장 + 뒷벽 + 젖혀 묶은 문 자락 (TentMeshLibrary 참고)
        // 칸 두 개: 0번 = 바깥 면, 1번 = 안쪽 면. 둘 다 같은 천 재질이다. 안쪽 면은 하늘을 거의 못 봐서 주변광을 35%만 받아
        // 열린 문 안이 어둡게 보인다 (AmbientShade). 예전에는 안쪽 면을 거의 검은 재질로 칠했다
        // (2026-12-13 사용자 규칙: 어둠은 판·칠이 아니라 빛으로).
        GameObject canvas = new GameObject("Canvas");
        canvas.transform.SetParent(tent.transform, false);
        Mesh canvasMesh = TentMeshLibrary.GetTentCanvas();
        AmbientShadeParts.Build(canvas.transform, canvasMesh, materials.tentCanvas, TentAmbientFractions);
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

        // 문 자락 받침 말뚝: 젖혀 묶은 문 자락의 아래 모서리(땅에서 25cm)를 나무 말뚝 둘이 받치고 줄로 묶는다.
        // 말뚝은 천 바로 바깥(앞)에 땅에 5cm 박히고, 꼭대기가 천 모서리보다 6cm 위다 (천이 받침 없이 떠 보이지 않게).
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 corner = TentMeshLibrary.DoorFlapCorner(side);
            float poleLength = corner.y + 0.06f + 0.05f;
            Vector3 poleCenter = new Vector3(corner.x, poleLength * 0.5f - 0.05f, corner.z + 0.04f);
            CreateWoodPole(tent.transform, poleCenter, poleLength, 0.025f, "DoorFlapPole");
            CreateLocalRope(tent.transform, corner, new Vector3(corner.x, corner.y + 0.03f, corner.z + 0.04f), 0.012f);
        }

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

        BuildTentInterior(tent.transform, height, halfWidth, halfLength);

        // 문 앞에 말아 둔 침낭 (누가 쓰는 천막인지 보이는 생활감). 땅에 눕혀 반지름만큼 띄운다.
        GameObject bedroll = CreateLocalLog(tent.transform, new Vector3(-0.35f, 0.11f, halfLength + 0.45f),
            new Vector3(0.35f, 0.11f, halfLength + 0.5f), 0.11f);
        bedroll.name = "Bedroll";
        bedroll.GetComponent<MeshRenderer>().sharedMaterial = materials.flagCloth;
    }

    // 천막 속: 열린 문으로 들여다보면 맨땅이 아니라 "누가 자고 가는 자리"가 보이게 (테스트 지적: 텐트 아래가 그냥 바닥).
    //   바닥 천(땅을 덮는 깔개) → 펼친 침낭 + 베개 → 짐 배낭 → 용마루에 매단 작은 랜턴(은은한 빛, 천막 속만 밝힌다)
    // 모두 천막 천 안쪽(폭·길이에서 10cm 안)에 들어가 천을 뚫지 않는다.
    private void BuildTentInterior(Transform tent, float height, float halfWidth, float halfLength)
    {
        float innerHalfWidth = halfWidth - 0.15f;
        float innerHalfLength = halfLength - 0.12f;
        // 바닥 천: 땅 모양을 따라 휜 얇은 깔개. 예전에는 평평한 판이라 비탈에서 땅이 깔개를 뚫고 올라와 보였다
        // (2026-12-13 테스트: "텐트 안쪽을 봤을 때 땅과 텐트가 겹치는 부분이 있었어").
        GameObject sheetObject = NatureDecorator.CreateMeshObject("GroundSheet", tent,
            BuildGroundSheetMesh(tent, innerHalfWidth, innerHalfLength), materials.tentCanvas, Vector3.zero, Quaternion.identity, Vector3.one, local: true);
        sheetObject.AddComponent<AmbientShade>().SetFraction(TentFloorAmbient);

        // 펼친 침낭: 천막 한쪽에 길게. 납작한 둥근 판 + 머리 쪽 베개(눌린 공). 높이는 그 자리 땅에 맞춘다
        Mesh bag = ProceduralMeshLibrary.GetRoundedBox("RBox_SleepingBag", new Vector3(0.6f, 0.1f, 1.7f), 0.045f, 2);
        float bagX = -innerHalfWidth * 0.45f;
        float bagLength = Mathf.Min(1.7f, innerHalfLength * 2f - 0.1f);
        float bagGround = HighestLocalGround(tent, bagX, -bagLength * 0.5f, bagX, bagLength * 0.5f, 0.3f);
        Shaded(NatureDecorator.CreateMeshObject("SleepingBag", tent, bag, materials.flagCloth, new Vector3(bagX, bagGround + 0.055f, 0f),
            Quaternion.Euler(0f, 3f, 0f), new Vector3(1f, 1f, bagLength / 1.7f), local: true));
        Mesh pillow = NatureMeshLibrary.GetLumpySphere("Lumpy_Pouch", 1, 0.05f, 9);
        Shaded(NatureDecorator.CreateMeshObject("Pillow", tent, pillow, materials.tentCanvas, new Vector3(bagX, bagGround + 0.1f, -bagLength * 0.5f + 0.2f),
            Quaternion.identity, new Vector3(0.24f, 0.07f, 0.14f), local: true));

        // 짐 배낭: 반대쪽 구석에 기대 세운 가방 (몸통 + 덮개 + 말아 묶은 담요)
        float packX = innerHalfWidth * 0.36f; // 지붕이 낮은 가장자리에 너무 붙이면 천을 뚫는다
        float packZ = -innerHalfLength + 0.35f;
        float packGround = HighestLocalGround(tent, packX - 0.2f, packZ - 0.12f, packX + 0.2f, packZ + 0.12f, 0.2f);
        Mesh packBody = ProceduralMeshLibrary.GetRoundedBox("RBox_TentPackBody", new Vector3(0.38f, 0.5f, 0.24f), 0.06f, 2);
        Mesh packFlap = ProceduralMeshLibrary.GetRoundedBox("RBox_TentPackFlap", new Vector3(0.39f, 0.05f, 0.26f), 0.02f, 1);
        Shaded(NatureDecorator.CreateMeshObject("Pack", tent, packBody, materials.plankDark, new Vector3(packX, packGround + 0.25f, packZ),
            Quaternion.Euler(-8f, 20f, 0f), Vector3.one, local: true));
        // 덮개는 몸통보다 조금 진한 가죽색(나무 껍질 재질). 예전 거의 검은 재질은 어둠 칠과 같은 색이라 바꿨다
        Shaded(NatureDecorator.CreateMeshObject("PackFlap", tent, packFlap, materials.bark, new Vector3(packX, packGround + 0.5f, packZ + 0.02f),
            Quaternion.Euler(-8f, 20f, 0f), Vector3.one, local: true));
        Shaded(CreateLocalLog(tent, new Vector3(packX - 0.2f, packGround + 0.58f, packZ), new Vector3(packX + 0.2f, packGround + 0.58f, packZ + 0.1f), 0.06f)).name = "PackBlanket";

        // 용마루 막대에 사슬로 매단 작은 랜턴. 머리에 닿지 않게 천막 뒤쪽(-Z) 높이 1.3m 위. 천막 속만 은은하게 밝힌다.
        LanternBuilder.BuildLanternAt(tent, materials, new Vector3(0f, height - 0.02f, -innerHalfLength * 0.55f), 0.25f, 0.6f, 2.5f);
    }

    // 천막 속 물건은 천이 하늘을 가려 주변광을 덜 받는다 (어둠은 빛으로)
    private static GameObject Shaded(GameObject go)
    {
        go.AddComponent<AmbientShade>().SetFraction(TentFloorAmbient);
        return go;
    }

    // 천막 기준(local) 자리 (x, z)의 땅 높이를 천막 바닥 기준으로 (천막 바닥보다 높으면 +)
    private float LocalGround(Transform tent, float localX, float localZ)
    {
        Vector3 world = tent.TransformPoint(new Vector3(localX, 0f, localZ));
        return heightAt(world.x, world.z) - tent.position.y;
    }

    // 사각형 안 몇 점 중 가장 높은 땅 (물건 밑이 땅에 묻히지 않게)
    private float HighestLocalGround(Transform tent, float x0, float z0, float x1, float z1, float step)
    {
        float highest = float.MinValue;
        for (float x = x0; x <= x1 + 0.001f; x += Mathf.Max(step, 0.05f))
        {
            for (float z = z0; z <= z1 + 0.001f; z += Mathf.Max(step, 0.05f))
            {
                highest = Mathf.Max(highest, LocalGround(tent, x, z));
            }
        }
        return highest;
    }

    // 천막 바닥 깔개: 땅 모양을 따라 휘는 격자(20cm 칸) + 가장자리 두께. 땅보다 1.5cm 위에 뜬다.
    // 윗면만 있으면 비스듬히 볼 때 가장자리가 종이처럼 보여서, 둘레에 1cm 옆면을 두르고 땅 속까지 내린다.
    private Mesh BuildGroundSheetMesh(Transform tent, float halfWidth, float halfLength)
    {
        const float cell = 0.2f;
        const float lift = 0.015f;
        int nx = Mathf.Max(2, Mathf.CeilToInt(halfWidth * 2f / cell));
        int nz = Mathf.Max(2, Mathf.CeilToInt(halfLength * 2f / cell));
        var vertices = new System.Collections.Generic.List<Vector3>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        var triangles = new System.Collections.Generic.List<int>();
        Vector3[,] top = new Vector3[nx + 1, nz + 1];
        for (int i = 0; i <= nx; i++)
        {
            for (int k = 0; k <= nz; k++)
            {
                float x = Mathf.Lerp(-halfWidth, halfWidth, (float)i / nx);
                float z = Mathf.Lerp(-halfLength, halfLength, (float)k / nz);
                top[i, k] = new Vector3(x, LocalGround(tent, x, z) + lift, z);
            }
        }
        for (int i = 0; i < nx; i++)
        {
            for (int k = 0; k < nz; k++)
            {
                PassageMouthBuilder.AddQuadFacing(vertices, uvs, triangles, top[i, k], top[i + 1, k], top[i + 1, k + 1], top[i, k + 1], Vector3.up);
            }
        }
        // 둘레 옆면: 윗면 가장자리에서 땅 속 3cm까지
        Vector3 down = Vector3.down * (lift + 0.03f);
        for (int i = 0; i < nx; i++)
        {
            PassageMouthBuilder.AddQuadFacing(vertices, uvs, triangles, top[i, 0], top[i + 1, 0], top[i + 1, 0] + down, top[i, 0] + down, Vector3.back);
            PassageMouthBuilder.AddQuadFacing(vertices, uvs, triangles, top[i, nz], top[i + 1, nz], top[i + 1, nz] + down, top[i, nz] + down, Vector3.forward);
        }
        for (int k = 0; k < nz; k++)
        {
            PassageMouthBuilder.AddQuadFacing(vertices, uvs, triangles, top[0, k], top[0, k + 1], top[0, k + 1] + down, top[0, k] + down, Vector3.left);
            PassageMouthBuilder.AddQuadFacing(vertices, uvs, triangles, top[nx, k], top[nx, k + 1], top[nx, k + 1] + down, top[nx, k] + down, Vector3.right);
        }
        Vector3 worldPos = tent.position;
        Mesh mesh = new Mesh { name = "TentGroundSheet_" + Mathf.RoundToInt(worldPos.x) + "_" + Mathf.RoundToInt(worldPos.z) };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return EditorAssetUtility.SaveOrLoadMesh(ProceduralMeshLibrary.MeshFolder, mesh);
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
        float ground = heightAt(position.x, position.y);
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

        // 장작·숯·불꽃·불티·연기·불빛은 봉화와 같은 FireBuilder가 만든다 (예전엔 빛나는 덩어리 하나뿐이었다)
        FireBuilder.BuildFire(fire.transform, Vector3.zero, 1f, materials, 2.2f, 7f);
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
        float ground = heightAt(position.x, position.y);
        // 널빤지 틈·모서리 각목·쇠 띠가 있는 상자 (예전엔 맨 정육면체였다 — 테스트 지적)
        CampPropBuilder.BuildCrate(parent, new Vector3(position.x, ground + stackHeight, position.y), size, yaw, materials);
    }

    private void BuildFlag(Transform parent, Vector2 position)
    {
        float ground = heightAt(position.x, position.y);
        GameObject flag = new GameObject("CrewFlag");
        flag.transform.SetParent(parent, false);
        flag.transform.position = new Vector3(position.x, ground, position.y);

        // 깃대 3m 중 0.5m는 땅속
        CreateWoodPole(flag.transform, new Vector3(0f, 1.0f, 0f), 3f, 0.05f, "FlagPole");

        // 천: 처지고 물결치며 끝이 해진 원정대 깃발 (예전엔 납작한 빨간 상자였다 — 테스트 지적).
        // 깃대 꼭대기 바로 아래에 윗변을 묶고, 묶은 자리에 밧줄 고리 두 개를 둔다.
        float poleTop = 2.5f;
        CampPropBuilder.BuildBanner(flag.transform, "Cloth", new Vector3(0.05f, poleTop - 0.08f, 0f), 0.95f, 0.6f, materials.flagCloth, 61);
        CreateLocalRope(flag.transform, new Vector3(-0.05f, poleTop - 0.1f, 0f), new Vector3(0.08f, poleTop - 0.1f, 0f), 0.018f);
        CreateLocalRope(flag.transform, new Vector3(-0.05f, poleTop - 0.62f, 0f), new Vector3(0.08f, poleTop - 0.66f, 0f), 0.018f);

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

    // ---------------------------------------------------------------- 모이는 자리

    // 통나무 의자 8개: 불을 둘러싸게 접선 방향으로 눕히고, 반쯤 땅에 묻어 구르지 않게 한다 (접지).
    // 충돌체(캡슐)는 남긴다: 통나무를 뚫고 지나가면 이상하다. 높이가 낮아(약 0.3m) 걸어서 넘을 수 있다.
    private void BuildSeats(Transform parent, Vector2 fire)
    {
        Transform seats = new GameObject("Seats").transform;
        seats.SetParent(parent, false);
        for (int i = 0; i < SeatCount; i++)
        {
            float angle = i * Mathf.PI * 2f / SeatCount + 0.2f;
            Vector2 seat = fire + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * SeatRadius;
            float ground = heightAt(seat.x, seat.y);
            Vector3 center = new Vector3(seat.x, ground + 0.12f, seat.y);
            // 접선 방향 = 반지름 방향을 90도 돌린 것
            Vector3 along = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 0.52f;
            // 껍질·나이테 단면·벗겨진 자리·잔가지 밑동이 있는 통나무 (LogBuilder, 디테일 원칙)
            GameObject log = LogBuilder.Build(seats, "SeatLog_" + (i + 1), center - along, center + along, 0.19f, materials, i);
            LogBuilder.AddSolidCapsule(log, along.magnitude * 2f, 0.19f);
        }
    }

    // 투표 돌판: 무릎 위 높이의 납작한 선돌. 앞에 조약돌 8개(한 사람에 하나)를 놓는다.
    // 투표 기능 자체는 나중(신기루 모드, 4명 이상)에 붙인다. 지금은 자리와 모양만.
    private void BuildVoteStone(Transform parent, Vector2 position)
    {
        float ground = heightAt(position.x, position.y);
        GameObject vote = new GameObject("VoteStone");
        vote.transform.SetParent(parent, false);
        vote.transform.position = new Vector3(position.x, ground, position.y);
        vote.transform.rotation = Quaternion.Euler(0f, 35f, 0f);

        // 돌판: 땅에 20cm 박힌 다듬은 선돌. 모서리를 둥글게 깎고(상자처럼 보이지 않게), 앞면에 원정대 가면 문양과
        // 투표 눈금(한 사람에 하나, 8줄)을 새겼다. 윗면에는 이끼가 얹혀 오래된 돌로 보인다 (디테일 원칙).
        Mesh slabMesh = ProceduralMeshLibrary.GetRoundedBox("RBox_VoteSlab", new Vector3(0.75f, 1.1f, 0.22f), 0.06f, 3);
        GameObject slab = NatureDecorator.CreateMeshObject("Slab", vote.transform, slabMesh, materials.boulderMoss,
            new Vector3(0f, 0.45f, 0f), Quaternion.Euler(4f, 0f, 2f), Vector3.one, local: true);
        slab.AddComponent<BoxCollider>().size = new Vector3(0.75f, 1.1f, 0.22f); // 무릎 넘는 단단한 돌
        Transform face = slab.transform;
        // 가면 문양: 둥근 테 + 짝짝이 눈 두 개 (새긴 홈 = 어두운 색, 앞면에서 1mm 들어감)
        Mesh carveRing = ProceduralMeshLibrary.GetTorus("Torus_VoteMask", 0.13f, 0.012f, 24, 4);
        NatureDecorator.CreateMeshObject("CarvedMask", face, carveRing, materials.trapHole, new Vector3(0f, 0.22f, 0.108f),
            Quaternion.identity, new Vector3(1f, 1.1f, 0.5f), local: true);
        Mesh carveDot = ProceduralMeshLibrary.GetRoundedBox("RBox_VoteEye", new Vector3(0.05f, 0.04f, 0.01f), 0.012f, 1);
        NatureDecorator.CreateMeshObject("CarvedEye", face, carveDot, materials.trapHole, new Vector3(-0.045f, 0.24f, 0.107f),
            Quaternion.identity, Vector3.one * 1.2f, local: true);
        NatureDecorator.CreateMeshObject("CarvedEye", face, carveDot, materials.trapHole, new Vector3(0.05f, 0.235f, 0.107f),
            Quaternion.identity, Vector3.one * 0.85f, local: true);
        // 투표 눈금 8줄 (문양 아래)
        Mesh notch = ProceduralMeshLibrary.GetRoundedBox("RBox_VoteNotch", new Vector3(0.014f, 0.12f, 0.01f), 0.004f, 1);
        for (int n = 0; n < SeatCount; n++)
        {
            NatureDecorator.CreateMeshObject("CarvedNotch", face, notch, materials.trapHole,
                new Vector3(-0.21f + n * 0.06f, -0.08f, 0.107f), Quaternion.Euler(0f, 0f, (n % 2 == 0 ? 4f : -3f)), Vector3.one, local: true);
        }
        // 윗면 이끼 방석 (납작한 덩어리 두 개, 가장자리로 조금 흘러내림)
        Mesh moss = NatureMeshLibrary.GetLumpySphere("Lumpy_VoteMoss", 1, 0.12f, 61);
        NatureDecorator.CreateMeshObject("TopMoss", face, moss, materials.leavesOlive, new Vector3(-0.1f, 0.55f, 0f),
            Quaternion.Euler(0f, 20f, 0f), new Vector3(0.24f, 0.05f, 0.12f), local: true);
        NatureDecorator.CreateMeshObject("TopMoss", face, moss, materials.leavesOlive, new Vector3(0.2f, 0.54f, 0.03f),
            Quaternion.Euler(0f, -40f, 0f), new Vector3(0.12f, 0.04f, 0.09f), local: true);

        // 밑동을 괴는 돌 두 개
        for (int i = -1; i <= 1; i += 2)
        {
            float size = NextRange(0.18f, 0.24f);
            NatureDecorator.CreateMeshObject("BaseStone", vote.transform, stoneMesh, materials.boulder,
                new Vector3(i * 0.42f, size * 0.25f, NextRange(-0.1f, 0.1f)), Quaternion.Euler(0f, NextRange(0f, 360f), 0f),
                new Vector3(size * 1.3f, size, size * 1.1f), local: true);
        }

        // 조약돌 8개: 돌판 앞 바닥에 두 줄로
        for (int i = 0; i < SeatCount; i++)
        {
            Vector3 local = new Vector3(-0.3f + (i % 4) * 0.2f, 0.025f, 0.35f + (i / 4) * 0.2f);
            NatureDecorator.CreateMeshObject("Pebble", vote.transform, stoneMesh, materials.boulder,
                local, Quaternion.Euler(0f, i * 47f, 0f), new Vector3(0.07f, 0.045f, 0.06f), local: true);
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
