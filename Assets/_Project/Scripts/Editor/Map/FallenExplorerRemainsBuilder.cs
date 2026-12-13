// =============================================================================
// FallenExplorerRemainsBuilder.cs  (에디터 전용)
// 역할: "신기루 협곡을 탐험하러 왔다가 죽은 모험가의 유품" 모양을 만든다.
//       떨어진 돈(옛 동전, 탐험가 주머니)이 아무 데나 놓여 있으면 어색하다는 테스트 지적(2026-12-13) 때문에,
//       돈이 "누가 왜 거기 두고 갔는지" 보이게 한다. 뼈나 시신은 두지 않는다 (파스텔 톤, 무섭지 않게).
//         유품 A (찢겨 흩어진 배낭) : 주저앉은 배낭, 풀려 나간 담요, 굴러가 찌그러진 등불, 날아가 모래에 묻힌 모자
//         유품 B (흩어진 소지품)    : 모래에 반쯤 묻힌 주머니 둘레에 부러진 지팡이, 벗겨진 장화, 뚜껑 빠진 물통, 찢어진 천
//       "회수해 줄 동료가 없었다"는 설정이라 정돈하지 않는다: 누가 세운 무덤·걸어 둔 모자는 쓰지 않고, 흩어지고 묻힌 모양이다.
//       그리고 유품이 놓일 자리 둘레를 바꾼다 (BuildShelter): 뒤쪽에 바위 셋 + 바람이 쌓은 모래 한 무더기.
//       "바람을 피해 쓰러진 자리"로 읽혀서, 길 한가운데 돈 항아리가 놓인 것 같은 어색함이 없어진다.
// 붙이는 곳: 어디에도 붙이지 않는다. LootShapeBuilder(유품 모양)와 맵 빌더(둘레 바위)가 불러 쓴다.
//
// 방향 약속: 유품의 앞(+Z)이 길 쪽이다. 맵 빌더가 보물 방향을 길 쪽으로 돌려 놓는다.
// 크기 약속: 여기서 만드는 숫자는 보물 크기 배율(LootHoldInfo, 약 2.2배) 적용 전이다. 배율이 곱해져 실제 크기가 된다.
// 성능: 메시는 이름으로 캐싱되어 같은 모양은 한 번만 만든다. 바위 셋은 정적(Static)으로 표시해 묶어 그린다.
// =============================================================================
using System;
using UnityEngine;

public static class FallenExplorerRemainsBuilder
{
    // ------------------------------------------------------------ 유품 A: 찢겨 흩어진 배낭

    /// <summary>
    /// 유품 A의 받침(주워 가도 남는 물건)을 setting 아래에 만든다. 동전은 LootShapeBuilder가 visual에 만든다.
    /// 2026-12-13 사용자 지적: "유품이 남아 있다는 건 회수해 줄 동료가 없었다는 거야. 물건들이 너무 정돈돼 있어."
    /// → 줄 세우지 않는다. 쓰러지며 쏟아지고, 바람에 날리고, 짐승이 끌고 가고, 모래에 반쯤 묻힌 모양이다.
    ///   물건마다 크게 기울이고(눕고 엎어지고), 서로 0.2~0.7(실제 약 0.5~1.5m) 떨어뜨리고, 땅에 일부러 조금 묻는다.
    /// </summary>
    public static void BuildCollapsedPack(Transform setting, TestMapMaterials m)
    {
        // 배낭: 한쪽으로 크게 기울어 주저앉았다 (옆구리가 땅에 파묻힘). 덮개는 찢겨 떨어져 나갔다
        Mesh pack = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsPack", new Vector3(0.26f, 0.11f, 0.32f), 0.035f, 3);
        Place(setting, "RemainsPack", pack, m.tentCanvas, new Vector3(0f, 0.04f, -0.1f), new Vector3(24f, 15f, 30f), Vector3.one);
        Mesh flap = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsFlap", new Vector3(0.24f, 0.018f, 0.14f), 0.008f, 2);
        Place(setting, "RemainsFlap", flap, m.plankDark, new Vector3(0.24f, 0.012f, 0.1f), new Vector3(0f, -50f, 6f), Vector3.one);
        // 어깨끈: 한쪽은 길게 끌려 나가 꺾였고, 한쪽은 배낭 밑에 깔렸다
        Mesh strap = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsStrap", new Vector3(0.022f, 0.008f, 0.3f), 0.003f, 1);
        Place(setting, "RemainsStrap", strap, m.plankDark, new Vector3(-0.1f, 0.006f, -0.34f), new Vector3(0f, -18f, 0f), Vector3.one);
        Place(setting, "RemainsStrap", strap, m.plankDark, new Vector3(-0.22f, 0.006f, -0.58f), new Vector3(0f, 32f, 0f), Vector3.one * 0.6f);
        Place(setting, "RemainsStrap", strap, m.plankDark, new Vector3(0.1f, 0.004f, -0.2f), new Vector3(0f, 80f, 5f), Vector3.one * 0.5f);
        // 담요 말이: 풀려서 반쯤 펼쳐진 천 + 굴러 나가 비스듬히 박힌 말이
        CampPropBuilder.BuildClothSheet(setting, "RemainsBedrollCloth", new Vector3(-0.28f, 0.008f, 0.02f),
            Quaternion.Euler(0f, 70f, 0f), 0.26f, 0.38f, 0f, m.flagCloth, 63);
        Mesh roll = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsBedroll", 0.05f, 0.05f, 0.3f, 10);
        Place(setting, "RemainsBedroll", roll, m.flagCloth, new Vector3(-0.5f, 0.03f, -0.2f), new Vector3(8f, 55f, 82f), Vector3.one);
        // 찢어진 천 조각 (배낭에서 뜯겨 날려 갔다)
        CampPropBuilder.BuildClothSheet(setting, "RemainsTornCloth", new Vector3(0.12f, 0.008f, -0.52f),
            Quaternion.Euler(0f, 35f, 0f), 0.2f, 0.16f, 0f, m.tentCanvas, 61);
        // 부서진 등불: 멀리 굴러 가 찌그러졌고(눌린 통), 손잡이 고리는 따로 떨어졌다
        Mesh lanternBody = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsLantern", 0.036f, 0.032f, 0.11f, 10);
        Place(setting, "RemainsLantern", lanternBody, m.plankDark, new Vector3(-0.1f, 0.03f, 0.4f), new Vector3(10f, 25f, 78f), new Vector3(1f, 1f, 0.7f));
        Mesh lanternRing = ProceduralMeshLibrary.GetTorus("Torus_RemainsLanternRing", 0.03f, 0.004f, 12, 4);
        Place(setting, "RemainsLanternRing", lanternRing, m.plankDark, new Vector3(0.05f, 0.012f, 0.47f), new Vector3(75f, 25f, 20f), Vector3.one);
        // 양철 컵 하나: 옆으로 누워 모래에 박혔다
        Mesh cup = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsCup", 0.03f, 0.034f, 0.05f, 10);
        Place(setting, "RemainsCup", cup, m.plankDark, new Vector3(0.3f, 0.02f, -0.3f), new Vector3(0f, 40f, 88f), Vector3.one);
        // 바람에 날아간 모자: 배낭에서 멀리 떨어져 비스듬히 박혔고, 모래가 챙 반쯤 덮었다
        BuildHat(setting, "RemainsHat", new Vector3(0.52f, -0.005f, 0.05f), new Vector3(24f, 40f, -12f), m);
        Mesh drift = NatureMeshLibrary.GetLumpySphere("Lumpy_RemainsDrift", 1, 0.1f, 5);
        Place(setting, "RemainsSandDrift", drift, m.path, new Vector3(0.58f, -0.005f, 0.0f), new Vector3(0f, 20f, 0f), new Vector3(0.12f, 0.03f, 0.09f));
        Place(setting, "RemainsSandDrift", drift, m.path, new Vector3(0.02f, -0.01f, -0.22f), new Vector3(0f, 70f, 0f), new Vector3(0.16f, 0.04f, 0.1f));
    }

    // ------------------------------------------------------------ 유품 B: 흩어진 소지품

    /// <summary>
    /// 유품 B의 받침: 주머니 둘레에 흩어진 소지품. 부러진 지팡이 두 동강, 벗겨진 장화, 뚜껑 빠진 물통, 찢어진 천.
    /// 주머니(줍는 것)는 LootShapeBuilder가 visual에 만든다. 돌무덤·모자 지팡이처럼 누가 일부러 세운 모양은 쓰지 않는다
    /// (회수해 줄 동료가 없었다는 설정). 위치는 일부러 불규칙하다.
    /// </summary>
    public static void BuildScatteredGear(Transform setting, TestMapMaterials m)
    {
        Mesh drift = NatureMeshLibrary.GetLumpySphere("Lumpy_RemainsDrift", 1, 0.1f, 5);
        // 주머니 뒤쪽을 덮은 모래 무더기 (주머니가 바람에 반쯤 묻혔다)
        Place(setting, "RemainsSandDrift", drift, m.path, new Vector3(0.0f, -0.01f, -0.04f), new Vector3(0f, 35f, 0f), new Vector3(0.22f, 0.06f, 0.15f));
        // 부러진 지팡이 두 동강: 서로 멀리 떨어져 한쪽은 모래에 반쯤 박혔다 (부러진 끝은 거칠게 비스듬)
        Mesh stickLong = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsStaffA", 0.018f, 0.014f, 0.34f, 7);
        Place(setting, "RemainsStaffPiece", stickLong, m.bark, new Vector3(0.34f, 0.012f, -0.05f), new Vector3(4f, 62f, 86f), Vector3.one);
        Mesh stickShort = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsStaffB", 0.016f, 0.012f, 0.22f, 7);
        Place(setting, "RemainsStaffPiece", stickShort, m.bark, new Vector3(-0.3f, 0.008f, 0.3f), new Vector3(-8f, -25f, 80f), Vector3.one);
        // 벗겨진 장화: 옆으로 쓰러져 있고 발목 부분이 찌그러졌다
        Mesh foot = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsBootFoot", new Vector3(0.075f, 0.055f, 0.17f), 0.02f, 3);
        Place(setting, "RemainsBootFoot", foot, m.plankDark, new Vector3(-0.34f, 0.03f, -0.12f), new Vector3(6f, 35f, 74f), Vector3.one);
        Mesh shaft = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsBootShaft", 0.04f, 0.045f, 0.12f, 10);
        Place(setting, "RemainsBootShaft", shaft, m.plankDark, new Vector3(-0.3f, 0.034f, -0.03f), new Vector3(0f, 35f, 80f), new Vector3(1f, 1f, 0.8f));
        // 물통: 뚜껑이 빠져 따로 굴러갔다. 몸통은 눕고 한쪽이 눌렸다
        Mesh canteen = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsCanteen", 0.06f, 0.055f, 0.045f, 14);
        Place(setting, "RemainsCanteen", canteen, m.tentCanvas, new Vector3(0.05f, 0.05f, 0.42f), new Vector3(70f, 10f, 15f), new Vector3(1f, 1f, 0.9f));
        Mesh cap = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsCanteenCap", 0.02f, 0.02f, 0.02f, 8);
        Place(setting, "RemainsCanteenCap", cap, m.plankDark, new Vector3(0.3f, 0.01f, 0.3f), new Vector3(0f, 0f, 80f), Vector3.one);
        // 찢어진 천 조각 둘 (바람에 날려 서로 다른 방향으로)
        CampPropBuilder.BuildClothSheet(setting, "RemainsTornCloth", new Vector3(-0.1f, 0.006f, -0.4f),
            Quaternion.Euler(0f, 100f, 0f), 0.22f, 0.15f, 0f, m.flagCloth, 71);
        CampPropBuilder.BuildClothSheet(setting, "RemainsTornCloth", new Vector3(0.4f, 0.006f, 0.28f),
            Quaternion.Euler(0f, -30f, 0f), 0.14f, 0.1f, 0f, m.tentCanvas, 72);
    }

    // 넓은 챙 모자 하나. position = 챙 가운데 아래면, euler = 기울기. 챙이 얇고 넓어서 멀리서도 "모자"로 읽힌다.
    private static void BuildHat(Transform parent, string name, Vector3 position, Vector3 euler, TestMapMaterials m)
    {
        Transform hat = new GameObject(name).transform;
        hat.SetParent(parent, false);
        hat.localPosition = position;
        hat.localRotation = Quaternion.Euler(euler);
        Mesh brim = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsHatBrim", 0.14f, 0.135f, 0.012f, 14);
        Place(hat, "Brim", brim, m.plankDark, Vector3.zero, Vector3.zero, Vector3.one);
        Mesh crown = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsHatCrown", 0.068f, 0.055f, 0.07f, 12);
        Place(hat, "Crown", crown, m.plankDark, new Vector3(0f, 0.01f, 0f), Vector3.zero, Vector3.one);
        // 머리띠: 모자 머리통을 두른 밝은 끈 (모자라는 단서)
        Mesh band = ProceduralMeshLibrary.GetTorus("Torus_RemainsHatBand", 0.066f, 0.006f, 14, 4);
        Place(hat, "Band", band, m.flagCloth, new Vector3(0f, 0.03f, 0f), new Vector3(90f, 0f, 0f), Vector3.one);
    }

    // ------------------------------------------------------------ 둘레: 바람을 피한 자리

    /// <summary>
    /// 유품 둘레를 바꾼다: 길 반대쪽(뒤)에 바위 셋을 기대어 놓고, 바위 밑에 바람이 쌓은 모래를 둔다.
    /// groundAt = 2D 위치의 땅 높이를 돌려주는 함수 (맵마다 땅 공식이 달라서 받는다).
    /// forwardYaw = 유품이 바라보는(길 쪽) 방향(도). 바위는 반대쪽에 선다.
    /// 반환: 만든 묶음(RemainsSite). 바위는 단단하다 (캐릭터가 통과하지 못한다).
    /// </summary>
    public static Transform BuildShelter(Transform parent, Vector3 center, float forwardYaw,
        Func<Vector2, float> groundAt, TestMapMaterials m)
    {
        Transform site = new GameObject("RemainsSite").transform;
        site.SetParent(parent, false);
        float yawRad = forwardYaw * Mathf.Deg2Rad;
        Vector2 forward = new Vector2(Mathf.Sin(yawRad), Mathf.Cos(yawRad));
        Vector2 right = new Vector2(forward.y, -forward.x);
        Vector2 origin = new Vector2(center.x, center.z);
        // 바위 셋은 모양이 다 다르다 (2026-12-13 사용자: "구조물이 너무 일정한 것도 이상해"). 울퉁불퉁한 정도와 씨앗을 달리한
        // 세 메시(큰 둥근 것, 각진 것, 납작한 것)를 쓰고, 크기·기울기도 제각각이다. 메시는 이름으로 캐싱되어 한 번만 만든다.
        Mesh rockRound = NatureMeshLibrary.GetLumpySphere("Lumpy_RemainsRockRound", 1, 0.12f, 21);
        Mesh rockAngular = NatureMeshLibrary.GetLumpySphere("Lumpy_RemainsRockAngular", 1, 0.3f, 47);
        Mesh rockFlat = NatureMeshLibrary.GetLumpySphere("Lumpy_RemainsRockFlat", 1, 0.2f, 83);

        // 큰 바위(등 뒤), 왼쪽 중간 바위, 오른쪽 낮은 바위. 호를 그려 유품을 반쯤 감싼다 (정면은 열려 있다)
        AddShelterRock(site, rockRound, m, origin, groundAt, -forward * 1.75f, new Vector3(1.2f, 0.95f, 1.0f), 10f);
        AddShelterRock(site, rockAngular, m, origin, groundAt, -forward * 1.0f - right * 1.75f, new Vector3(0.8f, 0.78f, 0.7f), 75f);
        AddShelterRock(site, rockFlat, m, origin, groundAt, -forward * 0.85f + right * 1.7f, new Vector3(0.85f, 0.4f, 0.55f), 140f);

        // 바람이 바위 밑에 쌓은 모래 한 무더기 (유품의 뒤쪽 가장자리를 덮는다). 납작해서 걸려 넘어지지 않는다.
        Mesh drift = NatureMeshLibrary.GetLumpySphere("Lumpy_RemainsWindDrift", 1, 0.08f, 12);
        Vector2 driftPosition = origin - forward * 0.95f;
        float driftY = groundAt(driftPosition);
        GameObject driftObject = NatureDecorator.CreateMeshObject("RemainsWindDrift", site, drift, m.path,
            new Vector3(driftPosition.x, driftY - 0.02f, driftPosition.y), Quaternion.Euler(0f, forwardYaw, 0f),
            new Vector3(1.3f, 0.14f, 0.8f));
        NatureDecorator.MarkStatic(driftObject);
        return site;
    }

    /// <summary>
    /// 땅에 놓인 원석 곁에 바위를 하나 기대어 둔다 (2026-12-13 테스트 지적: 길 한가운데 홀로 서 있는 보물이 뜬금없다).
    /// 원석은 바위 틈에서 자란 결정이라, 길 쪽을 보고 선 결정 곁(뒤쪽 옆)에 큰 바위 하나 + 작은 돌 하나를 둔다.
    /// </summary>
    public static Transform BuildRockBeside(Transform parent, Vector3 center, float forwardYaw,
        Func<Vector2, float> groundAt, TestMapMaterials m)
    {
        Transform site = new GameObject("GemRockSite").transform;
        site.SetParent(parent, false);
        float yawRad = forwardYaw * Mathf.Deg2Rad;
        Vector2 forward = new Vector2(Mathf.Sin(yawRad), Mathf.Cos(yawRad));
        Vector2 right = new Vector2(forward.y, -forward.x);
        Vector2 origin = new Vector2(center.x, center.z);
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_A", 1, 0.16f, 21);
        AddShelterRock(site, rock, m, origin, groundAt, -forward * 1.15f + right * 0.55f, new Vector3(0.85f, 0.65f, 0.8f), 40f);
        AddShelterRock(site, rock, m, origin, groundAt, -forward * 0.55f + right * 1.35f, new Vector3(0.38f, 0.28f, 0.36f), 110f);
        return site;
    }

    private static void AddShelterRock(Transform site, Mesh rock, TestMapMaterials m, Vector2 origin,
        Func<Vector2, float> groundAt, Vector2 offset, Vector3 radii, float yaw)
    {
        Vector2 p = origin + offset;
        float groundY = groundAt(p);
        // 높이의 25%를 땅에 묻는다: 바위가 땅에서 자란 것처럼 붙어 보이고, 공중에 뜨지 않는다 (CLAUDE.md 11번)
        float centerY = groundY + radii.y * 0.45f;
        GameObject go = NatureDecorator.CreateMeshObject("ShelterRock", site, rock, m.cliffRock,
            new Vector3(p.x, centerY, p.y), Quaternion.Euler(0f, yaw, 0f), radii);
        NatureDecorator.AddSolidCollider(go);
        NatureDecorator.MarkStatic(go);
    }

    private static GameObject Place(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition, Vector3 localEuler, Vector3 scale)
    {
        return NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, Quaternion.Euler(localEuler), scale, local: true);
    }
}
