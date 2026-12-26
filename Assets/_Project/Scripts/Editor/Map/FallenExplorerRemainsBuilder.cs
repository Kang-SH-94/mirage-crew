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
    [System.Obsolete("BuildVaried를 쓴다 (자리마다 다른 유품)")]
    public static void BuildCollapsedPack(Transform setting, TestMapMaterials m)
    {
        // 2026-12-13 테스트 지적: "유품이 모자 말고는 뭐가 떨어져 있는지 구분이 안 돼, 조금 오래된 물건이라는 표현과 질감을 넣어줘".
        // → ① 오래돼 닳은 재질 (바랜 천, 마른 가죽, 녹슨 쇠, 삭은 나무)
        //   ② 한눈에 읽히는 부품 (배낭: 덮개·앞주머니·버클·묶은 담요, 등불: 뚜껑·바닥·손잡이, 컵: 손잡이)
        //   ③ 바닥에 파묻히지 않게 마지막에 GroundParts로 물건마다 바닥에 앉힌다 (돌바닥 던전에서 반쯤 묻혀 보였다).
        Material canvas = WornCanvas();
        Material leather = WornLeather();
        Material metal = RustyMetal();
        Material wood = OldWood();
        Material cloth = FadedCloth();

        // 배낭: 한쪽으로 주저앉았다 (기울기는 12° 안: 더 기울이면 한 모서리로 서 있는 것처럼 보인다)
        Transform pack = NewGroup("RemainsPack", setting, new Vector3(0f, 0.06f, -0.1f), new Vector3(5f, 15f, 10f));
        Mesh body = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsPack", new Vector3(0.28f, 0.13f, 0.34f), 0.04f, 3);
        Place(pack, "PackBody", body, canvas, Vector3.zero, Vector3.zero, Vector3.one);
        // 앞주머니와 덧댄 가죽 조각, 버클 (배낭으로 읽히는 단서)
        Mesh pocket = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsPackPocket", new Vector3(0.2f, 0.09f, 0.05f), 0.02f, 2);
        Place(pack, "PackPocket", pocket, leather, new Vector3(0f, -0.005f, 0.185f), Vector3.zero, Vector3.one);
        Mesh patch = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsPackPatch", new Vector3(0.09f, 0.012f, 0.07f), 0.004f, 1);
        Place(pack, "PackPatch", patch, cloth, new Vector3(0.07f, 0.068f, -0.06f), new Vector3(0f, 20f, 0f), Vector3.one);
        Mesh buckle = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsBuckle", new Vector3(0.028f, 0.02f, 0.012f), 0.003f, 1);
        Place(pack, "PackBuckle", buckle, metal, new Vector3(-0.045f, 0.0f, 0.215f), Vector3.zero, Vector3.one);
        Place(pack, "PackBuckle", buckle, metal, new Vector3(0.045f, 0.0f, 0.215f), Vector3.zero, Vector3.one);
        // 배낭 위에 묶었던 담요 말이: 끈이 풀려 한쪽으로 흘러내렸다
        Mesh bedroll = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsPackRoll", 0.05f, 0.05f, 0.3f, 10);
        Place(pack, "PackRoll", bedroll, cloth, new Vector3(0.13f, 0.09f, 0f), new Vector3(0f, 0f, 90f), Vector3.one);
        // 덮개: 찢겨 떨어져 나가 배낭 옆에 뒤집혀 있다
        Mesh flap = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsFlap", new Vector3(0.24f, 0.018f, 0.14f), 0.008f, 2);
        Place(setting, "RemainsFlap", flap, leather, new Vector3(0.26f, 0.012f, 0.1f), new Vector3(0f, -50f, 4f), Vector3.one);
        // 어깨끈: 한쪽은 길게 끌려 나가 꺾였고, 한쪽은 배낭 밑에 깔렸다
        Mesh strap = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsStrap", new Vector3(0.022f, 0.008f, 0.3f), 0.003f, 1);
        Place(setting, "RemainsStrap", strap, leather, new Vector3(-0.1f, 0.006f, -0.34f), new Vector3(0f, -18f, 0f), Vector3.one);
        Place(setting, "RemainsStrap", strap, leather, new Vector3(-0.22f, 0.006f, -0.58f), new Vector3(0f, 32f, 0f), Vector3.one * 0.6f);
        // 풀려 나간 담요: 반쯤 펼쳐진 천
        CampPropBuilder.BuildClothSheet(setting, "RemainsBedrollCloth", new Vector3(-0.3f, 0.008f, 0.02f),
            Quaternion.Euler(0f, 70f, 0f), 0.26f, 0.38f, 0f, cloth, 63);
        // 찢어진 천 조각 (배낭에서 뜯겨 날려 갔다)
        CampPropBuilder.BuildClothSheet(setting, "RemainsTornCloth", new Vector3(0.12f, 0.008f, -0.52f),
            Quaternion.Euler(0f, 35f, 0f), 0.2f, 0.16f, 0f, canvas, 61);
        // 부서진 등불: 통은 눌려 찌그러졌고, 뚜껑·바닥판이 보이며, 손잡이 고리는 따로 떨어졌다
        Transform lantern = NewGroup("RemainsLantern", setting, new Vector3(-0.1f, 0.04f, 0.4f), new Vector3(0f, 25f, 82f));
        Mesh lanternBody = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsLantern", 0.036f, 0.032f, 0.11f, 10);
        Place(lantern, "LanternBody", lanternBody, metal, Vector3.zero, Vector3.zero, new Vector3(1f, 1f, 0.75f));
        Mesh lanternPlate = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsLanternPlate", 0.042f, 0.042f, 0.012f, 10);
        Place(lantern, "LanternBase", lanternPlate, metal, new Vector3(0f, -0.008f, 0f), Vector3.zero, new Vector3(1f, 1f, 0.75f));
        Place(lantern, "LanternCap", lanternPlate, metal, new Vector3(0f, 0.108f, 0f), Vector3.zero, new Vector3(0.9f, 1f, 0.7f));
        Mesh lanternRing = ProceduralMeshLibrary.GetTorus("Torus_RemainsLanternRing", 0.03f, 0.004f, 12, 4);
        Place(setting, "RemainsLanternRing", lanternRing, metal, new Vector3(0.05f, 0.012f, 0.47f), new Vector3(75f, 25f, 20f), Vector3.one);
        // 양철 컵: 옆으로 누웠고 손잡이가 달려 있다
        Transform cupGroup = NewGroup("RemainsCup", setting, new Vector3(0.3f, 0.03f, -0.3f), new Vector3(0f, 40f, 88f));
        Mesh cup = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsCup", 0.03f, 0.034f, 0.05f, 10);
        Place(cupGroup, "CupBody", cup, metal, Vector3.zero, Vector3.zero, Vector3.one);
        Mesh cupHandle = ProceduralMeshLibrary.GetTorus("Torus_RemainsCupHandle", 0.016f, 0.003f, 10, 4);
        Place(cupGroup, "CupHandle", cupHandle, metal, new Vector3(0.036f, 0.025f, 0f), new Vector3(0f, 90f, 0f), Vector3.one);
        // 바람에 날아간 모자: 배낭에서 멀리 떨어져 있고, 모래가 챙 반쯤 덮었다
        BuildHat(setting, "RemainsHat", new Vector3(0.52f, 0.0f, 0.05f), new Vector3(12f, 40f, -8f), m);
        Mesh drift = NatureMeshLibrary.GetLumpySphere("Lumpy_RemainsDrift", 1, 0.1f, 5);
        Place(setting, "RemainsSandDrift", drift, m.path, new Vector3(0.58f, -0.005f, 0.0f), new Vector3(0f, 20f, 0f), new Vector3(0.12f, 0.03f, 0.09f));
        Place(setting, "RemainsSandDrift", drift, m.path, new Vector3(0.02f, -0.01f, -0.22f), new Vector3(0f, 70f, 0f), new Vector3(0.16f, 0.04f, 0.1f));
        GroundParts(setting);
    }

    // ------------------------------------------------------------ 유품 B: 흩어진 소지품

    /// <summary>
    /// 유품 B의 받침(주워 가도 남는 물건)을 setting 아래에 만든다. 주머니(줍는 것)는 LootShapeBuilder가 visual에 만든다.
    /// 바닥에 파묻히거나 떠 보이지 않게 마지막에 GroundParts로 물건마다 바닥에 앉힌다.
    /// </summary>
    [System.Obsolete("BuildVaried를 쓴다 (자리마다 다른 유품)")]
    public static void BuildScatteredGear(Transform setting, TestMapMaterials m)
    {
        Material canvas = WornCanvas();
        Material leather = WornLeather();
        Material metal = RustyMetal();
        Material wood = OldWood();
        Material cloth = FadedCloth();

        Mesh drift = NatureMeshLibrary.GetLumpySphere("Lumpy_RemainsDrift", 1, 0.1f, 5);
        // 주머니 뒤쪽을 덮은 모래 무더기 (주머니가 바람에 반쯤 묻혔다)
        Place(setting, "RemainsSandDrift", drift, m.path, new Vector3(0.0f, -0.01f, -0.04f), new Vector3(0f, 35f, 0f), new Vector3(0.22f, 0.06f, 0.15f));
        // 부러진 지팡이 두 동강: 부러진 끝은 거칠게 비스듬하고, 한 동강엔 손잡이 매듭이 남아 있다
        Mesh stickLong = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsStaffA", 0.018f, 0.014f, 0.34f, 7);
        Place(setting, "RemainsStaffPiece", stickLong, wood, new Vector3(0.34f, 0.012f, -0.05f), new Vector3(0f, 62f, 90f), Vector3.one);
        Mesh stickShort = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsStaffB", 0.016f, 0.012f, 0.22f, 7);
        Place(setting, "RemainsStaffPiece", stickShort, wood, new Vector3(-0.3f, 0.008f, 0.3f), new Vector3(0f, -25f, 90f), Vector3.one);
        // 벗겨진 장화: 발등 + 밑창 + 굽 + 목이 한 켤레 모양으로 이어져 옆으로 쓰러져 있다
        Transform boot = NewGroup("RemainsBoot", setting, new Vector3(-0.34f, 0.04f, -0.12f), new Vector3(0f, 35f, 80f));
        Mesh foot = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsBootFoot", new Vector3(0.075f, 0.055f, 0.17f), 0.02f, 3);
        Place(boot, "BootFoot", foot, leather, Vector3.zero, Vector3.zero, Vector3.one);
        Mesh sole = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsBootSole", new Vector3(0.082f, 0.014f, 0.18f), 0.005f, 1);
        Place(boot, "BootSole", sole, wood, new Vector3(0f, -0.033f, 0f), Vector3.zero, Vector3.one);
        Mesh heel = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsBootHeel", new Vector3(0.078f, 0.02f, 0.05f), 0.005f, 1);
        Place(boot, "BootHeel", heel, wood, new Vector3(0f, -0.048f, -0.065f), Vector3.zero, Vector3.one);
        Mesh shaft = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsBootShaft", 0.04f, 0.045f, 0.12f, 10);
        Place(boot, "BootShaft", shaft, leather, new Vector3(0f, -0.02f, -0.075f), new Vector3(90f, 0f, 0f), new Vector3(1f, 1f, 0.8f));
        // 물통: 눕고 한쪽이 눌렸다. 목과 끈, 뚜껑 빠진 주둥이가 보인다
        Transform canteenGroup = NewGroup("RemainsCanteen", setting, new Vector3(0.05f, 0.04f, 0.42f), new Vector3(90f, 10f, 5f));
        Mesh canteen = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsCanteen", 0.06f, 0.055f, 0.045f, 14);
        Place(canteenGroup, "CanteenBody", canteen, canvas, Vector3.zero, Vector3.zero, new Vector3(1f, 1f, 0.9f));
        Mesh neck = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsCanteenNeck", 0.016f, 0.014f, 0.035f, 8);
        Place(canteenGroup, "CanteenNeck", neck, metal, new Vector3(0f, 0.045f, 0f), Vector3.zero, Vector3.one);
        Mesh strapRing = ProceduralMeshLibrary.GetTorus("Torus_RemainsCanteenStrap", 0.058f, 0.004f, 14, 4);
        Place(canteenGroup, "CanteenStrap", strapRing, leather, new Vector3(0f, 0.022f, 0f), new Vector3(90f, 0f, 0f), Vector3.one);
        Mesh cap = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsCanteenCap", 0.02f, 0.02f, 0.02f, 8);
        Place(setting, "RemainsCanteenCap", cap, metal, new Vector3(0.3f, 0.01f, 0.3f), new Vector3(0f, 0f, 90f), Vector3.one);
        // 찢어진 천 조각 둘 (바람에 날려 서로 다른 방향으로)
        CampPropBuilder.BuildClothSheet(setting, "RemainsTornCloth", new Vector3(-0.1f, 0.006f, -0.4f),
            Quaternion.Euler(0f, 100f, 0f), 0.22f, 0.15f, 0f, cloth, 71);
        CampPropBuilder.BuildClothSheet(setting, "RemainsTornCloth", new Vector3(0.4f, 0.006f, 0.28f),
            Quaternion.Euler(0f, -30f, 0f), 0.14f, 0.1f, 0f, canvas, 72);
        GroundParts(setting);
    }

    // ------------------------------------------------------------ 자리마다 다른 유품 (2026-12-13 테스트 지적: "유품이 너무 다 똑같은 물건만 있어")

    /// <summary>
    /// 유품 받침을 "지역 분위기 + 자리 번호"로 다르게 만든다. 모든 자리가 배낭·모자·등불·널빤지로 똑같아 보인 문제를 고친다.
    /// 소지품 3~5개를 그 지역에 어울리는 목록(RemainsItemLibrary.PoolFor)에서 뽑아 고리 모양으로 흩어 놓는다.
    /// seed가 같으면 같은 모양이다 (버그 재현용). 실내(동굴·던전·광산·유적·늪)에는 야외 모래를 깔지 않는다.
    /// 동전이 쏟아진 곳(OldCoins)은 배낭이나 어깨 가방이 있고, 주머니(ExplorerPouch)는 받침 없이 소지품만 흩어진다.
    /// </summary>
    public static void BuildVaried(Transform setting, LootKind kind, RegionStyle style, int seed, TestMapMaterials m)
    {
        System.Random rng = new System.Random(seed);
        bool hasAnchor = kind == LootKind.OldCoins;
        if (hasAnchor)
        {
            // 동전 쏟아진 앞쪽(+z)을 피해 뒤쪽에 둔다
            if (rng.Next(2) == 0)
            {
                RemainsItemLibrary.BuildPack(setting, new Vector3(0f, 0f, -0.12f), (float)(rng.NextDouble() * 50.0 - 25.0), m);
            }
            else
            {
                RemainsItemLibrary.BuildSatchel(setting, new Vector3(-0.04f, 0f, -0.1f), (float)(rng.NextDouble() * 60.0 - 30.0), m);
            }
        }
        int count = rng.Next(3, 6);
        System.Collections.Generic.List<RemainsItem> items = RemainsItemLibrary.Pick(style, count, rng);
        float startAngle = (float)(rng.NextDouble() * 360.0);
        for (int i = 0; i < items.Count; i++)
        {
            // 고리 위의 자리: 각도는 고르게 나누되 조금씩 흔들고, 거리도 제각각 (줄 세우지 않는다)
            float angle = (startAngle + i * 360f / items.Count + (float)(rng.NextDouble() * 30.0 - 15.0)) * Mathf.Deg2Rad;
            float radius = 0.34f + (float)rng.NextDouble() * 0.4f;
            Vector3 position = new Vector3(Mathf.Sin(angle) * radius, 0f, Mathf.Cos(angle) * radius * (hasAnchor ? 0.85f : 1f));
            if (hasAnchor && position.z > 0.15f && Mathf.Abs(position.x) < 0.25f)
            {
                position.x += position.x < 0f ? -0.25f : 0.25f; // 동전 쏟아진 자리 앞은 비운다
            }
            RemainsItemLibrary.Build(items[i], setting, position, (float)(rng.NextDouble() * 360.0), m);
        }
        if (RemainsItemLibrary.AllowsSand(style) && rng.Next(3) != 0)
        {
            Mesh drift = NatureMeshLibrary.GetLumpySphere("Lumpy_RemainsDrift", 1, 0.1f, 5);
            float sx = (float)(rng.NextDouble() * 0.5 - 0.25);
            Place(setting, "RemainsSandDrift", drift, m.path, new Vector3(sx, -0.008f, -0.3f), new Vector3(0f, (float)(rng.NextDouble() * 180.0), 0f),
                new Vector3(0.14f + (float)rng.NextDouble() * 0.08f, 0.035f, 0.1f));
        }
        GroundParts(setting);
    }

    /// <summary>보물이 놓인 곳의 이름 계층에서 지역 분위기를 읽는다 (호출하는 곳마다 분위기를 넘기지 않아도 되게).</summary>
    public static RegionStyle StyleFromHierarchy(Transform parent)
    {
        for (Transform t = parent; t != null; t = t.parent)
        {
            string n = t.name;
            if (n.Contains("Dungeon")) { return RegionStyle.Dungeon; }
            if (n.Contains("Cave")) { return RegionStyle.Cave; }
            if (n.Contains("Ruins")) { return RegionStyle.Ruins; }
            if (n.Contains("SporeBog")) { return RegionStyle.SporeBog; }
            if (n.Contains("Mine")) { return RegionStyle.Mine; }
            if (n.Contains("SaltFlats")) { return RegionStyle.SaltFlats; }
        }
        return RegionStyle.Canyon;
    }

    /// <summary>이름과 순서로 자리마다 다른 씨앗을 만든다 (같은 맵을 다시 만들면 같은 값이라 재현된다).</summary>
    public static int SeedFor(Transform parent, string name)
    {
        unchecked
        {
            int hash = (int)2166136261;
            string key = (parent != null ? parent.name + parent.childCount : "") + name;
            for (int i = 0; i < key.Length; i++)
            {
                hash = (hash ^ key[i]) * 16777619;
            }
            return hash;
        }
    }

    // 넓은 챙 모자 하나. position = 챙 가운데 아래면, euler = 기울기. 챙이 얇고 넓어서 멀리서도 "모자"로 읽힌다.
    private static void BuildHat(Transform parent, string name, Vector3 position, Vector3 euler, TestMapMaterials m)
    {
        Transform hat = new GameObject(name).transform;
        hat.SetParent(parent, false);
        hat.localPosition = position;
        hat.localRotation = Quaternion.Euler(euler);
        Material feltLeather = WornLeather();
        Mesh brim = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsHatBrim", 0.14f, 0.135f, 0.012f, 14);
        Place(hat, "Brim", brim, feltLeather, Vector3.zero, Vector3.zero, Vector3.one);
        Mesh crown = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsHatCrown", 0.068f, 0.055f, 0.07f, 12);
        Place(hat, "Crown", crown, feltLeather, new Vector3(0f, 0.01f, 0f), Vector3.zero, Vector3.one);
        // 머리띠: 모자 머리통을 두른 밝은 끈 (모자라는 단서)
        Mesh band = ProceduralMeshLibrary.GetTorus("Torus_RemainsHatBand", 0.066f, 0.006f, 14, 4);
        Place(hat, "Band", band, FadedCloth(), new Vector3(0f, 0.03f, 0f), new Vector3(90f, 0f, 0f), Vector3.one);
    }

    // ------------------------------------------------------------ 오래된 물건 재질과 바닥에 앉히기

    private const string RemainsMaterialFolder = "Assets/_Project/Art/Materials/Map/Props";

    // 바랜 천: 오래 비바람을 맞아 색이 빠진 캔버스. 채도는 낮게 (눈 피로 방지, CLAUDE.md 11번)
    public static Material WornCanvas()
    {
        return EditorAssetUtility.CreateOrLoadPhotoMaterial(RemainsMaterialFolder, "M_Remains_WornCanvas", "canvas",
            TestMapMaterials.HexColor("#8C826E"), 0.03f, 3f, 1.4f);
    }

    // 마른 가죽: 갈라지고 어두워진 가죽
    public static Material WornLeather()
    {
        return EditorAssetUtility.CreateOrLoadPhotoMaterial(RemainsMaterialFolder, "M_Remains_WornLeather", "leather",
            TestMapMaterials.HexColor("#6F5B4B"), 0.1f, 2f, 1.3f);
    }

    // 녹슨 쇠: 등불, 컵, 버클, 물통 주둥이
    public static Material RustyMetal()
    {
        return EditorAssetUtility.CreateOrLoadPhotoMaterial(RemainsMaterialFolder, "M_Remains_RustyMetal", "rusty-metal",
            TestMapMaterials.HexColor("#8A6C5C"), 0.2f, 2f, 1f);
    }

    // 삭은 나무: 부러진 지팡이, 장화 밑창
    public static Material OldWood()
    {
        return EditorAssetUtility.CreateOrLoadPhotoMaterial(RemainsMaterialFolder, "M_Remains_OldWood", "weathered-wood",
            TestMapMaterials.HexColor("#857868"), 0.05f, 2f, 1.2f);
    }

    // 바랜 담요·끈: 붉은 기가 빠져 칙칙한 천
    public static Material FadedCloth()
    {
        return EditorAssetUtility.CreateOrLoadPhotoMaterial(RemainsMaterialFolder, "M_Remains_FadedCloth", "canvas",
            TestMapMaterials.HexColor("#9A7568"), 0.03f, 3f, 1.2f);
    }

    // 빈 묶음 하나를 만든다 (여러 조각이 한 물건일 때: 배낭, 등불, 장화). 물건 안 조각은 서로 붙어 있고 한 덩어리로 앉는다.
    public static Transform NewGroup(string name, Transform parent, Vector3 position, Vector3 euler)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        group.localPosition = position;
        group.localRotation = Quaternion.Euler(euler);
        return group;
    }

    /// <summary>
    /// 바닥 위의 흩어진 물건을 하나씩 바닥(setting의 y=0)에 앉힌다. 물건(setting의 바로 아래 자식)마다 가장 낮은 점을 찾아서
    /// 0.4cm만 묻히게 위아래로 옮긴다. 2026-12-13 테스트 지적 "오브젝트가 바닥에 파묻혀 보여":
    ///   예전엔 모래에 반쯤 묻히도록 손으로 높이를 적어 둬서, 돌바닥(던전)에서는 물건이 바닥 속으로 사라졌다.
    ///   손으로 높이를 맞추지 않고 모양에서 계산하므로, 물건을 기울이거나 모양을 바꿔도 항상 바닥에 닿는다 (CLAUDE.md 11번).
    /// 모래 무더기(Drift)는 일부러 땅에 묻히는 모양이라 건너뛴다.
    /// </summary>
    public static void GroundParts(Transform setting)
    {
        const float sink = 0.004f;
        for (int i = 0; i < setting.childCount; i++)
        {
            Transform part = setting.GetChild(i);
            if (part.name.Contains("Drift"))
            {
                continue;
            }
            if (!TryGetLowestLocalY(setting, part, out float lowest))
            {
                continue;
            }
            Vector3 position = part.localPosition;
            position.y += -sink - lowest;
            part.localPosition = position;
        }
    }

    // part 아래 모든 메시에서 가장 낮은 점의 높이 (setting 기준 좌표)
    private static bool TryGetLowestLocalY(Transform setting, Transform part, out float lowest)
    {
        lowest = float.MaxValue;
        MeshFilter[] filters = part.GetComponentsInChildren<MeshFilter>(false);
        for (int f = 0; f < filters.Length; f++)
        {
            Mesh mesh = filters[f].sharedMesh;
            if (mesh == null)
            {
                continue;
            }
            Vector3[] vertices = mesh.vertices;
            Transform t = filters[f].transform;
            for (int v = 0; v < vertices.Length; v++)
            {
                float y = setting.InverseTransformPoint(t.TransformPoint(vertices[v])).y;
                lowest = Mathf.Min(lowest, y);
            }
        }
        return lowest < float.MaxValue;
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
