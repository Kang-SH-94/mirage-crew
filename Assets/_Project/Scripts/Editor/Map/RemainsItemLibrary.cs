// =============================================================================
// RemainsItemLibrary.cs  (에디터 전용)
// 역할: 죽은 모험가의 유품 한 곳에 놓일 "소지품 하나하나"의 모양을 만들고, 지역 분위기(RegionStyle)마다
//       어떤 소지품이 나올 수 있는지 목록(풀)을 돌려준다. 어떤 것을 몇 개, 어디에 놓을지는 FallenExplorerRemainsBuilder가 정한다.
// 붙이는 곳: 어디에도 붙이지 않는다. FallenExplorerRemainsBuilder가 불러 쓴다.
//
// 왜 만들었나 (2026-12-13 테스트 지적: "유품이 너무 다 똑같은 물건만 있어"):
//   모든 유품 자리가 배낭 + 모자 + 등불 + 널빤지로 똑같았다. 소지품을 낱개 부품으로 나누고, 지역 분위기에 맞는
//   목록에서 자리마다 다른 조합을 뽑게 했다 (던전 = 횃불 토막·열쇠 꾸러미, 동굴·광산 = 곡괭이·부서진 등불,
//   협곡 = 얼음도끼·지도통·밧줄 …).
//
// 그래픽 규칙 (CLAUDE.md 11번): 소품은 setting의 바로 아래 자식 묶음이고, 다 놓은 뒤 FallenExplorerRemainsBuilder.GroundParts가
//   실제 가장 낮은 점을 바닥에 맞춘다 (손으로 쓴 높이를 믿지 않으니 돌바닥에서도 묻히거나 뜨지 않는다). 유품은 줍는 물건이 아니라
//   장식이라 충돌체는 없다. 크기는 보물 배율(약 2.2배) 적용 전 숫자다.
//   실내(동굴·던전·광산·유적)에는 야외 모래·흙 재질을 쓰지 않는다 (RegionMaterialCheck).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public enum RemainsItem
{
    Hat, Canteen, BedrollRolled, BedrollOpen, RopeCoil, MapTube, Journal, IceAxe, Pickaxe,
    Cloak, Boot, StaffPieces, TinCup, TorchStub, KeyRing, OilFlask, CrackedLantern, Trowel,
}

public static class RemainsItemLibrary
{
    /// <summary>지역 분위기에 맞는 소지품 목록. 같은 분위기끼리도 자리마다 다른 몇 개를 뽑는다.</summary>
    public static RemainsItem[] PoolFor(RegionStyle style)
    {
        switch (style)
        {
            case RegionStyle.Cave:
                return new[] { RemainsItem.CrackedLantern, RemainsItem.Pickaxe, RemainsItem.RopeCoil, RemainsItem.TorchStub,
                    RemainsItem.Canteen, RemainsItem.Cloak, RemainsItem.BedrollRolled, RemainsItem.Journal, RemainsItem.Boot, RemainsItem.TinCup };
            case RegionStyle.Dungeon:
                return new[] { RemainsItem.TorchStub, RemainsItem.MapTube, RemainsItem.Journal, RemainsItem.KeyRing, RemainsItem.OilFlask,
                    RemainsItem.RopeCoil, RemainsItem.CrackedLantern, RemainsItem.Cloak, RemainsItem.Boot, RemainsItem.TinCup };
            case RegionStyle.Ruins:
                return new[] { RemainsItem.Trowel, RemainsItem.Journal, RemainsItem.MapTube, RemainsItem.Hat, RemainsItem.Canteen,
                    RemainsItem.RopeCoil, RemainsItem.Cloak, RemainsItem.BedrollRolled, RemainsItem.Boot };
            case RegionStyle.Mine:
                return new[] { RemainsItem.Pickaxe, RemainsItem.CrackedLantern, RemainsItem.RopeCoil, RemainsItem.Canteen, RemainsItem.Hat,
                    RemainsItem.Boot, RemainsItem.Journal, RemainsItem.TinCup, RemainsItem.TorchStub, RemainsItem.Cloak };
            case RegionStyle.SporeBog:
                return new[] { RemainsItem.Hat, RemainsItem.Boot, RemainsItem.Cloak, RemainsItem.Journal, RemainsItem.StaffPieces,
                    RemainsItem.Canteen, RemainsItem.RopeCoil, RemainsItem.TinCup, RemainsItem.OilFlask };
            default: // 협곡, 소금 평원, 고원, 산악: 마른 야외
                return new[] { RemainsItem.Hat, RemainsItem.Canteen, RemainsItem.BedrollRolled, RemainsItem.BedrollOpen, RemainsItem.RopeCoil,
                    RemainsItem.MapTube, RemainsItem.Journal, RemainsItem.IceAxe, RemainsItem.Cloak, RemainsItem.Boot,
                    RemainsItem.StaffPieces, RemainsItem.TinCup, RemainsItem.CrackedLantern };
        }
    }

    /// <summary>모래 무더기를 둘 수 있는 마른 야외인지 (실내·늪에는 야외 모래 재질을 쓰지 않는다)</summary>
    public static bool AllowsSand(RegionStyle style)
    {
        return style == RegionStyle.Canyon || style == RegionStyle.SaltFlats || style == RegionStyle.Highland || style == RegionStyle.Alpine;
    }

    /// <summary>소지품 하나를 만들어 setting 아래에 둔다 (localPosition/yaw는 setting 기준, 대략의 자리 — 물리로 내려앉는다).</summary>
    public static void Build(RemainsItem item, Transform setting, Vector3 localPosition, float yaw, TestMapMaterials m)
    {
        Transform group = CreateGroup(item.ToString(), setting, localPosition, yaw);
        switch (item)
        {
            case RemainsItem.Hat: Hat(group, m); break;
            case RemainsItem.Canteen: Canteen(group, m); break;
            case RemainsItem.BedrollRolled: BedrollRolled(group, m); break;
            case RemainsItem.BedrollOpen: Sheet(group, FallenExplorerRemainsBuilder.FadedCloth(), 0.26f, 0.38f, 63); break;
            case RemainsItem.RopeCoil: RopeCoil(group, m); break;
            case RemainsItem.MapTube: MapTube(group, m); break;
            case RemainsItem.Journal: Journal(group, m); break;
            case RemainsItem.IceAxe: Axe(group, m, false); break;
            case RemainsItem.Pickaxe: Axe(group, m, true); break;
            case RemainsItem.Cloak: Cloak(group, m); break;
            case RemainsItem.Boot: Boot(group, m); break;
            case RemainsItem.StaffPieces: StaffPieces(group, m); break;
            case RemainsItem.TinCup: TinCup(group, m); break;
            case RemainsItem.TorchStub: TorchStub(group, m); break;
            case RemainsItem.KeyRing: KeyRing(group, m); break;
            case RemainsItem.OilFlask: OilFlask(group, m); break;
            case RemainsItem.CrackedLantern: CrackedLantern(group, m); break;
            default: Trowel(group, m); break;
        }
    }

    // 큰 배낭(동전이 쏟아진 유품). 가죽 덮개와 끈은 따로 흩어진다.
    public static void BuildPack(Transform setting, Vector3 localPosition, float yaw, TestMapMaterials m)
    {
        Transform group = CreateGroup("Pack", setting, localPosition, yaw);
        Mesh pack = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsPackV", new Vector3(0.26f, 0.11f, 0.32f), 0.035f, 3);
        Put(group, "RemainsPack", pack, FallenExplorerRemainsBuilder.WornCanvas(), new Vector3(0f, 0.05f, 0f), new Vector3(24f, 0f, 30f));
        Mesh strap = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsStrapV", new Vector3(0.022f, 0.008f, 0.3f), 0.003f, 1);
        Put(group, "RemainsStrap", strap, FallenExplorerRemainsBuilder.WornLeather(), new Vector3(-0.1f, 0.006f, -0.26f), new Vector3(0f, -18f, 0f));
        Mesh flap = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsFlapV", new Vector3(0.24f, 0.018f, 0.14f), 0.008f, 2);
        Put(group, "RemainsFlap", flap, FallenExplorerRemainsBuilder.WornLeather(), new Vector3(0.26f, 0.012f, 0.2f), new Vector3(0f, -50f, 6f));
    }

    // 작은 어깨 가방(동전이 쏟아진 유품). 덮개가 열려 있고 버클과 끈이 늘어졌다.
    public static void BuildSatchel(Transform setting, Vector3 localPosition, float yaw, TestMapMaterials m)
    {
        Transform group = CreateGroup("Satchel", setting, localPosition, yaw);
        Mesh body = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsSatchel", new Vector3(0.2f, 0.09f, 0.14f), 0.03f, 3);
        Put(group, "RemainsSatchel", body, FallenExplorerRemainsBuilder.WornLeather(), new Vector3(0f, 0.045f, 0f), new Vector3(10f, 0f, 20f));
        Mesh flap = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsSatchelFlap", new Vector3(0.19f, 0.014f, 0.1f), 0.006f, 2);
        Put(group, "RemainsSatchelFlap", flap, FallenExplorerRemainsBuilder.WornCanvas(), new Vector3(0.02f, 0.03f, 0.13f), new Vector3(-12f, 8f, 10f));
        Mesh strap = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsSatchelStrap", new Vector3(0.02f, 0.008f, 0.42f), 0.003f, 1);
        Put(group, "RemainsSatchelStrap", strap, m.rope, new Vector3(-0.12f, 0.006f, -0.2f), new Vector3(0f, 25f, 0f));
        Mesh buckle = ProceduralMeshLibrary.GetTorus("Torus_RemainsBuckle", 0.016f, 0.004f, 10, 4);
        Put(group, "RemainsBuckle", buckle, FallenExplorerRemainsBuilder.RustyMetal(), new Vector3(0.0f, 0.05f, 0.1f), new Vector3(70f, 0f, 0f));
    }

    // ------------------------------------------------------------ 소지품 모양

    private static void Hat(Transform g, TestMapMaterials m)
    {
        Put(g, "Brim", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsHatBrim", 0.14f, 0.135f, 0.012f, 14), FallenExplorerRemainsBuilder.WornLeather(), Vector3.zero, Vector3.zero);
        Put(g, "Crown", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsHatCrown", 0.068f, 0.055f, 0.07f, 12), FallenExplorerRemainsBuilder.WornLeather(), new Vector3(0f, 0.01f, 0f), Vector3.zero);
        Put(g, "Band", ProceduralMeshLibrary.GetTorus("Torus_RemainsHatBand", 0.066f, 0.006f, 14, 4), FallenExplorerRemainsBuilder.FadedCloth(), new Vector3(0f, 0.03f, 0f), new Vector3(90f, 0f, 0f));
    }

    private static void Canteen(Transform g, TestMapMaterials m)
    {
        Put(g, "Body", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsCanteenV", 0.06f, 0.055f, 0.045f, 14), FallenExplorerRemainsBuilder.WornCanvas(), new Vector3(0f, 0.06f, 0f), new Vector3(70f, 0f, 0f));
        Put(g, "Cap", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsCanteenCap", 0.02f, 0.02f, 0.02f, 8), FallenExplorerRemainsBuilder.RustyMetal(), new Vector3(0.14f, 0.03f, 0.04f), new Vector3(0f, 0f, 80f));
        Put(g, "Strap", ProceduralMeshLibrary.GetTorus("Torus_RemainsCanteenStrap", 0.05f, 0.005f, 14, 4), FallenExplorerRemainsBuilder.WornLeather(), new Vector3(0f, 0.06f, 0f), new Vector3(70f, 0f, 0f));
    }

    private static void BedrollRolled(Transform g, TestMapMaterials m)
    {
        Put(g, "Roll", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsBedroll", 0.05f, 0.05f, 0.3f, 10), FallenExplorerRemainsBuilder.FadedCloth(), new Vector3(0f, 0.05f, 0f), new Vector3(0f, 0f, 90f));
        Mesh band = ProceduralMeshLibrary.GetTorus("Torus_RemainsRollBand", 0.052f, 0.005f, 12, 4);
        Put(g, "Band", band, m.rope, new Vector3(-0.07f, 0.05f, 0f), new Vector3(0f, 90f, 0f));
        Put(g, "Band", band, m.rope, new Vector3(0.07f, 0.05f, 0f), new Vector3(0f, 90f, 0f));
    }

    private static void RopeCoil(Transform g, TestMapMaterials m)
    {
        Mesh ring = ProceduralMeshLibrary.GetTorus("Torus_RemainsRope", 0.07f, 0.013f, 18, 6);
        for (int i = 0; i < 3; i++)
        {
            Put(g, "Rope", ring, m.rope, new Vector3(0f, 0.016f + i * 0.02f, 0f), new Vector3(90f, i * 40f, 0f), Vector3.one * (1f - i * 0.08f));
        }
        Put(g, "RopeTail", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsRopeTail", 0.011f, 0.011f, 0.22f, 6), m.rope, new Vector3(0.06f, 0.012f, 0.05f), new Vector3(0f, 0f, 90f));
    }

    private static void MapTube(Transform g, TestMapMaterials m)
    {
        Put(g, "Tube", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsMapTube", 0.028f, 0.028f, 0.34f, 10), FallenExplorerRemainsBuilder.WornLeather(), new Vector3(0f, 0.03f, 0f), new Vector3(0f, 0f, 90f));
        Put(g, "Cap", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsMapTubeCap", 0.032f, 0.032f, 0.03f, 10), m.rope, new Vector3(0.17f, 0.03f, 0f), new Vector3(0f, 0f, 90f));
        Put(g, "Scroll", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsScroll", 0.02f, 0.02f, 0.14f, 8), FallenExplorerRemainsBuilder.WornCanvas(), new Vector3(-0.2f, 0.02f, 0.05f), new Vector3(0f, 20f, 90f));
    }

    private static void Journal(Transform g, TestMapMaterials m)
    {
        Put(g, "Cover", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsJournal", new Vector3(0.1f, 0.026f, 0.14f), 0.008f, 2), FallenExplorerRemainsBuilder.WornLeather(), new Vector3(0f, 0.014f, 0f), Vector3.zero);
        Put(g, "Pages", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsJournalPages", new Vector3(0.088f, 0.018f, 0.128f), 0.004f, 1), FallenExplorerRemainsBuilder.WornCanvas(), new Vector3(0.004f, 0.016f, 0f), Vector3.zero);
        Put(g, "Strap", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsJournalStrap", new Vector3(0.12f, 0.004f, 0.012f), 0.002f, 1), m.rope, new Vector3(0f, 0.029f, 0.03f), new Vector3(0f, 8f, 0f));
    }

    // 얼음도끼(부러진 자루 + 한쪽이 뾰족한 머리) 또는 곡괭이(머리가 길고 양끝이 뾰족하다)
    private static void Axe(Transform g, TestMapMaterials m, bool pick)
    {
        float length = pick ? 0.36f : 0.3f;
        Put(g, "Handle", NatureMeshLibrary.GetTaperedCylinder(pick ? "Taper_RemainsPickHandle" : "Taper_RemainsAxeHandle", 0.016f, 0.012f, length, 7), FallenExplorerRemainsBuilder.OldWood(), new Vector3(0f, 0.016f, 0f), new Vector3(0f, 0f, 90f));
        float headSpan = pick ? 0.24f : 0.14f;
        Put(g, "Head", NatureMeshLibrary.GetTaperedCylinder(pick ? "Taper_RemainsPickHead" : "Taper_RemainsAxeHead", 0.022f, 0.008f, headSpan, 6), FallenExplorerRemainsBuilder.RustyMetal(), new Vector3(length * 0.5f - 0.02f, 0.016f, headSpan * 0.5f * (pick ? 1f : 0.5f)), new Vector3(-90f, 0f, 0f));
        if (pick)
        {
            Put(g, "HeadB", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsPickHead", 0.022f, 0.008f, headSpan, 6), FallenExplorerRemainsBuilder.RustyMetal(), new Vector3(length * 0.5f - 0.02f, 0.016f, -headSpan * 0.5f), new Vector3(90f, 0f, 0f));
        }
    }

    // 찢어진 망토: 큰 천 둘이 겹쳐 구겨져 있다 (천은 얇아서 바닥에 닿도록 얇은 상자 충돌체를 쓴다)
    private static void Cloak(Transform g, TestMapMaterials m)
    {
        Sheet(g, FallenExplorerRemainsBuilder.FadedCloth(), 0.4f, 0.5f, 81);
        CampPropBuilder.BuildClothSheet(g, "Cloak2", new Vector3(0.05f, 0.012f, -0.04f), Quaternion.Euler(0f, 55f, 0f), 0.3f, 0.34f, 0f, FallenExplorerRemainsBuilder.WornCanvas(), 82);
    }

    private static void Boot(Transform g, TestMapMaterials m)
    {
        Put(g, "Foot", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsBootFoot", new Vector3(0.075f, 0.055f, 0.17f), 0.02f, 3), FallenExplorerRemainsBuilder.WornLeather(), new Vector3(0f, 0.03f, 0f), new Vector3(0f, 0f, 74f));
        Put(g, "Shaft", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsBootShaft", 0.04f, 0.045f, 0.12f, 10), FallenExplorerRemainsBuilder.WornLeather(), new Vector3(0.04f, 0.035f, 0.09f), new Vector3(0f, 0f, 80f), new Vector3(1f, 1f, 0.8f));
    }

    private static void StaffPieces(Transform g, TestMapMaterials m)
    {
        Put(g, "StaffA", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsStaffA", 0.018f, 0.014f, 0.34f, 7), FallenExplorerRemainsBuilder.OldWood(), new Vector3(0f, 0.018f, 0f), new Vector3(0f, 0f, 86f));
        Put(g, "StaffB", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsStaffB", 0.016f, 0.012f, 0.22f, 7), FallenExplorerRemainsBuilder.OldWood(), new Vector3(-0.1f, 0.016f, 0.2f), new Vector3(0f, 25f, 80f));
    }

    private static void TinCup(Transform g, TestMapMaterials m)
    {
        Put(g, "Cup", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsCupV", 0.03f, 0.034f, 0.05f, 10), FallenExplorerRemainsBuilder.RustyMetal(), new Vector3(0f, 0.03f, 0f), new Vector3(0f, 0f, 88f));
    }

    // 타다 만 횃불 토막: 나무 자루 + 까맣게 그을린 머리
    private static void TorchStub(Transform g, TestMapMaterials m)
    {
        Put(g, "Shaft", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsTorch", 0.022f, 0.02f, 0.28f, 8), FallenExplorerRemainsBuilder.OldWood(), new Vector3(0f, 0.022f, 0f), new Vector3(0f, 0f, 90f));
        Put(g, "Char", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsTorchChar", 0.03f, 0.026f, 0.07f, 8), m.trapHole, new Vector3(0.14f, 0.026f, 0f), new Vector3(0f, 0f, 90f));
    }

    private static void KeyRing(Transform g, TestMapMaterials m)
    {
        Put(g, "Ring", ProceduralMeshLibrary.GetTorus("Torus_RemainsKeyRing", 0.03f, 0.005f, 14, 4), FallenExplorerRemainsBuilder.RustyMetal(), new Vector3(0f, 0.008f, 0f), new Vector3(90f, 0f, 0f));
        Mesh key = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsKey", new Vector3(0.012f, 0.006f, 0.07f), 0.002f, 1);
        Put(g, "Key", key, FallenExplorerRemainsBuilder.RustyMetal(), new Vector3(0.0f, 0.006f, 0.065f), new Vector3(0f, 10f, 0f));
        Put(g, "Key", key, FallenExplorerRemainsBuilder.RustyMetal(), new Vector3(0.04f, 0.006f, 0.04f), new Vector3(0f, 40f, 0f));
        Put(g, "Key", key, FallenExplorerRemainsBuilder.RustyMetal(), new Vector3(-0.04f, 0.006f, 0.05f), new Vector3(0f, -30f, 0f));
    }

    private static void OilFlask(Transform g, TestMapMaterials m)
    {
        Put(g, "Body", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsFlask", 0.036f, 0.03f, 0.07f, 10), FallenExplorerRemainsBuilder.WornLeather(), new Vector3(0f, 0.036f, 0f), new Vector3(0f, 0f, 84f));
        Put(g, "Neck", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsFlaskNeck", 0.014f, 0.012f, 0.04f, 8), FallenExplorerRemainsBuilder.WornLeather(), new Vector3(0.05f, 0.037f, 0f), new Vector3(0f, 0f, 84f));
    }

    // 금 간 등불: 찌그러진 통 + 떨어져 나간 손잡이 고리
    private static void CrackedLantern(Transform g, TestMapMaterials m)
    {
        Put(g, "Body", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsLanternV", 0.036f, 0.032f, 0.11f, 10), FallenExplorerRemainsBuilder.RustyMetal(), new Vector3(0f, 0.032f, 0f), new Vector3(0f, 0f, 78f), new Vector3(1f, 1f, 0.7f));
        Put(g, "Ring", ProceduralMeshLibrary.GetTorus("Torus_RemainsLanternRing", 0.03f, 0.004f, 12, 4), FallenExplorerRemainsBuilder.RustyMetal(), new Vector3(0.14f, 0.012f, 0.06f), new Vector3(75f, 25f, 20f));
    }

    // 작은 모종삽(유적 발굴 도구): 나무 손잡이 + 납작한 날
    private static void Trowel(Transform g, TestMapMaterials m)
    {
        Put(g, "Handle", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsTrowelHandle", 0.014f, 0.012f, 0.1f, 8), FallenExplorerRemainsBuilder.OldWood(), new Vector3(0f, 0.014f, 0f), new Vector3(0f, 0f, 90f));
        Put(g, "Blade", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsTrowelBlade", new Vector3(0.12f, 0.006f, 0.05f), 0.002f, 1), FallenExplorerRemainsBuilder.RustyMetal(), new Vector3(0.11f, 0.008f, 0f), Vector3.zero);
    }

    // ------------------------------------------------------------ 도움 함수

    private static Transform CreateGroup(string name, Transform setting, Vector3 localPosition, float yaw)
    {
        // 높이는 나중에 GroundParts가 모양에서 계산해 맞춘다
        return FallenExplorerRemainsBuilder.NewGroup("Remains" + name, setting, localPosition, new Vector3(0f, yaw, 0f));
    }

    private static void Sheet(Transform g, Material cloth, float width, float depth, int seed)
    {
        CampPropBuilder.BuildClothSheet(g, "Cloth", new Vector3(0f, 0.008f, 0f), Quaternion.identity, width, depth, 0f, cloth, seed);
    }

    private static GameObject Put(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition, Vector3 localEuler, Vector3? scale = null)
    {
        return NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, Quaternion.Euler(localEuler), scale ?? Vector3.one, local: true);
    }

    /// <summary>풀에서 count개를 서로 다르게 뽑는다 (rng가 같으면 같은 결과: 맵 씨앗으로 재현).</summary>
    public static List<RemainsItem> Pick(RegionStyle style, int count, System.Random rng)
    {
        List<RemainsItem> pool = new List<RemainsItem>(PoolFor(style));
        List<RemainsItem> picked = new List<RemainsItem>(count);
        for (int i = 0; i < count && pool.Count > 0; i++)
        {
            int index = rng.Next(pool.Count);
            picked.Add(pool[index]);
            pool.RemoveAt(index);
        }
        return picked;
    }
}
