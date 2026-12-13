// =============================================================================
// FallenExplorerRemainsBuilder.cs  (에디터 전용)
// 역할: "신기루 협곡을 탐험하러 왔다가 죽은 모험가의 유품" 모양을 만든다.
//       떨어진 돈(옛 동전, 탐험가 주머니)이 아무 데나 놓여 있으면 어색하다는 테스트 지적(2026-12-13) 때문에,
//       돈이 "누가 왜 거기 두고 갔는지" 보이게 한다. 뼈나 시신은 두지 않는다 (파스텔 톤, 무섭지 않게).
//         유품 A (무너진 배낭) : 찢어져 주저앉은 배낭 + 풀어진 담요 말이 + 부서진 등불 + 모래에 반쯤 덮인 모자
//         유품 B (돌무덤)      : 동료가 쌓아 준 작은 돌무덤 + 꽂힌 지팡이 끝에 걸린 모자와 찢어진 천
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
    // ------------------------------------------------------------ 유품 A: 무너진 배낭

    /// <summary>유품 A의 받침(주워 가도 남는 물건)을 setting 아래에 만든다. 동전은 LootShapeBuilder가 visual에 만든다.</summary>
    public static void BuildCollapsedPack(Transform setting, TestMapMaterials m)
    {
        // 주저앉은 배낭: 납작하게 눌린 둥근 상자 (등을 땅에 대고 옆으로 기울어 누웠다)
        Mesh pack = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsPack", new Vector3(0.26f, 0.11f, 0.32f), 0.035f, 3);
        Place(setting, "RemainsPack", pack, m.tentCanvas, new Vector3(0f, 0.052f, -0.1f), new Vector3(0f, 15f, 4f), Vector3.one);
        // 열린 덮개: 가죽 덮개가 앞으로 젖혀져 입구가 보인다 (동전이 여기서 쏟아졌다)
        Mesh flap = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsFlap", new Vector3(0.24f, 0.018f, 0.14f), 0.008f, 2);
        Place(setting, "RemainsFlap", flap, m.plankDark, new Vector3(0.015f, 0.085f, 0.07f), new Vector3(-28f, 15f, 4f), Vector3.one);
        // 어깨끈 둘: 한쪽은 끊겨 땅에 길게 끌린다
        Mesh strap = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsStrap", new Vector3(0.022f, 0.008f, 0.3f), 0.003f, 1);
        Place(setting, "RemainsStrap", strap, m.plankDark, new Vector3(-0.06f, 0.006f, -0.34f), new Vector3(0f, -12f, 0f), Vector3.one);
        Place(setting, "RemainsStrap", strap, m.plankDark, new Vector3(0.1f, 0.006f, -0.3f), new Vector3(0f, 30f, 0f), Vector3.one * 0.7f);
        // 풀어진 담요 말이: 배낭 옆에 굴러 나온 둥근 천 뭉치 (옆으로 눕힌 원기둥)
        Mesh roll = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsBedroll", 0.05f, 0.05f, 0.3f, 10);
        Place(setting, "RemainsBedroll", roll, m.flagCloth, new Vector3(-0.2f, 0.05f, -0.06f), new Vector3(0f, 10f, 90f), Vector3.one);
        // 배낭에서 흘러나온 찢어진 천 (납작하게 깔린다)
        CampPropBuilder.BuildClothSheet(setting, "RemainsTornCloth", new Vector3(0.1f, 0.01f, -0.28f),
            Quaternion.Euler(0f, 35f, 0f), 0.2f, 0.16f, 0f, m.tentCanvas, 61);
        // 부서진 등불: 옆으로 쓰러진 어두운 통 + 찌그러진 손잡이 고리 (유리는 깨져 없다)
        Mesh lanternBody = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsLantern", 0.036f, 0.032f, 0.11f, 10);
        Place(setting, "RemainsLantern", lanternBody, m.plankDark, new Vector3(-0.14f, 0.038f, 0.14f), new Vector3(0f, 25f, 86f), Vector3.one);
        Mesh lanternRing = ProceduralMeshLibrary.GetTorus("Torus_RemainsLanternRing", 0.03f, 0.004f, 12, 4);
        Place(setting, "RemainsLanternRing", lanternRing, m.plankDark, new Vector3(-0.2f, 0.05f, 0.16f), new Vector3(70f, 25f, 20f), Vector3.one);
        // 모래에 반쯤 덮인 모자: 넓은 챙 + 낮은 머리통 + 챙을 덮은 모래 한 줌
        BuildHat(setting, "RemainsHat", new Vector3(0.21f, 0.0f, -0.2f), new Vector3(6f, 40f, -5f), m);
        Mesh drift = NatureMeshLibrary.GetLumpySphere("Lumpy_RemainsDrift", 1, 0.1f, 5);
        Place(setting, "RemainsSandDrift", drift, m.path, new Vector3(0.27f, 0.0f, -0.24f), new Vector3(0f, 20f, 0f), new Vector3(0.1f, 0.03f, 0.08f));
    }

    // ------------------------------------------------------------ 유품 B: 돌무덤

    /// <summary>유품 B의 받침: 돌무덤 + 꽂힌 지팡이 + 걸린 모자. 주머니는 LootShapeBuilder가 visual에 만든다.</summary>
    public static void BuildCairn(Transform setting, TestMapMaterials m)
    {
        // 돌무덤: 아래 셋 + 가운데 둘 + 맨 위 하나. 아래 돌은 땅에 묻혀(높이의 40%) 놓여 있다
        Mesh stone = NatureMeshLibrary.GetLumpySphere("Lumpy_RemainsCairnStone", 1, 0.14f, 33);
        Vector3 center = new Vector3(0f, 0f, -0.12f);
        Place(setting, "RemainsCairnStone", stone, m.boulder, center + new Vector3(-0.1f, 0.03f, 0.03f), new Vector3(0f, 20f, 0f), new Vector3(0.1f, 0.065f, 0.085f));
        Place(setting, "RemainsCairnStone", stone, m.boulder, center + new Vector3(0.1f, 0.03f, 0.0f), new Vector3(0f, 80f, 0f), new Vector3(0.09f, 0.06f, 0.1f));
        Place(setting, "RemainsCairnStone", stone, m.boulder, center + new Vector3(0.0f, 0.03f, -0.1f), new Vector3(0f, 140f, 0f), new Vector3(0.11f, 0.065f, 0.09f));
        Place(setting, "RemainsCairnStone", stone, m.boulder, center + new Vector3(-0.03f, 0.1f, -0.02f), new Vector3(0f, 50f, 0f), new Vector3(0.09f, 0.055f, 0.08f));
        Place(setting, "RemainsCairnStone", stone, m.boulder, center + new Vector3(0.05f, 0.095f, -0.05f), new Vector3(0f, 110f, 0f), new Vector3(0.07f, 0.05f, 0.07f));
        Place(setting, "RemainsCairnStone", stone, m.boulder, center + new Vector3(0.0f, 0.15f, -0.03f), new Vector3(0f, 10f, 0f), new Vector3(0.06f, 0.045f, 0.055f));
        // 돌 사이에 꽂힌 지팡이: 바닥이 돌무덤 속에 박혀 있고 살짝 기울었다 (길이 0.55)
        Mesh stick = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsStaff", 0.016f, 0.011f, 0.55f, 7);
        Vector3 staffBase = center + new Vector3(0.0f, 0.02f, -0.05f);
        Place(setting, "RemainsStaff", stick, m.bark, staffBase, new Vector3(-6f, 0f, 9f), Vector3.one);
        // 지팡이 끝에 걸린 모자와 바람에 찢긴 천 (지팡이 끝 = 밑에서 약 0.54 위, 기울기만큼 옆으로 이동)
        Vector3 staffTop = staffBase + Quaternion.Euler(-6f, 0f, 9f) * new Vector3(0f, 0.5f, 0f);
        BuildHat(setting, "RemainsHat", staffTop + new Vector3(0f, 0.0f, 0f), new Vector3(14f, 0f, 9f), m);
        CampPropBuilder.BuildClothSheet(setting, "RemainsStaffCloth", staffTop + new Vector3(0.03f, -0.06f, 0f),
            Quaternion.Euler(80f, 90f, 0f), 0.06f, 0.16f, 0f, m.flagCloth, 71);
        // 무덤 앞 땅에 떨어진 작은 돌 둘 (쌓다 남은 돌)
        Mesh pebble = NatureMeshLibrary.GetLumpySphere("Lumpy_RemainsPebble", 1, 0.12f, 7);
        Place(setting, "RemainsPebble", pebble, m.boulder, new Vector3(-0.14f, 0.0f, 0.05f), Vector3.zero, new Vector3(0.035f, 0.022f, 0.03f));
        Place(setting, "RemainsPebble", pebble, m.boulder, new Vector3(0.16f, 0.0f, 0.0f), new Vector3(0f, 60f, 0f), new Vector3(0.028f, 0.018f, 0.03f));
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
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_A", 1, 0.16f, 21);

        // 큰 바위(등 뒤), 왼쪽 중간 바위, 오른쪽 낮은 바위. 호를 그려 유품을 반쯤 감싼다 (정면은 열려 있다)
        AddShelterRock(site, rock, m, origin, groundAt, -forward * 1.75f, new Vector3(1.2f, 0.95f, 1.0f), 10f);
        AddShelterRock(site, rock, m, origin, groundAt, -forward * 1.0f - right * 1.75f, new Vector3(0.85f, 0.7f, 0.8f), 75f);
        AddShelterRock(site, rock, m, origin, groundAt, -forward * 0.85f + right * 1.7f, new Vector3(0.65f, 0.5f, 0.6f), 140f);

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
